using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Editor nástroj: postaví automat „Koleso šťastia“ (vzhľad ako Automat_Koleso) so skriptom LuckyWheel
/// a k nemu prefaby padajúcich predmetov Bonus_Zeleny a Pasca_Cervena (ArenaPickup).
/// Menu: Kasino → Vytvor koleso šťastia
///
/// Potrebuje v projekte: KolesoStastia_Kolo.png, KolesoStastia_Ikony.png, materiály BrightGreen a BrightRed
/// (Assets/Lights (Colors)), vrstvu RobotView a tag Bonus.
/// Prefaby sa uložia do priečinka „KolesoStastia“ vedľa priečinka Editor.
/// Okrem triggerov predmetov nič nemá collider (pravidlo 6.3, bod 3).
/// </summary>
public static class KasinoKolesoStastiaBuilder
{
    // farby žetónov = farby pozadia ikoniek v KolesoStastia_Ikony.png
    static readonly Color ZelenaZeton = new Color(40 / 255f, 170 / 255f, 80 / 255f);
    static readonly Color CervenaZeton = new Color(200 / 255f, 30 / 255f, 40 / 255f);

    [MenuItem("Kasino/Vytvor koleso šťastia")]
    public static void Vytvor()
    {
        var kolo = NajdiAsset<Texture2D>("KolesoStastia_Kolo", "t:Texture2D");
        var ikony = NajdiAsset<Texture2D>("KolesoStastia_Ikony", "t:Texture2D");
        var zelenaRV = NajdiAsset<Material>("BrightGreen", "t:Material");
        var cervenaRV = NajdiAsset<Material>("BrightRed", "t:Material");
        int vrstvaRV = LayerMask.NameToLayer("RobotView");

        var chyby = new List<string>();
        if (kolo == null) chyby.Add("obrázok KolesoStastia_Kolo.png");
        if (ikony == null) chyby.Add("obrázok KolesoStastia_Ikony.png");
        if (zelenaRV == null || cervenaRV == null) chyby.Add("materiály BrightGreen / BrightRed (Assets/Lights (Colors))");
        if (vrstvaRV < 0) chyby.Add("vrstvu RobotView");
        if (chyby.Count > 0)
        {
            EditorUtility.DisplayDialog("Kasino", "Chýba: " + string.Join(", ", chyby) + ".", "OK");
            return;
        }

        string zlozka = Zlozka(ZlozkaTimu(), "KolesoStastia");
        var m = new Materialy(Zlozka(zlozka, "Materialy"), kolo, ikony);

        var bonus = Predmet("Bonus_Zeleny", zlozka, m, m.zetonZeleny, m.zlata, zelenaRV, vrstvaRV, "Bonus");
        var pasca = Predmet("Pasca_Cervena", zlozka, m, m.zetonCerveny, m.tmavaKov, cervenaRV, vrstvaRV, "Untagged");
        var kotuc = Kotuc(zlozka + "/KolesoStastia_Kotuc.asset");
        Automat(zlozka, m, kotuc, bonus, pasca);

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>($"{zlozka}/Automat_KolesoStastia.prefab"));
        Debug.Log($"[Kasino] Koleso šťastia hotové v priečinku {zlozka}. Automat daj pod KOREŇ arény (nie pod Galeria).");
    }

    // ============================================================ automat

    static void Automat(string zlozka, Materialy m, Mesh kotuc, ArenaPickup bonus, ArenaPickup pasca)
    {
        var koren = new GameObject("Automat_KolesoStastia");
        var t = koren.transform;

        // spodok a skriňa (ako Automat_Koleso, len o kúsok širšia)
        Kocka("Podstavec", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.6f, 0.12f, 0.48f), m.tmava);
        Kocka("PodstavecLista", t, new Vector3(0f, 0.125f, 0f), new Vector3(0.56f, 0.012f, 0.44f), m.zlata);
        Kocka("Skrina", t, new Vector3(0f, 0.42f, 0f), new Vector3(0.54f, 0.6f, 0.42f), m.zelena);
        Kocka("ListaLava", t, new Vector3(-0.275f, 0.42f, 0f), new Vector3(0.015f, 0.6f, 0.425f), m.zlata);
        Kocka("ListaPrava", t, new Vector3(0.275f, 0.42f, 0f), new Vector3(0.015f, 0.6f, 0.425f), m.zlata);

        // displej s nápisom
        Kocka("Displej", t, new Vector3(0f, 0.58f, -0.21f), new Vector3(0.46f, 0.12f, 0.02f), m.tmava);
        var napis = Text("Napis", t, new Vector3(0f, 0.58f, -0.222f), new Vector2(0.42f, 0.09f), "LUCKY WHEEL", new Color(1f, 0.85f, 0.2f));

        // pult s tlačidlom a miska
        Kocka("Pult", t, new Vector3(0f, 0.42f, -0.255f), new Vector3(0.5f, 0.035f, 0.09f), m.tmava);
        Diel(PrimitiveType.Cylinder, "TlacidloSpin", t, new Vector3(0f, 0.4505f, -0.265f), new Vector3(0.11f, 0.012f, 0.11f), m.cervenaSvetlo);
        Kocka("Miska", t, new Vector3(0f, 0.22f, -0.235f), new Vector3(0.3f, 0.07f, 0.05f), m.tmava);
        Kocka("MiskaLista", t, new Vector3(0f, 0.26f, -0.26f), new Vector3(0.32f, 0.01f, 0.012f), m.zlata);

        // stojan, zlatý lem a točiaci sa kotúč s kolíkmi
        Kocka("Stojan", t, new Vector3(0f, 0.82f, 0.06f), new Vector3(0.07f, 0.2f, 0.07f), m.zlata);
        Diel(PrimitiveType.Cylinder, "KoloLem", t, new Vector3(0f, 1.06f, 0f), new Vector3(0.68f, 0.025f, 0.68f), m.zlata, new Vector3(90f, 0f, 0f));

        var kolo = new GameObject("Kolo").transform;
        kolo.SetParent(t, false);
        kolo.localPosition = new Vector3(0f, 1.06f, -0.03f);
        var kot = new GameObject("Kotuc");
        kot.transform.SetParent(kolo, false);
        kot.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        kot.AddComponent<MeshFilter>().sharedMesh = kotuc;
        kot.AddComponent<MeshRenderer>().sharedMaterial = m.kolo;
        for (int k = 0; k < 12; k++)   // kolík každých 30° – ukazovateľ na každom poskočí
        {
            float a = (90f + 30f * k) * Mathf.Deg2Rad;
            Diel(PrimitiveType.Cylinder, $"Kolik{k + 1}", kolo, new Vector3(Mathf.Cos(a) * 0.285f, Mathf.Sin(a) * 0.285f, -0.014f),
                 new Vector3(0.02f, 0.012f, 0.02f), m.zlata, new Vector3(90f, 0f, 0f));
        }
        Diel(PrimitiveType.Sphere, "Stred", kolo, new Vector3(0f, 0f, -0.03f), Vector3.one * 0.08f, m.zlata);

        // ukazovateľ hore: kĺb a červený hrot smerom do kolesa
        var ukazovatel = new GameObject("Ukazovatel").transform;
        ukazovatel.SetParent(t, false);
        ukazovatel.localPosition = new Vector3(0f, 1.41f, -0.055f);
        Diel(PrimitiveType.Cube, "Hrot", ukazovatel, new Vector3(0f, -0.04f, 0f), new Vector3(0.06f, 0.06f, 0.03f), m.cervenaSvetlo, new Vector3(0f, 0f, 45f));
        Diel(PrimitiveType.Sphere, "Klb", ukazovatel, Vector3.zero, Vector3.one * 0.04f, m.zlata);

        // žiarovky okolo kolesa
        var svetla = new List<Renderer>();
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.Lerp(-10f, 190f, i / 15f) * Mathf.Deg2Rad;
            var z = Diel(PrimitiveType.Sphere, $"Svetlo{i + 1}", t, new Vector3(Mathf.Cos(a) * 0.39f, 1.06f + Mathf.Sin(a) * 0.39f, -0.04f), Vector3.one * 0.032f, m.ziarovka);
            var r = z.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            svetla.Add(r);
        }

        // páka vľavo
        Diel(PrimitiveType.Cylinder, "PakaKlb", t, new Vector3(-0.285f, 0.5f, 0f), new Vector3(0.07f, 0.015f, 0.07f), m.zlata, new Vector3(0f, 0f, 90f));
        var paka = new GameObject("Paka").transform;
        paka.SetParent(t, false);
        paka.localPosition = new Vector3(-0.3f, 0.5f, 0f);
        Diel(PrimitiveType.Cylinder, "PakaTyc", paka, new Vector3(0f, 0.15f, 0f), new Vector3(0.018f, 0.15f, 0.018f), m.zlata);
        Diel(PrimitiveType.Sphere, "PakaGula", paka, new Vector3(0f, 0.32f, 0f), Vector3.one * 0.075f, m.cervenaSvetlo);

        // zvuk (klipy si môžeš priradiť v Inspectore)
        var zvuk = koren.AddComponent<AudioSource>();
        zvuk.playOnAwake = false;
        zvuk.spatialBlend = 0.5f;

        // logika kolesa
        var lw = koren.AddComponent<LuckyWheel>();
        lw.wheelVisual = kolo;
        lw.pointer = ukazovatel;
        lw.lever = paka;
        lw.lights = svetla.ToArray();
        lw.display = napis;
        lw.audioSource = zvuk;
        lw.buffPrefab = bonus;
        lw.debuffPrefab = pasca;
        lw.segmentZeroAngle = 0f;      // segment 0 (HEAL) je na obrázku hore
        lw.pegsPerSegment = 2;
        lw.spinDuration = 3f;
        lw.pauseBetweenSpins = 3f;
        lw.maxPickups = 4;

        koren.transform.localScale = Vector3.one * 1.2f;   // hlavný automat je o kúsok väčší
        PrefabUtility.SaveAsPrefabAsset(koren, $"{zlozka}/Automat_KolesoStastia.prefab");
        Object.DestroyImmediate(koren);
    }

    // ============================================================ padajúce predmety

    static ArenaPickup Predmet(string meno, string zlozka, Materialy m, Material zeton, Material okraj, Material farbaRV, int vrstvaRV, string tag)
    {
        var koren = new GameObject(meno);
        koren.tag = tag;
        var trigger = koren.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.22f;

        // to, čo vidí kamera robota: zelená / červená guľa vnútri triggera
        var rv = Diel(PrimitiveType.Sphere, "RobotView", koren.transform, Vector3.zero, Vector3.one * 0.3f, farbaRV);
        rv.layer = vrstvaRV;
        rv.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // to, čo vidia diváci: žetón s ikonkou efektu na oboch stranách
        var vzhlad = new GameObject("Vzhlad").transform;
        vzhlad.SetParent(koren.transform, false);
        Diel(PrimitiveType.Cylinder, "Zeton", vzhlad, Vector3.zero, new Vector3(0.26f, 0.02f, 0.26f), zeton, new Vector3(90f, 0f, 0f));
        Diel(PrimitiveType.Cylinder, "Okraj", vzhlad, Vector3.zero, new Vector3(0.28f, 0.016f, 0.28f), okraj, new Vector3(90f, 0f, 0f));
        var predna = Diel(PrimitiveType.Quad, "IkonaPredna", vzhlad, new Vector3(0f, 0f, -0.0205f), new Vector3(0.18f, 0.18f, 1f), m.ikony);
        var zadna = Diel(PrimitiveType.Quad, "IkonaZadna", vzhlad, new Vector3(0f, 0f, 0.0205f), new Vector3(0.18f, 0.18f, 1f), m.ikony, new Vector3(0f, 180f, 0f));

        var pickup = koren.AddComponent<ArenaPickup>();
        pickup.icons = new Renderer[] { predna.GetComponent<Renderer>(), zadna.GetComponent<Renderer>() };

        string cesta = $"{zlozka}/{meno}.prefab";
        PrefabUtility.SaveAsPrefabAsset(koren, cesta);
        Object.DestroyImmediate(koren);
        return AssetDatabase.LoadAssetAtPath<GameObject>(cesta).GetComponent<ArenaPickup>();
    }

    // ============================================================ kotúč kolesa (kruh s obrázkom, pozerá na -Z)

    static Mesh Kotuc(string cesta)
    {
        const int n = 72;
        const float polomer = 0.3f;
        var v = new List<Vector3> { Vector3.zero };
        var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        var nor = new List<Vector3> { Vector3.back };
        var tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a = i * 2f * Mathf.PI / n;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            v.Add(new Vector3(c * polomer, s * polomer, 0f));
            uv.Add(new Vector2(0.5f + 0.497f * c, 0.5f + 0.497f * s));
            nor.Add(Vector3.back);
        }
        for (int i = 0; i < n; i++)
        {
            tri.Add(0);
            tri.Add(1 + (i + 1) % n);
            tri.Add(1 + i);
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(cesta);
        bool nova = mesh == null;
        if (nova) mesh = new Mesh { name = "KolesoStastia_Kotuc" };
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetNormals(nor);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        if (nova) AssetDatabase.CreateAsset(mesh, cesta);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ============================================================ materiály

    class Materialy
    {
        public readonly Material tmava, tmavaKov, zlata, zelena, ziarovka, cervenaSvetlo, kolo, ikony, zetonZeleny, zetonCerveny;

        public Materialy(string zlozka, Texture2D textKolo, Texture2D textIkony)
        {
            tmava = Lit(zlozka, "KS_Tmava", new Color(0.06f, 0.06f, 0.07f), 0.5f);
            tmavaKov = Lit(zlozka, "KS_TmavyKov", new Color(0.18f, 0.18f, 0.2f), 0.7f, 1f);
            zlata = Lit(zlozka, "KS_Zlata", new Color(1f, 0.78f, 0.3f), 0.7f, 1f);
            zelena = Lit(zlozka, "KS_Zelena", new Color(0.04f, 0.38f, 0.18f), 0.75f);
            ziarovka = Lit(zlozka, "KS_Ziarovka", new Color(1f, 0.9f, 0.7f), 0.6f, 0f, new Color(1f, 0.8f, 0.4f));
            cervenaSvetlo = Lit(zlozka, "KS_CervenaSvetlo", new Color(0.9f, 0.08f, 0.08f), 0.6f, 0f, new Color(1f, 0.1f, 0.1f));

            kolo = Lit(zlozka, "KS_Kolo", Color.white, 0.4f, 0f, new Color(0.35f, 0.35f, 0.35f));
            kolo.SetTexture("_BaseMap", textKolo);
            kolo.SetTexture("_MainTex", textKolo);
            kolo.SetTexture("_EmissionMap", textKolo);   // koleso jemne svieti, aby bolo čitateľné aj v tieni
            EditorUtility.SetDirty(kolo);

            ikony = Unlit(zlozka, "KS_Ikony", Color.white);
            ikony.SetTexture("_BaseMap", textIkony);
            ikony.SetTexture("_MainTex", textIkony);
            ikony.SetTextureScale("_BaseMap", new Vector2(0.25f, 0.5f));
            ikony.SetTextureOffset("_BaseMap", new Vector2(0f, 0.5f));
            EditorUtility.SetDirty(ikony);

            zetonZeleny = Unlit(zlozka, "KS_ZetonZeleny", ZelenaZeton);
            zetonCerveny = Unlit(zlozka, "KS_ZetonCerveny", CervenaZeton);
        }

        static Material Novy(string zlozka, string meno, string shader)
        {
            string cesta = $"{zlozka}/{meno}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(cesta);
            if (m != null) return m;
            var s = Shader.Find(shader);
            if (s == null) s = Shader.Find("Standard");
            m = new Material(s);
            AssetDatabase.CreateAsset(m, cesta);
            return m;
        }

        static Material Lit(string zlozka, string meno, Color farba, float hladkost, float kov = 0f, Color? ziara = null)
        {
            var m = Novy(zlozka, meno, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", farba);
            m.SetColor("_Color", farba);
            m.SetFloat("_Smoothness", hladkost);
            m.SetFloat("_Metallic", kov);
            if (ziara.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", ziara.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string zlozka, string meno, Color farba)
        {
            var m = Novy(zlozka, meno, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", farba);
            m.SetColor("_Color", farba);
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    // ============================================================ pomocné

    static GameObject Kocka(string meno, Transform rodic, Vector3 poz, Vector3 mierka, Material mat) =>
        Diel(PrimitiveType.Cube, meno, rodic, poz, mierka, mat);

    static GameObject Diel(PrimitiveType typ, string meno, Transform rodic, Vector3 poz, Vector3 mierka, Material mat, Vector3? rot = null)
    {
        var go = GameObject.CreatePrimitive(typ);
        go.name = meno;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // ozdoba nesmie mať collider
        go.transform.SetParent(rodic, false);
        go.transform.localPosition = poz;
        go.transform.localScale = mierka;
        if (rot.HasValue) go.transform.localRotation = Quaternion.Euler(rot.Value);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static TextMeshPro Text(string meno, Transform rodic, Vector3 poz, Vector2 velkost, string text, Color farba)
    {
        var go = new GameObject(meno);
        go.transform.SetParent(rodic, false);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = farba;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 20f;
        tmp.rectTransform.sizeDelta = velkost;
        go.transform.localPosition = poz;
        return tmp;
    }

    static T NajdiAsset<T>(string meno, string filter) where T : Object
    {
        foreach (string guid in AssetDatabase.FindAssets($"{meno} {filter}"))
        {
            string cesta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(cesta) == meno) return AssetDatabase.LoadAssetAtPath<T>(cesta);
        }
        return null;
    }

    static string ZlozkaTimu()
    {
        string[] guidy = AssetDatabase.FindAssets("KasinoKolesoStastiaBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoKolesoStastiaBuilder.cs";
        string editor = Path.GetDirectoryName(cestaSkriptu).Replace('\\', '/');
        string tim = Path.GetDirectoryName(editor).Replace('\\', '/');
        return string.IsNullOrEmpty(tim) ? "Assets" : tim;
    }

    static string Zlozka(string rodic, string meno)
    {
        string cesta = rodic + "/" + meno;
        if (!AssetDatabase.IsValidFolder(cesta)) AssetDatabase.CreateFolder(rodic, meno);
        return cesta;
    }
}
