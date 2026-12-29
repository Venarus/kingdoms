using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// People on the streets. The simulation decides where a citizen belongs; this class walks a figure there.
    /// Only a limited number is shown, the rest of a large city lives on in the numbers.
    /// </summary>
    public sealed class CitizenViews : MonoBehaviour
    {
        public const int MaxVisible = 140;
        private const float WalkSpeed = 2.6f;

        private readonly Dictionary<int, Walker> walkers = new Dictionary<int, Walker>();
        private readonly List<int> gone = new List<int>();
        private readonly HashSet<int> alive = new HashSet<int>();

        // The kingdom whose people are being moved right now, and its stronghold in a match.
        private KingdomState kingdom;
        private Building seat;

        private sealed class Walker
        {
            public GameObject Model;
            public FigureAnimator Figure;
            public Occupation Look;
            public readonly List<Vector3> Path = new List<Vector3>();
            public string Goal;
            public float Wait;
        }

        public int Visible => walkers.Count;

        private void Start()
        {
            GameSession.Instance.WorldChanged += Clear;
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= Clear;
        }

        private void Clear()
        {
            foreach (Walker walker in walkers.Values) Destroy(walker.Model);
            walkers.Clear();
        }

        private void Update()
        {
            GameSession session = GameSession.Instance;
            float dt = Time.deltaTime * session.TimeScale;
            alive.Clear();
            Walk(session, session.Realm, dt);
            foreach (Realm realm in session.World.State.Realms)
            {
                if (realm != session.Realm && realm.Land == session.Land && !realm.Defeated) Walk(session, realm, dt);
            }
            gone.Clear();
            foreach (int id in walkers.Keys)
            {
                if (!alive.Contains(id)) gone.Add(id);
            }
            foreach (int id in gone)
            {
                Destroy(walkers[id].Model);
                walkers.Remove(id);
            }
        }

        private void Walk(GameSession session, Realm realm, float dt)
        {
            kingdom = realm.Kingdom;
            seat = kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);
            for (int i = 0; i < kingdom.Citizens.Count && alive.Count < MaxVisible; i += 1)
            {
                Citizen citizen = kingdom.Citizens[i];
                alive.Add(citizen.Id);
                if (!walkers.TryGetValue(citizen.Id, out Walker walker) || walker.Look != citizen.Occupation)
                {
                    Vector3 place = walker != null ? walker.Model.transform.position : EntryPoint(session, citizen);
                    if (walker != null) Destroy(walker.Model);
                    walker = Create(session, citizen, place);
                    walkers[citizen.Id] = walker;
                }
                Direct(session, citizen, walker);
                Move(session, citizen, walker, dt);
            }
        }

        private Walker Create(GameSession session, Citizen citizen, Vector3 place)
        {
            GameObject prefab = session.Library.Prefab(FigureFor(citizen));
            GameObject model = Instantiate(prefab, place, Quaternion.Euler(0, citizen.Id * 47 % 360, 0), transform);
            model.name = $"Citizen {citizen.Id} {citizen.Occupation}";
            return new Walker { Model = model, Figure = model.GetComponent<FigureAnimator>(), Look = citizen.Occupation, Wait = citizen.Id * 0.13f % 1.5f };
        }

        private static string FigureFor(Citizen citizen)
        {
            switch (citizen.Occupation)
            {
                case Occupation.Farmer: return "SM_CHR_Farmer_A";
                case Occupation.Woodcutter: return "SM_CHR_Woodcutter_A";
                case Occupation.Miner:
                case Occupation.Quarryman: return "SM_CHR_Miner_A";
                case Occupation.Smelter:
                case Occupation.Blacksmith:
                case Occupation.Baker: return "SM_CHR_Smith_A";
                case Occupation.Carrier: return "SM_CHR_Carrier_A";
                default: return citizen.Id % 2 == 0 ? "SM_CHR_Peasant_F_A" : "SM_CHR_Peasant_M_A";
            }
        }

        private Vector3 EntryPoint(GameSession session, Citizen citizen)
        {
            Building home = kingdom.FindBuilding(citizen.HomeId);
            return home != null ? Door(session, home, citizen.Id) : Square(session, citizen.Id);
        }

        /// <summary>A place in front of a building; people beside each other, not in each other.</summary>
        private static Vector3 Door(GameSession session, Building building, int id)
        {
            float side = (id % 5 - 2) * 1.1f;
            float yaw = BuildingViews.YawOf(building.Turned) * Mathf.Deg2Rad;
            float depth = (float)building.Definition.Depth / 2 + 1.4f + id % 3 * 0.7f;
            float x = (float)building.X + Mathf.Sin(yaw) * depth + Mathf.Cos(yaw) * side;
            float z = (float)building.Z + Mathf.Cos(yaw) * depth - Mathf.Sin(yaw) * side;
            return session.OnGround(x, z);
        }

        private void Direct(GameSession session, Citizen citizen, Walker walker)
        {
            string goal;
            Vector3 target;
            Building work = kingdom.FindBuilding(citizen.WorkplaceId);
            Building home = kingdom.FindBuilding(citizen.HomeId);
            if (citizen.Activity == Activity.Working && work != null)
            {
                Shipment load = citizen.Occupation == Occupation.Carrier ? kingdom.Shipments.Find(s => s.CarrierId == citizen.Id) : null;
                Building place = load != null ? kingdom.FindBuilding(load.TargetId) ?? work : work;
                goal = "work" + place.Id;
                target = Door(session, place, citizen.Id);
            }
            else if (citizen.Activity == Activity.Working)
            {
                Building site = kingdom.Buildings.Find(b => b.Phase != BuildingPhase.Active || b.RepairOrdered);
                goal = site != null ? "site" + site.Id : "square";
                target = site != null ? Door(session, site, citizen.Id) : Square(session, citizen.Id);
            }
            else if (citizen.Activity == Activity.Resting)
            {
                // A new corner of the square every few hours.
                int turn = kingdom.HourOfDay / 2;
                goal = "square" + turn;
                target = Square(session, citizen.Id * 7 + turn * 13);
            }
            else
            {
                goal = "home";
                target = home != null ? Door(session, home, citizen.Id) : Square(session, citizen.Id);
            }
            if (goal == walker.Goal) return;
            walker.Goal = goal;
            walker.Path.Clear();
            Vector3 from = walker.Model.transform.position;
            List<Point> route = session.World.Paths(session.Land).Find(new Point(from.x, from.z), new Point(target.x, target.z));
            if (route == null) return;
            foreach (Point corner in route) walker.Path.Add(session.OnGround(corner.X, corner.Z));
        }

        private Vector3 Square(GameSession session, int seed)
        {
            float angle = seed * 2.39996f;
            float radius = 3 + seed * 37 % 80 / 10f;
            Building store = kingdom.Buildings.Count > 0 ? kingdom.Buildings[0] : null;
            Vector2 centre = seat != null ? new Vector2((float)seat.X, (float)(seat.Z + seat.SizeZ / 2) + 14)
                : session.Region == RegionId.Aurenhold || store == null ? session.Library.villageCentre : new Vector2((float)store.X + 14, (float)store.Z + 10);
            return session.OnGround(centre.x + Mathf.Sin(angle) * radius, centre.y + Mathf.Cos(angle) * radius);
        }

        private static void Move(GameSession session, Citizen citizen, Walker walker, float dt)
        {
            Transform body = walker.Model.transform;
            bool asleep = citizen.Activity == Activity.Sleeping && walker.Path.Count == 0 && citizen.HomeId != Citizen.None;
            if (walker.Model.activeSelf == asleep) walker.Model.SetActive(!asleep);
            if (asleep) return;
            if (walker.Wait > 0)
            {
                walker.Wait -= dt;
                return;
            }
            if (walker.Path.Count > 0)
            {
                Vector3 to = walker.Path[0] - body.position;
                to.y = 0;
                float step = WalkSpeed * dt;
                if (to.magnitude <= step)
                {
                    walker.Path.RemoveAt(0);
                }
                else
                {
                    Vector3 next = body.position + to.normalized * step;
                    body.position = session.OnGround(next.x, next.z);
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to), 1 - Mathf.Exp(-10 * dt));
                }
                walker.Figure.Play("Walk", 1.35f * Mathf.Max(session.TimeScale, 0.001f));
                return;
            }
            bool labour = citizen.Activity == Activity.Working && citizen.Occupation != Occupation.Carrier && (walker.Goal.StartsWith("work") || walker.Goal.StartsWith("site"));
            walker.Figure.Play(labour ? "Work" : "Idle", Mathf.Max(Mathf.Min(session.TimeScale, 2), 0.001f));
        }
    }
}
