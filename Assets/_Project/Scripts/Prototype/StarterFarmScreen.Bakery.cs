using System;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout bakeryPanel;
        private Label bakerySummary;
        private Label bakeryRecipe;
        private Button bakeryAction;
        private Button sellBread;
        private Button queueBaking;
        private Label queueStatus;
        private Foldout warehousePanel;
        private Label warehouseStock;
        private Button upgradeStorage;

        private void BuildBakeryPanel()
        {
            bakeryPanel = new Foldout { text = "Bakery", value = false };
            bakerySummary = new Label();
            bakeryRecipe = new Label();
            bakerySummary.style.whiteSpace = WhiteSpace.Normal;
            bakeryRecipe.style.whiteSpace = WhiteSpace.Normal;
            bakeryAction = new Button(SubmitBakery);
            sellBread = new Button(SubmitBreadSale);
            bakeryPanel.Add(bakerySummary);
            bakeryPanel.Add(bakeryRecipe);
            bakeryPanel.Add(bakeryAction);
            queueBaking = new Button(SubmitQueueBaking) { text = "Queue another loaf" };
            queueStatus = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            bakeryPanel.Add(queueBaking);
            bakeryPanel.Add(queueStatus);
            bakeryPanel.Add(sellBread);
            controls.Add(bakeryPanel);

            warehousePanel = new Foldout { text = "Warehouse inventory", value = false };
            warehouseStock = new Label();
            warehouseStock.style.whiteSpace = WhiteSpace.Normal;
            warehousePanel.Add(warehouseStock);
            upgradeStorage = new Button(SubmitStorageUpgrade);
            warehousePanel.Add(upgradeStorage);
            controls.Add(warehousePanel);
        }

        private void RenderBakery()
        {
            FarmBakery bakery = farm?.Bakery;
            bool available = bakery?.Recipe != null && farm.Wallet != null && farm.Inventory.Bread.HasValue;
            bakeryPanel.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            warehousePanel.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            if (!available) return;

            var stock = farm.Inventory;
            warehouseStock.text = $"Crops · Wheat {stock.Wheat} · Corn {stock.Corn} · Rice {stock.Rice}\n" +
                $"Livestock · Milk {stock.Milk} · Eggs {stock.Eggs}\nProcessed goods · Flour {stock.Flour} · Bread {stock.Bread}/{bakery.BreadCapacity}";
            bakeryRecipe.text = $"{bakery.Recipe.Flour} flour + {bakery.Recipe.Milk} milk + {bakery.Recipe.Eggs} eggs " +
                $"· {bakery.DurationSeconds}s per loaf";

            double remaining = BakerySecondsRemaining(bakery);
            bakerySummary.text = !bakery.MillOwned ? "Build a grain mill to unlock the bakery."
                : !bakery.Owned ? "Bakery available to buy."
                : !bakery.ReadyAt.HasValue ? "No batch running."
                : remaining > 0 ? $"Bread ready in {Math.Ceiling(remaining)}s" : stock.Bread >= bakery.BreadCapacity
                    ? "Bread is ready. Free storage space or buy the upgrade." : "Bread ready to collect.";
            bakeryAction.text = !bakery.Owned ? $"Buy bakery · {bakery.Price} coins"
                : bakery.ReadyAt.HasValue ? "Collect bread" : "Start baking";
            bool canAct = !busy && !reloadRequired && pending == null;
            bakeryAction.SetEnabled(canAct && CanUseBakery(bakery));
            queueBaking.style.display = bakery.ReadyAt.HasValue && !bakery.QueuedReadyAt.HasValue
                ? DisplayStyle.Flex : DisplayStyle.None;
            queueBaking.SetEnabled(canAct && HasBakeryIngredients(bakery));
            queueStatus.style.display = bakery.QueuedReadyAt.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (bakery.QueuedReadyAt.HasValue)
            {
                double queued = (bakery.QueuedReadyAt.Value - farm.ServerTime).TotalSeconds - FarmElapsedSeconds;
                queueStatus.text = queued > 0 ? $"Second loaf ready in {Math.Ceiling(queued)}s" : "Second loaf ready";
            }
            upgradeStorage.text = bakery.StorageUpgraded ? "Bread storage upgraded"
                : $"Upgrade bread storage · {bakery.StoragePrice} coins";
            upgradeStorage.SetEnabled(canAct && CanUpgradeStorage(bakery));
            sellBread.text = $"Sell bread · {bakery.BreadPrice} coins";
            sellBread.SetEnabled(canAct && stock.Bread > 0 && bakery.BreadPrice > 0);
        }

        private double BakerySecondsRemaining(FarmBakery bakery) =>
            bakery.ReadyAt.HasValue
                ? (bakery.ReadyAt.Value - farm.ServerTime).TotalSeconds - FarmElapsedSeconds
                : 0;

        private bool CanUseBakery(FarmBakery bakery)
        {
            if (!bakery.Owned) return bakery.MillOwned && bakery.Price > 0 && farm.Wallet.Coins >= bakery.Price;
            if (bakery.ReadyAt.HasValue)
                return BakerySecondsRemaining(bakery) <= 0 && farm.Inventory.Bread < bakery.BreadCapacity;
            return HasBakeryIngredients(bakery);
        }

        private bool HasBakeryIngredients(FarmBakery bakery) =>
            farm.Inventory.Flour >= bakery.Recipe.Flour && farm.Inventory.Milk >= bakery.Recipe.Milk &&
                farm.Inventory.Eggs >= bakery.Recipe.Eggs;

        private void SubmitQueueBaking()
        {
            FarmBakery bakery = farm?.Bakery;
            if (busy || reloadRequired || pending != null || bakery?.Recipe == null || !bakery.ReadyAt.HasValue ||
                bakery.QueuedReadyAt.HasValue || !HasBakeryIngredients(bakery)) return;

            pending = FarmCommand.QueueBaking(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void SubmitBakery()
        {
            FarmBakery bakery = farm?.Bakery;
            if (busy || reloadRequired || pending != null || bakery?.Recipe == null || farm.Wallet == null ||
                !CanUseBakery(bakery)) return;

            pending = !bakery.Owned ? FarmCommand.BuyBakery(farm.Revision)
                : bakery.ReadyAt.HasValue ? FarmCommand.CollectBread(farm.Revision)
                : FarmCommand.StartBaking(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private bool CanUpgradeStorage(FarmBakery bakery) =>
            bakery.Owned && !bakery.StorageUpgraded && bakery.StoragePrice > 0 &&
            farm.Wallet.Coins >= bakery.StoragePrice;

        private void SubmitStorageUpgrade()
        {
            var bakery = farm?.Bakery;
            if (busy || reloadRequired || pending != null || bakery == null || farm.Wallet == null ||
                !CanUpgradeStorage(bakery)) return;
            pending = FarmCommand.UpgradeBakeryStorage(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void SubmitBreadSale()
        {
            if (busy || reloadRequired || pending != null || farm?.Bakery == null ||
                farm.Inventory.Bread.GetValueOrDefault() < 1 || farm.Bakery.BreadPrice <= 0) return;
            pending = FarmCommand.SellBread(farm.Revision);
            StartCoroutine(Run(pending));
        }
    }
}
