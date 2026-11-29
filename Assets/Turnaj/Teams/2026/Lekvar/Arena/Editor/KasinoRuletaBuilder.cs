using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Editor nástroj: do stredu arény zapustí 3D ruletu pod sklenenú podlahu.
/// Menu: Kasino → Vytvor 3D ruletu pod sklom (najprv vyber arénu)
///       Kasino → Odstráň 3D ruletu (vráti podlahu)
///
/// Čo robí:
///  1) v obrázku podlahy (Quad s Kasino_podlaha.png) vyreže kruhový otvor presne tam, kde je nakreslená ruleta,
///  2) skryje stredný osemuholník podlahy ArenaMain (iba vzhľad – collider podlahy sa NEMENÍ, pravidlo 6.3.2),
///  3) pod podlahu postaví 3D ruletu: misu s dráhou a diamantmi, točiaci sa rotor s 37 jamkami a číslami,
///     zlatý kríž v strede, guľôčku a LED pásik okolo,
///  4) navrch dá sklenený kruh so zlatým rámom.
/// Nič z toho nemá collider – roboty jazdia po pôvodnom (neviditeľnom) collideri podlahy.
/// Potrebuje Ruleta_Cisla.png (a voliteľne Ruleta_Sklo.png) a skript KasinoRuleta.cs.
/// </summary>
public static class KasinoRuletaBuilder
{
    const string MenoRulety = "Ruleta3D";
    const float PomerRuletyNaObrazku = 0.2275f; // polomer rulety na Kasino_podlaha.png ako časť šírky obrázka
    const float MaxPolomer = 1.08f;             // stredný osemuholník ArenaMain má vpísanú kružnicu 1,086 m
    const float PolomerObruby = 1.2f;           // pokryje celý stredný osemuholník (opísaná kružnica 1,175 m)
    const int PocetJamiek = 37;
    const float PolomerGulicky = 0.02f;
    static readonly int[] Poradie = { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1,
                                      20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };

    // submeshe
    const int MisaLak = 0, MisaMahagon = 1, MisaJavor = 2;
    const int RotorCisla = 0, RotorChrom = 1, RotorMahagon = 2, RotorZlato = 3;

    // ============================================================ menu

    [MenuItem("Kasino/Vytvor 3D ruletu pod sklom (najprv vyber arénu)")]
    public static void Vytvor()
    {
        var arena = NajdiArenu(Selection.activeTransform);
        if (arena == null)
        {
            Dialog("Najprv v Hierarchy klikni na koreň arény (ArenaKasino) a potom spusti tento príkaz.");
            return;
        }

        var cisla = NajdiAsset<Texture2D>("Ruleta_Cisla", "t:Texture2D");
        if (cisla == null)
        {
            Dialog("Nenašiel som obrázok Ruleta_Cisla.png. Pretiahni ho do projektu (napr. Tim LeKvÁr/Ruleta3D) a skús znova.");
            return;
        }
        var skloTex = NajdiAsset<Texture2D>("Ruleta_Sklo", "t:Texture2D");

        // stará ruleta preč (aj s vrátením podlahy), aby sa dal príkaz spustiť viackrát
        var stara = arena.Find(MenoRulety);
        if (stara != null) ZrusRuletu(stara.gameObject);

        // ---------------------------------------------------- ArenaMain: stredný osemuholník podlahy
        var mainT = Potomok(arena, "ArenaMain");
        var mainR = mainT != null ? mainT.GetComponent<MeshRenderer>() : null;
        var mainF = mainT != null ? mainT.GetComponent<MeshFilter>() : null;
        if (mainR == null || mainF == null || mainF.sharedMesh == null)
        {
            Dialog("V aréne som nenašiel ArenaMain (vzhľad podlahy). Vyber koreň arény (ArenaKasino).");
            return;
        }
        int slot = NajdiStrednuPodlahu(mainF, arena, out float podlahaY);
        if (slot < 0 || slot >= mainR.sharedMaterials.Length)
        {
            Dialog("Nepodarilo sa nájsť stred podlahy v ArenaMain. Je to aréna skopírovaná z NeutralArena?");
            return;
        }

        string zlozka = Zlozka(ZlozkaTimu(), "Ruleta3D");
        string zlozkaMat = Zlozka(zlozka, "Materialy");
        var mat = new Materialy(zlozkaMat, cisla, skloTex);

        // pôvodný materiál stredu podlahy (ak už je skrytý z predošlého pokusu, zoberieme iný z ArenaMain)
        var povodny = mainR.sharedMaterials[slot];
        if (povodny == mat.neviditelny)
            povodny = mainR.sharedMaterials.LastOrDefault(m => m != null && m != mat.neviditelny);

        // ---------------------------------------------------- obrázok podlahy (Quad)
        var podlaha = NajdiObrazokPodlahy(arena, podlahaY, mainR);
        float polomer = 1.07f;
        float vrchY = 0f;                       // výška vrchu podlahy nad ArenaMain (v súradniciach rulety)
        Mesh podlahaPovodna = null;
        var hlasenia = new List<string>();
        if (podlaha != null)
        {
            podlahaPovodna = podlaha.sharedMesh;
            // podlaha má ešte otvor z predošlej rulety, ktorú niekto zmazal ručne → pôvodná bola obyčajný Quad
            if (podlahaPovodna.name == "Ruleta_Podlaha_s_otvorom")
                podlahaPovodna = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (ZmerajObrazok(podlaha, arena, out Vector3 stredObr, out float rObr))
            {
                polomer = rObr + 0.005f;
                float posun = new Vector2(stredObr.x, stredObr.z).magnitude;
                if (posun > 0.03f)
                    hlasenia.Add($"obrázok podlahy nie je v strede arény (posun {posun * 100f:0} cm) – nastav podlahe Position X = 0 a Z = 0");
            }
            else hlasenia.Add("obrázok podlahy sa nedal zmerať, použil som polomer 1,07 m");
            vrchY = Mathf.Max(0f, arena.InverseTransformPoint(podlaha.transform.position).y - podlahaY);
        }
        else hlasenia.Add("nenašiel som Quad s obrázkom Kasino_podlaha – otvor v podlahe zakryje iba obruba");

        if (polomer > MaxPolomer)
        {
            hlasenia.Add($"ruleta na obrázku je väčšia ({polomer:0.00} m) než otvor v ArenaMain, zmenšil som ju na {MaxPolomer:0.00} m");
            polomer = MaxPolomer;
        }
        polomer = Mathf.Max(0.5f, polomer);
        float skloY = vrchY + 0.0015f;

        // otvor v obrázku podlahy pripravíme skôr, než v aréne niečo zmeníme
        Mesh otvor = null;
        if (podlaha != null)
        {
            otvor = PodlahaSOtvorom(podlaha, arena, arena.TransformPoint(new Vector3(0f, podlahaY, 0f)), polomer);
            if (otvor == null)
            {
                Dialog("Do obrázka podlahy sa nedal vyrezať otvor – obrázok (Quad) nepokrýva stred arény. " +
                       "Skontroluj, že podlaha má Position X = 0 a Z = 0, a skús znova.");
                return;
            }
        }

        // ---------------------------------------------------- stavba
        var koren = new GameObject(MenoRulety);
        Undo.RegisterCreatedObjectUndo(koren, "3D ruleta");
        koren.transform.SetParent(arena, false);
        koren.transform.localPosition = new Vector3(0f, podlahaY, 0f);
        koren.transform.localRotation = Quaternion.identity;
        koren.transform.localScale = Vector3.one;

        float R = polomer;
        float uholNuly = 90f + 180f / PocetJamiek;          // jamka „0“ na začiatku smeruje na +Z
        float th0 = uholNuly * Mathf.Deg2Rad;

        // misa (nehybná)
        Diel("Misa", koren.transform, UlozMesh(Misa(R, vrchY, th0), zlozka, "Ruleta_Misa"),
             mat.lak, mat.mahagon, mat.javor);
        Diel("Diamanty", koren.transform, UlozMesh(Diamanty(R), zlozka, "Ruleta_Diamanty"), mat.chrom);
        Diel("LED", koren.transform, UlozMesh(Led(R, vrchY), zlozka, "Ruleta_LED"), mat.led);
        Diel("Obruba_otvoru", koren.transform, UlozMesh(Obruba(R, Mathf.Clamp(vrchY * 0.5f, 0.0001f, 0.0003f)), zlozka, "Ruleta_Obruba"),
             povodny != null ? povodny : mat.sedaPodlaha);

        // rotor (točí sa)
        var rotor = new GameObject("Rotor").transform;
        rotor.SetParent(koren.transform, false);
        Diel("Telo", rotor, UlozMesh(Rotor(R, th0), zlozka, "Ruleta_Rotor"),
             mat.cisla, mat.chrom, mat.mahagon, mat.zlato);
        Diel("Prieciky", rotor, UlozMesh(Prieciky(R, th0), zlozka, "Ruleta_Prieciky"), mat.chrom);
        Kriz(rotor, R, mat.zlato);

        // guľôčka
        var gulicka = Primitiv(PrimitiveType.Sphere, "Gulicka", koren.transform,
                               new Vector3(0.94f * R, -0.036f, 0f), Vector3.one * PolomerGulicky * 2f, mat.gulicka);
        gulicka.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // sklo a zlatý rám navrchu
        var sklo = Diel("Sklo", koren.transform, UlozMesh(Sklo(R + 0.01f, skloY), zlozka, "Ruleta_Sklo"), mat.sklo);
        sklo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Diel("Ram", koren.transform, UlozMesh(Ram(R, skloY), zlozka, "Ruleta_Ram"), mat.zlato);

        // animácia
        var skript = koren.AddComponent<KasinoRuleta>();
        skript.rotor = rotor;
        skript.gulicka = gulicka.transform;
        skript.polomerGulicky = PolomerGulicky;
        skript.polomerDrahy = 0.959f * R - PolomerGulicky - 0.0015f;
        skript.polomerJamiek = 0.5575f * R;
        skript.pocetJamiek = PocetJamiek;
        skript.uholNuly = uholNuly;
        skript.profilPadu = new[]
        {
            new Vector2(skript.polomerDrahy, -0.0565f),
            new Vector2(0.905f * R, -0.058f),
            new Vector2(0.705f * R, -0.098f),
            new Vector2(0.700f * R, -0.1002f),
            new Vector2(0.610f * R, -0.108f),
            new Vector2(0.605f * R, -0.118f),
            new Vector2(0.505f * R, -0.118f),
        };

        // ---------------------------------------------------- úpravy arény (iba vzhľad)
        Undo.RecordObject(mainR, "Skry stred podlahy");
        var mats = mainR.sharedMaterials;
        mats[slot] = mat.neviditelny;
        mainR.sharedMaterials = mats;
        skript.arenaMain = mainR;
        skript.skrytySlot = slot;
        skript.skrytyMaterial = povodny;

        if (podlaha != null)
        {
            Undo.RecordObject(podlaha, "Otvor v podlahe");
            podlaha.sharedMesh = UlozMesh(otvor, zlozka, "Ruleta_Podlaha_s_otvorom");
            skript.podlaha = podlaha;
            skript.podlahaPovodna = podlahaPovodna;

            // collider na Quade je proti pravidlám (nové collidery musia byť trigger) a zavadzal by
            foreach (var c in podlaha.GetComponents<Collider>())
                if (!c.isTrigger)
                {
                    Undo.DestroyObjectImmediate(c);
                    hlasenia.Add("z obrázka podlahy som odstránil Mesh Collider (pravidlo 6.3 – nové collidery musia byť trigger)");
                }
        }

        var znacka = Potomok(arena, "ArenaMarking");
        var znackaR = znacka != null ? znacka.GetComponent<Renderer>() : null;
        if (znackaR != null && znackaR.enabled)
        {
            Undo.RecordObject(znackaR, "Skry kruh v strede");
            znackaR.enabled = false;
            skript.znacka = znackaR;
        }

        EditorUtility.SetDirty(skript);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
        Selection.activeGameObject = koren;

        string extra = hlasenia.Count > 0 ? "\n • " + string.Join("\n • ", hlasenia) : "";
        Debug.Log($"[Kasino] 3D ruleta hotová (polomer {R:0.000} m, sklo {skloY * 1000f:0.0} mm nad podlahou).{extra}");
    }

    [MenuItem("Kasino/Odstráň 3D ruletu (vráti podlahu)")]
    public static void Odstran()
    {
        var arena = NajdiArenu(Selection.activeTransform);
        var ruleta = arena != null ? arena.Find(MenoRulety) : null;
        if (ruleta == null)
        {
            Dialog("Vyber koreň arény, v ktorej je Ruleta3D.");
            return;
        }
        ZrusRuletu(ruleta.gameObject);
        EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
        Debug.Log("[Kasino] 3D ruleta odstránená, podlaha je ako predtým.");
    }

    static void ZrusRuletu(GameObject ruleta)
    {
        var k = ruleta.GetComponent<KasinoRuleta>();
        if (k != null)
        {
            if (k.podlaha != null && k.podlahaPovodna != null)
            {
                Undo.RecordObject(k.podlaha, "Vráť podlahu");
                k.podlaha.sharedMesh = k.podlahaPovodna;
            }
            if (k.arenaMain != null && k.skrytySlot >= 0 && k.skrytySlot < k.arenaMain.sharedMaterials.Length && k.skrytyMaterial != null)
            {
                Undo.RecordObject(k.arenaMain, "Vráť stred podlahy");
                var mats = k.arenaMain.sharedMaterials;
                mats[k.skrytySlot] = k.skrytyMaterial;
                k.arenaMain.sharedMaterials = mats;
            }
            if (k.znacka != null)
            {
                Undo.RecordObject(k.znacka, "Vráť kruh v strede");
                k.znacka.enabled = true;
            }
        }
        Undo.DestroyObjectImmediate(ruleta);
    }

    // ============================================================ hľadanie v aréne

    static Transform NajdiArenu(Transform t)
    {
        if (t == null) return null;
        var uhol = t.GetComponentInParent<Turnaj.ArenaViewAngle>(true);
        if (uhol != null) return uhol.transform;
        for (var x = t; x != null; x = x.parent)
            if (x.GetComponentsInChildren<Turnaj.SpawnPoint>(true).Length >= 2) return x;
        return Potomok(t.root, "ArenaMain") != null ? t.root : null;
    }

    static Transform Potomok(Transform koren, string meno) =>
        koren.GetComponentsInChildren<Transform>(true).FirstOrDefault(c => c != koren && c.name == meno);

    // submesh ArenaMain, ktorý je plochý osemuholník v strede podlahy (opísaná kružnica 1,175 m)
    static int NajdiStrednuPodlahu(MeshFilter mf, Transform arena, out float vyska)
    {
        var mesh = mf.sharedMesh;
        vyska = 0.0013f;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            var b = BoundsVArene(mesh.GetSubMesh(i).bounds, mf.transform, arena);
            if (b.size.y < 0.01f && Mathf.Abs(b.center.x) < 0.05f && Mathf.Abs(b.center.z) < 0.05f &&
                b.size.x > 1.8f && b.size.x < 2.6f && b.size.z > 1.8f && b.size.z < 2.6f)
            {
                vyska = b.max.y;
                return i;
            }
        }
        // záloha: v arenaModel.fbx je stred podlahy druhý materiál
        return mesh.subMeshCount == 4 ? 1 : -1;
    }

    static Texture HlavnaTextura(Material m)
    {
        if (m == null) return null;
        if (m.HasProperty("_BaseMap")) return m.GetTexture("_BaseMap");
        if (m.HasProperty("_MainTex")) return m.GetTexture("_MainTex");
        return null;
    }

    static Bounds BoundsVArene(Bounds b, Transform t, Transform arena)
    {
        var vysledok = new Bounds(arena.InverseTransformPoint(t.TransformPoint(b.min)), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            vysledok.Encapsulate(arena.InverseTransformPoint(t.TransformPoint(p)));
        }
        return vysledok;
    }

    static MeshFilter NajdiObrazokPodlahy(Transform arena, float podlahaY, MeshRenderer mainR)
    {
        MeshFilter najlepsi = null;
        float najvacsia = 0f;
        foreach (var r in arena.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r == mainR) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            bool kasino = r.sharedMaterials.Any(m =>
            {
                var tex = HlavnaTextura(m);
                return tex != null && (tex.name.StartsWith("Kasino_podlaha") || tex.name.StartsWith("Kasino_bez_sukna") ||
                                       tex.name.StartsWith("Podlaha_Kasino"));
            });
            if (!kasino) continue;
            var b = BoundsVArene(mf.sharedMesh.bounds, mf.transform, arena);
            if (b.size.y > 0.05f || Mathf.Abs(b.center.y - podlahaY) > 0.05f) continue;
            float plocha = b.size.x * b.size.z;
            if (plocha > najvacsia)
            {
                najvacsia = plocha;
                najlepsi = mf;
            }
        }
        return najlepsi;
    }

    // ============================================================ obrázok podlahy: rovina, UV a otvor

    // rovina sietky podlahy: dve osi, v ktorých leží (tretia je najtenšia)
    struct Rovina
    {
        public int a, b, k;
        public float stredK;
        public Vector2 pa, uva;
        public float m00, m01, m10, m11;        // uv = uva + M (p - pa)

        public Vector2 P(Vector3 v) => new Vector2(v[a], v[b]);
        public Vector3 V(Vector2 p) { var v = Vector3.zero; v[a] = p.x; v[b] = p.y; v[k] = stredK; return v; }
        public Vector2 UV(Vector2 p) { var d = p - pa; return uva + new Vector2(m00 * d.x + m01 * d.y, m10 * d.x + m11 * d.y); }
        public Vector2 ZUV(Vector2 uv)
        {
            var d = uv - uva;
            float det = m00 * m11 - m01 * m10;
            return pa + new Vector2((m11 * d.x - m01 * d.y) / det, (-m10 * d.x + m00 * d.y) / det);
        }
    }

    static bool ZistiRovinu(Mesh m, out Rovina r)
    {
        r = new Rovina();
        var v = m.vertices;
        var uv = m.uv;
        if (v.Length < 3 || uv.Length != v.Length) return false;
        var s = m.bounds.size;
        r.k = s.x <= s.y && s.x <= s.z ? 0 : (s.y <= s.z ? 1 : 2);
        r.a = (r.k + 1) % 3;
        r.b = (r.k + 2) % 3;
        r.stredK = m.bounds.center[r.k];

        // tri vrcholy, ktoré tvoria čo najväčší trojuholník
        var rr = r;
        var p = v.Select(x => rr.P(x)).ToArray();
        int i0 = 0;
        int i1 = Enumerable.Range(0, p.Length).OrderByDescending(i => (p[i] - p[i0]).sqrMagnitude).First();
        int i2 = Enumerable.Range(0, p.Length).OrderByDescending(i => Mathf.Abs(Kriz2(p[i1] - p[i0], p[i] - p[i0]))).First();
        Vector2 e1 = p[i1] - p[i0], e2 = p[i2] - p[i0];
        Vector2 f1 = uv[i1] - uv[i0], f2 = uv[i2] - uv[i0];
        float det = e1.x * e2.y - e2.x * e1.y;
        if (Mathf.Abs(det) < 1e-9f) return false;
        r.pa = p[i0];
        r.uva = uv[i0];
        r.m00 = (f1.x * e2.y - f2.x * e1.y) / det;
        r.m01 = (-f1.x * e2.x + f2.x * e1.x) / det;
        r.m10 = (f1.y * e2.y - f2.y * e1.y) / det;
        r.m11 = (-f1.y * e2.x + f2.y * e1.x) / det;
        return Mathf.Abs(r.m00 * r.m11 - r.m01 * r.m10) > 1e-9f;
    }

    static float Kriz2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    // kde je na obrázku nakreslená ruleta (stred a polomer v súradniciach arény)
    static bool ZmerajObrazok(MeshFilter podlaha, Transform arena, out Vector3 stred, out float polomer)
    {
        stred = Vector3.zero;
        polomer = 0f;
        if (!ZistiRovinu(podlaha.sharedMesh, out var rov)) return false;
        Vector3 DoAreny(Vector2 uv) => arena.InverseTransformPoint(podlaha.transform.TransformPoint(rov.V(rov.ZUV(uv))));
        stred = DoAreny(new Vector2(0.5f, 0.5f));
        float ru = (DoAreny(new Vector2(0.5f + PomerRuletyNaObrazku, 0.5f)) - stred).magnitude;
        float rv = (DoAreny(new Vector2(0.5f, 0.5f + PomerRuletyNaObrazku)) - stred).magnitude;
        polomer = (ru + rv) / 2f;
        return polomer > 0.1f;
    }

    // nová sieť podlahy: ten istý obdĺžnik s tými istými UV, ale s kruhovým otvorom v strede arény
    static Mesh PodlahaSOtvorom(MeshFilter podlaha, Transform arena, Vector3 stredSvet, float R)
    {
        var src = podlaha.sharedMesh;
        if (!ZistiRovinu(src, out var rov)) return null;
        var t = podlaha.transform;
        var bmin = rov.P(src.bounds.min);
        var bmax = rov.P(src.bounds.max);
        var c = rov.P(t.InverseTransformPoint(stredSvet));
        if (c.x <= bmin.x || c.y <= bmin.y || c.x >= bmax.x || c.y >= bmax.y) return null;

        var n = src.normals.Length > 0 ? src.normals[0] : Vector3.zero;
        if (n == Vector3.zero) { n = Vector3.zero; n[rov.k] = 1f; }
        var tris = src.triangles;
        if (tris.Length >= 3)
        {
            // smer, ktorým je predná strana pôvodnej sietky
            var v = src.vertices;
            var f = Vector3.Cross(v[tris[1]] - v[tris[0]], v[tris[2]] - v[tris[0]]);
            if (f.sqrMagnitude > 1e-12f && Vector3.Dot(f, n) < 0f) n = -n;
        }

        // uhly okolo stredu (vo svete): rovnomerne + presne do rohov obdĺžnika
        var stredA = arena.InverseTransformPoint(stredSvet);
        float UholRohu(Vector2 p)
        {
            var w = arena.InverseTransformPoint(t.TransformPoint(rov.V(p))) - stredA;
            return Mathf.Repeat(Mathf.Atan2(w.z, w.x), 2f * Mathf.PI);
        }
        var uhly = new List<float>();
        const int N = 128;
        for (int i = 0; i < N; i++) uhly.Add(2f * Mathf.PI * i / N);
        uhly.Add(UholRohu(new Vector2(bmin.x, bmin.y)));
        uhly.Add(UholRohu(new Vector2(bmax.x, bmin.y)));
        uhly.Add(UholRohu(new Vector2(bmin.x, bmax.y)));
        uhly.Add(UholRohu(new Vector2(bmax.x, bmax.y)));
        uhly.Sort();

        var s = new Stavba(1);
        var vnut = new List<int>();
        var von = new List<int>();
        float posledny = -1f;
        foreach (float th in uhly)
        {
            if (th - posledny < 1e-4f) continue;
            posledny = th;
            var bodA = stredA + new Vector3(Mathf.Cos(th) * R, 0f, Mathf.Sin(th) * R);
            var pin = rov.P(t.InverseTransformPoint(arena.TransformPoint(bodA)));
            var smer = pin - c;
            float k = float.MaxValue;
            if (smer.x > 1e-7f) k = Mathf.Min(k, (bmax.x - c.x) / smer.x);
            if (smer.x < -1e-7f) k = Mathf.Min(k, (bmin.x - c.x) / smer.x);
            if (smer.y > 1e-7f) k = Mathf.Min(k, (bmax.y - c.y) / smer.y);
            if (smer.y < -1e-7f) k = Mathf.Min(k, (bmin.y - c.y) / smer.y);
            if (k < 1f) k = 1f;                    // otvor väčší než obrázok – iba pre istotu
            var pout = c + smer * k;
            vnut.Add(s.Vrchol(rov.V(pin), n, rov.UV(pin)));
            von.Add(s.Vrchol(rov.V(pout), n, rov.UV(pout)));
        }
        for (int i = 0; i < vnut.Count; i++)
        {
            int j = (i + 1) % vnut.Count;
            s.Troj(0, vnut[i], von[i], vnut[j], n);
            s.Troj(0, vnut[j], von[i], von[j], n);
        }
        return s.Mesh("Podlaha_s_otvorom");
    }

    // ============================================================ siete rulety (súradnice rulety: Y = 0 je vrch ArenaMain)

    // misa: obloženie, okraj, dráha guľôčky, šikmá časť, lem pod rotor
    static Mesh Misa(float R, float vrch, float th0)
    {
        var s = new Stavba(3);
        const int N = 128;
        Soustruh(s, MisaLak, P(R, (1.000f, vrch), (1.000f, -0.020f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, MisaMahagon, P(R, (1.000f, -0.020f), (0.980f, -0.020f), (0.970f, -0.0215f), (0.963f, -0.025f), (0.960f, -0.030f)),
                 N, th0, 1f, 0f, 1f, true);
        Soustruh(s, MisaJavor, P(R, (0.960f, -0.030f), (0.959f, -0.045f), (0.955f, -0.051f), (0.947f, -0.055f), (0.936f, -0.057f),
                 (0.905f, -0.058f)), N, th0, 1f, 0f, 1f, true);
        Soustruh(s, MisaMahagon, P(R, (0.905f, -0.058f), (0.705f, -0.098f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, MisaLak, P(R, (0.705f, -0.098f), (0.703f, -0.106f)), N, th0, 1f, 0f, 1f, false);
        return s.Mesh("Ruleta_Misa");
    }

    // rotor: čísla, jamky, kužeľ so zlatými pásmi, zlatý stred
    static Mesh Rotor(float R, float th0)
    {
        var s = new Stavba(4);
        const int N = PocetJamiek * 4;
        Soustruh(s, RotorCisla, P(R, (0.712f, -0.100f), (0.610f, -0.108f)), N, th0, 1f, 0.97f, 0.53f, false);
        Soustruh(s, RotorChrom, P(R, (0.610f, -0.108f), (0.610f, -0.118f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, RotorCisla, P(R, (0.610f, -0.118f), (0.505f, -0.118f)), N, th0, 1f, 0.45f, 0.05f, false);
        Soustruh(s, RotorChrom, P(R, (0.505f, -0.118f), (0.505f, -0.104f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, RotorZlato, P(R, (0.505f, -0.104f), (0.480f, -0.1015f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, RotorMahagon, P(R, (0.480f, -0.1015f), (0.150f, -0.072f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, RotorZlato, P(R, (0.150f, -0.072f), (0.120f, -0.069f)), N, th0, 1f, 0f, 1f, false);
        Soustruh(s, RotorZlato, P(R, (0.120f, -0.069f), (0.080f, -0.0655f), (0.040f, -0.0635f), (0.0f, -0.063f)), N, th0, 1f, 0f, 1f, true);
        return s.Mesh("Ruleta_Rotor");
    }

    // priečky medzi jamkami
    static Mesh Prieciky(float R, float th0)
    {
        var s = new Stavba(1);
        for (int i = 0; i < PocetJamiek; i++)
        {
            float th = th0 - 2f * Mathf.PI * i / PocetJamiek;
            var radial = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
            var tang = new Vector3(-radial.z, 0f, radial.x);
            var stred = radial * (0.5575f * R) + Vector3.up * (-0.1118f);
            Kvader(s, 0, stred, radial * (0.0525f * R), Vector3.up * 0.0062f, tang * 0.003f);
        }
        return s.Mesh("Ruleta_Prieciky");
    }

    // 8 chrómových diamantov na šikmej časti misy
    static Mesh Diamanty(float R)
    {
        var s = new Stavba(1);
        float r = 0.80f * R;
        float y = Mathf.Lerp(-0.098f, -0.058f, (0.80f - 0.705f) / (0.905f - 0.705f)) + 0.0008f;
        var tr0 = new Vector3(0.2f * R, 0.040f, 0f).normalized;   // smer svahu (von a hore) pri uhle 0
        for (int i = 0; i < 8; i++)
        {
            float th = (22.5f + 45f * i) * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
            var tang = new Vector3(-radial.z, 0f, radial.x);
            var tr = (radial * tr0.x + Vector3.up * tr0.y).normalized;
            var nor = Vector3.Cross(tr, tang).normalized;
            if (nor.y < 0f) nor = -nor;
            var c = radial * r + Vector3.up * y;
            bool pozdlzne = i % 2 == 0;
            float dlzka = 0.045f, sirka = 0.016f, vyska = 0.012f;
            var osA = (pozdlzne ? tr : tang) * dlzka;
            var osB = (pozdlzne ? tang : tr) * sirka;
            var hrot = c + nor * vyska;
            var rohy = new[] { c + osA, c + osB, c - osA, c - osB };
            for (int k = 0; k < 4; k++)
            {
                var a = rohy[k];
                var b = rohy[(k + 1) % 4];
                var fn = Vector3.Cross(b - a, hrot - a).normalized;
                if (Vector3.Dot(fn, (a + b) / 2f - c) < 0f) fn = -fn;
                int ia = s.Vrchol(a, fn, Vector2.zero), ib = s.Vrchol(b, fn, Vector2.zero), ih = s.Vrchol(hrot, fn, Vector2.zero);
                s.Troj(0, ia, ib, ih, fn);
            }
        }
        return s.Mesh("Ruleta_Diamanty");
    }

    // svietiaci pásik tesne pod sklom
    static Mesh Led(float R, float vrch)
    {
        var s = new Stavba(1);
        Soustruh(s, 0, P(R, (0.9985f, vrch - 0.003f), (0.9985f, -0.012f)), 128, 0f, 1f, 0f, 1f, false);
        return s.Mesh("Ruleta_LED");
    }

    // medzikružie od okraja rulety po koniec skrytého osemuholníka (pod obrázkom podlahy)
    static Mesh Obruba(float R, float y)
    {
        var s = new Stavba(1);
        Soustruh(s, 0, new[] { new Vector2(PolomerObruby, y), new Vector2(R, y) }, 128, 0f, 1f, 0f, 1f, false);
        return s.Mesh("Ruleta_Obruba");
    }

    static Mesh Sklo(float r, float y)
    {
        var s = new Stavba(1);
        const int N = 128;
        int stred = s.Vrchol(new Vector3(0f, y, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
        var okraj = new List<int>();
        for (int i = 0; i < N; i++)
        {
            float th = 2f * Mathf.PI * i / N;
            float c = Mathf.Cos(th), sn = Mathf.Sin(th);
            okraj.Add(s.Vrchol(new Vector3(c * r, y, sn * r), Vector3.up, new Vector2(0.5f + 0.5f * c, 0.5f + 0.5f * sn)));
        }
        for (int i = 0; i < N; i++) s.Troj(0, stred, okraj[i], okraj[(i + 1) % N], Vector3.up);
        return s.Mesh("Ruleta_Sklo");
    }

    static Mesh Ram(float R, float y)
    {
        var s = new Stavba(1);
        var profil = new[]
        {
            new Vector2(R + 0.024f, y + 0.0004f), new Vector2(R + 0.016f, y + 0.0026f), new Vector2(R + 0.006f, y + 0.0036f),
            new Vector2(R - 0.004f, y + 0.0030f), new Vector2(R - 0.012f, y + 0.0006f),
        };
        Soustruh(s, 0, profil, 160, 0f, 1f, 0f, 1f, true);
        return s.Mesh("Ruleta_Ram");
    }

    // zlatý kríž (turniket) v strede rotora
    static void Kriz(Transform rotor, float R, Material zlato)
    {
        var kriz = new GameObject("Kriz").transform;
        kriz.SetParent(rotor, false);
        Primitiv(PrimitiveType.Cylinder, "Os", kriz, new Vector3(0f, -0.05f, 0f), new Vector3(0.05f, 0.015f, 0.05f), zlato);
        Primitiv(PrimitiveType.Sphere, "Gula", kriz, new Vector3(0f, -0.033f, 0f), Vector3.one * 0.044f, zlato);
        float dlzka = 0.28f * R;
        for (int i = 0; i < 4; i++)
        {
            float uhol = (45f + 90f * i) * Mathf.Deg2Rad;
            var smer = new Vector3(Mathf.Cos(uhol), 0f, Mathf.Sin(uhol));
            var rameno = Primitiv(PrimitiveType.Cylinder, "Rameno", kriz, smer * dlzka / 2f + Vector3.up * -0.047f,
                                  new Vector3(0.012f, dlzka / 2f, 0.012f), zlato);
            rameno.transform.localRotation = Quaternion.FromToRotation(Vector3.up, smer);
            Primitiv(PrimitiveType.Sphere, "Gulka", kriz, smer * dlzka + Vector3.up * -0.047f, Vector3.one * 0.03f, zlato);
        }
    }

    // ============================================================ geometria

    class Stavba
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        readonly List<List<int>> sub = new List<List<int>>();

        public Stavba(int pocet)
        {
            for (int i = 0; i < pocet; i++) sub.Add(new List<int>());
        }

        public int Vrchol(Vector3 p, Vector3 nn, Vector2 t)
        {
            v.Add(p);
            n.Add(nn);
            uv.Add(t);
            return v.Count - 1;
        }

        // trojuholník otočí tak, aby jeho predná strana mierila na „smer“
        public void Troj(int s, int a, int b, int c, Vector3 smer)
        {
            var f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (f.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(f, smer) < 0f) { int x = b; b = c; c = x; }
            sub[s].Add(a);
            sub[s].Add(b);
            sub[s].Add(c);
        }

        public Mesh Mesh(string meno)
        {
            var m = new Mesh { name = meno };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.subMeshCount = sub.Count;
            for (int i = 0; i < sub.Count; i++) m.SetTriangles(sub[i], i);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }

    // body profilu: (časť polomeru, výška v metroch) → (polomer v metroch, výška)
    static Vector2[] P(float R, params (float f, float y)[] body) =>
        body.Select(b => new Vector2(b.f * R, b.y)).ToArray();

    // rotačné teleso z profilu (polomer, výška); u ide v smere hodín od uhla th0, v po dĺžke profilu
    static void Soustruh(Stavba s, int sub, Vector2[] profil, int N, float th0, float uOpak, float v0, float v1, bool hladko)
    {
        int m = profil.Length;
        var nSeg = new Vector2[m - 1];
        var dlzky = new float[m];
        for (int i = 0; i < m - 1; i++)
        {
            var d = profil[i + 1] - profil[i];
            nSeg[i] = new Vector2(d.y, -d.x).normalized;             // normála v rovine (polomer, výška)
            dlzky[i + 1] = dlzky[i] + d.magnitude;
        }
        float spolu = Mathf.Max(1e-6f, dlzky[m - 1]);
        var nBod = new Vector2[m];
        for (int i = 0; i < m; i++)
        {
            var sucet = Vector2.zero;
            if (i > 0) sucet += nSeg[i - 1];
            if (i < m - 1) sucet += nSeg[i];
            nBod[i] = sucet.normalized;
        }

        for (int i = 0; i < m - 1; i++)
        {
            var a = profil[i];
            var b = profil[i + 1];
            if ((b - a).sqrMagnitude < 1e-12f) continue;
            var na = hladko ? nBod[i] : nSeg[i];
            var nb = hladko ? nBod[i + 1] : nSeg[i];
            float va = Mathf.Lerp(v0, v1, dlzky[i] / spolu);
            float vb = Mathf.Lerp(v0, v1, dlzky[i + 1] / spolu);
            int baza = s.v.Count;
            for (int k = 0; k <= N; k++)
            {
                float th = th0 - 2f * Mathf.PI * k / N;
                float c = Mathf.Cos(th), sn = Mathf.Sin(th);
                float u = uOpak * k / N;
                s.Vrchol(new Vector3(a.x * c, a.y, a.x * sn), new Vector3(na.x * c, na.y, na.x * sn), new Vector2(u, va));
                s.Vrchol(new Vector3(b.x * c, b.y, b.x * sn), new Vector3(nb.x * c, nb.y, nb.x * sn), new Vector2(u, vb));
            }
            var ns = nSeg[i];
            for (int k = 0; k < N; k++)
            {
                int A = baza + 2 * k, B = A + 1, C = A + 2, D = A + 3;
                float th = th0 - 2f * Mathf.PI * (k + 0.5f) / N;
                var smer = new Vector3(ns.x * Mathf.Cos(th), ns.y, ns.x * Mathf.Sin(th));
                s.Troj(sub, A, B, C, smer);
                s.Troj(sub, C, B, D, smer);
            }
        }
    }

    // kváder so stredom c a polovičnými osami a, b, d
    static void Kvader(Stavba s, int sub, Vector3 c, Vector3 a, Vector3 b, Vector3 d)
    {
        var osi = new[] { a, b, d };
        for (int o = 0; o < 3; o++)
        {
            var n = osi[o];
            var p = osi[(o + 1) % 3];
            var q = osi[(o + 2) % 3];
            for (int znam = -1; znam <= 1; znam += 2)
            {
                var stred = c + n * znam;
                var nn = (n * znam).normalized;
                int i0 = s.Vrchol(stred - p - q, nn, new Vector2(0, 0));
                int i1 = s.Vrchol(stred + p - q, nn, new Vector2(1, 0));
                int i2 = s.Vrchol(stred - p + q, nn, new Vector2(0, 1));
                int i3 = s.Vrchol(stred + p + q, nn, new Vector2(1, 1));
                s.Troj(sub, i0, i1, i2, nn);
                s.Troj(sub, i2, i1, i3, nn);
            }
        }
    }

    // ============================================================ objekty a materiály

    static GameObject Diel(string meno, Transform rodic, Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(meno);
        go.transform.SetParent(rodic, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }

    static GameObject Primitiv(PrimitiveType typ, string meno, Transform rodic, Vector3 poz, Vector3 mierka, Material mat)
    {
        var go = GameObject.CreatePrimitive(typ);
        go.name = meno;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // ozdoba nesmie mať collider
        go.transform.SetParent(rodic, false);
        go.transform.localPosition = poz;
        go.transform.localScale = mierka;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static Mesh UlozMesh(Mesh m, string zlozka, string meno)
    {
        string cesta = $"{zlozka}/{meno}.asset";
        m.name = meno;
        var stary = AssetDatabase.LoadAssetAtPath<Mesh>(cesta);
        if (stary != null)
        {
            EditorUtility.CopySerialized(m, stary);
            Object.DestroyImmediate(m);
            EditorUtility.SetDirty(stary);
            return stary;
        }
        AssetDatabase.CreateAsset(m, cesta);
        return m;
    }

    class Materialy
    {
        public Material lak, mahagon, javor, chrom, zlato, cisla, gulicka, led, sklo, neviditelny, sedaPodlaha;

        public Materialy(string zlozka, Texture2D cislaTex, Texture2D skloTex)
        {
            NastavTexturu(cislaTex);
            lak = Lit(zlozka, "Ruleta_CiernyLak", new Color(0.035f, 0.03f, 0.03f), 0.9f);
            mahagon = Lit(zlozka, "Ruleta_Mahagon", new Color(0.30f, 0.10f, 0.04f), 0.82f);
            javor = Lit(zlozka, "Ruleta_Javor", new Color(0.80f, 0.60f, 0.38f), 0.75f);
            chrom = Lit(zlozka, "Ruleta_Chrom", new Color(0.92f, 0.92f, 0.95f), 0.93f, 1f);
            zlato = Lit(zlozka, "Ruleta_Zlato", new Color(1f, 0.77f, 0.33f), 0.82f, 1f);
            gulicka = Lit(zlozka, "Ruleta_Gulicka", new Color(0.97f, 0.97f, 0.95f), 0.95f);
            led = Lit(zlozka, "Ruleta_LED", new Color(1f, 0.8f, 0.45f), 0.5f, 0f, new Color(1f, 0.72f, 0.3f) * 2.5f);
            sedaPodlaha = Lit(zlozka, "Ruleta_PodlahaZaloha", new Color(0.6f, 0.6f, 0.6f), 0.4f);

            cisla = Lit(zlozka, "Ruleta_Cisla", Color.white, 0.55f, 0f, new Color(0.3f, 0.3f, 0.3f));
            cisla.SetTexture("_BaseMap", cislaTex);
            cisla.SetTexture("_MainTex", cislaTex);
            cisla.SetTexture("_EmissionMap", cislaTex);
            EditorUtility.SetDirty(cisla);

            sklo = Sklo(zlozka, skloTex);
            neviditelny = Neviditelny(zlozka);
        }

        static void NastavTexturu(Texture2D tex)
        {
            // čísla sa pozerajú zo šikmého uhla – anizotropné filtrovanie ich udrží ostré
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
            if (imp != null && (imp.anisoLevel < 8 || imp.maxTextureSize < 2048))
            {
                imp.anisoLevel = 8;
                imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, 2048);
                imp.SaveAndReimport();
            }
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

        // priehľadné sklo s odleskami (URP Lit, Transparent, Preserve Specular)
        static Material Sklo(string zlozka, Texture2D tex)
        {
            var m = Novy(zlozka, "Ruleta_Sklo", "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", tex != null ? Color.white : new Color(0.85f, 0.95f, 1f, 0.14f));
            m.SetColor("_Color", m.GetColor("_BaseColor"));
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
            }
            m.SetFloat("_Smoothness", 0.96f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        // materiál, ktorý nič nenakreslí (skrytie stredu podlahy ArenaMain)
        static Material Neviditelny(string zlozka)
        {
            var m = Novy(zlozka, "Ruleta_Neviditelny", "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
            m.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    // ============================================================ pomocné

    static void Dialog(string text) => EditorUtility.DisplayDialog("Kasino – ruleta", text, "OK");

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
        string[] guidy = AssetDatabase.FindAssets("KasinoRuletaBuilder t:MonoScript");
        string cestaSkriptu = guidy.Length > 0 ? AssetDatabase.GUIDToAssetPath(guidy[0]) : "Assets/Editor/KasinoRuletaBuilder.cs";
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
