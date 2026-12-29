using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Game;
using Kingdoms.Military;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>Bars and names above companies, buildings and banners.</summary>
    internal sealed class FieldLabels
    {
        private readonly VisualElement layer;
        private readonly Dictionary<int, CompanyLabel> companies = new Dictionary<int, CompanyLabel>();
        private readonly Dictionary<int, BuildingLabel> buildings = new Dictionary<int, BuildingLabel>();
        private readonly List<Label> banners = new List<Label>();
        private readonly HashSet<int> used = new HashSet<int>();
        private readonly List<int> gone = new List<int>();

        private sealed class CompanyLabel
        {
            public VisualElement Root;
            public VisualElement Health;
            public VisualElement Morale;
            public Label Count;
            public int Shown = -1;
            public bool Routing;
        }

        private sealed class BuildingLabel
        {
            public VisualElement Root;
            public VisualElement Fill;
        }

        public FieldLabels()
        {
            layer = Ui.Box("root");
            layer.pickingMode = PickingMode.Ignore;
        }

        public VisualElement Element => layer;

        public void Update(IPanel panel)
        {
            GameSession session = GameSession.Instance;
            Camera view = Camera.main;
            if (panel == null || view == null || session.Mode == GameMode.Title)
            {
                Clear();
                return;
            }
            Companies(session, view, panel);
            Buildings(session, view, panel);
            Banners(session, view, panel);
        }

        public void Clear()
        {
            layer.Clear();
            companies.Clear();
            buildings.Clear();
            banners.Clear();
        }

        private static bool TryPlace(VisualElement element, Vector3 world, Camera view, IPanel panel)
        {
            Vector3 screen = view.WorldToViewportPoint(world);
            bool visible = screen.z > 0 && screen.x > -0.05f && screen.x < 1.05f && screen.y > -0.05f && screen.y < 1.02f;
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return false;
            Vector2 spot = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, view);
            element.style.translate = new Translate(spot.x, spot.y);
            return true;
        }

        private void Companies(GameSession session, Camera view, IPanel panel)
        {
            used.Clear();
            foreach (Company company in session.World.CompaniesIn(session.Land))
            {
                if (CompanyViews.Instance == null || !CompanyViews.Instance.TryCentre(company.Id, out Vector3 centre)) continue;
                used.Add(company.Id);
                if (!companies.TryGetValue(company.Id, out CompanyLabel label))
                {
                    label = new CompanyLabel { Count = Ui.Text(string.Empty, "tag-count"), Health = Ui.Box("tag-health"), Morale = Ui.Box("tag-morale") };
                    VisualElement seal = Ui.Box("tag-seal", Ui.Text(Letter(company.Definition), "tag-letter"));
                    seal.style.backgroundColor = Heraldry.Of(company.OwnerId);
                    label.Root = Ui.Box("tag", seal, Ui.Box("tag-bars", Ui.Box("tag-track", label.Health), Ui.Box("tag-track thin", label.Morale)), label.Count);
                    label.Root.pickingMode = PickingMode.Ignore;
                    foreach (VisualElement child in label.Root.Query().ToList()) child.pickingMode = PickingMode.Ignore;
                    companies.Add(company.Id, label);
                    layer.Add(label.Root);
                }
                if (!TryPlace(label.Root, centre + Vector3.up * (company.Definition.Mounted ? 4.1f : 3.3f), view, panel)) continue;
                UnitDefinition unit = company.Definition;
                float health = Mathf.Clamp01((float)((company.Soldiers * unit.Health - company.Wounds) / (unit.Soldiers * unit.Health)));
                label.Health.style.width = Length.Percent(health * 100);
                label.Health.style.backgroundColor = Color.Lerp(new Color(0.85f, 0.2f, 0.12f), new Color(0.36f, 0.78f, 0.3f), health);
                label.Morale.style.width = Length.Percent(Mathf.Clamp01((float)company.Morale / 100) * 100);
                label.Root.EnableInClassList("chosen", company.OwnerId == GameSession.Player && Selection.Instance.IsSelected(company.Id));
                if (label.Shown == company.Soldiers && label.Routing == company.Routing) continue;
                label.Shown = company.Soldiers;
                label.Routing = company.Routing;
                label.Count.text = company.Routing ? "flees" : company.Soldiers.ToString();
                label.Count.EnableInClassList("bad", company.Routing);
            }
            Sweep(companies, l => l.Root);
        }

        public static string Letter(UnitDefinition unit)
        {
            switch (unit.Id)
            {
                case "infantry": return "S";
                case "heavy_infantry": return "H";
                case "spearmen": return "P";
                case "archers": return "A";
                case "cavalry": return "C";
                case "ram": return "R";
                case "catapult": return "K";
                default: return "E";
            }
        }

        private void Buildings(GameSession session, Camera view, IPanel panel)
        {
            used.Clear();
            BuildingTag hovered = Selection.Instance.HoveredBuilding;
            foreach (Realm realm in session.World.State.Realms)
            {
                if (realm.Land != session.Land) continue;
                foreach (Building building in realm.Kingdom.Buildings)
                {
                    bool hurt = building.Health < building.Definition.MaxHealth;
                    if (!hurt && (hovered == null || hovered.Id != building.Id) && building.Id != Selection.Instance.BuildingId) continue;
                    used.Add(building.Id);
                    if (!buildings.TryGetValue(building.Id, out BuildingLabel label))
                    {
                        label = new BuildingLabel { Fill = Ui.Box("tag-health") };
                        label.Fill.style.backgroundColor = Heraldry.Of(realm.Id);
                        label.Root = Ui.Box("place", Ui.Text(session.Match != null ? $"{building.Definition.DisplayName}, {realm.Name}" : building.Definition.DisplayName, "place-name"), Ui.Box("tag-track", label.Fill));
                        label.Root.pickingMode = PickingMode.Ignore;
                        foreach (VisualElement child in label.Root.Query().ToList()) child.pickingMode = PickingMode.Ignore;
                        buildings.Add(building.Id, label);
                        layer.Add(label.Root);
                    }
                    float height = building.Definition.Id == AurenholdBuildings.Stronghold ? 17 : 8;
                    if (TryPlace(label.Root, session.OnGround(building.X, building.Z) + Vector3.up * height, view, panel)) label.Fill.style.width = Length.Percent(100f * building.Health / building.Definition.MaxHealth);
                }
            }
            Sweep(buildings, l => l.Root);
        }

        private void Banners(GameSession session, Camera view, IPanel panel)
        {
            if (session.Match == null) return;
            for (int i = 0; i < session.Match.Banners.Count; i += 1)
            {
                Banner banner = session.Match.Banners[i];
                if (banners.Count <= i)
                {
                    Label label = Ui.Text(string.Empty, "banner-name");
                    label.pickingMode = PickingMode.Ignore;
                    banners.Add(label);
                    layer.Add(label);
                }
                string gift = banner.Kind == BannerKind.Gold ? "gold" : banner.Kind == BannerKind.Iron ? "iron and tools" : "tolls";
                Realm owner = session.World.State.Find(banner.OwnerId);
                string state = banner.ClaimantId >= 0 ? $"{session.World.State.Find(banner.ClaimantId).Name} takes it, {banner.Progress}/{Banner.HoursToTake}" : owner == null ? $"free, gives {gift}" : owner.Name;
                string text = $"{banner.Name}\n{state}";
                if (banners[i].text != text) banners[i].text = text;
                banners[i].style.color = Color.Lerp(Heraldry.Of(banner.OwnerId), Color.white, 0.45f);
                TryPlace(banners[i], session.OnGround(banner.Place.X, banner.Place.Z) + Vector3.up * 11.5f, view, panel);
            }
        }

        private void Sweep<T>(Dictionary<int, T> labels, System.Func<T, VisualElement> root)
        {
            gone.Clear();
            foreach (int id in labels.Keys)
            {
                if (!used.Contains(id)) gone.Add(id);
            }
            foreach (int id in gone)
            {
                root(labels[id]).RemoveFromHierarchy();
                labels.Remove(id);
            }
        }
    }

    /// <summary>The small map: land, towns, companies, banners and the view. A click moves there.</summary>
    internal sealed class SmallMap
    {
        private readonly VisualElement picture;
        private readonly VisualElement marks;
        private readonly StrategyCamera view;
        private ITerrain painted;
        private float next;

        public SmallMap(StrategyCamera view)
        {
            this.view = view;
            marks = Ui.Box("minimap-marks");
            marks.pickingMode = PickingMode.Ignore;
            marks.generateVisualContent += Draw;
            picture = Ui.Box("minimap-picture", marks);
            Element = Ui.Box("panel minimap", picture);
            picture.RegisterCallback<PointerDownEvent>(e =>
            {
                picture.CapturePointer(e.pointerId);
                Use(e.localPosition, e.button);
            });
            picture.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (picture.HasPointerCapture(e.pointerId) && (e.pressedButtons & 1) != 0) Use(e.localPosition, 0);
            });
            picture.RegisterCallback<PointerUpEvent>(e => picture.ReleasePointer(e.pointerId));
        }

        public VisualElement Element { get; }

        public void Update()
        {
            ITerrain terrain = GameSession.Instance.Terrain;
            if (painted != terrain)
            {
                painted = terrain;
                picture.style.backgroundImage = MapPainter.Paint(terrain, 200);
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.12f;
            marks.MarkDirtyRepaint();
        }

        private void Use(Vector2 local, int button)
        {
            Rect area = picture.contentRect;
            Vector2 world = MapPainter.ToWorld(GameSession.Instance.Terrain, new Vector2(local.x / area.width, local.y / area.height));
            if (button == 1) Selection.Instance.Command(Multiplayer.CommandType.AttackMove, 0, world.x, world.y);
            else view.Rig.JumpTo(world.x, world.y, view.Rig.YawDegrees, view.Rig.Distance);
        }

        private void Draw(MeshGenerationContext context)
        {
            GameSession session = GameSession.Instance;
            if (session == null || session.World == null) return;
            Rect area = context.visualElement.contentRect;
            Painter2D painter = context.painter2D;
            Vector2 At(double x, double z)
            {
                Vector2 p = MapPainter.ToMap(session.Terrain, x, z);
                return new Vector2(p.x * area.width, p.y * area.height);
            }

            void Dot(Vector2 centre, float size, Color color, bool frame = false)
            {
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(centre + new Vector2(-size, -size));
                painter.LineTo(centre + new Vector2(size, -size));
                painter.LineTo(centre + new Vector2(size, size));
                painter.LineTo(centre + new Vector2(-size, size));
                painter.ClosePath();
                painter.Fill();
                if (!frame) return;
                painter.strokeColor = new Color(0.05f, 0.04f, 0.03f, 0.9f);
                painter.lineWidth = 1;
                painter.Stroke();
            }

            foreach (Realm realm in session.World.State.Realms)
            {
                if (realm.Land != session.Land) continue;
                Color color = Heraldry.Of(realm.Id);
                foreach (Building building in realm.Kingdom.Buildings)
                {
                    bool seat = building.Definition.Id == AurenholdBuildings.Stronghold;
                    Dot(At(building.X, building.Z), seat ? 6 : 2.2f, seat ? color : Color.Lerp(color, Color.black, 0.25f), seat);
                }
            }
            if (session.Match != null)
            {
                foreach (Banner banner in session.Match.Banners)
                {
                    Vector2 centre = At(banner.Place.X, banner.Place.Z);
                    painter.fillColor = Heraldry.Of(banner.OwnerId);
                    painter.strokeColor = new Color(0.05f, 0.04f, 0.03f, 0.95f);
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.MoveTo(centre + new Vector2(0, -7));
                    painter.LineTo(centre + new Vector2(6, 0));
                    painter.LineTo(centre + new Vector2(0, 7));
                    painter.LineTo(centre + new Vector2(-6, 0));
                    painter.ClosePath();
                    painter.Fill();
                    painter.Stroke();
                }
            }
            foreach (Company company in session.World.CompaniesIn(session.Land))
            {
                bool own = company.OwnerId == GameSession.Player && Selection.Instance != null && Selection.Instance.IsSelected(company.Id);
                Dot(At(company.Position.X, company.Position.Z), 2.8f, own ? Color.white : Color.Lerp(Heraldry.Of(company.OwnerId), Color.white, 0.25f), true);
            }
            Frame(painter, session, At);
        }

        // The ground the camera sees.
        private static void Frame(Painter2D painter, GameSession session, System.Func<double, double, Vector2> at)
        {
            Camera eye = Camera.main;
            if (eye == null) return;
            painter.strokeColor = new Color(1, 0.96f, 0.82f, 0.9f);
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.93f), new Vector2(0, 0.93f) };
            for (int i = 0; i < 4; i += 1)
            {
                Ray ray = eye.ViewportPointToRay(corners[i]);
                float t = ray.direction.y < -0.02f ? Mathf.Min(420, ray.origin.y / -ray.direction.y) : 420;
                Vector3 p = ray.GetPoint(t);
                if (i == 0) painter.MoveTo(at(p.x, p.z));
                else painter.LineTo(at(p.x, p.z));
            }
            painter.ClosePath();
            painter.Stroke();
        }
    }
}
