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
        };

        private void BuildTownPanel()
        {
            townPanel = new Foldout { text = "Settlement", value = false };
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
            constructionButtons.Clear();
            foreach (var entry in buildingLabels)
            {
                string kind = entry.Kind;
                var button = new Button(() => BuildTown(kind));
                constructionButtons.Add(kind, button);
                townPanel.Add(button);
            }
            townPanel.Add(townStatus);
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
            if (town == null) return;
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
                else townMoveIn.text += $" Needs {needs}.";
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
            else if (town.Residents < option.MinimumResidents)
                button.text = $"Build {name} · needs {option.MinimumResidents} residents";
            else if (NeedsUtilities(town, kind, option))
                button.text = $"Build {name} · needs more utilities";
            else button.text = $"Build {name} · {option.Price} coins";
            button.SetEnabled(CanConstruct(town, kind, option));
        }

        private bool CanConstruct(FarmTown town, string kind, TownBuildingOption option)
        {
            string prerequisite = RequiredBuilding(kind, option);
            return !busy && !reloadRequired && pending == null && farm.Expansion?.Owned == true &&
                farm.Wallet != null && option.Price > 0 && farm.Wallet.Coins >= option.Price &&
                CountBuildings(town, kind) < option.Limit && town.Residents >= option.MinimumResidents && !NeedsUtilities(town, kind, option) &&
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
            pending = FarmCommand.BuildTown(farm.Revision, kind);
            StartCoroutine(Run(pending));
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
