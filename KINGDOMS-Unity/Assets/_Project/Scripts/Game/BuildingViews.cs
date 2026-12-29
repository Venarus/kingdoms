using System.Collections.Generic;
using Kingdoms.Core;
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
            foreach (ScatterField field in scatter) field.Rebuild();
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            var alive = new HashSet<int>();
            foreach (Building building in session.Kingdom.Buildings)
            {
                alive.Add(building.Id);
                if (!views.TryGetValue(building.Id, out View view) || view.DefinitionId != building.Definition.Id)
                {
                    if (view != null) Remove(view);
                    view = Create(session, building);
                    views[building.Id] = view;
                }
                Refresh(session, building, view);
            }
            var gone = new List<int>();
            foreach (int id in views.Keys)
            {
                if (!alive.Contains(id)) gone.Add(id);
            }
            foreach (int id in gone)
            {
                Remove(views[id]);
                views.Remove(id);
            }
        }

        private View Create(GameSession session, Building building)
        {
            GameObject prefab = session.Library.Prefab(session.Library.Regional(building.Definition.AssetId, session.Region));
            GameObject model = prefab != null ? Instantiate(prefab, transform) : new GameObject();
            model.name = $"{building.Definition.Id} {building.Id}";
            model.transform.SetPositionAndRotation(session.OnGround(building.X, building.Z), Quaternion.Euler(0, YawOf(building.Turned), 0));
            model.AddComponent<BuildingTag>().Id = building.Id;
            foreach (ScatterField field in scatter) field.ClearRect((float)building.X, (float)building.Z, (float)building.SizeX + 2.5f, (float)building.SizeZ + 2.5f);
            var view = new View { DefinitionId = building.Definition.Id, Model = model, Renderers = model.GetComponentsInChildren<Renderer>() };
            foreach (Renderer item in view.Renderers) view.Height = Mathf.Max(view.Height, item.bounds.max.y - model.transform.position.y);
            return view;
        }

        private void Refresh(GameSession session, Building building, View view)
        {
            bool site = building.Phase != BuildingPhase.Active;
            float progress = 1;
            if (building.Phase == BuildingPhase.UnderConstruction) progress = (float)building.BuildProgress / building.Definition.BuildWork;
            view.Shown = view.Shown < 0 ? progress : Mathf.MoveTowards(view.Shown, progress, Time.deltaTime * 0.5f);
            float limit = view.Shown >= 0.999f ? 100000 : view.Model.transform.position.y + 0.25f + view.Height * view.Shown;
            block.SetFloat(BuildHeight, limit);
            foreach (Renderer item in view.Renderers)
            {
                if (view.Shown >= 0.999f) item.SetPropertyBlock(null);
                else item.SetPropertyBlock(block);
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
