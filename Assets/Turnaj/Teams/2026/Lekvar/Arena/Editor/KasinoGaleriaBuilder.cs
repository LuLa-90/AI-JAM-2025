using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor nástroj: vyvýšená galéria (tribúna) okolo arény pre hracie automaty.
///
/// Menu:
///   Kasino → Vytvor galériu (najprv vyber arénu)
///   Kasino → Polož vybrané na tribúnu a otoč do stredu
///
/// Tribúna začína 3,35 m od stredu – stále za rotujúcimi kamerami 1/3 (3,05 m) a kamerou zblízka 2 (3,34 m).
/// Čakacia kamera (obieha 4,4 m od stredu vo výške 2,4 m) letí tesne nad horným stupňom, preto je tribúna
/// nižšia a vysoké automaty treba dávať skôr k prednej hrane horného stupňa.
/// Keď už tribúna existuje, prestavia sa a všetko, čo na nej stojí (aj kolesá šťastia pod koreňom arény),
/// sa posunie spolu s ňou.
/// Nemá žiadne collidery (pravidlo 6.3.3). Počas tréningu sa sama schová (KasinoSkryPriTreningu).
/// Tvar osemuholníka sa odmeria z collidera steny, takže sedí s arénou.
/// </summary>
public static class KasinoGaleriaBuilder
{
    // vzdialenosti od stredu arény k stredu strany osemuholníka (m)
    const float StupenDolnyOd = 3.35f;
    const float StupenHornyOd = 3.7f;
    const float TribunaDo = 4.45f;
    const float SalaOd = 2.6f;          // tmavá podlaha sály začína pod okrajom arény
    const float SalaPresah = 0.6f;      // o koľko je podlaha sály širšia než tribúna

    // výšky (m); podlaha arény je vo výške 0, spodok platformy arény asi -0,21
    const float VyskaDolny = 0.2f;
    const float VyskaHorny = 0.45f;
    const float VyskaSaly = -0.215f;
    const float SpodokTribuny = -0.215f;

    const string MenoGalerie = "Galeria";
    const string MenoTribuny = "Tribuna";

    // ============================================================ 1. tribúna

    [MenuItem("Kasino/Vytvor galériu (najprv vyber arénu)")]
    public static void Vytvor()
    {
        var arena = Selection.activeTransform;
        if (arena == null)
        {
            Dialog("Najprv v Hierarchy klikni na koreň arény (ArenaKasino) a potom spusti tento príkaz.");
            return;
        }

        var uhly = UhlyRohov(arena);
        string zlozka = Zlozka(ZlozkaTimu(), "Galeria");
        string zlozkaMat = Zlozka(zlozka, "Materialy");

        var koberec = Mat(zlozkaMat, "Galeria_Koberec", new Color(0.32f, 0.04f, 0.07f), 0.1f);
        var tmava = Mat(zlozkaMat, "Galeria_Tmava", new Color(0.05f, 0.04f, 0.05f), 0.5f);
        var sala = Mat(zlozkaMat, "Sala_Koberec", new Color(0.09f, 0.03f, 0.04f), 0.1f);
        var led = Mat(zlozkaMat, "Galeria_LED", new Color(1f, 0.75f, 0.35f), 0.5f, new Color(1f, 0.7f, 0.25f) * 3f);

        // galéria: ak už existuje, ponecháme ju (aj s automatmi) a prestavíme iba tribúnu
        var galeria = arena.Find(MenoGalerie);
        if (galeria == null)
        {
            var go = NovyObjekt(MenoGalerie, arena);
            go.AddComponent<KasinoSkryPriTreningu>();
            Undo.RegisterCreatedObjectUndo(go, "Galéria");
            galeria = go.transform;
        }
        // starú tribúnu najprv odmeriame (aby sme vedeli posunúť to, čo na nej stojí), potom ju zmažeme
        var normaly = NormalyStran(uhly);
        var staraTribuna = galeria.Find(MenoTribuny);
        StaraTribuna stara = null;
        if (staraTribuna != null)
        {
            stara = ZmerajTribunu(staraTribuna, arena, normaly);
            Undo.DestroyObjectImmediate(staraTribuna.gameObject);
        }

        var tribuna = NovyObjekt(MenoTribuny, galeria);
        Undo.RegisterCreatedObjectUndo(tribuna, "Tribúna");

        Diel(tribuna.transform, "Podlaha_Sala", Prstenec(zlozka, "Sala", uhly, SalaOd, TribunaDo + SalaPresah, VyskaSaly - 0.045f, VyskaSaly), sala, tmava);
        Diel(tribuna.transform, "Stupen_Dolny", Prstenec(zlozka, "StupenDolny", uhly, StupenDolnyOd, StupenHornyOd, SpodokTribuny, VyskaDolny), koberec, tmava);
        Diel(tribuna.transform, "Stupen_Horny", Prstenec(zlozka, "StupenHorny", uhly, StupenHornyOd, TribunaDo, SpodokTribuny, VyskaHorny), koberec, tmava);
        // svietiace pásy na prednej hrane oboch stupňov
        Diel(tribuna.transform, "LED_Dolny", Prstenec(zlozka, "LEDDolny", uhly, StupenDolnyOd - 0.005f, StupenDolnyOd + 0.02f, VyskaDolny - 0.03f, VyskaDolny - 0.01f), led, led);
        Diel(tribuna.transform, "LED_Horny", Prstenec(zlozka, "LEDHorny", uhly, StupenHornyOd - 0.005f, StupenHornyOd + 0.02f, VyskaHorny - 0.03f, VyskaHorny - 0.01f), led, led);

        // automaty, žetóny a kolesá šťastia zo starej tribúny presunieme na novú
        int posunute = 0;
        if (stara != null && (Mathf.Abs(stara.dolnyOd - StupenDolnyOd) > 0.01f || Mathf.Abs(stara.tribunaDo - TribunaDo) > 0.01f ||
                              Mathf.Abs(stara.vyskaHorny - VyskaHorny) > 0.005f || Mathf.Abs(stara.vyskaDolny - VyskaDolny) > 0.005f))
            posunute = PosunObjekty(arena, galeria, stara, normaly);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
        Selection.activeGameObject = galeria.gameObject;
        string posun = posunute > 0 ? $" Na novú tribúnu som presunul {posunute} objektov." : "";
        Debug.Log($"[Kasino] Galéria hotová. Automaty daj pod objekt '{MenoGalerie}' – horný stupeň je {StupenHornyOd}–{TribunaDo} m od stredu vo výške {VyskaHorny} m.{posun}");
    }

    // ============================================================ posun objektov pri prestavbe

    class StaraTribuna
    {
        public float dolnyOd, hornyOd, tribunaDo, vyskaDolny, vyskaHorny;
    }

    static StaraTribuna ZmerajTribunu(Transform tribuna, Transform arena, List<Vector2> normaly)
    {
        var dolny = tribuna.Find("Stupen_Dolny");
        var horny = tribuna.Find("Stupen_Horny");
        var mfD = dolny != null ? dolny.GetComponent<MeshFilter>() : null;
        var mfH = horny != null ? horny.GetComponent<MeshFilter>() : null;
        if (mfD == null || mfH == null || mfD.sharedMesh == null || mfH.sharedMesh == null) return null;
        var bodyD = mfD.sharedMesh.vertices.Select(v => arena.InverseTransformPoint(dolny.TransformPoint(v))).ToList();
        var bodyH = mfH.sharedMesh.vertices.Select(v => arena.InverseTransformPoint(horny.TransformPoint(v))).ToList();
        if (bodyD.Count == 0 || bodyH.Count == 0) return null;
        return new StaraTribuna
        {
            dolnyOd = bodyD.Min(p => Apotema(p, normaly)),
            hornyOd = bodyH.Min(p => Apotema(p, normaly)),
            tribunaDo = bodyH.Max(p => Apotema(p, normaly)),
            vyskaDolny = bodyD.Max(p => p.y),
            vyskaHorny = bodyH.Max(p => p.y),
        };
    }

    /// <summary>Vzdialenosť bodu od stredu arény meraná kolmo na najbližšiu stranu osemuholníka.</summary>
    static float Apotema(Vector3 p, List<Vector2> normaly)
    {
        var q = new Vector2(p.x, p.z);
        return normaly.Max(n => Vector2.Dot(q, n));
    }

    static int PosunObjekty(Transform arena, Transform galeria, StaraTribuna s, List<Vector2> normaly)
    {
        bool NaTribune(Transform t)
        {
            float d = Apotema(arena.InverseTransformPoint(t.position), normaly);
            return d >= s.dolnyOd - 0.6f && d <= s.tribunaDo + 0.6f;
        }

        // všetko pod galériou (okrem tribúny) – aj keď je to schované v pomocných skupinách
        var objekty = new List<Transform>();
        void Zber(Transform rodic, int hlbka)
        {
            foreach (Transform c in rodic)
            {
                if (c.name == MenoTribuny) continue;
                if (NaTribune(c)) objekty.Add(c);
                else if (hlbka < 3) Zber(c, hlbka + 1);
            }
        }
        Zber(galeria, 0);

        // kolesá šťastia sú pod koreňom arény (nie pod galériou), ale tiež stoja na tribúne
        foreach (var mb in arena.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null && mb.GetType().Name == "LuckyWheel" && !mb.transform.IsChildOf(galeria) && NaTribune(mb.transform))
                objekty.Add(mb.transform);

        int pocet = 0;
        foreach (var t in objekty.Distinct())
        {
            Vector3 p = arena.InverseTransformPoint(t.position);
            float d = Apotema(p, normaly);
            if (d < 0.01f) continue;

            // na ktorom stupni stál: najprv podľa výšky, inak podľa vzdialenosti
            bool horny = Mathf.Abs(p.y - s.vyskaHorny) < 0.06f || (Mathf.Abs(p.y - s.vyskaDolny) >= 0.06f && d >= s.hornyOd - 0.05f);
            bool dolny = !horny && (Mathf.Abs(p.y - s.vyskaDolny) < 0.06f || d >= s.dolnyOd - 0.05f);

            float novaD;
            if (horny)
            {
                novaD = StupenHornyOd + (d - s.hornyOd) * (TribunaDo - StupenHornyOd) / Mathf.Max(0.01f, s.tribunaDo - s.hornyOd);
                p.y += VyskaHorny - s.vyskaHorny;
            }
            else if (dolny)
            {
                novaD = StupenDolnyOd + (d - s.dolnyOd) * (StupenHornyOd - StupenDolnyOd) / Mathf.Max(0.01f, s.hornyOd - s.dolnyOd);
                p.y += VyskaDolny - s.vyskaDolny;
            }
            else novaD = d - (s.dolnyOd - StupenDolnyOd);   // stojí pred tribúnou na podlahe sály

            // posun po priamke zo stredu arény – otočenie ostáva, automat stále pozerá do stredu
            float k = novaD / d;
            p.x *= k;
            p.z *= k;
            Undo.RecordObject(t, "Posuň na novú tribúnu");
            t.position = arena.TransformPoint(p);
            pocet++;
        }
        return pocet;
    }

    // ============================================================ 2. pomôcka na automaty

    [MenuItem("Kasino/Polož vybrané na tribúnu a otoč do stredu")]
    public static void PolozNaTribunu()
    {
        var vybrane = Selection.transforms;
        if (vybrane.Length == 0)
        {
            Dialog("Najprv v Hierarchy vyber automaty (alebo kopy žetónov), ktoré stoja na tribúne.");
            return;
        }

        int hotovo = 0;
        foreach (var t in vybrane)
        {
            var galeria = NajdiGaleriu(t);
            if (galeria == null || galeria.parent == null) continue;
            var arena = galeria.parent;
            var normaly = NormalyStran(UhlyRohov(arena));

            // poloha v súradniciach arény a najbližšia strana osemuholníka
            Vector3 p = arena.InverseTransformPoint(t.position);
            var plocha = new Vector2(p.x, p.z);
            Vector2 strana = normaly.OrderByDescending(n => Vector2.Dot(plocha, n)).First();
            float vzdialenost = Vector2.Dot(plocha, strana);

            // koleso šťastia musí ostať priamo pod koreňom arény (galéria sa pri tréningu skrýva),
            // všetko ostatné ide pod galériu
            bool koleso = t.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m != null && m.GetType().Name == "LuckyWheel");
            var rodic = koleso ? arena : galeria;
            if (t.parent != rodic) Undo.SetTransformParent(t, rodic, "Polož na tribúnu");
            Undo.RecordObject(t, "Polož na tribúnu");
            if (vzdialenost >= StupenHornyOd) p.y = VyskaHorny + 0.004f;
            else if (vzdialenost >= StupenDolnyOd) p.y = VyskaDolny + 0.004f;
            t.position = arena.TransformPoint(p);
            // predok automatu (-Z) pozerá do stredu arény, kolmo na stranu tribúny
            t.rotation = arena.rotation * Quaternion.LookRotation(new Vector3(strana.x, 0f, strana.y), Vector3.up);
            hotovo++;
        }

        if (hotovo == 0) Dialog("Vybrané objekty nie sú v aréne s galériou. Najprv spusti Kasino → Vytvor galériu.");
        else Debug.Log($"[Kasino] Položené na tribúnu a otočené do stredu: {hotovo}");
    }

    [MenuItem("Kasino/Polož vybrané na tribúnu a otoč do stredu", true)]
    static bool PolozNaTribunuDostupne() => Selection.transforms.Length > 0;

    static Transform NajdiGaleriu(Transform t)
    {
        // vybraný objekt môže byť pod galériou alebo hocikde v aréne
        for (var x = t; x != null; x = x.parent)
        {
            if (x.GetComponent<KasinoSkryPriTreningu>() != null && x.name == MenoGalerie) return x;
            var g = x.Find(MenoGalerie);
            if (g != null && g != t) return g;
        }
        return null;
    }

    // ============================================================ tvar

    /// <summary>Osemuholníkový prstenec od vzdialenosti aOd po aDo (ku stredu strany), od výšky y0 po y1.
    /// Podsieť 0 = vrch (koberec), podsieť 1 = boky.</summary>
    static Mesh Prstenec(string zlozka, string meno, List<float> uhly, float aOd, float aDo, float y0, float y1)
    {
        int n = uhly.Count;
        float k = 1f / Mathf.Cos(Mathf.PI / n);   // zo vzdialenosti ku strane na vzdialenosť k rohu
        Vector3 Bod(int i, float a, float y)
        {
            float u = uhly[i % n] * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(u) * a * k, y, Mathf.Sin(u) * a * k);
        }

        var v = new List<Vector3>();
        var nor = new List<Vector3>();
        var uv = new List<Vector2>();
        var vrch = new List<int>();
        var boky = new List<int>();

        void Stena(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 smer, List<int> ciel)
        {
            // otočíme poradie bodov tak, aby predná strana smerovala na stranu „smer“
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), smer) < 0f) { var x = b; b = d; d = x; }
            var normala = Vector3.Cross(b - a, c - a).normalized;
            int z = v.Count;
            foreach (var q in new[] { a, b, c, d })
            {
                v.Add(q);
                nor.Add(normala);
                uv.Add(Mathf.Abs(normala.y) > 0.5f ? new Vector2(q.x, q.z) * 0.5f : new Vector2((q.x + q.z) * 0.5f, q.y));
            }
            ciel.AddRange(new[] { z, z + 1, z + 2, z, z + 2, z + 3 });
        }

        for (int i = 0; i < n; i++)
        {
            int j = i + 1;
            Vector3 vnuI0 = Bod(i, aOd, y0), vnuJ0 = Bod(j, aOd, y0), vnuI1 = Bod(i, aOd, y1), vnuJ1 = Bod(j, aOd, y1);
            Vector3 vonI0 = Bod(i, aDo, y0), vonJ0 = Bod(j, aDo, y0), vonI1 = Bod(i, aDo, y1), vonJ1 = Bod(j, aDo, y1);
            Vector3 stred = (vonI1 + vonJ1) / 2f;
            Vector3 von = new Vector3(stred.x, 0f, stred.z).normalized;

            Stena(vnuI1, vonI1, vonJ1, vnuJ1, Vector3.up, vrch);   // vrch
            Stena(vonI0, vonJ0, vonJ1, vonI1, von, boky);           // vonkajší bok
            Stena(vnuI0, vnuJ0, vnuJ1, vnuI1, -von, boky);          // predný bok (k aréne)
        }

        string cesta = $"{zlozka}/Mesh_{meno}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(cesta);
        bool nova = mesh == null;
        if (nova) mesh = new Mesh { name = meno };
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetNormals(nor);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(vrch, 0);
        mesh.SetTriangles(boky, 1);
        mesh.RecalculateBounds();
        if (nova) AssetDatabase.CreateAsset(mesh, cesta);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void Diel(Transform rodic, string meno, Mesh mesh, Material vrch, Material boky)
    {
        var go = NovyObjekt(meno, rodic);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = new[] { vrch, boky };
        r.shadowCastingMode = ShadowCastingMode.On;
    }

    // ============================================================ meranie arény

    /// <summary>Uhly rohov osemuholníka (stupne, v súradniciach arény) z collidera steny; bez neho 22,5° + 45° × k.</summary>
    static List<float> UhlyRohov(Transform arena)
    {
        var stena = arena.GetComponentsInChildren<MeshCollider>(true)
            .Where(m => !m.isTrigger && m.sharedMesh != null)
            .OrderByDescending(m => m.name == "Cylinder.001").ThenBy(m => m.convex)
            .FirstOrDefault();
        var vysledok = new List<float>();
        if (stena != null)
        {
            var body = stena.sharedMesh.vertices.Select(v => arena.InverseTransformPoint(stena.transform.TransformPoint(v))).ToList();
            float rMin = body.Min(p => new Vector2(p.x, p.z).magnitude);
            float rMax = body.Max(p => new Vector2(p.x, p.z).magnitude);
            var uhly = body.Where(p => new Vector2(p.x, p.z).magnitude < (rMin + rMax) / 2f)
                .Select(p => Mathf.Repeat(Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg, 360f))
                .OrderBy(u => u);
            foreach (var u in uhly)
                if (vysledok.Count == 0 || u - vysledok[vysledok.Count - 1] > 2f) vysledok.Add(u);
            if (vysledok.Count > 1 && vysledok[0] + 360f - vysledok[vysledok.Count - 1] < 2f) vysledok.RemoveAt(vysledok.Count - 1);
        }
        if (vysledok.Count < 3)
        {
            vysledok.Clear();
            for (int k = 0; k < 8; k++) vysledok.Add(22.5f + 45f * k);
        }
        return vysledok;
    }

    /// <summary>Smery von z arény kolmo na každú stranu osemuholníka.</summary>
    static List<Vector2> NormalyStran(List<float> uhly)
    {
        var normaly = new List<Vector2>();
        for (int i = 0; i < uhly.Count; i++)
        {
            float a = uhly[i];
            float b = uhly[(i + 1) % uhly.Count];
            if (b < a) b += 360f;
            float stred = (a + b) / 2f * Mathf.Deg2Rad;
            normaly.Add(new Vector2(Mathf.Cos(stred), Mathf.Sin(stred)));
        }
        return normaly;
    }

    // ============================================================ pomocné

    static GameObject NovyObjekt(string meno, Transform rodic)
    {
        var go = new GameObject(meno);
        SceneManager.MoveGameObjectToScene(go, rodic.gameObject.scene); // funguje aj v úprave prefabu
        go.transform.SetParent(rodic, false);
        return go;
    }

    static Material Mat(string zlozka, string meno, Color farba, float hladkost, Color? ziara = null)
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
        if (ziara.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", ziara.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Priečinok tímu = nadradený priečinok priečinka Editor, v ktorom leží tento skript.</summary>
    static string ZlozkaTimu()
    {
        string[] guidy = AssetDatabase.FindAssets("KasinoGaleriaBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoGaleriaBuilder.cs";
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
