using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FarmLand.Empire.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private sealed class TerrainTile
        {
            public readonly byte[] Heights;
            public readonly byte[] Water;
            public Mesh Mesh;
            public GameObject Instance;

            public TerrainTile(byte[] heights, byte[] water)
            {
                Heights = heights;
                Water = water;
            }
        }

        private readonly Dictionary<Vector2Int, TerrainTile> terrainTiles = new Dictionary<Vector2Int, TerrainTile>();
        private VisualElement terrainMinimap;
        private Label terrainNavigationStatus;
        private TerrainPackage navigationPackage;
        private TerrainMeshLifetime terrainMeshLifetime;
        private Vector3 terrainCameraHome;
        private float terrainCameraSize;
        private Vector2Int? focusedTile;
        private float terrainCameraAspect;
        private bool hasTerrainCamera;
        private bool terrainWindowReady;
        private bool focusedFarm;
        private bool farmPlacedOnTerrain;
        private GameObject terrainFarmFoundation;
        private Vector3 originalFarmPosition;
        private Vector3 originalFarmScale;
        private readonly Plane[] terrainFrustum = new Plane[6];

        private void BuildTerrainMinimap()
        {
            terrainNavigationStatus = new Label();
            terrainNavigationStatus.style.whiteSpace = WhiteSpace.Normal;
            terrainMinimap = new VisualElement();
            terrainMinimap.style.display = DisplayStyle.None;
            worldPanel.Add(terrainMinimap);
        }

        private void EnableTerrainNavigation(TerrainPackage package)
        {
            navigationPackage = package;
            hasTerrainCamera = plotCamera != null && plotCamera.orthographic;
            if (!hasTerrainCamera) return;
            terrainCameraHome = plotCamera.transform.position;
            terrainCameraSize = plotCamera.orthographicSize;
            terrainMinimap.Add(new Label("Minimap · North at top"));
            terrainMinimap.Add(terrainNavigationStatus);
            if (package.FarmSite != null)
                terrainMinimap.Add(new Button(() => StartCoroutine(NavigateTerrain(null, focusFarm: true))) { text = "Focus farm" });
            terrainMinimap.Add(new Button(() => StartCoroutine(NavigateTerrain(null))) { text = "Show whole world" });
            for (int y = 0; y < package.ChunksPerAxis; y++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                for (int x = 0; x < package.ChunksPerAxis; x++)
                {
                    var tile = new Vector2Int(x, y);
                    var button = new Button(() => StartCoroutine(NavigateTerrain(tile))) { text = $"{y + 1}, {x + 1}" };
                    button.style.flexGrow = 1;
                    row.Add(button);
                }
                terrainMinimap.Add(row);
            }
            terrainMinimap.style.display = DisplayStyle.Flex;

        }

        private IEnumerator NavigateTerrain(Vector2Int? tile, bool focusFarm = false)
        {
            if (busy || session?.SignedIn != true || navigationPackage == null) yield break;
            busy = true;
            Render();
            try
            {
                yield return StreamTerrainWindow(tile, focusFarm: focusFarm);
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private void RefreshTerrainNavigation()
        {
            if (!busy && navigationPackage != null && hasTerrainCamera && plotCamera != null && (focusedTile.HasValue || focusedFarm) &&
                !Mathf.Approximately(plotCamera.aspect, terrainCameraAspect))
                StartCoroutine(NavigateTerrain(focusedTile, focusedFarm));
        }

        private Bounds TerrainTileEnvelope(Vector2Int tile)
        {
            float width = navigationPackage.TileWidthMeters;
            float halfExtent = navigationPackage.SideMeters / 2f;
            var overview = navigationPackage.GetTileOverview(tile.x, tile.y) ?? navigationPackage.Overview;
            float minHeight = (float)(overview?.MinElevation ?? 0) - 1;
            float maxHeight = (float)(overview?.MaxElevation ?? 0) + 1;
            var center = new Vector3((tile.x + 0.5f) * width - halfExtent,
                (minHeight + maxHeight) / 2, halfExtent - (tile.y + 0.5f) * width);
            var size = new Vector3(width, maxHeight - minHeight, width);
            var view = terrainView.transform;
            return new Bounds(view.TransformPoint(center), Vector3.Scale(size, view.lossyScale));
        }

        private IEnumerator StreamTerrainWindow(Vector2Int? focus, Action loaded = null, bool focusFarm = false)
        {
            float aspect = hasTerrainCamera ? plotCamera.aspect : 1;
            Vector3 position = terrainCameraHome;
            float size = terrainCameraSize;
            if (focus.HasValue)
            {
                Bounds bounds = TerrainTileEnvelope(focus.Value);
                position += bounds.center;
                size = Mathf.Min(terrainCameraSize, bounds.size.x * 0.48f);
            }

            if (focusFarm)
            {
                position += TerrainFarmPosition();
                size = Mathf.Min(terrainCameraSize, terrainCameraSize * TerrainFarmScale() / Mathf.Min(1, Mathf.Max(0.1f, aspect)));
            }

            bool selectVisible = (focus.HasValue || focusFarm) && navigationPackage.Overview != null;
            if (selectVisible)
            {
                Vector3 originalPosition = plotCamera.transform.position;
                float originalSize = plotCamera.orthographicSize;
                plotCamera.transform.position = position;
                plotCamera.orthographicSize = size;
                GeometryUtility.CalculateFrustumPlanes(plotCamera, terrainFrustum);
                plotCamera.transform.position = originalPosition;
                plotCamera.orthographicSize = originalSize;
            }

            var wanted = new List<Vector2Int>();
            if (focus.HasValue) wanted.Add(focus.Value);
            int axis = navigationPackage.ChunksPerAxis;
            if (focusFarm)
            {
                Vector3 site = navigationPackage.FarmSite.PositionMeters;
                float halfWidth = navigationPackage.SideMeters / 2f;
                float tileWidth = navigationPackage.TileWidthMeters;
                wanted.Add(new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((site.x + halfWidth) / tileWidth), 0, axis - 1),
                    Mathf.Clamp(Mathf.FloorToInt((halfWidth - site.z) / tileWidth), 0, axis - 1)));
            }
            for (int y = 0; y < axis; y++)
            for (int x = 0; x < axis; x++)
            {
                var tile = new Vector2Int(x, y);
                if (wanted.Contains(tile)) continue;
                Bounds envelope = TerrainTileEnvelope(tile);
                envelope.Expand(0.25f);
                if (!selectVisible || GeometryUtility.TestPlanesAABB(terrainFrustum, envelope))
                    wanted.Add(tile);
            }

            foreach (var tile in wanted)
            {
                if (terrainTiles.ContainsKey(tile)) continue;
                worldStatus.text = $"Downloading terrain tile {tile.y + 1}, {tile.x + 1}…";
                yield return CacheTerrainTile(tile);
                if (!terrainTiles.ContainsKey(tile))
                {
                    // Avoid repeated auto-retries if a layout change occurred during the failed download.
                    terrainCameraAspect = aspect;
                    foreach (var cached in terrainTiles.Values)
                        if (cached.Instance != null && !cached.Instance.activeSelf) ReleaseTerrainTile(cached);
                    yield break;
                }
            }

            if (!terrainWindowReady && navigationPackage.Overview == null)
            {
                Bounds combined = terrainTiles[wanted[0]].Mesh.bounds;
                foreach (var tile in wanted) combined.Encapsulate(terrainTiles[tile].Mesh.bounds);
                terrainView.transform.position = Vector3.down * (combined.center.y * terrainView.transform.localScale.y);
            }

            if (hasTerrainCamera)
            {
                plotCamera.transform.position = position;
                plotCamera.orthographicSize = size;
            }
            focusedTile = focus;
            focusedFarm = focusFarm;
            terrainCameraAspect = aspect;

            foreach (var entry in terrainTiles)
            {
                TerrainTile tile = entry.Value;
                if (wanted.Contains(entry.Key))
                {
                    if (tile.Instance == null)
                        AttachTerrainTile(entry.Key, tile,
                            navigationPackage.CreateChunk(entry.Key.x, entry.Key.y, tile.Heights, tile.Water));
                    tile.Instance.SetActive(true);
                }
                else if (tile.Instance != null)
                {
                    ReleaseTerrainTile(tile);
                }
            }

            string current = focusFarm ? "Starter farm" : focus.HasValue ? $"Tile {focus.Value.y + 1}, {focus.Value.x + 1}" : "World overview";
            terrainNavigationStatus.text = $"{current} · {wanted.Count}/{axis * axis} tiles rendered";
            if (focus.HasValue)
            {
                var overview = navigationPackage.GetTileOverview(focus.Value.x, focus.Value.y);
                if (overview != null) terrainNavigationStatus.text += "\n" + FormatTerrainOverview(overview);
            }
            PlaceFarmOnTerrain();
            worldStatus.text = "Terrain loaded.";
            terrainWindowReady = true;
            loaded?.Invoke();
        }

        private float TerrainFarmScale() =>
            navigationPackage.FarmSite.FootprintMeters * terrainView.transform.lossyScale.x / 12f;

        private Vector3 TerrainFarmPosition()
        {
            // Clear the highest sample within the reserved footprint, including the raised farm slab.
            Vector3 site = navigationPackage.FarmSite.PositionMeters;
            site.y += navigationPackage.FarmSite.FootprintMeters * 0.02f;
            return terrainView.transform.TransformPoint(site);
        }

        private void PlaceFarmOnTerrain()
        {
            if (navigationPackage.FarmSite == null)
            {
                fixedFarm.SetActive(false);
                return;
            }
            if (!farmPlacedOnTerrain)
            {
                originalFarmPosition = fixedFarm.transform.localPosition;
                originalFarmScale = fixedFarm.transform.localScale;
                fixedFarm.transform.position = TerrainFarmPosition();
                fixedFarm.transform.localScale = originalFarmScale * TerrainFarmScale();

                terrainFarmFoundation = GameObject.CreatePrimitive(PrimitiveType.Cube);
                terrainFarmFoundation.name = "Starter farm foundation";
                terrainFarmFoundation.transform.SetParent(fixedFarm.transform, false);
                terrainFarmFoundation.transform.localPosition = new Vector3(0, -1.05f, 0);
                terrainFarmFoundation.transform.localScale = new Vector3(7.95f, 1.7f, 7.95f);
                terrainFarmFoundation.GetComponent<Renderer>().sharedMaterial = terrainMaterial;
                Destroy(terrainFarmFoundation.GetComponent<Collider>());
                farmPlacedOnTerrain = true;
            }
            fixedFarm.SetActive(true);
        }

        private IEnumerator CacheTerrainTile(Vector2Int position)
        {
            byte[] heights = null;
            byte[] water = null;
            yield return DownloadTerrainAsset(TerrainPackage.ChunkFilename(position.x, position.y), bytes => heights = bytes);
            if (heights == null)
            {
                worldStatus.text = "A terrain tile is unavailable. Choose the view again to retry.";
                yield break;
            }
            if (navigationPackage.HasWaterMask && waterMaterial != null)
            {
                yield return DownloadTerrainAsset(TerrainPackage.WaterFilename(position.x, position.y), bytes => water = bytes);
                if (water == null)
                {
                    worldStatus.text = "A terrain water mask is unavailable. Choose the view again to retry.";
                    yield break;
                }
            }

            try
            {
                Mesh validated = navigationPackage.CreateChunk(position.x, position.y, heights, water);
                var tile = new TerrainTile(heights, water);
                terrainTiles.Add(position, tile);
                AttachTerrainTile(position, tile, validated);
                tile.Instance.SetActive(false);
            }
            catch (InvalidDataException)
            {
                worldStatus.text = "A terrain tile is invalid. Choose the view again to retry.";
            }
        }

        private void ReleaseTerrainTile(TerrainTile tile)
        {
            tile.Instance.SetActive(false);
            Destroy(tile.Instance);
            terrainMeshLifetime.Remove(tile.Mesh);
            tile.Instance = null;
            tile.Mesh = null;
        }

        private void AttachTerrainTile(Vector2Int position, TerrainTile tile, Mesh mesh)
        {
            terrainMeshLifetime.Add(mesh);
            tile.Mesh = mesh;
            tile.Instance = new GameObject(TerrainPackage.ChunkFilename(position.x, position.y),
                typeof(MeshRenderer), typeof(MeshFilter));
            tile.Instance.transform.SetParent(terrainView.transform, false);
            tile.Instance.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tile.Instance.GetComponent<MeshRenderer>();
            if (tile.Water == null) renderer.sharedMaterial = terrainMaterial;
            else renderer.sharedMaterials = new[] { terrainMaterial, waterMaterial };
        }

        private void ClearTerrainNavigation()
        {
            if (hasTerrainCamera && plotCamera != null)
            {
                plotCamera.transform.position = terrainCameraHome;
                plotCamera.orthographicSize = terrainCameraSize;
            }
            if (farmPlacedOnTerrain && fixedFarm != null)
            {
                fixedFarm.transform.localPosition = originalFarmPosition;
                fixedFarm.transform.localScale = originalFarmScale;
            }
            if (terrainFarmFoundation != null)
            {
                terrainFarmFoundation.SetActive(false);
                Destroy(terrainFarmFoundation);
                terrainFarmFoundation = null;
            }
            farmPlacedOnTerrain = false;
            focusedFarm = false;
            hasTerrainCamera = false;
            terrainWindowReady = false;
            navigationPackage = null;
            focusedTile = null;
            terrainMeshLifetime = null;
            terrainTiles.Clear();
            if (terrainMinimap == null) return;
            terrainMinimap.Clear();
            terrainMinimap.style.display = DisplayStyle.None;
        }
    }
}
