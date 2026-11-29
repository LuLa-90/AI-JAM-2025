using System.Collections;
using Turnaj;
using UnityEngine;
[DisallowMultipleComponent]
public class ArenaAudio : MonoBehaviour
{
    [Header("Hudba počas kola")]
    public AudioClip music;                              // music_round
    [Range(0f, 1f)] public float musicVolume = 0.3f;
    public float musicFadeIn = 1.5f;
    public float musicFadeOut = 2f;
    [Tooltip("Hudba začne už pri medzerníku (odpočet). Vypnuté = až pri FIGHT!!")]
    public bool startOnRoundBegin = true;

    [Header("Koleso šťastia")]
    public LuckyWheel wheel;
    public AudioClip wheelSpinSfx;                      
    public AudioClip[] wheelSpinVoice;                   
    public AudioClip jackpotSfx;                         
    public AudioClip[] buffVoice;                        
    public AudioClip buzzerSfx;                          
    public AudioClip[] debuffVoice;                   
    [Tooltip("Hlas pri kolese iba raz za toľko sekúnd, aby nerušil.")]
    public float wheelVoiceCooldown = 15f;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;
    [Range(0f, 1f)] public float voiceVolume = 1f;

    [Header("Test")]
    public bool testWithoutTournament = false;

    TournamentManager manager;
    AudioSource musicSource, sfxSource, voiceSource;
    Coroutine fade;
    float nextWheelVoice;
    bool roundActive;
    RobotAgent[] robots;

    void Awake()
    {
        if (wheel == null) wheel = GetComponentInChildren<LuckyWheel>();
        musicSource = gameObject.AddComponent<AudioSource>();
        sfxSource = gameObject.AddComponent<AudioSource>();
        voiceSource = gameObject.AddComponent<AudioSource>();
        foreach (var s in new[] { musicSource, sfxSource, voiceSource })
        {
            s.playOnAwake = false;
            s.spatialBlend = 0f;
        }
        musicSource.loop = true;
        musicSource.clip = music;
    }

    void OnEnable()
    {
        manager = FindAnyObjectByType<TournamentManager>();
        if (manager != null)
        {
            manager.OnRoundBegin.AddListener(HandleRoundBegin);
            manager.OnFightStarted.AddListener(HandleFightStarted);
        }
        else if (testWithoutTournament)
        {
            StartRound();
        }

    }




    void OnDisable()
    {
        if (manager != null)
        {
            manager.OnRoundBegin.RemoveListener(HandleRoundBegin);
            manager.OnFightStarted.RemoveListener(HandleFightStarted);
        }
        UnhookRobots();
    }

    bool Enabled => manager != null || testWithoutTournament;

    // ------------------------------------------------------------ hudba
    void HandleRoundBegin()
    {
        if (startOnRoundBegin) StartRound();
    }

    void HandleFightStarted()
    {
        if (!roundActive) StartRound();
    }

    void StartRound()
    {
        roundActive = true;
        HookRobots();
        if (music == null) return;
        if (!musicSource.isPlaying) { musicSource.volume = 0f; musicSource.Play(); }
        FadeTo(musicVolume, musicFadeIn);
    }

    // Každý koniec kola (knockout aj čas) prechádza cez OnRobotDie.
    void HandleRobotDie(object s, System.EventArgs e)
    {
        if (!roundActive) return;
        roundActive = false;
        UnhookRobots();
        FadeTo(0f, musicFadeOut, stopAfter: true);
    }

    void HookRobots()
    {
        UnhookRobots();
        robots = FindObjectsByType<RobotAgent>(FindObjectsSortMode.None);
        foreach (var r in robots) r.OnRobotDie += HandleRobotDie;
    }

    void UnhookRobots()
    {
        if (robots == null) return;
        foreach (var r in robots) if (r != null) r.OnRobotDie -= HandleRobotDie;
        robots = null;
    }

    void FadeTo(float target, float time, bool stopAfter = false)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Fade(target, time, stopAfter));
    }

    IEnumerator Fade(float target, float time, bool stopAfter)
    {
        float start = musicSource.volume;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            musicSource.volume = Mathf.Lerp(start, target, t / Mathf.Max(time, 0.01f));
            yield return null;
        }
        musicSource.volume = target;
        if (stopAfter) musicSource.Stop();
    }

    // ------------------------------------------------------------ koleso
    void HandleSpinStarted()
    {
        if (!Enabled) return;
        if (wheelSpinSfx != null) sfxSource.PlayOneShot(wheelSpinSfx, sfxVolume);
        Voice(wheelSpinVoice);
    }

    void HandleSpinFinished(WheelEffect effect)
    {
        if (!Enabled) return;
        bool buff = LuckyWheel.IsBuff(effect);
        var sfx = buff ? jackpotSfx : buzzerSfx;
        if (sfx != null) sfxSource.PlayOneShot(sfx, sfxVolume);
        Voice(buff ? buffVoice : debuffVoice);
    }

    void Voice(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0 || Time.time < nextWheelVoice || voiceSource.isPlaying) return;
        var clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;
        voiceSource.PlayOneShot(clip, voiceVolume);
        nextWheelVoice = Time.time + wheelVoiceCooldown;
    }
}