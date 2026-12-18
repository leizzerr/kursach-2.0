using EvaVr.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Combat
{
    internal sealed class ArenaSnowCover : MonoBehaviour
    {
        private const float Extent = ArenaMovementBounds.PlazaLimit;
        private const int TileCount = 4;
        private const int CellsPerTile = 40;
        private const int Cells = TileCount * CellsPerTile;
        private const int Samples = Cells + 1;
        private const float Spacing = 2f * Extent / Cells;
        private const float PackedHeight = .043f;

        private static readonly Color FreshSnow = new Color(.69f, .77f, .87f);
        private static readonly Color PackedSnow = new Color(.32f, .39f, .50f);
        private static readonly Color PackedEdge = new Color(.19f, .25f, .34f);

        private readonly float[] _originalHeights = new float[Samples * Samples];
        private readonly float[] _heights = new float[Samples * Samples];
        private readonly float[] _packedEdges = new float[Samples * Samples];
        private readonly SnowTile[,] _tiles = new SnowTile[TileCount, TileCount];
        private MechLocomotion _mech;

        internal void Initialize(MechLocomotion mech, Material material)
        {
            _mech = mech;
            for (int row = 0; row <= Cells; row++)
                for (int col = 0; col <= Cells; col++)
                {
                    float x = col * Spacing - Extent;
                    float z = row * Spacing - Extent;
                    float patch = Mathf.PerlinNoise(x * .11f + 32f, z * .13f + 18f);
                    float grain = Mathf.PerlinNoise(x * .62f + 9f, z * .67f + 41f);
                    float texture = .83f * patch + .17f * grain;
                    float inset = Extent - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                    float verge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.75f, 3.75f, inset));
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .74f, inset));

                    // Break up the snow along the entrance where traffic brings slush onto the plaza.
                    float laneCenter = .55f * Mathf.Sin((z + Extent) * .17f);
                    float lane = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.72f, 3.45f, Mathf.Abs(x - laneCenter)))) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-16f, 0f, z)));
                    float cover = Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(.22f, .72f, texture + .18f * verge - .36f * lane));
                    float height = Mathf.Lerp(.005f, .17f + .085f * verge, cover * edge);
                    int vertex = row * Samples + col;
                    _originalHeights[vertex] = _heights[vertex] = height;
                }

            int[] triangles = BuildTileTriangles();
            for (int row = 0; row < TileCount; row++)
                for (int col = 0; col < TileCount; col++)
                {
                    var sector = new GameObject("Участок снега") { layer = gameObject.layer };
                    sector.transform.SetParent(transform, false);
                    var tile = new SnowTile();
                    _tiles[row, col] = tile;
                    sector.AddComponent<MeshFilter>().sharedMesh = tile.Mesh;
                    var renderer = sector.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    RefreshTile(row, col);
                    tile.Mesh.SetTriangles(triangles, 0);
                }
            _mech.Footstep += Compress;
        }

        private static int[] BuildTileTriangles()
        {
            int side = CellsPerTile + 1;
            var triangles = new int[CellsPerTile * CellsPerTile * 6];
            for (int row = 0; row < CellsPerTile; row++)
                for (int col = 0; col < CellsPerTile; col++)
                {
                    int vertex = row * side + col;
                    int triangle = (row * CellsPerTile + col) * 6;
                    triangles[triangle] = vertex;
                    triangles[triangle + 1] = vertex + side;
                    triangles[triangle + 2] = vertex + 1;
                    triangles[triangle + 3] = vertex + 1;
                    triangles[triangle + 4] = vertex + side;
                    triangles[triangle + 5] = vertex + side + 1;
                }
            return triangles;
        }

        private void RefreshTile(int tileRow, int tileCol)
        {
            var tile = _tiles[tileRow, tileCol];
            int i = 0;
            for (int row = tileRow * CellsPerTile; row <= (tileRow + 1) * CellsPerTile; row++)
                for (int col = tileCol * CellsPerTile; col <= (tileCol + 1) * CellsPerTile; col++)
                {
                    int vertex = row * Samples + col;
                    float y = _heights[vertex];
                    float original = _originalHeights[vertex];
                    float compaction = Mathf.InverseLerp(0f, Mathf.Max(.046f, original - PackedHeight), original - y);
                    tile.Vertices[i] = new Vector3(col * Spacing - Extent, y, row * Spacing - Extent);
                    Color snow = Color.Lerp(FreshSnow * Mathf.Lerp(.79f, 1f, Mathf.InverseLerp(.04f, .21f, original)),
                        PackedSnow, compaction * .70f);
                    tile.Colors[i] = Color.Lerp(snow, PackedEdge, _packedEdges[vertex] * .83f);
                    // Shared height samples keep lighting continuous across mesh boundaries.
                    float dx = _heights[row * Samples + Mathf.Min(Cells, col + 1)] -
                        _heights[row * Samples + Mathf.Max(0, col - 1)];
                    float dz = _heights[Mathf.Min(Cells, row + 1) * Samples + col] -
                        _heights[Mathf.Max(0, row - 1) * Samples + col];
                    tile.Normals[i++] = new Vector3(-dx, 2f * Spacing, -dz).normalized;
                }

            tile.Mesh.SetVertices(tile.Vertices);
            tile.Mesh.SetNormals(tile.Normals);
            tile.Mesh.SetColors(tile.Colors);
        }

        private void Compress(Vector3 position, Vector3 direction, float sprint)
        {
            Vector3 center = transform.InverseTransformPoint(position);
            Vector3 forward = transform.InverseTransformDirection(direction);
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            const float searchRadius = 1.3f;
            int firstCol = Mathf.Max(0, Mathf.FloorToInt((center.x + Extent - searchRadius) / Spacing));
            int lastCol = Mathf.Min(Cells, Mathf.CeilToInt((center.x + Extent + searchRadius) / Spacing));
            int firstRow = Mathf.Max(0, Mathf.FloorToInt((center.z + Extent - searchRadius) / Spacing));
            int lastRow = Mathf.Min(Cells, Mathf.CeilToInt((center.z + Extent + searchRadius) / Spacing));
            bool changed = false;

            for (int row = firstRow; row <= lastRow; row++)
                for (int col = firstCol; col <= lastCol; col++)
                {
                    int vertex = row * Samples + col;
                    float original = _originalHeights[vertex];
                    if (original <= PackedHeight) continue;
                    var delta = new Vector3(col * Spacing - Extent - center.x, 0f, row * Spacing - Extent - center.z);
                    float length = Vector3.Dot(delta, forward) / 1.25f;
                    float width = Vector3.Dot(delta, across) / .77f;
                    float distance = Mathf.Sqrt(length * length + width * width);
                    if (distance >= 1f) continue;
                    float pressure = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, 1f, distance));
                    float depth = (original - PackedHeight) * Mathf.Lerp(.70f, .99f, sprint);
                    float height = original - depth * pressure;
                    if (height >= _heights[vertex]) continue;

                    _heights[vertex] = height;
                    float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .65f, distance)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.69f, .98f, distance)));
                    float visibleSnow = Mathf.InverseLerp(PackedHeight, .09f, original);
                    _packedEdges[vertex] = Mathf.Max(_packedEdges[vertex], rim * visibleSnow);
                    changed = true;
                }

            if (!changed) return;
            for (int row = FirstAffectedTile(firstRow); row <= LastAffectedTile(lastRow); row++)
                for (int col = FirstAffectedTile(firstCol); col <= LastAffectedTile(lastCol); col++)
                    RefreshTile(row, col);
        }

        private static int FirstAffectedTile(int sample) => Mathf.Max(0, (sample - 2) / CellsPerTile);
        private static int LastAffectedTile(int sample) => Mathf.Min(TileCount - 1, (sample + 1) / CellsPerTile);

        private void OnDestroy()
        {
            if (_mech != null) _mech.Footstep -= Compress;
            foreach (var tile in _tiles)
                if (tile != null) Destroy(tile.Mesh);
        }

        private sealed class SnowTile
        {
            private const int VertexCount = (CellsPerTile + 1) * (CellsPerTile + 1);
            internal readonly Vector3[] Vertices = new Vector3[VertexCount];
            internal readonly Vector3[] Normals = new Vector3[VertexCount];
            internal readonly Color[] Colors = new Color[VertexCount];
            internal readonly Mesh Mesh = new Mesh { name = "Тонкий снег со следами мехи" };

            internal SnowTile() => Mesh.MarkDynamic();
        }
    }
}
