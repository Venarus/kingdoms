using System.Collections.Generic;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Dust, sparks, smoke and fire in one place: a pool of simple particles drawn with instancing.
    /// Also the short rings that answer an order.
    /// </summary>
    public sealed class Effects : MonoBehaviour
    {
        private const int Limit = 1800;
        private const int Batch = 500;

        private readonly List<Particle> soft = new List<Particle>();
        private readonly List<Particle> bright = new List<Particle>();
        private readonly List<Mark> marks = new List<Mark>();
        private readonly Matrix4x4[] matrices = new Matrix4x4[Batch];
        private readonly Vector4[] colors = new Vector4[Batch];
        private Mesh quad;
        private Mesh ring;
        private Material softMaterial;
        private Material brightMaterial;
        private Material markMaterial;
        private MaterialPropertyBlock block;
        private float shake;

        private struct Particle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Color Color;
            public float Size;
            public float Growth;
            public float Age;
            public float Life;
            public float Gravity;
        }

        private struct Mark
        {
            public Vector3 Place;
            public Color Color;
            public float Age;
            public float Size;
        }

        public static Effects Instance { get; private set; }

        public int Count => soft.Count + bright.Count;

        /// <summary>Trembling of the picture after a heavy impact, in metres.</summary>
        public float Shake => shake;

        public void Dust(Vector3 place, int amount, float size, Color color, float spread = 0.8f)
        {
            for (int i = 0; i < amount; i += 1)
            {
                Vector2 way = Random.insideUnitCircle * spread;
                Add(soft, new Particle { Position = place + new Vector3(way.x * 0.5f, 0.15f, way.y * 0.5f), Velocity = new Vector3(way.x, Random.Range(0.25f, 0.9f), way.y), Color = color, Size = size * Random.Range(0.6f, 1.2f), Growth = size * 1.1f, Life = Random.Range(0.7f, 1.5f) });
            }
        }

        public void Sparks(Vector3 place, int amount)
        {
            for (int i = 0; i < amount; i += 1)
            {
                Vector3 way = Random.onUnitSphere * Random.Range(1.2f, 3.4f);
                way.y = Mathf.Abs(way.y) + 0.8f;
                Add(bright, new Particle { Position = place, Velocity = way, Color = new Color(1, Random.Range(0.6f, 0.9f), 0.35f, 1), Size = Random.Range(0.07f, 0.16f), Growth = -0.12f, Life = Random.Range(0.18f, 0.4f), Gravity = 9 });
            }
        }

        public void Flame(Vector3 place, float size)
        {
            Add(bright, new Particle { Position = place + Random.insideUnitSphere * size * 0.4f, Velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.4f, 2.8f), Random.Range(-0.3f, 0.3f)), Color = new Color(1, Random.Range(0.3f, 0.6f), 0.08f, 0.85f), Size = size * Random.Range(0.6f, 1.1f), Growth = -size * 0.5f, Life = Random.Range(0.45f, 0.95f) });
        }

        public void Smoke(Vector3 place, float size)
        {
            float grey = Random.Range(0.08f, 0.2f);
            Add(soft, new Particle { Position = place + Random.insideUnitSphere * size * 0.5f, Velocity = new Vector3(Random.Range(0.5f, 1.1f), Random.Range(1.8f, 3), Random.Range(-0.2f, 0.4f)), Color = new Color(grey, grey, grey, 0.5f), Size = size, Growth = size * 0.8f, Life = Random.Range(2.2f, 4) });
        }

        public void Impact(Vector3 place, Color earth)
        {
            Dust(place, 26, 1.7f, earth, 5);
            Sparks(place + Vector3.up * 0.4f, 14);
            shake = Mathf.Max(shake, 0.35f);
        }

        /// <summary>A shining mote that drifts, for the powers of the rulers.</summary>
        public void Glow(Vector3 place, Vector3 way, Color color, float size, float life)
        {
            Add(bright, new Particle { Position = place, Velocity = way, Color = color, Size = size, Growth = -size * 0.4f / life, Life = life });
        }

        /// <summary>A soft cloud that drifts.</summary>
        public void Cloud(Vector3 place, Vector3 way, Color color, float size, float life)
        {
            Add(soft, new Particle { Position = place, Velocity = way, Color = color, Size = size, Growth = size * 0.5f / life, Life = life });
        }

        /// <summary>The ground trembles.</summary>
        public void Tremble(float amount) => shake = Mathf.Max(shake, amount);

        /// <summary>Ring on the ground: where the order points, or whom it means.</summary>
        public void Point(Vector3 place, Color color, float size = 1.6f)
        {
            marks.Add(new Mark { Place = place, Color = color, Size = size });
        }

        private static void Add(List<Particle> list, Particle item)
        {
            if (list.Count >= Limit) list.RemoveAt(0);
            list.Add(item);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            GameLibrary library = GameSession.Instance.Library;
            quad = new Mesh
            {
                name = "Puff",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            ring = CompanyViews.Ring(40, 1.14f);
            softMaterial = library.puff;
            brightMaterial = new Material(library.puff) { enableInstancing = true };
            brightMaterial.SetFloat("_Target", (float)UnityEngine.Rendering.BlendMode.One);
            markMaterial = library.ghost;
            block = new MaterialPropertyBlock();
            GameSession.Instance.WorldChanged += Clear;
        }

        private void Clear()
        {
            soft.Clear();
            bright.Clear();
            marks.Clear();
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null) return;
            float dt = Time.deltaTime * Mathf.Max(GameSession.Instance.TimeScale > 0 ? 1 : 0, 0);
            shake = Mathf.MoveTowards(shake, 0, Time.unscaledDeltaTime * 0.9f);
            Draw(soft, softMaterial, view, dt);
            Draw(bright, brightMaterial, view, dt);
            for (int i = marks.Count - 1; i >= 0; i -= 1)
            {
                Mark mark = marks[i];
                mark.Age += Time.unscaledDeltaTime;
                if (mark.Age > 0.7f)
                {
                    marks.RemoveAt(i);
                    continue;
                }
                marks[i] = mark;
                float t = mark.Age / 0.7f;
                Color color = mark.Color;
                color.a = 0.9f * (1 - t);
                block.Clear();
                block.SetColor("_BaseColor", color);
                float size = mark.Size * (1.25f - 0.5f * t);
                Graphics.RenderMesh(new RenderParams(markMaterial) { matProps = block }, ring, 0, Matrix4x4.TRS(mark.Place + Vector3.up * 0.15f, Quaternion.identity, new Vector3(size, 1, size)));
            }
        }

        private void Draw(List<Particle> list, Material material, Camera view, float dt)
        {
            Quaternion facing = view.transform.rotation;
            int filled = 0;
            for (int i = list.Count - 1; i >= 0; i -= 1)
            {
                Particle p = list[i];
                p.Age += dt;
                if (p.Age >= p.Life || p.Size <= 0.01f)
                {
                    list[i] = list[list.Count - 1];
                    list.RemoveAt(list.Count - 1);
                    continue;
                }
                p.Velocity.y -= p.Gravity * dt;
                p.Velocity *= 1 - Mathf.Min(0.9f, 1.1f * dt);
                p.Position += p.Velocity * dt;
                p.Size += p.Growth * dt;
                list[i] = p;
                float t = p.Age / p.Life;
                Color color = p.Color;
                color.a *= Mathf.Min(1, t * 8) * (1 - t);
                matrices[filled] = Matrix4x4.TRS(p.Position, facing, Vector3.one * p.Size);
                colors[filled] = color;
                filled += 1;
                if (filled < Batch) continue;
                Submit(material, filled);
                filled = 0;
            }
            if (filled > 0) Submit(material, filled);
        }

        private void Submit(Material material, int count)
        {
            block.Clear();
            block.SetVectorArray("_BaseColor", colors);
            Graphics.RenderMeshInstanced(new RenderParams(material) { matProps = block, worldBounds = new Bounds(Vector3.zero, Vector3.one * 2000) }, quad, 0, matrices, count);
        }
    }
}
