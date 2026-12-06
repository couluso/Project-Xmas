using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Drap « drapé » : maillage généré qui épouse le corps couché (vue de dessus, comme un tissu posé dessus),
    /// tombe sur les côtés du matelas, laisse le bras de soin dehors et se soulève avec la poitrine.
    /// Le maillage est enregistré par corps (Art/Models/Generated/Sheet_&lt;corps&gt;.asset).
    /// </summary>
    public static class MowtowSheetBuilder
    {
        private const string MeshDir = "Assets/_Game/Art/Models/Generated/";

        // Matelas, en repère du patient (= repère du lit)
        private const float MattressTop = 0.60f, MattressZ0 = 0.09f, MattressZ1 = 1.01f;
        private const float FootX = -0.985f; // jusque dans le pied de lit : les orteils restent couverts
        private const float Cell = 0.015f;   // pas de la grille (m)
        private const float Hang = 0.16f;    // retombée sur les côtés
        private const float Gap = 0.02f;     // épaisseur d'air entre le corps et le drap
        private const int ArmBand = 2;       // dégagement autour du bras de soin (cellules)
        private const float ArmOnMattress = 1f; // tout le bras de soin reste par-dessus le drap (bordé sous l'aisselle)

        /// <summary>Construit le drap sous <paramref name="patient"/>, au-dessus du corps <paramref name="body"/>.</summary>
        public static SkinnedMeshRenderer Build(Transform patient, GameObject body, Transform chest, Material mat)
        {
            var smr = body.GetComponentInChildren<SkinnedMeshRenderer>();
            string key = PrefabUtility.GetCorrespondingObjectFromSource(body) is GameObject src ? src.name : body.name;

            // Corps posé, dans le repère du patient
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices.Select(v => patient.InverseTransformPoint(smr.transform.TransformPoint(v))).ToArray();
            var tris = baked.triangles;
            var weights = smr.sharedMesh.boneWeights;
            string[] bones = smr.bones.Select(b => b != null ? b.name : "").ToArray();
            bool CareArm(int v) => IsCareArm(bones[weights[v].boneIndex0]);
            bool Head(int v) => IsHead(bones[weights[v].boneIndex0]);

            // Le drap s'arrête sous les aisselles
            var shoulder = smr.bones.First(b => b != null && b.name.StartsWith("shoulder_l"));
            float topX = patient.InverseTransformPoint(shoulder.position).x - 0.13f;

            int nx = Mathf.CeilToInt((topX - FootX) / Cell) + 1;
            int nzIn = Mathf.CeilToInt((MattressZ1 - MattressZ0) / Cell) + 1;
            var top = Fill(nx, nzIn, float.NegativeInfinity);   // dessus du corps (sans le bras de soin)
            var armUnder = Fill(nx, nzIn, float.PositiveInfinity); // dessous du bras de soin
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                bool arm = CareArm(a) && CareArm(b) && CareArm(c);
                if (!arm && (Head(a) || Head(b) || Head(c))) continue;
                Raster(verts[a], verts[b], verts[c], nx, nzIn, topX, arm ? armUnder : top, arm);
            }

            // Hauteur de base : matelas + corps, puis lissage façon tissu (tendu d'un relief à l'autre)
            var h0 = new float[nx, nzIn];
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nzIn; k++)
                    h0[i, k] = Mathf.Max(MattressTop + 0.012f, top[i, k] + Gap);
            var h = (float[,])h0.Clone();
            for (int it = 0; it < 26; it++)
            {
                h = Blur(h);
                for (int i = 0; i < nx; i++) for (int k = 0; k < nzIn; k++) h[i, k] = Mathf.Max(h[i, k], h0[i, k]);
            }
            // Le bras de soin reste par-dessus : le drap passe dessous et se creuse un peu autour pour bien dégager
            // la plaie. Le long du flanc, le plancher du corps est élargi d'une cellule : la retombée du drap entre le
            // buste et le bras se fait à l'extérieur du corps (sinon la paroi, interpolée, traverse le flanc).
            var armLow = new float[nx, nzIn];
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nzIn; k++)
                    armLow[i, k] = armUnder[i, k] < MattressTop + ArmOnMattress ? armUnder[i, k] : float.PositiveInfinity;
            var armBand = MinFilter(armLow, ArmBand);
            var bodyFloor = MaxFilter(top, 1);
            for (int pass = 0; pass < 4; pass++)
            {
                if (pass > 0) h = Blur(h);
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nzIn; k++)
                    {
                        float lo = Mathf.Max(MattressTop + 0.006f, float.IsNegativeInfinity(bodyFloor[i, k]) ? 0f : bodyFloor[i, k] + 0.004f);
                        if (!float.IsPositiveInfinity(armLow[i, k]))
                            h[i, k] = Mathf.Max(MattressTop + 0.004f, armLow[i, k] - 0.006f, lo); // sous le bras, sauf contre le flanc
                        else if (!float.IsPositiveInfinity(armBand[i, k]))
                            h[i, k] = Mathf.Max(Mathf.Min(h[i, k], armBand[i, k] + 0.004f), lo); // autour : creusé, sans percer le corps
                        else h[i, k] = Mathf.Max(h[i, k], lo);
                    }
            }

            // Maillage : grille sur le matelas + retombées des deux côtés
            int hangCells = Mathf.CeilToInt(Hang / Cell);
            int nz = nzIn + 2 * hangCells;
            var pos = new Vector3[nx * nz];
            var uv = new Vector2[nx * nz];
            var chestW = new float[nx * nz];
            Vector3 chestLocal = patient.InverseTransformPoint(chest.position);
            for (int i = 0; i < nx; i++)
            {
                float x = Mathf.Min(FootX + i * Cell, topX);
                for (int k = 0; k < nz; k++)
                {
                    int kin = Mathf.Clamp(k - hangCells, 0, nzIn - 1);
                    float z = MattressZ0 + kin * Cell, y = h[i, kin];
                    float s = k < hangCells ? (hangCells - k) * Cell : k >= hangCells + nzIn ? (k - hangCells - nzIn + 1) * Cell : 0f;
                    if (s > 0f)
                    {
                        // Le tissu passe l'arête du matelas en s'arrondissant, puis pend
                        float side = k < hangCells ? -1f : 1f;
                        float edgeZ = side < 0f ? MattressZ0 : MattressZ1;
                        float bend = Mathf.Min(s, 0.03f);
                        z = edgeZ + side * (0.012f + bend * 0.5f + (s - bend) * 0.06f);
                        y = Mathf.Lerp(y, MattressTop + 0.01f, Mathf.Clamp01(s / 0.03f)) - Mathf.Max(0f, s - 0.02f);
                    }
                    // Plis légers
                    y += (Mathf.PerlinNoise(x * 9f + 3.1f, z * 4f) - 0.5f) * 0.006f;
                    // Revers en haut du drap
                    if (x > topX - 0.09f) y += 0.004f;
                    int idx = i * nz + k;
                    pos[idx] = new Vector3(x, y, z);
                    uv[idx] = new Vector2(x * 2f, z * 2f);
                    Vector2 d = new Vector2((x - chestLocal.x) / 0.2f, (z - chestLocal.z) / 0.17f);
                    chestW[idx] = s > 0f ? 0f : Mathf.Exp(-d.sqrMagnitude) * Mathf.Clamp01((y - MattressTop - 0.05f) / 0.08f);
                }
            }
            var idxs = new List<int>();
            for (int i = 0; i < nx - 1; i++)
                for (int k = 0; k < nz - 1; k++)
                {
                    int a = i * nz + k, b = a + 1, c = a + nz, d = c + 1;
                    idxs.AddRange(new[] { a, b, c, b, d, c });
                }

            var mesh = new Mesh { name = "Sheet_" + key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = pos;
            mesh.uv = uv;
            mesh.triangles = idxs.ToArray();
            // Orientation : normales vers le haut
            mesh.RecalculateNormals();
            if (mesh.normals.Length > 0 && mesh.normals[nz / 2].y < 0f) { mesh.triangles = idxs.AsEnumerable().Reverse().ToArray(); mesh.RecalculateNormals(); }
            mesh.boneWeights = chestW.Select(w => new BoneWeight { boneIndex0 = 0, weight0 = 1f - w, boneIndex1 = 1, weight1 = w }).ToArray();

            var go = new GameObject("Sheet");
            go.transform.SetParent(patient, false);
            mesh.bindposes = new[] { go.transform.worldToLocalMatrix * go.transform.localToWorldMatrix, chest.worldToLocalMatrix * go.transform.localToWorldMatrix };
            mesh.RecalculateBounds();
            string path = MeshDir + "Sheet_" + key + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var sheet = go.AddComponent<SkinnedMeshRenderer>();
            sheet.sharedMesh = mesh;
            sheet.bones = new[] { go.transform, chest };
            sheet.rootBone = go.transform;
            sheet.sharedMaterial = mat;
            sheet.localBounds = mesh.bounds;
            // Pas de collider : il recouvrirait le bras de soin et arrêterait le rayon de la souris (seringue, brassard...).
            // Le matelas et le cadre du lit suffisent pour viser le lit.
            Object.DestroyImmediate(baked);
            return sheet;
        }

        private static bool IsCareArm(string bone) =>
            bone.Contains("_l_") && (bone.StartsWith("upperarm") || bone.StartsWith("lowerarm") || bone.StartsWith("hand")
                                      || bone.StartsWith("thumb") || bone.StartsWith("index") || bone.StartsWith("middle")
                                      || bone.StartsWith("ring") || bone.StartsWith("pinky"));

        private static bool IsHead(string bone) =>
            bone.StartsWith("neck") || bone.StartsWith("head") || bone.StartsWith("jaw") || bone.StartsWith("eye") || bone.StartsWith("mouth");

        private static float[,] Fill(int nx, int nz, float v)
        {
            var a = new float[nx, nz];
            for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) a[i, k] = v;
            return a;
        }

        /// <summary>Projette un triangle sur la grille (vue de dessus) : garde le point le plus haut, ou le plus bas pour le bras.</summary>
        private static void Raster(Vector3 a, Vector3 b, Vector3 c, int nx, int nz, float topX, float[,] buf, bool lowest)
        {
            float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
            int i0 = Mathf.Max(0, Mathf.CeilToInt((minX - FootX) / Cell)), i1 = Mathf.Min(nx - 1, Mathf.FloorToInt((maxX - FootX) / Cell));
            int k0 = Mathf.Max(0, Mathf.CeilToInt((minZ - MattressZ0) / Cell)), k1 = Mathf.Min(nz - 1, Mathf.FloorToInt((maxZ - MattressZ0) / Cell));
            float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(det) < 1e-9f) return;
            for (int i = i0; i <= i1; i++)
                for (int k = k0; k <= k1; k++)
                {
                    float x = FootX + i * Cell, z = MattressZ0 + k * Cell;
                    float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det;
                    float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
                    float l3 = 1f - l1 - l2;
                    if (l1 < -0.001f || l2 < -0.001f || l3 < -0.001f) continue;
                    float y = l1 * a.y + l2 * b.y + l3 * c.y;
                    buf[i, k] = lowest ? Mathf.Min(buf[i, k], y) : Mathf.Max(buf[i, k], y);
                }
        }

        /// <summary>Minimum sur un voisinage carré de rayon <paramref name="r"/> cellules (élargit l'empreinte du bras).</summary>
        private static float[,] MaxFilter(float[,] h, int r)
        {
            int nx = h.GetLength(0), nz = h.GetLength(1);
            var neg = new float[nx, nz];
            for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) neg[i, k] = -h[i, k];
            var o = MinFilter(neg, r);
            for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) o[i, k] = -o[i, k];
            return o;
        }

        private static float[,] MinFilter(float[,] h, int r)
        {
            int nx = h.GetLength(0), nz = h.GetLength(1);
            var o = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float m = float.PositiveInfinity;
                    for (int a = Mathf.Max(0, i - r); a <= Mathf.Min(nx - 1, i + r); a++)
                        for (int b = Mathf.Max(0, k - r); b <= Mathf.Min(nz - 1, k + r); b++)
                            m = Mathf.Min(m, h[a, b]);
                    o[i, k] = m;
                }
            return o;
        }

        private static float[,] Blur(float[,] h)
        {
            int nx = h.GetLength(0), nz = h.GetLength(1);
            var o = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float s = 0f; int n = 0;
                    for (int di = -1; di <= 1; di++)
                        for (int dk = -1; dk <= 1; dk++)
                        {
                            int a = i + di, b = k + dk;
                            if (a < 0 || b < 0 || a >= nx || b >= nz) continue;
                            s += h[a, b]; n++;
                        }
                    o[i, k] = s / n;
                }
            return o;
        }
    }
}
