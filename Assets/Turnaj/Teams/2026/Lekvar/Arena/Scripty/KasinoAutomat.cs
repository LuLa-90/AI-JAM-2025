using System.Collections;
using TMPro;
using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// Ozdobný hrací automat pre domácu arénu (všetky druhy z menu Kasino).
/// Robotov sa vôbec nedotýka: nemá collider, nemení HP ani fyziku.
/// Bliká svetlami, sem-tam potiahne páku, zatočí valce alebo koleso a niekedy padne JACKPOT.
/// </summary>
public class KasinoAutomat : MonoBehaviour
{
    [Header("Časti automatu (vyplní ich generátor Kasino)")]
    public TextMeshPro[] valce = new TextMeshPro[0];
    public TextMeshPro napis;
    [Tooltip("Kĺb páky – môže byť prázdne (automat bez páky).")]
    public Transform paka;
    public Renderer[] ziarovky = new Renderer[0];

    [Header("Voliteľné časti")]
    [Tooltip("Koleso šťastia – roztočí sa pri každej hre.")]
    public Transform kolo;
    [Tooltip("Ozdoba, ktorá sa stále pomaly otáča (napríklad diamant).")]
    public Transform ozdoba;
    public float otacanieOzdoby = 60f;

    [Header("Nastavenia")]
    [Tooltip("Najkratšia pauza medzi dvoma hrami (sekundy).")]
    public float minPauza = 4f;
    [Tooltip("Najdlhšia pauza medzi dvoma hrami (sekundy).")]
    public float maxPauza = 10f;
    [Range(0f, 1f), Tooltip("Ako často padne JACKPOT (0,15 = 15 % hier).")]
    public float sancaNaJackpot = 0.15f;
    public Color farbaSvetla = new Color(1f, 0.7f, 0.2f);
    [Tooltip("Počas tréningu (pripojený tréner) automat stojí, aby nespomaľoval tréning.")]
    public bool vypnutPriTreningu = true;

    // symboly na valcoch – iba bežné znaky, ktoré má každé písmo
    static readonly string[] Symboly = { "7", "BAR", "$", "A", "K" };
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    MaterialPropertyBlock blok;
    Color farbaNapisu = Color.yellow;
    bool jackpot;
    bool aktivny;

    void Awake()
    {
        blok = new MaterialPropertyBlock();
        if (valce == null) valce = new TextMeshPro[0];
        if (ziarovky == null) ziarovky = new Renderer[0];
        if (napis != null) farbaNapisu = napis.color;
    }

    void OnEnable()
    {
        // pri tréningu nič nerobíme – je to iba ozdoba
        aktivny = !(vypnutPriTreningu && Academy.IsInitialized && Academy.Instance.IsCommunicatorOn);
        if (!aktivny) return;

        StartCoroutine(Hraj());
        StartCoroutine(Blikaj());
    }

    void OnDisable()
    {
        // vrátime nápis do pôvodnej farby, ak sme ho vypli uprostred blikania
        if (napis != null) napis.color = farbaNapisu;
        jackpot = false;
    }

    void Update()
    {
        // diamant a podobné ozdoby sa otáčajú stále
        if (aktivny && ozdoba != null) ozdoba.Rotate(0f, otacanieOzdoby * Time.deltaTime, 0f, Space.World);
    }

    // ------------------------------------------------------------ hra

    IEnumerator Hraj()
    {
        // každý automat začne v inom čase, aby sa netočili všetky naraz
        yield return new WaitForSeconds(Random.Range(0f, maxPauza));
        while (true)
        {
            yield return Zatoc(Random.value < sancaNaJackpot);
            yield return new WaitForSeconds(Random.Range(minPauza, maxPauza));
        }
    }

    IEnumerator Zatoc(bool vyhra)
    {
        // 1) potiahnutie páky dole a pomalý návrat hore (automat bez páky to preskočí)
        yield return OtocPaku(0f, -55f, 0.25f);
        StartCoroutine(OtocPaku(-55f, 0f, 0.35f));

        // 2) koleso šťastia sa roztočí a postupne zastaví
        if (kolo != null) StartCoroutine(TocKolo(2.5f));

        // 3) výsledok: pri výhre samé sedmičky, inak náhodné symboly (nie všetky rovnaké)
        string[] vysledok = new string[valce.Length];
        do
        {
            for (int i = 0; i < vysledok.Length; i++)
                vysledok[i] = vyhra ? "7" : Symboly[Random.Range(0, Symboly.Length)];
        } while (!vyhra && VsetkyRovnake(vysledok));

        // 4) valce sa točia a zastavujú postupne zľava doprava
        int zastavene = 0;
        float dalsieZastavenie = Time.time + 0.8f;
        while (zastavene < valce.Length)
        {
            for (int i = zastavene; i < valce.Length; i++)
                if (valce[i] != null) valce[i].text = Symboly[Random.Range(0, Symboly.Length)];

            if (Time.time >= dalsieZastavenie)
            {
                if (valce[zastavene] != null) valce[zastavene].text = vysledok[zastavene];
                zastavene++;
                dalsieZastavenie = Time.time + 0.35f;
            }
            yield return new WaitForSeconds(0.07f);
        }

        // automat iba s kolesom počká, kým sa koleso zastaví
        if (valce.Length == 0 && kolo != null) yield return new WaitForSeconds(2.5f);

        // 5) jackpot: nápis aj svetlá blikajú rýchlo
        if (vyhra) yield return Jackpot();
    }

    IEnumerator OtocPaku(float od, float po, float trvanie)
    {
        if (paka == null) yield break;
        for (float t = 0f; t < trvanie; t += Time.deltaTime)
        {
            paka.localRotation = Quaternion.Euler(Mathf.Lerp(od, po, t / trvanie), 0f, 0f);
            yield return null;
        }
        paka.localRotation = Quaternion.Euler(po, 0f, 0f);
    }

    IEnumerator TocKolo(float trvanie)
    {
        float rychlost = Random.Range(600f, 900f); // stupne za sekundu na začiatku
        for (float t = 0f; t < trvanie; t += Time.deltaTime)
        {
            float k = 1f - t / trvanie; // postupne spomaľuje až na nulu
            kolo.Rotate(0f, 0f, rychlost * k * k * Time.deltaTime, Space.Self);
            yield return null;
        }
    }

    IEnumerator Jackpot()
    {
        jackpot = true;
        for (int i = 0; i < 14; i++)
        {
            if (napis != null) napis.color = (i % 2 == 0) ? Color.white : farbaNapisu;
            yield return new WaitForSeconds(0.15f);
        }
        if (napis != null) napis.color = farbaNapisu;
        jackpot = false;
    }

    static bool VsetkyRovnake(string[] s)
    {
        if (s.Length < 2) return false;
        for (int i = 1; i < s.Length; i++)
            if (s[i] != s[0]) return false;
        return true;
    }

    // ------------------------------------------------------------ svetlá

    IEnumerator Blikaj()
    {
        int krok = 0;
        while (true)
        {
            for (int i = 0; i < ziarovky.Length; i++)
            {
                if (ziarovky[i] == null) continue;
                // normálne svieti každé druhé svetlo (bežiace svetlá), pri jackpote všetky naraz
                bool svieti = jackpot ? (krok % 2 == 0) : ((i + krok) % 2 == 0);
                blok.SetColor(EmissionId, svieti ? farbaSvetla * 4f : farbaSvetla * 0.25f);
                ziarovky[i].SetPropertyBlock(blok);
            }
            krok++;
            yield return new WaitForSeconds(jackpot ? 0.1f : 0.5f);
        }
    }
}
