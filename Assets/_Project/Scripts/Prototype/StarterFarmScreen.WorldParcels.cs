using System.Collections;
using System.Linq;
using System.Text;
using FarmLand.Empire.Networking;
using FarmLand.Empire.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout worldParcelsPanel;
        private Label worldParcelsStatus;
        private VisualElement worldParcelRows;

        private void BuildWorldParcelPanel()
        {
            worldParcelsPanel = new Foldout { text = "World land parcels", value = false };
            worldParcelsPanel.style.display = DisplayStyle.None;
            worldParcelsPanel.Add(new Button(() => StartCoroutine(LoadWorldParcels())) { text = "Refresh land parcels" });
            worldParcelsStatus = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            worldParcelRows = new VisualElement();
            worldParcelsPanel.Add(worldParcelsStatus);
            worldParcelsPanel.Add(worldParcelRows);
            worldPanel.Add(worldParcelsPanel);
        }

        private void ResetWorldParcels()
        {
            if (worldParcelsPanel == null) return;
            worldParcelsPanel.style.display = DisplayStyle.None;
            worldParcelRows.Clear();
            worldParcelsStatus.text = string.Empty;
        }

        private IEnumerator LoadWorldParcels()
        {
            if (busy || session?.SignedIn != true) yield break;

            busy = true;
            Render();
            try
            {
                worldParcelsStatus.text = "Loading parcels…";
                worldParcelRows.Clear();
                long statusCode = 0;
                byte[] contents = null;
                yield return WorldRequest("/v1/world/parcels", null,
                    (code, data) => { statusCode = code; contents = data; });
                worldParcelsStatus.text = "Land parcels are unavailable.";
                if (statusCode != 200 || contents == null) yield break;
                try
                {
                    var data = JObject.Parse(Encoding.UTF8.GetString(contents));
                    if (data["parcels"] is JArray parcels) ShowWorldParcels(parcels);
                }
                catch (JsonException) { }
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private void ShowWorldParcels(JArray parcels)
        {
            worldParcelsStatus.text = parcels.Count == 0 ? "This saved world predates land parcels."
                : farm?.Expansion?.Owned == true ? "Parcel grid · northwest origin"
                : "Buy the farm expansion to unlock world parcels.";
            foreach (JObject parcel in parcels.OfType<JObject>())
            {
                string code = parcel.Value<string>("code");
                bool owned = parcel.Value<bool>("owned");
                bool eligible = parcel.Value<bool>("eligible");
                bool reserved = parcel.Value<bool>("reserved");
                int price = parcel.Value<int>("price");
                string details = owned ? "Owned" : reserved ? "Reserved for the starter farm"
                    : eligible ? $"{price} coins" : "Terrain unsuitable or not verified";
                var overview = TerrainPackage.ReadOverview(parcel["overview"] as JObject);
                if (overview != null) details += "\n" + FormatTerrainOverview(overview);
                JToken road = parcel["nearestRoadMeters"];
                if (road != null)
                    details += road.Type == JTokenType.Null ? "\nNo mapped road within 1 km"
                        : $"\nNearest mapped road from center: {road.Value<double>():0.#} m";
                JToken water = parcel["nearestWaterSampleMeters"];
                if (water != null)
                    details += water.Type == JTokenType.Null ? "\nNo water samples inside this world"
                        : $"\nNearest water sample from center: {water.Value<double>():0.#} m";
                worldParcelRows.Add(new Label($"Parcel {code} · {details}") { style = { whiteSpace = WhiteSpace.Normal } });
                if (eligible && !owned && farm?.Expansion?.Owned == true)
                    worldParcelRows.Add(new Button(() => StartCoroutine(PurchaseWorldParcel(code, price))) { text = $"Buy parcel {code}" });
            }
        }

        private IEnumerator PurchaseWorldParcel(string code, int price)
        {
            if (busy || pending != null || reloadRequired || farm?.Wallet == null ||
                farm.Expansion?.Owned != true) yield break;
            if (farm.Wallet.Coins < price)
            {
                worldParcelsStatus.text = "Earn more coins to buy this parcel.";
                yield break;
            }

            pending = FarmCommand.BuyWorldParcel(farm.Revision, code);
            yield return Run(pending);
            if (!reloadRequired) yield return LoadWorldParcels();
        }
    }
}
