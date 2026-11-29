using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// Animácia 3D rulety pod sklenenou podlahou (Kasino → Vytvor 3D ruletu pod sklom).
/// Rotor sa pomaly točí, guľôčka obieha po dráhe opačným smerom, spomalí, spadne do jamky,
/// chvíľu sa vezie s rotorom a potom ide znova.
/// Je to iba ozdoba: nemá collider, nič nespawnuje a pri tréningu (ML-Agents) sa sama vypne.
/// Spodné polia (obnova podlahy) používa generátor pri príkaze Kasino → Odstráň 3D ruletu.
/// </summary>
public class KasinoRuleta : MonoBehaviour
{
    [Header("Diely (vyplní generátor)")]
    public Transform rotor;
    public Transform gulicka;

    [Header("Rotor")]
    [Tooltip("Rýchlosť rotora v stupňoch za sekundu (proti smeru hodinových ručičiek).")]
    public float rychlostRotora = 35f;

    [Header("Guľôčka")]
    [Tooltip("Rýchlosť pri vrhu v stupňoch za sekundu (v smere hodinových ručičiek).")]
    public float startovaRychlost = 620f;
    [Tooltip("Ako rýchlo guľôčka na dráhe spomaľuje (väčšie číslo = dlhšie obieha).")]
    public float spomalenie = 4f;
    [Tooltip("Keď guľôčka spomalí pod túto rýchlosť (°/s), spadne z dráhy do jamiek.")]
    public float rychlostPadu = 170f;
    public float trvaniePadu = 1.6f;
    public float casVJamke = 4f;
    public float trvanieNavratu = 0.9f;

    [Header("Rozmery (vyplní generátor)")]
    public float polomerGulicky = 0.02f;
    public float polomerDrahy = 1f;
    public float polomerJamiek = 0.6f;
    public int pocetJamiek = 37;
    [Tooltip("Uhol (v stupňoch) hranice prvej jamky v súradniciach rotora.")]
    public float uholNuly = 94.86f;
    [Tooltip("Výška povrchu misy podľa polomeru, od dráhy po jamky.")]
    public Vector2[] profilPadu = new Vector2[0];

    [Header("Tréning")]
    public bool vypnutPriTreningu = true;

    // ---- obnova podlahy (vyplní a používa generátor, ručne nemeniť)
    [HideInInspector] public MeshFilter podlaha;
    [HideInInspector] public Mesh podlahaPovodna;
    [HideInInspector] public MeshRenderer arenaMain;
    [HideInInspector] public int skrytySlot = -1;
    [HideInInspector] public Material skrytyMaterial;
    [HideInInspector] public Renderer znacka;

    enum Faza { Obeh, Pad, Jamka, Navrat }

    Faza faza;
    float cas;                 // čas od začiatku fázy
    float uholRotora;          // stupne, proti smeru hodín
    float uholGulicky;         // stupne, vzhľadom na ruletu (neotáča sa s rotorom)
    float uholVRotore;         // poloha guľôčky v jamke (súradnice rotora)
    bool cielZvoleny;
    float relStart, relCiel, relRychlost, casCiela;

    void Start()
    {
        uholRotora = Random.Range(0f, 360f);
        uholGulicky = Random.Range(0f, 360f);
        ZacniObeh();
    }

    void Update()
    {
        // pri tréningu nič nerobíme – je to iba ozdoba
        if (vypnutPriTreningu && Academy.IsInitialized && Academy.Instance.IsCommunicatorOn)
        {
            enabled = false;
            return;
        }
        if (rotor == null || gulicka == null) return;

        float dt = Time.deltaTime;
        uholRotora = Mathf.Repeat(uholRotora + rychlostRotora * dt, 360f);
        rotor.localRotation = Quaternion.Euler(0f, -uholRotora, 0f);   // kladný uhol okolo Y = v smere hodín
        cas += dt;

        float r = polomerDrahy, y;
        switch (faza)
        {
            case Faza.Obeh:
            {
                float w = -startovaRychlost * Mathf.Exp(-cas / Mathf.Max(0.1f, spomalenie));
                uholGulicky += w * dt;
                r = polomerDrahy;
                y = PovrchY(r) + polomerGulicky;
                if (-w < rychlostPadu)
                {
                    faza = Faza.Pad;
                    cas = 0f;
                    cielZvoleny = false;
                }
                break;
            }

            case Faza.Pad:
            {
                float u = Mathf.Clamp01(cas / trvaniePadu);
                float s = u * u * (3f - 2f * u);
                r = Mathf.Lerp(polomerDrahy, polomerJamiek, s);
                float skok = 0.012f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * (1f - u);
                y = PovrchY(r) + polomerGulicky + skok;

                if (u < 0.7f)
                {
                    // uhlová rýchlosť sa plynulo zmení z rýchlosti guľôčky na rýchlosť rotora
                    uholGulicky += Mathf.Lerp(-rychlostPadu, rychlostRotora, s) * dt;
                }
                else
                {
                    if (!cielZvoleny) ZvolJamku(u, s);
                    // dobehne presne do stredu jamky (Hermitova krivka – bez trhnutia)
                    float t = Mathf.Clamp01((cas - casCiela) / Mathf.Max(0.01f, trvaniePadu * (1f - 0.7f)));
                    float dlzka = trvaniePadu * 0.3f;
                    float h00 = 2f * t * t * t - 3f * t * t + 1f;
                    float h10 = t * t * t - 2f * t * t + t;
                    float h01 = -2f * t * t * t + 3f * t * t;
                    float rel = h00 * relStart + h10 * relRychlost * dlzka + h01 * relCiel;
                    uholGulicky = uholRotora + rel;
                }

                if (u >= 1f)
                {
                    if (!cielZvoleny) ZvolJamku(u, s);
                    uholVRotore = relCiel;
                    faza = Faza.Jamka;
                    cas = 0f;
                }
                break;
            }

            case Faza.Jamka:
            {
                uholGulicky = uholRotora + uholVRotore;
                r = polomerJamiek;
                float poskok = 0.006f * Mathf.Abs(Mathf.Sin(cas * Mathf.PI * 4f)) * Mathf.Exp(-cas * 5f);
                y = PovrchY(r) + polomerGulicky + poskok;
                if (cas >= casVJamke)
                {
                    faza = Faza.Navrat;
                    cas = 0f;
                }
                break;
            }

            default: // Navrat – guľôčka sa vráti hore na dráhu a znova sa vrhne
            {
                float u = Mathf.Clamp01(cas / trvanieNavratu);
                float s = u * u * (3f - 2f * u);
                uholGulicky = uholRotora + uholVRotore;
                r = Mathf.Lerp(polomerJamiek, polomerDrahy, s);
                float yJ = PovrchY(polomerJamiek) + polomerGulicky;
                float yD = PovrchY(polomerDrahy) + polomerGulicky;
                y = Mathf.Lerp(yJ, yD, s) + 0.02f * Mathf.Sin(u * Mathf.PI);
                y = Mathf.Max(y, PovrchY(r) + polomerGulicky);
                if (u >= 1f) ZacniObeh();
                break;
            }
        }

        float rad = uholGulicky * Mathf.Deg2Rad;
        gulicka.localPosition = new Vector3(Mathf.Cos(rad) * r, y, Mathf.Sin(rad) * r);
    }

    void ZacniObeh()
    {
        faza = Faza.Obeh;
        cas = 0f;
    }

    // vyberie jamku, do ktorej guľôčka prirodzene dobehne, a pripraví plynulý dojazd
    void ZvolJamku(float u, float s)
    {
        cielZvoleny = true;
        casCiela = cas;
        float krok = 360f / Mathf.Max(1, pocetJamiek);
        relStart = Mathf.DeltaAngle(0f, uholGulicky - uholRotora);
        // rýchlosť guľôčky voči rotoru v tejto chvíli
        relRychlost = Mathf.Lerp(-rychlostPadu, rychlostRotora, s) - rychlostRotora;
        float dlzka = trvaniePadu * 0.3f;
        float odhad = relStart + relRychlost * dlzka * 0.5f;
        float index = Mathf.Round((uholNuly - odhad) / krok - 0.5f);
        float stred = uholNuly - (index + 0.5f) * krok;
        relCiel = relStart + Mathf.DeltaAngle(relStart, stred);
        // keby bola jamka „za chrbtom“, zober nasledujúcu v smere pohybu
        if (relRychlost < 0f && relCiel > relStart + 0.5f * krok) relCiel -= krok;
        if (relRychlost > 0f && relCiel < relStart - 0.5f * krok) relCiel += krok;
    }

    float PovrchY(float r)
    {
        if (profilPadu == null || profilPadu.Length == 0) return 0f;
        if (r >= profilPadu[0].x) return profilPadu[0].y;
        for (int i = 1; i < profilPadu.Length; i++)
        {
            var a = profilPadu[i - 1];
            var b = profilPadu[i];
            if (r >= b.x)
            {
                float t = Mathf.Approximately(a.x, b.x) ? 1f : (a.x - r) / (a.x - b.x);
                return Mathf.Lerp(a.y, b.y, t);
            }
        }
        return profilPadu[profilPadu.Length - 1].y;
    }
}
