using System;
using System.Collections.Generic;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        [SerializeField] private GameObject roadGeometry;
        [SerializeField] private GameObject[] cottageGeometry;
        [SerializeField] private Transform townServiceGeometry;

        private Foldout townPanel;
        private Label townSummary;
        private Label townStatus;
        private Label townServices;
        private Label townMoveIn;
        private DropdownField townSitePicker;
        private Label townSiteSummary;
        private Foldout townSiteMap;
        private Label townPlacementSelection;
        private Button selectTownSiteInScene;
        private bool selectingTownSite;
        private Transform townSiteGeometry;
        private TownSite[] renderedTownSiteGeometry;
        private readonly List<(TownSite Site, BoxCollider Collider, Renderer Renderer)> townSceneSites =
            new List<(TownSite, BoxCollider, Renderer)>();
        private readonly MaterialPropertyBlock townSiteColors = new MaterialPropertyBlock();
        private readonly Dictionary<string, Button> townSiteMapButtons = new Dictionary<string, Button>();
        private Label townBudgetDetails;
        private Button payTownBudget;
        private Foldout townServicePanel;
        private TownBuilding[] displayedTownBuildings;
        private Label townStaffSummary;
        private readonly List<(Button Button, bool Available)> townStaffControls = new List<(Button, bool)>();
        private readonly List<(Button Button, int Price)> townServiceUpgrades = new List<(Button, int)>();
        private TownSite[] displayedTownSites;
        private const string AutomaticSite = "Starter build without site";
        private readonly Dictionary<string, TownSite> townSiteChoices = new Dictionary<string, TownSite>();
        private double nextResidentRefresh;
        private readonly Dictionary<string, Button> constructionButtons = new Dictionary<string, Button>();
        private static readonly (string Kind, string Name)[] buildingLabels =
        {
            ("road", "road"), ("cottage", "cottage"), ("water_tower", "water tower"),
            ("road_extension", "road extension"), ("power_station", "power station"),
            ("water_treatment", "wastewater plant"), ("rowhouse", "rowhouse"),
            ("park", "park"), ("hospital", "hospital"),
            ("workshop", "workshop"), ("school", "school"), ("clinic", "clinic"),
            ("apartment", "apartments"), ("grocery", "grocery"), ("restaurant", "restaurant"),
            ("pharmacy", "pharmacy"), ("college", "college"), ("logistics_yard", "logistics yard"),
            ("fire_station", "fire station"), ("community_center", "community center"),
            ("bridge", "bridge"), ("utility_hub", "utility hub"), ("waste_center", "waste center"),
        };

        private void BuildTownPanel()
        {
            townPanel = new Foldout { text = "Settlement", value = false };
            BindLabel(value => townPanel.text = value, "Settlement", "Asentamiento");
            townSummary = new Label();
            townSummary.style.whiteSpace = WhiteSpace.Normal;
            townStatus = new Label();
            townStatus.style.whiteSpace = WhiteSpace.Normal;
            townServices = new Label();
            townServices.style.whiteSpace = WhiteSpace.Normal;
            townMoveIn = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            townPanel.Add(townSummary);
            townPanel.Add(townMoveIn);
            townPanel.Add(townServices);
            townBudgetDetails = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            payTownBudget = new Button(PayTownBudget);
            townSitePicker = new DropdownField("Construction site");
            townSiteSummary = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            townSitePicker.RegisterValueChangedCallback(_ => RenderTown());
            displayedTownSites = null;
            townSiteChoices.Clear();
            townPanel.Add(townBudgetDetails);
            townPanel.Add(payTownBudget);
            townPanel.Add(townSitePicker);
            townPanel.Add(townSiteSummary);
            townSiteMap = new Foldout { text = "District site map", value = false };
            BindLabel(value => townSiteMap.text = value, "District site map", "Mapa de distritos");
            townPanel.Add(townSiteMap);
            townPlacementSelection = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            townPanel.Add(townPlacementSelection);
            selectTownSiteInScene = new Button(() =>
            {
                selectingTownSite = !selectingTownSite;
                if (selectingTownSite) SetPlotSelection(false);
                RenderTown();
            });
            townPanel.Add(selectTownSiteInScene);
            townPanel.RegisterValueChangedCallback(change =>
            {
                if (change.target == townPanel && !change.newValue)
                {
                    selectingTownSite = false;
                    RenderTown();
                }
            });
            constructionButtons.Clear();
            foreach (var entry in buildingLabels)
            {
                string kind = entry.Kind;
                var button = new Button(() => BuildTown(kind));
                constructionButtons.Add(kind, button);
                townPanel.Add(button);
            }
            townPanel.Add(townStatus);
            townServicePanel = new Foldout { text = "Schools and healthcare", value = false };
            BindLabel(value => townServicePanel.text = value, "Schools and healthcare", "Escuelas y servicios de salud");
            displayedTownBuildings = null;
            townServiceUpgrades.Clear();
            townPanel.Add(townServicePanel);
            BuildTownOrdersPanel();
            controls.Add(townPanel);
        }

        private void RenderTown()
        {
            FarmTown town = farm?.Town;
            townPanel.style.display = town == null ? DisplayStyle.None : DisplayStyle.Flex;
            int roads = town == null ? 0 : CountBuildings(town, "road");
            int cottages = town == null ? 0 : CountBuildings(town, "cottage");
            if (roadGeometry != null) SetVisible(roadGeometry, roads > 0);
            if (cottageGeometry != null)
                for (int i = 0; i < cottageGeometry.Length; i++)
                    if (cottageGeometry[i] != null) SetVisible(cottageGeometry[i], i < cottages);
            RenderServiceGeometry(town);
            RenderTownSiteGeometry(town);
            if (town == null) return;
            RenderTownSites(town);
            RenderTownBudget(town);
            RenderTownServiceUpgrades(town);
            townSummary.text = $"Residents: {town.Residents}/{town.HousingCapacity} · Homes: {cottages + CountBuildings(town, "rowhouse") + CountBuildings(town, "apartment")}";
            if (town.Cohorts != null)
                townSummary.text += $"\nCottage residents: {town.Cohorts.Cottage} · Rowhouse residents: {town.Cohorts.Rowhouse} · Apartment residents: {town.Cohorts.Apartment}";
            townMoveIn.style.display = town.WaitingHousingCapacity > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (town.WaitingHousingCapacity > 0)
            {
                string[] services = town.MissingMoveInServices ?? Array.Empty<string>();
                string needs = services.Length == 0 ? "more utility capacity" : string.Join(", ", Array.ConvertAll(services,
                    service => service == "education" ? "a school" : service == "health" ? "a clinic" : "workshop jobs"));
                string[] cityServices = town.MissingCityServices ?? Array.Empty<string>();
                townMoveIn.text = $"Housing for {town.WaitingHousingCapacity} residents is waiting for services.";
                if (cityServices.Length > 0)
                    townMoveIn.text += $" Apartments need more {string.Join(", ", cityServices)} capacity.";
                else if (!town.WaitingForCityBudget) townMoveIn.text += $" Needs {needs}.";
                if (town.WaitingForCityBudget) townMoveIn.text += " Fund city services to start apartment move-in.";
            }
            townStatus.text = farm.Expansion?.Owned != true ? "Buy the farm expansion to start a settlement."
                : roads == 0 ? "Build a road to unlock cottages."
                : town.NextResidentAt.HasValue
                    ? $"Next resident in {Math.Max(0, Math.Ceiling(ResidentSecondsRemaining(town.NextResidentAt.Value)))}s"
                : town.Residents < town.HousingCapacity && town.WaitingHousingCapacity == 0 ? "Residents arrive over time."
                : string.Empty;

            townServices.style.display = town.Served == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (town.Served != null)
            {
                string utilities = town.Served.Power.HasValue && town.Served.Wastewater.HasValue
                    ? $"Power: {town.Served.Power}/{town.Residents} · Wastewater: {town.Served.Wastewater}/{town.Residents}\n"
                    : string.Empty;
                string recreation = town.Served.Recreation.HasValue
                    ? $"Parks: {town.Served.Recreation}/{town.Residents} · " : string.Empty;
                townServices.text = $"Water: {town.Served.Water}/{town.Residents} · Jobs: {town.Served.Jobs}/{town.Residents}\n" +
                    utilities + (town.UtilityHousingCapacity.HasValue
                        ? $"Utility capacity: {town.UtilityHousingCapacity} residents\n" : string.Empty) + $"School: {town.Served.Education}/{town.Residents} · Healthcare: {town.Served.Health}/{town.Residents}\n" +
                    recreation + $"Wellbeing: {town.Wellbeing}%";
                if (town.Served.Safety.HasValue && town.Served.Retail.HasValue)
                    townServices.text += $"\nSafety: {town.Served.Safety}/{town.Residents} · Retail: {town.Served.Retail}/{town.Residents}";
            }

            foreach (var entry in buildingLabels)
                RenderBuildingOption(town, entry.Kind, entry.Name, constructionButtons[entry.Kind]);
            RenderTownOrders();
        }

        private void RenderTownServiceUpgrades(FarmTown town)
        {
            if (!ReferenceEquals(displayedTownBuildings, town.Buildings))
            {
                displayedTownBuildings = town.Buildings;
                townServicePanel.Clear();
                townServiceUpgrades.Clear();
                townStaffControls.Clear();
                townStaffSummary = new Label();
                townServicePanel.Add(townStaffSummary);
                foreach (TownBuilding building in town.Buildings)
                {
                    if (building.Kind != "school" && building.Kind != "college" &&
                        building.Kind != "clinic" && building.Kind != "hospital" && building.Kind != "pharmacy") continue;
                    string name = char.ToUpperInvariant(building.Kind[0]) + building.Kind.Substring(1);
                    townServicePanel.Add(new Label($"{name} · Level {building.Tier}"));
                    if (building.StaffLimit > 0 && !string.IsNullOrEmpty(building.BuildingId))
                    {
                        townServicePanel.Add(new Label($"Staff {building.AssignedStaff}/{building.StaffLimit} · +{building.AssignedStaff * 2} service capacity"));
                        AddTownStaffControl(building, true, building.AssignedStaff < building.StaffLimit && town.AvailableStaff > 0);
                        AddTownStaffControl(building, false, building.AssignedStaff > 0);
                    }
                    if (!building.UpgradePrice.HasValue || string.IsNullOrEmpty(building.BuildingId)) continue;
                    int price = building.UpgradePrice.Value;
                    var button = new Button(() =>
                    {
                        if (!CanUpgradeTownService(price)) return;
                        pending = FarmCommand.UpgradeTownService(farm.Revision, building.BuildingId);
                        StartCoroutine(Run(pending));
                    }) { text = $"Upgrade {building.Kind} · {price} coins" };
                    townServicePanel.Add(button);
                    townServiceUpgrades.Add((button, price));
                }
                townServicePanel.style.display = townServicePanel.childCount > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            townStaffSummary.text = Translate($"Residents available for service staffing: {town.AvailableStaff}", $"Residentes disponibles para servicios: {town.AvailableStaff}");
            foreach (var control in townStaffControls)
                control.Button.SetEnabled(control.Available && CanUpgradeTownService(0));
            foreach (var offer in townServiceUpgrades)
                offer.Button.SetEnabled(CanUpgradeTownService(offer.Price));
        }

        private void AddTownStaffControl(TownBuilding building, bool assign, bool available)
        {
            var button = new Button(() =>
            {
                if (!available || !CanUpgradeTownService(0)) return;
                pending = FarmCommand.ChangeTownStaff(farm.Revision, building.BuildingId, assign);
                StartCoroutine(Run(pending));
            }) { text = assign ? $"Assign resident to {building.Kind}" : $"Release resident from {building.Kind}" };
            townServicePanel.Add(button);
            townStaffControls.Add((button, available));
        }

        private bool CanUpgradeTownService(int price) =>
            !busy && !reloadRequired && pending == null && farm != null && farm.Wallet.Coins >= price;

        private void RenderBuildingOption(FarmTown town, string kind, string name, Button button)
        {
            bool available = town.Catalog.TryGetValue(kind, out TownBuildingOption option);
            button.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            if (!available) return;
            string prerequisite = RequiredBuilding(kind, option);
            if (CountBuildings(town, kind) >= option.Limit)
                button.text = $"{name} · Limit reached";
            else if (prerequisite != null && CountBuildings(town, prerequisite) == 0)
                button.text = $"Build {name} · needs {prerequisite.Replace('_', ' ')}";
            else if (!HasProgressionUnlock(CityConstructionUnlock(kind)))
                button.text = $"Build {name} · see Farm progression";
            else if (town.Residents < option.MinimumResidents)
                button.text = $"Build {name} · needs {option.MinimumResidents} residents";
            else if (!CanUseTownSite(kind, option))
                button.text = $"Build {name} · select a vacant {option.Zone} site";
            else if (NeedsUtilities(town, kind, option))
                button.text = $"Build {name} · needs more utilities";
            else button.text = $"Build {name} · {option.Price} coins";
            button.SetEnabled(CanConstruct(town, kind, option));
        }

        private static string CityConstructionUnlock(string kind) => kind switch
        {
            "bridge" or "utility_hub" or "waste_center" or "apartment" or "logistics_yard" => "city",
            "school" or "clinic" or "hospital" or "college" or "water_tower" or "power_station" or
                "water_treatment" or "fire_station" => "town",
            _ => "village",
        };

        private bool CanUseTownSite(string kind, TownBuildingOption option)
        {
            if (!townSiteChoices.TryGetValue(townSitePicker.value ?? AutomaticSite, out TownSite site))
                return !option.RequiresSite;
            return site.Zone == option.Zone && site.Connected && site.OccupiedBy == null &&
                site.BridgeOnly == (kind == "bridge");
        }

        private void RenderTownSites(FarmTown town)
        {
            townSitePicker.style.display = town.Sites != null && farm.Expansion?.Owned == true
                ? DisplayStyle.Flex : DisplayStyle.None;
            townSiteSummary.style.display = townSitePicker.style.display;
            townSiteMap.style.display = townSitePicker.style.display;
            townPlacementSelection.style.display = townSitePicker.style.display;
            selectTownSiteInScene.style.display = townSiteGeometry != null && townSiteGeometry.gameObject.activeInHierarchy
                ? DisplayStyle.Flex : DisplayStyle.None;
            selectTownSiteInScene.text = selectingTownSite ? Translate("Cancel scene site selection", "Cancelar selección de terreno") : Translate("Select site in the scene", "Seleccionar terreno en la escena");
            selectTownSiteInScene.SetEnabled(!busy);
            if (!ReferenceEquals(displayedTownSites, town.Sites))
                RebuildTownSiteMap(town.Sites);

            townSitePicker.SetEnabled(!busy);
            townPlacementSelection.text = townSiteChoices.TryGetValue(townSitePicker.value ?? AutomaticSite, out TownSite site)
                ? $"Selected site: {townSitePicker.value} · {site.Zone} zoning"
                : string.Empty;
            foreach (var entry in townSiteMapButtons)
            {
                bool selected = entry.Key == townSitePicker.value;
                entry.Value.SetEnabled(!busy && !selected);
            }
        }

        private void RebuildTownSiteMap(TownSite[] sites)
        {
            displayedTownSites = sites;
            string selected = townSitePicker.value;
            townSiteChoices.Clear();
            townSiteMapButtons.Clear();
            townSiteMap.Clear();
            var choices = new List<string> { AutomaticSite };
            bool eastConnected = false;
            foreach (string district in new[] { "west", "east" })
            {
                townSiteMap.Add(new Label(district == "west" ? Translate("West district", "Distrito oeste") : Translate("East district", "Distrito este")));
                var zones = new Dictionary<string, VisualElement>();
                foreach (TownSite site in sites ?? Array.Empty<TownSite>())
                {
                    if (site.District != district) continue;
                    if (district == "east" && site.Connected && !site.BridgeOnly) eastConnected = true;
                    if (!zones.TryGetValue(site.Zone, out VisualElement row))
                    {
                        townSiteMap.Add(new Label(site.Zone));
                        row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                        townSiteMap.Add(row);
                        zones.Add(site.Zone, row);
                    }

                    string siteName = site.BridgeOnly ? "Bridge crossing" : site.Site;
                    string label = site.BridgeOnly ? siteName : $"{district} · {siteName}";
                    bool available = site.Connected && site.OccupiedBy == null;
                    string status = site.OccupiedBy?.Replace('_', ' ') ?? (available ? Translate("Vacant", "Libre") : Translate("Disconnected", "Sin conexión"));
                    var cell = new Button(() => townSitePicker.value = label)
                    {
                        text = $"{siteName} · {status}",
                        style = { whiteSpace = WhiteSpace.Normal, minHeight = 36 }
                    };
                    cell.SetEnabled(available);
                    row.Add(cell);
                    if (!available) continue;
                    townSiteChoices.Add(label, site);
                    townSiteMapButtons.Add(label, cell);
                    choices.Add(label);
                }
            }
            townSiteSummary.text = eastConnected ? Translate("East district connected", "Distrito este conectado") : Translate("East district requires a bridge", "El distrito este necesita un puente");
            townSitePicker.choices = choices;
            townSitePicker.SetValueWithoutNotify(choices.Contains(selected) ? selected : AutomaticSite);
        }

        private void RenderTownBudget(FarmTown town)
        {
            CityBudget budget = town.Budget;
            bool visible = budget != null && (budget.Due > 0 || budget.Paid);
            townBudgetDetails.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            payTownBudget.style.display = visible && !budget.Paid ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            townBudgetDetails.text = budget.Paid ? $"City services funded for week of {budget.Period} UTC"
                : $"City operating budget due for week of {budget.Period} UTC";
            payTownBudget.text = Translate($"Fund city services · {budget.Due} coins", $"Financiar servicios urbanos · {budget.Due} monedas");
            payTownBudget.SetEnabled(!busy && !reloadRequired && pending == null && farm.Wallet.Coins >= budget.Due);
        }

        private void PayTownBudget()
        {
            CityBudget budget = farm?.Town?.Budget;
            if (busy || reloadRequired || pending != null || budget == null || budget.Due <= 0 ||
                farm.Wallet.Coins < budget.Due) return;
            pending = FarmCommand.PayCityServices(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private bool CanConstruct(FarmTown town, string kind, TownBuildingOption option)
        {
            string prerequisite = RequiredBuilding(kind, option);
            return !busy && !reloadRequired && pending == null && farm.Expansion?.Owned == true &&
                farm.Wallet != null && option.Price > 0 && farm.Wallet.Coins >= option.Price &&
                HasProgressionUnlock(CityConstructionUnlock(kind)) && CanUseTownSite(kind, option) && CountBuildings(town, kind) < option.Limit && town.Residents >= option.MinimumResidents && !NeedsUtilities(town, kind, option) &&
                (prerequisite == null || CountBuildings(town, prerequisite) > 0);
        }

        private static bool NeedsUtilities(FarmTown town, string kind, TownBuildingOption option) =>
            (kind == "rowhouse" || kind == "apartment" || (kind == "cottage" &&
                (CountBuildings(town, "rowhouse") > 0 || CountBuildings(town, "apartment") > 0))) &&
            town.UtilityHousingCapacity.HasValue &&
            town.HousingCapacity + option.Housing > town.UtilityHousingCapacity.Value;

        private double ResidentSecondsRemaining(DateTimeOffset arrival) =>
            (arrival - farm.ServerTime).TotalSeconds - FarmElapsedSeconds;

        private void RefreshTownOnArrival()
        {
            var arrival = farm?.Town?.NextResidentAt;
            if (!arrival.HasValue || townPanel?.value != true || session?.SignedIn != true ||
                busy || reloadRequired || pending != null) return;

            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextResidentRefresh || ResidentSecondsRemaining(arrival.Value) > 0) return;
            nextResidentRefresh = now + 15;
            StartCoroutine(Run(null));
        }

        private static string RequiredBuilding(string kind, TownBuildingOption option) =>
            option.Requires ?? (kind == "cottage" ? "road" : null);

        private void BuildTown(string kind)
        {
            FarmTown town = farm?.Town;
            if (town == null || !town.Catalog.TryGetValue(kind, out TownBuildingOption option) ||
                !CanConstruct(town, kind, option)) return;
            townSiteChoices.TryGetValue(townSitePicker.value ?? AutomaticSite, out TownSite site);
            pending = FarmCommand.BuildTown(farm.Revision, kind, site?.Site);
            StartCoroutine(Run(pending));
        }

        private void RenderTownSiteGeometry(FarmTown town)
        {
            TownSite[] sites = farm?.Expansion?.Owned == true ? town?.Sites : null;
            if (sites == null || fixedFarm == null || roadGeometry == null)
            {
                if (townSiteGeometry != null) townSiteGeometry.gameObject.SetActive(false);
                selectingTownSite = false;
                return;
            }

            if (townSiteGeometry == null)
            {
                townSiteGeometry = new GameObject("District construction sites").transform;
                townSiteGeometry.SetParent(fixedFarm.transform, false);
            }
            townSiteGeometry.gameObject.SetActive(true);
            if (!ReferenceEquals(renderedTownSiteGeometry, sites))
            {
                renderedTownSiteGeometry = sites;
                foreach (var marker in townSceneSites)
                {
                    marker.Collider.gameObject.SetActive(false);
                    Destroy(marker.Collider.gameObject);
                }
                townSceneSites.Clear();
                var zones = new Dictionary<string, int>();
                var positions = new Dictionary<string, int>();
                Material material = roadGeometry.GetComponent<Renderer>().sharedMaterial;
                foreach (TownSite site in sites)
                {
                    if (!zones.ContainsKey(site.Zone)) zones.Add(site.Zone, zones.Count);
                    string districtZone = site.District + site.Zone;
                    positions.TryGetValue(districtZone, out int column);
                    positions[districtZone] = column + 1;
                    bool occupied = site.OccupiedBy != null;
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    marker.name = site.OccupiedBy ?? site.Site;
                    marker.transform.SetParent(townSiteGeometry, false);
                    float height = occupied ? 0.42f : 0.08f;
                    marker.transform.localPosition = new Vector3(
                        (site.District == "west" ? -3.8f : 0.4f) + column * 0.44f, height / 2, 3.8f + zones[site.Zone] * 0.34f);
                    marker.transform.localScale = new Vector3(0.37f, height, 0.29f);
                    var renderer = marker.GetComponent<Renderer>();
                    renderer.sharedMaterial = material;
                    townSceneSites.Add((site, marker.GetComponent<BoxCollider>(), renderer));
                }
            }

            townSiteChoices.TryGetValue(townSitePicker.value ?? AutomaticSite, out TownSite selected);
            foreach (var marker in townSceneSites)
            {
                Color color = marker.Site.Site == selected?.Site ? new Color(1f, 0.76f, 0.25f)
                    : marker.Site.OccupiedBy != null ? new Color(0.78f, 0.57f, 0.36f)
                    : marker.Site.Connected ? new Color(0.40f, 0.65f, 0.46f) : new Color(0.38f, 0.40f, 0.42f);
                townSiteColors.SetColor("_Color", color);
                townSiteColors.SetColor("_BaseColor", color);
                marker.Renderer.SetPropertyBlock(townSiteColors);
            }
        }

        private bool TrySelectTownSiteInScene(VisualElement root, Vector2 point)
        {
            if (!selectingTownSite) return false;
            if (plotCamera == null || townSiteGeometry == null || !townSiteGeometry.gameObject.activeInHierarchy) return true;
            Rect bounds = root.worldBound;
            if (!bounds.Contains(point) || bounds.width <= 0 || bounds.height <= 0) return true;
            Ray ray = plotCamera.ViewportPointToRay(new Vector3(
                (point.x - bounds.xMin) / bounds.width, 1 - (point.y - bounds.yMin) / bounds.height, 0));
            float nearest = plotCamera.farClipPlane;
            TownSite selected = null;
            foreach (var marker in townSceneSites)
            {
                if (marker.Collider.Raycast(ray, out RaycastHit hit, nearest))
                {
                    nearest = hit.distance;
                    selected = marker.Site;
                }
            }
            if (selected == null) return true;
            if (!selected.Connected || selected.OccupiedBy != null)
            {
                status.text = selected.OccupiedBy != null ? Translate("Choose a vacant construction site.", "Elige un terreno de construcción libre.")
                    : Translate("Build a bridge to connect this construction site.", "Construye un puente para conectar este terreno.");
                return true;
            }
            foreach (var choice in townSiteChoices)
            {
                if (choice.Value.Site != selected.Site) continue;
                selectingTownSite = false;
                townSitePicker.value = choice.Key;
                RenderTown();
                break;
            }
            return true;
        }

        private void RenderServiceGeometry(FarmTown town)
        {
            if (townServiceGeometry == null) return;
            foreach (Transform group in townServiceGeometry)
            {
                int count = town == null ? 0 : CountBuildings(town, group.name);
                for (int i = 0; i < group.childCount; i++)
                    SetVisible(group.GetChild(i).gameObject, i < count);
            }
        }

        private static void SetVisible(GameObject building, bool visible)
        {
            if (building.activeSelf != visible) building.SetActive(visible);
        }

        private static int CountBuildings(FarmTown town, string kind)
        {
            int count = 0;
            foreach (TownBuilding building in town.Buildings)
                if (building.Kind == kind) count++;
            return count;
        }
    }
}
