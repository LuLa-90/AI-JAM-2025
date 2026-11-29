using System.Collections.Generic;
using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// Bonus (zelený) alebo pasca (červená) v domácej aréne.
///
/// Nastavenie:
///  1. Objekt s colliderom, zapnuté "Is Trigger". Tento skript daj na ten istý objekt.
///  2. Pod neho daj farebnú kópiu do vrstvy RobotView s materiálom z VisionPalette
///     (zelený = bonus, červený = pasca), aby ho videla kamera robota.
///  3. Bonus: nastav objektu tag "Bonus". Potom ho vidia aj ProximityRays (Rayinfo = 3).
///  4. Do poľa "visual" daj objekty, ktoré sa majú skryť, kým je bonus spotrebovaný
///     (napr. farebnú RobotView kópiu a efektný model). NIE objekt s colliderom.
///
/// Odmena (trainingReward) sa dáva iba pri tréningu (keď je pripojený tréner).
/// V turnaji odmena nič nerobí, platí iba efekt na HP.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ArenaZone : MonoBehaviour
{
    public enum ZoneType { Bonus, Trap }

    public ZoneType type = ZoneType.Bonus;

    [Tooltip("O koľko sa zmení HP každej zóny robota. Bonus pridá, pasca uberie. 0 = žiadny efekt na HP.")]
    public float healthChange = 0.05f;

    [Tooltip("Odmena pri tréningu: bonus +, pasca -. Výhra je +1, takže 0.05 až 0.2 stačí.")]
    public float trainingReward = 0.1f;

    [Tooltip("Bonus: po zobratí sa na tento čas skryje a nefunguje. Pasca: o koľko najskôr môže toho istého robota zasiahnuť znova.")]
    public float cooldown = 8f;

    [Tooltip("Objekty, ktoré sa skryjú, kým je bonus spotrebovaný (nie objekt s colliderom).")]
    public GameObject[] visual;

    float bonusReadyAt;
    readonly Dictionary<RobotAgent, float> trapReadyAt = new Dictionary<RobotAgent, float>();

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        // Robot má veľa colliderov; každý vyvolá OnTriggerEnter, preto cooldowny.
        var robot = other.GetComponentInParent<RobotAgent>();
        if (robot == null) return;

        if (type == ZoneType.Bonus)
        {
            if (Time.time < bonusReadyAt) return;
            bonusReadyAt = Time.time + cooldown;
            SetVisible(false);
            if (cooldown > 0f) Invoke(nameof(ShowAgain), cooldown);
            Apply(robot, +1f);
        }
        else
        {
            if (trapReadyAt.TryGetValue(robot, out float t) && Time.time < t) return;
            trapReadyAt[robot] = Time.time + Mathf.Max(cooldown, 0.5f);
            Apply(robot, -1f);
        }
    }

    void Apply(RobotAgent robot, float sign)
    {
        if (healthChange != 0f)
        {
            foreach (var zone in robot.GetComponentsInChildren<CollisionZoneBehaviour>())
                zone.ChangeHealth(sign * Mathf.Abs(healthChange));
        }

        // Iba pri tréningu: naučí robota chodiť po bonusy a vyhýbať sa pascám.
        if (Academy.IsInitialized && Academy.Instance.IsCommunicatorOn)
            robot.AddReward(sign * Mathf.Abs(trainingReward));
    }

    void ShowAgain() => SetVisible(true);

    void SetVisible(bool visible)
    {
        if (visual == null) return;
        foreach (var v in visual)
            if (v != null) v.SetActive(visible);
    }

    void OnDisable()
    {
        CancelInvoke();
    }
}