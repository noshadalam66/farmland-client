using System.Collections.Generic;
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
            public readonly Bounds Bounds;
            public Mesh Mesh;
            public GameObject Instance;

            public TerrainTile(byte[] heights, byte[] water, Bounds bounds)
            {
                Heights = heights;
                Water = water;
                Bounds = bounds;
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
            if (plotCamera == null || !plotCamera.orthographic) return;

            navigationPackage = package;
            terrainCameraHome = plotCamera.transform.position;
            terrainCameraSize = plotCamera.orthographicSize;
            terrainMinimap.Add(new Label("Minimap · North at top"));
            terrainMinimap.Add(terrainNavigationStatus);
            terrainMinimap.Add(new Button(() => FocusTerrainTile(null)) { text = "Show whole world" });
            for (int y = 0; y < package.ChunksPerAxis; y++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                for (int x = 0; x < package.ChunksPerAxis; x++)
                {
                    var tile = new Vector2Int(x, y);
                    var button = new Button(() => FocusTerrainTile(tile)) { text = $"{y + 1}, {x + 1}" };
                    button.style.flexGrow = 1;
                    row.Add(button);
                }
                terrainMinimap.Add(row);
            }
            terrainMinimap.style.display = DisplayStyle.Flex;
            FocusTerrainTile(null);
        }

        private void FocusTerrainTile(Vector2Int? tile)
        {
            if (navigationPackage == null) return;

            focusedTile = tile;
            plotCamera.transform.position = terrainCameraHome;
            plotCamera.orthographicSize = terrainCameraSize;
            terrainCameraAspect = plotCamera.aspect;
            if (tile.HasValue)
            {
                Bounds bounds = terrainTiles[tile.Value].Bounds;
                plotCamera.transform.position += terrainView.transform.TransformPoint(bounds.center);
                float tileWidth = bounds.size.x * terrainView.transform.lossyScale.x;
                plotCamera.orthographicSize = Mathf.Min(terrainCameraSize,
                    tileWidth * Mathf.Max(0.85f, 0.75f / Mathf.Max(0.1f, terrainCameraAspect)));
            }
            UpdateVisibleTerrain();
        }

        private void RefreshTerrainNavigation()
        {
            if (navigationPackage != null && plotCamera != null && focusedTile.HasValue &&
                !Mathf.Approximately(plotCamera.aspect, terrainCameraAspect))
                FocusTerrainTile(focusedTile);
        }

        private void UpdateVisibleTerrain()
        {
            GeometryUtility.CalculateFrustumPlanes(plotCamera, terrainFrustum);
            int visibleCount = 0;
            var view = terrainView.transform;
            foreach (var entry in terrainTiles)
            {
                TerrainTile tile = entry.Value;
                var bounds = new Bounds(view.TransformPoint(tile.Bounds.center), Vector3.Scale(tile.Bounds.size, view.lossyScale));
                bounds.Expand(0.25f);
                bool visible = !focusedTile.HasValue || GeometryUtility.TestPlanesAABB(terrainFrustum, bounds);
                if (visible)
                {
                    visibleCount++;
                    if (tile.Instance == null)
                    {
                        var position = entry.Key;
                        AttachTerrainTile(position, tile,
                            navigationPackage.CreateChunk(position.x, position.y, tile.Heights, tile.Water));
                    }
                }
                else if (tile.Instance != null)
                {
                    tile.Instance.SetActive(false);
                    Destroy(tile.Instance);
                    terrainMeshLifetime.Remove(tile.Mesh);
                    tile.Instance = null;
                    tile.Mesh = null;
                }
            }

            string current = focusedTile.HasValue ? $"Tile {focusedTile.Value.y + 1}, {focusedTile.Value.x + 1}"
                : "World overview";
            terrainNavigationStatus.text = $"{current} · {visibleCount}/{terrainTiles.Count} tiles rendered";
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
            if (navigationPackage != null && plotCamera != null)
            {
                plotCamera.transform.position = terrainCameraHome;
                plotCamera.orthographicSize = terrainCameraSize;
            }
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
