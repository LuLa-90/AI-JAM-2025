using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Assets.Scripts.NoSus
{
    public class RobotAnimations : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        [SerializeField] private Rigidbody rb;
        [SerializeField] private Transform cannonEnd, bodyBase;

        [Space]
        [SerializeField]
        private ParticleSystem shootParticle,
            explosionParticle, groundHitParticle;

        [SerializeField] private float transformationTimer = 90f;


        [SerializeField] private CollisionZoneBehaviour bodyCollisionZone;
        [SerializeField] private CollisionZone[] collisionZones;

        private readonly List<CollisionZoneWrapper> collisionWrapperList = new();

        [SerializeField] private AudioSource shootSource, screamSource, transformSource;

        [Space]
        [Range(0f, 1f)] private float mimicTransformationHealth = 0.5f;
        private bool attackAnimationPlaying = false;
        private bool mimicTransformationPlayed = false;

        [Space]
        private int changeToMimmicHash = Animator.StringToHash("changeToMimic");
        private int attackHash = Animator.StringToHash("triggerAttack");
        private int attackTypeHash = Animator.StringToHash("attackType");

        public enum CollisionZoneLocation
        {
            Front,
            Back,
            Right,
            Left,
            Weapon
        }

        [Serializable]
        public struct CollisionZone
        {
            public CollisionZoneBehaviour zone;
            public CollisionZoneLocation position;
        }

        public class CollisionWrapperEventArgs : EventArgs
        {
            public CollisionZoneBehaviour.CollisionEventArgs collisionArgs;
            public CollisionZoneLocation position;
        }

        public class CollisionZoneWrapper
        {
            public CollisionZoneBehaviour Zone { get; }
            public CollisionZoneLocation location;
            public event EventHandler<CollisionWrapperEventArgs> OnCollisionHappened;

            public CollisionZoneWrapper(CollisionZoneBehaviour zone, CollisionZoneLocation location)
            {
                Zone = zone;
                this.location = location;

                Zone.OnCollision += Zone_OnCollision;
            }

            private void Zone_OnCollision(object sender, CollisionZoneBehaviour.CollisionEventArgs e)
            {
                OnCollisionHappened?.Invoke(this, new CollisionWrapperEventArgs { collisionArgs = e, position = location });
            }

            public void UnsubscribeFromCollision()
            {
                Zone.OnCollision -= Zone_OnCollision;
            }
        }

        private void Awake()
        {
            if (animator == null)
            {
                Debug.LogWarning($"Animator is not set, animations wont work!!");
                return;
            }

            if (bodyCollisionZone == null)
            {
                Debug.LogWarning($"Body collision zone is not set, animations wont work!!");
                return;
            }

            CreateCollisionWrappers();
            SubscribeToCollision(true);
            bodyCollisionZone.OnCollision += BodyCollisionZone_OnCollision;
        }

        

        private void BodyCollisionZone_OnCollision(object sender, CollisionZoneBehaviour.CollisionEventArgs e)
        {
            if (bodyCollisionZone.CurrentHealth <= mimicTransformationHealth && !mimicTransformationPlayed)
            {
                mimicTransformationPlayed = true;
                animator.SetTrigger(changeToMimmicHash);
                transformSource.Play();
                //Debug.Log($"Body collision occurred with damage: {e.Damage} current health: {bodyCollisionZone.CurrentHealth}");
            }
        }

        private void Wrapper_OnCollisionHappened(object sender, CollisionWrapperEventArgs e)
        {
            if (attackAnimationPlaying || e.collisionArgs.DamageDealt > 0)
                return;
            if (e.position == CollisionZoneLocation.Weapon)
            {
                attackAnimationPlaying = true;
                animator.SetInteger(attackTypeHash, mimicTransformationPlayed ? UnityEngine.Random.Range(1, 3) : 1);
                animator.SetTrigger(attackHash);
            }
            else
            {
                PlayRandomAnim();
            }
        }

        private void PlayRandomAnim()
        {
            attackAnimationPlaying = true;
            animator.SetInteger(attackTypeHash, UnityEngine.Random.Range(0, 3));
            animator.SetTrigger(attackHash);
        }

        private void CreateCollisionWrappers()
        {
            foreach (CollisionZone zone in collisionZones)
            {
                if (zone.zone == null)
                {
                    Debug.LogWarning($"Collision zone is not set for {zone.position}, animations wont work!!");
                    continue;
                }
                collisionWrapperList.Add(new CollisionZoneWrapper(zone.zone, zone.position));
            }
        }

        private void SubscribeToCollision(bool subscribe)
        {
            if (collisionWrapperList == null)
                return;
            foreach (CollisionZoneWrapper wrapper in collisionWrapperList)
            {
                if (subscribe)
                {
                    wrapper.OnCollisionHappened += Wrapper_OnCollisionHappened;     
                }
                else
                {
                    wrapper.OnCollisionHappened -= Wrapper_OnCollisionHappened;
                    wrapper.UnsubscribeFromCollision();
                }
            }
        }

        private void AttackPlayed(int index)
        {
            attackAnimationPlaying = false;
        }

        private void TriggerShoot()
        {
            Transform flash = Instantiate(shootParticle, cannonEnd.position, Quaternion.identity).transform;
            flash.forward = cannonEnd.forward;
            shootSource.Play();
            if (mimicTransformationPlayed)
            {
                screamSource.Play();
            }
            //Debug.Log($"TriggerShoot called, playing shoot particle");
            if (Physics.Raycast(cannonEnd.position, cannonEnd.forward, out RaycastHit hit, 50f))
            {
                Transform explo = Instantiate(explosionParticle, hit.point, Quaternion.identity).transform;
                explo.up = hit.normal;
            }
        }

        private void TriggerGroundHit()
        {
            if (Physics.Raycast(bodyBase.position, Vector3.down, out RaycastHit hit, 50f))
            {
                Instantiate(groundHitParticle, hit.point + hit.normal * 0.02f, Quaternion.identity);
            }
        }

        void Update()
        {
            if (!mimicTransformationPlayed)
            {
                transformationTimer -= Time.deltaTime;
                if (transformationTimer < 0)
                {
                    mimicTransformationPlayed = true;
                    animator.SetTrigger(changeToMimmicHash);
                    transformSource.Play();
                }
            }
        }

        private void OnDestroy()
        {
            SubscribeToCollision(false);
            if (bodyCollisionZone != null)
            {
                bodyCollisionZone.OnCollision -= BodyCollisionZone_OnCollision;
            }
        }
    }
}
