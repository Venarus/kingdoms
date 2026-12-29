using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Soldiers of all companies. In formation they keep their place; in a fight every man looks for an
    /// opponent. One swing or volley is shown for every blow of the simulation and lands with its damage.
    /// </summary>
    public sealed class CompanyViews : MonoBehaviour
    {
        private const float CorpseSeconds = 14;
        private const int RingsPerCall = 500;

        private readonly Dictionary<int, View> views = new Dictionary<int, View>();
        private readonly List<(GameObject Body, float Until)> corpses = new List<(GameObject, float)>();
        private readonly List<Missile> missiles = new List<Missile>();
        private readonly Dictionary<int, List<Matrix4x4>> rings = new Dictionary<int, List<Matrix4x4>>();
        private readonly List<Matrix4x4> chosen = new List<Matrix4x4>();
        private readonly Dictionary<int, Material> colours = new Dictionary<int, Material>();
        private readonly List<Matrix4x4> shafts = new List<Matrix4x4>();
        private readonly List<Matrix4x4> trails = new List<Matrix4x4>();
        private readonly HashSet<int> alive = new HashSet<int>();
        private readonly List<int> gone = new List<int>();
        private readonly Plane[] planes = new Plane[6];
        private Mesh ringMesh;
        private Mesh arrowMesh;
        private Mesh trailMesh;
        private Mesh stoneMesh;
        private Material chosenMaterial;
        private Material arrowMaterial;
        private Material trailMaterial;
        private Material stoneMaterial;
        private MaterialPropertyBlock block;
        private float clock;

        public static CompanyViews Instance { get; private set; }

        private sealed class View
        {
            public Company Company;
            public readonly List<Soldier> Soldiers = new List<Soldier>();
            public GameObject Standard;
            public int Strikes;
            public float NextDust;
            public bool Moving;

            /// <summary>Time that passed while nobody looked at these men.</summary>
            public float Owed;
        }

        private sealed class Soldier
        {
            public GameObject Model;
            public FigureAnimator Figure;
            public Vector3 Position;
            public Quaternion Rotation;
            public float StrikeAt = -1;
            public float BusyUntil;
            public float FlinchAt = -1;
            public float Lunge = -1;
        }

        private struct Missile
        {
            public Vector3 From;
            public Vector3 To;
            public float Start;
            public float Time;
            public float Arc;
            public bool Stone;
        }

        /// <summary>Average time this class needs for a frame.</summary>
        public float Milliseconds { get; private set; }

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
            return GameSession.Instance.Library.Regional(unit.AssetId, region);
        }

        /// <summary>Middle of the men as they are seen, for bars above their heads.</summary>
        public bool TryCentre(int companyId, out Vector3 centre)
        {
            centre = default;
            if (!views.TryGetValue(companyId, out View view) || view.Soldiers.Count == 0) return false;
            foreach (Soldier soldier in view.Soldiers) centre += soldier.Position;
            centre /= view.Soldiers.Count;
            return true;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            GameSession.Instance.WorldChanged += OnWorldChanged;
            GameLibrary library = GameSession.Instance.Library;
            block = new MaterialPropertyBlock();
            ringMesh = Ring(24, 1.2f);
            arrowMesh = ArrowMesh();
            trailMesh = TrailMesh();
            stoneMesh = library.Prefab("SM_Rock_A").GetComponentsInChildren<MeshFilter>()[1].sharedMesh;
            stoneMaterial = library.Prefab("SM_Rock_A").GetComponentsInChildren<MeshRenderer>()[1].sharedMaterial;
            chosenMaterial = Tinted(new Color(1, 0.86f, 0.42f, 0.95f));
            arrowMaterial = Tinted(new Color(0.22f, 0.15f, 0.09f, 1));
            trailMaterial = Tinted(new Color(1, 0.97f, 0.88f, 0.3f));
        }

        private static Material Tinted(Color color)
        {
            var material = new Material(GameSession.Instance.Library.ghost) { enableInstancing = true };
            material.SetColor("_BaseColor", color);
            return material;
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= OnWorldChanged;
            if (Instance == this) Instance = null;
        }

        private void OnWorldChanged()
        {
            // After a silent correction the same men stay on the field.
            if (GameSession.Instance.Corrected) return;
            foreach (View view in views.Values) Remove(view);
            views.Clear();
            foreach ((GameObject body, float _) in corpses) Destroy(body);
            corpses.Clear();
            missiles.Clear();
        }

        private static void Remove(View view)
        {
            foreach (Soldier soldier in view.Soldiers) Destroy(soldier.Model);
            Destroy(view.Standard);
        }

        private void LateUpdate()
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            GameSession session = GameSession.Instance;
            float dt = Time.deltaTime * session.TimeScale;
            clock += dt;
            alive.Clear();
            foreach (Company company in session.World.CompaniesIn(session.Land))
            {
                alive.Add(company.Id);
                if (!views.TryGetValue(company.Id, out View view))
                {
                    view = new View { Strikes = company.Strikes };
                    views.Add(company.Id, view);
                }
                view.Company = company;
                Muster(session, view);
            }
            GeometryUtility.CalculateFrustumPlanes(Camera.main, planes);
            foreach (int id in alive)
            {
                View view = views[id];
                view.Owed += dt;
                // Men outside the picture only take a step now and then.
                Vector3 middle = session.OnGround(view.Company.Position.X, view.Company.Position.Z);
                if ((Time.frameCount + id) % 8 != 0 && !GeometryUtility.TestPlanesAABB(planes, new Bounds(middle, new Vector3(30, 14, 30)))) continue;
                Refresh(session, view, view.Owed);
                view.Owed = 0;
            }
            ShowEvents(session);
            gone.Clear();
            foreach (int id in views.Keys)
            {
                if (!alive.Contains(id)) gone.Add(id);
            }
            foreach (int id in gone)
            {
                View view = views[id];
                if (view.Company.Soldiers <= 0)
                {
                    foreach (Soldier soldier in view.Soldiers) Bury(soldier);
                    Destroy(view.Standard);
                }
                else Remove(view);
                views.Remove(id);
            }
            for (int i = corpses.Count - 1; i >= 0; i -= 1)
            {
                // The ground takes the fallen in the last seconds.
                if (corpses[i].Until - clock < 2) corpses[i].Body.transform.position += Vector3.down * (0.35f * dt);
                if (clock < corpses[i].Until) continue;
                Destroy(corpses[i].Body);
                corpses.RemoveAt(i);
            }
            DrawMissiles();
            DrawRings(session);
            float spent = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            Milliseconds = Mathf.Lerp(Milliseconds, spent, 0.05f);
        }

        // ---- men -------------------------------------------------------------------

        private void Muster(GameSession session, View view)
        {
            Company company = view.Company;
            Realm owner = session.World.State.Find(company.OwnerId);
            // An engine is one machine, not a row of men.
            int wanted = company.Definition.SiegeDamage > 1 ? 1 : company.Soldiers;
            while (view.Soldiers.Count > wanted)
            {
                int fallen = view.Soldiers.Count > 1 ? Random.Range(1, view.Soldiers.Count) : 0;
                Bury(view.Soldiers[fallen]);
                view.Soldiers.RemoveAt(fallen);
            }
            if (view.Soldiers.Count < wanted)
            {
                Point[] slots = Formations.Slots(company.Formation, wanted, company.Definition.Mounted);
                Quaternion facing = Quaternion.Euler(0, (float)(company.Facing * Mathf.Rad2Deg), 0);
                Vector3 centre = session.OnGround(company.Position.X, company.Position.Z);
                GameObject prefab = session.Library.Prefab(FigureFor(company.Definition, owner.Region));
                while (view.Soldiers.Count < wanted)
                {
                    Point slot = slots[view.Soldiers.Count];
                    Vector3 place = centre + facing * new Vector3((float)slot.X, 0, (float)slot.Z);
                    GameObject model = Instantiate(prefab, place, facing, transform);
                    model.name = $"{company.Definition.Id} {company.Id}";
                    view.Soldiers.Add(new Soldier { Model = model, Figure = model.GetComponent<FigureAnimator>(), Position = place, Rotation = facing });
                }
            }
            if (view.Standard == null)
            {
                view.Standard = Instantiate(session.Library.Prefab("SM_Standard_A"), transform);
                Dye(view.Standard, Heraldry.Of(company.OwnerId), block);
            }
        }

        /// <summary>Colours the cloth of a flag, whatever else the model is made of.</summary>
        public static void Dye(GameObject flag, Color color, MaterialPropertyBlock block)
        {
            block.Clear();
            block.SetColor("_BaseColor", color);
            foreach (Renderer item in flag.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = item.sharedMaterials;
                for (int i = 0; i < materials.Length; i += 1)
                {
                    if (materials[i] != null && materials[i].name.StartsWith("M_Flag")) item.SetPropertyBlock(block, i);
                }
            }
        }

        private void Refresh(GameSession session, View view, float dt)
        {
            Company company = view.Company;
            UnitDefinition unit = company.Definition;
            bool engine = unit.SiegeDamage > 1;
            Quaternion facing = Quaternion.Euler(0, (float)(company.Facing * Mathf.Rad2Deg), 0);
            Vector3 centre = session.OnGround(company.Position.X, company.Position.Z);
            Point[] slots = Formations.Slots(company.Formation, view.Soldiers.Count, unit.Mounted);
            float pace = (float)unit.Speed * 1.55f * (company.Routing ? 1.2f : 1);

            View foe = null;
            bool melee = company.Fighting && !unit.IsRanged && !engine && !company.HitsBuilding && views.TryGetValue(company.HitTarget, out foe) && foe.Soldiers.Count > 0;
            if (view.Strikes != company.Strikes)
            {
                view.Strikes = company.Strikes;
                Strike(session, view, melee);
            }

            float speed = Mathf.Max(session.TimeScale, 0.001f);
            int walkers = 0;
            for (int i = 0; i < view.Soldiers.Count; i += 1)
            {
                Soldier soldier = view.Soldiers[i];
                Vector3 goal;
                Quaternion look = facing;
                float run = pace;
                if (melee)
                {
                    // Several men may share one opponent; they spread around him.
                    Soldier opponent = foe.Soldiers[i % foe.Soldiers.Count];
                    Vector3 away = centre - opponent.Position;
                    away.y = 0;
                    if (away.sqrMagnitude < 0.01f) away = -(facing * Vector3.forward);
                    int round = i / foe.Soldiers.Count;
                    float gap = 1.05f + (unit.Mounted ? 0.9f : 0) + (float)(unit.Range - 2) * 0.55f + (foe.Company.Definition.Mounted ? 0.6f : 0);
                    goal = opponent.Position + Quaternion.Euler(0, (round % 2 == 0 ? 1 : -1) * ((round + 1) / 2) * 42 + (i * 17 % 13 - 6) * 3, 0) * away.normalized * gap;
                    Vector3 to = opponent.Position - soldier.Position;
                    to.y = 0;
                    if (to.sqrMagnitude > 0.04f) look = Quaternion.LookRotation(to);
                    run = Mathf.Max(3.4f, pace);
                }
                else goal = centre + facing * new Vector3((float)slots[i].X, 0, (float)slots[i].Z);
                goal = Dry(session, centre, goal);

                Vector3 way = goal - soldier.Position;
                way.y = 0;
                float distance = way.magnitude;
                bool walking = distance > (melee ? 0.35f : 0.14f) && clock >= soldier.BusyUntil - 0.25f;
                if (walking)
                {
                    float step = Mathf.Min(distance, run * Mathf.Clamp(distance * 0.9f, 0.45f, melee ? 1.2f : 1.7f) * dt);
                    soldier.Position += way / distance * step;
                    walkers += 1;
                    if (distance > 0.7f) look = Quaternion.LookRotation(way);
                }
                soldier.Position = session.OnGround(soldier.Position.x, soldier.Position.z);
                soldier.Rotation = Quaternion.Slerp(soldier.Rotation, look, 1 - Mathf.Exp(-9 * dt));
                Pose(soldier, dt);
                if (soldier.Figure == null) continue;
                if (soldier.StrikeAt >= 0 && clock >= soldier.StrikeAt)
                {
                    // The clip is stretched so that its blow falls when the simulation counts it.
                    float length = soldier.Figure.Length("Attack");
                    float rate = Mathf.Clamp(length * 0.45f / (float)unit.Windup, 0.6f, 2.4f);
                    soldier.StrikeAt = -1;
                    soldier.BusyUntil = clock + length / rate * 0.92f;
                    soldier.Figure.Play("Attack", rate * speed, true);
                }
                if (clock < soldier.BusyUntil) continue;
                if (walking && distance > 0.3f) soldier.Figure.Play("Walk", speed * (unit.Mounted ? 1.25f : 1.2f) * (company.Routing ? 1.5f : 1));
                else soldier.Figure.Play("Idle", speed);
            }
            view.Moving = walkers * 2 > view.Soldiers.Count;
            Kick(session, view);
            Carry(view, facing);
        }

        // On bridges and banks the men crowd towards their company instead of stepping into the river.
        private static Vector3 Dry(GameSession session, Vector3 centre, Vector3 goal)
        {
            for (int i = 0; i < 5 && session.Terrain.IsWater(goal.x, goal.z); i += 1)
            {
                goal.x = Mathf.Lerp(goal.x, centre.x, 0.35f);
                goal.z = Mathf.Lerp(goal.z, centre.z, 0.35f);
            }
            return goal;
        }

        private static void Pose(Soldier soldier, float dt)
        {
            Vector3 place = soldier.Position;
            Quaternion rotation = soldier.Rotation;
            if (soldier.FlinchAt >= 0)
            {
                soldier.FlinchAt += dt;
                float t = soldier.FlinchAt / 0.32f;
                if (t >= 1) soldier.FlinchAt = -1;
                else
                {
                    rotation *= Quaternion.Euler(-19 * Mathf.Sin(t * Mathf.PI), 0, 0);
                    place -= soldier.Rotation * Vector3.forward * (0.16f * Mathf.Sin(t * Mathf.PI));
                }
            }
            if (soldier.Lunge >= 0)
            {
                soldier.Lunge += dt;
                float t = soldier.Lunge / 0.8f;
                if (t >= 1) soldier.Lunge = -1;
                else place += soldier.Rotation * Vector3.forward * (0.75f * Mathf.Sin(t * Mathf.PI) * (t < 0.5f ? 1 : 0.8f));
            }
            soldier.Model.transform.SetPositionAndRotation(place, rotation);
        }

        private void Strike(GameSession session, View view, bool melee)
        {
            Company company = view.Company;
            UnitDefinition unit = company.Definition;
            float windup = (float)unit.Windup;
            foreach (Soldier soldier in view.Soldiers)
            {
                if (soldier.Figure == null) soldier.Lunge = 0;
                else soldier.StrikeAt = clock + Random.value * (melee ? 0.22f : 0.12f);
            }
            if (!unit.IsRanged) return;
            Vector3 target = session.OnGround(company.HitPoint.X, company.HitPoint.Z);
            float flight = Mathf.Max(0.3f, (float)company.HitIn - windup);
            if (unit.Blast > 0)
            {
                Vector3 sling = view.Soldiers[0].Position + Vector3.up * 3;
                missiles.Add(new Missile { From = sling, To = target + Vector3.up * 0.5f, Start = clock + windup, Time = flight, Arc = 0.32f, Stone = true });
                return;
            }
            foreach (Soldier soldier in view.Soldiers)
            {
                Vector2 spread = Random.insideUnitCircle * (company.HitsBuilding ? 5 : 2.4f);
                Vector3 from = soldier.Position + Vector3.up * 1.45f;
                Vector3 to = target + new Vector3(spread.x, company.HitsBuilding ? 3 + Random.value * 3 : 0.4f, spread.y);
                missiles.Add(new Missile { From = from, To = to, Start = clock + windup + Random.value * 0.18f, Time = flight * Random.Range(0.92f, 1.05f), Arc = 0.17f });
            }
        }

        private void Kick(GameSession session, View view)
        {
            if (!view.Moving || clock < view.NextDust || Effects.Instance == null) return;
            bool mounted = view.Company.Definition.Mounted;
            view.NextDust = clock + (mounted ? 0.09f : 0.32f);
            Soldier one = view.Soldiers[Random.Range(0, view.Soldiers.Count)];
            Color earth = RegionLand.Earth;
            earth.a = mounted ? 0.34f : 0.2f;
            Effects.Instance.Dust(one.Position, mounted ? 2 : 1, mounted ? 0.95f : 0.5f, earth, 0.4f);
        }

        // The standard goes with the first man.
        private static void Carry(View view, Quaternion facing)
        {
            if (view.Soldiers.Count == 0) return;
            Soldier bearer = view.Soldiers[0];
            float up = view.Company.Definition.Mounted ? 0.55f : 0;
            view.Standard.transform.SetPositionAndRotation(bearer.Position + facing * new Vector3(0.34f, up, -0.34f), Quaternion.Euler(0, 25, 0));
        }

        private void Bury(Soldier soldier)
        {
            if (soldier.Figure == null || !soldier.Figure.Has("Die"))
            {
                Effects.Instance?.Impact(soldier.Position, new Color(0.3f, 0.22f, 0.15f, 0.7f));
                Destroy(soldier.Model);
                return;
            }
            soldier.Model.transform.SetPositionAndRotation(soldier.Position, soldier.Rotation);
            soldier.Figure.Play("Die", Random.Range(0.9f, 1.25f));
            corpses.Add((soldier.Model, clock + CorpseSeconds));
        }

        // ---- what the simulation reports ----------------------------------------------

        private void ShowEvents(GameSession session)
        {
            BattleSystem battle = session.World.Battle(session.Land);
            foreach (BattleEvent item in battle.Events)
            {
                switch (item.Type)
                {
                    case BattleEventType.Hit:
                        ShowHit(session, item);
                        break;
                    case BattleEventType.TowerShot:
                        ShootFromTower(session, item);
                        break;
                    case BattleEventType.Rout:
                        AudioDirector.Play(Sound.Rout, session.OnGround(item.Place.X, item.Place.Z));
                        break;
                    case BattleEventType.Strike:
                        if (views.TryGetValue(item.Source, out View from)) AudioDirector.Strike(from.Company.Definition, session.OnGround(from.Company.Position.X, from.Company.Position.Z));
                        break;
                }
            }
            battle.Events.Clear();
        }

        private void ShowHit(GameSession session, BattleEvent item)
        {
            Vector3 place = session.OnGround(item.Place.X, item.Place.Z);
            views.TryGetValue(item.Source, out View source);
            UnitDefinition weapon = source?.Company.Definition;
            Effects effects = Effects.Instance;
            if (effects == null) return;
            if (item.OnBuilding)
            {
                // Dust breaks out of the wall where the attacker stands.
                if (source == null || source.Soldiers.Count == 0) return;
                Vector3 wall = Vector3.Lerp(source.Soldiers[0].Position, place, weapon.IsRanged ? 0.75f : 0.35f) + Vector3.up * (weapon.IsRanged ? 3 : 1.2f);
                if (weapon.SiegeDamage > 1) effects.Impact(wall, new Color(0.55f, 0.5f, 0.42f, 0.7f));
                else effects.Dust(wall, 3, 0.6f, new Color(0.55f, 0.5f, 0.42f, 0.4f));
                AudioDirector.Play(weapon.SiegeDamage > 1 ? Sound.Crash : Sound.Chop, wall);
                return;
            }
            if (weapon != null && weapon.Blast > 0) effects.Impact(place, new Color(0.35f, 0.28f, 0.2f, 0.75f));
            if (!views.TryGetValue(item.Target, out View target) || target.Soldiers.Count == 0) return;
            int touched = Mathf.Clamp(Mathf.RoundToInt((float)item.Amount / 5), 1, 5);
            for (int i = 0; i < touched; i += 1)
            {
                Soldier soldier = target.Soldiers[Random.Range(0, target.Soldiers.Count)];
                soldier.FlinchAt = 0;
                if (weapon != null && !weapon.IsRanged) effects.Sparks(soldier.Position + Vector3.up * 1.15f, 4);
                effects.Dust(soldier.Position + Vector3.up * 0.7f, 2, 0.32f, new Color(0.42f, 0.1f, 0.07f, 0.55f), 0.5f);
            }
        }

        private void ShootFromTower(GameSession session, BattleEvent item)
        {
            if (!views.TryGetValue(item.Target, out View target) || target.Soldiers.Count == 0) return;
            bool seat = false;
            foreach (Realm realm in session.World.State.Realms) seat |= realm.Kingdom.FindBuilding(item.Source)?.Definition.Id == AurenholdBuildings.Stronghold;
            Vector3 top = session.OnGround(item.Place.X, item.Place.Z) + Vector3.up * (seat ? 9 : 10.5f);
            for (int i = 0; i < (seat ? 9 : 4); i += 1)
            {
                Soldier soldier = target.Soldiers[Random.Range(0, target.Soldiers.Count)];
                Vector3 side = seat ? new Vector3(Random.Range(-13f, 13f), 0, Random.Range(-9f, 9f)) : Vector3.zero;
                Vector2 spread = Random.insideUnitCircle * 0.8f;
                missiles.Add(new Missile { From = top + side, To = soldier.Position + new Vector3(spread.x, 0.6f, spread.y), Start = clock, Time = 0.6f, Arc = 0.05f });
            }
            AudioDirector.Play(Sound.Bow, top);
        }

        // ---- missiles and rings ------------------------------------------------------------

        private void DrawMissiles()
        {
            shafts.Clear();
            trails.Clear();
            for (int i = missiles.Count - 1; i >= 0; i -= 1)
            {
                Missile missile = missiles[i];
                float t = (clock - missile.Start) / missile.Time;
                if (t < 0) continue;
                if (t > 1)
                {
                    missiles[i] = missiles[missiles.Count - 1];
                    missiles.RemoveAt(missiles.Count - 1);
                    if (!missile.Stone && Effects.Instance != null && Random.value < 0.35f) Effects.Instance.Dust(missile.To, 1, 0.3f, new Color(0.5f, 0.42f, 0.3f, 0.35f), 0.3f);
                    continue;
                }
                float height = (missile.To - missile.From).magnitude * missile.Arc;
                Vector3 position = Vector3.Lerp(missile.From, missile.To, t) + Vector3.up * (4 * height * t * (1 - t));
                Vector3 direction = (missile.To - missile.From) + Vector3.up * (4 * height * (1 - 2 * t));
                if (missile.Stone)
                {
                    Graphics.RenderMesh(new RenderParams(stoneMaterial) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On }, stoneMesh, 0, Matrix4x4.TRS(position, Quaternion.Euler(clock * 260, clock * 190, 0), Vector3.one * 0.42f));
                    if (Effects.Instance != null && Random.value < 0.5f) Effects.Instance.Dust(position, 1, 0.45f, new Color(0.4f, 0.36f, 0.3f, 0.3f), 0.1f);
                    continue;
                }
                Quaternion along = Quaternion.LookRotation(direction);
                shafts.Add(Matrix4x4.TRS(position, along, new Vector3(1.6f, 1.6f, 1.15f)));
                trails.Add(Matrix4x4.TRS(position, along, new Vector3(1, 1, Mathf.Min(1, t * 6))));
            }
            Submit(arrowMaterial, arrowMesh, shafts);
            Submit(trailMaterial, trailMesh, trails);
        }

        private static void Submit(Material material, Mesh mesh, List<Matrix4x4> list)
        {
            var look = new RenderParams(material);
            for (int start = 0; start < list.Count; start += RingsPerCall) Graphics.RenderMeshInstanced(look, mesh, 0, list, Mathf.Min(RingsPerCall, list.Count - start), start);
        }

        private void DrawRings(GameSession session)
        {
            foreach (List<Matrix4x4> list in rings.Values) list.Clear();
            chosen.Clear();
            Selection selection = Selection.Instance;
            foreach (View view in views.Values)
            {
                Company company = view.Company;
                bool selected = selection != null && company.OwnerId == GameSession.Player && selection.IsSelected(company.Id);
                float radius = company.Definition.SiegeDamage > 1 ? 2.4f : company.Definition.Mounted ? 1.05f : 0.5f;
                if (!rings.TryGetValue(company.OwnerId, out List<Matrix4x4> own)) rings.Add(company.OwnerId, own = new List<Matrix4x4>());
                foreach (Soldier soldier in view.Soldiers)
                {
                    Matrix4x4 ring = RingUnder(session, soldier.Position, selected ? radius * 1.12f : radius);
                    if (selected) chosen.Add(ring);
                    else own.Add(ring);
                }
            }
            foreach (KeyValuePair<int, List<Matrix4x4>> item in rings)
            {
                if (item.Value.Count == 0) continue;
                if (!colours.TryGetValue(item.Key, out Material material))
                {
                    Color color = Heraldry.Of(item.Key);
                    color.a = 0.62f;
                    colours.Add(item.Key, material = Tinted(color));
                }
                Submit(material, ringMesh, item.Value);
            }
            if (chosen.Count > 0) Submit(chosenMaterial, ringMesh, chosen);
        }

        /// <summary>A ring lying on the slope under one soldier.</summary>
        private static Matrix4x4 RingUnder(GameSession session, Vector3 place, float radius)
        {
            var normal = new Vector3(
                session.OnGround(place.x - 1, place.z).y - session.OnGround(place.x + 1, place.z).y, 2,
                session.OnGround(place.x, place.z - 1).y - session.OnGround(place.x, place.z + 1).y);
            return Matrix4x4.TRS(place + Vector3.up * 0.07f, Quaternion.FromToRotation(Vector3.up, normal), new Vector3(radius, 1, radius));
        }

        public static Mesh Ring(int segments, float outer)
        {
            var points = new Vector3[segments * 2];
            var index = new int[segments * 6];
            for (int i = 0; i < segments; i += 1)
            {
                float a = i * Mathf.PI * 2 / segments;
                points[i * 2] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                points[i * 2 + 1] = points[i * 2] * outer;
                int n = (i + 1) % segments;
                new[] { i * 2, i * 2 + 1, n * 2 + 1, i * 2, n * 2 + 1, n * 2 }.CopyTo(index, i * 6);
            }
            var mesh = new Mesh { name = "Ring", vertices = points, triangles = index };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh TrailMesh()
        {
            const float W = 0.035f;
            var mesh = new Mesh
            {
                name = "Arrow trail",
                vertices = new[] { new Vector3(-W, 0, 0), new Vector3(W, 0, 0), new Vector3(0, 0, -3.2f), new Vector3(0, -W, 0), new Vector3(0, W, 0) },
                triangles = new[] { 0, 1, 2, 2, 1, 0, 3, 4, 2, 2, 4, 3 },
            };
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
