using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.MLAgents;
using UnityEngine;

/// <summary>Efekty, ktoré môže koleso šťastia vylosovať.</summary>
public enum WheelEffect
{
    // bonusy (zelené)
    Heal,           // okamžite +20 % HP
    Regeneration,   // postupne dopĺňa HP
    SpeedBoost,     // rýchlejšia jazda dopredu
    Shield,         // na pár sekúnd nedostáva poškodenie
    // pasce (červené)
    Stun,           // kolesá zablokované
    Slow,           // spomalenie
    Poison,         // postupne uberá HP
    Dizzy           // robot sa samovoľne točí
}

/// <summary>Čo robia dve (alebo viac) kolies šťastia v jednej aréne.</summary>
public enum WheelGroupMode
{
    Together,   // točia sa naraz, ukážu ten istý efekt, padne jeden predmet
    Alternate   // striedajú sa – každé má vlastný výsledok
}

/// <summary>
/// Koleso šťastia (automat Automat_KolesoStastia). Koleso sa 3 s točí – najprv zrýchľuje, potom spomaľuje,
/// ukazovateľ poskakuje na kolíkoch. Podľa toho, kde zastaví, spadne zhora do arény zelený bonus
/// alebo červená pasca. V aréne môžu byť naraz najviac 4 predmety – potom koleso stojí a čaká.
///
/// Automat daj pod KOREŇ arény, NIE pod objekt Galeria (galéria sa pri tréningu skrýva
/// a koleso by vtedy nefungovalo). Stred arény si skript nájde sám (podľa značiek Home a Guest).
/// Všetko, čo vytvorí, je potomkom arény (pravidlo 6.3, bod 8).
///
/// Pri tréningu dáva aj odmenu (+ za bonus, - za pascu), aby sa robot naučil chodiť
/// po zelené a vyhýbať sa červeným. V turnaji odmena nič nerobí.
///
/// Viac kolies v jednej aréne: riadi ich prvé koleso v Hierarchy (jeho Group Mode platí pre všetky).
/// Together = točia sa naraz a ukážu to isté, Alternate = striedajú sa. V oboch prípadoch padne
/// pri každom točení jeden predmet a limit 4 predmetov platí pre celú arénu.
/// </summary>
[DefaultExecutionOrder(-100)] // štít musí obnoviť HP skôr, než RobotAgent skontroluje vyradenie
public class LuckyWheel : MonoBehaviour
{
    [System.Serializable]
    public class Segment
    {
        public WheelEffect effect;
        [Tooltip("Pravdepodobnosť voči ostatným segmentom (1 = bežná).")]
        [Min(0f)] public float weight = 1f;
    }

    // ------------------------------------------------------------ časti automatu
    [Header("Časti automatu (vyplní ich generátor Kasino → Vytvor koleso šťastia)")]
    [Tooltip("Kotúč kolesa. Točí sa okolo svojej osi Z. Bez collidera.")]
    public Transform wheelVisual;
    [Tooltip("Ukazovateľ hore nad kolesom – pri každom kolíku poskočí.")]
    public Transform pointer;
    [Tooltip("Páka (môže byť prázdne).")]
    public Transform lever;
    public Renderer[] lights = new Renderer[0];
    [Tooltip("Nápis na skrini: v pokoji jeho text, po točení názov efektu (napr. SHIELD!), pri plnej aréne PAUSE.")]
    public TextMeshPro display;

    [Header("Segmenty (v poradí na kolese proti smeru hodín, segment 0 hore)")]
    [Tooltip("Obrázok kolesa musí mať segmenty v rovnakom poradí. Predvolený: Heal, Stun, SpeedBoost, Poison, Shield, Slow.")]
    public List<Segment> segments = new List<Segment>
    {
        new Segment { effect = WheelEffect.Heal },
        new Segment { effect = WheelEffect.Stun },
        new Segment { effect = WheelEffect.SpeedBoost },
        new Segment { effect = WheelEffect.Poison },
        new Segment { effect = WheelEffect.Shield },
        new Segment { effect = WheelEffect.Slow },
    };
    [Tooltip("Uhol kolesa, pri ktorom je segment 0 pod ukazovateľom.")]
    public float segmentZeroAngle = 0f;
    [Tooltip("Koľko kolíkov je na jeden segment (ukazovateľ poskočí na každom).")]
    public int pegsPerSegment = 2;

    [Header("Točenie")]
    public float spinDuration = 3f;
    [Tooltip("Koľko celých otáčok koleso urobí navyše, kým zastaví.")]
    public int extraTurns = 3;
    [Tooltip("Aká časť točenia je zrýchľovanie (zvyšok je spomaľovanie).")]
    [Range(0.05f, 0.6f)] public float accelerationPart = 0.2f;
    public float firstSpinDelay = 3f;
    [Tooltip("Pauza po dopade predmetu pred ďalším točením (s).")]
    public float pauseBetweenSpins = 3f;

    [Header("Padajúci bonus / pasca")]
    [Tooltip("Prefab zeleného bonusu so skriptom ArenaPickup (tag Bonus).")]
    public ArenaPickup buffPrefab;
    [Tooltip("Prefab červenej pasce so skriptom ArenaPickup.")]
    public ArenaPickup debuffPrefab;
    [Tooltip("Polomer okolo stredu arény, kam môže predmet dopadnúť (m). Stena je asi 2,15 m od stredu.")]
    public float spawnRadius = 1.7f;
    [Tooltip("Najmenšia vzdialenosť medzi dvoma predmetmi (m).")]
    public float minDistance = 0.5f;
    public float dropHeight = 4f;
    [Tooltip("Výška stredu predmetu nad podlahou po dopade.")]
    public float floorHeight = 0.15f;
    [Tooltip("Ako dlho predmet leží na zemi, kým zmizne (s).")]
    public float pickupLifetime = 12f;
    [Tooltip("Najviac predmetov naraz v aréne. Keď ich je toľko, koleso sa netočí.")]
    public int maxPickups = 4;

    [Header("Viac kolies v jednej aréne")]
    [Tooltip("Together = všetky kolesá sa točia naraz, ukážu ten istý efekt a padne jeden predmet (symetrické).\n" +
             "Alternate = kolesá sa striedajú, každé má vlastný výsledok.\nPlatí nastavenie prvého kolesa v Hierarchy.")]
    public WheelGroupMode groupMode = WheelGroupMode.Together;

    [Header("Svetlá a zvuk (iba vzhľad)")]
    public Color lightColor = new Color(1f, 0.8f, 0.3f);
    public Color buffColor = new Color(0.2f, 1f, 0.35f);
    public Color debuffColor = new Color(1f, 0.15f, 0.1f);
    [Tooltip("Voliteľné – zdroj zvuku na automate.")]
    public AudioSource audioSource;
    public AudioClip tickSound;
    public AudioClip buffSound;
    public AudioClip debuffSound;

    // ------------------------------------------------------------ efekty
    [Header("Bonusy")]
    [Tooltip("Heal: o koľko sa zvýši HP každej zóny (0.2 = +20 %, max do 100 %).")]
    public float healAmount = 0.2f;
    public float regenPerSecond = 0.04f;
    public float regenDuration = 5f;
    public float speedBoostDuration = 5f;
    public float boostAcceleration = 4f;
    public float boostMaxSpeed = 2.6f;
    public float shieldDuration = 5f;

    [Header("Pasce")]
    public float stunDuration = 2f;
    public float stunBrakeTorque = 5000f;
    public float slowDuration = 4f;
    public float slowDrag = 4f;
    public float poisonPerSecond = 0.03f;
    public float poisonDuration = 4f;
    public float dizzyDuration = 3f;
    public float dizzyAcceleration = 8f;
    public float dizzyMaxSpin = 4f;

    [Header("Tréning (iba keď je pripojený tréner)")]
    public float buffReward = 0.1f;
    public float debuffPenalty = 0.1f;

    // ------------------------------------------------------------ stav
    class ActiveEffect
    {
        public RobotAgent robot;
        public Rigidbody rb;
        public WheelEffect effect;
        public float endTime;
        public CollisionZoneBehaviour[] zones;
        public float[] shieldHp;
        public WheelCollider[] wheels;
        public float[] savedBrake;
    }

    readonly List<ActiveEffect> active = new List<ActiveEffect>();
    readonly List<ArenaPickup> pickups = new List<ArenaPickup>();
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    Transform arena;
    Quaternion wheelBase, pointerBase, leverBase;
    float currentAngle;
    float pointerKick;
    bool spinning, full;
    float flashUntil;
    Color flashColor;
    MaterialPropertyBlock block;
    string idleText = "LUCKY WHEEL";
    Color idleTextColor = new Color(1f, 0.85f, 0.2f);

    /// <summary>Anglický názov efektu – rovnaký ako na kolese.</summary>
    public static string EffectLabel(WheelEffect e)
    {
        switch (e)
        {
            case WheelEffect.Heal: return "HEAL";
            case WheelEffect.Regeneration: return "REGEN";
            case WheelEffect.SpeedBoost: return "SPEED";
            case WheelEffect.Shield: return "SHIELD";
            case WheelEffect.Stun: return "STUN";
            case WheelEffect.Slow: return "SLOW";
            case WheelEffect.Poison: return "POISON";
            default: return "DIZZY";
        }
    }

    public static bool IsBuff(WheelEffect e) =>
        e == WheelEffect.Heal || e == WheelEffect.Regeneration || e == WheelEffect.SpeedBoost || e == WheelEffect.Shield;

    void Awake()
    {
        arena = FindArena();
        block = new MaterialPropertyBlock();
        if (wheelVisual != null) wheelBase = wheelVisual.localRotation;
        if (pointer != null) pointerBase = pointer.localRotation;
        if (lever != null) leverBase = lever.localRotation;
        if (display != null) { idleText = display.text; idleTextColor = display.color; }
        if (lights == null) lights = new Renderer[0];

        // upozornenie, ak je automat omylom pod galériou (tá sa pri tréningu skrýva)
        foreach (var m in GetComponentsInParent<MonoBehaviour>(true))
            if (m != null && m.GetType().Name == "KasinoSkryPriTreningu")
            {
                Debug.LogWarning("[Kasino] Koleso šťastia je pod objektom, ktorý sa pri tréningu skrýva (Galeria). " +
                                 "Pri tréningu by nepadali bonusy – presuň automat priamo pod koreň arény.", this);
                break;
            }
    }

    /// <summary>Koreň arény = najbližší nadradený objekt, ktorý obsahuje značky Home a Guest.</summary>
    Transform FindArena()
    {
        for (var t = transform.parent; t != null; t = t.parent)
            if (t.GetComponentsInChildren<Turnaj.SpawnPoint>(true).Length >= 2) return t;
        return transform.root;
    }

    void OnEnable()
    {
        StartCoroutine(Loop());
        StartCoroutine(Lights());
    }

    void OnDisable()
    {
        StopAllCoroutines();
        spinning = false;
        full = false;
        // nič nesmie ostať zablokované, keď aréna zmizne (koniec kola)
        for (int i = active.Count - 1; i >= 0; i--) End(active[i]);
        active.Clear();
        SetDisplay(idleText, idleTextColor);
    }

    private void Start()
    {
        audioSource = GetComponent<AudioSource>();
    }

    // ------------------------------------------------------------ točenie a spawn
    IEnumerator Loop()
    {
        // počkáme, kým sa zapnú všetky kolesá v aréne; riadi ich prvé koleso v Hierarchy,
        // ostatné len čakajú, kým ich zavolá (alebo kým prvé nezmizne – potom prevezmú riadenie)
        yield return null;
        while (FindGroup()[0] != this) yield return new WaitForSeconds(0.5f);

        yield return new WaitForSeconds(firstSpinDelay);
        int turn = 0;
        while (true)
        {
            pickups.RemoveAll(p => p == null);
            bool isFull = pickups.Count >= maxPickups;
            var group = FindGroup();
            foreach (var w in group) w.SetFull(isFull);

            if (segments.Count > 0 && !isFull)
            {
                int index = PickSegment();
                float jitter = Random.Range(-0.35f, 0.35f);   // trochu mimo stredu segmentu, na všetkých kolesách rovnako
                var effect = segments[index].effect;

                if (groupMode == WheelGroupMode.Together)
                {
                    foreach (var w in group) if (w != this) w.StartCoroutine(w.Spin(index, jitter));
                    yield return Spin(index, jitter);
                    SpawnPickup(effect);
                    foreach (var w in group) w.StartCoroutine(w.ShowResult(effect));
                }
                else
                {
                    var w = group[turn % group.Length];
                    turn++;
                    w.StartCoroutine(w.Spin(index, jitter));
                    yield return null;
                    while (w != null && w.isActiveAndEnabled && w.spinning) yield return null;
                    SpawnPickup(effect);
                    if (w != null && w.isActiveAndEnabled) w.StartCoroutine(w.ShowResult(effect));
                }
                yield return new WaitForSeconds(pauseBetweenSpins);
            }
            else
            {
                yield return new WaitForSeconds(0.25f); // čakáme, kým niekto predmet zoberie alebo zmizne
            }
        }
    }

    /// <summary>Všetky zapnuté kolesá v tejto aréne v poradí z Hierarchy (prvé riadi ostatné).</summary>
    LuckyWheel[] FindGroup()
    {
        var group = new List<LuckyWheel>();
        if (arena != null)
            foreach (var w in arena.GetComponentsInChildren<LuckyWheel>())
                if (w.isActiveAndEnabled) group.Add(w);
        if (!group.Contains(this)) group.Insert(0, this);
        return group.ToArray();
    }

    void SetFull(bool value)
    {
        if (full == value) return;
        full = value;
        if (spinning) return;
        if (full) SetDisplay("PAUSE", new Color(1f, 0.6f, 0.1f));
        else SetDisplay(idleText, idleTextColor);
    }

    int PickSegment()
    {
        float total = 0f;
        foreach (var s in segments) total += s.weight;
        float r = Random.value * total;
        for (int i = 0; i < segments.Count; i++)
        {
            r -= segments[i].weight;
            if (r <= 0f) return i;
        }
        return segments.Count - 1;
    }

    IEnumerator Spin(int index, float jitter)
    {
        spinning = true;
        SetDisplay(idleText, idleTextColor);
        StartCoroutine(PullLever());

        int count = Mathf.Max(1, segments.Count);
        float seg = 360f / count;
        // cieľ: vybraný segment pod ukazovateľom (trochu mimo stredu, aby to nevyzeralo nastavené)
        float target = segmentZeroAngle - (index % count) * seg + jitter * seg;
        float start = currentAngle;
        // točíme v smere hodinových ručičiek (uhol klesá)
        float end = start - (extraTurns * 360f + Mathf.Repeat(start - target, 360f));

        float pegStep = seg / Mathf.Max(1, pegsPerSegment);
        int lastPeg = Mathf.FloorToInt(start / pegStep);

        for (float t = 0f; t < spinDuration; t += Time.deltaTime)
        {
            float angle = Mathf.Lerp(start, end, Profile(t / spinDuration));
            SetWheelAngle(angle);
            int peg = Mathf.FloorToInt(angle / pegStep);
            if (peg != lastPeg)
            {
                lastPeg = peg;
                Tick();
            }
            yield return null;
        }

        currentAngle = Mathf.Repeat(end, 360f);
        SetWheelAngle(currentAngle);
        spinning = false;
    }

    /// <summary>
    /// Priebeh točenia 0..1: rýchlosť najprv rovnomerne rastie (zrýchľovanie),
    /// potom plynulo klesá až na nulu (spomaľovanie) – ako skutočné koleso šťastia.
    /// </summary>
    float Profile(float u)
    {
        u = Mathf.Clamp01(u);
        float a = accelerationPart;
        float total = a / 2f + (1f - a) / 3f;
        if (u < a) return (u * u / (2f * a)) / total;
        float zvysok = (1f - u) / (1f - a);
        return (a / 2f + (1f - a) / 3f * (1f - zvysok * zvysok * zvysok)) / total;
    }

    void SetWheelAngle(float angle)
    {
        if (wheelVisual != null) wheelVisual.localRotation = wheelBase * Quaternion.AngleAxis(angle, Vector3.forward);
    }

    void Tick()
    {
        pointerKick = 24f; // kolík odstrčí ukazovateľ, ten sa potom vráti
        if (audioSource != null && tickSound != null) audioSource.PlayOneShot(tickSound, 0.5f);
    }

    IEnumerator PullLever()
    {
        if (lever == null) yield break;
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            lever.localRotation = leverBase * Quaternion.Euler(Mathf.Lerp(0f, -55f, t / 0.2f), 0f, 0f);
            yield return null;
        }
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            lever.localRotation = leverBase * Quaternion.Euler(Mathf.Lerp(-55f, 0f, t / 0.35f), 0f, 0f);
            yield return null;
        }
        lever.localRotation = leverBase;
    }

    IEnumerator ShowResult(WheelEffect effect)
    {
        bool buff = IsBuff(effect);
        flashColor = buff ? buffColor : debuffColor;
        flashUntil = Time.time + 1.5f;
        SetDisplay(EffectLabel(effect) + "!", flashColor);
        var clip = buff ? buffSound : debuffSound;
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        yield return new WaitForSeconds(2f);
        if (!spinning && !full) SetDisplay(idleText, idleTextColor);
    }

    void SetDisplay(string text, Color color)
    {
        if (display == null) return;
        display.text = text;
        display.color = color;
    }

    IEnumerator Lights()
    {
        int step = 0;
        while (true)
        {
            bool flash = Time.time < flashUntil;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                bool on;
                Color c = lightColor;
                if (flash) { on = step % 2 == 0; c = flashColor; }      // výsledok: všetky blikajú farbou
                else if (spinning) on = (i + step) % 3 == 0;            // točenie: rýchle bežiace svetlá
                else if (full) { on = true; c = lightColor * 0.35f; }    // plno: svietia slabo
                else on = (i + step) % 2 == 0;                           // čakanie: pomalé bežiace svetlá
                block.SetColor(EmissionId, on ? c * 4f : c * 0.2f);
                lights[i].SetPropertyBlock(block);
            }
            step++;
            yield return new WaitForSeconds(flash ? 0.12f : (spinning ? 0.06f : 0.4f));
        }
    }

    void SpawnPickup(WheelEffect effect)
    {
        var prefab = IsBuff(effect) ? buffPrefab : debuffPrefab;
        if (prefab == null || arena == null) return;

        // náhodné miesto v aréne, nie príliš blízko iných predmetov
        Vector2 r = Random.insideUnitCircle * spawnRadius;
        for (int pokus = 0; pokus < 10; pokus++)
        {
            bool blizko = false;
            foreach (var p in pickups)
            {
                if (p == null) continue;
                Vector3 lp = arena.InverseTransformPoint(p.LandingPoint);
                if (new Vector2(lp.x - r.x, lp.z - r.y).magnitude < minDistance) { blizko = true; break; }
            }
            if (!blizko) break;
            r = Random.insideUnitCircle * spawnRadius;
        }

        Vector3 landing = arena.TransformPoint(new Vector3(r.x, floorHeight, r.y));
        var pickup = Instantiate(prefab, arena);          // potomok arény (pravidlo 6.3, bod 8)
        pickup.Init(this, effect, landing, dropHeight, pickupLifetime);
        pickups.Add(pickup);
    }

    // ------------------------------------------------------------ zobratie predmetu
    public void Remove(ArenaPickup pickup)
    {
        pickups.Remove(pickup);
    }

    public void Collect(ArenaPickup pickup, RobotAgent robot)
    {
        Remove(pickup);
        Apply(robot, pickup.Effect);

        if (Academy.IsInitialized && Academy.Instance.IsCommunicatorOn)
            robot.AddReward(IsBuff(pickup.Effect) ? buffReward : -debuffPenalty);
    }

    void Apply(RobotAgent robot, WheelEffect effect)
    {
        var zones = robot.GetComponentsInChildren<CollisionZoneBehaviour>();

        if (effect == WheelEffect.Heal)
        {
            foreach (var z in zones) z.ChangeHealth(healAmount);   // ChangeHealth nedovolí viac než 100 %
            return;
        }

        // rovnaký efekt na tom istom robotovi len predĺži trvanie
        var existing = active.Find(a => a.robot == robot && a.effect == effect);
        float duration = Duration(effect);
        if (existing != null)
        {
            existing.endTime = Time.time + duration;
            return;
        }

        var e = new ActiveEffect
        {
            robot = robot,
            rb = robot.GetComponent<Rigidbody>(),
            effect = effect,
            endTime = Time.time + duration,
            zones = zones,
        };

        if (effect == WheelEffect.Shield)
        {
            e.shieldHp = new float[zones.Length];
            for (int i = 0; i < zones.Length; i++) e.shieldHp[i] = zones[i].CurrentHealth;
        }
        else if (effect == WheelEffect.Stun)
        {
            e.wheels = robot.GetComponentsInChildren<WheelCollider>();
            e.savedBrake = new float[e.wheels.Length];
            for (int i = 0; i < e.wheels.Length; i++)
            {
                e.savedBrake[i] = e.wheels[i].brakeTorque;
                e.wheels[i].brakeTorque = stunBrakeTorque;
            }
        }

        active.Add(e);
    }

    float Duration(WheelEffect effect)
    {
        switch (effect)
        {
            case WheelEffect.Regeneration: return regenDuration;
            case WheelEffect.SpeedBoost: return speedBoostDuration;
            case WheelEffect.Shield: return shieldDuration;
            case WheelEffect.Stun: return stunDuration;
            case WheelEffect.Slow: return slowDuration;
            case WheelEffect.Poison: return poisonDuration;
            case WheelEffect.Dizzy: return dizzyDuration;
            default: return 0f;
        }
    }

    void End(ActiveEffect e)
    {
        if (e.effect == WheelEffect.Stun && e.wheels != null)
        {
            for (int i = 0; i < e.wheels.Length; i++)
                if (e.wheels[i] != null) e.wheels[i].brakeTorque = e.savedBrake[i];
        }
    }

    // ------------------------------------------------------------ priebeh efektov
    void Update()
    {
        // ukazovateľ sa po náraze kolíka pruží späť
        pointerKick *= Mathf.Exp(-14f * Time.deltaTime);
        if (pointer != null) pointer.localRotation = pointerBase * Quaternion.Euler(0f, 0f, pointerKick);

        // štít: vráti HP stratené počas trvania (beží pred kontrolou vyradenia v RobotAgent)
        foreach (var e in active)
        {
            if (e.effect != WheelEffect.Shield || e.robot == null) continue;
            for (int i = 0; i < e.zones.Length; i++)
            {
                var z = e.zones[i];
                if (z == null) continue;
                if (z.CurrentHealth < e.shieldHp[i]) z.ChangeHealth(e.shieldHp[i] - z.CurrentHealth);
                else e.shieldHp[i] = z.CurrentHealth;
            }
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        for (int n = active.Count - 1; n >= 0; n--)
        {
            var e = active[n];
            if (e.robot == null || Time.time >= e.endTime)
            {
                End(e);
                active.RemoveAt(n);
                continue;
            }

            var rb = e.rb;
            Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
            v.y = 0f;

            switch (e.effect)
            {
                case WheelEffect.Regeneration:
                    foreach (var z in e.zones) if (z != null) z.ChangeHealth(regenPerSecond * dt);
                    break;

                case WheelEffect.Poison:
                    foreach (var z in e.zones) if (z != null) z.ChangeHealth(-poisonPerSecond * dt);
                    break;

                case WheelEffect.SpeedBoost:
                    if (rb == null) break;
                    Vector3 fwd = e.robot.transform.forward;
                    if (Vector3.Dot(v, fwd) > 0.1f && v.magnitude < boostMaxSpeed)
                        rb.AddForce(fwd * boostAcceleration, ForceMode.Acceleration);
                    break;

                case WheelEffect.Slow:
                    if (rb != null) rb.AddForce(-v * slowDrag, ForceMode.Acceleration);
                    break;

                case WheelEffect.Dizzy:
                    if (rb != null && Mathf.Abs(rb.angularVelocity.y) < dizzyMaxSpin)
                        rb.AddTorque(Vector3.up * dizzyAcceleration, ForceMode.Acceleration);
                    break;

                case WheelEffect.Stun:
                    // brzda je nastavená pri začiatku, pre istotu ju drží
                    foreach (var w in e.wheels) if (w != null) w.brakeTorque = stunBrakeTorque;
                    break;
            }
        }
    }
}
