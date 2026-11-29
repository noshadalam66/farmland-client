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
        private Label worldStatus;
        private Button requestTerrain;
        private Label savedWorldLocation;
        private Label terrainSources;
        private Label terrainOverview;
        private GameObject terrainView;
        private string selectionKey;
        private Guid selectionId;
        private string failedWorldRequestId;
        private const double WorldPollSeconds = 5;
        private const double WorldRetrySeconds = 15;
        private double? nextWorldCheck;

        private void BuildWorldControls()
        {
            if (fixedFarm == null || terrainMaterial == null) return;
            controls.Add(new Button(ToggleWorld) { text = "Pilot world" });
            worldPanel = new VisualElement();
            worldPanel.style.display = DisplayStyle.None;
            controls.Add(worldPanel);
            latitude = new TextField("Latitude");
            longitude = new TextField("Longitude");
            area = new DropdownField("Area (km²)", new List<string> { "1", "4", "9" }, 0);
            worldPanel.Add(latitude);
            worldPanel.Add(longitude);
            worldPanel.Add(area);
            worldPanel.Add(new Button(SelectSanFrancisco) { text = "Use San Francisco test area" });
            AddMapButton();
            requestTerrain = new Button(SubmitWorld) { text = "Request terrain" };
            worldPanel.Add(requestTerrain);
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
            if (!double.TryParse(latitude.value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) ||
                !double.TryParse(longitude.value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lon) ||
                !(lat >= -80 && lat <= 80 && lon >= -180 && lon < 180))
            {
                worldStatus.text = "Enter latitude from −80 to 80 and longitude from −180 to less than 180. Use a decimal point.";
                return;
            }
            int areaKm2 = int.Parse(area.value, CultureInfo.InvariantCulture);
            string key = FormattableString.Invariant($"{lat:R}/{lon:R}/{areaKm2}/{failedWorldRequestId}");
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
            if (failedWorldRequestId != null)
                payload["replaceFailedRequestId"] = failedWorldRequestId;
            StartCoroutine(RunWorld(payload.ToString(Formatting.None)));
        }

        private IEnumerator RunWorld(string payload, bool automatic = false)
        {
            if (busy || session?.SignedIn != true) yield break;
            busy = true;
            bool tracking = nextWorldCheck.HasValue;
            nextWorldCheck = null;
            if (!automatic)
                worldStatus.text = payload == null ? "Checking world…" : "Requesting terrain…";
            Render();
            try
            {
                byte[] response = null;
                long code = 0;
                yield return WorldRequest("/v1/world", payload, (statusCode, bytes) => { code = statusCode; response = bytes; });

                if (code == 404)
                {
                    failedWorldRequestId = null;
                    savedWorldLocation.text = string.Empty;
                    worldStatus.text = "No world selected. Enter the center of the pilot area.";
                    yield break;
                }

                if (code != 200 && code != 201 && code != 409)
                {
                    if (tracking && payload == null && (code == 0 || code == 429 || code >= 500))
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
                failedWorldRequestId = worldState == "failed" && Guid.TryParse((string)world["requestId"], out Guid failedId)
                    ? failedId.ToString() : null;

                if (world?["latitude"] is JValue savedLatitude &&
                    world["longitude"] is JValue savedLongitude && world["areaKm2"] is JValue savedArea)
                {
                    savedWorldLocation.text = FormattableString.Invariant(
                        $"Saved area · {savedArea} km² · {savedLatitude}, {savedLongitude}");
                }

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
                        worldStatus.text = (string)world["failureCode"] == "terrain_outside_coverage"
                            ? "Elevation data does not cover this area. Choose another location or a smaller area."
                            : "Terrain generation failed. Request terrain again or choose another location.";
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
            ShowTerrainOverview(package.Overview);

            var view = new GameObject("Pilot Terrain");
            terrainView = view;
            view.transform.SetParent(transform, false);
            var meshes = view.AddComponent<TerrainMeshLifetime>();
            float scale = 8f / (1000f * package.ChunksPerAxis);
            view.transform.localScale = Vector3.one * scale;
            Bounds bounds = default;
            bool completed = false;
            try
            {
                for (int y = 0; y < package.ChunksPerAxis; y++)
                {
                    for (int x = 0; x < package.ChunksPerAxis; x++)
                    {
                        int tileNumber = y * package.ChunksPerAxis + x + 1;
                        int tileCount = package.ChunksPerAxis * package.ChunksPerAxis;
                        worldStatus.text = $"Downloading terrain tile {tileNumber} of {tileCount}…";
                        byte[] chunk = null;
                        string filename = TerrainPackage.ChunkFilename(x, y);
                        yield return DownloadTerrainAsset(filename, bytes => chunk = bytes);
                        byte[] water = null;
                        if (package.HasWaterMask && waterMaterial != null)
                        {
                            yield return DownloadTerrainAsset(TerrainPackage.WaterFilename(x, y), bytes => water = bytes);
                            if (water == null)
                            {
                                worldStatus.text = "A terrain water mask is unavailable. Check again.";
                                yield break;
                            }
                        }

                        Mesh mesh = null;
                        try
                        {
                            mesh = package.CreateChunk(x, y, chunk, water);
                        }
                        catch (InvalidDataException)
                        {
                            worldStatus.text = "A terrain chunk is missing or invalid. Check again.";
                        }
                        if (mesh == null) yield break;

                        meshes.Add(mesh);
                        var tile = new GameObject(filename, typeof(MeshRenderer), typeof(MeshFilter));
                        tile.transform.SetParent(view.transform, false);
                        tile.GetComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = tile.GetComponent<MeshRenderer>();
                        if (water == null) renderer.sharedMaterial = terrainMaterial;
                        else renderer.sharedMaterials = new[] { terrainMaterial, waterMaterial };

                        if (tileNumber == 1)
                        {
                            bounds = mesh.bounds;
                            fixedFarm.SetActive(false);
                        }
                        else bounds.Encapsulate(mesh.bounds);
                        view.transform.position = Vector3.down * (bounds.center.y * scale);
                    }
                }

                completed = true;
                worldStatus.text = "Terrain loaded.";
                var sources = new List<string>();
                if (!string.IsNullOrWhiteSpace(package.ElevationSource))
                    sources.Add($"Elevation: {package.ElevationSource}");
                if (!string.IsNullOrWhiteSpace(package.WaterSource))
                    sources.Add($"Water: {package.WaterSource}");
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

        private void ShowTerrainOverview(TerrainPackage.TerrainOverview overview)
        {
            terrainOverview.text = string.Empty;
            if (overview == null) return;

            var details = new List<string>
            {
                $"Elevation range {overview.MinElevation:0.#}–{overview.MaxElevation:0.#} m",
            };
            if (overview.SteepLandPercent.HasValue)
            {
                string slopeLabel = overview.WaterPercent.HasValue ? "Steep land" : "Steep terrain";
                details.Add($"{slopeLabel} {overview.SteepLandPercent.Value:0.#}% (15% grade or higher)");
            }
            if (overview.WaterPercent.HasValue)
                details.Add($"Estimated water coverage {overview.WaterPercent.Value:0.#}%");
            terrainOverview.text = string.Join("\n", details);
        }

        private IEnumerator DownloadTerrainAsset(string filename, Action<byte[]> complete)
        {
            const int maxAttempts = 3;
            string progress = worldStatus.text;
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
            if (clearDetails && savedWorldLocation != null) savedWorldLocation.text = string.Empty;
            if (clearDetails && terrainSources != null) terrainSources.text = string.Empty;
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
