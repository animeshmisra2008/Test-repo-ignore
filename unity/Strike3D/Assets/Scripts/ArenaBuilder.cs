using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    /// <summary>
    /// Constructs the Strike 3D arena at runtime from the shared map grid.
    /// All surfaces use URP/Lit PBR materials generated in MaterialLibrary.
    /// </summary>
    public static class ArenaBuilder
    {
        static readonly Vector2Int[] PropCells =
        {
            new Vector2Int(1, 1), new Vector2Int(22, 1), new Vector2Int(1, 23), new Vector2Int(22, 23),
            new Vector2Int(4, 11), new Vector2Int(19, 13), new Vector2Int(11, 4), new Vector2Int(12, 20)
        };

        static readonly Vector2Int[] LampCells =
        {
            new Vector2Int(2, 2), new Vector2Int(17, 2), new Vector2Int(7, 6), new Vector2Int(12, 6),
            new Vector2Int(2, 10), new Vector2Int(16, 10), new Vector2Int(7, 14), new Vector2Int(12, 14),
            new Vector2Int(2, 18), new Vector2Int(17, 18), new Vector2Int(7, 22), new Vector2Int(12, 22)
        };

        public static Transform Build(Transform parent)
        {
            var root = new GameObject("Arena").transform;
            root.SetParent(parent, false);

            MapData.ExtraBlocked.Clear();
            foreach (var c in PropCells)
            {
                if (!MapData.IsWall(c.x, c.y)) MapData.ExtraBlocked.Add(c);
            }

            BuildFloorAndCeiling(root);
            BuildWalls(root);
            BuildProps(root);
            BuildCeilingDetails(root);
            BuildLights(root);
            return root;
        }

        // ------------------------------------------------------------------ surfaces
        static void BuildFloorAndCeiling(Transform root)
        {
            float w = MapData.Cols * MapData.Cell;
            float d = MapData.Rows * MapData.Cell;

            var floor = CreateTiledPlane("Floor", root, w, d, MapData.Cols, MapData.Rows, 0f, true, MaterialLibrary.Floor);
            var floorCol = floor.AddComponent<BoxCollider>();
            floorCol.center = new Vector3(0f, -0.25f, 0f);
            floorCol.size = new Vector3(w, 0.5f, d);

            // Ceiling plane is deliberately shadowless so the directional key light can
            // still rake across the arena. It gives the room a finished, enclosed look.
            var ceil = CreateTiledPlane("Ceiling", root, w, d, MapData.Cols, MapData.Rows, 3.78f, false, MaterialLibrary.Ceiling);
            var ceilCol = ceil.AddComponent<BoxCollider>();
            ceilCol.center = new Vector3(0f, 0.15f, 0f);
            ceilCol.size = new Vector3(w, 0.3f, d);

            // Landing pad at the player start.
            Vector3 start = MapData.CellCenter(MapData.StartCell.x, MapData.StartCell.y);
            var pad = CreateBox("StartPad", root, start + new Vector3(0f, 0.025f, 0f),
                new Vector3(MapData.Cell * 0.82f, 0.05f, MapData.Cell * 0.82f), MaterialLibrary.DarkMetal, false);
            pad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 pos = start + new Vector3(0f, 0.06f, 0f) + dir * (MapData.Cell * 0.36f);
                var strip = CreateBox("PadMarker", root, pos,
                    new Vector3(MapData.Cell * 0.62f, 0.02f, 0.09f), MaterialLibrary.GlowCyan, false);
                strip.transform.rotation = Quaternion.Euler(0f, ang, 0f);
                strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // A couple of hazard walk lines in the central corridor.
            for (int col = 3; col <= 20; col++)
            {
                if (col >= 10 && col <= 13) continue;
                float z = 12.5f * MapData.Cell;
                Vector3 p = new Vector3((col + 0.5f) * MapData.Cell, 0.012f, z);
                var line = CreateBox("HazardLine", root, p, new Vector3(MapData.Cell * 0.86f, 0.02f, 0.11f), MaterialLibrary.Hazard, false);
                line.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static GameObject CreateTiledPlane(string name, Transform parent, float width, float depth,
            float tilesX, float tilesZ, float y, bool faceUp, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(width * 0.5f, y, depth * 0.5f);

            var mesh = new Mesh { name = name + "Mesh" };
            float hx = width * 0.5f, hz = depth * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz),
                new Vector3(hx, 0f, hz), new Vector3(-hx, 0f, hz)
            };
            if (faceUp)
            {
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            }
            else
            {
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            }
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(tilesX, 0f),
                new Vector2(tilesX, tilesZ), new Vector2(0f, tilesZ)
            };
            Vector3 n = faceUp ? Vector3.up : Vector3.down;
            mesh.normals = new[] { n, n, n, n };
            mesh.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!faceUp)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        // ------------------------------------------------------------------ walls
        static void BuildWalls(Transform root)
        {
            var walls = new GameObject("Walls").transform;
            walls.SetParent(root, false);

            for (int row = 0; row < MapData.Rows; row++)
            {
                for (int col = 0; col < MapData.Cols; col++)
                {
                    char c = MapData.Map[row][col];
                    if (!MapData.IsWallChar(c)) continue;

                    Material mat = c == '=' ? MaterialLibrary.WallEnergy : c == '%' ? MaterialLibrary.WallIndustrial : MaterialLibrary.WallSteel;
                    Vector3 center = MapData.CellCenter(col, row);
                    var wall = CreateBox("Wall", walls, center + Vector3.up * (MapData.WallHeight * 0.5f),
                        new Vector3(MapData.Cell, MapData.WallHeight, MapData.Cell), mat, true);
                    var mr = wall.GetComponent<MeshRenderer>();
                    mr.shadowCastingMode = ShadowCastingMode.On;

                    // top cap
                    CreateBox("WallCap", walls, center + Vector3.up * (MapData.WallHeight + 0.06f),
                        new Vector3(MapData.Cell + 0.06f, 0.14f, MapData.Cell + 0.06f), MaterialLibrary.DarkMetal, false);

                    // exposed faces get trim and details
                    TryFace(walls, col, row, 1, 0, c);
                    TryFace(walls, col, row, -1, 0, c);
                    TryFace(walls, col, row, 0, 1, c);
                    TryFace(walls, col, row, 0, -1, c);
                }
            }
        }

        static void TryFace(Transform parent, int col, int row, int dx, int dz, char wallType)
        {
            int nc = col + dx, nr = row + dz;
            if (MapData.IsWall(nc, nr)) return;

            Vector3 center = MapData.CellCenter(col, row);
            Vector3 dir = new Vector3(dx, 0f, dz);
            Vector3 face = center + dir * (MapData.Cell * 0.5f);
            Quaternion rot = Quaternion.LookRotation(-dir, Vector3.up);
            float rnd = Mathf.Abs(Mathf.Sin((col * 12.9898f + row * 78.233f + dx * 3.1f + dz * 5.7f)) * 43758.5453f) % 1f;

            // Baseboard skirting.
            CreateOrientedBox("Baseboard", parent, face + dir * 0.045f + Vector3.up * 0.18f, rot,
                new Vector3(MapData.Cell * 0.98f, 0.36f, 0.09f), MaterialLibrary.DarkMetal);
            // Upper trim rail.
            CreateOrientedBox("WallTrim", parent, face + dir * 0.035f + Vector3.up * (MapData.WallHeight - 0.32f), rot,
                new Vector3(MapData.Cell * 0.99f, 0.12f, 0.07f), MaterialLibrary.Steel);

            if (wallType == '=')
            {
                // Vertical energy conduit with a soft light.
                Vector3 p = face + dir * 0.035f + Vector3.up * 1.95f;
                var strip = CreateOrientedBox("EnergyConduit", parent, p, rot,
                    new Vector3(0.075f, MapData.WallHeight * 0.62f, 0.05f), MaterialLibrary.GlowPurple);
                strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (rnd > 0.62f)
                {
                    CreateOrientedBox("ConduitHousing", parent, p, rot,
                        new Vector3(0.22f, MapData.WallHeight * 0.66f, 0.035f), MaterialLibrary.DarkMetal);
                    var s2 = CreateOrientedBox("EnergyConduitGlow", parent, p + dir * 0.025f, rot,
                        new Vector3(0.055f, MapData.WallHeight * 0.58f, 0.03f), MaterialLibrary.GlowCyan);
                    s2.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            else if (wallType == '%')
            {
                // Industrial hazard band + pipe.
                CreateOrientedBox("HazardBand", parent, face + dir * 0.035f + Vector3.up * 1.12f, rot,
                    new Vector3(MapData.Cell * 0.96f, 0.22f, 0.05f), MaterialLibrary.Hazard);
                if (rnd > 0.45f)
                {
                    Vector3 off = new Vector3((rnd - 0.5f) * 0.6f, 0f, 0f);
                    Vector3 p = face + Quaternion.Euler(0f, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0f) * off + dir * 0.08f;
                    var pipe = CreateOrientedBox("WallPipe", parent, p + Vector3.up * 2.1f, rot,
                        new Vector3(0.12f, MapData.WallHeight - 0.9f, 0.12f), MaterialLibrary.RustMetal);
                    CreateOrientedBox("PipeClamp", parent, p + Vector3.up * 1.35f, rot,
                        new Vector3(0.24f, 0.09f, 0.2f), MaterialLibrary.DarkMetal);
                    CreateOrientedBox("PipeClamp2", parent, p + Vector3.up * 2.8f, rot,
                        new Vector3(0.24f, 0.09f, 0.2f), MaterialLibrary.DarkMetal);
                }
            }
            else
            {
                // Blue steel walls: riveted panel ribs and occasional sconce / vent.
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 lateral = Vector3.Cross(Vector3.up, dir) * (i * MapData.Cell * 0.44f);
                    CreateOrientedBox("WallRib", parent, face + lateral + dir * 0.03f + Vector3.up * (MapData.WallHeight * 0.5f), rot,
                        new Vector3(0.075f, MapData.WallHeight - 0.85f, 0.06f), MaterialLibrary.DarkMetal);
                }
                if (rnd > 0.72f)
                {
                    Vector3 p = face + dir * 0.07f + Vector3.up * 2.15f;
                    CreateOrientedBox("SconceHousing", parent, p, rot,
                        new Vector3(0.32f, 0.5f, 0.14f), MaterialLibrary.DarkMetal);
                    var lamp = CreateOrientedBox("SconceLamp", parent, p + dir * 0.075f, rot,
                        new Vector3(0.2f, 0.32f, 0.025f), MaterialLibrary.LampCool);
                    lamp.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    var lgo = new GameObject("SconceLight");
                    lgo.transform.SetParent(parent, false);
                    lgo.transform.position = p + dir * 0.45f;
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.42f, 0.72f, 1f);
                    l.intensity = 2.2f;
                    l.range = 4.8f;
                    l.shadows = LightShadows.None;
                }
                else if (rnd > 0.38f)
                {
                    // Vent grille
                    Vector3 p = face + dir * 0.025f + Vector3.up * 2.1f;
                    CreateOrientedBox("VentFrame", parent, p, rot, new Vector3(0.7f, 0.48f, 0.04f), MaterialLibrary.BlackMetal);
                    for (int i = 0; i < 4; i++)
                        CreateOrientedBox("VentSlat", parent, p + dir * 0.025f + Vector3.up * (-0.15f + i * 0.1f), rot,
                            new Vector3(0.58f, 0.035f, 0.025f), MaterialLibrary.Steel);
                }
            }
        }

        static GameObject CreateOrientedBox(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = CreateBox(name, parent, pos, scale, mat, false);
            go.transform.rotation = rot;
            return go;
        }

        // ------------------------------------------------------------------ props
        static void BuildProps(Transform root)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root, false);

            BuildCornerStack(props, 1, 1, 0f);
            BuildCornerStack(props, 22, 1, 90f);
            BuildCornerStack(props, 1, 23, -90f);
            BuildCornerStack(props, 22, 23, 180f);
            BuildBarrelCluster(props, 4, 11);
            BuildGenerator(props, 19, 13);
            BuildTerminal(props, 11, 4);
            BuildCrateCluster(props, 12, 20);
        }

        static void BuildCornerStack(Transform parent, int col, int row, float yaw)
        {
            Vector3 c = MapData.CellCenter(col, row);
            Quaternion rot = Quaternion.Euler(0f, yaw + 30f, 0f);
            var group = new GameObject("CargoStack").transform;
            group.SetParent(parent, false);
            group.position = c;
            group.rotation = rot;

            var crateA = CreateBox("CrateLarge", group, new Vector3(-0.35f, 0.65f, -0.3f), new Vector3(1.25f, 1.3f, 1.25f), MaterialLibrary.Crate, true);
            var crateB = CreateBox("CrateSmall", group, new Vector3(0.52f, 0.5f, 0.38f), new Vector3(0.95f, 1.0f, 0.95f), MaterialLibrary.Crate, true);
            crateB.transform.rotation = Quaternion.Euler(0f, 18f, 0f);
            var crateTop = CreateBox("CrateTop", group, new Vector3(-0.32f, 1.55f, -0.28f), new Vector3(0.88f, 0.52f, 0.88f), MaterialLibrary.Crate, true);
            crateTop.transform.rotation = Quaternion.Euler(0f, -14f, 0f);
            AddGlowBand(crateA.transform, 0.5f, MaterialLibrary.Hazard);
            // barrel tucked beside
            CreateBarrel(group, new Vector3(-0.85f, 0f, 0.65f), new Color(0.25f, 0.27f, 0.3f), 0.38f, 0.95f, null);
        }

        static void BuildBarrelCluster(Transform parent, int col, int row)
        {
            Vector3 c = MapData.CellCenter(col, row);
            var g = new GameObject("BarrelCluster").transform;
            g.SetParent(parent, false);
            g.position = c;
            CreateBarrel(g, new Vector3(-0.42f, 0f, -0.35f), new Color(0.2f, 0.22f, 0.25f), 0.38f, 1.0f, null);
            CreateBarrel(g, new Vector3(0.45f, 0f, -0.15f), new Color(0.3f, 0.21f, 0.11f), 0.36f, 0.92f, null);
            CreateBarrel(g, new Vector3(-0.05f, 0f, 0.52f), new Color(0.12f, 0.3f, 0.36f), 0.34f, 0.88f, MaterialLibrary.GlowCyan);
            CreateBarrelCollider(g, new Vector3(0f, 0.55f, 0f), new Vector3(1.75f, 1.1f, 1.75f));
        }

        static void BuildGenerator(Transform parent, int col, int row)
        {
            Vector3 c = MapData.CellCenter(col, row);
            var g = new GameObject("Generator").transform;
            g.SetParent(parent, false);
            g.position = c;
            CreateBox("GenBase", g, new Vector3(0f, 0.28f, 0f), new Vector3(1.7f, 0.56f, 1.7f), MaterialLibrary.DarkMetal, false);
            CreateBox("GenBody", g, new Vector3(0f, 1.15f, 0f), new Vector3(1.35f, 1.2f, 1.35f), MaterialLibrary.WallIndustrial, false);
            CreateBox("GenTop", g, new Vector3(0f, 1.82f, 0f), new Vector3(1.5f, 0.14f, 1.5f), MaterialLibrary.Steel, false);
            for (int i = 0; i < 4; i++)
            {
                Quaternion r = Quaternion.Euler(0f, i * 90f, 0f);
                Vector3 p = r * new Vector3(0f, 0f, 0.685f) + Vector3.up * 1.18f;
                var core = CreateBox("GenCore", g, p, new Vector3(0.62f, 0.52f, 0.06f), MaterialLibrary.GlowPurple, false);
                core.transform.rotation = r;
                core.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Vector3 barPos = r * new Vector3(0f, 0f, 0.72f) + Vector3.up * 1.56f;
                var bar = CreateBox("GenHazard", g, barPos, new Vector3(1.1f, 0.16f, 0.04f), MaterialLibrary.Hazard, false);
                bar.transform.rotation = r;
            }
            var col2 = g.gameObject.AddComponent<BoxCollider>();
            col2.center = new Vector3(0f, 0.95f, 0f);
            col2.size = new Vector3(1.75f, 1.9f, 1.75f);
            AddPointLight(g, new Vector3(0f, 1.5f, 0f), new Color(0.6f, 0.3f, 1f), 3.2f, 5.5f, false);
        }

        static void BuildTerminal(Transform parent, int col, int row)
        {
            Vector3 c = MapData.CellCenter(col, row);
            var g = new GameObject("Terminal").transform;
            g.SetParent(parent, false);
            g.position = c;
            CreateBox("TermDesk", g, new Vector3(0f, 0.48f, 0.25f), new Vector3(1.45f, 0.95f, 0.75f), MaterialLibrary.DarkMetal, false);
            CreateBox("TermBody", g, new Vector3(0f, 1.15f, 0.52f), new Vector3(1.3f, 0.85f, 0.28f), MaterialLibrary.WallIndustrial, false);
            for (int i = 0; i < 3; i++)
            {
                var screen = CreateBox("Screen" + i, g, new Vector3(-0.38f + i * 0.38f, 1.2f, 0.67f), new Vector3(0.3f, 0.5f, 0.025f), i == 1 ? MaterialLibrary.GlowCyan : MaterialLibrary.LampCool, false);
                screen.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            CreateBox("TermKeyboard", g, new Vector3(0f, 0.99f, 0.12f), new Vector3(0.9f, 0.06f, 0.34f), MaterialLibrary.BlackMetal, false);
            var glow = CreateBox("TermGlow", g, new Vector3(0f, 0.985f, 0.12f), new Vector3(0.8f, 0.012f, 0.26f), MaterialLibrary.GlowCyan, false);
            glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var box = g.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.02f, 0.22f);
            box.size = new Vector3(1.5f, 2.04f, 1.05f);
            AddPointLight(g, new Vector3(0f, 1.35f, 0.2f), new Color(0.25f, 0.8f, 1f), 2.0f, 3.8f, false);
        }

        static void BuildCrateCluster(Transform parent, int col, int row)
        {
            Vector3 c = MapData.CellCenter(col, row);
            var g = new GameObject("CrateCluster").transform;
            g.SetParent(parent, false);
            g.position = c;
            g.rotation = Quaternion.Euler(0f, -18f, 0f);
            CreateBox("CrateL", g, new Vector3(-0.32f, 0.75f, -0.1f), new Vector3(1.15f, 1.5f, 1.15f), MaterialLibrary.Crate, false);
            var small = CreateBox("CrateS", g, new Vector3(0.55f, 0.45f, 0.45f), new Vector3(0.8f, 0.9f, 0.8f), MaterialLibrary.Crate, false);
            small.transform.rotation = Quaternion.Euler(0f, 22f, 0f);
            CreateBarrel(g, new Vector3(0.52f, 0f, -0.48f), new Color(0.3f, 0.22f, 0.12f), 0.34f, 0.88f, null);
            var box = g.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(1.85f, 1.6f, 1.7f);
        }

        static void CreateBarrel(Transform parent, Vector3 localPos, Color baseCol, float radius, float height, Material glowStrip)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Barrel";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var mat = MaterialLibrary.Emissive("BarrelMat", baseCol, 0.75f, 0.42f, Color.black, 0f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var ringMat = MaterialLibrary.Steel;
            for (int i = 0; i < 2; i++)
            {
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "BarrelRing";
                Object.Destroy(ring.GetComponent<Collider>());
                ring.transform.SetParent(parent, false);
                float y = localPos.y + (i == 0 ? height * 0.25f : height * 0.75f);
                ring.transform.localPosition = new Vector3(localPos.x, y, localPos.z);
                ring.transform.localScale = new Vector3(radius * 2.12f, height * 0.035f, radius * 2.12f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
            }
            if (glowStrip != null)
            {
                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                band.name = "BarrelGlow";
                Object.Destroy(band.GetComponent<Collider>());
                band.transform.SetParent(parent, false);
                band.transform.localPosition = localPos + Vector3.up * (height * 0.55f);
                band.transform.localScale = new Vector3(radius * 2.08f, height * 0.06f, radius * 2.08f);
                band.GetComponent<MeshRenderer>().sharedMaterial = glowStrip;
            }
        }

        static void CreateBarrelCollider(Transform group, Vector3 center, Vector3 size)
        {
            var col = group.gameObject.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
        }

        static void AddGlowBand(Transform crate, float yFrac, Material mat)
        {
            var band = CreateBox("CrateBand", crate, new Vector3(0f, (yFrac - 0.5f), 0f), new Vector3(1.015f, 0.11f, 1.015f), mat, false);
            band.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            band.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddPointLight(Transform parent, Vector3 localPos, Color color, float intensity, float range, bool shadows)
        {
            var lgo = new GameObject("PointLight");
            lgo.transform.SetParent(parent, false);
            lgo.transform.localPosition = localPos;
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        // ------------------------------------------------------------------ ceiling
        static void BuildCeilingDetails(Transform root)
        {
            var details = new GameObject("CeilingDetails").transform;
            details.SetParent(root, false);
            float w = MapData.Cols * MapData.Cell;
            float d = MapData.Rows * MapData.Cell;

            // Structural beams every 4 rows/columns.
            for (int row = 4; row < MapData.Rows; row += 4)
            {
                CreateBox("CeilingBeamX", details, new Vector3(w * 0.5f, 3.6f, row * MapData.Cell),
                    new Vector3(w, 0.28f, 0.3f), MaterialLibrary.DarkMetal, false);
            }
            for (int col = 4; col < MapData.Cols; col += 4)
            {
                CreateBox("CeilingBeamZ", details, new Vector3(col * MapData.Cell, 3.66f, d * 0.5f),
                    new Vector3(0.2f, 0.2f, d), MaterialLibrary.DarkMetal, false);
            }

            // Air ducts along two corridors.
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? 8.2f : 15.8f) * MapData.Cell;
                CreateBox("Duct", details, new Vector3(x, 3.4f, d * 0.5f), new Vector3(0.62f, 0.4f, d * 0.78f), MaterialLibrary.Steel, false);
                for (int row = 3; row < 23; row += 4)
                {
                    CreateBox("DuctStrap", details, new Vector3(x, 3.4f, row * MapData.Cell), new Vector3(0.68f, 0.44f, 0.08f), MaterialLibrary.DarkMetal, false);
                }
            }
        }

        static void BuildLights(Transform root)
        {
            var lights = new GameObject("Lighting").transform;
            lights.SetParent(root, false);

            // Directional key/fill lights and the reflection probe are owned by
            // PostFxAndEnvironment; here we only add the physical ceiling fixtures.
            int idx = 0;
            foreach (var cell in LampCells)
            {
                if (MapData.IsBlocked(cell.x, cell.y)) continue;
                Vector3 pos = MapData.CellCenter(cell.x, cell.y);
                bool warm = idx % 2 == 0;
                Material glow = warm ? MaterialLibrary.LampWarm : MaterialLibrary.LampCool;
                Color lc = warm ? new Color(1f, 0.74f, 0.46f) : new Color(0.52f, 0.78f, 1f);

                // Mounting rod + housing.
                CreateBox("LampRod", lights, pos + Vector3.up * 3.63f, new Vector3(0.08f, 0.3f, 0.08f), MaterialLibrary.DarkMetal, false);
                CreateBox("LampHousing", lights, pos + Vector3.up * 3.46f, new Vector3(1.35f, 0.16f, 0.46f), MaterialLibrary.DarkMetal, false);
                var strip = CreateBox("LampStrip", lights, pos + Vector3.up * 3.365f, new Vector3(1.16f, 0.045f, 0.28f), glow, false);
                strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var lgo = new GameObject("LampLight");
                lgo.transform.SetParent(lights, false);
                lgo.transform.position = pos + Vector3.up * 3.12f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = lc;
                l.intensity = warm ? 5.2f : 4.6f;
                l.range = 11.5f;
                l.shadows = LightShadows.None;
                idx++;
            }

            // Coloured fill lights near the energy walls in the central corridor.
            AddPointLight(lights, MapData.CellCenter(5, 12) + Vector3.up * 2.2f, new Color(0.55f, 0.3f, 1f), 3.2f, 7f, false);
            AddPointLight(lights, MapData.CellCenter(18, 12) + Vector3.up * 2.2f, new Color(0.55f, 0.3f, 1f), 3.2f, 7f, false);
        }

        // ------------------------------------------------------------------ helpers
        public static GameObject CreateBox(string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }
    }
}
