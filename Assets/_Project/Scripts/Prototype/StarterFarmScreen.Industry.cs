using System;
using System.Collections.Generic;
using System.Linq;
using FarmLand.Empire.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout industryPanel;
        private FarmIndustry displayedIndustry;
        private double nextFreshnessRefresh;
        private readonly HashSet<string> openFactories = new();
        private readonly List<(Label label, FactoryBatch batch)> industryTimers = new();
        private readonly List<(Button button, Func<bool> available)> industryButtons = new();

        private void BuildIndustryPanel()
        {
            industryPanel = new Foldout { text = "Factories", value = false };
            BindLabel(value => industryPanel.text = value, "Factories", "Fábricas");
            controls.Add(industryPanel);
            displayedIndustry = null;
            openFactories.Clear();
        }

        private void RenderIndustry()
        {
            FarmIndustry industry = farm?.Industry;
            industryPanel.style.display = industry != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (industry == null) return;
            if (!ReferenceEquals(industry, displayedIndustry)) BuildIndustryRows(industry);

            bool canAct = !busy && !reloadRequired && pending == null;
            foreach (var item in industryTimers)
            {
                double seconds = (item.batch.ReadyAt - farm.ServerTime).TotalSeconds - FarmElapsedSeconds;
                item.label.text = seconds > 0 ? $"Next batch ready in {Math.Ceiling(seconds)}s" : "Next batch ready to collect";
                if (item.batch.PausedAt.HasValue)
                    item.label.text = $"Paused · {Math.Ceiling((item.batch.ReadyAt - item.batch.PausedAt.Value).TotalSeconds)}s remaining";
                if (item.batch.Quality == "premium") item.label.text += " · Bonus yield";
            }
            foreach (var entry in industryButtons)
                entry.button.SetEnabled(canAct && entry.available());
        }

        private void RefreshFactoryFreshness()
        {
            var freshness = farm?.Industry?.Freshness;
            if (session?.SignedIn != true || busy || reloadRequired || pending != null ||
                freshness == null || freshness.Count == 0) return;

            double realtime = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (realtime < nextFreshnessRefresh || !freshness.Values.Any(expiry =>
                (expiry - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds)) return;
            nextFreshnessRefresh = realtime + 15;
            StartCoroutine(Run(null));
        }

        private void BuildIndustryRows(FarmIndustry industry)
        {
            displayedIndustry = industry;
            industryPanel.Clear();
            industryButtons.Clear();
            industryTimers.Clear();
            int used = industry.Stock.Values.Sum();
            industryPanel.Add(new Label($"Factory storage {used}/{industry.StockLimit}"));
            if (!industry.Unlocked) industryPanel.Add(new Label(Translate("Buy the farm expansion to unlock factories.", "Compra la ampliación de la granja para desbloquear fábricas.")));

            if (industry.ServiceOffers != null)
                foreach (var offer in industry.ServiceOffers)
                {
                    if (industry.Services.Contains(offer.Key)) continue;
                    AddIndustryButton(industryPanel, $"Build {offer.Value.Name} · {offer.Value.Price} coins",
                        "build_factory_service", offer.Key, () => industry.Unlocked && farm.Wallet.Coins >= offer.Value.Price);
                }

            foreach (var offer in industry.Factories)
            {
                string factory = offer.Key;
                if (!industry.Owned.Contains(factory))
                {
                    var dependencies = (offer.Value.Requires ?? Array.Empty<string>())
                        .Where(code => industry.Services?.Contains(code) != true)
                        .Select(code => industry.ServiceOffers[code].Name).ToList();
                    if (factory == "meat_packing" && !industry.MeatProcessorOwned) dependencies.Add("Meat processor");
                    string unlock = factory == "dairy" || factory == "rice_mill" ? "farm_business" : "industry";
                    bool canBuild = HasProgressionUnlock(unlock);
                    if (!canBuild) dependencies.Add(factory == "dairy" || factory == "rice_mill" ? "level 4" : "level 5");
                    string prerequisite = dependencies.Count == 0 ? "" : $" · Requires {string.Join(", ", dependencies)}";
                    AddIndustryButton(industryPanel, $"Build {offer.Value.Name} · {offer.Value.Price} coins{prerequisite}",
                        "build_factory", factory, () => dependencies.Count == 0 && industry.Unlocked &&
                            farm.Wallet.Coins >= offer.Value.Price);
                    continue;
                }

                var panel = new Foldout { text = offer.Value.Name, value = openFactories.Contains(factory) };
                panel.RegisterValueChangedCallback(change =>
                {
                    if (change.target != panel) return;
                    if (change.newValue) openFactories.Add(factory);
                    else openFactories.Remove(factory);
                });
                industryPanel.Add(panel);
                FactoryBatch[] queue = industry.Batches.Where(batch => batch.Factory == factory).ToArray();
                FactoryStatus condition = null;
                industry.Status?.TryGetValue(factory, out condition);
                int tier = condition?.Tier ?? 1;
                int capacity = industry.QueueLimit + tier - 1;
                bool needsMaintenance = condition != null && condition.Wear >= industry.WearLimit;
                panel.Add(new Label(Translate($"Tier {tier} · Queue {queue.Length}/{capacity}", $"Nivel {tier} · Cola {queue.Length}/{capacity}")));
                if (condition != null)
                {
                    panel.Add(new Label(Translate($"Wear {condition.Wear}/{industry.WearLimit}", $"Desgaste {condition.Wear}/{industry.WearLimit}")));
                    if (tier == 2 && condition.Wear < 3)
                        panel.Add(new Label(Translate("New batches yield one extra unit of their primary product.", "Los lotes nuevos producen una unidad adicional del producto principal.")));
                    if (condition.Wear > 0)
                        AddIndustryButton(panel, Translate($"Service · {industry.MaintenancePrice} coins", $"Mantenimiento · {industry.MaintenancePrice} monedas"), "service_factory", factory,
                            () => farm.Wallet.Coins >= industry.MaintenancePrice);
                    if (tier < 2)
                        AddIndustryButton(panel, Translate($"Upgrade · {industry.UpgradePrice} coins", $"Mejorar · {industry.UpgradePrice} monedas"), "upgrade_factory", factory,
                            () => farm.Wallet.Coins >= industry.UpgradePrice);
                }
                bool paused = queue.Any(batch => batch.PausedAt.HasValue);
                if (queue.Length > 0)
                {
                    var timer = new Label();
                    panel.Add(timer);
                    industryTimers.Add((timer, queue[0]));
                    AddIndustryButton(panel, Translate("Collect next batch", "Recoger el siguiente lote"), "collect_factory_batch", factory,
                        () => !queue[0].PausedAt.HasValue && (queue[0].ReadyAt - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds);
                    if (industry.BoostPrice > 0)
                    {
                        string action = paused ? "resume_factory" : "pause_factory";
                        AddIndustryButton(panel, paused ? Translate("Resume production", "Reanudar producción") : Translate("Pause production", "Pausar producción"), action, factory,
                            () => paused || queue.Any(batch => (batch.ReadyAt - farm.ServerTime).TotalSeconds > FarmElapsedSeconds));
                        if (!paused)
                            AddIndustryButton(panel, Translate($"Boost active batch · {industry.BoostPrice} coins", $"Acelerar lote activo · {industry.BoostPrice} monedas"), "boost_factory", factory,
                                () => farm.Wallet.Coins >= industry.BoostPrice && queue.Any(batch =>
                                    !batch.Boosted && (batch.ReadyAt - farm.ServerTime).TotalSeconds > FarmElapsedSeconds + 2 &&
                                    (!batch.StartsAt.HasValue || (batch.StartsAt.Value - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds)));
                    }
                }

                if (queue.Length > 0 && queue[queue.Length - 1].StartsAt.HasValue)
                {
                    DateTimeOffset starts = queue[queue.Length - 1].StartsAt.Value;
                    double WaitSeconds() => (starts - (queue[queue.Length - 1].PausedAt ?? farm.ServerTime)).TotalSeconds
                        - (paused ? 0 : FarmElapsedSeconds);
                    if (WaitSeconds() > 0)
                        AddIndustryButton(panel, Translate("Cancel last queued batch · Refund inputs and fee", "Cancelar último lote en cola · Devolver insumos y coste"),
                            "cancel_factory_batch", factory,
                            () => WaitSeconds() > 0);
                }

                foreach (var recipe in industry.Recipes.Where(entry => entry.Value.Factory == factory))
                {
                    FactoryRecipe details = recipe.Value;
                    panel.Add(new Label($"{StockDescription(details.Inputs)} → {StockDescription(details.Outputs)}"));
                    double seconds = details.Seconds * (tier == 2 ? 0.8 : 1);
                    AddIndustryButton(panel, $"{details.Name} · {seconds:0.#}s · {details.OperatingCost} coins",
                        "queue_factory_batch", recipe.Key, () => !paused && !needsMaintenance && queue.Length < capacity &&
                            farm.Wallet.Coins >= details.OperatingCost &&
                            details.Inputs.All(input => IndustryInputCount(industry, input.Key) >= input.Value));
                }
            }

            foreach (var item in industry.Stock)
            {
                if (!industry.Prices.TryGetValue(item.Key, out int price)) continue;
                if (industry.Freshness != null && industry.Freshness.TryGetValue(item.Key, out DateTimeOffset expiry))
                    industryPanel.Add(new Label($"{ProductName(item.Key)} · Next lot expires {expiry.UtcDateTime:MMM d HH:mm} UTC"));
                AddIndustryButton(industryPanel, $"Sell {ProductName(item.Key)} ({item.Value}) · {price} coins",
                    "sell_factory_product", item.Key, () => item.Value > 0);
            }
        }

        private void AddIndustryButton(VisualElement parent, string label, string action, string code, Func<bool> available)
        {
            var button = new Button(() =>
            {
                if (busy || reloadRequired || pending != null || !available()) return;
                pending = FarmCommand.FactoryAction(farm.Revision, action, code);
                StartCoroutine(Run(pending));
            }) { text = label };
            parent.Add(button);
            industryButtons.Add((button, available));
        }

        private int IndustryInputCount(FarmIndustry industry, string code)
        {
            if (industry.Inputs != null && industry.Inputs.TryGetValue(code, out int raw)) return raw;
            return industry.Stock.TryGetValue(code, out int manufactured) ? manufactured : farm.Inventory.Count(code);
        }

        private string StockDescription(Dictionary<string, int> items) =>
            string.Join(", ", items.Select(item => $"{item.Value} {ProductName(item.Key)}"));

        private string ProductName(string code)
        {
            string english = code.Replace('_', ' ');
            return spanish ? code switch
            {
                "wheat" => "trigo", "corn" => "maíz", "rice" => "arroz",
                "vegetables" => "verduras", "potato" => "patata", "barley" => "cebada",
                "soybean" => "soja", "cotton" => "algodón", "sugarcane" => "caña de azúcar",
                "fruit" => "fruta", "milk" => "leche", "eggs" => "huevos",
                "wool" => "lana", "meat" => "carne", "flour" => "harina", "bread" => "pan",
                "yogurt" => "yogur", "packaged_rice" => "arroz envasado", "clothing" => "ropa",
                _ => english
            } : english;
        }
    }
}
