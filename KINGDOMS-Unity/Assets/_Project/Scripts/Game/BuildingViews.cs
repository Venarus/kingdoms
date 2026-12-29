using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Keeps one model per building of the player: rising sites, upgrades, damage and removal.</summary>
    public sealed class BuildingViews : MonoBehaviour
    {
        private static readonly int BuildHeight = Shader.PropertyToID("_BuildHeight");

        [SerializeField] private ScatterField[] scatter = new ScatterField[0];

        private readonly Dictionary<int, View> views = new Dictionary<int, View>();
        private MaterialPropertyBlock block;

        private sealed class View
        {
            public string DefinitionId;
            public GameObject Model;
            public Renderer[] Renderers;
            public GameObject Scaffold;
            public float Height;
            public float Shown = -1;
            public float Drawn = -1;
            public Vector2 Size;
            public float NextSmoke;
        }

        public int Count => views.Count;

        /// <summary>Models face +Z, the side the camera starts on, so the player sees doors and signs.</summary>
        public static float YawOf(bool turned) => turned ? 90 : 0;

        public void Configure(ScatterField[] fields)
        {
            scatter = fields;
        }

        public Vector3? PositionOf(int buildingId)
        {
            return views.TryGetValue(buildingId, out View view) ? view.Model.transform.position : (Vector3?)null;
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
            foreach (View view in views.Values) Remove(view);
            views.Clear();
            if (!GameSession.Instance.Corrected) foreach (ScatterField field in scatter) field.Rebuild();
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            var alive = new HashSet<int>();
            foreach (Realm realm in session.World.State.Realms)
            {
                if (realm.Land != session.Land) continue;
                foreach (Building building in realm.Kingdom.Buildings)
                {
                    alive.Add(building.Id);
                    if (!views.TryGetValue(building.Id, out View view) || view.DefinitionId != building.Definition.Id)
                    {
                        if (view != null) Remove(view);
                        view = Create(session, realm, building);
                        views[building.Id] = view;
                    }
                    Refresh(session, building, view);
                    Burn(session, building, view);
                }
            }
            var gone = new List<int>();
            foreach (int id in views.Keys)
            {
                if (!alive.Contains(id)) gone.Add(id);
            }
            foreach (int id in gone)
            {
                Collapse(views[id]);
                Remove(views[id]);
                views.Remove(id);
            }
        }

        private View Create(GameSession session, Realm realm, Building building)
        {
            GameObject prefab = session.Library.Prefab(session.Library.Regional(building.Definition.AssetId, realm.Region));
            GameObject model = prefab != null ? Instantiate(prefab, transform) : new GameObject();
            model.name = $"{building.Definition.Id} {building.Id}";
            model.transform.SetPositionAndRotation(session.OnGround(building.X, building.Z), Quaternion.Euler(0, YawOf(building.Turned), 0));
            BuildingTag tag = model.AddComponent<BuildingTag>();
            tag.Id = building.Id;
            tag.OwnerId = realm.Id;
            foreach (ScatterField field in scatter) field.ClearRect((float)building.X, (float)building.Z, (float)building.SizeX + 2.5f, (float)building.SizeZ + 2.5f);
            var view = new View { DefinitionId = building.Definition.Id, Model = model, Renderers = model.GetComponentsInChildren<Renderer>(), Size = new Vector2((float)building.SizeX, (float)building.SizeZ) };
            foreach (Renderer item in view.Renderers) view.Height = Mathf.Max(view.Height, item.bounds.max.y - model.transform.position.y);
            if (session.Match != null) RaiseFlag(session, realm, building, view);
            return view;
        }

        // In a match everybody sees at once whose house this is.
        private void RaiseFlag(GameSession session, Realm realm, Building building, View view)
        {
            bool seat = building.Definition.Id == AurenholdBuildings.Stronghold;
            if (!seat && building.Definition.ArrowDamage <= 0 && building.Definition.Id != "barracks") return;
            GameObject flag = Instantiate(session.Library.Prefab("SM_Banner_A"), view.Model.transform);
            flag.name = "Colours";
            float side = view.Size.x / 2 - (seat ? 4 : 0.4f);
            flag.transform.localPosition = seat ? new Vector3(0, 0, view.Size.y / 2 + 1.5f) : new Vector3(-side, 0, view.Size.y / 2 - 0.3f);
            flag.transform.localScale = Vector3.one * (seat ? 1.45f : 0.72f);
            if (seat) flag.transform.localPosition += new Vector3(-6.5f, 0, 0);
            CompanyViews.Dye(flag, Heraldry.Of(realm.Id), block);
        }

        // Badly damaged buildings smoke, dying ones burn.
        private static void Burn(GameSession session, Building building, View view)
        {
            float health = (float)building.Health / building.Definition.MaxHealth;
            if (health > 0.62f || building.Phase != BuildingPhase.Active || Effects.Instance == null || session.TimeScale <= 0 || Time.time < view.NextSmoke) return;
            view.NextSmoke = Time.time + 0.12f;
            Vector3 centre = view.Model.transform.position;
            for (int i = 0; i < (health < 0.35f ? 2 : 1); i += 1)
            {
                Vector3 place = centre + new Vector3(Random.Range(-0.35f, 0.35f) * view.Size.x, Mathf.Min(view.Height * 0.55f, 9), Random.Range(-0.3f, 0.3f) * view.Size.y);
                if (Random.value < 0.5f) Effects.Instance.Smoke(place + Vector3.up, 1.5f);
                if (health < 0.45f) Effects.Instance.Flame(place, 1.3f);
            }
        }

        private static void Collapse(View view)
        {
            if (Effects.Instance == null || view.Model == null) return;
            Vector3 centre = view.Model.transform.position;
            for (int i = 0; i < 5; i += 1) Effects.Instance.Impact(centre + new Vector3(Random.Range(-0.4f, 0.4f) * view.Size.x, 1, Random.Range(-0.4f, 0.4f) * view.Size.y), new Color(0.5f, 0.45f, 0.38f, 0.7f));
            AudioDirector.Play(Sound.Crash, centre);
        }

        private void Refresh(GameSession session, Building building, View view)
        {
            bool site = building.Phase != BuildingPhase.Active;
            float progress = 1;
            if (building.Phase == BuildingPhase.UnderConstruction) progress = (float)building.BuildProgress / building.Definition.BuildWork;
            view.Shown = view.Shown < 0 ? progress : Mathf.MoveTowards(view.Shown, progress, Time.deltaTime * 0.5f);
            if (view.Drawn != view.Shown)
            {
                view.Drawn = view.Shown;
                block.Clear();
                block.SetFloat(BuildHeight, view.Model.transform.position.y + 0.25f + view.Height * view.Shown);
                foreach (Renderer item in view.Renderers) item.SetPropertyBlock(view.Shown >= 0.999f ? null : block);
            }
            if (site && view.Scaffold == null) view.Scaffold = CreateScaffold(session, building, view);
            if (!site && view.Scaffold != null)
            {
                Destroy(view.Scaffold);
                view.Scaffold = null;
            }
        }

        private static GameObject CreateScaffold(GameSession session, Building building, View view)
        {
            GameObject prefab = session.Library.Prefab("SM_Scaffold_4m");
            var root = new GameObject("Scaffold");
            root.transform.SetParent(view.Model.transform, false);
            if (prefab == null) return root;
            float w = (float)building.Definition.Width;
            float d = (float)building.Definition.Depth;
            foreach ((float yaw, float length, float distance) in new[] { (0f, w, d / 2), (180f, w, d / 2), (90f, d, w / 2), (270f, d, w / 2) })
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(length / 4.6f));
                for (int i = 0; i < count; i += 1)
                {
                    GameObject part = Instantiate(prefab, root.transform);
                    part.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                    part.transform.localPosition = Quaternion.Euler(0, yaw, 0) * new Vector3((i - (count - 1) / 2f) * 4.6f, 0, distance + 0.9f);
                }
            }
            return root;
        }

        private static void Remove(View view)
        {
            if (view.Model != null) Destroy(view.Model);
        }
    }
}
