using System.Collections;
using Unity.MLAgents.Policies;
using UnityEngine;

public class ArenaBonus : MonoBehaviour
{
    [SerializeField] private float healAmount = 0.1f;
    [SerializeField, Range(-0.1f, 0.1f)] private float trainingReward;
    [SerializeField] private float respawnTime = 5f;
    [SerializeField] private GameObject visual;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private float armDisableDuration;

    private Collider bonusCollider;
    private Renderer agentRenderer;
    private AudioSource pickupAudio;
    private bool available = true;

    private void Awake()
    {
        bonusCollider = GetComponent<Collider>();
        agentRenderer = GetComponent<Renderer>();

        if (pickupSound == null)
            return;

        pickupAudio = GetComponentInParent<AudioSource>();
        if (pickupAudio == null)
        {
            pickupAudio = gameObject.AddComponent<AudioSource>();
            pickupAudio.playOnAwake = false;
            pickupAudio.volume = 0.65f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!available)
            return;

        RobotAgent robot =
            other.GetComponentInParent<RobotAgent>();

        if (robot == null)
            return;

        available = false;

        if (trainingReward != 0f && robot.TryGetComponent<BehaviorParameters>(out var behavior) &&
            behavior.BehaviorType == BehaviorType.Default)
        {
            var spawner = GetComponentInParent<BonusSpawner>();
            if (spawner != null)
                spawner.AddTrainingReward(robot, trainingReward);
            else
                robot.AddReward(trainingReward);
        }

        if (armDisableDuration > 0f)
            ArenaArmDisabler.Apply(this, robot, armDisableDuration);

        foreach (var zone in robot.GetComponentsInChildren
                 <CollisionZoneBehaviour>())
        {
            zone.ChangeHealth(healAmount);
        }

        Debug.Log("Robot bol vyliečený: " + robot.name);

        if (pickupAudio != null)
            pickupAudio.PlayOneShot(pickupSound);

        StartCoroutine(Respawn());
    }

    private IEnumerator Respawn()
    {
        bonusCollider.enabled = false;
        bool showAgentVisual = agentRenderer != null && agentRenderer.enabled;
        if (showAgentVisual)
            agentRenderer.enabled = false;
        visual.SetActive(false);

        yield return new WaitForSeconds(respawnTime);

        visual.SetActive(true);
        if (showAgentVisual)
            agentRenderer.enabled = true;
        available = true;
        bonusCollider.enabled = true;
    }
}
