using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FarmLand.Empire.World
{
    public sealed class TerrainPackage
    {
        private const int Samples = 33;
        private readonly int chunksPerAxis;
        private readonly Vector2[] boundary;
        private readonly Dictionary<string, string> checksums;
        private readonly Dictionary<(int, int), TerrainOverview> tileOverviews;

        private TerrainPackage(int chunksPerAxis, int sideMeters, bool hasWaterMask, string elevationSource, string waterSource, TerrainOverview overview, StarterSite site, Dictionary<string, string> checksums, string geographySummary, Dictionary<(int, int), TerrainOverview> tileOverviews, string landCoverSummary, Vector2[] boundary)
        {
            this.chunksPerAxis = chunksPerAxis;
            this.boundary = boundary;
            SideMeters = sideMeters;
            HasWaterMask = hasWaterMask;
            ElevationSource = elevationSource;
            WaterSource = waterSource;
            Overview = overview;
            FarmSite = site;
            this.checksums = checksums;
            GeographySummary = geographySummary;
            LandCoverSummary = landCoverSummary;
            this.tileOverviews = tileOverviews;
        }

        public int ChunksPerAxis => chunksPerAxis;
        public int SideMeters { get; }
        public float TileWidthMeters => (float)SideMeters / ChunksPerAxis;
        public bool HasWaterMask { get; }
        public string ElevationSource { get; }
        public string WaterSource { get; }
        public string GeographySummary { get; }
        public string LandCoverSummary { get; }
        public TerrainOverview Overview { get; }
        public StarterSite FarmSite { get; }

        public sealed class StarterSite
        {
            public Vector3 PositionMeters { get; }
            public float FootprintMeters { get; }

            internal StarterSite(Vector3 positionMeters, float footprintMeters)
            {
                PositionMeters = positionMeters;
                FootprintMeters = footprintMeters;
            }
        }

        public sealed class TerrainOverview
        {
            public double MinElevation { get; }
            public double MaxElevation { get; }
            public double? SteepLandPercent { get; }
            public double? WaterPercent { get; }

            internal TerrainOverview(double minElevation, double maxElevation, double? steepLandPercent, double? waterPercent)
            {
                MinElevation = minElevation;
                MaxElevation = maxElevation;
                SteepLandPercent = steepLandPercent;
                WaterPercent = waterPercent;
            }
        }

        public static TerrainPackage Parse(string json)
        {
            JObject manifest = JObject.Parse(json);
            int area = manifest.Value<int?>("areaKm2") ?? 0;
            int axis = area switch { 1 => 1, 4 => 2, 9 => 3, _ => 0 };
            JToken sideToken = manifest["sideMeters"];
            int sideMeters = sideToken == null ? axis * 1000
                : sideToken.Type == JTokenType.Integer ? sideToken.Value<int>() : 0;
            double expectedSpacing = axis > 0 ? (double)sideMeters / (axis * (Samples - 1)) : 0;
            if (axis == 0 || sideMeters < 500 || sideMeters > 3000 || (sideMeters + 999) / 1000 != axis || manifest.Value<int?>("version") != 1 ||
                manifest.Value<int?>("samplesPerChunkAxis") != Samples ||
                manifest.Value<double?>("sampleSpacingMeters") != expectedSpacing ||
                manifest.Value<string>("encoding") != "float32-le" ||
                manifest["chunks"] is not JArray chunks || chunks.Count != area)
                throw new InvalidDataException("Unsupported terrain manifest.");

            JToken water = manifest["waterMask"];
            bool hasWaterMask = water != null;
            if (hasWaterMask && (water is not JObject mask ||
                                 mask.Value<string>("encoding") != "uint8" ||
                                 mask.Value<int?>("waterValue") != 1))
                throw new InvalidDataException("Unsupported terrain water mask.");

            var seen = new HashSet<(int, int)>();
            var checksums = new Dictionary<string, string>();
            var tileOverviews = new Dictionary<(int, int), TerrainOverview>();
            foreach (JToken entry in chunks)
            {
                if (entry is not JObject chunk)
                    throw new InvalidDataException("Invalid terrain chunk entry.");

                int x = chunk.Value<int?>("x") ?? -1;
                int y = chunk.Value<int?>("y") ?? -1;
                if (x < 0 || y < 0 || x >= axis || y >= axis || !seen.Add((x, y)) ||
                    chunk.Value<string>("file") != ChunkFilename(x, y) ||
                    (hasWaterMask && chunk.Value<string>("waterFile") != WaterFilename(x, y)))
                    throw new InvalidDataException("Invalid terrain chunk coordinates or filename.");
                TerrainOverview tileOverview = ReadOverview(chunk["overview"] as JObject);
                if (tileOverview != null) tileOverviews.Add((x, y), tileOverview);
                ReadChecksum(checksums, ChunkFilename(x, y), chunk["sha256"]);
                if (hasWaterMask)
                    ReadChecksum(checksums, WaterFilename(x, y), chunk["waterSha256"]);
            }
            return new TerrainPackage(axis, sideMeters, hasWaterMask,
                manifest.Value<string>("sourceId"), (water as JObject)?.Value<string>("sourceId"),
                ReadOverview(manifest["overview"] as JObject),
                hasWaterMask ? ReadStarterSite(manifest["starterSite"] as JObject, sideMeters) : null, checksums, FormatGeography(manifest["geography"] as JObject), tileOverviews, FormatLandCover(manifest["landCover"] as JObject), ReadBoundary(manifest["boundary"], sideMeters));
        }

        public TerrainOverview GetTileOverview(int x, int y) =>
            tileOverviews.TryGetValue((x, y), out var overview) ? overview : null;

        internal static string FormatLandCover(JObject landCover)
        {
            if (landCover?["classes"] is not JArray classes) return string.Empty;

            var parts = new List<string>();
            foreach (JToken entry in classes)
            {
                if (entry is not JObject category || category["label"]?.Type != JTokenType.String) continue;
                double? percent = ReadPercent(category["percent"]);
                if (percent.HasValue) parts.Add($"{category.Value<string>("label")} {percent.Value:0.#}%");
                if (parts.Count == 3) break;
            }

            double? coverage = ReadPercent(landCover["coveragePercent"]);
            if (!coverage.HasValue) return string.Empty;
            string summary = $"Land-cover samples classified: {coverage.Value:0.#}%";
            return parts.Count == 0 ? summary : summary + "\n" + string.Join(" · ", parts);
        }

        internal static string FormatGeography(JObject geography)
        {
            if (geography == null) return string.Empty;
            var lines = new List<string>();
            if (geography["label"] is JValue label && label.Type == JTokenType.String)
                lines.Add(label.Value<string>());
            if (geography["biome"]?.Type == JTokenType.String)
                lines.Add($"Regional biome: {geography.Value<string>("biome")}");
            foreach (string layer in new[] { "elevation", "water", "roads", "landCover" })
            {
                if (geography[layer] is not JObject details ||
                    details["attribution"] is not JValue attribution || attribution.Type != JTokenType.String ||
                    details["license"] is not JValue license || license.Type != JTokenType.String) continue;
                string layerName = layer switch
                {
                    "water" => "Water",
                    "roads" => "Roads",
                    "landCover" => "Land cover",
                    _ => "Elevation",
                };
                string source = $"{layerName}: {attribution.Value<string>()} · {license.Value<string>()}";
                double? resolution = ReadFiniteNumber(details["resolutionMeters"]);
                if (resolution > 0) source += $" · {resolution.Value:0.##} m nominal";
                lines.Add(source);
            }
            if (geography["climate"] is JObject climate)
            {
                double? mean = ReadFiniteNumber(climate["annualMeanCelsius"]);
                double? precipitation = ReadFiniteNumber(climate["annualPrecipitationMm"]);
                if (mean.HasValue && precipitation.HasValue && precipitation.Value >= 0)
                    lines.Add($"Regional climate ({climate.Value<string>("period")}) · {mean.Value:0.#} °C mean · {precipitation.Value:0.#} mm per year\n{climate.Value<string>("station")} · {climate.Value<string>("sourceId")}");
            }
            if (geography["soil"] is JObject soil && soil["description"]?.Type == JTokenType.String)
            {
                double? lat = ReadFiniteNumber(soil["referenceLatitude"]);
                double? lon = ReadFiniteNumber(soil["referenceLongitude"]);
                if (lat.HasValue && lon.HasValue)
                    lines.Add($"Pilot soil reference ({lat.Value:0.####}, {lon.Value:0.####}) · {soil.Value<string>("description")} · {soil.Value<string>("sourceId")}");
            }
            return string.Join("\n", lines);
        }

        private static void ReadChecksum(Dictionary<string, string> checksums, string filename, JToken token)
        {
            if (token == null) return;
            if (token.Type != JTokenType.String || !Regex.IsMatch(token.Value<string>(), @"\A[0-9a-f]{64}\z"))
                throw new InvalidDataException("Invalid terrain checksum.");
            checksums.Add(filename, token.Value<string>());
        }

        private void VerifyChecksum(string filename, byte[] contents)
        {
            if (!checksums.TryGetValue(filename, out string expected)) return;

            using var sha256 = SHA256.Create();
            string actual = BitConverter.ToString(sha256.ComputeHash(contents)).Replace("-", "");
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Terrain asset checksum does not match the manifest.");
        }

        internal static StarterSite ReadStarterSite(JObject site, int sideMeters)
        {
            if (site == null) return null;

            double? east = ReadFiniteNumber(site["eastMeters"]);
            double? north = ReadFiniteNumber(site["northMeters"]);
            double? height = ReadFiniteNumber(site["elevationMeters"]);
            double? width = ReadFiniteNumber(site["footprintMeters"]);
            if (!east.HasValue || !north.HasValue || !height.HasValue || !width.HasValue ||
                width.Value <= 0 || Math.Abs(height.Value) > 20000 ||
                Math.Abs(east.Value) + width.Value / 2 > sideMeters / 2.0 ||
                Math.Abs(north.Value) + width.Value / 2 > sideMeters / 2.0) return null;

            return new StarterSite(new Vector3((float)east.Value, (float)height.Value, (float)north.Value),
                (float)width.Value);
        }

        internal static TerrainOverview ReadOverview(JObject overview)
        {
            if (overview == null) return null;

            double? min = ReadFiniteNumber(overview["minElevationMeters"]);
            double? max = ReadFiniteNumber(overview["maxElevationMeters"]);
            if (!min.HasValue || !max.HasValue || min.Value > max.Value) return null;

            return new TerrainOverview(min.Value, max.Value,
                ReadPercent(overview["steepLandPercent"]), ReadPercent(overview["waterPercent"]));
        }

        private static double? ReadFiniteNumber(JToken token)
        {
            if (token == null || (token.Type != JTokenType.Float && token.Type != JTokenType.Integer)) return null;
            double value = token.Value<double>();
            return double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;
        }

        private static double? ReadPercent(JToken token)
        {
            double? value = ReadFiniteNumber(token);
            return value >= 0 && value <= 100 ? value : null;
        }

        public static string ChunkFilename(int x, int y) => $"height-{x}-{y}.f32";

        public static string WaterFilename(int x, int y) => $"water-{x}-{y}.u8";

        public Mesh CreateChunk(int x, int y, byte[] contents, byte[] water = null)
        {
            if (x < 0 || y < 0 || x >= ChunksPerAxis || y >= ChunksPerAxis)
                throw new ArgumentOutOfRangeException(nameof(x), "Chunk is outside the world.");
            if (contents == null || contents.Length != Samples * Samples * sizeof(float))
                throw new InvalidDataException("The terrain chunk has an invalid byte count.");

            if (water != null && (!HasWaterMask || water.Length != Samples * Samples))
                throw new InvalidDataException("The terrain water mask has an invalid byte count.");

            VerifyChecksum(ChunkFilename(x, y), contents);
            if (water != null) VerifyChecksum(WaterFilename(x, y), water);

            var vertices = new Vector3[Samples * Samples];
            var uv = new Vector2[vertices.Length];
            int cells = Samples - 1;
            int worldCells = ChunksPerAxis * cells;
            float spacing = (float)SideMeters / worldCells;
            float halfWidth = SideMeters / 2f;
            for (int row = 0; row < Samples; row++)
            {
                int worldRow = y * cells + row;
                for (int column = 0; column < Samples; column++)
                {
                    int worldColumn = x * cells + column;
                    int index = row * Samples + column;
                    int bits = BinaryPrimitives.ReadInt32LittleEndian(contents.AsSpan(index * sizeof(float), sizeof(float)));
                    float height = BitConverter.Int32BitsToSingle(bits);
                    if (water != null && water[index] > 1)
                        throw new InvalidDataException("The terrain water mask contains an invalid value.");
                    if (float.IsNaN(height) || float.IsInfinity(height))
                        throw new InvalidDataException("The terrain chunk contains an invalid height.");

                    vertices[index] = new Vector3(worldColumn * spacing - halfWidth, height, halfWidth - worldRow * spacing);
                    uv[index] = new Vector2((float)worldColumn / worldCells, 1f - (float)worldRow / worldCells);
                }
            }

            var landTriangles = new List<int>(cells * cells * 6);
            var waterTriangles = water == null ? null : new List<int>();
            for (int row = 0; row < cells; row++)
            {
                for (int column = 0; column < cells; column++)
                {
                    int northwest = row * Samples + column;
                    int northeast = northwest + 1;
                    int southwest = northwest + Samples;
                    int southeast = southwest + 1;
                    if (TriangleInBoundary(vertices[northwest], vertices[northeast], vertices[southwest]))
                        AddTriangle(northwest, northeast, southwest, water, landTriangles, waterTriangles);
                    if (TriangleInBoundary(vertices[northeast], vertices[southeast], vertices[southwest]))
                        AddTriangle(northeast, southeast, southwest, water, landTriangles, waterTriangles);
                }
            }

            var mesh = new Mesh
            {
                name = ChunkFilename(x, y),
                vertices = vertices,
                uv = uv,
            };
            mesh.subMeshCount = water == null ? 1 : 2;
            mesh.SetTriangles(landTriangles, 0, false);
            if (waterTriangles != null) mesh.SetTriangles(waterTriangles, 1, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector2[] ReadBoundary(JToken value, int sideMeters)
        {
            if (value == null || value.Type == JTokenType.Null) return null;
            if (value is not JArray points || points.Count < 3 || points.Count > 24)
                throw new InvalidDataException("The world polygon has an invalid vertex count.");
            var result = new Vector2[points.Count];
            for (int i = 0; i < result.Length; i++)
            {
                if (points[i] is not JObject point || point["east"]?.Type != JTokenType.Integer ||
                    point["north"]?.Type != JTokenType.Integer)
                    throw new InvalidDataException("The world polygon has an invalid vertex.");
                float east = point.Value<float>("east"), north = point.Value<float>("north");
                if (Mathf.Abs(east) > sideMeters / 2f || Mathf.Abs(north) > sideMeters / 2f)
                    throw new InvalidDataException("The world polygon extends outside the terrain grid.");
                result[i] = new Vector2(east, north);
            }
            return result;
        }

        private bool TriangleInBoundary(Vector3 a, Vector3 b, Vector3 c)
        {
            if (boundary == null) return true;
            Vector3 center = (a + b + c) / 3f;
            bool inside = false;
            for (int i = 0, previous = boundary.Length - 1; i < boundary.Length; previous = i++)
            {
                Vector2 first = boundary[i], second = boundary[previous];
                if ((first.y > center.z) != (second.y > center.z) &&
                    center.x < (second.x - first.x) * (center.z - first.y) / (second.y - first.y) + first.x)
                    inside = !inside;
            }
            return inside;
        }

        private static void AddTriangle(int a, int b, int c, byte[] water,
            List<int> landTriangles, List<int> waterTriangles)
        {
            List<int> triangles = water != null && water[a] + water[b] + water[c] >= 2
                ? waterTriangles
                : landTriangles;
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
    }
}
