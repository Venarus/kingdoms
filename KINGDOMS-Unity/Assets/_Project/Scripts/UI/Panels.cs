using System;
using System.Collections.Generic;
using System.Linq;
using Kingdoms.AI;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Economy;
using Kingdoms.Game;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.Population;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>
    /// Content of the side panels and of the selection panel. A signature tells when the numbers a panel
    /// shows have changed; only then it is built again, so buttons do not vanish under the pointer.
    /// </summary>
    internal sealed class Panels
    {
        public static readonly string[] Names = { "Build", "Kingdom", "Army", "Court", "Envoys", "Trade", "World" };

        private readonly Hud hud;
        private int chosenRealm = -1;
        private string notice = string.Empty;

        public Panels(Hud hud)
        {
            this.hud = hud;
        }

        private static GameSession Session => GameSession.Instance;

        private static string Regional(string assetId) => Session.Library.Regional(assetId, Session.Region);

        private static KingdomState Kingdom => GameSession.Instance.Kingdom;

        private static WorldState World => GameSession.Instance.World.State;

        public string Signature(string panel)
        {
            if (chosenRealm < 0 || chosenRealm == GameSession.Player) chosenRealm = GameSession.Player == 0 ? 1 : 0;
            string stock = string.Join(",", Enumerable.Range(0, ResourceStock.TypeCount).Select(i => Kingdom.Stored((ResourceType)i)));
            string common = $"{notice}|{Kingdom.Day}|{Kingdom.Citizens.Count}|{Kingdom.Buildings.Count}|{Kingdom.TaxRate}|{Kingdom.BuilderQuota}|{World.Army.Count}";
            string treaties = $"{World.Diplomacy.Treaties.Count}|{World.Diplomacy.Proposals.Count}|{string.Join(",", World.Diplomacy.Relations.Select(r => r.AtWar ? 1 : 0))}|{chosenRealm}";
            switch (panel)
            {
                case "Build":
                case "Trade": return $"{common}|{stock}|{Kingdom.Gold}|{Kingdom.TradeCapacity}";
                case "Army": return $"{common}|{stock}|{Kingdom.Gold}|{string.Join(",", World.Army.Select(e => $"{e.Company.Soldiers}:{e.TravelHours}:{e.Region}"))}";
                case "Court": return $"{common}|{Session.Realm.Dynasty.RulerId}|{string.Join(",", Session.Realm.Dynasty.Council)}|{Session.Realm.Dynasty.Law}";
                default: return $"{common}|{treaties}";
            }
        }

        public void Fill(string panel, VisualElement into)
        {
            into.Add(Ui.Text(panel == "Envoys" ? "Diplomacy" : panel, "title"));
            if (notice.Length > 0) into.Add(Ui.Text(notice, "text bad"));
            switch (panel)
            {
                case "Build": Build(into); break;
                case "Kingdom": Rule(into); break;
                case "Army": Army(into); break;
                case "Court": Court(into); break;
                case "Envoys": Envoys(into); break;
                case "Trade": Trade(into); break;
                case "World": WorldMap(into); break;
                default: throw new ArgumentOutOfRangeException(nameof(panel));
            }
        }

        public static string Explain(PlacementResult result)
        {
            switch (result)
            {
                case PlacementResult.OutsideMap: return "This is beyond the border.";
                case PlacementResult.InWater: return "The ground is under water.";
                case PlacementResult.TooSteep: return "The slope is too steep.";
                case PlacementResult.Blocked: return "Something already stands here.";
                case PlacementResult.TooExpensive: return "Materials are missing.";
                case PlacementResult.OutsideTerritory: return "Too far from your town, or too close to an enemy stronghold.";
                default: return string.Empty;
            }
        }

        // ---- build ---------------------------------------------------------------

        private void Build(VisualElement into)
        {
            foreach (BuildingDefinition definition in Session.Catalog.All)
            {
                if (!definition.Buildable) continue;
                bool affordable = definition.Cost.All(c => Kingdom.Stored(c.Type) >= c.Amount);
                VisualElement card = Ui.Box(
                    affordable ? "card" : "card off",
                    Ui.Icon(Regional(definition.AssetId), "card-icon"),
                    Ui.Box("grow", Ui.Text(definition.DisplayName, "card-name"), Ui.Text(Purpose(definition), "muted"), Ui.Cost(definition.Cost)));
                string id = definition.Id;
                if (affordable) card.RegisterCallback<ClickEvent>(_ => Selection.Instance.BeginPlacing(id));
                into.Add(card);
            }
        }

        private static string Purpose(BuildingDefinition definition)
        {
            if (definition.Housing > 0) return $"Home for {definition.Housing} people";
            if (definition.Storage > 0) return $"Stores {definition.Storage} goods, work for {definition.Jobs} carriers";
            if (definition.Recipe != null)
            {
                string outputs = string.Join(", ", definition.Recipe.Outputs.Select(o => Name(o.Type)));
                return definition.Recipe.Inputs.Length == 0
                    ? $"{outputs}, {definition.Jobs} workers"
                    : $"{string.Join(" and ", definition.Recipe.Inputs.Select(i => Name(i.Type)))} to {outputs.ToLowerInvariant()}, {definition.Jobs} workers";
            }
            if (definition.GoldPerDay > 0) return $"{definition.GoldPerDay} gold a day and more merchants";
            return definition.Id == "barracks" ? "Trains companies of soldiers" : "Shoots at enemies in reach";
        }

        private static string Name(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.IronOre: return "Iron ore";
                case ResourceType.IronIngot: return "Iron ingots";
                case ResourceType.AetherCrystal: return "Aether crystals";
                default: return type.ToString();
            }
        }

        // ---- kingdom ---------------------------------------------------------------

        private void Rule(VisualElement into)
        {
            KingdomState kingdom = Kingdom;
            into.Add(Ui.Text("Taxes", "section"));
            into.Add(Stepper($"{kingdom.TaxRate} gold a day from everyone", kingdom.TaxRate > 0, kingdom.TaxRate < PopulationSystem.MaxTaxRate, step => Issue(CommandType.TaxRate, kingdom.TaxRate + step)));
            into.Add(Ui.Text("Higher taxes cost happiness and loyalty.", "text muted"));
            into.Add(Ui.Text("Work", "section"));
            into.Add(Stepper($"{kingdom.BuilderQuota} people kept free for building", kingdom.BuilderQuota > 0, kingdom.BuilderQuota < 20, step => Issue(CommandType.BuilderQuota, kingdom.BuilderQuota + step)));
            foreach (IGrouping<Occupation, Citizen> group in kingdom.Citizens.GroupBy(c => c.Occupation).OrderByDescending(g => g.Count()))
            {
                into.Add(Ui.Box("between", Ui.Text(group.Key == Occupation.None ? "Builders and idle" : group.Key + "s", ""), Ui.Text(group.Count().ToString(), "")));
            }
            into.Add(Ui.Text("Food", "section"));
            int bread = kingdom.Stored(ResourceType.Bread);
            int days = kingdom.Citizens.Count == 0 ? 0 : bread / kingdom.Citizens.Count;
            into.Add(Ui.Text($"Bread for {days} days", days < 3 ? "text bad" : "text"));
            into.Add(Ui.Text($"{kingdom.Citizens.Count(c => c.Hunger > 0)} people are hungry, {kingdom.Citizens.Count(c => c.HomeId == Citizen.None)} have no home.", "text"));
        }

        private VisualElement Stepper(string text, bool less, bool more, Action<int> change)
        {
            return Ui.Box("between", Ui.Text(text, "text grow"), Ui.Button("-", () => Do(() => change(-1)), "", less), Ui.Button("+", () => Do(() => change(1)), "", more));
        }

        // ---- army ----------------------------------------------------------------

        private void Army(VisualElement into)
        {
            People folk = Peoples.Of(Session.Region);
            into.Add(Ui.Text(folk.TraitName, "section"));
            into.Add(Ui.Text(folk.TraitText, "text"));
            into.Add(Ui.Text("Recruit", "section"));
            foreach (UnitDefinition unit in new[] { AurenholdUnits.Get(folk.EliteId) }.Concat(AurenholdUnits.All))
            {
                RecruitResult state = Session.World.CanRecruit(GameSession.Player, unit);
                VisualElement card = Ui.Box(
                    (state == RecruitResult.Recruited ? "card" : "card off") + (unit.Elite ? " elite" : ""),
                    Ui.Icon(Regional(unit.AssetId), "card-icon"),
                    Ui.Box("grow", Ui.Text($"{unit.DisplayName}, {unit.Soldiers} men", "card-name"), Ui.Text(unit.Role, "role"), Ui.Cost(unit.Cost, unit.Gold), state == RecruitResult.Recruited ? null : Ui.Text(Explain(state), "muted")));
                string id = unit.Id;
                if (state == RecruitResult.Recruited)
                {
                    card.RegisterCallback<ClickEvent>(_ => Do(() => Session.Issue(new Command { Type = CommandType.Recruit, Text = id })));
                }
                into.Add(card);
            }
            into.Add(Ui.Text("Companies", "section"));
            List<ArmyEntry> own = World.Army.FindAll(e => e.Company.OwnerId == GameSession.Player);
            if (own.Count == 0) into.Add(Ui.Text("No soldiers are under arms.", "text muted"));
            foreach (ArmyEntry entry in own)
            {
                Company company = entry.Company;
                string where = entry.TravelHours > 0 ? $"on the way to {entry.Region}, {entry.TravelHours} h" : entry.Region == Session.Land ? OrderName(company).ToLowerInvariant() : $"in {entry.Region}";
                into.Add(Ui.Box(
                    "between",
                    Ui.Text($"{company.Definition.DisplayName} {company.Soldiers}/{company.Definition.Soldiers}, {where}", "text grow"),
                    Ui.Button("Select", () => Selection.Instance.Companies.Replace(new[] { company.Id }), "", entry.Region == Session.Land && entry.TravelHours == 0)));
            }
        }

        private static string Explain(RecruitResult result)
        {
            switch (result)
            {
                case RecruitResult.NoBarracks: return "Needs barracks";
                case RecruitResult.TooMany: return "Three elite companies are in the field";
                case RecruitResult.TooFewPeople: return "Not enough people";
                case RecruitResult.TooExpensive: return "Gold or tools are missing";
                default: return string.Empty;
            }
        }

        // ---- court ---------------------------------------------------------------

        private void Court(VisualElement into)
        {
            DynastyState court = Session.Realm.Dynasty;
            int day = Kingdom.Day;
            Person ruler = court.Ruler;
            if (ruler != null)
            {
                into.Add(Ui.Text($"{ruler.Name} of House {court.House(court.RoyalHouseId).Name}", "section"));
                into.Add(Ui.Text($"Age {ruler.AgeAt(day)}, {ruler.Trait.ToString().ToLowerInvariant()}. {Skills(ruler)}", "text"));
                Person spouse = court.Find(ruler.SpouseId);
                if (spouse != null) into.Add(Ui.Text($"Married to {spouse.Name} of House {court.House(spouse.HouseId).Name}", "text muted"));
                Person regent = court.Find(court.RegentId);
                if (regent != null) into.Add(Ui.Text($"{regent.Name} rules as regent.", "text bad"));
            }
            into.Add(Ui.Text($"Legitimacy {court.Legitimacy}", "text"));
            into.Add(Ui.Bar(court.Legitimacy / 100f));
            into.Add(Ui.Text("Succession", "section"));
            into.Add(Ui.Box(
                "row",
                Ui.Button("Eldest child", () => Do(() => Issue(CommandType.SetLaw, (int)SuccessionLaw.EldestChild)), court.Law == SuccessionLaw.EldestChild ? "on" : ""),
                Ui.Button("Ablest of the house", () => Do(() => Issue(CommandType.SetLaw, (int)SuccessionLaw.Elective)), court.Law == SuccessionLaw.Elective ? "on" : "")));
            List<Person> heirs = DynastySystem.Heirs(court, day);
            if (heirs.Count == 0) into.Add(Ui.Text("There is no heir. The strongest noble house would take the crown.", "text bad"));
            for (int i = 0; i < Mathf.Min(heirs.Count, 5); i += 1) into.Add(Ui.Text($"{i + 1}. {heirs[i].Name}, age {heirs[i].AgeAt(day)}. {Skills(heirs[i])}", "text"));
            into.Add(Ui.Text("Royal council", "section"));
            foreach (Seat seat in Enum.GetValues(typeof(Seat)))
            {
                Person holder = court.Find(court.Council[(int)seat]);
                into.Add(Ui.Box(
                    "between",
                    Ui.Text($"{seat}: {(holder == null ? "vacant" : $"{holder.Name}, House {court.House(holder.HouseId).Name}, skill {DynastySystem.Skill(court, seat)}")}", "text grow"),
                    Ui.Button("Replace", () => Do(() => Replace(court, seat, day)))));
            }
            into.Add(Ui.Text("Noble houses", "section"));
            foreach (NobleHouse house in court.Houses.Where(h => h.Id != court.RoyalHouseId))
            {
                into.Add(Ui.Text($"House {house.Name}: power {house.Power}, loyalty {house.Loyalty}", house.Loyalty < 35 ? "text bad" : "text"));
                into.Add(Ui.Bar(house.Loyalty / 100f));
            }
        }

        private static string Skills(Person person)
        {
            return $"Rule {person.Rule}, war {person.War}, speech {person.Speech}, trade {person.Trade}";
        }

        /// <summary>Gives the seat to the next suitable adult.</summary>
        private static void Replace(DynastyState court, Seat seat, int day)
        {
            List<Person> suitable = court.People.FindAll(p => p.Alive && p.Id != court.RulerId && p.AgeAt(day) >= DynastySystem.Adult && Array.IndexOf(court.Council, p.Id) < 0);
            if (suitable.Count == 0) return;
            int Skill(Person p) => seat == Seat.Marshal ? p.War : seat == Seat.Chancellor ? p.Speech : seat == Seat.Treasurer ? p.Trade : p.Rule;
            Issue(CommandType.Appoint, (int)seat, suitable.OrderByDescending(Skill).ThenBy(p => p.Id).First().Id);
        }

        // ---- diplomacy ---------------------------------------------------------------

        private void Envoys(VisualElement into)
        {
            DiplomacyState diplomacy = World.Diplomacy;
            List<Proposal> offers = diplomacy.Proposals.FindAll(p => p.ToId == GameSession.Player);
            if (offers.Count > 0) into.Add(Ui.Text("Offers", "section"));
            foreach (Proposal offer in offers)
            {
                string price = offer.Type == TreatyType.Tribute ? $" of {offer.GoldPerDay} gold a day, paid by you" : string.Empty;
                into.Add(Ui.Text($"{World.Find(offer.FromId).Name}: {KingdomAi.Describe(offer.Type)}{price}", "text"));
                into.Add(Ui.Box(
                    "row",
                    Ui.Button("Accept", () => Do(() => Issue(CommandType.Accept, offer.Id))),
                    Ui.Button("Refuse", () => Do(() => Issue(CommandType.Refuse, offer.Id)))));
            }
            into.Add(Ui.Text("Kingdoms", "section"));
            VisualElement choice = Ui.Box("wrap");
            foreach (Realm realm in World.Realms.Where(r => r.Id != GameSession.Player))
            {
                int id = realm.Id;
                choice.Add(Ui.Button(realm.Name, () => Do(() => chosenRealm = id), id == chosenRealm ? "on" : ""));
            }
            into.Add(choice);
            Realm other = World.Find(chosenRealm);
            Describe(into, diplomacy, other);
        }

        private void Describe(VisualElement into, DiplomacyState diplomacy, Realm other)
        {
            Person ruler = other.Dynasty.Ruler;
            into.Add(Ui.Text(ruler == null ? other.Name : $"{ruler.Name} rules {other.Name}", "section"));
            bool war = diplomacy.AtWar(GameSession.Player, other.Id);
            into.Add(Ui.Text(war ? "You are at war." : $"They think {Opinion(diplomacy.Opinion(other.Id, GameSession.Player))} of you.", war ? "text bad" : "text"));
            double own = World.Strength(GameSession.Player) + 1;
            double foreign = World.Strength(other.Id) + 1;
            into.Add(Ui.Text(foreign > own * 1.5 ? "Their army is much stronger than yours." : foreign * 1.5 < own ? "Your army is much stronger than theirs." : "The armies are of similar strength.", "text"));
            foreach (Treaty treaty in diplomacy.Treaties.FindAll(t => t.Binds(GameSession.Player, other.Id)))
            {
                string detail = treaty.Type == TreatyType.Tribute ? $", {(treaty.FromId == GameSession.Player ? "you pay" : "you receive")} {treaty.GoldPerDay} gold a day" : string.Empty;
                into.Add(Ui.Box("between", Ui.Text($"{Capital(KingdomAi.Describe(treaty.Type))}{detail}", "text grow"), Ui.Button("End", () => Do(() => Issue(CommandType.BreakTreaty, (int)treaty.Type, other.Id)))));
            }
            into.Add(Ui.Text("Send an envoy", "section"));
            VisualElement buttons = Ui.Box("wrap");
            foreach (TreatyType type in Enum.GetValues(typeof(TreatyType)))
            {
                bool possible = DiplomacySystem.Obstacle(diplomacy, type, GameSession.Player, other.Id) == null
                    && !diplomacy.Proposals.Exists(p => p.Type == type && p.FromId == GameSession.Player && p.ToId == other.Id);
                if (type == TreatyType.Peace && !war) continue;
                TreatyType wish = type;
                buttons.Add(Ui.Button(type == TreatyType.Tribute ? "Demand tribute" : Capital(KingdomAi.Describe(type)), () => Do(() => Issue(CommandType.Propose, (int)wish, other.Id)), "", possible));
            }
            into.Add(buttons);
            into.Add(Ui.Text("Envoys return with the answer at midnight.", "text muted"));
            if (!war) into.Add(Ui.Button($"Declare war on {other.Name}", () => Do(() => Issue(CommandType.DeclareWar, other.Id))));
        }

        private static string Opinion(int value)
        {
            if (value > 40) return "very highly";
            if (value > 12) return "well";
            if (value >= -12) return "neither well nor badly";
            return value > -40 ? "badly" : "with hatred";
        }

        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        // ---- trade ---------------------------------------------------------------

        private void Trade(VisualElement into)
        {
            into.Add(Ui.Text(Kingdom.TradeCapacity > 0
                ? $"Foreign merchants can carry {Kingdom.TradeCapacity} more goods today."
                : "No merchants are here. Every trade agreement brings a caravan each morning.", "text"));
            foreach (ResourceType type in new[] { ResourceType.Bread, ResourceType.Wheat, ResourceType.Flour, ResourceType.Wood, ResourceType.Stone, ResourceType.IronOre, ResourceType.IronIngot, ResourceType.Tools })
            {
                ResourceType item = type;
                bool open = Kingdom.TradeCapacity > 0;
                into.Add(Ui.Box(
                    "card",
                    Ui.Icon("SM_RES_" + type, "goods-icon"),
                    Ui.Text($"{Name(type)}: {Kingdom.Stored(type)}", "grow"),
                    Ui.Button($"Buy 5 ({MarketSystem.BuyPrice(type) * 5})", () => Do(() => Issue(CommandType.Buy, (int)item, 5)), "", open && Kingdom.Gold >= MarketSystem.BuyPrice(type)),
                    Ui.Button($"Sell 5 ({MarketSystem.SellPrice(type) * 5})", () => Do(() => Issue(CommandType.Sell, (int)item, 5)), "", open && Kingdom.Stored(type) > 0)));
            }
        }

        // ---- world map -------------------------------------------------------------

        private static readonly Dictionary<RegionId, Vector2> Places = new Dictionary<RegionId, Vector2>
        {
            [RegionId.Varkhen] = new Vector2(40, 16),
            [RegionId.Drakhmar] = new Vector2(80, 26),
            [RegionId.Aurenhold] = new Vector2(44, 50),
            [RegionId.Nocthara] = new Vector2(82, 62),
            [RegionId.Thalmor] = new Vector2(17, 74),
            [RegionId.Eldraeth] = new Vector2(55, 86),
        };

        private void WorldMap(VisualElement into)
        {
            VisualElement map = Ui.Box("map");
            map.generateVisualContent += DrawRoads;
            foreach (KeyValuePair<RegionId, Vector2> place in Places)
            {
                Realm realm = World.OwnerOf(place.Key);
                VisualElement seal = Ui.Box("map-seal");
                seal.style.backgroundColor = ColorOf(place.Key);
                VisualElement entry = Ui.Box("map-place", seal, Ui.Text(place.Key.ToString(), "map-name"));
                entry.style.left = Length.Percent(place.Value.x);
                entry.style.top = Length.Percent(place.Value.y);
                int soldiers = World.Army.Where(e => e.Region == place.Key && e.TravelHours == 0 && e.Company.OwnerId == GameSession.Player).Sum(e => e.Company.Soldiers);
                if (soldiers > 0) entry.Add(Ui.Text($"{soldiers} of your men", ""));
                if (realm != null && realm.Id != GameSession.Player)
                {
                    int id = realm.Id;
                    entry.EnableInClassList("on", id == chosenRealm);
                    entry.RegisterCallback<ClickEvent>(_ => Do(() => chosenRealm = id));
                }
                map.Add(entry);
            }
            into.Add(map);
            Realm target = World.Find(chosenRealm);
            into.Add(Ui.Text(target.Name, "section"));
            into.Add(Ui.Text($"{target.Kingdom.Citizens.Count} people, {World.Army.Count(e => e.Company.OwnerId == target.Id)} companies{(target.OverlordId >= 0 ? $", vassal of {World.Find(target.OverlordId).Name}" : string.Empty)}", "text"));
            List<Company> selected = Selection.Instance.SelectedCompanies().FindAll(c => World.Army.Exists(e => e.Company == c && e.TravelHours == 0));
            int hours = Eldoria.TravelHours(Session.Realm.Region, target.Region);
            into.Add(Ui.Button($"Send {selected.Count} selected companies ({hours} hours)", () => Do(() => Session.Issue(new Command { Type = CommandType.March, A = (int)target.Region, Companies = selected.Select(c => c.Id).ToArray() })), "", selected.Count > 0));
            List<ArmyEntry> abroad = World.Army.FindAll(e => e.Company.OwnerId == GameSession.Player && e.Region != Session.Realm.Region && e.TravelHours == 0);
            into.Add(Ui.Button($"Call {abroad.Count} companies home", () => Do(() =>
            {
                foreach (IGrouping<RegionId, ArmyEntry> group in abroad.GroupBy(e => e.Region)) Session.Issue(new Command { Type = CommandType.March, A = (int)Session.Realm.Region, Companies = group.Select(e => e.Company.Id).ToArray() });
            }), "", abroad.Count > 0));
            into.Add(Ui.Text("Select companies on the map first. A land without defenders submits after two days of occupation.", "text muted"));
        }

        private static void DrawRoads(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            Painter2D painter = context.painter2D;
            painter.strokeColor = new Color(0.36f, 0.24f, 0.12f, 0.75f);
            painter.lineWidth = 2;
            foreach (RegionId a in Places.Keys)
            {
                foreach (RegionId b in Places.Keys)
                {
                    if (a >= b || !Eldoria.AreNeighbours(a, b)) continue;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(Places[a].x / 100 * area.width, Places[a].y / 100 * area.height - 10));
                    painter.LineTo(new Vector2(Places[b].x / 100 * area.width, Places[b].y / 100 * area.height - 10));
                    painter.Stroke();
                }
            }
        }

        private static Color ColorOf(RegionId region)
        {
            switch (region)
            {
                case RegionId.Varkhen: return new Color(0.2f, 0.3f, 0.45f);
                case RegionId.Thalmor: return new Color(0.1f, 0.45f, 0.48f);
                case RegionId.Eldraeth: return new Color(0.2f, 0.42f, 0.2f);
                case RegionId.Drakhmar: return new Color(0.5f, 0.27f, 0.12f);
                case RegionId.Nocthara: return new Color(0.25f, 0.2f, 0.28f);
                default: return new Color(0.6f, 0.1f, 0.1f);
            }
        }

        // ---- selection ---------------------------------------------------------------

        public string ContextSignature()
        {
            Selection selection = Selection.Instance;
            if (selection == null) return string.Empty;
            List<Company> companies = selection.SelectedCompanies();
            if (companies.Count > 0) return "c" + selection.AimingAdvance + string.Join(",", companies.Select(c => $"{c.Id}:{c.Soldiers}:{(int)c.Wounds / 3}:{(int)c.Morale / 5}:{c.Formation}:{OrderName(c)}:{c.Routing}"));
            Building building = Kingdom.FindBuilding(selection.BuildingId);
            if (building == null) return string.Empty;
            return $"b{building.Id}:{building.Definition.Id}:{building.Phase}:{building.BuildProgress}:{building.Health}:{building.RepairOrdered}:{building.Input.Used}:{building.Output.Used}:{building.Store.Used}:{Kingdom.Citizens.Count(c => c.WorkplaceId == building.Id)}:{Kingdom.Stored(ResourceType.Wood)}";
        }

        public void FillContext(VisualElement into)
        {
            List<Company> companies = Selection.Instance.SelectedCompanies();
            if (companies.Count > 0) Companies(into, companies);
            else BuildingInfo(into, Kingdom.FindBuilding(Selection.Instance.BuildingId));
        }

        private void Companies(VisualElement into, List<Company> companies)
        {
            VisualElement list = Ui.Box("wrap");
            // A large army gets smaller cards, so that the panel never hides the battle.
            bool small = companies.Count > 5;
            foreach (IGrouping<UnitDefinition, Company> kind in companies.GroupBy(c => c.Definition))
            {
                foreach (Company company in kind)
                {
                    UnitDefinition unit = company.Definition;
                    float health = (float)((company.Soldiers * unit.Health - company.Wounds) / (unit.Soldiers * unit.Health));
                    int id = company.Id;
                    string doing = company.Routing ? "Flees" : small ? OrderName(company) : $"{OrderName(company)}, {FormationName(company.Formation).ToLowerInvariant()}";
                    VisualElement card = Ui.Box(
                        small ? "unit small" : "unit",
                        Ui.Icon(Regional(unit.AssetId), "unit-icon"),
                        Ui.Box(
                            "grow",
                            Ui.Text(small ? unit.DisplayName : $"{unit.DisplayName} {company.Soldiers}/{unit.Soldiers}", company.Routing ? "bad" : ""),
                            Ui.Bar(health, Color.Lerp(new Color(0.8f, 0.2f, 0.12f), new Color(0.36f, 0.7f, 0.3f), health)),
                            Ui.Bar((float)company.Morale / 100),
                            Ui.Text(small ? $"{company.Soldiers}/{unit.Soldiers} {doing.ToLowerInvariant()}" : doing, "role")));
                    // A click on a card keeps only this company.
                    card.RegisterCallback<ClickEvent>(_ => Do(() => Selection.Instance.Companies.Replace(new[] { id })));
                    if (companies.Count <= 8) list.Add(card);
                }
                if (companies.Count > 8) list.Add(Ui.Box("unit", Ui.Icon(Regional(kind.Key.AssetId), "unit-icon"), Ui.Box("grow", Ui.Text($"{kind.Count()} x {kind.Key.DisplayName}", ""), Ui.Text($"{kind.Sum(c => c.Soldiers)} men, morale {kind.Average(c => c.Morale):0}", "role"))));
            }
            into.Add(list);
            if (companies.Count == 1) into.Add(Ui.Text(companies[0].Definition.Role, "muted"));
            VisualElement orders = Ui.Box("wrap orders");
            orders.Add(Order("Advance (G)", "Click a place: march there and fight everything on the way.", () => Selection.Instance.AimAdvance(), Selection.Instance.AimingAdvance));
            orders.Add(Order("Hold (H)", "Stay here and fight only what comes within reach.", () => Selection.Instance.Command(CommandType.Hold), companies.All(c => c.Holding)));
            orders.Add(Order("Stop (X)", "Forget the last order.", () => Selection.Instance.Command(CommandType.Stop), false));
            orders.Add(Order("Retreat", "Run back to the own town without fighting.", () =>
            {
                Building store = Kingdom.Buildings.Find(b => b.IsWarehouse);
                Selection.Instance.Command(CommandType.Retreat, 0, store?.X ?? 0, store == null ? 0 : store.Z + store.SizeZ / 2 + 9);
            }, companies.All(c => c.Order == OrderType.Retreat)));
            orders.Add(Order("Disband", "Survivors become citizens again.", () => Selection.Instance.Command(CommandType.Disband), false));
            VisualElement formations = Ui.Box("wrap orders");
            foreach (Formation formation in Enum.GetValues(typeof(Formation)))
            {
                Formation wish = formation;
                formations.Add(Order(FormationName(formation), FormationEffect(formation), () => Selection.Instance.SetFormation(wish), companies.All(c => c.Formation == formation)));
            }
            into.Add(Ui.Box("row bars", orders, Ui.Box("divider"), formations));
            Formation common = companies[0].Formation;
            into.Add(Ui.Text(companies.All(c => c.Formation == common) ? FormationEffect(common) : "The companies stand in different formations.", "role"));
        }

        private Button Order(string text, string tip, Action action, bool on)
        {
            Button button = Ui.Button(text, () => Do(action), on ? "slim on" : "slim");
            button.tooltip = tip;
            return button;
        }

        private static string OrderName(Company company)
        {
            if (company.Fighting) return company.Order == OrderType.Siege || company.HitsBuilding ? "Storming" : "Fighting";
            if (company.Holding) return "Holding";
            switch (company.Order)
            {
                case OrderType.Move: return "Marching";
                case OrderType.AttackMove: return "Advancing";
                case OrderType.Attack: return "Attacking";
                case OrderType.Siege: return "Storming";
                case OrderType.Retreat: return "Retreating";
                default: return "Waiting";
            }
        }

        private static string FormationName(Formation formation)
        {
            switch (formation)
            {
                case Formation.DefensiveLine: return "Defensive line";
                case Formation.ShieldWall: return "Shield wall";
                default: return formation.ToString();
            }
        }

        private static string FormationEffect(Formation formation)
        {
            switch (formation)
            {
                case Formation.DefensiveLine: return "Defensive line: stronger defence, a little slower.";
                case Formation.ShieldWall: return "Shield wall: hardly any arrow comes through, but half the speed and weak blows. Open from behind.";
                case Formation.Wedge: return "Wedge: the hardest charge, thin defence.";
                case Formation.Column: return "Column: fastest on the march, weak in a fight.";
                default: return "Line: balanced, broad front.";
            }
        }

        private void BuildingInfo(VisualElement into, Building building)
        {
            BuildingDefinition definition = building.Definition;
            into.Add(Ui.Text(definition.DisplayName, "title"));
            if (building.Phase != BuildingPhase.Active)
            {
                BuildingDefinition goal = building.Phase == BuildingPhase.Upgrading ? Session.Catalog.Get(definition.UpgradeTo) : definition;
                into.Add(Ui.Text(building.Phase == BuildingPhase.Upgrading ? $"Becomes a {goal.DisplayName.ToLowerInvariant()}" : "Under construction", "text"));
                into.Add(Ui.Bar((float)building.BuildProgress / goal.BuildWork));
                return;
            }
            into.Add(Ui.Text($"Condition {building.Health}/{definition.MaxHealth}", "text"));
            into.Add(Ui.Bar((float)building.Health / definition.MaxHealth));
            if (definition.Jobs > 0) into.Add(Ui.Text($"{Kingdom.Citizens.Count(c => c.WorkplaceId == building.Id)} of {definition.Jobs} places filled", "text"));
            if (definition.Housing > 0) into.Add(Ui.Text($"{Kingdom.Citizens.Count(c => c.HomeId == building.Id)} of {definition.Housing} people live here", "text"));
            if (definition.Recipe != null) into.Add(Ui.Text($"{building.Input.Used} goods wait for work, {building.Output.Used} for a carrier", "text"));
            if (definition.ArrowDamage > 0) into.Add(Ui.Text($"The garrison shoots {definition.ArrowRange:0} metres far", "text"));
            if (building.IsWarehouse) into.Add(Ui.Text($"{building.Store.Used} of {building.Store.Capacity} places used", "text"));
            VisualElement actions = Ui.Box("row");
            if (definition.UpgradeTo != null)
            {
                BuildingDefinition next = Session.Catalog.Get(definition.UpgradeTo);
                actions.Add(Ui.Button($"Extend to {next.DisplayName.ToLowerInvariant()}", () => Do(() => Issue(CommandType.Upgrade, building.Id)), "", next.Cost.All(c => Kingdom.Stored(c.Type) >= c.Amount)));
                actions.Add(Ui.Cost(next.Cost));
            }
            if (building.Health < definition.MaxHealth) actions.Add(Ui.Button(building.RepairOrdered ? "Repair ordered" : "Repair", () => Do(() => Issue(CommandType.Repair, building.Id)), "", !building.RepairOrdered));
            if (!building.IsWarehouse) actions.Add(Ui.Button("Tear down", () => Do(() => Issue(CommandType.Demolish, building.Id))));
            into.Add(actions);
        }

        private static void Issue(CommandType type, int a = 0, int b = 0)
        {
            if (type == CommandType.Buy || type == CommandType.Sell) AudioDirector.Play(Sound.Coin);
            Session.Issue(new Command { Type = type, A = a, B = b });
        }

        private void Do(Action action)
        {
            notice = string.Empty;
            try
            {
                action();
            }
            catch (InvalidOperationException error)
            {
                notice = error.Message;
            }
            hud.Refresh();
        }
    }
}
