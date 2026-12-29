using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Soldiers in formation, their losses, arrows in flight and rings below the selected companies.</summary>
    public sealed class CompanyViews : MonoBehaviour
    {
        private const float CorpseSeconds = 12;
        private const int RingsPerCall = 500;

        private readonly Dictionary<int, View> views = new Dictionary<int, View>();
        private readonly List<(GameObject Body, float Until)> corpses = new List<(GameObject, float)>();
        private readonly List<Arrow> arrows = new List<Arrow>();
        private readonly List<Matrix4x4> rings = new List<Matrix4x4>();
        private Mesh ringMesh;
        private Mesh arrowMesh;
        private Material ringMaterial;
        private Material arrowMaterial;
        private float clock;

        private sealed class View
        {
            public Company Company;
            public readonly List<Soldier> Soldiers = new List<Soldier>();
            public float NextVolley;
        }

        private sealed class Soldier
        {
            public GameObject Model;
            public FigureAnimator Figure;
            public Vector3 Position;
        }

        private struct Arrow
        {
            public Vector3 From;
            public Vector3 To;
            public float Start;
            public float Time;
        }

        public int SoldierCount
        {
            get
            {
                int sum = 0;
                foreach (View view in views.Values) sum += view.Soldiers.Count;
                return sum;
            }
        }

        public static string FigureFor(UnitDefinition unit, RegionId region)
        {
            string code = region.ToString().Substring(0, 3).ToUpperInvariant();
            string id = unit.AssetId.Replace("SM_AUR_Unit", $"SM_{code}_Unit");
            return GameSession.Instance.Library.Prefab(id) != null ? id : unit.AssetId;
        }

        private void Start()
        {
            GameSession.Instance.WorldChanged += Clear;
            ringMesh = Ring(24);
            arrowMesh = ArrowMesh();
            ringMaterial = new Material(GameSession.Instance.Library.ghost) { enableInstancing = true };
            ringMaterial.SetColor("_BaseColor", new Color(1, 0.78f, 0.32f, 0.85f));
            arrowMaterial = new Material(ringMaterial);
            arrowMaterial.SetColor("_BaseColor", new Color(0.25f, 0.18f, 0.1f, 1));
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= Clear;
        }

        private void Clear()
        {
            foreach (View view in views.Values)
            {
                foreach (Soldier soldier in view.Soldiers) Destroy(soldier.Model);
            }
            views.Clear();
            foreach ((GameObject body, float _) in corpses) Destroy(body);
            corpses.Clear();
            arrows.Clear();
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            float dt = Time.deltaTime * session.TimeScale;
            clock += dt;
            var alive = new HashSet<int>();
            foreach (Company company in session.World.CompaniesIn(GameSession.Instance.Region))
            {
                alive.Add(company.Id);
                if (!views.TryGetValue(company.Id, out View view))
                {
                    view = new View { Company = company };
                    views.Add(company.Id, view);
                }
                Refresh(session, view, dt);
            }
            foreach (int id in new List<int>(views.Keys))
            {
                if (alive.Contains(id)) continue;
                bool dead = views[id].Company.Soldiers <= 0;
                foreach (Soldier soldier in views[id].Soldiers)
                {
                    if (dead) Bury(soldier);
                    else Destroy(soldier.Model);
                }
                views.Remove(id);
            }
            for (int i = corpses.Count - 1; i >= 0; i -= 1)
            {
                if (clock < corpses[i].Until) continue;
                Destroy(corpses[i].Body);
                corpses.RemoveAt(i);
            }
            DrawArrows();
            DrawRings(session);
        }

        private void Refresh(GameSession session, View view, float dt)
        {
            Company company = view.Company;
            Realm owner = session.World.State.Find(company.OwnerId);
            // A ram is one machine, not four men.
            int wanted = company.Definition.SiegeDamage > 1 ? 1 : company.Soldiers;
            while (view.Soldiers.Count > wanted)
            {
                Bury(view.Soldiers[view.Soldiers.Count - 1]);
                view.Soldiers.RemoveAt(view.Soldiers.Count - 1);
            }
            Point[] slots = Formations.Slots(company.Formation, wanted, company.Definition.Mounted);
            Quaternion facing = Quaternion.Euler(0, (float)(company.Facing * Mathf.Rad2Deg), 0);
            Vector3 centre = session.OnGround(company.Position.X, company.Position.Z);
            while (view.Soldiers.Count < wanted)
            {
                Vector3 place = centre + facing * new Vector3((float)slots[view.Soldiers.Count].X, 0, (float)slots[view.Soldiers.Count].Z);
                GameObject model = Instantiate(session.Library.Prefab(FigureFor(company.Definition, owner.Region)), place, facing, transform);
                model.name = $"{company.Definition.Id} {company.Id}";
                view.Soldiers.Add(new Soldier { Model = model, Figure = model.GetComponent<FigureAnimator>(), Position = place });
            }
            float pace = (float)company.Definition.Speed * 1.5f;
            for (int i = 0; i < wanted; i += 1)
            {
                Soldier soldier = view.Soldiers[i];
                Vector3 goal = centre + facing * new Vector3((float)slots[i].X, 0, (float)slots[i].Z);
                Vector3 to = goal - soldier.Position;
                to.y = 0;
                bool walking = to.magnitude > 0.12f;
                if (walking) soldier.Position += to.normalized * Mathf.Min(to.magnitude, pace * dt);
                soldier.Position = session.OnGround(soldier.Position.x, soldier.Position.z);
                Quaternion look = walking && to.magnitude > 0.5f ? Quaternion.LookRotation(to) : facing;
                soldier.Model.transform.SetPositionAndRotation(soldier.Position, Quaternion.Slerp(soldier.Model.transform.rotation, look, 1 - Mathf.Exp(-8 * dt)));
                if (soldier.Figure == null) continue;
                string clip = walking ? "Walk" : company.Fighting ? "Attack" : "Idle";
                soldier.Figure.Play(clip, Mathf.Max(session.TimeScale, 0.001f) * (walking && company.Definition.Mounted ? 1.2f : 1.15f));
            }
            if (company.Fighting && company.Definition.IsRanged) Shoot(session, view);
        }

        private void Shoot(GameSession session, View view)
        {
            if (clock < view.NextVolley) return;
            view.NextVolley = clock + 2.2f;
            Company target = null;
            foreach (Company other in session.World.CompaniesIn(GameSession.Instance.Region))
            {
                if (!session.World.State.Diplomacy.AtWar(view.Company.OwnerId, other.OwnerId)) continue;
                if (target == null || view.Company.Position.DistanceTo(other.Position) < view.Company.Position.DistanceTo(target.Position)) target = other;
            }
            if (target == null) return;
            Vector3 centre = session.OnGround(target.Position.X, target.Position.Z);
            foreach (Soldier soldier in view.Soldiers)
            {
                Vector2 spread = Random.insideUnitCircle * 2.2f;
                Vector3 from = soldier.Position + Vector3.up * 1.5f;
                Vector3 to = centre + new Vector3(spread.x, 0.7f, spread.y);
                arrows.Add(new Arrow { From = from, To = to, Start = clock + Random.value * 0.5f, Time = Mathf.Max(0.35f, (to - from).magnitude / 32) });
            }
        }

        private void DrawArrows()
        {
            for (int i = arrows.Count - 1; i >= 0; i -= 1)
            {
                Arrow arrow = arrows[i];
                float t = (clock - arrow.Start) / arrow.Time;
                if (t < 0) continue;
                if (t > 1)
                {
                    arrows.RemoveAt(i);
                    continue;
                }
                float height = (arrow.To - arrow.From).magnitude * 0.16f;
                Vector3 position = Vector3.Lerp(arrow.From, arrow.To, t) + Vector3.up * (4 * height * t * (1 - t));
                Vector3 direction = (arrow.To - arrow.From) + Vector3.up * (4 * height * (1 - 2 * t));
                Graphics.RenderMesh(new RenderParams(arrowMaterial), arrowMesh, 0, Matrix4x4.TRS(position, Quaternion.LookRotation(direction), Vector3.one));
            }
        }

        private void DrawRings(GameSession session)
        {
            if (Selection.Instance == null) return;
            rings.Clear();
            foreach (Company company in Selection.Instance.SelectedCompanies())
            {
                if (!views.TryGetValue(company.Id, out View view)) continue;
                float radius = company.Definition.SiegeDamage > 1 ? 2.6f : company.Definition.Mounted ? 1.15f : 0.55f;
                foreach (Soldier soldier in view.Soldiers) rings.Add(RingUnder(session, soldier.Position, radius));
            }
            var look = new RenderParams(ringMaterial);
            for (int start = 0; start < rings.Count; start += RingsPerCall)
            {
                Graphics.RenderMeshInstanced(look, ringMesh, 0, rings, Mathf.Min(RingsPerCall, rings.Count - start), start);
            }
        }

        /// <summary>A ring lying on the slope under one soldier.</summary>
        private static Matrix4x4 RingUnder(GameSession session, Vector3 place, float radius)
        {
            var normal = new Vector3(
                session.OnGround(place.x - 1, place.z).y - session.OnGround(place.x + 1, place.z).y, 2,
                session.OnGround(place.x, place.z - 1).y - session.OnGround(place.x, place.z + 1).y);
            return Matrix4x4.TRS(place + Vector3.up * 0.07f, Quaternion.FromToRotation(Vector3.up, normal), new Vector3(radius, 1, radius));
        }

        private void Bury(Soldier soldier)
        {
            if (soldier.Figure == null || !soldier.Figure.Has("Die"))
            {
                Destroy(soldier.Model);
                return;
            }
            soldier.Figure.Play("Die");
            corpses.Add((soldier.Model, clock + CorpseSeconds));
        }

        private static Mesh Ring(int segments)
        {
            var points = new Vector3[segments * 2];
            var index = new int[segments * 6];
            for (int i = 0; i < segments; i += 1)
            {
                float a = i * Mathf.PI * 2 / segments;
                points[i * 2] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                points[i * 2 + 1] = points[i * 2] * 1.16f;
                int n = (i + 1) % segments;
                new[] { i * 2, i * 2 + 1, n * 2 + 1, i * 2, n * 2 + 1, n * 2 }.CopyTo(index, i * 6);
            }
            var mesh = new Mesh { name = "Selection ring", vertices = points, triangles = index };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh ArrowMesh()
        {
            const float W = 0.018f;
            var mesh = new Mesh
            {
                name = "Arrow",
                vertices = new[] { new Vector3(-W, 0, -0.45f), new Vector3(W, 0, -0.45f), new Vector3(W, 0, 0.45f), new Vector3(-W, 0, 0.45f), new Vector3(0, -W, -0.45f), new Vector3(0, W, -0.45f), new Vector3(0, W, 0.45f), new Vector3(0, -W, 0.45f) },
                triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 4, 5, 6, 4, 6, 7 },
            };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
