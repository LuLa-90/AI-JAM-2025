using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Iba VZHĽAD robota-škorpióna: animácia Run, animácia Attack zladená so sekerou (ramenom)
/// a žetóny, ktoré vyletia pri zásahu súpera.
///
/// Skript nič nemení na fyzike, HP, senzoroch ani odmenách. Iba ČÍTA stav robota
/// (rýchlosť, uhol ramena, udalosti zásahov z CollisionZoneBehaviour) a podľa neho hýbe
/// vizuálnym modelom a časticami. Validácia ho vypíše ako vlastný skript (varovanie).
///
/// Kam ho dať: na koreň vizuálneho modelu škorpióna (pod robotom, BEZ colliderov,
/// NIE vo vrstve RobotView).
///
/// Režim TriggerOnRelease (predvolený, Run a Attack v jednej vrstve, nebijú sa):
///   parametre:  Speed (Float), Attack (Trigger)
///   Base Layer: stav Run (predvolený), Motion = Run, Speed Multiplier = Speed
///               Any State -> Attack: podmienka Attack, Has Exit Time vypnuté, Duration 0.05,
///                                    Can Transition To Self vypnuté
///               Attack -> Run: Has Exit Time zapnuté (0.9), Duration 0.1
///   Attack sa spustí raz, v momente keď AI pustí medzerník a sekera začne padať.
///
/// Režim FollowArm (animácia presne sleduje sekeru; potrebuje Avatar Mask, inak sa bije s Run):
///   parametre:  Speed (Float), AttackTime (Float)
///   Vrstva 0 "Base Layer": stav Run (predvolený), Motion = Run,
///                          Speed Multiplier = parameter Speed (zaškrtnúť)
///   Vrstva 1 "Attack" (Blending Override, Weight 0, riadi ju skript): jediný stav Attack,
///                          Motion = Attack, Motion Time = parameter AttackTime (zaškrtnúť)
///
/// Attack tak presne sleduje sekeru: kým AI drží medzerník a sekera stúpa, hrá sa prvá časť
/// klipu (napriahnutie). Keď medzerník pustí a sekera padá, dohrá sa druhá časť (úder).
/// </summary>
[DisallowMultipleComponent]
public class ScorpionVisuals : MonoBehaviour
{
    [Header("Animácie")]
    [Tooltip("Animator na modeli škorpióna. Prázdne = nájde sa sám v potomkoch.")]
    public Animator animator;
    public string speedParameter = "Speed";
    [Tooltip("Pri tejto rýchlosti (m/s) beží animácia Run normálnou rýchlosťou.")]
    public float runSpeedForNormalAnim = 1.5f;
    [Tooltip("Najnižšia rýchlosť animácie Run, keď robot stojí (0 = zamrzne).")]
    public float idleAnimSpeed = 0.1f;

    public enum AttackMode { TriggerOnRelease, FollowArm }

    [Header("Attack podľa sekery (ramena)")]
    [Tooltip("TriggerOnRelease: celý klip Attack pri pustení sekery. FollowArm: klip sleduje výšku sekery.")]
    public AttackMode attackMode = AttackMode.TriggerOnRelease;
    public string attackTrigger = "Attack";
    [Tooltip("Najkratší čas medzi dvoma Attack (iba TriggerOnRelease).")]
    public float attackCooldown = 0.5f;
    public string attackTimeParameter = "AttackTime";
    [Tooltip("Index vrstvy Attack v Animator Controlleri.")]
    public int attackLayer = 1;
    [Tooltip("Kde v klipe Attack je sekera najvyššie (0-1). Napr. 0.5 = v polovici klipu.")]
    [Range(0.05f, 0.95f)] public float windupEndsAt = 0.5f;
    [Tooltip("Najkratšie trvanie úderu (s), aby bol vidieť, aj keď sekera spadne okamžite.")]
    public float minStrikeDuration = 0.25f;

    [Tooltip("Zapnuté: rozsah sekery sa zistí sám (pokoj = uhol po štarte, max = najväčšie napriahnutie).")]
    public bool autoCalibrate = true;
    [Tooltip("Ručné nastavenie (autoCalibrate vypnuté): uhol ramena v pokoji. Pozri Live Arm Angle v Play mode.")]
    public float armRestAngle = 0f;
    [Tooltip("Ručné nastavenie: uhol ramena pri plnom napriahnutí.")]
    public float armRaisedAngle = 90f;
    [Tooltip("Iba na čítanie: aktuálny uhol ramena v stupňoch.")]
    public float liveArmAngle;

    [Header("Žetóny pri zásahu")]
    [Tooltip("ParticleSystem so žetónmi (Simulation Space = World, Play On Awake vypnuté, bez Collision modulu).")]
    public ParticleSystem tokenBurst;
    public int minTokens = 8;
    public int maxTokens = 40;
    [Tooltip("Koľko žetónov navyše za jednotku spôsobeného poškodenia.")]
    public float tokensPerDamage = 150f;
    [Tooltip("Menšie zásahy (jemné dotyky) žetóny nespustia.")]
    public float minDamageForTokens = 0.002f;
    public float tokenCooldown = 0.15f;

    RobotAgent robot;
    Rigidbody rb;
    ArmComponent arm;
    readonly List<CollisionZoneBehaviour> zones = new List<CollisionZoneBehaviour>();

    int speedHash, attackTimeHash, attackTriggerHash;
    bool hasSpeed, hasAttackTime, hasAttackTrigger;
    float nextAttackTime;
    float animSpeed, nextTokenTime;

    // kalibrácia sekery
    float calibRest, calibSpan = 20f, calibStartTime;
    bool calibrated;

    // stav útoku
    float peakRaise, attackTime, layerWeight, strikeStartTime, strikeFromTime;
    bool striking;

    RobotAgent enemy;
    float enemyRefreshTime;

    void Awake()
    {
        robot = GetComponentInParent<RobotAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;                          // animácia nesmie hýbať robotom
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            speedHash = Animator.StringToHash(speedParameter);
            attackTimeHash = Animator.StringToHash(attackTimeParameter);
            attackTriggerHash = Animator.StringToHash(attackTrigger);
            foreach (var p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Trigger && p.nameHash == attackTriggerHash) hasAttackTrigger = true;
                if (p.type != AnimatorControllerParameterType.Float) continue;
                if (p.nameHash == speedHash) hasSpeed = true;
                if (p.nameHash == attackTimeHash) hasAttackTime = true;
            }
        }
    }

    void OnEnable()
    {
        if (robot == null) return;
        rb = robot.GetComponent<Rigidbody>();
        arm = robot.GetComponentInChildren<ArmComponent>(true);
        calibrated = false;
        calibStartTime = Time.time;

        // iba počúvame udalosti zásahov vlastných zón; nič v nich nemeníme
        foreach (var zone in robot.GetComponentsInChildren<CollisionZoneBehaviour>(true))
        {
            zone.OnCollision += OnZoneHit;
            zones.Add(zone);
        }
    }

    void OnDisable()
    {
        foreach (var zone in zones)
            if (zone != null) zone.OnCollision -= OnZoneHit;
        zones.Clear();
    }

    void Update()
    {
        if (robot == null || animator == null) return;
        float dt = Time.deltaTime;

        // ---------- Run: rýchlosť animácie podľa rýchlosti robota
        float forwardSpeed = rb != null ? Vector3.Dot(rb.linearVelocity, robot.transform.forward) : 0f;
        float target = Mathf.Max(idleAnimSpeed, Mathf.Abs(forwardSpeed) / Mathf.Max(runSpeedForNormalAnim, 0.01f));
        animSpeed = Mathf.Lerp(animSpeed, target, 1f - Mathf.Exp(-10f * dt));
        if (hasSpeed) animator.SetFloat(speedHash, animSpeed);

        // ---------- Attack podľa sekery
        if (arm == null) return;
        if (attackMode == AttackMode.TriggerOnRelease) UpdateAttackTrigger();
        else UpdateAttack(dt);
    }

    // Celý klip Attack raz, keď sekera začne padať z výšky (AI pustila medzerník).
    void UpdateAttackTrigger()
    {
        float r = RaiseFraction();
        if (r > peakRaise) peakRaise = r;

        if (peakRaise > 0.25f && r < peakRaise - 0.15f)
        {
            if (hasAttackTrigger && Time.time >= nextAttackTime)
            {
                animator.SetTrigger(attackTriggerHash);
                nextAttackTime = Time.time + attackCooldown;
            }
            peakRaise = r;                                     // čaká na ďalšie napriahnutie
        }
        else if (r < 0.05f) peakRaise = r;
    }

    /// <summary>0 = sekera v pokoji, 1 = plne napriahnutá.</summary>
    float RaiseFraction()
    {
        float a = arm.ArmAngle;
        liveArmAngle = a;

        if (!autoCalibrate)
        {
            float span = armRaisedAngle - armRestAngle;
            if (Mathf.Abs(span) < 1f) return 0f;
            return Mathf.Clamp01((a - armRestAngle) / span);
        }

        // pokojový uhol: prvá pol sekunda po štarte (rameno sa usadí)
        if (!calibrated)
        {
            calibRest = a;
            if (Time.time - calibStartTime > 0.5f) calibrated = true;
            return 0f;
        }
        float dev = Mathf.Abs(a - calibRest);
        if (dev > calibSpan) calibSpan = dev;                 // rozsah sa naučí sám pri prvých švihoch
        return Mathf.Clamp01(dev / calibSpan);
    }

    void UpdateAttack(float dt)
    {
        if (!hasAttackTime || attackLayer >= animator.layerCount) return;

        float r = RaiseFraction();

        if (!striking)
        {
            if (r > peakRaise) peakRaise = r;
            else if (r < 0.05f) peakRaise = r;                 // sekera v pokoji

            // napriahnutie: prvá časť klipu podľa výšky sekery
            attackTime = r * windupEndsAt;

            // sekera začala padať z výšky -> úder
            if (peakRaise > 0.25f && r < peakRaise - 0.15f)
            {
                striking = true;
                strikeStartTime = Time.time;
                strikeFromTime = attackTime;
            }
        }
        else
        {
            // úder: druhá časť klipu podľa toho, ako ďaleko sekera spadla,
            // ale nie rýchlejšie než minStrikeDuration (aby bol úder vidieť)
            float byArm = 1f - Mathf.Clamp01(r / Mathf.Max(peakRaise, 0.01f));
            float byTime = Mathf.Clamp01((Time.time - strikeStartTime) / Mathf.Max(minStrikeDuration, 0.01f));
            float k = Mathf.Min(byArm, byTime);
            attackTime = Mathf.Lerp(Mathf.Max(strikeFromTime, windupEndsAt), 1f, k);

            if (k >= 0.999f || (r < 0.05f && byTime >= 1f))
            {
                striking = false;                              // úder dokončený
                peakRaise = r;
            }
            else if (r > peakRaise * (1f - byArm) + 0.15f && byArm < 0.5f)
            {
                striking = false;                              // znova napriahol skôr, než úder skončil
                peakRaise = r;
            }
        }

        bool active = striking || r > 0.05f;
        layerWeight = Mathf.MoveTowards(layerWeight, active ? 1f : 0f, dt / 0.12f);

        animator.SetFloat(attackTimeHash, attackTime);
        animator.SetLayerWeight(attackLayer, layerWeight);
    }

    // Volá CollisionZoneBehaviour po každom zásahu jednej z našich zón.
    void OnZoneHit(object sender, CollisionZoneBehaviour.CollisionEventArgs e)
    {
        if (e.colliderHitName != "Robot" && e.colliderHitName != "RobotArm") return;   // steny a podlaha nie
        if (e.DamageDealt >= minDamageForTokens) EmitTokens(sender as CollisionZoneBehaviour, e.DamageDealt);
    }

    void EmitTokens(CollisionZoneBehaviour zone, float damageDealt)
    {
        if (tokenBurst == null || zone == null || Time.time < nextTokenTime) return;
        nextTokenTime = Time.time + tokenCooldown;

        // miesto zásahu: bod našej zasiahnutej časti najbližšie k súperovi
        Vector3 point = zone.transform.position;
        var col = zone.GetComponent<Collider>();
        var e = FindEnemy();
        if (col != null && e != null) point = col.ClosestPoint(e.transform.position);

        int count = Mathf.Clamp(minTokens + Mathf.RoundToInt(damageDealt * tokensPerDamage), minTokens, maxTokens);
        var p = new ParticleSystem.EmitParams { position = point, applyShapeToPosition = true };
        tokenBurst.Emit(p, count);
    }

    RobotAgent FindEnemy()
    {
        if (Time.time < enemyRefreshTime && enemy != null) return enemy;
        enemyRefreshTime = Time.time + 1f;

        enemy = null;
        float best = float.MaxValue;
        foreach (var other in FindObjectsByType<RobotAgent>(FindObjectsSortMode.None))
        {
            if (other == robot) continue;
            float d = (other.transform.position - robot.transform.position).sqrMagnitude;
            if (d < best) { best = d; enemy = other; }
        }
        return enemy;
    }
}