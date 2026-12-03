using System.Collections.Generic;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Route définie par des points de contrôle (Catmull-Rom). Clic droit sur le composant >
    /// "Reconstruire la route" pour régénérer les meshes (asphalte, lignes, bas-côtés, glissières).
    /// Fournit aussi le point de route le plus proche (respawn, IA, événements).
    /// </summary>
    public class RoadPath : MonoBehaviour
    {
        [Header("Tracé (local)")]
        [SerializeField] private List<Vector3> points = new List<Vector3>();
        [SerializeField] private bool closedLoop = true;
        [SerializeField] private float sampleSpacing = 2f;

        [Header("Profil")]
        [SerializeField] private float roadWidth = 7f;
        [SerializeField] private float shoulderWidth = 1.2f;
        [SerializeField] private float vergeWidth = 9f;
        [SerializeField] private float groundLevel = -0.4f;
        [SerializeField] private float dashLength = 3f;
        [SerializeField] private float dashGap = 6f;
        [SerializeField] private float lineWidth = 0.13f;

        [Header("Glissières")]
        [SerializeField] private bool guardrails = true;
        [SerializeField] private float postSpacing = 4f;

        [Header("Matériaux")]
        [SerializeField] private Material asphaltMaterial;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Material shoulderMaterial;
        [SerializeField] private Material vergeMaterial;
        [SerializeField] private Material railMaterial;

        [SerializeField, HideInInspector] private Vector3[] samples;
        [SerializeField, HideInInspector] private Vector3[] tangents;

        public IReadOnlyList<Vector3> Points => points;
        public int SampleCount => samples?.Length ?? 0;
        public float RoadWidth => roadWidth;

        public void SetPoints(IEnumerable<Vector3> newPoints)
        {
            points = new List<Vector3>(newPoints);
        }

        public Vector3 GetSample(int i, out Vector3 forward)
        {
            forward = transform.TransformDirection(tangents[i]);
            return transform.TransformPoint(samples[i]);
        }

        /// <summary>Point de route le plus proche (centre de la voie de droite) et sa direction.</summary>
        public bool GetClosest(Vector3 worldPos, out Vector3 position, out Vector3 forward)
        {
            position = worldPos;
            forward = Vector3.forward;
            if (samples == null || samples.Length == 0) return false;
            Vector3 local = transform.InverseTransformPoint(worldPos);
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < samples.Length; i++)
            {
                float d = (samples[i] - local).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            Vector3 t = tangents[best];
            Vector3 right = Vector3.Cross(Vector3.up, t).normalized;
            position = transform.TransformPoint(samples[best] + right * (roadWidth * 0.25f));
            forward = transform.TransformDirection(t);
            return true;
        }

        [ContextMenu("Reconstruire la route")]
        public void Rebuild()
        {
            if (points.Count < 2) return;
            Bake();

            var asphalt = new MeshBuilder();
            var lines = new MeshBuilder();
            var shoulders = new MeshBuilder();
            var verge = new MeshBuilder();
            var rails = new MeshBuilder();

            float half = roadWidth * 0.5f;
            float outer = half + shoulderWidth;

            asphalt.Strip(samples, tangents, closedLoop, -half, half, 0f, 0f, roadWidth);
            shoulders.Strip(samples, tangents, closedLoop, half, outer, -0.02f, -0.06f, shoulderWidth);
            shoulders.Strip(samples, tangents, closedLoop, -outer, -half, -0.06f, -0.02f, shoulderWidth);
            verge.StripToGround(samples, tangents, closedLoop, outer, outer + vergeWidth, -0.06f, groundLevel, vergeWidth);
            verge.StripToGround(samples, tangents, closedLoop, -outer - vergeWidth, -outer, -0.06f, groundLevel, vergeWidth, true);

            float edge = half - 0.3f;
            lines.Strip(samples, tangents, closedLoop, edge - lineWidth, edge, 0.012f, 0.012f, 1f);
            lines.Strip(samples, tangents, closedLoop, -edge, -edge + lineWidth, 0.012f, 0.012f, 1f);
            lines.Dashes(samples, tangents, closedLoop, lineWidth, dashLength, dashGap, 0.012f);

            var railWalls = new MeshBuilder();
            if (guardrails)
            {
                float railOffset = outer - 0.15f;
                rails.Rail(samples, tangents, closedLoop, railOffset, postSpacing);
                rails.Rail(samples, tangents, closedLoop, -railOffset, postSpacing);
                // Collision : mur invisible épais, pour ne jamais traverser la glissière à pleine vitesse
                railWalls.Wall(samples, tangents, closedLoop, railOffset - 0.05f, 0.6f, -0.5f, 1.6f);
                railWalls.Wall(samples, tangents, closedLoop, -railOffset + 0.05f, 0.6f, -0.5f, 1.6f);
            }

            Assign("Road_Asphalt", asphalt.ToMesh("Asphalt"), asphaltMaterial, true);
            Assign("Road_Shoulders", shoulders.ToMesh("Shoulders"), shoulderMaterial, true);
            Assign("Road_Verge", verge.ToMesh("Verge"), vergeMaterial, true);
            Assign("Road_Lines", lines.ToMesh("Lines"), lineMaterial, false);
            Assign("Road_Guardrails", rails.ToMesh("Guardrails"), railMaterial, false);
            Assign("Road_RailColliders", railWalls.ToMesh("RailColliders"), null, true, false);
        }

        private void Bake()
        {
            var dense = new List<Vector3>();
            int count = points.Count;
            int spans = closedLoop ? count : count - 1;
            const int perSpan = 24;
            for (int s = 0; s < spans; s++)
            {
                Vector3 p0 = points[Index(s - 1, count)];
                Vector3 p1 = points[Index(s, count)];
                Vector3 p2 = points[Index(s + 1, count)];
                Vector3 p3 = points[Index(s + 2, count)];
                for (int i = 0; i < perSpan; i++) dense.Add(CatmullRom(p0, p1, p2, p3, i / (float)perSpan));
            }
            if (!closedLoop) dense.Add(points[count - 1]);

            var result = new List<Vector3> { dense[0] };
            float carried = 0f;
            int n = closedLoop ? dense.Count : dense.Count - 1;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = dense[i];
                Vector3 b = dense[(i + 1) % dense.Count];
                float segment = Vector3.Distance(a, b);
                float d = sampleSpacing - carried;
                while (d <= segment)
                {
                    result.Add(Vector3.Lerp(a, b, d / segment));
                    d += sampleSpacing;
                }
                carried = segment - (d - sampleSpacing);
            }
            if (closedLoop && Vector3.Distance(result[result.Count - 1], result[0]) < sampleSpacing * 0.5f)
                result.RemoveAt(result.Count - 1);

            samples = result.ToArray();
            tangents = new Vector3[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                Vector3 prev = samples[closedLoop ? Wrap(i - 1, samples.Length) : Mathf.Max(0, i - 1)];
                Vector3 next = samples[closedLoop ? Wrap(i + 1, samples.Length) : Mathf.Min(samples.Length - 1, i + 1)];
                Vector3 t = next - prev;
                tangents[i] = t.sqrMagnitude > 0f ? t.normalized : Vector3.forward;
            }
        }

        private void Assign(string childName, Mesh mesh, Material mat, bool collider, bool render = true)
        {
            Transform child = transform.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(transform, false);
            }
            child.gameObject.isStatic = true;

#if UNITY_EDITOR
            if (!Application.isPlaying && gameObject.scene.IsValid())
            {
                string dir = "Assets/_Game/Art/Models/Generated";
                System.IO.Directory.CreateDirectory(dir);
                string path = $"{dir}/{gameObject.scene.name}_{name}_{childName}.asset";
                // CopySerialized sur un Mesh existant laisse des tampons GPU périmés (rails fantômes) :
                // on remplace l'asset entier.
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) UnityEditor.AssetDatabase.DeleteAsset(path);
                UnityEditor.AssetDatabase.CreateAsset(mesh, path);
            }
#endif

            if (render)
            {
                if (!child.TryGetComponent(out MeshFilter mf)) mf = child.gameObject.AddComponent<MeshFilter>();
                if (!child.TryGetComponent(out MeshRenderer mr)) mr = child.gameObject.AddComponent<MeshRenderer>();
                mf.sharedMesh = mesh;
                mr.sharedMaterial = mat;
            }
            var mc = child.GetComponent<MeshCollider>();
            if (collider)
            {
                if (mc == null) mc = child.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            else if (mc != null) DestroyImmediate(mc);
        }

        private static int Wrap(int i, int n) => ((i % n) + n) % n;

        // Route ouverte : les extrémités se prolongent elles-mêmes (pas de virage vers l'autre bout)
        private int Index(int i, int n) => closedLoop ? Wrap(i, n) : Mathf.Clamp(i, 0, n - 1);

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = transform.TransformPoint(points[i]);
                Gizmos.DrawSphere(p, 1.2f);
                if (i > 0 || closedLoop) Gizmos.DrawLine(transform.TransformPoint(points[Wrap(i - 1, points.Count)]), p);
            }
        }

        // ------------------------------------------------------------------ Mesh builder

        private class MeshBuilder
        {
            private readonly List<Vector3> v = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> tri = new List<int>();

            private static Vector3 Right(Vector3 t) => Vector3.Cross(Vector3.up, t).normalized;

            public void Strip(Vector3[] s, Vector3[] t, bool closed, float left, float right, float yLeft, float yRight, float uvScale)
            {
                int start = v.Count;
                int n = s.Length;
                float dist = 0f;
                for (int i = 0; i <= (closed ? n : n - 1); i++)
                {
                    int k = i % n;
                    if (i > 0) dist += Vector3.Distance(s[(i - 1) % n], s[k]);
                    Vector3 r = Right(t[k]);
                    v.Add(s[k] + r * left + Vector3.up * yLeft);
                    v.Add(s[k] + r * right + Vector3.up * yRight);
                    uv.Add(new Vector2(0f, dist / uvScale));
                    uv.Add(new Vector2(1f, dist / uvScale));
                }
                int rows = closed ? n : n - 1;
                for (int i = 0; i < rows; i++)
                {
                    int a = start + i * 2;
                    tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }

            /// <summary>Bande dont le bord extérieur descend à une hauteur absolue (talus).</summary>
            public void StripToGround(Vector3[] s, Vector3[] t, bool closed, float left, float right, float yInner, float groundY, float uvScale, bool leftSide = false)
            {
                int start = v.Count;
                int n = s.Length;
                float dist = 0f;
                for (int i = 0; i <= (closed ? n : n - 1); i++)
                {
                    int k = i % n;
                    if (i > 0) dist += Vector3.Distance(s[(i - 1) % n], s[k]);
                    Vector3 r = Right(t[k]);
                    Vector3 a = s[k] + r * left;
                    Vector3 b = s[k] + r * right;
                    if (leftSide) { a.y = groundY; b.y = s[k].y + yInner; }
                    else { a.y = s[k].y + yInner; b.y = groundY; }
                    v.Add(a);
                    v.Add(b);
                    uv.Add(new Vector2(0f, dist / uvScale));
                    uv.Add(new Vector2(1f, dist / uvScale));
                }
                int rows = closed ? n : n - 1;
                for (int i = 0; i < rows; i++)
                {
                    int a = start + i * 2;
                    tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }

            public void Dashes(Vector3[] s, Vector3[] t, bool closed, float width, float length, float gap, float y)
            {
                int n = s.Length;
                float period = length + gap;
                float dist = 0f;
                for (int i = 1; i < (closed ? n + 1 : n); i++)
                {
                    Vector3 a = s[(i - 1) % n];
                    Vector3 b = s[i % n];
                    float seg = Vector3.Distance(a, b);
                    float phase = dist % period;
                    if (phase < length)
                    {
                        Vector3 r = Right(t[i % n]) * (width * 0.5f);
                        Vector3 up = Vector3.up * y;
                        int k = v.Count;
                        v.Add(a - r + up); v.Add(a + r + up); v.Add(b - r + up); v.Add(b + r + up);
                        uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                        tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    }
                    dist += seg;
                }
            }

            public void Rail(Vector3[] s, Vector3[] t, bool closed, float offset, float postSpacing)
            {
                float side = Mathf.Sign(offset);
                // Lisse : face avant + dessus + face arrière
                Strip(s, t, closed, offset - side * 0.02f, offset - side * 0.02f, 0.45f, 0.75f, 2f);
                FixWinding(side < 0f);
                Strip(s, t, closed, offset - side * 0.02f, offset + side * 0.06f, 0.75f, 0.75f, 2f);
                FixWinding(side < 0f);
                Strip(s, t, closed, offset + side * 0.06f, offset + side * 0.06f, 0.75f, 0.45f, 2f);
                FixWinding(side < 0f);

                // Poteaux
                int n = s.Length;
                float dist = 0f, next = 0f;
                for (int i = 0; i < n; i++)
                {
                    if (i > 0) dist += Vector3.Distance(s[i - 1], s[i]);
                    if (dist < next) continue;
                    next += postSpacing;
                    Vector3 r = Right(t[i]);
                    Box(s[i] + r * (offset + side * 0.1f) + Vector3.up * 0.3f, new Vector3(0.1f, 0.9f, 0.1f), Quaternion.LookRotation(t[i]));
                }
            }

            /// <summary>Mur fermé (face intérieure, dessus, face extérieure) pour les collisions.</summary>
            public void Wall(Vector3[] s, Vector3[] t, bool closed, float offset, float thickness, float yBottom, float yTop)
            {
                float side = Mathf.Sign(offset);
                float back = offset + side * thickness;
                lastFixed = tri.Count;
                Strip(s, t, closed, offset, offset, yBottom, yTop, 1f);
                FixWinding(side < 0f);
                Strip(s, t, closed, offset, back, yTop, yTop, 1f);
                FixWinding(side < 0f);
                Strip(s, t, closed, back, back, yTop, yBottom, 1f);
                FixWinding(side < 0f);
            }

            private int lastFixed;

            private void FixWinding(bool flip)
            {
                if (flip)
                {
                    for (int i = lastFixed; i < tri.Count; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
                }
                lastFixed = tri.Count;
            }

            private void Box(Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Vector3[] c =
                {
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                    new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
                };
                int[][] faces = { new[] { 0, 3, 2, 1 }, new[] { 5, 6, 7, 4 }, new[] { 4, 7, 3, 0 }, new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 } };
                foreach (int[] f in faces)
                {
                    int k = v.Count;
                    foreach (int idx in f)
                    {
                        v.Add(center + rot * c[idx]);
                        uv.Add(Vector2.zero);
                    }
                    tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                lastFixed = tri.Count;
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetTriangles(tri, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
