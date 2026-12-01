using UnityEngine;

/// <summary>
/// Example for a trap or a bonus in a team arena: gives the robot a reward when it enters the trigger.
/// Put it on the object with the trigger collider. The reward counts only in training; in a match it does nothing.
/// Add the effect of your own trap or bonus (damage, slow-down, heal...) in a script of your own, or extend this one.
/// </summary>
public class TrapBonusReward : MonoBehaviour {
    [Tooltip("Reward for one entry. Trap: -0.02 to -0.1. Bonus: +0.02 to +0.1.")]
    [Range(-0.1f, 0.1f)] public float reward = -0.05f;

    private void OnTriggerEnter(Collider other) {
        var agent = other.GetComponentInParent<RobotAgent>();
        if (agent != null) agent.AddReward(reward);
    }
}
