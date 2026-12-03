using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Floor plan of everything fixed in the three cars between shin and chest height, in the vehicle frame, one bit a cell. Drawn from
    // the meshes themselves by WalkMapBuild (editor), so partitions, washroom walls and cabinets stop a walker exactly where they
    // stand and nothing else does. Parts that move (seats, doors, flaps) are left out and read live. Rebuild after changing the cars.
    public sealed class CabWalkMap : ScriptableObject
    {
        public const string ResourcePath = "Cab/WalkMap";
        public float fromX, fromZ, cell;
        public int across, along;
        public byte[] bits;

        public bool Solid(int i, int j) { int n = j * across + i; return (bits[n >> 3] & (1 << (n & 7))) != 0; }

        // whether anything solid comes within `reach` of the point
        public bool Blocked(float x, float z, float reach)
        {
            int i0 = Mathf.FloorToInt((x - reach - fromX) / cell), i1 = Mathf.FloorToInt((x + reach - fromX) / cell);
            int j0 = Mathf.FloorToInt((z - reach - fromZ) / cell), j1 = Mathf.FloorToInt((z + reach - fromZ) / cell);
            for (int j = Mathf.Max(0, j0); j <= Mathf.Min(along - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(across - 1, i1); i++)
                {
                    if (!Solid(i, j)) continue;
                    float dx = Mathf.Max(0f, Mathf.Abs(fromX + (i + .5f) * cell - x) - cell * .5f), dz = Mathf.Max(0f, Mathf.Abs(fromZ + (j + .5f) * cell - z) - cell * .5f);
                    if (dx * dx + dz * dz < reach * reach) return true;
                }
            return false;
        }

        // The same train as a volume, from the floor to the ceiling: what a mouse bumps into and what a line of sight cannot pass.
        public static readonly string[] Cars = { "CabInterior_Blockout", "Car2_Intermediate", "Car3_Tail" };
        public float fromY; public int up;
        public byte[] volume;
        public Matrix4x4[] cars;      // car root to vehicle frame, as the cars stood when the map was drawn

        public bool HasVolume => volume != null && volume.Length > 0 && cars != null && cars.Length == Cars.Length;
        public Vector3 FromCar(int car, Vector3 local) => cars[car].MultiplyPoint3x4(local);

        public bool Filled(int i, int j, int k)
        {
            if (i < 0 || j < 0 || k < 0 || i >= across || j >= up || k >= along) return false;
            int n = (k * up + j) * across + i; return (volume[n >> 3] & (1 << (n & 7))) != 0;
        }
        public bool Filled(Vector3 p) => Filled(Mathf.FloorToInt((p.x - fromX) / cell), Mathf.FloorToInt((p.y - fromY) / cell), Mathf.FloorToInt((p.z - fromZ) / cell));

        // whether anything solid is inside the box, given in the vehicle frame
        public bool Filled(Vector3 low, Vector3 high)
        {
            int i0 = Mathf.FloorToInt((low.x - fromX) / cell), i1 = Mathf.FloorToInt((high.x - fromX) / cell);
            int j0 = Mathf.FloorToInt((low.y - fromY) / cell), j1 = Mathf.FloorToInt((high.y - fromY) / cell);
            int k0 = Mathf.FloorToInt((low.z - fromZ) / cell), k1 = Mathf.FloorToInt((high.z - fromZ) / cell);
            for (int k = k0; k <= k1; k++) for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) if (Filled(i, j, k)) return true;
            return false;
        }

        // parts that do not stay where the map would draw them
        public static bool Moves(Transform t) =>
            t.GetComponentInParent<RotatingSeat>(true) != null || t.GetComponentInParent<CabSeatSlide>(true) != null || t.GetComponentInParent<CabFoldSeat>(true) != null;
    }
}
