using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor nástroj: postaví okraj arény z obrích hracích kariet a stĺpov zo žetónov.
/// Menu: Kasino → Vytvor stenu z kariet (najprv vyber arénu)
///
/// Čo robí:
///  1) nájde neviditeľný collider steny (Cylinder.001) a odmeria z neho rohy osemuholníka,
///  2) na každú stranu postaví karty presne do miesta steny (collider sa NEMENÍ – pravidlo 6.3.2),
///  3) do rohov postaví stĺpy zo žetónov (prefaby z Kasino → Vytvor žetóny),
///  4) vypne vzhľad pôvodného skla (ArenaPosts → Mesh Renderer).
/// Karty a žetóny nemajú collider ani skript – validácia na ne nič nehlási.
/// Potrebuje textúru Karty_Atlas.png kdekoľvek v Assets.
/// </summary>
public static class KasinoStenaBuilder
{
    // mriežka v Karty_Atlas.png: 5 × 5 buniek, 24 líc a v poslednej bunke rub
    const int Stlpcov = 5, Riadkov = 5;
    const int BunkaW = 520, BunkaH = 720, KartaW = 500, KartaH = 700, Okraj = 10;
    const int AtlasW = Stlpcov * BunkaW, AtlasH = Riadkov * BunkaH;
    const int PocetLic = 24;

    const float HrubkaKarty = 0.012f;
    const float HrubkaZetonu = 0.025f;   // rovnaké ako v KasinoZetonyBuilder
    const float MierkaZetonu = 0.8f;     // žetóny v stĺpoch sú trochu menšie, aby nevyčnievali zo steny
    const string MenoSteny = "StenaKariet";

    [MenuItem("Kasino/Vytvor stenu z kariet (najprv vyber arénu)")]
    public static void Vytvor()
    {
        var arena = Selection.activeTransform;
        if (arena == null)
        {
            Dialog("Najprv v Hierarchy klikni na koreň arény (ArenaKasino) a potom spusti tento príkaz.");
            return;
        }

        var stena = NajdiStenu(arena, out var podlaha);
        if (stena == null)
        {
            Dialog("Vo vybranom objekte som nenašiel collider steny (Cylinder.001). Vyber koreň arény (ArenaKasino).");
            return;
        }

        var atlas = NajdiAtlas();
        if (atlas == null)
        {
            Dialog("Nenašiel som obrázok Karty_Atlas.png. Pretiahni ho do projektu (napr. Tim LeKvÁr/StenaKariet) a skús znova.");
            return;
        }

        // ---------------------------------------------------- rozmery steny v súradniciach arény
        var body = stena.sharedMesh.vertices
            .Select(v => arena.InverseTransformPoint(stena.transform.TransformPoint(v)))
            .ToList();
        float rMin = body.Min(p => Plocha(p).magnitude);
        float rMax = body.Max(p => Plocha(p).magnitude);
        float rStred = (rMin + rMax) / 2f;           // stred hrúbky steny
        float vrchSteny = body.Max(p => p.y);
        float podlahaY = 0.002f;
        if (podlaha != null)
            podlahaY = podlaha.sharedMesh.vertices.Max(v => arena.InverseTransformPoint(podlaha.transform.TransformPoint(v)).y);

        var uhly = UhlyRohov(body, rStred);
        if (uhly.Count < 3)
        {
            Dialog($"Nepodarilo sa nájsť rohy steny (našiel som {uhly.Count}).");
            return;
        }

        // ---------------------------------------------------- materiály
        string zlozkaMat = Zlozka(Zlozka(ZlozkaTimu(), "StenaKariet"), "Materialy");
        var matLica = new List<Material>();
        for (int i = 0; i < PocetLic; i++) matLica.Add(MatKarty(zlozkaMat, atlas, i));
        var matRub = MatKarty(zlozkaMat, atlas, PocetLic);
        var matHrana = MatFarba(zlozkaMat, "Karta_Hrana", new Color(0.95f, 0.93f, 0.88f));

        // ---------------------------------------------------- stará stena preč, nová stena
        var stara = arena.Find(MenoSteny);
        if (stara != null) Undo.DestroyObjectImmediate(stara.gameObject);

        var koren = NovyObjekt(MenoSteny, arena);
        Undo.RegisterCreatedObjectUndo(koren, "Stena z kariet");
        var nahoda = new System.Random(4);

        float vyskaKarty = Mathf.Min(0.7f, vrchSteny - podlahaY - 0.01f);
        float sirkaKarty = vyskaKarty * 5f / 7f;     // pomer skutočnej hracej karty
        Vector3 Roh(float uhol) => new Vector3(Mathf.Cos(uhol * Mathf.Deg2Rad) * rStred, podlahaY, Mathf.Sin(uhol * Mathf.Deg2Rad) * rStred);

        int lice = 0;
        for (int k = 0; k < uhly.Count; k++)
        {
            Vector3 a = Roh(uhly[k]);
            Vector3 b = Roh(uhly[(k + 1) % uhly.Count]);
            Vector3 stredStrany = (a + b) / 2f;
            Vector3 pozdlz = (b - a).normalized;
            Vector3 von = new Vector3(stredStrany.x, 0f, stredStrany.z).normalized;
            float dlzka = Vector3.Distance(a, b);
            int pocet = Mathf.Max(1, Mathf.FloorToInt((dlzka - 0.2f) / (sirkaKarty + 0.02f)));

            var strana = NovyObjekt($"Strana_{k + 1}", koren.transform);
            for (int j = 0; j < pocet; j++)
            {
                float posun = (j - (pocet - 1) / 2f) * (sirkaKarty + 0.02f);
                float naklon = Nahoda(nahoda, 4f);   // trochu nakrivo, akoby ich niekto opieral
                float zdvih = Mathf.Abs(Mathf.Sin(naklon * Mathf.Deg2Rad)) * sirkaKarty / 2f + 0.002f;
                var poz = stredStrany + pozdlz * posun;
                poz.y = podlahaY + vyskaKarty / 2f + zdvih;
                // +Z karty smeruje von z arény, líce (-Z) do stredu
                var rot = Quaternion.LookRotation(von, Vector3.up) * Quaternion.Euler(0f, 0f, naklon);
                Karta(strana.transform, $"Karta_{j + 1}", poz, rot, sirkaKarty, vyskaKarty, matLica[lice % PocetLic], matRub, matHrana);
                lice++;
            }
        }

        // ---------------------------------------------------- stĺpy zo žetónov v rohoch
        var zetony = new[] { "Zeton_Srdce", "Zeton_Pika", "Zeton_Karo", "Zeton_Kriz" }
            .Select(NajdiPrefab).Where(p => p != null).ToList();
        if (zetony.Count > 0)
        {
            float hrubka = HrubkaZetonu * MierkaZetonu;
            int vrstiev = Mathf.RoundToInt(vyskaKarty / hrubka);
            for (int k = 0; k < uhly.Count; k++)
            {
                var stlp = NovyObjekt($"Stlp_{k + 1}", koren.transform);
                stlp.transform.localPosition = Roh(uhly[k]);
                for (int i = 0; i < vrstiev; i++)
                {
                    var z = (GameObject)PrefabUtility.InstantiatePrefab(zetony[nahoda.Next(zetony.Count)], stlp.transform);
                    z.transform.localPosition = new Vector3(Nahoda(nahoda, 0.003f), i * hrubka, Nahoda(nahoda, 0.003f));
                    z.transform.localRotation = Quaternion.Euler(0f, (float)nahoda.NextDouble() * 360f, 0f);
                    z.transform.localScale = Vector3.one * MierkaZetonu;
                }
            }
        }
        else
        {
            Debug.LogWarning("[Kasino] Nenašiel som prefaby žetónov (spusti Kasino → Vytvor žetóny). Stĺpy v rohoch vynechávam.");
        }

        // ---------------------------------------------------- pôvodné sklo schováme (collider steny ostáva)
        var sklo = arena.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "ArenaPosts");
        if (sklo != null && sklo.enabled)
        {
            Undo.RecordObject(sklo, "Skry sklo");
            sklo.enabled = false;
        }

        EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
        Selection.activeGameObject = koren;
        Debug.Log($"[Kasino] Stena z kariet hotová: {lice} kariet, {uhly.Count} rohov (polomer {rStred:0.00} m, výška kariet {vyskaKarty:0.00} m).");
    }

    // ============================================================ stavba

    static void Karta(Transform rodic, string meno, Vector3 poz, Quaternion rot, float w, float h, Material lice, Material rub, Material hrana)
    {
        var karta = NovyObjekt(meno, rodic);
        karta.transform.localPosition = poz;
        karta.transform.localRotation = rot;
        Primitiv(PrimitiveType.Cube, "Hrana", karta.transform, Vector3.zero, Quaternion.identity, new Vector3(w, h, HrubkaKarty), hrana);
        Primitiv(PrimitiveType.Quad, "Lice", karta.transform, new Vector3(0f, 0f, -HrubkaKarty / 2f - 0.0008f), Quaternion.identity, new Vector3(w, h, 1f), lice);
        Primitiv(PrimitiveType.Quad, "Rub", karta.transform, new Vector3(0f, 0f, HrubkaKarty / 2f + 0.0008f), Quaternion.Euler(0f, 180f, 0f), new Vector3(w, h, 1f), rub);
    }

    static GameObject NovyObjekt(string meno, Transform rodic)
    {
        var go = new GameObject(meno);
        SceneManager.MoveGameObjectToScene(go, rodic.gameObject.scene); // funguje aj v úprave prefabu
        go.transform.SetParent(rodic, false);
        return go;
    }

    static GameObject Primitiv(PrimitiveType typ, string meno, Transform rodic, Vector3 poz, Quaternion rot, Vector3 mierka, Material mat)
    {
        var go = GameObject.CreatePrimitive(typ);
        go.name = meno;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // ozdoba nesmie mať collider
        SceneManager.MoveGameObjectToScene(go, rodic.gameObject.scene);
        go.transform.SetParent(rodic, false);
        go.transform.localPosition = poz;
        go.transform.localRotation = rot;
        go.transform.localScale = mierka;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ============================================================ meranie steny

    static MeshCollider NajdiStenu(Transform arena, out MeshCollider podlaha)
    {
        var vsetky = arena.GetComponentsInChildren<MeshCollider>(true)
            .Where(m => !m.isTrigger && m.sharedMesh != null).ToList();
        // v neutrálnej aréne: Cylinder.001 = stena (nekonvexná), Cylinder = podlaha (konvexná)
        var stena = vsetky.FirstOrDefault(m => m.name == "Cylinder.001") ?? vsetky.FirstOrDefault(m => !m.convex);
        podlaha = vsetky.FirstOrDefault(m => m.name == "Cylinder" && m != stena) ?? vsetky.FirstOrDefault(m => m.convex && m != stena);
        return stena;
    }

    /// <summary>Uhly rohov osemuholníka (vo stupňoch) z vnútorných bodov steny.</summary>
    static List<float> UhlyRohov(List<Vector3> body, float rStred)
    {
        var uhly = body.Where(p => Plocha(p).magnitude < rStred)
            .Select(p => Mathf.Repeat(Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg, 360f))
            .OrderBy(u => u).ToList();
        var vysledok = new List<float>();
        foreach (var u in uhly)
            if (vysledok.Count == 0 || u - vysledok[vysledok.Count - 1] > 2f) vysledok.Add(u);
        // posledný roh blízko 360° je ten istý ako prvý blízko 0°
        if (vysledok.Count > 1 && vysledok[0] + 360f - vysledok[vysledok.Count - 1] < 2f) vysledok.RemoveAt(vysledok.Count - 1);
        return vysledok;
    }

    static Vector2 Plocha(Vector3 p) => new Vector2(p.x, p.z);

    static float Nahoda(System.Random r, float rozsah) => ((float)r.NextDouble() * 2f - 1f) * rozsah;

    // ============================================================ materiály a súbory

    static Material MatKarty(string zlozka, Texture2D atlas, int index)
    {
        string meno = index < PocetLic ? $"Karta_{index:00}" : "Karta_Rub";
        var m = NovyMaterial(zlozka, meno);
        int stlpec = index % Stlpcov, riadok = index / Stlpcov;
        var mierka = new Vector2(KartaW / (float)AtlasW, KartaH / (float)AtlasH);
        var posun = new Vector2((stlpec * BunkaW + Okraj) / (float)AtlasW, 1f - (riadok * BunkaH + Okraj + KartaH) / (float)AtlasH);
        m.SetColor("_BaseColor", Color.white);
        m.SetColor("_Color", Color.white);
        foreach (var vlastnost in new[] { "_BaseMap", "_MainTex" })
        {
            m.SetTexture(vlastnost, atlas);
            m.SetTextureScale(vlastnost, mierka);
            m.SetTextureOffset(vlastnost, posun);
        }
        m.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MatFarba(string zlozka, string meno, Color farba)
    {
        var m = NovyMaterial(zlozka, meno);
        m.SetColor("_BaseColor", farba);
        m.SetColor("_Color", farba);
        m.SetFloat("_Smoothness", 0.4f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material NovyMaterial(string zlozka, string meno)
    {
        string cesta = $"{zlozka}/{meno}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(cesta);
        if (m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, cesta);
        return m;
    }

    static Texture2D NajdiAtlas()
    {
        foreach (string guid in AssetDatabase.FindAssets("Karty_Atlas t:Texture2D"))
        {
            string cesta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(cesta) != "Karty_Atlas") continue;
            // veľký obrázok: necháme ho v plnej kvalite a bez opakovania na okrajoch
            if (AssetImporter.GetAtPath(cesta) is TextureImporter imp &&
                (imp.maxTextureSize < 4096 || imp.wrapMode != TextureWrapMode.Clamp))
            {
                imp.maxTextureSize = 4096;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(cesta);
        }
        return null;
    }

    static GameObject NajdiPrefab(string meno)
    {
        foreach (string guid in AssetDatabase.FindAssets(meno + " t:Prefab"))
        {
            string cesta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(cesta) == meno) return AssetDatabase.LoadAssetAtPath<GameObject>(cesta);
        }
        return null;
    }

    /// <summary>Priečinok tímu = nadradený priečinok priečinka Editor, v ktorom leží tento skript.</summary>
    static string ZlozkaTimu()
    {
        string[] guidy = AssetDatabase.FindAssets("KasinoStenaBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoStenaBuilder.cs";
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

    static void Dialog(string text) => EditorUtility.DisplayDialog("Kasino", text, "OK");
}
