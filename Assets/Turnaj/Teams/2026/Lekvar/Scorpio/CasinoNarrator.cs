using System.Collections;
using Turnaj;
using UnityEngine;

/// <summary>
/// Kasínový narátor robota („The House“). Iba prehráva zvuky, nič nemení na fyzike, HP ani pravidlách.
/// Počúva udalosti turnaja (OnFightStarted, OnBreak), udalosti robotov (pád, prevrátenie, koniec kola)
/// a zásahy vlastných zón (CollisionZoneBehaviour.OnCollision).
///
/// Kam ho dať: na vizuálny model robota (pod robotom, bez colliderov). Skript si sám pridá dva AudioSource.
/// Narátor tak hrá vo všetkých troch arénach.
///
/// Mimo turnajovej scény (tréning, validácia) je ticho. Na skúšku zapni "Test Without Tournament".
/// Hlasy turnaja ("Round 1... FIGHT!", "Lack of Action, Fight!", "hahaha") sa neprekrývajú,
/// lebo repliky prídu s oneskorením.
/// </summary>
[DisallowMultipleComponent]
public class CasinoNarrator : MonoBehaviour
{
    [Header("Repliky (náhodne sa vyberie jedna)")]
    public AudioClip[] fightStart;      // fight_1, fight_2
    public AudioClip[] bigHit;          // hit_1..3
    public AudioClip[] enemyDown;       // enemy_down_1, 2
    public AudioClip[] selfDown;        // self_down
    public AudioClip[] breakLine;       // break
    public AudioClip[] roundWon;        // ko
    [Tooltip("Voliteľné, keď náš robot kolo prehrá.")]
    public AudioClip[] roundLost;

    [Header("Zvukové efekty")]
    [Tooltip("Žetóny pri každom poriadnom zásahu (sfx_chips).")]
    public AudioClip[] hitSfx;

    [Header("Oneskorenia (aby sa neprekrývali s hlasom turnaja)")]
    public float fightDelay = 1.0f;
    public float breakDelay = 3.5f;
    public float roundEndDelay = 2.0f;

    [Header("Ako často")]
    [Tooltip("Najmenší čas medzi dvoma replikami (s).")]
    public float voiceCooldown = 4f;
    [Tooltip("Zásah musí spôsobiť aspoň toľko poškodenia, aby narátor prehovoril.")]
    public float bigHitDamage = 0.03f;
    [Range(0f, 1f)] public float bigHitChance = 0.6f;
    public float sfxMinDamage = 0.002f;
    public float sfxCooldown = 0.25f;

    [Header("Hlasitosť")]
    [Range(0f, 1f)] public float voiceVolume = 1f;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    [Header("Test")]
    [Tooltip("Hrá aj bez turnajovej scény (napr. v TrainingScene na vyskúšanie). Pred odovzdaním vypni.")]
    public bool testWithoutTournament = false;

    RobotAgent robot, enemy;
    TournamentManager manager;
    AudioSource voice, sfx;
    bool fightActive;
    float nextVoiceTime, nextSfxTime;
    int currentPriority;
    CollisionZoneBehaviour[] zones;

    void Awake()
    {
        robot = GetComponentInParent<RobotAgent>();
        voice = gameObject.AddComponent<AudioSource>();
        sfx = gameObject.AddComponent<AudioSource>();
        foreach (var src in new[] { voice, sfx })
        {
            src.playOnAwake = false;
            src.spatialBlend = 0f;   // narátor je „všade“, nie 3D zvuk v aréne
        }
    }

    void OnEnable()
    {
        manager = FindAnyObjectByType<TournamentManager>();   // mimo turnajovej scény je null
        if (manager != null)
        {
            manager.OnRoundBegin.AddListener(HandleRoundBegin);
            manager.OnFightStarted.AddListener(HandleFightStarted);
            manager.OnBreak.AddListener(HandleBreak);
        }
        else if (testWithoutTournament)
        {
            fightActive = true;
            Invoke(nameof(FindEnemy), 1f);
        }

        if (robot != null)
        {
            robot.OnRobotDie += HandleSelfDie;
            robot.OnRobotRespawn += HandleSelfRespawn;
            zones = robot.GetComponentsInChildren<CollisionZoneBehaviour>(true);
            foreach (var z in zones) z.OnCollision += HandleHit;
        }
    }

    void OnDisable()
    {
        if (manager != null)
        {
            manager.OnRoundBegin.RemoveListener(HandleRoundBegin);
            manager.OnFightStarted.RemoveListener(HandleFightStarted);
            manager.OnBreak.RemoveListener(HandleBreak);
        }
        if (robot != null)
        {
            robot.OnRobotDie -= HandleSelfDie;
            robot.OnRobotRespawn -= HandleSelfRespawn;
        }
        if (zones != null)
            foreach (var z in zones) if (z != null) z.OnCollision -= HandleHit;
        SetEnemy(null);
        StopAllCoroutines();
        CancelInvoke();
    }

    bool Enabled => manager != null || testWithoutTournament;

    // ------------------------------------------------------------ turnaj
    void HandleRoundBegin()
    {
        fightActive = false;
        FindEnemy();
    }

    void HandleFightStarted()
    {
        fightActive = true;
        FindEnemy();
        StartCoroutine(PlayLater(fightStart, fightDelay, 3));
    }

    void HandleBreak()
    {
        if (fightActive) StartCoroutine(PlayLater(breakLine, breakDelay, 2));
    }

    // ------------------------------------------------------------ roboty
    void HandleSelfDie(object s, System.EventArgs e)
    {
        if (!fightActive) return;
        fightActive = false;                                   // koniec kola: prehrali sme
        StartCoroutine(PlayLater(roundLost, roundEndDelay, 4));
    }

    void HandleEnemyDie(object s, System.EventArgs e)
    {
        if (!fightActive) return;
        fightActive = false;                                   // koniec kola: vyhrali sme
        StartCoroutine(PlayLater(roundWon, roundEndDelay, 4));
    }

    // Respawn počas boja = pád z arény alebo prevrátenie (pri konci kola je už fightActive false).
    void HandleSelfRespawn(object s, System.EventArgs e)
    {
        if (fightActive) Play(selfDown, 2);
    }

    void HandleEnemyRespawn(object s, System.EventArgs e)
    {
        if (fightActive) Play(enemyDown, 2);
    }

    void HandleHit(object s, CollisionZoneBehaviour.CollisionEventArgs e)
    {
        if (!Enabled || !fightActive) return;
        if (e.colliderHitName != "Robot" && e.colliderHitName != "RobotArm") return;

        if (e.DamageDealt >= sfxMinDamage && Time.time >= nextSfxTime && hitSfx != null && hitSfx.Length > 0)
        {
            sfx.PlayOneShot(hitSfx[Random.Range(0, hitSfx.Length)], sfxVolume);
            nextSfxTime = Time.time + sfxCooldown;
        }

        if (e.DamageDealt >= bigHitDamage && Random.value < bigHitChance)
            Play(bigHit, 1);
    }

    void FindEnemy()
    {
        if (robot == null) return;
        RobotAgent best = null;
        float bestDist = float.MaxValue;
        foreach (var other in FindObjectsByType<RobotAgent>(FindObjectsSortMode.None))
        {
            if (other == robot) continue;
            float d = (other.transform.position - robot.transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = other; }
        }
        SetEnemy(best);
    }

    void SetEnemy(RobotAgent newEnemy)
    {
        if (enemy == newEnemy) return;
        if (enemy != null)
        {
            enemy.OnRobotDie -= HandleEnemyDie;
            enemy.OnRobotRespawn -= HandleEnemyRespawn;
        }
        enemy = newEnemy;
        if (enemy != null)
        {
            enemy.OnRobotDie += HandleEnemyDie;
            enemy.OnRobotRespawn += HandleEnemyRespawn;
        }
    }

    // ------------------------------------------------------------ prehrávanie
    IEnumerator PlayLater(AudioClip[] clips, float delay, int priority)
    {
        yield return new WaitForSeconds(delay);
        Play(clips, priority, ignoreCooldown: true);
    }

    /// <summary>Priorita: 1 zásah, 2 pád/break, 3 štart, 4 koniec kola. Vyššia preruší nižšiu.</summary>
    void Play(AudioClip[] clips, int priority, bool ignoreCooldown = false)
    {
        if (!Enabled || clips == null || clips.Length == 0) return;
        if (!ignoreCooldown && Time.time < nextVoiceTime) return;
        if (voice.isPlaying && priority <= currentPriority) return;

        var clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        voice.Stop();
        voice.clip = clip;
        voice.volume = voiceVolume;
        voice.Play();
        currentPriority = priority;
        nextVoiceTime = Time.time + Mathf.Max(voiceCooldown, clip.length);
    }
}
