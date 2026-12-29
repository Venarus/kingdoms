using System.Collections.Generic;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.Presentation;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kingdoms.Game
{
    /// <summary>Mouse on the map: selecting, box selection, orders and placing buildings.</summary>
    public sealed class Selection : MonoBehaviour
    {
        private Vector2 pressed;
        private bool dragging;
        private GameObject ghost;
        private MaterialPropertyBlock ghostColor;
        private bool turned;
        private Vector3 ghostPoint;
        private readonly HashSet<int> chosen = new HashSet<int>();
        private readonly Dictionary<int, int[]> groups = new Dictionary<int, int[]>();
        private float lastClick = -1;
        private int lastCompany = -1;

        public static Selection Instance { get; private set; }

        /// <summary>Ids of selected companies of the player.</summary>
        public SelectionModel Companies { get; } = new SelectionModel();

        public bool IsSelected(int companyId) => chosen.Contains(companyId);

        /// <summary>The next left click sends the companies fighting to a place.</summary>
        public bool AimingAdvance { get; private set; }

        /// <summary>Power of the ruler that waits for a place, or -1.</summary>
        public int AimingPower { get; private set; } = -1;

        /// <summary>Uses a power. Most need a place: the next left click chooses it.</summary>
        public void AimPower(int index)
        {
            GameSession session = GameSession.Instance;
            if (AimingPower == index || session.World.PowerObstacle(GameSession.Player, index) != null)
            {
                AimingPower = -1;
                return;
            }
            CancelPlacing();
            AimingAdvance = false;
            if (Peoples.Of(session.Region).Powers[index].Aimed) AimingPower = index;
            else session.Issue(new Command { Type = CommandType.CastPower, A = index });
        }

        /// <summary>Company below the pointer, for its name and health.</summary>
        public Company Hovered { get; private set; }

        /// <summary>Owner of the building below the pointer, -1 for none.</summary>
        public BuildingTag HoveredBuilding { get; private set; }

        /// <summary>What a right click would do now, for the hint next to the pointer.</summary>
        public string Intent { get; private set; } = string.Empty;

        public void AimAdvance()
        {
            AimingAdvance = Companies.Ids.Count > 0;
        }

        /// <summary>Selected building or -1.</summary>
        public int BuildingId { get; private set; } = -1;

        public string Placing { get; private set; }

        public PlacementResult PlacementState { get; private set; }

        public Formation Formation { get; private set; }

        /// <summary>Screen rectangle of the running box selection, origin at the bottom left.</summary>
        public Rect? Box { get; private set; }

        /// <summary>The interface answers whether the pointer is over one of its panels.</summary>
        public System.Func<bool> PointerOverInterface { get; set; } = () => false;

        public void BeginPlacing(string buildingId)
        {
            CancelPlacing();
            AimingAdvance = false;
            Placing = buildingId;
            GameSession session = GameSession.Instance;
            GameObject prefab = session.Library.Prefab(session.Library.Regional(session.Catalog.Get(buildingId).AssetId, session.Region));
            ghost = prefab != null ? Instantiate(prefab) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            ghost.name = "Ghost";
            foreach (Collider item in ghost.GetComponentsInChildren<Collider>()) Destroy(item);
            ghostColor ??= new MaterialPropertyBlock();
            foreach (Renderer item in ghost.GetComponentsInChildren<Renderer>())
            {
                var materials = new Material[item.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i += 1) materials[i] = session.Library.ghost;
                item.sharedMaterials = materials;
                item.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void CancelPlacing()
        {
            Placing = null;
            if (ghost != null) Destroy(ghost);
            ghost = null;
        }

        public void SelectBuilding(int id)
        {
            BuildingId = id;
            if (id >= 0) Companies.Replace(new int[0]);
        }

        public void SetFormation(Formation formation)
        {
            Formation = formation;
            Command(CommandType.SetFormation, (int)formation);
        }

        public List<Company> SelectedCompanies()
        {
            var list = new List<Company>();
            foreach (int id in Companies.Ids)
            {
                Company company = GameSession.Instance.World.FindCompany(id);
                if (company != null) list.Add(company);
            }
            return list;
        }

        /// <summary>Gives one order to all selected companies.</summary>
        public void Command(CommandType type, int a = 0, double x = 0, double z = 0)
        {
            var ids = new List<int>(Companies.Ids);
            if (ids.Count == 0) return;
            if (ids.Count > Multiplayer.Command.MaxCompanies) ids.RemoveRange(Multiplayer.Command.MaxCompanies, ids.Count - Multiplayer.Command.MaxCompanies);
            AudioDirector.Play(Sound.Order);
            GameSession.Instance.Issue(new Command { Type = type, A = a, X = x, Z = z, Companies = ids.ToArray() });
        }

        public bool TryGetGround(Vector2 screen, out Vector3 point)
        {
            // Marches along the view ray over the height field; the map needs no collider.
            Ray ray = Camera.main.ScreenPointToRay(screen);
            GameSession session = GameSession.Instance;
            point = default;
            if (ray.direction.y >= -0.01f) return false;
            float step = 2;
            float last = 0;
            for (float t = 0; t < 700; t += step)
            {
                Vector3 p = ray.GetPoint(t);
                if (p.y > session.Terrain.HeightAt(p.x, p.z))
                {
                    last = t;
                    continue;
                }
                float low = last;
                float high = t;
                for (int i = 0; i < 12; i += 1)
                {
                    float middle = (low + high) / 2;
                    Vector3 m = ray.GetPoint(middle);
                    if (m.y > session.Terrain.HeightAt(m.x, m.z)) low = middle;
                    else high = middle;
                }
                point = ray.GetPoint(high);
                return Mathf.Abs(point.x) < session.Terrain.HalfSize && Mathf.Abs(point.z) < session.Terrain.HalfSize;
            }
            return false;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged += Clear;
        }

        private void OnDisable()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= Clear;
        }

        private void Clear()
        {
            if (GameSession.Instance.Corrected) return;
            CancelPlacing();
            Companies.Replace(new int[0]);
            groups.Clear();
            BuildingId = -1;
            AimingAdvance = false;
            AimingPower = -1;
        }

        private void LateUpdate()
        {
            chosen.Clear();
            foreach (int id in Companies.Ids) chosen.Add(id);
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || GameSession.Instance == null || GameSession.Instance.Mode == GameMode.Title) return;
            foreach (int id in new List<int>(Companies.Ids))
            {
                if (GameSession.Instance.World.FindCompany(id) == null) Companies.Forget(id);
            }
            bool overInterface = PointerOverInterface();
            Vector2 pointer = mouse.position.ReadValue();
            Look(pointer, overInterface);
            if (Placing != null) UpdatePlacing(mouse, pointer, overInterface);
            else if (AimingPower >= 0) UpdateCalling(mouse, pointer, overInterface);
            else if (AimingAdvance) UpdateAiming(mouse, pointer, overInterface);
            else UpdateSelecting(mouse, pointer, overInterface);
            if (Keyboard.current != null && !KeyboardBusy) UseKeys(Keyboard.current);
        }

        /// <summary>Set while a text field or the menu has the keyboard.</summary>
        public bool KeyboardBusy { get; set; }

        private void Look(Vector2 pointer, bool overInterface)
        {
            Hovered = overInterface ? null : CompanyAt(pointer);
            HoveredBuilding = overInterface || Hovered != null ? null : TagAt(pointer);
            Intent = string.Empty;
            if (AimingPower >= 0)
            {
                Power power = Peoples.Of(GameSession.Instance.Region).Powers[AimingPower];
                Intent = $"{power.Name}: click a place. {power.Text}";
                return;
            }
            if (overInterface || Companies.Ids.Count == 0 || Placing != null) return;
            if (AimingAdvance) Intent = "Advance and fight";
            else if (Hovered != null && IsEnemy(Hovered.OwnerId)) Intent = $"Attack {Hovered.Definition.DisplayName.ToLowerInvariant()}";
            else if (HoveredBuilding != null && IsEnemy(HoveredBuilding.OwnerId)) Intent = "Storm this building";
            else if (Keyboard.current != null && Keyboard.current.ctrlKey.isPressed) Intent = "Advance and fight";
        }

        private static bool IsEnemy(int owner) => owner != GameSession.Player && GameSession.Instance.World.State.Diplomacy.AtWar(GameSession.Player, owner);

        private void UpdateCalling(Mouse mouse, Vector2 pointer, bool overInterface)
        {
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (mouse.rightButton.wasPressedThisFrame || escape || GameSession.Instance.World.PowerObstacle(GameSession.Player, AimingPower) != null)
            {
                AimingPower = -1;
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame || overInterface || !TryGetGround(pointer, out Vector3 point)) return;
            GameSession.Instance.Issue(new Command { Type = CommandType.CastPower, A = AimingPower, X = point.x, Z = point.z });
            AimingPower = -1;
        }

        private void UpdateAiming(Mouse mouse, Vector2 pointer, bool overInterface)
        {
            if (mouse.rightButton.wasPressedThisFrame || Companies.Ids.Count == 0) AimingAdvance = false;
            if (!mouse.leftButton.wasPressedThisFrame || overInterface) return;
            AimingAdvance = false;
            if (!TryGetGround(pointer, out Vector3 point)) return;
            Command(CommandType.AttackMove, 0, point.x, point.z);
            Effects.Instance?.Point(point, new Color(1, 0.35f, 0.2f), 2.2f);
        }

        private void UseKeys(Keyboard keyboard)
        {
            // Ctrl and a number keeps a group, the number alone calls it again.
            for (int i = 0; i < 9; i += 1)
            {
                if (!keyboard[Key.Digit1 + i].wasPressedThisFrame) continue;
                if (keyboard.ctrlKey.isPressed) groups[i] = new List<int>(Companies.Ids).ToArray();
                else if (groups.TryGetValue(i, out int[] group) && group.Length > 0)
                {
                    BuildingId = -1;
                    Companies.Replace(group);
                }
            }
            if (keyboard.fKey.wasPressedThisFrame) SelectArmy();
            if (GameSession.Instance.Match != null && keyboard.tKey.wasPressedThisFrame) AimPower(0);
            if (GameSession.Instance.Match != null && keyboard.yKey.wasPressedThisFrame) AimPower(1);
            if (Companies.Ids.Count == 0) return;
            if (keyboard.gKey.wasPressedThisFrame) AimAdvance();
            if (keyboard.hKey.wasPressedThisFrame) Command(CommandType.Hold);
            if (keyboard.xKey.wasPressedThisFrame) Command(CommandType.Stop);
        }

        /// <summary>All own companies on this land.</summary>
        public void SelectArmy()
        {
            var own = new List<int>();
            foreach (Company company in GameSession.Instance.World.CompaniesIn(GameSession.Instance.Land))
            {
                if (company.OwnerId == GameSession.Player) own.Add(company.Id);
            }
            BuildingId = -1;
            Companies.Replace(own);
        }

        private void UpdatePlacing(Mouse mouse, Vector2 pointer, bool overInterface)
        {
            Keyboard keyboard = Keyboard.current;
            if (mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                CancelPlacing();
                return;
            }
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) turned = !turned;
            GameSession session = GameSession.Instance;
            bool onMap = TryGetGround(pointer, out Vector3 point) && !overInterface;
            ghost.SetActive(onMap);
            if (!onMap) return;
            ghostPoint = new Vector3(Mathf.Round(point.x), 0, Mathf.Round(point.z));
            ghost.transform.SetPositionAndRotation(session.OnGround(ghostPoint.x, ghostPoint.z), Quaternion.Euler(0, BuildingViews.YawOf(turned), 0));
            PlacementState = session.World.CanPlace(GameSession.Player, session.Catalog.Get(Placing), ghostPoint.x, ghostPoint.z, turned);
            ghostColor.SetColor("_BaseColor", PlacementState == PlacementResult.Allowed ? new Color(0.35f, 0.9f, 0.45f, 0.55f) : new Color(0.95f, 0.25f, 0.18f, 0.55f));
            foreach (Renderer item in ghost.GetComponentsInChildren<Renderer>()) item.SetPropertyBlock(ghostColor);
            if (!mouse.leftButton.wasPressedThisFrame || PlacementState != PlacementResult.Allowed) return;
            string id = Placing;
            AudioDirector.Play(Sound.Place);
            session.Issue(new Command { Type = CommandType.Place, Text = id, X = ghostPoint.x, Z = ghostPoint.z, A = turned ? 1 : 0 });
            // Shift keeps placing the same building.
            if (keyboard == null || !keyboard.shiftKey.isPressed) CancelPlacing();
        }

        private void UpdateSelecting(Mouse mouse, Vector2 pointer, bool overInterface)
        {
            if (mouse.leftButton.wasPressedThisFrame && !overInterface)
            {
                pressed = pointer;
                dragging = true;
            }
            Box = dragging && (pointer - pressed).magnitude > 8
                ? Rect.MinMaxRect(Mathf.Min(pressed.x, pointer.x), Mathf.Min(pressed.y, pointer.y), Mathf.Max(pressed.x, pointer.x), Mathf.Max(pressed.y, pointer.y))
                : (Rect?)null;
            if (dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                bool add = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                if (Box.HasValue) SelectBox(Box.Value, add);
                else SelectAt(pointer, add);
                dragging = false;
                Box = null;
            }
            if (mouse.rightButton.wasPressedThisFrame && !overInterface) Order(pointer);
        }

        private void SelectBox(Rect box, bool add)
        {
            var found = new List<int>(add ? Companies.Ids : new int[0]);
            foreach (Company company in GameSession.Instance.World.CompaniesIn(GameSession.Instance.Land))
            {
                if (company.OwnerId != GameSession.Player) continue;
                Vector3 screen = Camera.main.WorldToScreenPoint(GameSession.Instance.OnGround(company.Position.X, company.Position.Z) + Vector3.up);
                if (screen.z > 0 && box.Contains(new Vector2(screen.x, screen.y))) found.Add(company.Id);
            }
            BuildingId = -1;
            Companies.Replace(found);
        }

        private void SelectAt(Vector2 pointer, bool add)
        {
            Company company = CompanyAt(pointer);
            if (company != null && company.OwnerId == GameSession.Player)
            {
                BuildingId = -1;
                bool twice = company.Id == lastCompany && Time.unscaledTime - lastClick < 0.35f;
                lastClick = Time.unscaledTime;
                lastCompany = company.Id;
                if (twice) SelectKind(company.Definition);
                else if (add) Companies.Toggle(company.Id);
                else Companies.Replace(new[] { company.Id });
                return;
            }
            Companies.Replace(new int[0]);
            BuildingId = TagAt(pointer)?.Id ?? -1;
        }

        // A double click takes every company of the kind that is in the picture.
        private void SelectKind(UnitDefinition kind)
        {
            var found = new List<int>();
            foreach (Company company in GameSession.Instance.World.CompaniesIn(GameSession.Instance.Land))
            {
                if (company.OwnerId != GameSession.Player || company.Definition != kind) continue;
                Vector3 screen = Camera.main.WorldToViewportPoint(GameSession.Instance.OnGround(company.Position.X, company.Position.Z));
                if (screen.z > 0 && screen.x > 0 && screen.x < 1 && screen.y > 0 && screen.y < 1) found.Add(company.Id);
            }
            Companies.Replace(found);
        }

        private void Order(Vector2 pointer)
        {
            List<Company> group = SelectedCompanies();
            if (group.Count == 0) return;
            Company target = CompanyAt(pointer);
            if (target != null && IsEnemy(target.OwnerId))
            {
                Command(CommandType.Attack, target.Id);
                Effects.Instance?.Point(GameSession.Instance.OnGround(target.Position.X, target.Position.Z), new Color(1, 0.25f, 0.15f), 3.4f);
                return;
            }
            BuildingTag building = TagAt(pointer);
            if (building != null && IsEnemy(building.OwnerId))
            {
                Command(CommandType.Siege, building.Id);
                Effects.Instance?.Point(building.transform.position, new Color(1, 0.25f, 0.15f), 8);
                return;
            }
            bool attackMove = Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
            if (!TryGetGround(pointer, out Vector3 point)) return;
            Command(attackMove ? CommandType.AttackMove : CommandType.Move, 0, point.x, point.z);
            Effects.Instance?.Point(point, attackMove ? new Color(1, 0.35f, 0.2f) : new Color(0.45f, 1, 0.5f), 2);
        }

        /// <summary>Company whose centre is closest to the pointer, within reach of a finger.</summary>
        private static Company CompanyAt(Vector2 pointer)
        {
            Company best = null;
            float nearest = 46;
            foreach (Company company in GameSession.Instance.World.CompaniesIn(GameSession.Instance.Land))
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(GameSession.Instance.OnGround(company.Position.X, company.Position.Z) + Vector3.up);
                float distance = (new Vector2(screen.x, screen.y) - pointer).magnitude;
                if (screen.z <= 0 || distance >= nearest) continue;
                nearest = distance;
                best = company;
            }
            return best;
        }

        private static BuildingTag TagAt(Vector2 pointer)
        {
            Ray ray = Camera.main.ScreenPointToRay(pointer);
            return Physics.Raycast(ray, out RaycastHit hit, 900) ? hit.collider.GetComponentInParent<BuildingTag>() : null;
        }
    }
}
