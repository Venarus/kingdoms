using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Shows the powers of the rulers: snow, fire from the ships, roots, light on blessed companies, and
    /// the circle while the player chooses a place. Only a picture, the simulation knows nothing of it.
    /// </summary>
    public sealed class PowerViews : MonoBehaviour
    {
        private sealed class Show
        {
            public ActivePower Power;
            public float Age;
            public int Landed;
            public int Pulse = -1;
            public Mesh Ring;
            public readonly List<GameObject> Props = new List<GameObject>();
        }

        private readonly List<Show> shows = new List<Show>();
        private MaterialPropertyBlock block;
        private Mesh aim;
        private float next;

        public int Count => shows.Count;

        public static Color ColorOf(PowerKind kind)
        {
            switch (kind)
            {
                case PowerKind.Frost: return new Color(0.62f, 0.84f, 1);
                case PowerKind.Fury: return new Color(0.45f, 0.65f, 1);
                case PowerKind.Broadside: return new Color(1, 0.42f, 0.12f);
                case PowerKind.Spring: return new Color(0.45f, 1, 0.6f);
                case PowerKind.Roots: return new Color(0.45f, 0.72f, 0.25f);
                case PowerKind.Runes: return new Color(1, 0.55f, 0.15f);
                case PowerKind.Quake: return new Color(0.9f, 0.35f, 0.15f);
                default: return new Color(1, 0.85f, 0.42f);
            }
        }

        private void Start()
        {
            block = new MaterialPropertyBlock();
            GameSession.Instance.WorldChanged += Clear;
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= Clear;
        }

        private void Clear()
        {
            foreach (Show show in shows) Remove(show);
            shows.Clear();
        }

        private static void Remove(Show show)
        {
            Destroy(show.Ring);
            foreach (GameObject prop in show.Props) Destroy(prop);
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            if (session.Match == null || Effects.Instance == null) return;
            Aim(session);
            float dt = Time.deltaTime * session.TimeScale;
            foreach (ActivePower power in session.World.State.Powers)
            {
                if (shows.Exists(s => s.Power.Kind == power.Kind && s.Power.Since == power.Since && s.Power.RealmId == power.RealmId)) continue;
                var show = new Show { Power = power, Age = (session.World.State.Tick - power.Since) / 10f };
                shows.Add(show);
                Open(session, show);
            }
            bool emit = Time.time >= next && dt > 0;
            if (emit) next = Time.time + 0.03f;
            for (int i = shows.Count - 1; i >= 0; i -= 1)
            {
                Show show = shows[i];
                show.Age += dt;
                float length = (show.Power.Until - show.Power.Since) / 10f;
                if (show.Age > length + 0.6f)
                {
                    Remove(show);
                    shows.RemoveAt(i);
                    continue;
                }
                Play(session, show, length, emit);
            }
            if (emit) Bless(session);
        }

        // Circle under the pointer while a place is chosen.
        private void Aim(GameSession session)
        {
            Selection hand = Selection.Instance;
            if (hand == null || hand.AimingPower < 0 || !hand.TryGetGround(UnityEngine.InputSystem.Mouse.current.position.ReadValue(), out Vector3 point)) return;
            Power power = Peoples.Of(session.Region).Powers[hand.AimingPower];
            aim = GroundRing(session, point, (float)power.Radius, 0.7f, aim);
            Draw(session, aim, ColorOf(power.Kind), 0.8f);
        }

        private void Draw(GameSession session, Mesh ring, Color color, float strength)
        {
            color.a = strength;
            block.Clear();
            block.SetColor("_BaseColor", color);
            Graphics.RenderMesh(new RenderParams(session.Library.ghost) { matProps = block }, ring, 0, Matrix4x4.identity);
        }

        /// <summary>A ring that follows hills and hollows. The mesh is used again when one is given.</summary>
        public static Mesh GroundRing(GameSession session, Vector3 centre, float radius, float width, Mesh mesh = null)
        {
            const int Segments = 96;
            var points = new Vector3[Segments * 2];
            for (int i = 0; i < Segments; i += 1)
            {
                float angle = i * Mathf.PI * 2 / Segments;
                for (int side = 0; side < 2; side += 1)
                {
                    float reach = radius + side * width;
                    points[i * 2 + side] = session.OnGround(centre.x + Mathf.Sin(angle) * reach, centre.z + Mathf.Cos(angle) * reach) + Vector3.up * 0.3f;
                }
            }
            if (mesh == null)
            {
                var index = new int[Segments * 6];
                for (int i = 0; i < Segments; i += 1)
                {
                    int n = (i + 1) % Segments;
                    new[] { i * 2, i * 2 + 1, n * 2 + 1, i * 2, n * 2 + 1, n * 2 }.CopyTo(index, i * 6);
                }
                mesh = new Mesh { name = "Ground ring", vertices = points, triangles = index };
            }
            else mesh.vertices = points;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Somewhere(GameSession session, Vector3 centre, float radius)
        {
            Vector2 way = Random.insideUnitCircle * radius;
            return session.OnGround(centre.x + way.x, centre.z + way.y);
        }

        private static void Open(GameSession session, Show show)
        {
            show.Ring = GroundRing(session, session.OnGround(show.Power.Place.X, show.Power.Place.Z), Mathf.Max(8, (float)Peoples.Find(show.Power.Kind).Radius), 0.6f);
            PowerKind kind = show.Power.Kind;
            Vector3 centre = session.OnGround(show.Power.Place.X, show.Power.Place.Z);
            Color color = ColorOf(kind);
            float radius = Mathf.Max(8, (float)Peoples.Find(kind).Radius);
            AudioDirector.Play(Sound.Horn);
            Effects.Instance.Point(centre, color, radius);
            for (int i = 0; i < 160; i += 1) Effects.Instance.Glow(Somewhere(session, centre, radius) + Vector3.up * 0.3f, new Vector3(0, Random.Range(3f, 9f), 0), color, Random.Range(0.35f, 0.95f), Random.Range(0.9f, 2f));
            if (kind != PowerKind.Roots) return;
            for (int i = 0; i < 30; i += 1)
            {
                Vector3 place = Somewhere(session, centre, radius * 0.92f);
                GameObject root = Instantiate(session.Library.Prefab(i % 2 == 0 ? "SM_Tree_Dead_A" : "SM_Tree_Dead_B"), place, Quaternion.Euler(Random.Range(-28f, 28f), Random.Range(0, 360f), Random.Range(-28f, 28f)));
                root.transform.localScale = Vector3.one * 0.01f;
                show.Props.Add(root);
            }
        }

        private void Play(GameSession session, Show show, float length, bool emit)
        {
            ActivePower power = show.Power;
            Vector3 centre = session.OnGround(power.Place.X, power.Place.Z);
            float radius = (float)Peoples.Find(power.Kind).Radius;
            Color color = ColorOf(power.Kind);
            float left = Mathf.Clamp01((length - show.Age) / 1.2f);
            Draw(session, show.Ring, color, 0.7f * left);
            switch (power.Kind)
            {
                case PowerKind.Frost:
                    if (!emit) break;
                    for (int i = 0; i < 12; i += 1) Effects.Instance.Glow(Somewhere(session, centre, radius) + Vector3.up * Random.Range(3f, 11f), new Vector3(Random.Range(5f, 9f), Random.Range(-5f, -2.5f), Random.Range(-1f, 2f)), new Color(0.8f, 0.92f, 1, 1), Random.Range(0.2f, 0.42f), Random.Range(0.7f, 1.4f));
                    for (int i = 0; i < 2; i += 1) Effects.Instance.Cloud(Somewhere(session, centre, radius * 0.95f) + Vector3.up * 0.9f, new Vector3(3, 0.15f, 0.5f), new Color(0.85f, 0.92f, 1, 0.42f), Random.Range(5f, 9f), 2.4f);
                    break;
                case PowerKind.Spring:
                    if (!emit) break;
                    for (int i = 0; i < 8; i += 1) Effects.Instance.Glow(Somewhere(session, centre, radius) + Vector3.up * 0.2f, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1f, 2.4f), Random.Range(-0.3f, 0.3f)), Random.value < 0.3f ? new Color(1, 0.95f, 0.6f, 1) : color, Random.Range(0.3f, 0.7f), Random.Range(1.2f, 2.4f));
                    if (Random.value < 0.5f) Effects.Instance.Cloud(Somewhere(session, centre, radius * 0.9f) + Vector3.up * 0.4f, new Vector3(0.3f, 0.3f, 0), new Color(0.5f, 1, 0.65f, 0.2f), Random.Range(4f, 7f), 2);
                    break;
                case PowerKind.Roots:
                    float grown = Mathf.SmoothStep(0, 1, show.Age / 0.8f) * Mathf.SmoothStep(0, 1, left);
                    for (int i = 0; i < show.Props.Count; i += 1) show.Props[i].transform.localScale = Vector3.one * Mathf.Max(0.01f, grown * (0.42f + i % 5 * 0.09f));
                    if (!emit) break;
                    if (Random.value < 0.6f) Effects.Instance.Dust(Somewhere(session, centre, radius), 2, 1.2f, new Color(0.3f, 0.26f, 0.14f, 0.6f));
                    for (int i = 0; i < 3; i += 1) Effects.Instance.Glow(Somewhere(session, centre, radius) + Vector3.up * 0.4f, new Vector3(0, Random.Range(0.6f, 1.6f), 0), color, Random.Range(0.25f, 0.5f), 1.4f);
                    break;
                case PowerKind.Quake:
                    int pulse = (int)show.Age;
                    if (pulse != show.Pulse && show.Age < length)
                    {
                        show.Pulse = pulse;
                        Effects.Instance.Tremble(0.8f);
                        AudioDirector.Play(Sound.Crash, centre);
                        for (int i = 0; i < 7; i += 1) Effects.Instance.Impact(Somewhere(session, centre, radius), new Color(0.42f, 0.35f, 0.28f, 0.75f));
                    }
                    for (int i = 0; i < 6 && emit; i += 1) Effects.Instance.Flame(Somewhere(session, centre, radius), 2.4f);
                    if (emit) Effects.Instance.Smoke(Somewhere(session, centre, radius), 2.6f);
                    break;
                case PowerKind.Broadside:
                    Shots(session, show, emit);
                    break;
            }
        }

        // The ships lie far beyond the edge of the picture; only their shots are seen.
        private static void Shots(GameSession session, Show show, bool emit)
        {
            const float Flight = 1.1f;
            for (int shot = 0; shot < PowerSystem.ShotCount; shot += 1)
            {
                float landing = PowerSystem.ShotTick(shot) / 10f;
                Kingdoms.Core.Point goal = PowerSystem.ShotPlace(show.Power, shot);
                Vector3 to = session.OnGround(goal.X, goal.Z);
                float t = (show.Age - landing + Flight) / Flight;
                if (t > 0 && t < 1 && emit)
                {
                    Vector3 place = to + new Vector3(-34, 52, 14) * (1 - t);
                    for (int i = 0; i < 4; i += 1) Effects.Instance.Flame(place, 3.2f);
                    Effects.Instance.Smoke(place, 2.2f);
                }
                if (show.Age < landing || shot < show.Landed) continue;
                show.Landed = shot + 1;
                Effects.Instance.Impact(to, new Color(0.35f, 0.28f, 0.2f, 0.8f));
                AudioDirector.Play(Sound.Crash, to);
                for (int i = 0; i < 14; i += 1) Effects.Instance.Flame(to + Random.insideUnitSphere * 3, 1.9f);
            }
        }

        private static void Bless(GameSession session)
        {
            foreach (Company company in session.World.CompaniesIn(session.Land))
            {
                if (company.Blessing < 0 || !CompanyViews.Instance.TryCentre(company.Id, out Vector3 centre)) continue;
                bool fury = company.Blessing == (int)PowerKind.Fury;
                for (int i = 0; i < 3; i += 1)
                {
                    Vector3 place = Somewhere(session, centre, 5) + Vector3.up * Random.Range(0.3f, 1.8f);
                    Effects.Instance.Glow(place, new Vector3(0, fury ? 1.4f : 2.4f, 0), ColorOf((PowerKind)company.Blessing), Random.Range(0.35f, 0.75f), Random.Range(0.6f, 1.1f));
                }
            }
        }
    }
}
