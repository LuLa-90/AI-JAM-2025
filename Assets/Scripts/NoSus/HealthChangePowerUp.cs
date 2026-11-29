using UnityEngine;

public class HealthChangePowerUp : WalkingPowerUp
{
    [SerializeField, Range(-1f, 1f)] private float healthChangeAmount = 0.05f;

    public override void ActivatePowerup(CollisionZoneBehaviour body, Collider col)
    {
        return;
        //body.ChangeHealth(healthChangeAmount);
    }


}
