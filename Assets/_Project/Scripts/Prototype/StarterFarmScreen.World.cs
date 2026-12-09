using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FarmLand.Empire.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        [SerializeField] private GameObject fixedFarm;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material waterMaterial;

        private VisualElement worldPanel;
        private TextField latitude;
        private TextField longitude;
        private DropdownField area;
        private TextField customWidth;
        private TextField polygonVertices;
        private Label worldStatus;
        private Button requestTerrain;
        private Label savedWorldLocation;
        private Label terrainSources;
        private VisualElement regionOptions;
        private Label regionStatus;
        private Label terrainOverview;
        private Label terrainPreview;
        private GameObject terrainView;
        private string selectionKey;
        private Guid selectionId;
        private string failedWorldRequestId;
        private string cancellableWorldRequestId;
        private Button cancelTerrain;
        private Foldout deleteWorldPanel;
        private string deletableWorldId;
        private const double WorldPollSeconds = 5;
        private const double WorldRetrySeconds = 15;
        private double? nextWorldCheck;

        private Toggle fictionalWorldAcknowledgment;

        private void BuildWorldControls()
        {
            if (fixedFarm == null || terrainMaterial == null) return;
            controls.Add(LocalizedText(new Button(ToggleWorld), "Pilot world", "Mundo piloto"));
            worldPanel = new VisualElement();
            worldPanel.style.display = DisplayStyle.None;
            controls.Add(worldPanel);
            latitude = new TextField("Latitude");
            longitude = new TextField("Longitude");
            area = new DropdownField("Area (km²)", new List<string> { "1", "4", "9", "Custom" }, 0);
            BindLabel(value => latitude.label = value, "Latitude", "Latitud");
            BindLabel(value => longitude.label = value, "Longitude", "Longitud");
            BindLabel(value => area.label = value, "Area (km²)", "Superficie (km²)");
            BindLabel(value =>
            {
                int selection = Mathf.Max(0, area.index);
                area.choices = new List<string> { "1", "4", "9", value };
                area.SetValueWithoutNotify(area.choices[selection]);
            }, "Custom", "Personalizada");
            worldPanel.Add(latitude);
            worldPanel.Add(longitude);
            worldPanel.Add(area);
            customWidth = new TextField("Square width (m)") { value = "1500", maxLength = 4 };
            customWidth.style.display = DisplayStyle.None;
            worldPanel.Add(customWidth);
            worldPanel.Add(new Button(SelectSanFrancisco) { text = "Use San Francisco test area" });
            AddMapButton();
            AddCoordinateBoundary();
            var polygonPanel = new Foldout { text = "Custom polygon boundary", value = false };
            polygonPanel.Add(new Label("Select Custom width and enter 3–24 vertices, one east,north pair per line. Use metre offsets from the selected center.")
                { style = { whiteSpace = WhiteSpace.Normal } });
            polygonVertices = new TextField("World polygon vertices") { multiline = true, maxLength = 400 };
            polygonVertices.RegisterValueChangedCallback(_ => ClearTerrainPreview());
            polygonPanel.Add(polygonVertices);
            worldPanel.Add(polygonPanel);
            var regionPanel = new Foldout { text = "Supported terrain regions", value = false };
            regionPanel.Add(new Button(() => StartCoroutine(LoadRegionOptions())) { text = "Load regions" });
            regionStatus = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            regionOptions = new VisualElement();
            regionPanel.Add(regionStatus);
            regionPanel.Add(regionOptions);
            worldPanel.Add(regionPanel);
            worldPanel.Add(LocalizedText(new Button(() => StartCoroutine(PreviewWorld())), "Preview terrain", "Previsualizar terreno"));
            terrainPreview = new Label { enableRichText = false };
            terrainPreview.style.whiteSpace = WhiteSpace.Normal;
            worldPanel.Add(terrainPreview);
            BuildTerrainRelief();
            latitude.RegisterValueChangedCallback(_ => ClearTerrainPreview());
            longitude.RegisterValueChangedCallback(_ => ClearTerrainPreview());
            customWidth.RegisterValueChangedCallback(_ => ClearTerrainPreview());
            area.RegisterValueChangedCallback(change =>
            {
                ClearTerrainPreview();
                bool custom = area.index == 3;
                customWidth.style.display = custom ? DisplayStyle.Flex : DisplayStyle.None;
                if (!custom) polygonVertices.value = string.Empty;
            });
            worldPanel.Add(new Label("This fictional world grants no property rights.")
            {
                style = { whiteSpace = WhiteSpace.Normal }
            });
            fictionalWorldAcknowledgment = new Toggle { text = "I understand" };
            worldPanel.Add(fictionalWorldAcknowledgment);
            requestTerrain = LocalizedText(new Button(SubmitWorld), "Request terrain", "Solicitar terreno");
            worldPanel.Add(requestTerrain);
            cancelTerrain = new Button(CancelTerrain) { text = "Cancel terrain request" };
            cancelTerrain.style.display = DisplayStyle.None;
            worldPanel.Add(cancelTerrain);
            deleteWorldPanel = new Foldout { text = "Delete generated world", value = false };
            deleteWorldPanel.Add(new Label("This permanently removes this terrain and its parcel ownership. Your farm progress stays on your account.")
                { style = { whiteSpace = WhiteSpace.Normal } });
            deleteWorldPanel.Add(new Button(() => StartCoroutine(DeleteWorld())) { text = "Permanently delete world" });
            worldPanel.Add(deleteWorldPanel);
            SetDeletableWorld(null);
            worldPanel.Add(new Button(() => StartCoroutine(RunWorld(null))) { text = "Check world" });
            worldStatus = new Label();
            worldStatus.style.whiteSpace = WhiteSpace.Normal;
            worldPanel.Add(worldStatus);
            savedWorldLocation = new Label { enableRichText = false };
            terrainSources = new Label { enableRichText = false };
            savedWorldLocation.style.whiteSpace = WhiteSpace.Normal;
            terrainSources.style.whiteSpace = WhiteSpace.Normal;
            worldPanel.Add(savedWorldLocation);
            worldPanel.Add(terrainSources);
            terrainOverview = new Label();
            terrainOverview.style.whiteSpace = WhiteSpace.Normal;
            worldPanel.Add(terrainOverview);
            BuildTerrainMinimap();
            BuildWorldParcelPanel();
        }

        private void SelectSanFrancisco()
        {
            if (busy) return;
            latitude.value = "37.7598";
            longitude.value = "-122.499";
            worldStatus.text = "San Francisco selected. Choose an area and request terrain.";
        }

        private void ToggleWorld()
        {
            if (busy) return;
            if (worldPanel.style.display.value == DisplayStyle.None)
            {
                worldPanel.style.display = DisplayStyle.Flex;
                StartCoroutine(RunWorld(null));
            }
            else
            {
                worldPanel.style.display = DisplayStyle.None;
                ClearTerrainView();
            }
        }

        private IEnumerator LoadRegionOptions()
        {
            if (busy || session?.SignedIn != true) yield break;
            busy = true;
            Render();
            regionOptions.Clear();
            regionStatus.text = "Loading terrain regions…";
            try
            {
                long code = 0;
                byte[] bytes = null;
                yield return WorldRequest("/v1/world/regions", null, (statusCode, body) =>
                {
                    code = statusCode;
                    bytes = body;
                });
                regionStatus.text = "Could not load terrain regions.";
                if (code != 200 || bytes == null) yield break;
                try
                {
                    var response = JObject.Parse(Encoding.UTF8.GetString(bytes));
                    if (response["regions"] is not JArray regions) yield break;
                    foreach (var entry in regions)
                    {
                        if (entry is not JObject region || region["center"] is not JObject center ||
                            region["label"]?.Type != JTokenType.String) continue;
                        double? lat = center.Value<double?>("latitude");
                        double? lon = center.Value<double?>("longitude");
                        if (!lat.HasValue || !lon.HasValue) continue;
                        string name = region.Value<string>("label");
                        var option = new Button(() =>
                        {
                            if (busy) return;
                            latitude.value = lat.Value.ToString("R", CultureInfo.InvariantCulture);
                            longitude.value = lon.Value.ToString("R", CultureInfo.InvariantCulture);
                            worldStatus.text = "Region selected. Preview the boundary to confirm coverage.";
                        }) { text = name, enableRichText = false, style = { whiteSpace = WhiteSpace.Normal } };
                        regionOptions.Add(option);
                    }
                    regionStatus.text = regionOptions.childCount > 0
                        ? "Select a region center." : "No region list is configured. Coordinates can still be entered.";
                }
                catch (JsonException) { }
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private void PollWorldGeneration()
        {
            if (!nextWorldCheck.HasValue || Time.realtimeSinceStartupAsDouble < nextWorldCheck.Value ||
                busy || pending != null || reloadRequired || session?.SignedIn != true ||
                worldPanel?.style.display.value != DisplayStyle.Flex) return;

            StartCoroutine(RunWorld(null, automatic: true));
        }

        private void SubmitWorld()
        {
            if (busy || reloadRequired || pending != null)
            {
                worldStatus.text = "Sync the farm before requesting terrain.";
                return;
            }
            if (!TryReadWorldArea(out double lat, out double lon, out int areaKm2, out int? sideMeters)) return;
            if (!fictionalWorldAcknowledgment.value)
            {
                worldStatus.text = "Acknowledge the fictional world notice before requesting terrain.";
                return;
            }
            if (!TryReadPolygon(sideMeters, out JArray boundary)) return;
            string key = FormattableString.Invariant($"{lat:R}/{lon:R}/{areaKm2}/{sideMeters}/{failedWorldRequestId}/{boundary?.ToString(Formatting.None)}");
            if (selectionKey != key)
            {
                selectionKey = key;
                selectionId = Guid.NewGuid();
            }
            var payload = new JObject
            {
                ["requestId"] = selectionId.ToString(),
                ["latitude"] = lat,
                ["longitude"] = lon,
                ["areaKm2"] = areaKm2,
            };
            if (sideMeters.HasValue) payload["sideMeters"] = sideMeters.Value;
            if (boundary != null) payload["boundary"] = boundary;
            if (failedWorldRequestId != null)
                payload["replaceFailedRequestId"] = failedWorldRequestId;
            StartCoroutine(RunWorld(payload.ToString(Formatting.None)));
        }

        private bool TryReadWorldWidth(out int sideMeters)
        {
            if (area.index != 3)
            {
                sideMeters = 1000 * (area.index + 1);
                return true;
            }
            if (int.TryParse(customWidth.value, NumberStyles.None, CultureInfo.InvariantCulture, out sideMeters) &&
                sideMeters >= 500 && sideMeters <= 3000) return true;

            worldStatus.text = "Enter a square width from 500 to 3000 metres.";
            return false;
        }

        private void AddCoordinateBoundary()
        {
            var boundary = new Foldout { text = "Set boundary from coordinates", value = false };
            var firstLatitude = new TextField("First corner latitude");
            var firstLongitude = new TextField("First corner longitude");
            var oppositeLatitude = new TextField("Opposite corner latitude");
            var oppositeLongitude = new TextField("Opposite corner longitude");
            boundary.Add(firstLatitude);
            boundary.Add(firstLongitude);
            boundary.Add(oppositeLatitude);
            boundary.Add(oppositeLongitude);
            boundary.Add(new Button(() =>
            {
                if (busy) return;
                if (!TryReadCoordinate(firstLatitude.value, firstLongitude.value, out double firstLat, out double firstLon) ||
                    !TryReadCoordinate(oppositeLatitude.value, oppositeLongitude.value, out double secondLat, out double secondLon))
                {
                    worldStatus.text = "Enter both corners as decimal coordinates within the supported range.";
                    return;
                }

                double centerLatitude = (firstLat + secondLat) / 2;
                double longitudeDelta = (secondLon - firstLon + 540) % 360 - 180;
                const double metresPerDegree = 111320;
                double northSouth = Math.Abs(secondLat - firstLat) * metresPerDegree;
                double eastWest = Math.Abs(longitudeDelta) * metresPerDegree * Math.Cos(centerLatitude * Math.PI / 180);
                int width = (int)Math.Round(Math.Max(northSouth, eastWest), MidpointRounding.AwayFromZero);
                if (width < 500 || width > 3000)
                {
                    worldStatus.text = "Choose corners 500–3000 metres apart along the longest side.";
                    return;
                }

                double centerLongitude = (firstLon + longitudeDelta / 2 + 540) % 360 - 180;
                ApplyWorldBoundary(centerLatitude, centerLongitude, width);
                worldStatus.text = $"Square boundary set to {width:N0} metres. Preview terrain before generating.";
            }) { text = "Use these corners" });
            worldPanel.Add(boundary);
        }

        private void ApplyWorldBoundary(double lat, double lon, int width)
        {
            polygonVertices.value = string.Empty;
            latitude.value = lat.ToString("R", CultureInfo.InvariantCulture);
            longitude.value = lon.ToString("R", CultureInfo.InvariantCulture);
            if (width <= 0) return;
            area.index = 3;
            customWidth.value = width.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryReadCoordinate(string latitudeText, string longitudeText, out double lat, out double lon)
        {
            bool validLatitude = double.TryParse(latitudeText, NumberStyles.Float, CultureInfo.InvariantCulture, out lat);
            bool validLongitude = double.TryParse(longitudeText, NumberStyles.Float, CultureInfo.InvariantCulture, out lon);
            return validLatitude && validLongitude && lat >= -80 && lat <= 80 && lon >= -180 && lon < 180;
        }

        private bool TryReadWorldArea(out double lat, out double lon, out int areaKm2, out int? sideMeters)
        {
            bool validCoordinates = TryReadCoordinate(latitude.value, longitude.value, out lat, out lon);
            areaKm2 = 0;
            sideMeters = null;
            if (!validCoordinates)
            {
                worldStatus.text = "Enter latitude from −80 to 80 and longitude from −180 to less than 180. Use a decimal point.";
                return false;
            }
            if (!TryReadWorldWidth(out int width)) return false;
            int axis = (width + 999) / 1000;
            areaKm2 = axis * axis;
            if (area.index == 3) sideMeters = width;
            return true;
        }

        private static string WorldAreaLabel(int tileCount, int? sideMeters) =>
            sideMeters.HasValue ? $"{sideMeters.Value * sideMeters.Value / 1_000_000.0:0.######} km²"
                : $"{tileCount} km²";

        private bool TryReadPolygon(int? width, out JArray boundary)
        {
            boundary = null;
            if (string.IsNullOrWhiteSpace(polygonVertices.value)) return true;
            string[] lines = polygonVertices.value.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (!width.HasValue || lines.Length < 3 || lines.Length > 24)
            {
                worldStatus.text = "Polygon boundaries require a custom width and 3–24 vertices.";
                return false;
            }

            var vertices = new JArray();
            foreach (string line in lines)
            {
                string[] pair = line.Split(',');
                if (pair.Length != 2 ||
                    !int.TryParse(pair[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int east) ||
                    !int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int north) ||
                    Math.Abs((long)east) * 2 > width.Value || Math.Abs((long)north) * 2 > width.Value)
                {
                    worldStatus.text = "Enter east,north coordinates in whole metres inside the selected custom width.";
                    return false;
                }
                vertices.Add(new JObject { ["east"] = east, ["north"] = north });
            }
            boundary = vertices;
            return true;
        }

        private IEnumerator PreviewWorld()
        {
            if (busy || session?.SignedIn != true || !TryReadWorldArea(out double lat, out double lon, out int areaKm2, out int? sideMeters))
                yield break;

            if (!TryReadPolygon(sideMeters, out JArray boundary)) yield break;
            var payload = new JObject { ["latitude"] = lat, ["longitude"] = lon, ["areaKm2"] = areaKm2 };
            if (sideMeters.HasValue) payload["sideMeters"] = sideMeters.Value;
            if (boundary != null) payload["boundary"] = boundary;
            busy = true;
            Render();
            ClearTerrainPreview();
            int previewVersion = reliefRequestVersion;
            terrainPreview.text = "Checking dataset coverage…";
            try
            {
                long status = 0;
                byte[] response = null;
                yield return WorldRequest("/v1/world/preview", payload.ToString(Formatting.None),
                    (code, body) => { status = code; response = body; });
                if (previewVersion != reliefRequestVersion) yield break;
                terrainPreview.text = status switch
                {
                    400 => "Use a simple polygon with at least 0.0625 km² and no overlapping edges.",
                    422 => "Elevation data does not cover this area. Try another location or a smaller area.",
                    429 => "Terrain preview is busy. Try again in a moment.",
                    _ => "Terrain preview is unavailable.",
                };
                if (status != 200 || response == null) yield break;

                try
                {
                    JObject result = JObject.Parse(Encoding.UTF8.GetString(response));
                    SetTerrainRelief(result["previewGrid"] as JObject);
                    var overview = TerrainPackage.ReadOverview(result["overview"] as JObject);
                    if (overview != null)
                    {
                        string source = (string)result["sourceId"];
                        int width = sideMeters ?? 1000 * (int)Math.Sqrt(areaKm2);
                        string site = TerrainPackage.ReadStarterSite(result["starterSite"] as JObject, width) != null
                            ? "Starter farm site found." : "No verified starter farm site found.";
                        terrainPreview.text = $"Terrain preview · {WorldAreaLabel(areaKm2, sideMeters)}\n{FormatTerrainOverview(overview)}\n{site}\nElevation data: {source}";
                        string geography = TerrainPackage.FormatGeography(result["geography"] as JObject);
                        if (!string.IsNullOrEmpty(geography)) terrainPreview.text += "\n" + geography;
                        string landCover = TerrainPackage.FormatLandCover(result["landCover"] as JObject);
                        if (!string.IsNullOrEmpty(landCover)) terrainPreview.text += "\n" + landCover;
                    }
                }
                catch (Exception error) when (error is JsonException || error is InvalidCastException ||
                                               error is FormatException || error is OverflowException) { }
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private void SetCancellableWorld(string requestId)
        {
            cancellableWorldRequestId = requestId;
            if (cancelTerrain != null)
                cancelTerrain.style.display = requestId == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void CancelTerrain()
        {
            if (busy || cancellableWorldRequestId == null) return;
            var body = new JObject { ["requestId"] = cancellableWorldRequestId };
            StartCoroutine(RunWorld(body.ToString(Formatting.None), cancellation: true));
        }

        private void SetDeletableWorld(string worldId)
        {
            if (deletableWorldId != worldId) deleteWorldPanel?.SetValueWithoutNotify(false);
            deletableWorldId = worldId;
            if (deleteWorldPanel != null)
                deleteWorldPanel.style.display = worldId == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private IEnumerator DeleteWorld()
        {
            if (busy || pending != null || session?.SignedIn != true || deletableWorldId == null) yield break;
            var payload = new JObject { ["worldId"] = deletableWorldId };
            busy = true;
            Render();
            worldStatus.text = "Deleting world…";
            try
            {
                long code = 0;
                yield return WorldRequest("/v1/world/delete", payload.ToString(Formatting.None), (status, _) => code = status);
                if (code != 204)
                {
                    worldStatus.text = "Could not confirm deletion. Check your world or retry.";
                    yield break;
                }
                ClearTerrainView();
                SetDeletableWorld(null);
                ResetWorldParcels();
                selectionKey = null;
                worldStatus.text = "World deleted. You can select another area.";
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private IEnumerator RunWorld(string payload, bool automatic = false, bool cancellation = false)
        {
            if (busy || session?.SignedIn != true) yield break;
            busy = true;
            bool tracking = nextWorldCheck.HasValue;
            nextWorldCheck = null;
            if (!automatic)
                worldStatus.text = cancellation ? "Cancelling terrain request…" :
                    payload == null ? "Checking world…" : "Requesting terrain…";
            Render();
            try
            {
                byte[] response = null;
                long code = 0;
                yield return WorldRequest(cancellation ? "/v1/world/cancel" : "/v1/world", payload, (statusCode, bytes) => { code = statusCode; response = bytes; });

                if (code == 404)
                {
                    failedWorldRequestId = null;
                    SetCancellableWorld(null);
                    SetDeletableWorld(null);
                    ClearTerrainView();
                    ResetWorldParcels();
                    worldParcelsPanel.style.display = DisplayStyle.None;
                    savedWorldLocation.text = string.Empty;
                    worldStatus.text = "No world selected. Enter the center of the pilot area.";
                    yield break;
                }

                if (code == 400)
                {
                    worldStatus.text = "The boundary is invalid. Preview the selection to check it.";
                    yield break;
                }
                if (code != 200 && code != 201 && code != 409)
                {
                    if (tracking && (payload == null || cancellation) && (code == 0 || code == 429 || code >= 500))
                    {
                        nextWorldCheck = Time.realtimeSinceStartupAsDouble + WorldRetrySeconds;
                        worldStatus.text = "Could not check terrain progress. Retrying automatically.";
                    }
                    else worldStatus.text = "Could not reach the world service. Try again.";
                    yield break;
                }

                JObject world;
                try
                {
                    var result = JObject.Parse(Encoding.UTF8.GetString(response));
                    world = code == 409 ? result["world"] as JObject : result;
                }
                catch (JsonException)
                {
                    world = null;
                }

                string worldState = (string)world?["status"];
                SetCancellableWorld((worldState == "queued" || worldState == "generating") &&
                    Guid.TryParse((string)world["requestId"], out Guid requestId) ? requestId.ToString() : null);
                string readyId = worldState == "ready" && Guid.TryParse((string)world["worldId"], out Guid worldId)
                    ? worldId.ToString() : null;
                if (deletableWorldId != readyId && terrainView != null) ClearTerrainView(clearDetails: false);
                SetDeletableWorld(readyId);
                failedWorldRequestId = worldState == "failed" && Guid.TryParse((string)world["requestId"], out Guid failedId)
                    ? failedId.ToString() : null;

                if (world?["latitude"] is JValue savedLatitude &&
                    world["longitude"] is JValue savedLongitude && world["areaKm2"] is JValue savedArea)
                {
                    string areaLabel = WorldAreaLabel(savedArea.Value<int>(), world.Value<int?>("sideMeters"));
                    savedWorldLocation.text = FormattableString.Invariant(
                        $"Saved area · {areaLabel} · {savedLatitude}, {savedLongitude}");
                }

                worldParcelsPanel.style.display = worldState == "ready" ? DisplayStyle.Flex : DisplayStyle.None;
                switch (worldState)
                {
                    case "queued":
                        nextWorldCheck = Time.realtimeSinceStartupAsDouble + WorldPollSeconds;
                        worldStatus.text = "Terrain request queued.";
                        break;
                    case "generating":
                        nextWorldCheck = Time.realtimeSinceStartupAsDouble + WorldPollSeconds;
                        worldStatus.text = "Generating terrain…";
                        break;
                    case "ready":
                        if (terrainView == null) yield return LoadTerrainView();
                        else worldStatus.text = "Terrain loaded.";
                        break;
                    case "failed":
                        worldStatus.text = (string)world["failureCode"] switch
                        {
                            "terrain_outside_coverage" => "Elevation data does not cover this area. Choose another location or a smaller area.",
                            "terrain_cancelled" => "Terrain request cancelled. Choose an area and request terrain when ready.",
                            _ => "Terrain generation failed. Request terrain again or choose another location."
                        };
                        break;
                    default:
                        worldStatus.text = "Could not read the world status. Try again.";
                        break;
                }
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private IEnumerator LoadTerrainView()
        {
            worldStatus.text = "Downloading terrain…";
            byte[] manifest = null;
            yield return DownloadTerrainAsset("manifest.json", bytes => manifest = bytes);

            if (manifest == null)
            {
                worldStatus.text = "Terrain files are unavailable. Check again.";
                yield break;
            }

            TerrainPackage package = null;
            try
            {
                package = TerrainPackage.Parse(Encoding.UTF8.GetString(manifest));
            }
            catch (Exception error) when (error is JsonException || error is IOException ||
                                           error is InvalidCastException || error is FormatException || error is OverflowException)
            {
                worldStatus.text = "The terrain manifest is invalid.";
            }
            if (package == null) yield break;
            terrainOverview.text = FormatTerrainOverview(package.Overview);
            if (!string.IsNullOrEmpty(package.LandCoverSummary))
                terrainOverview.text += "\n" + package.LandCoverSummary;

            var view = new GameObject("Pilot Terrain");
            terrainView = view;
            view.transform.SetParent(transform, false);
            terrainMeshLifetime = view.AddComponent<TerrainMeshLifetime>();
            float scale = 8f / package.SideMeters;
            view.transform.localScale = Vector3.one * scale;
            if (package.Overview != null)
                view.transform.position = Vector3.down *
                    (float)((package.Overview.MinElevation + package.Overview.MaxElevation) / 2 * scale);
            bool completed = false;
            try
            {
                EnableTerrainNavigation(package);
                int center = package.ChunksPerAxis / 2;
                bool focusFarm = hasTerrainCamera && package.FarmSite != null;
                Vector2Int? initialFocus = !focusFarm && hasTerrainCamera && package.Overview != null && package.ChunksPerAxis > 1
                    ? new Vector2Int(center, center) : (Vector2Int?)null;
                yield return StreamTerrainWindow(initialFocus, () => completed = true, focusFarm);
                if (!completed) yield break;
                var sources = new List<string>();
                if (!string.IsNullOrWhiteSpace(package.ElevationSource))
                    sources.Add($"Elevation: {package.ElevationSource}");
                if (!string.IsNullOrWhiteSpace(package.WaterSource))
                    sources.Add($"Water: {package.WaterSource}");
                if (!string.IsNullOrEmpty(package.GeographySummary)) sources.Add(package.GeographySummary);
                terrainSources.text = string.Join("\n", sources);
            }
            finally
            {
                if (!completed)
                {
                    ClearTerrainView(clearDetails: false);
                }
            }
        }

        private string FormatTerrainOverview(TerrainPackage.TerrainOverview overview)
        {
            if (overview == null) return string.Empty;

            var details = new List<string>
            {
                Translate($"Elevation range {overview.MinElevation:0.#}–{overview.MaxElevation:0.#} m", $"Rango de elevación {overview.MinElevation:0.#}–{overview.MaxElevation:0.#} m"),
            };
            if (overview.SteepLandPercent.HasValue)
            {
                string slopeLabel = overview.WaterPercent.HasValue ? Translate("Steep land", "Tierra con pendiente") : Translate("Steep terrain", "Terreno con pendiente");
                details.Add(Translate($"{slopeLabel} {overview.SteepLandPercent.Value:0.#}% (15% grade or higher)", $"{slopeLabel} {overview.SteepLandPercent.Value:0.#}% (pendiente del 15% o más)"));
            }
            if (overview.WaterPercent.HasValue)
                details.Add(Translate($"Estimated water coverage {overview.WaterPercent.Value:0.#}%", $"Cobertura estimada de agua {overview.WaterPercent.Value:0.#}%"));
            return string.Join("\n", details);
        }

        private JObject terrainDownloadLinks;

        private IEnumerator LoadTerrainDownloadLinks()
        {
            terrainDownloadLinks = null;
            yield return WorldRequest("/v1/world/terrain-links", null, (code, bytes) =>
            {
                if (code != 200) return;
                try
                {
                    terrainDownloadLinks = JObject.Parse(Encoding.UTF8.GetString(bytes))["assets"] as JObject;
                }
                catch (JsonException) { }
            });
        }

        private IEnumerator DownloadTerrainAsset(string filename, Action<byte[]> complete)
        {
            const int maxAttempts = 3;
            string progress = worldStatus.text;
            if (filename == "manifest.json") yield return LoadTerrainDownloadLinks();
            string path = terrainDownloadLinks?[filename]?.Type == JTokenType.String
                ? terrainDownloadLinks.Value<string>(filename) : null;
            string downloadUrl = null;
            if (path != null && System.Text.RegularExpressions.Regex.IsMatch(path, @"\A/v1/terrain-download/[A-Za-z0-9_.-]{1,204}\z"))
                downloadUrl = worldOrigin + path;
            else if (Uri.TryCreate(path, UriKind.Absolute, out Uri storageUrl) &&
                storageUrl.Scheme == Uri.UriSchemeHttps &&
                (storageUrl.Host == "storage.googleapis.com" ||
                    (storageUrl.GetLeftPart(UriPartial.Authority) == worldOrigin &&
                     storageUrl.AbsolutePath.StartsWith("/terrain/", StringComparison.Ordinal))) &&
                storageUrl.IsDefaultPort && storageUrl.UserInfo.Length == 0 && storageUrl.Fragment.Length == 0)
                downloadUrl = storageUrl.AbsoluteUri;
            if (downloadUrl != null)
            {
                using var request = UnityWebRequest.Get(downloadUrl);
                request.redirectLimit = 0;
                request.timeout = 8;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    complete(request.downloadHandler.data);
                    yield break;
                }
                terrainDownloadLinks = null;
            }

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                long statusCode = 0;
                byte[] asset = null;
                yield return WorldRequest("/v1/world/terrain/" + filename, null, (code, bytes) =>
                {
                    statusCode = code;
                    asset = bytes;
                });

                if (statusCode == 200)
                {
                    worldStatus.text = progress;
                    complete(asset);
                    yield break;
                }

                bool transient = statusCode == 0 || statusCode == 408 || statusCode == 429 ||
                    (statusCode >= 500 && statusCode <= 599);
                if (!transient || attempt == maxAttempts) yield break;

                worldStatus.text = $"{progress} Connection interrupted. Retrying…";
                yield return new WaitForSecondsRealtime(attempt);
            }
        }

        private IEnumerator WorldRequest(string path, string payload, Action<long, byte[]> complete)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                string token = null;
                yield return session.GetToken(attempt == 1, value => token = value);
                if (token == null) break;

                using var request = new UnityWebRequest(worldOrigin + path,
                    payload == null ? UnityWebRequest.kHttpVerbGET : UnityWebRequest.kHttpVerbPOST)
                {
                    downloadHandler = new DownloadHandlerBuffer(),
                    redirectLimit = 0,
                    timeout = 15,
                };
                request.SetRequestHeader("Authorization", "Bearer " + token);
                if (payload != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                yield return request.SendWebRequest();
                if (request.responseCode == 401 && attempt == 0) continue;
                complete(request.responseCode, request.downloadHandler.data ?? Array.Empty<byte>());
                yield break;
            }
            complete(401, Array.Empty<byte>());
        }

        private void ClearTerrainView(bool clearDetails = true)
        {
            nextWorldCheck = null;
            ClosePilotMap();
            ClearTerrainNavigation();
            if (clearDetails && savedWorldLocation != null) savedWorldLocation.text = string.Empty;
            terrainDownloadLinks = null;
            if (clearDetails && terrainSources != null) terrainSources.text = string.Empty;
            if (clearDetails && terrainPreview != null) ClearTerrainPreview();
            if (clearDetails && terrainOverview != null) terrainOverview.text = string.Empty;
            if (terrainView != null)
            {
                terrainView.SetActive(false);
                Destroy(terrainView);
            }
            terrainView = null;
            if (fixedFarm != null) fixedFarm.SetActive(true);
        }
    }
}
