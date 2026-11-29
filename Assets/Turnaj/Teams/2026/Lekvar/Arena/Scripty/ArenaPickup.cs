using UnityEngine;

/// <summary>
/// Bonus alebo pasca, ktorú vytvorí LuckyWheel. Spadne zhora na miesto v aréne,
/// chvíľu leží a zmizne. Robot, ktorý sa jej dotkne, dostane efekt.
///
/// Prefaby (Bonus_Zeleny a Pasca_Cervena) postaví generátor Kasino → Vytvor koleso šťastia:
///  - koreň: SphereCollider so zapnutým Is Trigger + tento skript.
///           Zelený bonus má tag "Bonus" (vidia ho aj ProximityRays). Červená pasca je bez tagu.
///  - potomok vo vrstve RobotView: guľa s materiálom z VisionPalette (BrightGreen / BrightRed),
///           vnútri triggera. Toto vidí kamera robota.
///  - potomok „Vzhlad“: žetón s ikonkou efektu pre divákov, bez colliderov.
/// Žiadny pevný collider ani Rigidbody (pravidlo 6.3, bod 3).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ArenaPickup : MonoBehaviour
{
    public WheelEffect Effect { get; private set; }

    /// <summary>Miesto, kam predmet dopadne (alebo už leží).</summary>
    public Vector3 LandingPoint => landing;

    [Tooltip("Ako rýchlo sa predmet točí, kým leží (iba vzhľad).")]
    public float idleSpin = 90f;

    [Tooltip("Ikonky efektu – Quad-y s materiálom z KolesoStastia_Ikony.png (mriežka 4 × 2 v poradí WheelEffect). Voliteľné.")]
    public Renderer[] icons = new Renderer[0];

    static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    LuckyWheel wheel;
    Vector3 startPos, landing;
    float fallTime, t, dieAt;
    bool landed, taken;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    public void Init(LuckyWheel owner, WheelEffect effect, Vector3 landingPoint, float dropHeight, float lifetime)
    {
        wheel = owner;
        Effect = effect;
        landing = landingPoint;
        startPos = landingPoint + Vector3.up * Mathf.Max(dropHeight, 0.01f);
        transform.position = startPos;
        fallTime = Mathf.Sqrt(2f * Mathf.Max(dropHeight, 0.01f) / 9.81f);   // voľný pád
        dieAt = Time.time + fallTime + lifetime;
        GetComponent<Collider>().isTrigger = true;
        ShowIcon(effect);
    }

    /// <summary>Na žetóne ukáže ikonku vylosovaného efektu (políčko z mriežky 4 × 2).</summary>
    void ShowIcon(WheelEffect effect)
    {
        if (icons == null || icons.Length == 0) return;
        int i = (int)effect;
        var blok = new MaterialPropertyBlock();
        blok.SetVector(BaseMapST, new Vector4(0.25f, 0.5f, (i % 4) * 0.25f, i < 4 ? 0.5f : 0f));
        foreach (var r in icons)
            if (r != null) r.SetPropertyBlock(blok);
    }

    void Update()
    {
        if (!landed)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fallTime);
            transform.position = Vector3.Lerp(startPos, landing, k * k);    // zrýchľuje ako pri páde
            if (k >= 1f) landed = true;
        }
        else
        {
            transform.Rotate(0f, idleSpin * Time.deltaTime, 0f, Space.World);
        }

        if (Time.time >= dieAt) Despawn();
    }

    void OnTriggerEnter(Collider other)
    {
        if (taken || wheel == null) return;
        var robot = other.GetComponentInParent<RobotAgent>();
        if (robot == null) return;

        taken = true;
        wheel.Collect(this, robot);
        Destroy(gameObject);
    }

    void Despawn()
    {
        if (taken) return;
        taken = true;
        if (wheel != null) wheel.Remove(this);
        Destroy(gameObject);
    }
}
