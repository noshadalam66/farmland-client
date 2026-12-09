using System;
using System.Collections.Generic;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private const double TownOrderRefreshRetrySeconds = 30;
        private double nextTownOrderRefresh;
        private Foldout townOrdersPanel;
        private Label townOrdersDate;
        private VisualElement townOrderRows;
        private TownOrderOffer[] displayedOrders;
        private readonly List<(TownOrderOffer Offer, Button Button, Button Cancel)> orderButtons =
            new List<(TownOrderOffer, Button)>();

        private void BuildTownOrdersPanel()
        {
            townOrdersPanel = new Foldout { text = "Daily trade contracts", value = false };
            BindLabel(value => townOrdersPanel.text = value, "Daily trade contracts", "Contratos comerciales diarios");
            townOrdersDate = new Label();
            townOrderRows = new VisualElement();
            townOrdersPanel.Add(townOrdersDate);
            townOrdersPanel.Add(townOrderRows);
            townPanel.Add(townOrdersPanel);
            displayedOrders = null;
            orderButtons.Clear();
        }

        private void RenderTownOrders()
        {
            FarmTownOrders orders = farm.TownOrders;
            townOrdersPanel.style.display = orders == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (orders == null) return;

            townOrdersDate.text = TownOrderDayEnded()
                ? Translate("A new order day has started. Refresh for the latest offers.", "Comenzó un nuevo día de pedidos. Actualiza para ver las ofertas.")
                : $"{orders.Date} UTC";
            if (!ReferenceEquals(orders.Offers, displayedOrders))
            {
                displayedOrders = orders.Offers;
                townOrderRows.Clear();
                orderButtons.Clear();
                foreach (TownOrderOffer offer in orders.Offers)
                {
                    var button = new Button(() => FulfilTownOrder(offer.Key));
                    townOrderRows.Add(button);
                    var cancel = new Button(() => CancelTownOrder(offer));
                    townOrderRows.Add(cancel);
                    orderButtons.Add((offer, button, cancel));
                }
            }

            foreach (var row in orderButtons)
            {
                TownOrderOffer offer = row.Offer;
                string channel = offer.Channel == "export" ? Translate("Export", "Exportación")
                    : offer.Channel == "wholesale" ? Translate("Wholesale", "Venta mayorista")
                    : Translate("Town retail", "Venta local");
                string itemName = ProductName(offer.Item);
                string title = Translate($"{channel} · {offer.Quantity} {itemName} · {offer.Reward} coins",
                    $"{channel} · {offer.Quantity} {itemName} · {offer.Reward} monedas");
                string fallback = Translate($"Needs {offer.MinimumResidents} residents", $"Requiere {offer.MinimumResidents} residentes");
                string lockedReason = spanish ? offer.LockedReason switch
                {
                    "Needs 3 staffed jobs" => "Requiere 3 puestos cubiertos",
                    "Needs 4 staffed jobs" => "Requiere 4 puestos cubiertos",
                    "Needs a road extension" => "Requiere ampliar la carretera",
                    string reason when reason == $"Needs {offer.MinimumResidents} residents" => fallback,
                    null => fallback,
                    _ => offer.LockedReason
                } : offer.LockedReason ?? fallback;
                row.Button.text = offer.Fulfilled ? Translate($"{title} · Filled", $"{title} · Completado")
                    : offer.Cancelled ? Translate($"{title} · Cancelled", $"{title} · Cancelado")
                    : offer.Unlocked ? title : $"{title} · {lockedReason}";
                if (!offer.Fulfilled && !offer.Cancelled && !OrderLevelUnlocked(offer))
                    row.Button.text = Translate($"{title} · see Farm progression", $"{title} · consulta el progreso de la granja");
                row.Cancel.text = Translate($"Cancel {itemName} contract", $"Cancelar contrato de {itemName}");
                row.Button.SetEnabled(CanFulfilOrder(offer));
                row.Cancel.style.display = offer.Unlocked && OrderLevelUnlocked(offer) && !offer.Fulfilled && !offer.Cancelled
                    ? DisplayStyle.Flex : DisplayStyle.None;
                row.Cancel.SetEnabled(CanCancelOrder(offer));
            }
        }

        private bool TownOrderDayEnded()
        {
            double elapsed = FarmElapsedSeconds;
            DateTimeOffset utc = farm.ServerTime.ToUniversalTime();
            return elapsed >= (utc.Date.AddDays(1) - utc.UtcDateTime).TotalSeconds;
        }

        private void RefreshExpiredTownOrders()
        {
            if (farm?.TownOrders == null || townOrdersPanel?.value != true ||
                busy || reloadRequired || pending != null || session?.SignedIn != true) return;

            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextTownOrderRefresh || !TownOrderDayEnded()) return;

            nextTownOrderRefresh = now + TownOrderRefreshRetrySeconds;
            StartCoroutine(Run(null));
        }

        private bool OrderLevelUnlocked(TownOrderOffer offer) =>
            (offer.Channel != "wholesale" || HasProgressionUnlock("farm_business")) &&
            (offer.Channel != "export" || HasProgressionUnlock("export"));

        private bool CanCancelOrder(TownOrderOffer offer) =>
            !busy && !reloadRequired && pending == null && farm?.TownOrders != null &&
            !TownOrderDayEnded() && OrderLevelUnlocked(offer) && offer.Unlocked && !offer.Fulfilled && !offer.Cancelled;

        private bool CanFulfilOrder(TownOrderOffer offer)
        {
            if (!CanCancelOrder(offer) || offer.Quantity <= 0) return false;
            if (offer.Source == "factory")
                return farm.Industry?.Stock != null &&
                    farm.Industry.Stock.TryGetValue(offer.Item, out int quantity) && quantity >= offer.Quantity;
            int stock = offer.Item switch
            {
                "wheat" => farm.Inventory.Wheat,
                "flour" => farm.Inventory.Flour.GetValueOrDefault(),
                "bread" => farm.Inventory.Bread.GetValueOrDefault(),
                "milk" => farm.Inventory.Milk.GetValueOrDefault(),
                _ => 0,
            };
            return stock >= offer.Quantity;
        }

        private void CancelTownOrder(TownOrderOffer offer)
        {
            if (!CanCancelOrder(offer)) return;
            pending = FarmCommand.CancelTownOrder(farm.Revision, offer.Key, farm.TownOrders.Date);
            StartCoroutine(Run(pending));
        }

        private void FulfilTownOrder(string key)
        {
            FarmTownOrders orders = farm?.TownOrders;
            if (orders == null) return;
            TownOrderOffer offer = Array.Find(orders.Offers, item => item.Key == key);
            if (offer == null || !CanFulfilOrder(offer)) return;

            pending = FarmCommand.FulfilTownOrder(farm.Revision, key, orders.Date);
            StartCoroutine(Run(pending));
        }
    }
}
