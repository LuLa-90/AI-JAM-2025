using UnityEngine;

public abstract class MogusPowerup : MonoBehaviour
{
    protected string tagFIlter = "RobotBody";

    protected virtual void Awake() { }

    public abstract void ActivatePowerup(CollisionZoneBehaviour body, Collider col);

    protected void Destroy()
    {
        //Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        //Transform root = other.transform.root;
        //CollisionZoneBehaviour[] collisionZones = root.GetComponentsInChildren<CollisionZoneBehaviour>();
        //foreach (CollisionZoneBehaviour zone in collisionZones)
        //{
        //    if (zone.CompareTag(tagFIlter))
        //    {
        //        ActivatePowerup(zone, other);
        //        Destroy();
        //    }
        //}
    }
}
