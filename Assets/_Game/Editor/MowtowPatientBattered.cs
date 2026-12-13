using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Variante « couverte de coups » d'une patiente (la femme de la route, puis la patiente du lit 7) : entaille au front
    /// et coulures de sang, œil au beurre noir, saignement du nez, lèvre fendue, ecchymoses aux joues, au cou et aux bras,
    /// blouse tachée de sang. Peint en 3D sur la pose de liaison, dans une copie de la texture du corps sain.
    /// → Art/Materials/M_Patient_&lt;nom&gt;_Battue.mat
    /// </summary>
    public static partial class MowtowPatientBuilder
    {
        public const string BatteredSuffix = "_Battue";

        public static Material LoadBattered(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}M_Patient_{name}{BatteredSuffix}.mat");
            return mat != null ? mat : BuildBattered(name);
        }

        private class Mark
        {
            public enum Kind { Cut, Trickle, Bruise, Stain, Smear }
            public Kind kind;
            public Vector3 a, b;       // centre (ou segment a → b)
            public float radius;       // rayon (ou demi-largeur)
            public bool frontOnly;     // seulement la face avant (visage, buste)
            public float seed;
        }

        public static Material BuildBattered(string name)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}M_Patient_{name}.mat");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + name + ".glb");
            var tmp = Spawn(model);
            try
            {
                var smr = tmp.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = tmp.GetComponentsInChildren<Transform>().GroupBy(Bare).ToDictionary(g => g.Key, g => g.First());
                Vector3 B(string n) => bones[n].position;
                BakedWithNormals(smr, out var pos, out var nrm);
                var tex = Readable(baseMat.GetTexture("_BaseMap"));

                // Repère du visage : X vers la droite du personnage, Y vers le haut, Z vers l'avant
                Vector3 eyes = (B("eye_l") + B("eye_r")) * 0.5f;
                Vector3 up = (B("head") - B("neck")).normalized;
                Vector3 right = Vector3.ProjectOnPlane(B("eye_r") - B("eye_l"), up).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                if (Vector3.Dot(fwd, eyes - B("head")) < 0f) fwd = -fwd;
                Vector3 F(float x, float y) => eyes + right * x + up * y + fwd * 0.03f;

                // Buste : même repère, centré sur le haut du torse
                Vector3 chest = B("spine_03");
                Vector3 bodyUp = (B("neck") - B("spine_01")).normalized;
                Vector3 C(float x, float y) => chest + right * x + bodyUp * y + fwd * 0.12f;

                var marks = new List<Mark>
                {
                    // Entaille au front, côté droit, et le sang qui coule sur l'œil et la joue
                    new Mark { kind = Mark.Kind.Cut, a = F(-0.012f, 0.058f), b = F(0.034f, 0.05f), radius = 0.0045f, frontOnly = true },
                    new Mark { kind = Mark.Kind.Smear, a = F(0.012f, 0.052f), radius = 0.024f, frontOnly = true, seed = 1f },
                    new Mark { kind = Mark.Kind.Trickle, a = F(0.004f, 0.05f), b = F(0.010f, -0.02f), radius = 0.0032f, frontOnly = true, seed = 2f },
                    new Mark { kind = Mark.Kind.Trickle, a = F(0.022f, 0.048f), b = F(0.03f, -0.065f), radius = 0.0042f, frontOnly = true, seed = 3f },
                    new Mark { kind = Mark.Kind.Trickle, a = F(0.036f, 0.046f), b = F(0.048f, -0.03f), radius = 0.003f, frontOnly = true, seed = 4f },
                    // Œil au beurre noir (gauche), joue droite tuméfiée
                    new Mark { kind = Mark.Kind.Bruise, a = F(-0.032f, -0.006f), radius = 0.03f, frontOnly = true, seed = 5f },
                    new Mark { kind = Mark.Kind.Bruise, a = F(0.05f, -0.042f), radius = 0.022f, frontOnly = true, seed = 6f },
                    // Nez qui saigne jusqu'au menton, lèvre fendue
                    new Mark { kind = Mark.Kind.Trickle, a = F(-0.007f, -0.044f), b = F(-0.009f, -0.11f), radius = 0.0045f, frontOnly = true, seed = 7f },
                    new Mark { kind = Mark.Kind.Trickle, a = F(0.007f, -0.044f), b = F(0.011f, -0.1f), radius = 0.0035f, frontOnly = true, seed = 8f },
                    new Mark { kind = Mark.Kind.Cut, a = F(0.006f, -0.069f), b = F(0.016f, -0.072f), radius = 0.0035f, frontOnly = true },
                    // Cou : marques sombres
                    new Mark { kind = Mark.Kind.Bruise, a = (B("neck") + B("head")) * 0.5f + fwd * 0.05f - right * 0.03f, radius = 0.025f, frontOnly = true, seed = 9f },
                    // Bras : grosses ecchymoses
                    new Mark { kind = Mark.Kind.Bruise, a = (B("lowerarm_r") + B("hand_r")) * 0.5f, radius = 0.035f, seed = 10f },
                    new Mark { kind = Mark.Kind.Bruise, a = (B("upperarm_l") + B("lowerarm_l")) * 0.5f, radius = 0.04f, seed = 11f },
                    new Mark { kind = Mark.Kind.Smear, a = B("hand_r"), radius = 0.045f, seed = 12f },
                    // Blouse : larges taches de sang sur le buste, coulures vers le bas
                    new Mark { kind = Mark.Kind.Stain, a = C(0.04f, 0.08f), radius = 0.1f, frontOnly = true, seed = 13f },
                    new Mark { kind = Mark.Kind.Stain, a = C(-0.07f, -0.05f), radius = 0.07f, frontOnly = true, seed = 14f },
                    new Mark { kind = Mark.Kind.Trickle, a = C(0.05f, 0.0f), b = C(0.06f, -0.3f), radius = 0.008f, frontOnly = true, seed = 15f },
                    new Mark { kind = Mark.Kind.Trickle, a = C(-0.02f, -0.02f), b = C(-0.03f, -0.24f), radius = 0.006f, frontOnly = true, seed = 16f },
                };

                Paint(tex, smr.sharedMesh, pos, nrm, marks, fwd);
                return SaveMaterial(name + BatteredSuffix, tex, WoundedTexSize);
            }
            finally { Object.DestroyImmediate(tmp); }
        }

        private static void Paint(Texture2D tex, Mesh mesh, Vector3[] pos, Vector3[] nrm, List<Mark> marks, Vector3 fwd)
        {
            var uv = mesh.uv;
            var tris = mesh.triangles;
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels();
            var fresh = new Color(0.42f, 0.02f, 0.02f);
            var dried = new Color(0.22f, 0.02f, 0.02f);
            var bruise = new Color(0.32f, 0.16f, 0.3f);
            var yellow = new Color(0.62f, 0.58f, 0.3f);

            foreach (var mk in marks)
            {
                bool segment = mk.kind == Mark.Kind.Trickle || mk.kind == Mark.Kind.Cut;
                Vector3 mid = segment ? (mk.a + mk.b) * 0.5f : mk.a;
                float reach = (segment ? Vector3.Distance(mk.a, mk.b) * 0.5f : 0f) + mk.radius * 1.6f + 0.02f;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (Vector3.Distance(pos[a], mid) > reach && Vector3.Distance(pos[b], mid) > reach && Vector3.Distance(pos[c], mid) > reach) continue;
                    if (mk.frontOnly && Vector3.Dot(nrm[a] + nrm[b] + nrm[c], fwd) < 0.3f) continue;
                    RasterBary(uv[a], uv[b], uv[c], w, h, (x, y, ba, bb, bc) =>
                    {
                        Vector3 p = pos[a] * ba + pos[b] * bb + pos[c] * bc;
                        int i = y * w + x;
                        px[i] = Apply(mk, p, px[i], fresh, dried, bruise, yellow);
                    });
                }
            }
            tex.SetPixels(px);
            tex.Apply();
        }

        private static Color Apply(Mark mk, Vector3 p, Color o, Color fresh, Color dried, Color bruise, Color yellow)
        {
            float n = Mathf.PerlinNoise(p.x * 140f + mk.seed * 13f, p.y * 140f + p.z * 90f);
            switch (mk.kind)
            {
                case Mark.Kind.Cut:
                {
                    float d = DistToSegment(p, mk.a, mk.b, out _);
                    float edge = mk.radius * (0.7f + 0.6f * n);
                    if (d < edge) return Color.Lerp(dried * 0.7f, fresh, Mathf.InverseLerp(edge, 0f, d) * 0.6f);
                    if (d < edge * 2.5f) return Color.Lerp(o, fresh * 1.1f, 0.75f * Mathf.InverseLerp(edge * 2.5f, edge, d));
                    return o;
                }
                case Mark.Kind.Trickle:
                {
                    float d = DistToSegment(p, mk.a, mk.b, out float k);
                    // Coulure : ondule, s'affine vers le bas, se termine en goutte
                    float wobble = (Mathf.PerlinNoise(k * 6f + mk.seed * 7f, mk.seed) - 0.5f) * mk.radius * 2.2f;
                    float width = mk.radius * (1f - 0.55f * k) + (k > 0.9f ? mk.radius * 0.6f : 0f);
                    float dd = Mathf.Abs(d + wobble * 0.5f);
                    if (dd > width) return o;
                    var col = Color.Lerp(fresh, dried, k * 0.6f + n * 0.25f);
                    return Color.Lerp(o, col, Mathf.InverseLerp(width, width * 0.4f, dd) * 0.95f);
                }
                case Mark.Kind.Bruise:
                {
                    float d = Vector3.Distance(p, mk.a) / (mk.radius * (0.8f + 0.4f * n));
                    if (d > 1f) return o;
                    // Cœur violacé, bord jaunâtre ; la peau reste visible dessous (multiplication)
                    float core = Mathf.SmoothStep(1f, 0.25f, d);
                    var tint = Color.Lerp(yellow, bruise, Mathf.SmoothStep(0.85f, 0.4f, d));
                    var mul = new Color(o.r * tint.r * 1.6f, o.g * tint.g * 1.6f, o.b * tint.b * 1.6f);
                    return Color.Lerp(o, mul, core * 0.9f);
                }
                case Mark.Kind.Stain:
                {
                    float d = Vector3.Distance(p, mk.a) / mk.radius;
                    float blot = d - 0.45f * (n - 0.5f) - 0.25f * (Mathf.PerlinNoise(p.x * 30f + mk.seed, p.y * 30f) - 0.5f);
                    if (blot > 1f) return o;
                    var col = Color.Lerp(dried, fresh, Mathf.PerlinNoise(p.x * 60f, p.y * 60f + mk.seed));
                    return Color.Lerp(o, col, Mathf.InverseLerp(1f, 0.8f, blot) * 0.92f);
                }
                default: // Smear : sang étalé, irrégulier, semi-transparent
                {
                    float d = Vector3.Distance(p, mk.a) / mk.radius;
                    float blot = d - 0.5f * (n - 0.5f);
                    if (blot > 1f) return o;
                    return Color.Lerp(o, Color.Lerp(fresh, dried, n), Mathf.InverseLerp(1f, 0.5f, blot) * 0.7f);
                }
            }
        }

        private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b, out float k)
        {
            Vector3 ab = b - a;
            k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * k);
        }
    }
}
