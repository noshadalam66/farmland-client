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
        private readonly HashSet<string> openFactories = new();
        private readonly List<(Label label, FactoryBatch batch)> industryTimers = new();
        private readonly List<(Button button, Func<bool> available)> industryButtons = new();

        private void BuildIndustryPanel()
        {
            industryPanel = new Foldout { text = "Factories", value = false };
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
            }
            foreach (var entry in industryButtons)
                entry.button.SetEnabled(canAct && entry.available());
        }

        private void BuildIndustryRows(FarmIndustry industry)
        {
            displayedIndustry = industry;
            industryPanel.Clear();
            industryButtons.Clear();
            industryTimers.Clear();
            int used = industry.Stock.Values.Sum();
            industryPanel.Add(new Label($"Factory storage {used}/{industry.StockLimit}"));
            if (!industry.Unlocked) industryPanel.Add(new Label("Buy the farm expansion to unlock factories."));

            foreach (var offer in industry.Factories)
            {
                string factory = offer.Key;
                if (!industry.Owned.Contains(factory))
                {
                    AddIndustryButton(industryPanel, $"Build {offer.Value.Name} · {offer.Value.Price} coins",
                        "build_factory", factory, () => industry.Unlocked && farm.Wallet.Coins >= offer.Value.Price);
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
                panel.Add(new Label($"Queue {queue.Length}/{industry.QueueLimit}"));
                if (queue.Length > 0)
                {
                    var timer = new Label();
                    panel.Add(timer);
                    industryTimers.Add((timer, queue[0]));
                    AddIndustryButton(panel, "Collect next batch", "collect_factory_batch", factory,
                        () => (queue[0].ReadyAt - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds);
                }

                foreach (var recipe in industry.Recipes.Where(entry => entry.Value.Factory == factory))
                {
                    FactoryRecipe details = recipe.Value;
                    panel.Add(new Label($"{StockDescription(details.Inputs)} → {StockDescription(details.Outputs)}"));
                    AddIndustryButton(panel, $"{details.Name} · {details.Seconds}s · {details.OperatingCost} coins",
                        "queue_factory_batch", recipe.Key, () => queue.Length < industry.QueueLimit &&
                            farm.Wallet.Coins >= details.OperatingCost &&
                            details.Inputs.All(input => farm.Inventory.Count(input.Key) >= input.Value));
                }
            }

            foreach (var item in industry.Stock)
            {
                if (!industry.Prices.TryGetValue(item.Key, out int price)) continue;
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

        private static string StockDescription(Dictionary<string, int> items) =>
            string.Join(", ", items.Select(item => $"{item.Value} {ProductName(item.Key)}"));

        private static string ProductName(string code) => code.Replace('_', ' ');
    }
}
