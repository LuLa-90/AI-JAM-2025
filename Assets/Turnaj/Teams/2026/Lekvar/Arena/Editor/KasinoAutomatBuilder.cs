using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Editor nástroj: postaví 5 rôznych hracích automatov z jednoduchých tvarov a uloží ich ako prefaby.
/// Menu v hornej lište Unity: Kasino → Vytvor automaty (5 druhov)
/// Prefaby sa uložia do priečinka „Automaty“ vedľa priečinka Editor (napr. Assets/Tim LeKvÁr/Automaty).
/// Všetky diely sú BEZ colliderov (pravidlo 6.3.3 – v aréne nesmú byť pevné prekážky).
/// Predná strana každého automatu smeruje na -Z.
/// </summary>
public static class KasinoAutomatBuilder
{
    [MenuItem("Kasino/Vytvor automaty (5 druhov)")]
    public static void VytvorVsetky()
    {
        string zlozka = ZlozkaAutomatov();
        var m = new Materialy(Zlozka(zlozka, "Materialy"));

        Uloz(Klasik(m), zlozka);
        Uloz(Retro(m), zlozka);
        Uloz(Mega(m), zlozka);
        Uloz(Koleso(m), zlozka);
        Uloz(Diamant(m), zlozka);

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(zlozka));
        Debug.Log($"[Kasino] Hotovo: 5 automatov v priečinku {zlozka}");
    }

    // ============================================================ 1. KLASIK – červený, nápis JACKPOT, páka vpravo

    static GameObject Klasik(Materialy m)
    {
        var koren = new GameObject("Automat_Klasik");
        var t = koren.transform;
        var skrina = m.Nova("Klasik_Skrina", new Color(0.55f, 0.04f, 0.06f), 0.75f);

        Kocka("Podstavec", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.12f, 0.46f), m.tmava);
        Kocka("PodstavecLista", t, new Vector3(0f, 0.125f, 0f), new Vector3(0.52f, 0.012f, 0.42f), m.zlata);
        Kocka("Skrina", t, new Vector3(0f, 0.48f, 0f), new Vector3(0.5f, 0.72f, 0.4f), skrina);
        Kocka("ListaLava", t, new Vector3(-0.255f, 0.48f, 0f), new Vector3(0.015f, 0.72f, 0.405f), m.zlata);
        Kocka("ListaPrava", t, new Vector3(0.255f, 0.48f, 0f), new Vector3(0.015f, 0.72f, 0.405f), m.zlata);

        var valce = OknoSValcami(t, new Vector3(0f, 0.62f, -0.2f), 3, 0.11f, m.zlata, m, new Color(0.65f, 0f, 0.05f));
        Pult(t, m, 0.43f, -0.24f, 3);
        Miska(t, m, 0.2f, -0.225f);

        Kocka("NapisBox", t, new Vector3(0f, 0.93f, 0f), new Vector3(0.5f, 0.18f, 0.3f), m.tmava);
        var napis = Text("Napis", t, new Vector3(0f, 0.93f, -0.156f), new Vector2(0.4f, 0.09f), "JACKPOT", new Color(1f, 0.85f, 0.2f));
        var svetla = new List<Renderer>();
        RadSvetiel(t, svetla, new Vector3(-0.22f, 1.0f, -0.155f), new Vector3(0.22f, 1.0f, -0.155f), 9, m.ziarovka);
        RadSvetiel(t, svetla, new Vector3(-0.22f, 0.86f, -0.155f), new Vector3(0.22f, 0.86f, -0.155f), 9, m.ziarovka);

        var paka = Paka(t, 0.28f, 0.55f, 0.32f, m.strieborna, m.cervenaGula);
        Nastav(koren, valce, napis, paka, svetla, new Color(1f, 0.7f, 0.2f));
        return koren;
    }

    // ============================================================ 2. RETRO – chróm a tyrkys, oblá strecha, nožičky

    static GameObject Retro(Materialy m)
    {
        var koren = new GameObject("Automat_Retro");
        var t = koren.transform;
        var tyrkys = m.Nova("Retro_Tyrkys", new Color(0f, 0.55f, 0.6f), 0.8f);
        var krem = m.Nova("Retro_Krem", new Color(0.95f, 0.9f, 0.78f), 0.6f);

        // štyri chrómové nožičky namiesto podstavca
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0) ? -0.2f : 0.2f;
            float z = (i < 2) ? -0.15f : 0.15f;
            Diel(PrimitiveType.Cylinder, $"Nozicka{i + 1}", t, new Vector3(x, 0.05f, z), new Vector3(0.05f, 0.05f, 0.05f), m.strieborna);
        }
        Kocka("Doska", t, new Vector3(0f, 0.11f, 0f), new Vector3(0.5f, 0.02f, 0.4f), m.tmava);
        Kocka("Skrina", t, new Vector3(0f, 0.42f, 0f), new Vector3(0.46f, 0.6f, 0.38f), m.strieborna);
        Kocka("Predok", t, new Vector3(0f, 0.42f, -0.19f), new Vector3(0.4f, 0.54f, 0.01f), tyrkys);

        // oblá strecha: chrómový lem a krémový oblúk
        Diel(PrimitiveType.Cylinder, "StrechaLem", t, new Vector3(0f, 0.72f, 0.002f), new Vector3(0.48f, 0.18f, 0.48f), m.strieborna, new Vector3(90f, 0f, 0f));
        Diel(PrimitiveType.Cylinder, "Strecha", t, new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.188f, 0.46f), krem, new Vector3(90f, 0f, 0f));
        var napis = Text("Napis", t, new Vector3(0f, 0.8f, -0.193f), new Vector2(0.3f, 0.08f), "LUCKY 7", new Color(0.8f, 0.05f, 0.05f));
        var svetla = new List<Renderer>();
        OblukSvetiel(t, svetla, new Vector3(0f, 0.72f, -0.196f), 0.2f, 15f, 165f, 9, false, m.ziarovka);

        var valce = OknoSValcami(t, new Vector3(0f, 0.56f, -0.195f), 3, 0.1f, m.strieborna, m, new Color(0.65f, 0f, 0.05f));

        // otvor na mince a veľké okrúhle tlačidlo
        Kocka("OtvorNaMince", t, new Vector3(0.12f, 0.3f, -0.197f), new Vector3(0.03f, 0.07f, 0.01f), m.tmava);
        Diel(PrimitiveType.Cylinder, "Tlacidlo", t, new Vector3(-0.12f, 0.3f, -0.2f), new Vector3(0.06f, 0.01f, 0.06f), m.tlacCervene, new Vector3(90f, 0f, 0f));
        Miska(t, m, 0.19f, -0.215f);

        var paka = Paka(t, 0.25f, 0.5f, 0.36f, m.strieborna, m.tmava);
        Nastav(koren, valce, napis, paka, svetla, new Color(1f, 0.95f, 0.8f));
        return koren;
    }

    // ============================================================ 3. MEGA – vysoký fialový, 5 valcov, veža s nápisom

    static GameObject Mega(Materialy m)
    {
        var koren = new GameObject("Automat_Mega");
        var t = koren.transform;
        var fialova = m.Nova("Mega_Fialova", new Color(0.35f, 0.05f, 0.5f), 0.75f);
        var ruzova = m.Nova("Mega_Svetlo", new Color(1f, 0.4f, 0.8f), 0.6f, 0f, new Color(1f, 0.15f, 0.6f));

        Kocka("Podstavec", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.12f, 0.46f), m.tmava);
        Kocka("PodstavecLista", t, new Vector3(0f, 0.125f, 0f), new Vector3(0.52f, 0.012f, 0.44f), m.zlata);
        Kocka("Skrina", t, new Vector3(0f, 0.57f, 0f), new Vector3(0.5f, 0.9f, 0.42f), fialova);
        Kocka("ListaLava", t, new Vector3(-0.255f, 0.57f, 0f), new Vector3(0.015f, 0.9f, 0.425f), m.zlata);
        Kocka("ListaPrava", t, new Vector3(0.255f, 0.57f, 0f), new Vector3(0.015f, 0.9f, 0.425f), m.zlata);

        var valce = OknoSValcami(t, new Vector3(0f, 0.72f, -0.21f), 5, 0.07f, m.zlata, m, new Color(0.65f, 0f, 0.05f));

        // pult s veľkým tlačidlom SPIN a dvoma malými
        Kocka("Pult", t, new Vector3(0f, 0.5f, -0.25f), new Vector3(0.46f, 0.035f, 0.09f), m.tmava);
        Diel(PrimitiveType.Cylinder, "TlacidloSpin", t, new Vector3(0f, 0.53f, -0.26f), new Vector3(0.12f, 0.012f, 0.12f), m.tlacCervene);
        Diel(PrimitiveType.Cylinder, "TlacidloLave", t, new Vector3(-0.16f, 0.526f, -0.26f), new Vector3(0.045f, 0.008f, 0.045f), m.tlacZlte);
        Diel(PrimitiveType.Cylinder, "TlacidloPrave", t, new Vector3(0.16f, 0.526f, -0.26f), new Vector3(0.045f, 0.008f, 0.045f), m.tlacZelene);
        Miska(t, m, 0.25f, -0.235f);

        // veža: JACKPOT, nad ním MEGA a zlatá guľa
        Kocka("Veza1", t, new Vector3(0f, 1.1f, 0f), new Vector3(0.48f, 0.16f, 0.34f), m.tmava);
        var napis = Text("Napis", t, new Vector3(0f, 1.1f, -0.172f), new Vector2(0.42f, 0.1f), "JACKPOT", new Color(1f, 0.85f, 0.2f));
        Kocka("Veza2", t, new Vector3(0f, 1.245f, 0f), new Vector3(0.36f, 0.13f, 0.26f), fialova);
        Text("NapisMega", t, new Vector3(0f, 1.245f, -0.132f), new Vector2(0.3f, 0.1f), "MEGA", new Color(1f, 0.35f, 0.8f));
        Diel(PrimitiveType.Sphere, "Koruna", t, new Vector3(0f, 1.355f, 0f), Vector3.one * 0.09f, m.zlata);

        // dva stĺpce svetiel po stranách predku
        var svetla = new List<Renderer>();
        RadSvetiel(t, svetla, new Vector3(-0.236f, 0.18f, -0.215f), new Vector3(-0.236f, 0.95f, -0.215f), 9, ruzova);
        RadSvetiel(t, svetla, new Vector3(0.236f, 0.18f, -0.215f), new Vector3(0.236f, 0.95f, -0.215f), 9, ruzova);

        Nastav(koren, valce, napis, null, svetla, new Color(1f, 0.25f, 0.75f)); // bez páky
        return koren;
    }

    // ============================================================ 4. KOLESO – zelený s kolesom šťastia, páka vľavo

    static GameObject Koleso(Materialy m)
    {
        var koren = new GameObject("Automat_Koleso");
        var t = koren.transform;
        var zelena = m.Nova("Koleso_Zelena", new Color(0.04f, 0.38f, 0.18f), 0.75f);
        var koloMat = m.Nova("Koleso_Kolo", Color.white, 0.4f);
        var textura = TexturaKolesa(m.zlozka);
        koloMat.SetTexture("_BaseMap", textura);
        koloMat.SetTexture("_MainTex", textura);
        EditorUtility.SetDirty(koloMat);

        Kocka("Podstavec", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.12f, 0.46f), m.tmava);
        Kocka("PodstavecLista", t, new Vector3(0f, 0.125f, 0f), new Vector3(0.52f, 0.012f, 0.42f), m.zlata);
        Kocka("Skrina", t, new Vector3(0f, 0.42f, 0f), new Vector3(0.5f, 0.6f, 0.4f), zelena);
        Kocka("ListaLava", t, new Vector3(-0.255f, 0.42f, 0f), new Vector3(0.015f, 0.6f, 0.405f), m.zlata);
        Kocka("ListaPrava", t, new Vector3(0.255f, 0.42f, 0f), new Vector3(0.015f, 0.6f, 0.405f), m.zlata);

        Kocka("NapisDoska", t, new Vector3(0f, 0.58f, -0.2f), new Vector3(0.42f, 0.12f, 0.02f), m.tmava);
        var napis = Text("Napis", t, new Vector3(0f, 0.58f, -0.212f), new Vector2(0.38f, 0.09f), "KOLESO", new Color(1f, 0.85f, 0.2f));
        Kocka("Pult", t, new Vector3(0f, 0.42f, -0.24f), new Vector3(0.46f, 0.035f, 0.09f), m.tmava);
        Diel(PrimitiveType.Cylinder, "TlacidloSpin", t, new Vector3(0f, 0.45f, -0.25f), new Vector3(0.11f, 0.012f, 0.11f), m.tlacCervene);
        Miska(t, m, 0.22f, -0.225f);

        // koleso šťastia na stojane: zlatý lem stojí, farebný kotúč sa točí
        Kocka("Stojan", t, new Vector3(0f, 0.8f, 0.05f), new Vector3(0.06f, 0.16f, 0.06f), m.zlata);
        Diel(PrimitiveType.Cylinder, "KoloLem", t, new Vector3(0f, 1.0f, 0f), new Vector3(0.56f, 0.02f, 0.56f), m.zlata, new Vector3(90f, 0f, 0f));
        var kolo = new GameObject("Kolo").transform;
        kolo.SetParent(t, false);
        kolo.localPosition = new Vector3(0f, 1.0f, -0.02f);
        Diel(PrimitiveType.Cylinder, "KoloKotuc", kolo, new Vector3(0f, 0f, -0.012f), new Vector3(0.5f, 0.012f, 0.5f), koloMat, new Vector3(90f, 0f, 0f));
        Diel(PrimitiveType.Sphere, "KoloStred", kolo, new Vector3(0f, 0f, -0.03f), Vector3.one * 0.07f, m.zlata);
        Kocka("Ukazovatel", t, new Vector3(0f, 1.29f, -0.03f), new Vector3(0.06f, 0.06f, 0.03f), m.tlacCervene, new Vector3(0f, 0f, 45f));

        var svetla = new List<Renderer>();
        OblukSvetiel(t, svetla, new Vector3(0f, 1.0f, -0.03f), 0.3f, -10f, 190f, 14, false, m.ziarovka);

        var paka = Paka(t, -0.28f, 0.5f, 0.3f, m.zlata, m.cervenaGula); // páka vľavo
        Nastav(koren, new TextMeshPro[0], napis, paka, svetla, new Color(1f, 0.85f, 0.3f), kolo);
        return koren;
    }

    // ============================================================ 5. DIAMANT – čierny s azúrovým neónom, šikmý panel, otáčajúci sa diamant

    static GameObject Diamant(Materialy m)
    {
        var koren = new GameObject("Automat_Diamant");
        var t = koren.transform;
        var cierna = m.Nova("Diamant_Cierna", new Color(0.02f, 0.02f, 0.03f), 0.95f, 0.3f);
        var neon = m.Nova("Diamant_Neon", new Color(0.2f, 0.9f, 1f), 0.6f, 0f, new Color(0.2f, 0.9f, 1f));
        var kamen = m.Nova("Diamant_Kamen", new Color(0.4f, 0.95f, 1f), 0.95f, 0.5f, new Color(0.1f, 0.5f, 0.7f));
        var svetla = new List<Renderer>();

        Kocka("Podstavec", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.12f, 0.46f), cierna);
        svetla.Add(Kocka("PodstavecNeon", t, new Vector3(0f, 0.125f, 0f), new Vector3(0.52f, 0.012f, 0.42f), neon).GetComponent<Renderer>());
        Kocka("Skrina", t, new Vector3(0f, 0.48f, 0f), new Vector3(0.5f, 0.72f, 0.4f), cierna);
        // neónové hrany predku
        svetla.Add(Kocka("NeonLavy", t, new Vector3(-0.25f, 0.48f, -0.2f), new Vector3(0.012f, 0.72f, 0.012f), neon).GetComponent<Renderer>());
        svetla.Add(Kocka("NeonPravy", t, new Vector3(0.25f, 0.48f, -0.2f), new Vector3(0.012f, 0.72f, 0.012f), neon).GetComponent<Renderer>());
        svetla.Add(Kocka("NeonHorny", t, new Vector3(0f, 0.84f, -0.2f), new Vector3(0.512f, 0.012f, 0.012f), neon).GetComponent<Renderer>());

        // šikmý panel s valcami (horná hrana naklonená dozadu)
        var panel = new GameObject("SikmyPanel").transform;
        panel.SetParent(t, false);
        panel.localPosition = new Vector3(0f, 0.62f, -0.235f);
        panel.localRotation = Quaternion.Euler(15f, 0f, 0f);
        var valce = OknoSValcami(panel, Vector3.zero, 3, 0.11f, m.strieborna, m, new Color(0f, 0.3f, 0.6f));

        Pult(t, m, 0.43f, -0.25f, 3);
        Miska(t, m, 0.2f, -0.225f);

        Kocka("NapisBox", t, new Vector3(0f, 0.93f, 0f), new Vector3(0.5f, 0.18f, 0.3f), cierna);
        var napis = Text("Napis", t, new Vector3(0f, 0.93f, -0.156f), new Vector2(0.4f, 0.09f), "DIAMOND", new Color(0.3f, 0.95f, 1f));
        RadSvetiel(t, svetla, new Vector3(-0.22f, 1.0f, -0.155f), new Vector3(0.22f, 1.0f, -0.155f), 9, neon);
        RadSvetiel(t, svetla, new Vector3(-0.22f, 0.86f, -0.155f), new Vector3(0.22f, 0.86f, -0.155f), 9, neon);

        // otáčajúci sa diamant na podstavci
        Diel(PrimitiveType.Cylinder, "DiamantPodstavec", t, new Vector3(0f, 1.04f, 0f), new Vector3(0.1f, 0.02f, 0.1f), m.strieborna);
        var diamant = Kocka("Diamant", t, new Vector3(0f, 1.16f, 0f), Vector3.one * 0.13f, kamen, new Vector3(45f, 0f, 45f)).transform;

        var paka = Paka(t, 0.28f, 0.55f, 0.32f, m.strieborna, neon);
        Nastav(koren, valce, napis, paka, svetla, new Color(0.2f, 0.9f, 1f), null, diamant);
        return koren;
    }

    // ============================================================ spoločné časti

    /// <summary>Okno s valcami: rám, tmavé pozadie, biele valce a symboly. Vracia texty symbolov.</summary>
    static TextMeshPro[] OknoSValcami(Transform r, Vector3 stred, int pocet, float sirkaValca, Material ram, Materialy m, Color farbaSymbolu)
    {
        float krok = sirkaValca + 0.01f;
        float sirka = pocet * krok + 0.04f;
        Kocka("RamOkna", r, stred, new Vector3(sirka, 0.22f, 0.02f), ram);
        Kocka("PozadieOkna", r, stred + new Vector3(0f, 0f, -0.009f), new Vector3(sirka - 0.04f, 0.18f, 0.008f), m.tmava);
        var texty = new TextMeshPro[pocet];
        for (int i = 0; i < pocet; i++)
        {
            float x = (i - (pocet - 1) / 2f) * krok;
            Kocka($"Valec{i + 1}", r, stred + new Vector3(x, 0f, -0.013f), new Vector3(sirkaValca, 0.15f, 0.006f), m.valec);
            texty[i] = Text($"Symbol{i + 1}", r, stred + new Vector3(x, 0f, -0.018f), new Vector2(sirkaValca * 0.9f, 0.12f), "7", farbaSymbolu);
        }
        return texty;
    }

    /// <summary>Pult s malými farebnými tlačidlami.</summary>
    static void Pult(Transform t, Materialy m, float y, float z, int tlacidla)
    {
        Kocka("Pult", t, new Vector3(0f, y, z), new Vector3(0.46f, 0.035f, 0.09f), m.tmava);
        var farby = new[] { m.tlacCervene, m.tlacZlte, m.tlacZelene };
        for (int i = 0; i < tlacidla; i++)
        {
            float x = (i - (tlacidla - 1) / 2f) * 0.13f;
            Diel(PrimitiveType.Cylinder, $"Tlacidlo{i + 1}", t, new Vector3(x, y + 0.026f, z - 0.01f), new Vector3(0.045f, 0.008f, 0.045f), farby[i % farby.Length]);
        }
    }

    /// <summary>Miska na vyhrané mince so zlatou lištou.</summary>
    static void Miska(Transform t, Materialy m, float y, float z)
    {
        Kocka("Miska", t, new Vector3(0f, y, z), new Vector3(0.3f, 0.07f, 0.05f), m.tmava);
        Kocka("MiskaLista", t, new Vector3(0f, y + 0.04f, z - 0.025f), new Vector3(0.32f, 0.01f, 0.012f), m.zlata);
    }

    /// <summary>Páka na boku automatu. x &gt; 0 = vpravo, x &lt; 0 = vľavo. Vracia kĺb, okolo ktorého sa páka otáča.</summary>
    static Transform Paka(Transform t, float x, float y, float dlzka, Material tyc, Material gula)
    {
        float strana = Mathf.Sign(x);
        Diel(PrimitiveType.Cylinder, "PakaKlb", t, new Vector3(x - strana * 0.015f, y, 0f), new Vector3(0.07f, 0.015f, 0.07f), tyc, new Vector3(0f, 0f, 90f));
        var klb = new GameObject("Paka").transform;
        klb.SetParent(t, false);
        klb.localPosition = new Vector3(x, y, 0f);
        Diel(PrimitiveType.Cylinder, "PakaTyc", klb, new Vector3(0f, dlzka / 2f, 0f), new Vector3(0.018f, dlzka / 2f, 0.018f), tyc);
        Diel(PrimitiveType.Sphere, "PakaGula", klb, new Vector3(0f, dlzka + 0.02f, 0f), Vector3.one * 0.075f, gula);
        return klb;
    }

    /// <summary>Svetlá v rovnom rade od bodu „od“ po bod „po“.</summary>
    static void RadSvetiel(Transform t, List<Renderer> zoznam, Vector3 od, Vector3 po, int pocet, Material mat)
    {
        for (int i = 0; i < pocet; i++)
        {
            float k = pocet == 1 ? 0.5f : i / (float)(pocet - 1);
            zoznam.Add(Svetlo(t, zoznam.Count, Vector3.Lerp(od, po, k), mat));
        }
    }

    /// <summary>Svetlá na oblúku okolo stredu (uhly v stupňoch, 0° = vpravo, 90° = hore).</summary>
    static void OblukSvetiel(Transform t, List<Renderer> zoznam, Vector3 stred, float polomer, float odUhla, float poUhol, int pocet, bool dokola, Material mat)
    {
        for (int i = 0; i < pocet; i++)
        {
            float k = dokola ? i / (float)pocet : i / (float)(pocet - 1);
            float a = Mathf.Lerp(odUhla, poUhol, k) * Mathf.Deg2Rad;
            zoznam.Add(Svetlo(t, zoznam.Count, stred + new Vector3(Mathf.Cos(a) * polomer, Mathf.Sin(a) * polomer, 0f), mat));
        }
    }

    static Renderer Svetlo(Transform t, int index, Vector3 pozicia, Material mat)
    {
        var go = Diel(PrimitiveType.Sphere, $"Svetlo{index + 1}", t, pozicia, Vector3.one * 0.03f, mat);
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    static void Nastav(GameObject koren, TextMeshPro[] valce, TextMeshPro napis, Transform paka, List<Renderer> svetla, Color farbaSvetla, Transform kolo = null, Transform ozdoba = null)
    {
        var a = koren.AddComponent<KasinoAutomat>();
        a.valce = valce;
        a.napis = napis;
        a.paka = paka;
        a.ziarovky = svetla.ToArray();
        a.farbaSvetla = farbaSvetla;
        a.kolo = kolo;
        a.ozdoba = ozdoba;
    }

    // ============================================================ materiály, textúra, súbory

    class Materialy
    {
        public readonly string zlozka;
        public readonly Material tmava, zlata, strieborna, valec, cervenaGula, ziarovka, tlacCervene, tlacZlte, tlacZelene;

        public Materialy(string zlozka)
        {
            this.zlozka = zlozka;
            tmava = Mat(zlozka, "Spol_Tmava", new Color(0.06f, 0.06f, 0.07f), 0.5f);
            zlata = Mat(zlozka, "Spol_Zlata", new Color(1f, 0.78f, 0.3f), 0.7f, 1f);
            strieborna = Mat(zlozka, "Spol_Strieborna", new Color(0.8f, 0.8f, 0.82f), 0.85f, 1f);
            valec = Mat(zlozka, "Spol_Valec", new Color(0.95f, 0.93f, 0.88f), 0.3f, 0f, new Color(0.35f, 0.34f, 0.32f));
            cervenaGula = Mat(zlozka, "Spol_CervenaGula", new Color(0.8f, 0.05f, 0.05f), 0.85f);
            ziarovka = Mat(zlozka, "Spol_Ziarovka", new Color(1f, 0.9f, 0.7f), 0.6f, 0f, new Color(1f, 0.8f, 0.4f));
            tlacCervene = Mat(zlozka, "Spol_TlacidloCervene", Color.red, 0.6f, 0f, new Color(1f, 0.1f, 0.1f));
            tlacZlte = Mat(zlozka, "Spol_TlacidloZlte", Color.yellow, 0.6f, 0f, new Color(1f, 0.9f, 0.1f));
            tlacZelene = Mat(zlozka, "Spol_TlacidloZelene", Color.green, 0.6f, 0f, new Color(0.1f, 1f, 0.2f));
        }

        public Material Nova(string meno, Color farba, float hladkost = 0.7f, float kovovost = 0f, Color? ziara = null) =>
            Mat(zlozka, meno, farba, hladkost, kovovost, ziara);
    }

    static Material Mat(string zlozka, string meno, Color farba, float hladkost, float kovovost = 0f, Color? ziara = null)
    {
        string cesta = $"{zlozka}/{meno}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(cesta);
        if (m == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, cesta);
        }
        m.SetColor("_BaseColor", farba);
        m.SetColor("_Color", farba);
        m.SetFloat("_Smoothness", hladkost);
        m.SetFloat("_Metallic", kovovost);
        if (ziara.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", ziara.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Nakreslí farebné koleso šťastia (12 dielov) do PNG a vráti ho ako textúru.</summary>
    static Texture2D TexturaKolesa(string zlozka)
    {
        string cesta = zlozka + "/Koleso_Textura.png";
        const int n = 256;
        const int dielov = 12;
        var farby = new[]
        {
            new Color(0.8f, 0.08f, 0.1f), new Color(1f, 0.8f, 0.25f), new Color(0.1f, 0.55f, 0.25f),
            new Color(0.45f, 0.15f, 0.7f), new Color(0.1f, 0.4f, 0.85f), new Color(1f, 0.5f, 0.1f)
        };
        var zlata = new Color(1f, 0.8f, 0.25f);
        var pixely = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float uhol = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) % 1f; // 0..1 okolo dokola
                float vDieli = uhol * dielov;
                int diel = Mathf.FloorToInt(vDieli) % dielov;
                float odCiary = Mathf.Abs(vDieli - Mathf.Round(vDieli)); // vzdialenosť od deliacej čiary

                Color c;
                if (r > 0.96f) c = new Color(0.25f, 0.15f, 0.05f);   // tmavý okraj
                else if (r > 0.9f) c = zlata;                        // zlatý lem
                else if (r < 0.14f) c = zlata;                       // stred
                else if (r < 0.18f) c = new Color(0.1f, 0.1f, 0.1f);
                else if (odCiary * r < 0.03f) c = Color.white;       // biele deliace čiary
                else c = farby[diel % farby.Length];
                pixely[y * n + x] = c;
            }
        }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(pixely);
        tex.Apply();
        string plnaCesta = Path.Combine(Application.dataPath, cesta.Substring("Assets/".Length));
        File.WriteAllBytes(plnaCesta, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(cesta);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(cesta);
    }

    static void Uloz(GameObject koren, string zlozka)
    {
        PrefabUtility.SaveAsPrefabAsset(koren, $"{zlozka}/{koren.name}.prefab");
        Object.DestroyImmediate(koren);
    }

    /// <summary>Priečinok „Automaty“ vedľa priečinka Editor, v ktorom leží tento skript.</summary>
    static string ZlozkaAutomatov()
    {
        string[] guidy = AssetDatabase.FindAssets("KasinoAutomatBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoAutomatBuilder.cs";
        string editor = Path.GetDirectoryName(cestaSkriptu).Replace('\\', '/');
        string tim = Path.GetDirectoryName(editor).Replace('\\', '/');
        if (string.IsNullOrEmpty(tim)) tim = "Assets";
        return Zlozka(tim, "Automaty");
    }

    static string Zlozka(string rodic, string meno)
    {
        string cesta = rodic + "/" + meno;
        if (!AssetDatabase.IsValidFolder(cesta)) AssetDatabase.CreateFolder(rodic, meno);
        return cesta;
    }

    // ============================================================ tvorba dielov

    static GameObject Kocka(string meno, Transform rodic, Vector3 pozicia, Vector3 mierka, Material mat, Vector3? rotacia = null) =>
        Diel(PrimitiveType.Cube, meno, rodic, pozicia, mierka, mat, rotacia);

    static GameObject Diel(PrimitiveType typ, string meno, Transform rodic, Vector3 pozicia, Vector3 mierka, Material mat, Vector3? rotacia = null)
    {
        var go = GameObject.CreatePrimitive(typ);
        go.name = meno;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // ozdoba nesmie mať collider
        go.transform.SetParent(rodic, false);
        go.transform.localPosition = pozicia;
        go.transform.localScale = mierka;
        if (rotacia.HasValue) go.transform.localRotation = Quaternion.Euler(rotacia.Value);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static TextMeshPro Text(string meno, Transform rodic, Vector3 pozicia, Vector2 velkost, string text, Color farba)
    {
        var go = new GameObject(meno);
        go.transform.SetParent(rodic, false);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = farba;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true; // písmo sa samo prispôsobí veľkosti okienka
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 20f;
        tmp.rectTransform.sizeDelta = velkost;
        go.transform.localPosition = pozicia;
        return tmp;
    }
}
