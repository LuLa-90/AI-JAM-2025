using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Blinks the cylinder red when the OTHER robot gets hit (loses HP).
/// Only reads RobotAgent.weightedAverageHealth; changes nothing in the robots, rewards or training.
/// </summary>
public class HitFlash : MonoBehaviour
{
    public Renderer cylinder;
    public Color hitColor = Color.red;
    public float flashTime = 0.3f;
    [Tooltip("HP lost (0..1) in one step before it blinks; filters out tiny scrapes")]
    [Range(0.001f, 0.1f)] public float minDrop = 0.005f;

    private Color originalColor;
    private RobotAgent own;
    private readonly Dictionary<RobotAgent, float> lastHp = new Dictionary<RobotAgent, float>();
    private readonly List<RobotAgent> others = new List<RobotAgent>();
    private float nextScan;

    void Start()
    {
        originalColor = cylinder.material.GetColor("_EmissionColor");
        own = GetComponentInParent<RobotAgent>();
    }

    void Update()
    {
        // the opponent is replaced every round, so look for it again once a second
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 1f;
            foreach (var r in FindObjectsByType<RobotAgent>(FindObjectsSortMode.None))
                if (r != own && !lastHp.ContainsKey(r)) lastHp[r] = r.weightedAverageHealth;
        }

        others.Clear();
        others.AddRange(lastHp.Keys);
        foreach (var r in others)
        {
            if (r == null) { lastHp.Remove(r); continue; }   // robot gone (new round)
            float hp = r.weightedAverageHealth;
            if (lastHp[r] - hp >= minDrop) FlashHit();       // other robot got hit
            lastHp[r] = hp;
        }
    }

    public void FlashHit()
    {
        StopAllCoroutines();
        StartCoroutine(Flash());
    }

    IEnumerator Flash()
    {
        cylinder.material.SetColor("_EmissionColor", hitColor);

        yield return new WaitForSeconds(flashTime);

        cylinder.material.SetColor("_EmissionColor", originalColor);
    }
}