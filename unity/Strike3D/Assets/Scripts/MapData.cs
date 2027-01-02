using System.Collections.Generic;
using UnityEngine;

namespace Strike3D
{
    /// <summary>
    /// The shared arena layout and grid helpers. The layout matches the original
    /// browser Strike 3D maze: 24 columns x 25 rows, one world unit per grid cell
    /// multiplied by Cell. Gameplay/AI logic works in "cell units" so distances
    /// stay close to the original design while rendering uses metres.
    /// </summary>
    public static class MapData
    {
        public const int Cols = 24;
        public const int Rows = 25;
        public const float Cell = 2.4f;
        public const float WallHeight = 3.6f;

        public static readonly string[] Map =
        {
            "########################",
            "#..........#...........#",
            "#..S....S..#....S..S...#",
            "#......................#",
            "#...%%%%.......%%%%....#",
            "#...#..............#...#",
            "#...#.....S........#...#",
            "#..........####........#",
            "#...#..............#...#",
            "#...#....S....S....#...#",
            "#...%%%%.......%%%%....#",
            "#......................#",
            "#..====....P...====....#",
            "#......................#",
            "#...#..............#...#",
            "#...#....S....S....#...#",
            "#...#..............#...#",
            "#..........####........#",
            "#...#.....S........#...#",
            "#...#..............#...#",
            "#...%%%%.......%%%%....#",
            "#......................#",
            "#..S....S...#....S..S..#",
            "#..........#...........#",
            "########################"
        };

        /// <summary>Optional gameplay blockers (props) layered on top of the map.</summary>
        public static readonly HashSet<Vector2Int> ExtraBlocked = new HashSet<Vector2Int>();

        public static readonly List<Vector2Int> FloorCells = BuildFloorCells();

        public static Vector2Int StartCell
        {
            get
            {
                for (int row = 0; row < Rows; row++)
                {
                    for (int col = 0; col < Cols; col++)
                    {
                        if (Map[row][col] == 'P') return new Vector2Int(col, row);
                    }
                }
                return new Vector2Int(11, 12);
            }
        }

        static List<Vector2Int> BuildFloorCells()
        {
            var cells = new List<Vector2Int>(512);
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Cols; col++)
                {
                    if (!IsWallChar(Map[row][col])) cells.Add(new Vector2Int(col, row));
                }
            }
            return cells;
        }

        public static bool IsWallChar(char c)
        {
            return c == '#' || c == '=' || c == '%';
        }

        public static char CharAt(int col, int row)
        {
            if (col < 0 || row < 0 || col >= Cols || row >= Rows) return '#';
            return Map[row][col];
        }

        public static bool IsBlocked(int col, int row)
        {
            if (col < 0 || row < 0 || col >= Cols || row >= Rows) return true;
            if (IsWallChar(Map[row][col])) return true;
            return ExtraBlocked.Contains(new Vector2Int(col, row));
        }

        /// <summary>Raw wall cell test that ignores prop blockers.</summary>
        public static bool IsWall(int col, int row)
        {
            return IsWallChar(CharAt(col, row));
        }

        public static Vector3 CellCenter(int col, int row, float y = 0f)
        {
            return new Vector3((col + 0.5f) * Cell, y, (row + 0.5f) * Cell);
        }

        public static Vector3 CellToWorld(float cellX, float cellZ, float y = 0f)
        {
            return new Vector3(cellX * Cell, y, cellZ * Cell);
        }

        public static Vector2 WorldToCell(Vector3 world)
        {
            return new Vector2(world.x / Cell, world.z / Cell);
        }

        public static Vector2Int WorldToCellInt(Vector3 world)
        {
            return new Vector2Int(Mathf.FloorToInt(world.x / Cell), Mathf.FloorToInt(world.z / Cell));
        }

        public static bool IsBlockedAtCellPos(float cx, float cz)
        {
            return IsBlocked(Mathf.FloorToInt(cx), Mathf.FloorToInt(cz));
        }

        /// <summary>Checks the four corners of a square in cell units.</summary>
        public static bool CanOccupy(float cx, float cz, float radiusCells)
        {
            return !IsBlockedAtCellPos(cx - radiusCells, cz - radiusCells) &&
                   !IsBlockedAtCellPos(cx + radiusCells, cz - radiusCells) &&
                   !IsBlockedAtCellPos(cx - radiusCells, cz + radiusCells) &&
                   !IsBlockedAtCellPos(cx + radiusCells, cz + radiusCells);
        }

        public static bool CanOccupyWorld(Vector3 world, float radius)
        {
            Vector2 c = WorldToCell(world);
            float r = radius / Cell;
            return CanOccupy(c.x, c.y, r);
        }

        /// <summary>Sampled grid line-of-sight in cell units.</summary>
        public static bool HasLineOfSight(float x1, float z1, float x2, float z2)
        {
            float dx = x2 - x1;
            float dz = z2 - z1;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < 0.001f) return true;
            int steps = Mathf.CeilToInt(dist / 0.12f);
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                if (IsBlockedAtCellPos(x1 + dx * t, z1 + dz * t)) return false;
            }
            return true;
        }

        public static bool HasLineOfSightWorld(Vector3 a, Vector3 b)
        {
            Vector2 ca = WorldToCell(a);
            Vector2 cb = WorldToCell(b);
            return HasLineOfSight(ca.x, ca.y, cb.x, cb.y);
        }
    }
}
