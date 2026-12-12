using System;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Label regionalForecast;
        private Foldout coastalPanel;
        private Label coastalStatus;
        private Button fishCoast;
        private Button buildShellfish;
        private Button seedShellfish;
        private Button harvestShellfish;
        private double nextRegionalRefresh;

        private bool RegionalCommandsAvailable => farm?.Coastal?.Unlocked == true &&
            !busy && !reloadRequired && pending == null;

        private void BuildRegionalPanel()
        {
            regionalForecast = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            controls.Add(regionalForecast);
            coastalPanel = new Foldout { value = false };
            BindLabel(label => coastalPanel.text = label, "Coastal activities", "Actividades costeras");
            coastalStatus = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            coastalPanel.Add(coastalStatus);
            fishCoast = new Button(() => SubmitCoastalCommand(FarmCommand.FishCoast));
            buildShellfish = new Button(() => SubmitCoastalCommand(FarmCommand.BuildShellfishFarm));
            seedShellfish = new Button(() => SubmitCoastalCommand(FarmCommand.SeedShellfish));
            harvestShellfish = new Button(() => SubmitCoastalCommand(FarmCommand.HarvestShellfish));
            coastalPanel.Add(fishCoast);
            coastalPanel.Add(buildShellfish);
            coastalPanel.Add(seedShellfish);
            coastalPanel.Add(harvestShellfish);
            controls.Add(coastalPanel);
        }

        private void SubmitCoastalCommand(Func<int, FarmCommand> createCommand)
        {
            if (!RegionalCommandsAvailable) return;
            pending = createCommand(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void RenderRegionalPanel()
        {
            FarmRegionalWeather forecast = farm?.RegionalWeather;
            regionalForecast.style.display = forecast == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (forecast != null)
            {
                string condition = forecast.Condition switch
                {
                    "coastal_storm" => Translate("Coastal storm", "Tormenta costera"),
                    "high_water" => Translate("High water", "Crecida del agua"),
                    "heatwave" => Translate("Heatwave", "Ola de calor"),
                    "cold_snap" => Translate("Cold snap", "Ola de frío"),
                    "frost" => Translate("Frost", "Helada"),
                    "heavy_rain" => Translate("Heavy rain", "Lluvia intensa"),
                    _ => Translate("Clear", "Despejado")
                };
                int increase = forecast.GrowthPercent - 100;
                regionalForecast.text = $"{Translate("Game forecast", "Pronóstico del juego")} · {condition}";
                if (increase > 0)
                    regionalForecast.text += " · " + Translate($"New crops take {increase}% longer", $"Los cultivos nuevos tardan un {increase}% más");
            }

            FarmCoastalActivity coast = farm?.Coastal;
            coastalPanel.style.display = coast == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (coast == null) return;

            double seconds = coast.ShellfishReadyAt.HasValue
                ? (coast.ShellfishReadyAt.Value - farm.ServerTime).TotalSeconds - FarmElapsedSeconds : 0;
            coastalStatus.text = !coast.Unlocked
                ? Translate("Buy the starter parcel to begin.", "Compra la parcela inicial para empezar.")
                : coast.Storm
                    ? Translate("Storm warning. Fishing and seeding are closed until conditions improve.", "Alerta de tormenta. No se puede pescar ni sembrar hasta que mejoren las condiciones.")
                    : coast.FishedToday
                        ? Translate("Fishing resets at midnight UTC.", "La pesca se reinicia a medianoche UTC.")
                        : Translate("Fish once per UTC day and sell your catch.", "Pesca una vez al día UTC y vende la captura.");
            fishCoast.text = Translate($"Fish and sell · +{coast.FishingIncome} coins", $"Pescar y vender · +{coast.FishingIncome} monedas");
            buildShellfish.text = Translate($"Build shellfish farm · {coast.ShellfishBuildPrice} coins", $"Construir granja de mariscos · {coast.ShellfishBuildPrice} monedas");
            seedShellfish.text = Translate($"Seed shellfish · {coast.ShellfishSeedPrice} coins", $"Sembrar mariscos · {coast.ShellfishSeedPrice} monedas");
            harvestShellfish.text = seconds > 0
                ? Translate($"Shellfish ready in {Math.Ceiling(seconds)}s", $"Mariscos listos en {Math.Ceiling(seconds)} s")
                : Translate($"Harvest and sell · +{coast.ShellfishIncome} coins", $"Cosechar y vender · +{coast.ShellfishIncome} monedas");
            buildShellfish.style.display = coast.ShellfishOwned ? DisplayStyle.None : DisplayStyle.Flex;
            seedShellfish.style.display = coast.ShellfishOwned && !coast.ShellfishReadyAt.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            harvestShellfish.style.display = coast.ShellfishReadyAt.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            int coins = farm.Wallet?.Coins ?? 0;
            bool canAct = RegionalCommandsAvailable;
            fishCoast.SetEnabled(canAct && !coast.Storm && !coast.FishedToday);
            buildShellfish.SetEnabled(canAct && coins >= coast.ShellfishBuildPrice);
            seedShellfish.SetEnabled(canAct && !coast.Storm && coins >= coast.ShellfishSeedPrice);
            harvestShellfish.SetEnabled(canAct && coast.ShellfishReadyAt.HasValue && seconds <= 0);
        }

        private void RefreshRegionalForecast()
        {
            if (session?.SignedIn != true || farm?.RegionalWeather == null || busy || reloadRequired || pending != null)
                return;
            double realtime = Time.realtimeSinceStartupAsDouble;
            if (realtime < nextRegionalRefresh ||
                (farm.RegionalWeather.ChangesAt - farm.ServerTime).TotalSeconds > FarmElapsedSeconds) return;
            nextRegionalRefresh = realtime + 15;
            StartCoroutine(Run(null));
        }
    }
}
