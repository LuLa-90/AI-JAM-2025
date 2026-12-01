using UnityEngine;

/// <summary>
/// Confetti every time OUR robot (the one this model sits on) loses another hpStep of HP (0.1 = 10 HP of 100).
/// Only reads RobotAgent.weightedAverageHealth; changes nothing in the robot, rewards or training.
/// </summary>
public class konfet : MonoBehaviour
{
    public ParticleSystem confetti;
    [Tooltip("HP lost (0..1) before the next confetti; 0.1 = every 10 HP")]
    [Range(0.01f, 0.5f)] public float hpStep = 0.1f;

    private RobotAgent own;
    private float lastHp;

    void Start()
    {
        own = GetComponentInParent<RobotAgent>();
        if (own != null) lastHp = own.weightedAverageHealth;
    }

    void Update()
    {
        if (own == null) return;
        float hp = own.weightedAverageHealth;
        if (hp > lastHp) lastHp = hp;                 // healed or new round: count again from here
        else if (lastHp - hp >= hpStep)
        {             // lost another 10 HP
            lastHp = hp;
            PlayConfetti();
        }
    }

    public void PlayConfetti()
    {
        if (confetti != null) confetti.Play();
    }
}