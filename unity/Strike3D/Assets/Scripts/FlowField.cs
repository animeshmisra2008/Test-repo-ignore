using System.Collections.Generic;
using UnityEngine;

namespace Strike3D
{
    /// <summary>
    /// BFS flow field from the player's cell. Every free cell stores a direction toward
    /// the next cell along the shortest path, giving the robot horde smooth pursuit
    /// without per-enemy pathfinding allocations.
    /// </summary>
    public class FlowField
    {
        public const int Unreachable = 99999;

        readonly int[,] distance = new int[MapData.Cols, MapData.Rows];
        readonly Vector2[,] flow = new Vector2[MapData.Cols, MapData.Rows];
        readonly Queue<Vector2Int> queue = new Queue<Vector2Int>(512);

        public Vector2Int PlayerCell { get; private set; }
        public Vector2 PlayerCellCenter { get; private set; }

        public FlowField()
        {
            for (int x = 0; x < MapData.Cols; x++)
                for (int y = 0; y < MapData.Rows; y++)
                    distance[x, y] = Unreachable;
        }

        public void Rebuild(Vector2Int startCell)
        {
            PlayerCell = startCell;
            PlayerCellCenter = new Vector2(startCell.x + 0.5f, startCell.y + 0.5f);
            queue.Clear();

            for (int x = 0; x < MapData.Cols; x++)
                for (int y = 0; y < MapData.Rows; y++)
                {
                    distance[x, y] = Unreachable;
                    flow[x, y] = Vector2.zero;
                }

            if (MapData.IsBlocked(startCell.x, startCell.y)) return;
            distance[startCell.x, startCell.y] = 0;
            queue.Enqueue(startCell);

            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                int d = distance[c.x, c.y];
                TryEnqueue(c.x + 1, c.y, d + 1);
                TryEnqueue(c.x - 1, c.y, d + 1);
                TryEnqueue(c.x, c.y + 1, d + 1);
                TryEnqueue(c.x, c.y - 1, d + 1);
            }

            for (int x = 0; x < MapData.Cols; x++)
            {
                for (int y = 0; y < MapData.Rows; y++)
                {
                    if (distance[x, y] == Unreachable || distance[x, y] == 0) continue;
                    int best = distance[x, y];
                    Vector2 dir = Vector2.zero;

                    Consider(x + 1, y, x, y, ref best, ref dir);
                    Consider(x - 1, y, x, y, ref best, ref dir);
                    Consider(x, y + 1, x, y, ref best, ref dir);
                    Consider(x, y - 1, x, y, ref best, ref dir);
                    flow[x, y] = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.zero;
                }
            }
        }

        void TryEnqueue(int x, int y, int d)
        {
            if (MapData.IsBlocked(x, y)) return;
            if (distance[x, y] != Unreachable) return;
            distance[x, y] = d;
            queue.Enqueue(new Vector2Int(x, y));
        }

        void Consider(int nx, int ny, int cx, int cy, ref int best, ref Vector2 dir)
        {
            if (nx < 0 || ny < 0 || nx >= MapData.Cols || ny >= MapData.Rows) return;
            int nd = distance[nx, ny];
            if (nd < best)
            {
                best = nd;
                dir = new Vector2(nx - cx, ny - cy);
            }
        }

        public int DistanceAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= MapData.Cols || y >= MapData.Rows) return Unreachable;
            return distance[x, y];
        }

        /// <summary>Direction (in cell space) toward the next step of the flow field.</summary>
        public Vector2 GetDirection(float cellX, float cellZ)
        {
            int cx = Mathf.FloorToInt(cellX);
            int cy = Mathf.FloorToInt(cellZ);
            if (cx < 0 || cy < 0 || cx >= MapData.Cols || cy >= MapData.Rows) return Vector2.zero;
            if (distance[cx, cy] == Unreachable) return Vector2.zero;
            if (distance[cx, cy] == 0)
            {
                Vector2 toPlayer = PlayerCellCenter - new Vector2(cellX, cellZ);
                return toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.zero;
            }
            Vector2 d = flow[cx, cy];
            if (d.sqrMagnitude < 0.001f)
            {
                Vector2 toPlayer = PlayerCellCenter - new Vector2(cellX, cellZ);
                return toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.zero;
            }
            return d;
        }
    }
}
