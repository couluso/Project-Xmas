using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using Mowtow.Care;
using UnityEngine;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Patientes réalistes (scans Renderpeople, Sketchfab CC-BY, voir Docs/CREDITS.md) allongées dans le lit.
    /// Le squelette est posé une fois pour toutes ici (bras gauche paume vers le haut pour les soins),
    /// la manche du bras de soin est « retroussée » en repeignant la texture, et le tout est enregistré
    /// en prefab PatientBody_*. Le repère du prefab est celui du lit : +X vers la tête, +Y vers le haut,
    /// +Z en travers (le bras de soin est du côté -Z, vers l'infirmière).
    /// </summary>
    public static partial class MowtowPatientBuilder
    {
        private const string ModelDir = "Assets/_Game/Art/Models/Source/Patients/";
        private const string TexDir = "Assets/_Game/Art/Textures/Patients/";
        private const string MatDir = "Assets/_Game/Art/Materials/";
        public const string PrefabDir = "Assets/_Game/Prefabs/Care/";

        // Placement dans le lit (repère du lit)
        private const float WomanHeight = 1.6f, ManHeight = 1.62f; // le lit fait 1,95 m
        private const float ElbowX = 0.1f;     // pli du coude, là où se fait la prise de sang
        private const float ToeLimitX = -1f;    // bout des orteils (pied de lit à -0,965, le drap retombe dessus)
        private const float BodyZ = 0.4f;      // axe du corps en travers du lit
        private const float BackY = 0.585f;    // dos enfoncé de 1,5 cm dans le matelas (dessus à 0,6)
        private const int TexSize = 512;       // textures basse définition, filtrage Point (art bible)

        public static readonly string[] Names = { "Claudia", "Carla", "Sophia", "Eric", "Nathan", "Manuel" };
        /// <summary>Patients hommes (accords, prénoms, taille).</summary>
        public static readonly string[] Men = { "Eric", "Nathan", "Manuel" };
        public static bool IsMan(string name) => System.Array.IndexOf(Men, name) >= 0;
        private static float HeightOf(string name) => IsMan(name) ? ManHeight : WomanHeight;

        /// <summary>
        /// Instancie le modèle source. Les scans « Animated » de Renderpeople préfixent leurs os
        /// (« rp_sophia_animated_003_idling_hand_l_026 ») : on les renomme comme ceux des « Rigged » (« hand_l_026 »).
        /// </summary>
        private static GameObject Spawn(GameObject model, Transform parent = null)
        {
            var go = parent != null ? (GameObject)Object.Instantiate(model, parent) : (GameObject)Object.Instantiate(model);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.name = Regex.Replace(t.name, @"^rp_[a-z]+_(animated|rigged|posed)_\d+_[a-z]+_", "");
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) smr.sharedMesh = FixedWinding(model.name, smr);
            return go;
        }

        /// <summary>
        /// Les mains des scans « Animated » sont mal orientées : triangles à l'envers et normales incohérentes
        /// (on voit l'intérieur de la main, toute noire). Pour les sommets pesés sur la main et les doigts, on oriente
        /// normales et triangles vers l'extérieur de l'axe de l'os (pose de liaison), dans une copie du mesh
        /// enregistrée à côté du modèle (PatientMesh_&lt;nom&gt;.asset).
        /// </summary>
        private static Mesh FixedWinding(string name, SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            var bones = smr.bones;
            var bind = src.bindposes;
            var joint = bind.Select(m => m.inverse.MultiplyPoint3x4(Vector3.zero)).ToArray();
            var child = new int[bones.Length];
            var isHand = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                // Main : axe poignet → majeur (pas vers le pouce)
                child[b] = bones[b] == null ? -1 : System.Array.FindIndex(bones, o => o != null && o.parent == bones[b] && Bare(o).StartsWith("middle_"));
                if (child[b] < 0 && bones[b] != null) child[b] = System.Array.FindIndex(bones, o => o != null && o.parent == bones[b]);
                string bare = bones[b] == null ? "" : Bare(bones[b]);
                isHand[b] = Regex.IsMatch(bare, @"^(hand|thumb|index|middle|ring|pinky)_");
            }

            var v = src.vertices;
            var n = src.normals;
            var weights = src.boneWeights;
            var outward = new Vector3[v.Length];
            var onHand = new bool[v.Length];
            int flippedNormals = 0, flippedTris = 0;
            // Segments de la main et des doigts ; une dernière phalange prolonge la direction de son parent
            var segs = new List<(Vector3 a, Vector3 e)>();
            for (int b = 0; b < bones.Length; b++)
            {
                if (!isHand[b]) continue;
                Vector3 e = Vector3.zero;
                if (child[b] >= 0) e = joint[child[b]] - joint[b];
                else
                {
                    int parent = System.Array.IndexOf(bones, bones[b].parent);
                    if (parent >= 0) e = (joint[b] - joint[parent]) * 0.8f;
                }
                segs.Add((joint[b], e));
            }
            int inward = 0, handCount = 0;
            for (int k = 0; k < v.Length; k++)
            {
                int b = weights[k].boneIndex0;
                if (b < 0 || b >= bones.Length || !isHand[b]) continue;
                // Extérieur = depuis le segment d'os le plus proche
                Vector3 best = Vector3.zero;
                float bestD = float.PositiveInfinity;
                foreach (var (a, e) in segs)
                {
                    Vector3 q = a + e * Mathf.Clamp01(Vector3.Dot(v[k] - a, e) / Mathf.Max(e.sqrMagnitude, 1e-12f));
                    float d = (v[k] - q).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = v[k] - q; }
                }
                outward[k] = best.normalized;
                onHand[k] = true;
                handCount++;
                if (Vector3.Dot(n[k], outward[k]) < 0f) inward++;
            }
            // Scans sains (quelques normales douteuses entre les doigts) : on n'y touche pas
            if (handCount == 0 || inward < handCount * 0.15f) return src;
            for (int k = 0; k < v.Length; k++)
                if (onHand[k] && Vector3.Dot(n[k], outward[k]) < 0f) { n[k] = -n[k]; flippedNormals++; }

            var subs = new List<int[]>();
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var tris = src.GetTriangles(sub);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (!onHand[a] && !onHand[b] && !onHand[c]) continue;
                    Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                    if (Vector3.Dot(face, outward[a] + outward[b] + outward[c]) < 0f)
                    {
                        tris[t + 1] = c;
                        tris[t + 2] = b;
                        flippedTris++;
                    }
                }
                subs.Add(tris);
            }
            if (flippedNormals == 0 && flippedTris == 0) return src;

            var fixedMesh = Object.Instantiate(src);
            fixedMesh.name = src.name;
            fixedMesh.normals = n;
            for (int sub = 0; sub < subs.Count; sub++) fixedMesh.SetTriangles(subs[sub], sub);
            string path = $"{ModelDir}PatientMesh_{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fixedMesh, path);
                existing = fixedMesh;
            }
            else
            {
                EditorUtility.CopySerialized(fixedMesh, existing);
                Object.DestroyImmediate(fixedMesh);
            }
            Debug.Log($"[Mowtow] {name} : mains réorientées ({flippedTris} triangles, {flippedNormals} normales).");
            return existing;
        }

        [MenuItem("Mowtow/Builders/Patientes - Construire les corps")]
        public static void BuildAll()
        {
            foreach (var n in Names) Build(n);
            foreach (var n in Names) BuildWounded(n);
            foreach (var n in Names) BuildSeated(n);
            AssetDatabase.SaveAssets();
            Debug.Log("[Mowtow] Corps des patientes construits.");
        }

        public static string PrefabPath(string name) => $"{PrefabDir}PatientBody_{name}.prefab";

        public static GameObject Load(string name)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
            return p != null ? p : Build(name);
        }

        // ------------------------------------------------------------------ Variante blessée (pansement)

        public const string WoundedSuffix = "_Blessee";
        public const float WoundX = -0.04f;      // milieu de l'avant-bras, face interne vers le haut
        private const float WoundLength = 0.03f, WoundWidth = 0.016f; // demi-axes de l'éraflure
        private const int WoundedTexSize = 1024; // la plaie a besoin de détail

        public static string WoundedPath(string name) => $"{PrefabDir}PatientBody_{name}{WoundedSuffix}.prefab";

        public static GameObject LoadWounded(string name)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(WoundedPath(name));
            return p != null ? p : BuildWounded(name);
        }

        /// <summary>
        /// Variante de prefab du corps : éraflure peinte dans la texture de l'avant-bras, couche de saleté
        /// (mesh épousant la peau, transparente une fois nettoyée) et repère « WoundCenter » pour le soin.
        /// </summary>
        public static GameObject BuildWounded(string name)
        {
            var basePrefab = Load(name);

            // Texture pleine résolution avec la manche retroussée (repeinte sur la pose de liaison)
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + name + ".glb");
            var tmp = Spawn(model);
            Texture2D tex;
            try
            {
                var bones = tmp.GetComponentsInChildren<Transform>().GroupBy(Bare).ToDictionary(g => g.Key, g => g.First());
                tex = PaintSleeve(name, tmp.GetComponentInChildren<SkinnedMeshRenderer>(), n => bones[n]);
            }
            finally { Object.DestroyImmediate(tmp); }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            try
            {
                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                var all = inst.GetComponentsInChildren<Transform>();
                BakedWithNormals(smr, out var pos, out var nrm);
                Vector3 elbow = all.First(t => Bare(t) == "lowerarm_l").position, wrist = all.First(t => Bare(t) == "hand_l").position;
                Vector3 along = (elbow - wrist).normalized;

                // Avant-bras = sommets du bras de soin (sous upperarm_l, mêmes critères que la sonde) entre le coude et le poignet
                // (les noms d'os du modèle ne sont pas fiables : une partie de l'avant-bras gauche est pesée sur « lowerarm_twist_r »)
                var arm = ArmMask(smr, all.First(t => Bare(t) == "upperarm_l"));
                bool[] onForearm = Enumerable.Range(0, pos.Length).Select(i => arm[i] && pos[i].x < elbow.x - 0.02f && pos[i].x > wrist.x
                    && Mathf.Abs(pos[i].z - elbow.z) < 0.07f).ToArray();

                // Repère de la plaie : point le plus haut de l'avant-bras à WoundX, normale = depuis l'axe du bras
                var slice = Enumerable.Range(0, pos.Length).Where(i => onForearm[i] && Mathf.Abs(pos[i].x - WoundX) < 0.008f).Select(i => pos[i]).ToArray();
                var axis = new Vector3(WoundX, (slice.Min(p => p.y) + slice.Max(p => p.y)) * 0.5f, (slice.Min(p => p.z) + slice.Max(p => p.z)) * 0.5f);
                Vector3 top = slice.OrderByDescending(p => p.y).Take(3).Aggregate(Vector3.zero, (a, b) => a + b) / 3f;
                // Normale = moyenne des normales de la peau autour du sommet (plus fiable que le centre de la tranche, bras aplati)
                var around = Enumerable.Range(0, pos.Length).Where(i => onForearm[i] && Vector3.Distance(pos[i], top) < 0.018f).ToArray();
                Vector3 skinNormal = around.Length > 0 ? around.Aggregate(Vector3.zero, (s, i) => s + nrm[i]) : top - axis;
                Vector3 normal = Vector3.ProjectOnPlane(skinNormal, along).normalized;
                // L'avant-bras s'épaissit vers le coude : X suit la pente de la peau (sommets 4 cm de part et d'autre)
                Vector3 TopAt(float x) => Enumerable.Range(0, pos.Length).Where(i => onForearm[i] && Mathf.Abs(pos[i].x - x) < 0.008f)
                    .Select(i => pos[i]).OrderByDescending(p => Vector3.Dot(p, normal)).Take(3).Aggregate(Vector3.zero, (a, b) => a + b) / 3f;
                along = Vector3.ProjectOnPlane(TopAt(WoundX + 0.04f) - TopAt(WoundX - 0.04f), Vector3.Cross(normal, along)).normalized;
                normal = Vector3.ProjectOnPlane(normal, along).normalized;
                Vector3 side = Vector3.Cross(normal, along).normalized;
                Vector3 alongOrtho = Vector3.Cross(side, normal);

                PaintWound(tex, smr.sharedMesh, pos, onForearm, top, alongOrtho, side, normal);
                smr.sharedMaterial = SaveMaterial(name + WoundedSuffix, tex, WoundedTexSize);

                // X le long de l'avant-bras, Y = normale à la peau
                var center = new GameObject("WoundCenter").transform;
                center.SetParent(inst.transform, false);
                center.SetPositionAndRotation(top, Quaternion.LookRotation(Vector3.Cross(alongOrtho, normal), normal));

                BuildDirt(name, inst.transform, smr.sharedMesh.triangles, pos, nrm, onForearm, top, alongOrtho, side, normal);
                AddLooks(inst, name, name + WoundedSuffix, smr);
                return PrefabUtility.SaveAsPrefabAsset(inst, WoundedPath(name));
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>Éraflure : chair à vif striée dans le sens du frottement, croûtes sombres, bord rosé.</summary>
        private static void PaintWound(Texture2D tex, Mesh mesh, Vector3[] pos, bool[] onForearm, Vector3 c, Vector3 along, Vector3 side, Vector3 normal)
        {
            var uv = mesh.uv;
            var tris = mesh.triangles;
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels();
            var flesh = new Color(0.62f, 0.13f, 0.1f);
            var crust = new Color(0.32f, 0.06f, 0.05f);
            var rim = new Color(0.85f, 0.45f, 0.4f);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], d = tris[t + 2];
                if (!(onForearm[a] && onForearm[b] && onForearm[d])) continue;
                if (Vector3.Distance(pos[a], c) > 0.06f && Vector3.Distance(pos[b], c) > 0.06f && Vector3.Distance(pos[d], c) > 0.06f) continue;
                RasterBary(uv[a], uv[b], uv[d], w, h, (x, y, ba, bb, bd) =>
                {
                    Vector3 p = pos[a] * ba + pos[b] * bb + pos[d] * bd - c;
                    if (Vector3.Dot(p, normal) < -0.02f) return; // pas sous le bras
                    float u = Vector3.Dot(p, along), v = Vector3.Dot(p, side);
                    float r = Mathf.Sqrt(u * u / (WoundLength * WoundLength) + v * v / (WoundWidth * WoundWidth));
                    float edge = 0.85f + 0.3f * Mathf.PerlinNoise(u * 90f + 3f, v * 90f + 7f);
                    var o = px[y * w + x];
                    if (r < edge)
                    {
                        // Stries le long de l'avant-bras + croûtes éparses
                        float streak = Mathf.PerlinNoise(u * 35f + 11f, v * 420f + 5f);
                        float scab = Mathf.PerlinNoise(u * 160f + 2f, v * 160f + 9f);
                        var col = Color.Lerp(flesh, crust, Mathf.SmoothStep(0.55f, 0.8f, scab));
                        col = Color.Lerp(col, flesh * 1.25f, Mathf.SmoothStep(0.6f, 0.9f, streak) * 0.5f);
                        float k = Mathf.InverseLerp(edge, edge * 0.75f, r);
                        px[y * w + x] = Color.Lerp(Color.Lerp(o, rim, 0.6f), col, k);
                    }
                    else if (r < edge * 1.7f)
                    {
                        // Peau irritée autour
                        px[y * w + x] = Color.Lerp(o, rim, 0.35f * Mathf.InverseLerp(edge * 1.7f, edge, r));
                    }
                });
            }
            tex.SetPixels(px);
            tex.Apply();
        }

        /// <summary>Saleté sur la plaie : copie de la peau autour, décollée de 1,5 mm, teintée par DressingStation.</summary>
        private static void BuildDirt(string name, Transform root, int[] tris, Vector3[] pos, Vector3[] nrm, bool[] onForearm, Vector3 c, Vector3 along, Vector3 side, Vector3 normal)
        {
            const float radius = 0.045f;
            var map = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                bool ok = true;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[t + k];
                    ok &= onForearm[v] && Vector3.Distance(pos[v], c) < radius && Vector3.Dot(nrm[v], normal) > 0.2f;
                }
                if (!ok) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[t + k];
                    if (!map.TryGetValue(v, out int i))
                    {
                        map[v] = i = verts.Count;
                        Vector3 p = pos[v] + nrm[v] * 0.0015f;
                        verts.Add(root.InverseTransformPoint(p));
                        uvs.Add(new Vector2(0.5f + Vector3.Dot(p - c, along) / (radius * 2f), 0.5f + Vector3.Dot(p - c, side) / (radius * 2f)));
                    }
                    indices.Add(i);
                }
            }

            string meshPath = $"{ModelDir}PatientWoundDirt_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { mesh = new Mesh { name = "PatientWoundDirt_" + name }; AssetDatabase.CreateAsset(mesh, meshPath); }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("WoundDirt");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = DirtMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Matériau transparent de la saleté : taches irrégulières, opacité pilotée par _BaseColor.a.</summary>
        private static Material DirtMaterial()
        {
            string texPath = $"{TexDir}T_WoundDirt.png";
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // UV 0..1 = nappe de 9 cm ; la tache couvre la plaie (6 x 3,2 cm) avec un bord irrégulier
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u / 0.5f + v * v / 0.18f);
                float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.7f + Mathf.PerlinNoise(x * 0.3f + 5f, y * 0.3f) * 0.3f;
                float a = Mathf.Clamp01((1.05f - r) * 3f) * Mathf.SmoothStep(0.2f, 0.55f, n + 0.25f * (1f - r));
                float g = 0.75f + 0.35f * n;
                tex.SetPixel(x, y, new Color(g, g, g, a));
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();

            string matPath = $"{MatDir}M_WoundDirt.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", new Color(0.28f, 0.14f, 0.07f, 1f));
            mat.SetFloat("_Smoothness", 0.35f);
            // Surface transparente (alpha mélangé)
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BakedWithNormals(SkinnedMeshRenderer smr, out Vector3[] pos, out Vector3[] nrm)
        {
            var mesh = new Mesh();
            smr.BakeMesh(mesh, true);
            var m = smr.transform.localToWorldMatrix;
            pos = mesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            nrm = mesh.normals.Select(n => m.MultiplyVector(n).normalized).ToArray();
            Object.DestroyImmediate(mesh);
        }

        /// <summary>Comme Raster, avec les coordonnées barycentriques (ramenées dans le triangle pour la marge).</summary>
        private static void RasterBary(Vector2 a, Vector2 b, Vector2 c, int w, int h, System.Action<int, int, float, float, float> visit)
        {
            Vector2 A = new(a.x * w, a.y * h), B = new(b.x * w, b.y * h), C = new(c.x * w, c.y * h);
            float area = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y);
            if (Mathf.Abs(area) < 1e-6f) return;
            Raster(a, b, c, w, h, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float u = Mathf.Max(0f, ((B.x - p.x) * (C.y - p.y) - (C.x - p.x) * (B.y - p.y)) / area);
                float v = Mathf.Max(0f, ((C.x - p.x) * (A.y - p.y) - (A.x - p.x) * (C.y - p.y)) / area);
                float t = Mathf.Max(0f, 1f - u - v);
                float sum = u + v + t;
                visit(x, y, u / sum, v / sum, t / sum);
            });
        }

        // ------------------------------------------------------------------ Corps de base

        public static GameObject Build(string name)
        {
            Directory.CreateDirectory(TexDir);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + name + ".glb");
            if (model == null) throw new FileNotFoundException($"[Mowtow] Modèle introuvable : {ModelDir}{name}.glb");

            var root = new GameObject("PatientBody_" + name);
            var body = Spawn(model, root.transform);
            body.name = name;
            var smr = body.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = body.GetComponentsInChildren<Transform>().GroupBy(Bare).ToDictionary(g => g.Key, g => g.First());
            Transform Bone(string n) => bones.TryGetValue(n, out var t) ? t : throw new KeyNotFoundException($"[Mowtow] Os « {n} » absent de {name}.");

            // Texture + matériau (avant la pose : on travaille sur la pose de liaison)
            smr.sharedMaterial = SaveMaterial(name, PaintSleeve(name, smr, Bone), TexSize);

            // Échelle : taille réelle
            float modelHeight = Bone("head_end").position.y - Mathf.Min(Bone("foot_end_l").position.y, Bone("ball_l").position.y);
            body.transform.localScale *= HeightOf(name) / modelHeight;

            // Couchée sur le dos, tête vers +X, visage vers +Y, gauche vers -Z
            Vector3 up = (Bone("head").position - Bone("hip").position).normalized;
            Vector3 left = Vector3.ProjectOnPlane(Bone("upperarm_l").position - Bone("upperarm_r").position, up).normalized;
            Quaternion current = Quaternion.LookRotation(Vector3.Cross(up, left), up);
            Quaternion lying = Quaternion.LookRotation(Vector3.up, Vector3.right);
            body.transform.rotation = lying * Quaternion.Inverse(current) * body.transform.rotation;

            float back = MinY(smr);
            Pose(Bone, back);

            // Recalage : coude gauche sur ElbowX, axe du corps sur BodyZ, dos dans le matelas
            Vector3 elbow = Bone("lowerarm_l").position;
            body.transform.position += new Vector3(ElbowX - elbow.x, BackY - MinY(smr), BodyZ - Bone("hip").position.z);

            // Pivots alignés sur le lit pour PatientBreathing (la tête roule autour de l'axe du lit)
            Mount(Bone("head"), "HeadPivot");
            Mount(Bone("hand_l"), "HandPivot");

            BuildArmCollider(name, root.transform, smr, Bone("upperarm_l"));

            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            AddLooks(root, name, name, smr);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name));
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Variante assise (salle d'attente)

        public const string SeatedSuffix = "_Assise";
        private const float SeatY = 0.46f;     // dessus de l'assise des chaises d'attente

        public static string SeatedPath(string name) => $"{PrefabDir}PatientBody_{name}{SeatedSuffix}.prefab";

        public static GameObject LoadSeated(string name)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(SeatedPath(name));
            return p != null ? p : BuildSeated(name);
        }

        /// <summary>
        /// Patiente assise, voûtée, mains sur les cuisses. Repère : sol sous le bord avant de l'assise,
        /// regard vers +Z. Même texture que le corps de base (manches baissées, pas de plaie).
        /// </summary>
        public static GameObject BuildSeated(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + name + ".glb");
            if (model == null) throw new FileNotFoundException($"[Mowtow] Modèle introuvable : {ModelDir}{name}.glb");
            Load(name); // garantit le matériau M_Patient_<nom>

            var root = new GameObject("PatientBody_" + name + SeatedSuffix);
            var body = Spawn(model, root.transform);
            body.name = name;
            var smr = body.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}M_Patient_{name}.mat");
            AddLooks(root, name, name, smr);
            var bones = body.GetComponentsInChildren<Transform>().GroupBy(Bare).ToDictionary(g => g.Key, g => g.First());
            Transform Bone(string n) => bones.TryGetValue(n, out var t) ? t : throw new KeyNotFoundException($"[Mowtow] Os « {n} » absent de {name}.");

            float modelHeight = Bone("head_end").position.y - Mathf.Min(Bone("foot_end_l").position.y, Bone("ball_l").position.y);
            body.transform.localScale *= HeightOf(name) / modelHeight;

            // Debout, face à +Z
            Vector3 up = (Bone("head").position - Bone("hip").position).normalized;
            Vector3 left = Vector3.ProjectOnPlane(Bone("upperarm_l").position - Bone("upperarm_r").position, up).normalized;
            Quaternion current = Quaternion.LookRotation(Vector3.Cross(up, left), up);
            body.transform.rotation = Quaternion.Inverse(current) * body.transform.rotation;

            // Dos voûté, tête basse : fatiguée, elle attend depuis longtemps
            Twist(Bone("spine_01"), Vector3.right, 4f);
            Twist(Bone("spine_02"), Vector3.right, 7f);
            Twist(Bone("spine_03"), Vector3.right, 6f);
            Twist(Bone("neck"), Vector3.right, 16f);

            foreach (var (side, sx) in new[] { ("l", -1f), ("r", 1f) })
            {
                // Cuisses à l'horizontale, genoux un peu écartés
                Aim(Bone("upperleg_" + side), Bone("lowerleg_" + side), new Vector3(sx * 0.07f, -0.04f, 1f).normalized);
                // Bras le long du buste, avant-bras posés sur les cuisses
                Aim(Bone("upperarm_" + side), Bone("lowerarm_" + side), new Vector3(sx * 0.1f, -1f, 0.32f).normalized);
                Aim(Bone("lowerarm_" + side), Bone("hand_" + side), new Vector3(-sx * 0.22f, -0.42f, 1f).normalized);
                Aim(Bone("hand_" + side), Bone("middle_01_" + side), new Vector3(-sx * 0.1f, -0.7f, 1f).normalized);
            }

            // Bassin sur l'assise
            Vector3 hip = Bone("hip").position;
            body.transform.position += new Vector3(-hip.x, SeatY + 0.1f - hip.y, -0.2f - hip.z);

            // Mollets : les pieds touchent le sol (angle selon la longueur de jambe)
            foreach (var side in new[] { "l", "r" })
            {
                Transform knee = Bone("lowerleg_" + side), foot = Bone("foot_" + side);
                float len = Vector3.Distance(knee.position, foot.position);
                float k = Mathf.Clamp((knee.position.y - 0.085f) / len, 0.4f, 1f);
                Aim(knee, foot, new Vector3(0f, -k, Mathf.Sqrt(1f - k * k) + 0.05f).normalized);
                Aim(foot, Bone("ball_" + side), new Vector3(0f, -0.45f, 1f).normalized);
            }

            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, SeatedPath(name));
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Pose

        private static void Pose(System.Func<string, Transform> bone, float back)
        {
            // Haut du corps légèrement relevé : la tête repose sur l'oreiller
            Twist(bone("spine_02"), Vector3.forward, 2f);
            Twist(bone("spine_03"), Vector3.forward, 3f);
            Twist(bone("neck"), Vector3.forward, 9f);
            // Épaule gauche abaissée vers le matelas : sinon le haut du bras « flotte »
            Twist(bone("shoulder_l"), Vector3.right, -24f);

            // Bras gauche (soins) : le long du corps, légèrement écarté, posé sur le matelas, paume vers le haut
            Transform sh = bone("upperarm_l"), el = bone("lowerarm_l"), hand = bone("hand_l");
            float l1 = Vector3.Distance(sh.position, el.position);
            float elbowY = back + 0.03f;
            float dy = Mathf.Clamp((elbowY - sh.position.y) / l1, -0.6f, 0f);
            const float dz = -0.28f;
            var d1 = new Vector3(-Mathf.Sqrt(1f - dy * dy - dz * dz), dy, dz);
            Aim(sh, el, d1);
            // Pli du coude vers le haut : la flexion naturelle du bras indique sa face antérieure
            Vector3 crease = Vector3.ProjectOnPlane(hand.position - el.position, d1);
            if (crease.sqrMagnitude > 1e-8f)
                Twist(sh, d1, Vector3.SignedAngle(crease, Vector3.ProjectOnPlane(Vector3.up, d1), d1));
            var d2 = new Vector3(-1f, -0.04f, 0f).normalized;
            Aim(el, hand, d2);
            // Supination : pouce vers l'extérieur (-Z), répartie avant-bras / os de torsion / main
            Vector3 thumb = Vector3.ProjectOnPlane(bone("thumb_01_l").position - hand.position, d2);
            float sup = Vector3.SignedAngle(thumb, Vector3.ProjectOnPlane(Vector3.back, d2), d2);
            Twist(el, d2, sup * 0.35f);
            Twist(bone("lowerarm_twist_l"), d2, sup * 0.35f);
            Twist(hand, d2, sup * 0.65f);
            Aim(hand, bone("middle_01_l"), new Vector3(-1f, -0.06f, 0f));

            // Bras droit : sous le drap, le long du corps
            Transform shR = bone("upperarm_r"), elR = bone("lowerarm_r");
            float l1R = Vector3.Distance(shR.position, elR.position);
            float dyR = Mathf.Clamp((back + 0.05f - shR.position.y) / l1R, -0.6f, 0f);
            Aim(shR, elR, new Vector3(-Mathf.Sqrt(1f - dyR * dyR - 0.01f), dyR, 0.1f));
            Aim(elR, bone("hand_r"), new Vector3(-1f, -0.03f, -0.05f));

            // Jambes droites ; genoux un peu fléchis si les orteils dépasseraient du lit (grands modèles).
            // Le corps sera recalé sur le coude : la limite est exprimée avant ce recalage.
            float limit = ToeLimitX - (ElbowX - el.position.x);
            foreach (var s in new[] { "l", "r" })
            {
                Transform hip = bone("upperleg_" + s), knee = bone("lowerleg_" + s), foot = bone("foot_" + s), toe = bone("foot_end_" + s);
                Aim(hip, knee, Vector3.left);
                Aim(knee, foot, Vector3.left);
                // Pieds légèrement en extension (moins de relief sous le drap)
                Aim(foot, bone("ball_" + s), new Vector3(-0.92f, 0.4f, 0f));
                float over = limit - toe.position.x;
                if (over <= 0f) continue;
                float thigh = Vector3.Distance(hip.position, knee.position), shin = Vector3.Distance(knee.position, foot.position);
                float th = Mathf.Acos(Mathf.Clamp01((thigh + shin - over) / (thigh + shin)));
                Aim(hip, knee, new Vector3(-Mathf.Cos(th), Mathf.Sin(th), 0f));
                Aim(knee, foot, new Vector3(-Mathf.Cos(th), -Mathf.Sin(th), 0f));
                Aim(foot, bone("ball_" + s), new Vector3(-0.92f, 0.4f, 0f));
            }
        }

        private static void Aim(Transform b, Transform child, Vector3 dir)
        {
            b.rotation = Quaternion.FromToRotation(child.position - b.position, dir) * b.rotation;
        }

        private static void Twist(Transform b, Vector3 axis, float degrees)
        {
            b.rotation = Quaternion.AngleAxis(degrees, axis) * b.rotation;
        }

        /// <summary>
        /// Insère entre l'os et son parent un support aligné sur le lit (« …Mount ») puis le pivot animé :
        /// PatientBreathing raisonne dans le repère du parent du pivot (X = axe du lit, Y = haut).
        /// </summary>
        private static void Mount(Transform b, string pivotName)
        {
            var mount = new GameObject(pivotName.Replace("Pivot", "Mount")).transform;
            mount.SetParent(b.parent, false);
            mount.SetPositionAndRotation(b.position, Quaternion.identity);
            var pivot = new GameObject(pivotName).transform;
            pivot.SetParent(mount, false);
            b.SetParent(pivot, true);
        }

        /// <summary>
        /// Collider qui épouse le bras de soin posé (épaule → doigts) : la souris glisse sur la vraie peau
        /// (compresse, seringue) au lieu d'une capsule approximative qui masquait la plaie.
        /// </summary>
        /// <summary>Sommets dont l'os principal appartient au bras gauche (épaule → doigts).</summary>
        private static bool[] ArmMask(SkinnedMeshRenderer smr, Transform upperArm)
        {
            var armBones = new HashSet<string>(upperArm.GetComponentsInChildren<Transform>().Select(t => t.name));
            var boneOf = smr.bones.Select(b => b != null && armBones.Contains(b.name)).ToArray();
            return smr.sharedMesh.boneWeights.Select(w => boneOf[w.boneIndex0]).ToArray();
        }

        private static void BuildArmCollider(string name, Transform root, SkinnedMeshRenderer smr, Transform upperArm)
        {
            var arm = ArmMask(smr, upperArm);
            var tris = smr.sharedMesh.triangles;
            var world = Baked(smr);

            var map = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var indices = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                if (!(arm[tris[t]] && arm[tris[t + 1]] && arm[tris[t + 2]])) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[t + k];
                    if (!map.TryGetValue(v, out int i)) { map[v] = i = verts.Count; verts.Add(root.InverseTransformPoint(world[v])); }
                    indices.Add(i);
                }
            }

            string path = $"{ModelDir}PatientArm_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = "PatientArm_" + name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("ArmCollider");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static float MinY(SkinnedMeshRenderer smr) => Baked(smr).Min(v => v.y);

        /// <summary>Sommets de la pose actuelle, en coordonnées monde.</summary>
        public static Vector3[] Baked(SkinnedMeshRenderer smr)
        {
            var mesh = new Mesh();
            // Sommets cuits dans l'espace local du renderer (échelle des parents non appliquée)
            smr.BakeMesh(mesh, true);
            var m = smr.transform.localToWorldMatrix;
            var v = mesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            Object.DestroyImmediate(mesh);
            return v;
        }

        // ------------------------------------------------------------------ Mesures pour les soins

        /// <summary>Ligne du bras de soin (repère du lit) : coupes verticales du bras à différentes abscisses.</summary>
        public class ArmProbe
        {
            public float Z;                       // position du coude en travers du lit
            public Vector3 Shoulder, Elbow, Wrist; // articulations du bras de soin
            private readonly Vector3[] verts;

            public ArmProbe(GameObject bodyPrefab)
            {
                var inst = (GameObject)Object.Instantiate(bodyPrefab);
                try
                {
                    var all = inst.GetComponentsInChildren<Transform>();
                    Shoulder = all.First(t => Bare(t) == "upperarm_l").position;
                    Elbow = all.First(t => Bare(t) == "lowerarm_l").position;
                    Wrist = all.First(t => Bare(t) == "hand_l").position;
                    Z = Elbow.z;
                    var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                    var arm = ArmMask(smr, all.First(t => Bare(t) == "upperarm_l"));
                    verts = Baked(smr).Where((p, i) => arm[i]).ToArray();
                }
                finally { Object.DestroyImmediate(inst); }
            }

            /// <summary>Position en travers du lit de l'axe du bras à l'abscisse <paramref name="x"/> (le haut du bras est écarté).</summary>
            public float ZAt(float x)
            {
                if (x >= Elbow.x) return Mathf.Lerp(Elbow.z, Shoulder.z, Mathf.InverseLerp(Elbow.x, Shoulder.x, x));
                return Mathf.Lerp(Elbow.z, Wrist.z, Mathf.InverseLerp(Elbow.x, Wrist.x, x));
            }

            /// <summary>Direction de l'os (vers l'épaule) à l'abscisse <paramref name="x"/>.</summary>
            public Vector3 DirAt(float x) => (x >= Elbow.x ? Shoulder - Elbow : Elbow - Wrist).normalized;

            /// <summary>Dessous, dessus et axe du bras à l'abscisse <paramref name="x"/>.</summary>
            public (float bottom, float top, float center) Slice(float x)
            {
                var near = Near(x);
                float b = near.Min(p => p.y), t = near.Max(p => p.y);
                return (b, t, (b + t) * 0.5f);
            }

            /// <summary>Coupe du bras : centre réel et rayon (pour un garrot ou un brassard qui l'enserre sans le traverser).</summary>
            public (Vector3 center, float radius) Section(float x)
            {
                var near = Near(x);
                var c = new Vector3(x, (near.Min(p => p.y) + near.Max(p => p.y)) * 0.5f, (near.Min(p => p.z) + near.Max(p => p.z)) * 0.5f);
                Vector3 dir = DirAt(x);
                return (c, near.Max(p => Vector3.ProjectOnPlane(p - c, dir).magnitude));
            }

            private Vector3[] Near(float x)
            {
                float z = ZAt(x);
                var near = verts.Where(p => Mathf.Abs(p.x - x) < 0.008f && Mathf.Abs(p.z - z) < 0.07f).ToArray();
                if (near.Length == 0) throw new System.InvalidOperationException($"[Mowtow] Pas de bras en x = {x}.");
                return near;
            }
        }

        // ------------------------------------------------------------------ Variantes (blouse, cheveux, teint)

        private struct LookSpec
        {
            public Color Gown;      // blouse d'hôpital
            public bool Print;      // petits motifs imprimés
            public Color Hair;      // couleur cible (alpha 0 = cheveux d'origine)
            public Color Skin;      // multiplicateur du teint
            public bool Aged;
        }

        private static LookSpec L(string gown, bool print, string hair, Color skin, bool aged = false) => new LookSpec
        {
            Gown = Hex(gown), Print = print, Hair = hair == null ? Color.clear : Hex(hair), Skin = skin, Aged = aged,
        };

        private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;

        private static readonly Color SkinSame = new(1f, 1f, 1f), SkinLight = new(1.07f, 1.07f, 1.09f),
            SkinTan = new(0.82f, 0.72f, 0.63f), SkinDeep = new(0.56f, 0.45f, 0.38f), SkinOlive = new(0.92f, 0.86f, 0.72f);

        private static LookSpec[] LooksFor(string name) => name == "Carla"
            ? new[]
            {
                L("9DB4C9", false, null, SkinSame),
                L("A3B79E", true, "15110F", SkinDeep),
                L("DCE2E4", true, "A9A6A2", SkinLight, true),
                L("D6BCC0", false, "4A2E1F", SkinOlive),
                L("8FA7BF", true, "B08A55", SkinSame),
            }
            : new[]
            {
                L("9DB4C9", false, null, SkinSame),
                L("A3B79E", false, "3B2A20", SkinSame),
                L("DCE2E4", true, "B5B2AD", SkinLight, true),
                L("D6BCC0", true, "1C1918", SkinTan),
                L("8FA7BF", true, "6E3520", SkinOlive),
            };

        /// <summary>Génère les variantes du matériau <c>M_Patient_&lt;matName&gt;</c> et ajoute PatientLook au corps.</summary>
        private static void AddLooks(GameObject root, string name, string matName, SkinnedMeshRenderer smr)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}M_Patient_{matName}.mat");
            var specs = LooksFor(name);
            var mats = new Material[specs.Length];
            var src = Readable(baseMat.GetTexture("_BaseMap"));
            var regions = Regions(smr, src.width, src.height, out Color skinRef);
            for (int k = 0; k < specs.Length; k++)
                mats[k] = SaveLook($"{matName}_Look{k + 1}", Recolor(src, regions, skinRef, specs[k]), baseMat);
            var look = root.AddComponent<PatientLook>();
            var so = new SerializedObject(look);
            so.FindProperty("baseMaterial").objectReferenceValue = baseMat;
            var arr = so.FindProperty("looks");
            arr.arraySize = mats.Length;
            for (int k = 0; k < mats.Length; k++) arr.GetArrayElementAtIndex(k).objectReferenceValue = mats[k];
            var aged = so.FindProperty("aged");
            aged.arraySize = specs.Length;
            for (int k = 0; k < specs.Length; k++) aged.GetArrayElementAtIndex(k).boolValue = specs[k].Aged;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const byte RegionNone = 0, RegionBody = 1, RegionFace = 2, RegionHair = 3;

        /// <summary>
        /// Carte des zones de la texture : visage, cheveux, reste du corps. Les îlots UV de la tête sont « cheveux »
        /// quand leur couleur moyenne s'éloigne nettement de la peau (yeux, dents et bouche exclus).
        /// </summary>
        private static byte[] Regions(SkinnedMeshRenderer smr, int w, int h, out Color skinRef)
        {
            var mesh = smr.sharedMesh;
            var uv = mesh.uv;
            var tris = mesh.triangles;
            var weights = mesh.boneWeights;
            string[] boneNames = smr.bones.Select(Bare).ToArray();
            string Dominant(int v) => boneNames[weights[v].boneIndex0];
            var src = Readable(smr.sharedMaterial.GetTexture("_BaseMap") ?? smr.sharedMaterial.mainTexture);
            var px = src.GetPixels();
            int sw = src.width, sh = src.height;

            // Îlots : triangles reliés par leurs sommets
            int n = tris.Length / 3;
            var parent = Enumerable.Range(0, mesh.vertexCount).ToArray();
            int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
            for (int t = 0; t < tris.Length; t += 3) { parent[Find(tris[t + 1])] = Find(tris[t]); parent[Find(tris[t + 2])] = Find(tris[t]); }
            var shells = new Dictionary<int, List<int>>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int r = Find(tris[t]);
                if (!shells.TryGetValue(r, out var list)) shells[r] = list = new List<int>();
                list.Add(t);
            }

            // Peau de référence : dos des mains
            var handTris = Enumerable.Range(0, n).Select(i => i * 3).Where(t => Dominant(tris[t]).StartsWith("hand_")).ToList();
            skinRef = Average(px, sw, sh, uv, tris, handTris, c => !IsSkin(c));

            var map = new byte[w * h];
            foreach (var shell in shells.Values)
            {
                var bones = shell.SelectMany(t => new[] { tris[t], tris[t + 1], tris[t + 2] }).Select(Dominant).ToList();
                bool head = bones.Count(b => b == "head" || b == "neck") > bones.Count * 0.6f;
                bool faceParts = bones.Count(b => b.StartsWith("eye") || b.StartsWith("jaw") || b.StartsWith("mouth")) > bones.Count * 0.03f;
                byte region = RegionBody;
                if (head || faceParts)
                {
                    Color avg = Average(px, sw, sh, uv, tris, shell, null);
                    Color.RGBToHSV(avg, out _, out float sat, out float val);
                    float dist = Mathf.Abs(avg.r - skinRef.r) + Mathf.Abs(avg.g - skinRef.g) + Mathf.Abs(avg.b - skinRef.b);
                    bool hair = head && !faceParts && dist > 0.28f && val < 0.8f && (sat > 0.12f || val < 0.4f);
                    region = hair ? RegionHair : RegionFace;
                }
                foreach (int t in shell)
                    Raster(uv[tris[t]], uv[tris[t + 1]], uv[tris[t + 2]], w, h, (x, y) =>
                    {
                        // Les cheveux l'emportent sur les bords d'îlots voisins
                        if (map[y * w + x] == RegionNone || region == RegionHair) map[y * w + x] = region;
                    });
            }
            return map;
        }

        private static Texture2D Recolor(Texture2D src, byte[] map, Color skinRef, LookSpec spec)
        {
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            var o = (Color[])px.Clone();
            // Luminances moyennes de la blouse et des cheveux (pour garder les plis et les mèches)
            float gownSum = 0f, hairSum = 0f; int gownN = 0, hairN = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if (map[i] == RegionBody && !IsSkin(px[i])) { gownSum += Lum(px[i]); gownN++; }
                else if (map[i] == RegionHair) { hairSum += Lum(px[i]); hairN++; }
            }
            float gownMean = Mathf.Max(0.04f, gownSum / Mathf.Max(1, gownN)), hairMean = Mathf.Max(0.03f, hairSum / Mathf.Max(1, hairN));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    var c = px[i];
                    switch (map[i])
                    {
                        case RegionBody when !IsSkin(c):
                        {
                            float detail = Mathf.Lerp(1f, Mathf.Clamp(Lum(c) / gownMean, 0.55f, 1.3f), 0.45f);
                            var g = spec.Gown * detail;
                            // Petits losanges imprimés, en quinconce
                            if (spec.Print)
                            {
                                int cx = x % 14 - 7, cy = y % 14 - 7;
                                if ((y / 14) % 2 == 1) cx = (x + 7) % 14 - 7;
                                if (Mathf.Abs(cx) + Mathf.Abs(cy) <= 2) g = Color.Lerp(g, new Color(0.32f, 0.45f, 0.62f), 0.55f);
                            }
                            g.a = 1f;
                            o[i] = g;
                            break;
                        }
                        case RegionHair when spec.Hair.a > 0f:
                        {
                            float k = Mathf.Pow(Mathf.Clamp(Lum(c) / hairMean, 0.25f, 1.35f), 0.85f);
                            var hc = spec.Hair * k;
                            hc.a = 1f;
                            o[i] = hc;
                            break;
                        }
                        case RegionHair:
                            break;
                        case RegionNone:
                            break;
                        default:
                            // Peau (visage, mains, cou...) : teinte multipliée, le détail reste
                            o[i] = new Color(Mathf.Clamp01(c.r * spec.Skin.r), Mathf.Clamp01(c.g * spec.Skin.g), Mathf.Clamp01(c.b * spec.Skin.b), 1f);
                            break;
                    }
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.SetPixels(o);
            tex.Apply();
            return tex;
        }

        private static Material SaveLook(string name, Texture2D tex, Material template)
        {
            string texPath = $"{TexDir}T_Patient_{name}.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.filterMode = FilterMode.Point;
            imp.maxTextureSize = tex.width;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();

            string matPath = $"{MatDir}M_Patient_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(template);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.CopyPropertiesFromMaterial(template);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Texture

        /// <summary>Texture d'origine (pleine résolution) avec la manche gauche retroussée.</summary>
        private static Texture2D PaintSleeve(string name, SkinnedMeshRenderer smr, System.Func<string, Transform> bone)
        {
            var src = smr.sharedMaterial.GetTexture("baseColorTexture") as Texture2D;
            var tex = Readable(src);
            var mesh = smr.sharedMesh;
            var uv = mesh.uv;
            var tris = mesh.triangles;
            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            string[] boneNames = smr.bones.Select(Bare).ToArray();

            // Pose de liaison : positions des os dans l'espace du mesh
            Vector3 elbow = smr.transform.InverseTransformPoint(bone("lowerarm_l").position);
            Vector3 wrist = smr.transform.InverseTransformPoint(bone("hand_l").position);
            float forearm = Vector3.Distance(elbow, wrist);

            string Dominant(int v) => boneNames[weights[v].boneIndex0];
            bool Sleeve(int v)
            {
                string b = Dominant(v);
                if (b == "lowerarm_l" || b == "lowerarm_twist_l") return true;
                // Poignet de la manche : pris dans les poids de la main, mais avant la paume
                if (b == "hand_l") return Vector3.Dot(verts[v] - wrist, (wrist - elbow).normalized) < forearm * 0.12f;
                // Manche retroussée juste au-dessus du coude
                return (b == "upperarm_l" || b == "upperarm_twist_l") && Vector3.Distance(verts[v], elbow) < forearm * 0.22f;
            }

            // Teinte de peau : moyenne du dos de la main
            var skinTris = new List<int>();
            var sleeveTris = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                if (Sleeve(a) && Sleeve(b) && Sleeve(c)) sleeveTris.Add(t);
                else if (Dominant(a) == "hand_l" && Dominant(b) == "hand_l" && Dominant(c) == "hand_l") skinTris.Add(t);
            }
            var px = tex.GetPixels();
            int w = tex.width, h = tex.height;
            // Peau = texels saturés de la main (le poignet de manche, blanc ou noir, est exclu)
            Color skin = Average(px, w, h, uv, tris, skinTris, c => !IsSkin(c));
            float sleeveLum = Lum(Average(px, w, h, uv, tris, sleeveTris, null));

            var painted = (Color[])px.Clone();
            void Paint(int x, int y)
            {
                // Les plis du tissu deviennent une légère variation de la peau, plus un grain très doux
                float k = Mathf.Clamp(Lum(px[y * w + x]) / Mathf.Max(sleeveLum, 0.05f), 0.8f, 1.1f);
                float grain = 1f + 0.05f * (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f);
                var c = skin * Mathf.Lerp(1f, k, 0.5f) * grain;
                c.a = 1f;
                painted[y * w + x] = c;
            }
            foreach (int t in sleeveTris) Raster(uv[tris[t]], uv[tris[t + 1]], uv[tris[t + 2]], w, h, Paint);
            // Poignet de la manche, resté sur les os de la main
            foreach (int t in skinTris)
                Raster(uv[tris[t]], uv[tris[t + 1]], uv[tris[t + 2]], w, h, (x, y) => { if (!IsSkin(px[y * w + x])) Paint(x, y); });
            tex.SetPixels(painted);
            tex.Apply();
            Debug.Log($"[Mowtow] {name} : peau {skin}, {sleeveTris.Count} triangles de manche repeints.");
            Dilate(tex, smr.sharedMesh);
            return tex;
        }

        /// <summary>
        /// Étend les îlots UV sur le fond de la texture (le fond à motifs sombres des scans « Animated » bavait
        /// sur les doigts, îlots minuscules, à la réduction et dans les mipmaps).
        /// </summary>
        private static void Dilate(Texture2D tex, Mesh mesh, int passes = 24)
        {
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels();
            var covered = new bool[w * h];
            var uv = mesh.uv;
            var tris = mesh.triangles;
            for (int t = 0; t < tris.Length; t += 3)
                Raster(uv[tris[t]], uv[tris[t + 1]], uv[tris[t + 2]], w, h, (x, y) => covered[y * w + x] = true);
            var next = new bool[w * h];
            for (int pass = 0; pass < passes; pass++)
            {
                System.Array.Copy(covered, next, covered.Length);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (covered[i]) continue;
                    Color sum = Color.clear;
                    int n = 0;
                    if (x > 0 && covered[i - 1]) { sum += px[i - 1]; n++; }
                    if (x < w - 1 && covered[i + 1]) { sum += px[i + 1]; n++; }
                    if (y > 0 && covered[i - w]) { sum += px[i - w]; n++; }
                    if (y < h - 1 && covered[i + w]) { sum += px[i + w]; n++; }
                    if (n == 0) continue;
                    px[i] = sum / n;
                    next[i] = true;
                }
                System.Array.Copy(next, covered, covered.Length);
            }
            tex.SetPixels(px);
            tex.Apply();
        }

        private static Material SaveMaterial(string name, Texture2D tex, int size)
        {
            string texPath = $"{TexDir}T_Patient_{name}.png";
            File.WriteAllBytes(texPath, Downscale(tex, size).EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.filterMode = FilterMode.Point;
            imp.maxTextureSize = size;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();

            string matPath = $"{MatDir}M_Patient_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.18f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D Readable(Texture src)
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return t;
        }

        private static Texture2D Downscale(Texture2D src, int size)
        {
            if (src.width <= size) return src;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return t;
        }

        private static Color Average(Color[] px, int w, int h, Vector2[] uv, int[] tris, List<int> list, System.Func<Color, bool> skip)
        {
            Color sum = Color.clear;
            int n = 0;
            foreach (int t in list)
                Raster(uv[tris[t]], uv[tris[t + 1]], uv[tris[t + 2]], w, h, (x, y) =>
                {
                    var c = px[y * w + x];
                    if (skip != null && skip(c)) return;
                    sum += c; n++;
                });
            return n > 0 ? sum / n : new Color(0.8f, 0.62f, 0.52f);
        }

        /// <summary>Parcourt les texels d'un triangle UV.</summary>
        private static void Raster(Vector2 a, Vector2 b, Vector2 c, int w, int h, System.Action<int, int> visit)
        {
            // UV Unity : v = 0 en bas, comme la ligne 0 de GetPixels
            Vector2 A = new(a.x * w, a.y * h), B = new(b.x * w, b.y * h), C = new(c.x * w, c.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, B.x, C.x)) - 2), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(A.x, B.x, C.x)) + 2);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, B.y, C.y)) - 2), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(A.y, B.y, C.y)) + 2);
            float area = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y);
            if (Mathf.Abs(area) < 1e-6f) return;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float u = ((B.x - p.x) * (C.y - p.y) - (C.x - p.x) * (B.y - p.y)) / area;
                float v = ((C.x - p.x) * (A.y - p.y) - (A.x - p.x) * (C.y - p.y)) / area;
                bool inside = u >= 0f && v >= 0f && u + v <= 1f;
                // Marge de 1,5 texel autour du triangle : couvre les coutures UV
                if (inside || Mathf.Min(SegDist(p, A, B), SegDist(p, B, C), SegDist(p, C, A)) <= 1.5f) visit(x, y);
            }
        }

        private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        private static bool IsSkin(Color c)
        {
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            return sat > 0.18f && val > 0.15f && (hue < 0.12f || hue > 0.94f);
        }

        private static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>Nom d'os sans le suffixe numérique ajouté à l'export (« hand_l_026 » → « hand_l »).</summary>
        private static string Bare(Transform t) => Regex.Replace(t.name, @"_\d+$", "");
    }
}
