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
        private VisualElement worldParcelDetails;

        private void BuildWorldParcelPanel()
        {
            worldParcelsPanel = new Foldout { text = "World land parcels", value = false };
            BindLabel(value => worldParcelsPanel.text = value, "World land parcels", "Parcelas del mundo");
            worldParcelsPanel.style.display = DisplayStyle.None;
            worldParcelsPanel.Add(new Button(() => StartCoroutine(LoadWorldParcels())) { text = "Refresh land parcels" });
            worldParcelsStatus = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            worldParcelRows = new VisualElement();
            worldParcelsPanel.Add(worldParcelsStatus);
            worldParcelsPanel.Add(worldParcelRows);
            worldParcelDetails = new VisualElement();
            worldParcelsPanel.Add(worldParcelDetails);
            worldPanel.Add(worldParcelsPanel);
        }

        private void ResetWorldParcels()
        {
            if (worldParcelsPanel == null) return;
            worldParcelsPanel.style.display = DisplayStyle.None;
            worldParcelRows.Clear();
            worldParcelDetails.Clear();
            worldParcelsStatus.text = string.Empty;
        }

        private IEnumerator LoadWorldParcels()
        {
            if (busy || session?.SignedIn != true) yield break;

            busy = true;
            Render();
            try
            {
                worldParcelsStatus.text = Translate("Loading parcels…", "Cargando parcelas…");
                worldParcelRows.Clear();
                worldParcelDetails.Clear();
                long statusCode = 0;
                byte[] contents = null;
                yield return WorldRequest("/v1/world/parcels", null,
                    (code, data) => { statusCode = code; contents = data; });
                worldParcelsStatus.text = Translate("Land parcels are unavailable.", "Las parcelas no están disponibles.");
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
            worldParcelsStatus.text = parcels.Count == 0 ? Translate("This saved world predates land parcels.", "Este mundo se guardó antes de que existieran las parcelas.")
                : farm?.Expansion?.Owned == true ? Translate("Buy available parcels to expand your territory.", "Compra parcelas disponibles para ampliar tu territorio.")
                : Translate("Buy the farm expansion to unlock world parcels.", "Compra la ampliación de la granja para desbloquear parcelas.");
            for (int y = 0; y < 4; y++)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                for (int x = 0; x < 4; x++)
                {
                    string code = $"{x}-{y}";
                    JObject parcel = parcels.OfType<JObject>().FirstOrDefault(entry => entry.Value<string>("code") == code);
                    if (parcel == null) continue;
                    string state = parcel.Value<bool>("owned") ? Translate("Owned", "En propiedad") : parcel.Value<bool>("reserved") ? Translate("Farm", "Granja")
                        : ParcelAvailable(parcel) ? Translate("For sale", "En venta") : parcel.Value<bool>("eligible") ? Translate("Out of reach", "Fuera de alcance") : Translate("Closed", "Cerrada");
                    var button = new Button(() => ShowParcelDetails(parcel))
                    {
                        text = $"{code}\n{state}", style = { flexGrow = 1, flexBasis = 0, minHeight = 40 },
                    };
                    row.Add(button);
                }
                if (row.childCount > 0) worldParcelRows.Add(row);
            }
        }

        private void ShowParcelDetails(JObject parcel)
        {
            worldParcelDetails.Clear();
            string code = parcel.Value<string>("code");
            bool owned = parcel.Value<bool>("owned");
            bool eligible = parcel.Value<bool>("eligible");
            bool reserved = parcel.Value<bool>("reserved");
            bool available = ParcelAvailable(parcel);
            int price = parcel.Value<int>("price");
            string details = owned ? Translate("Owned", "En propiedad") : reserved ? Translate("Reserved for the starter farm", "Reservada para la granja inicial")
                : available ? Translate($"{price} coins", $"{price} monedas") : eligible ? Translate("Expand from your farm or owned land to reach this parcel", "Amplía tu granja o tus terrenos para llegar a esta parcela")
                : Translate("Terrain unsuitable or not verified", "Terreno no apto o sin verificar");
            var overview = TerrainPackage.ReadOverview(parcel["overview"] as JObject);
            if (overview != null) details += "\n" + FormatTerrainOverview(overview);
            JToken road = parcel["nearestRoadMeters"];
            if (road != null)
                details += road.Type == JTokenType.Null ? Translate("\nNo mapped road within 1 km", "\nNo hay carreteras cartografiadas en un radio de 1 km")
                    : $"\nNearest mapped road from center: {road.Value<double>():0.#} m";
            JToken water = parcel["nearestWaterSampleMeters"];
            if (water != null)
                details += water.Type == JTokenType.Null ? Translate("\nNo water samples inside this world", "\nNo hay muestras de agua en este mundo")
                    : $"\nNearest water sample from center: {water.Value<double>():0.#} m";
            JToken soil = parcel["soil"];
            if (soil is JObject mappedSoil && mappedSoil["mapUnitName"]?.Type == JTokenType.String)
                details += $"\nMapped soil at parcel center: {mappedSoil.Value<string>("mapUnitName")} · {mappedSoil.Value<string>("mapUnitId")}";
            else if (soil?.Type == JTokenType.Null)
                details += Translate("\nNo unambiguous soil map unit at the parcel center", "\nNo hay una unidad de suelo identificada en el centro de la parcela");
            worldParcelDetails.Add(new Label(Translate($"Parcel {code} · {details}", $"Parcela {code} · {details}")) { style = { whiteSpace = WhiteSpace.Normal } });
            if (available && !owned && farm?.Expansion?.Owned == true)
                worldParcelDetails.Add(new Button(() => StartCoroutine(PurchaseWorldParcel(code, price))) { text = Translate($"Buy parcel {code}", $"Comprar parcela {code}") });
        }

        private static bool ParcelAvailable(JObject parcel) =>
            parcel.Value<bool?>("available") ?? parcel.Value<bool>("eligible");

        private IEnumerator PurchaseWorldParcel(string code, int price)
        {
            if (busy || pending != null || reloadRequired || farm?.Wallet == null ||
                farm.Expansion?.Owned != true) yield break;
            if (farm.Wallet.Coins < price)
            {
                worldParcelsStatus.text = Translate("Earn more coins to buy this parcel.", "Gana más monedas para comprar esta parcela.");
                yield break;
            }

            pending = FarmCommand.BuyWorldParcel(farm.Revision, code);
            yield return Run(pending);
            if (!reloadRequired) yield return LoadWorldParcels();
        }
    }
}
