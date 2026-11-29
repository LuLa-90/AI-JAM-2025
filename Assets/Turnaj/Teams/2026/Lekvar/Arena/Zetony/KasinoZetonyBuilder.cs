using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor nástroj: postaví 3D kasínové žetóny so symbolmi kariet a kopy žetónov.
/// Menu v hornej lište Unity: Kasino → Vytvor žetóny
/// Potrebuje textúry Zeton_Srdce, Zeton_Pika, Zeton_Karo a Zeton_Kriz (PNG) kdekoľvek v Assets.
/// Prefaby sa uložia do priečinka „Zetony“ vedľa priečinka Editor (napr. Assets/Tim LeKvÁr/Zetony).
/// Žetóny NEMAJÚ collider ani skript – sú to čisté ozdoby (validácia na ne nič nehlási).
/// </summary>
public static class KasinoZetonyBuilder
{
    // rozmery žetónu v metroch (robot má asi 0,35 m) – meniť sa dajú aj neskôr cez Scale
    const float Polomer = 0.1f;
    const float Hrubka = 0.025f;
    const int Segmentov = 64;

    // rozloženie textúry: hore štvorec s lícom žetónu, dole pás s okrajom (1024 × 1280 px)
    const float HranicaV = 0.2f;   // 256 / 1280

    static readonly (string meno, Color farba)[] Druhy =
    {
        ("Zeton_Srdce", new Color(0.75f, 0.07f, 0.11f)),
        ("Zeton_Pika", new Color(0.09f, 0.09f, 0.11f)),
        ("Zeton_Karo", new Color(0.09f, 0.27f, 0.69f)),
        ("Zeton_Kriz", new Color(0.05f, 0.45f, 0.22f)),
    };

    [MenuItem("Kasino/Vytvor žetóny")]
    public static void VytvorZetony()
    {
        string zlozka = ZlozkaZetonov();
        string zlozkaMat = Zlozka(zlozka, "Materialy");
        var mesh = SietZetonu(zlozka + "/Zeton_Mesh.asset");

        // 1) jednotlivé žetóny
        var prefaby = new List<GameObject>();
        foreach (var (meno, farba) in Druhy)
        {
            var textura = NajdiTexturu(meno);
            if (textura == null) Debug.LogWarning($"[Kasino] Nenašiel som textúru {meno}.png – žetón bude iba jednofarebný.");
            var mat = VytvorMaterial(zlozkaMat, meno, textura, farba);

            var go = new GameObject(meno);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            string cesta = $"{zlozka}/{meno}.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, cesta);
            Object.DestroyImmediate(go);
            prefaby.Add(AssetDatabase.LoadAssetAtPath<GameObject>(cesta));
        }

        // 2) kopy žetónov
        KopaVysoka(prefaby, zlozka);
        KopaTri(prefaby, zlozka);
        KopaRozsypana(prefaby, zlozka);

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(zlozka));
        Debug.Log($"[Kasino] Hotovo: 4 žetóny a 3 kopy v priečinku {zlozka}");
    }

    // ------------------------------------------------------------ kopy

    /// <summary>Jedna vysoká kopa z rôznych žetónov, mierne nakrivo.</summary>
    static void KopaVysoka(List<GameObject> prefaby, string zlozka)
    {
        var nahoda = new System.Random(7);
        var koren = new GameObject("Kopa_Vysoka");
        for (int i = 0; i < 12; i++)
        {
            var p = prefaby[nahoda.Next(prefaby.Count)];
            Poloz(p, koren.transform, new Vector3(Nahoda(nahoda, 0.004f), i * Hrubka, Nahoda(nahoda, 0.004f)), (float)nahoda.NextDouble() * 360f);
        }
        UlozKopu(koren, zlozka);
    }

    /// <summary>Tri kopy vedľa seba, každá jednej farby a inej výšky.</summary>
    static void KopaTri(List<GameObject> prefaby, string zlozka)
    {
        var nahoda = new System.Random(11);
        var koren = new GameObject("Kopa_Tri");
        int[] vysky = { 5, 9, 3 };
        for (int k = 0; k < 3; k++)
        {
            var p = prefaby[k % prefaby.Count];
            float x = (k - 1) * Polomer * 2.15f;
            for (int i = 0; i < vysky[k]; i++)
                Poloz(p, koren.transform, new Vector3(x + Nahoda(nahoda, 0.003f), i * Hrubka, Nahoda(nahoda, 0.003f)), (float)nahoda.NextDouble() * 360f);
        }
        UlozKopu(koren, zlozka);
    }

    /// <summary>Žetóny rozsypané po zemi, niektoré opreté o iné.</summary>
    static void KopaRozsypana(List<GameObject> prefaby, string zlozka)
    {
        var nahoda = new System.Random(23);
        var koren = new GameObject("Kopa_Rozsypana");
        for (int i = 0; i < 8; i++)
        {
            var p = prefaby[i % prefaby.Count];
            float uhol = i * 45f + Nahoda(nahoda, 15f);
            float vzdialenost = 0.08f + (float)nahoda.NextDouble() * 0.22f;
            var poz = Quaternion.Euler(0f, uhol, 0f) * Vector3.forward * vzdialenost;
            bool opreta = i % 3 == 2; // každý tretí je trochu naklonený, akoby ležal na inom
            var z = Poloz(p, koren.transform, new Vector3(poz.x, opreta ? Hrubka * 0.8f : 0f, poz.z), (float)nahoda.NextDouble() * 360f);
            if (opreta) z.transform.localRotation = Quaternion.Euler(Nahoda(nahoda, 10f), (float)nahoda.NextDouble() * 360f, Nahoda(nahoda, 10f));
        }
        UlozKopu(koren, zlozka);
    }

    static GameObject Poloz(GameObject prefab, Transform rodic, Vector3 pozicia, float otocenieY)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rodic);
        go.transform.localPosition = pozicia;
        go.transform.localRotation = Quaternion.Euler(0f, otocenieY, 0f);
        return go;
    }

    static float Nahoda(System.Random r, float rozsah) => ((float)r.NextDouble() * 2f - 1f) * rozsah;

    static void UlozKopu(GameObject koren, string zlozka)
    {
        PrefabUtility.SaveAsPrefabAsset(koren, $"{zlozka}/{koren.name}.prefab");
        Object.DestroyImmediate(koren);
    }

    // ------------------------------------------------------------ 3D tvar žetónu

    /// <summary>Vytvorí (alebo aktualizuje) sieť žetónu: horné a spodné líce + okraj. Spodok je vo výške 0.</summary>
    static Mesh SietZetonu(string cesta)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(cesta);
        bool nova = mesh == null;
        if (nova) mesh = new Mesh { name = "Zeton" };

        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        const float okraj = 0.985f; // kúsok od kraja textúry, aby nepresvital pás okraja

        // horné líce (pozerá hore)
        int stredHore = v.Count;
        v.Add(new Vector3(0f, Hrubka, 0f)); n.Add(Vector3.up); uv.Add(UvLica(0f, 0f, false));
        for (int i = 0; i < Segmentov; i++)
        {
            float a = i * 2f * Mathf.PI / Segmentov;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            v.Add(new Vector3(c * Polomer, Hrubka, s * Polomer)); n.Add(Vector3.up); uv.Add(UvLica(c * okraj, s * okraj, false));
        }
        for (int i = 0; i < Segmentov; i++)
        {
            tri.Add(stredHore);
            tri.Add(stredHore + 1 + (i + 1) % Segmentov);
            tri.Add(stredHore + 1 + i);
        }

        // spodné líce (pozerá dole, textúra otočená, aby nebola zrkadlová)
        int stredDole = v.Count;
        v.Add(new Vector3(0f, 0f, 0f)); n.Add(Vector3.down); uv.Add(UvLica(0f, 0f, true));
        for (int i = 0; i < Segmentov; i++)
        {
            float a = i * 2f * Mathf.PI / Segmentov;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            v.Add(new Vector3(c * Polomer, 0f, s * Polomer)); n.Add(Vector3.down); uv.Add(UvLica(c * okraj, s * okraj, true));
        }
        for (int i = 0; i < Segmentov; i++)
        {
            tri.Add(stredDole);
            tri.Add(stredDole + 1 + i);
            tri.Add(stredDole + 1 + (i + 1) % Segmentov);
        }

        // okraj (pás dookola)
        int zaciatok = v.Count;
        for (int i = 0; i <= Segmentov; i++)
        {
            float a = i * 2f * Mathf.PI / Segmentov;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            float u = i / (float)Segmentov;
            var smer = new Vector3(c, 0f, s);
            v.Add(new Vector3(c * Polomer, Hrubka, s * Polomer)); n.Add(smer); uv.Add(new Vector2(u, HranicaV - 0.01f));
            v.Add(new Vector3(c * Polomer, 0f, s * Polomer)); n.Add(smer); uv.Add(new Vector2(u, 0.01f));
        }
        for (int i = 0; i < Segmentov; i++)
        {
            int h0 = zaciatok + 2 * i, d0 = h0 + 1, h1 = h0 + 2, d1 = h0 + 3;
            tri.Add(h0); tri.Add(h1); tri.Add(d0);
            tri.Add(h1); tri.Add(d1); tri.Add(d0);
        }

        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        if (nova) AssetDatabase.CreateAsset(mesh, cesta);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>Bod na líci (x, y od -1 do 1) → miesto v hornom štvorci textúry.</summary>
    static Vector2 UvLica(float x, float y, bool otocit)
    {
        float u = 0.5f + 0.5f * (otocit ? -x : x);
        float v = 0.5f + 0.5f * y;
        return new Vector2(u, HranicaV + v * (1f - HranicaV));
    }

    // ------------------------------------------------------------ materiály a textúry

    static Material VytvorMaterial(string zlozka, string meno, Texture2D textura, Color farba)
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
        var zakladna = textura != null ? Color.white : farba; // s textúrou nefarbíme, farby sú v obrázku
        m.SetColor("_BaseColor", zakladna);
        m.SetColor("_Color", zakladna);
        m.SetTexture("_BaseMap", textura);
        m.SetTexture("_MainTex", textura);
        m.SetFloat("_Smoothness", 0.45f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D NajdiTexturu(string meno)
    {
        foreach (string guid in AssetDatabase.FindAssets(meno + " t:Texture2D"))
        {
            string cesta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(cesta) != meno) continue;

            // pás okraja sa opakuje dookola (U), zvisle nesmie pretekať (V)
            if (AssetImporter.GetAtPath(cesta) is TextureImporter imp &&
                (imp.wrapModeU != TextureWrapMode.Repeat || imp.wrapModeV != TextureWrapMode.Clamp || imp.maxTextureSize < 2048))
            {
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(cesta);
        }
        return null;
    }

    // ------------------------------------------------------------ priečinky

    /// <summary>Priečinok „Zetony“ vedľa priečinka Editor, v ktorom leží tento skript.</summary>
    static string ZlozkaZetonov()
    {
        string[] guidy = AssetDatabase.FindAssets("KasinoZetonyBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoZetonyBuilder.cs";
        string editor = Path.GetDirectoryName(cestaSkriptu).Replace('\\', '/');
        string tim = Path.GetDirectoryName(editor).Replace('\\', '/');
        if (string.IsNullOrEmpty(tim)) tim = "Assets";
        return Zlozka(tim, "Zetony");
    }

    static string Zlozka(string rodic, string meno)
    {
        string cesta = rodic + "/" + meno;
        if (!AssetDatabase.IsValidFolder(cesta)) AssetDatabase.CreateFolder(rodic, meno);
        return cesta;
    }
}
