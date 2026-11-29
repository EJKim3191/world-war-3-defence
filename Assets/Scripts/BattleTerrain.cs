using System.Collections.Generic;
using UnityEngine;

namespace WW3D
{
    public enum Biome { Temperate, Desert, Snow }

    /// <summary>
    /// Builds a real 3D battlefield (height-mapped ground, river channel, roads, forests, towns, rocks,
    /// sandbag line) and answers gameplay questions about it.
    /// Layout: our city sits at the near (south) edge, enemy armies march down lanes from the far side.
    /// Hills: units on them get +30% range. Forest: enemies at 60% speed. River: 40% unless on a bridge.
    /// Road: 130%. The layout is seeded per country so each invasion has its own map.
    /// </summary>
    public class BattleTerrain
    {
        public const float HillRangeMul = 1.3f;
        const float ForestMul = 0.6f, RiverMul = 0.4f, RoadMul = 1.3f;
        const float RoadHalfWidth = 0.75f, RiverHalfWidth = 0.9f, RiverDepth = 0.55f;
        const float MinX = -20f, MaxX = 20f, MinZ = -12f, MaxZ = 26f, Cell = 0.33f;

        public static readonly Vector3 CityPos = new Vector3(0, 0, -7.3f);

        struct Bump { public Vector2 c; public float r, h; }
        struct Circle { public Vector2 c; public float r; }

        readonly List<Bump> bumps = new List<Bump>();
        readonly List<Circle> forests = new List<Circle>();
        readonly List<Rect> bridges = new List<Rect>();
        readonly List<Vector3[]> lanes = new List<Vector3[]>();
        bool hasRiver;
        float riverZ;

        public bool[] HillSlots { get; private set; }

        /// <summary>Lane waypoints for each front: 0 centre (north), 1 right (east), 2 left (west), 3 flanks (south).</summary>
        public static Vector3[] LanePath(int front, bool mirror)
        {
            switch (front)
            {
                case 0: return new[] { new Vector3(0, 0, 21), new Vector3(0, 0, 1), CityPos };
                case 1: return new[] { new Vector3(12, 0, 21), new Vector3(7, 0, 9), new Vector3(2.5f, 0, 1), CityPos };
                case 2: return new[] { new Vector3(-12, 0, 21), new Vector3(-7, 0, 9), new Vector3(-2.5f, 0, 1), CityPos };
                default:
                    float s = mirror ? -1f : 1f;
                    return new[] { new Vector3(17 * s, 0, 2), new Vector3(7.5f * s, 0, 0.5f), new Vector3(2.5f * s, 0, -3), CityPos };
            }
        }

        public static Color Ground(Biome b) =>
            b == Biome.Desert ? new Color(0.78f, 0.68f, 0.45f) :
            b == Biome.Snow ? new Color(0.86f, 0.89f, 0.92f) :
            new Color(0.33f, 0.5f, 0.26f);

        // ---------------------------------------------------------------- queries

        public float Height(float x, float z)
        {
            float h = 0f;
            foreach (var b in bumps)
            {
                float dx = x - b.c.x, dz = z - b.c.y;
                h += b.h * Mathf.Exp(-(dx * dx + dz * dz) / (b.r * b.r));
            }
            // Roads and the city are graded flat.
            float road = RoadDistance(new Vector2(x, z));
            if (road < 2f) h *= Mathf.Clamp01((road - RoadHalfWidth) / 1.2f);
            float city = Vector2.Distance(new Vector2(x, z), new Vector2(CityPos.x, CityPos.z));
            if (city < 3f) h *= Mathf.Clamp01((city - 1.8f) / 1.2f);
            // River channel.
            if (hasRiver)
            {
                float t = Mathf.Abs(z - riverZ) / (RiverHalfWidth * 1.4f);
                if (t < 1f) h = Mathf.Lerp(-RiverDepth, h, t * t);
            }
            return h;
        }

        public float Height(Vector3 p) => Height(p.x, p.z);

        bool OnBridge(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var b in bridges) if (b.Contains(q)) return true;
            return false;
        }

        /// <summary>Height an enemy stands at (bridge decks are above the water).</summary>
        public float WalkHeight(Vector3 p) => OnBridge(p) ? 0.12f : Height(p);

        /// <summary>Movement multiplier for an enemy at this position.</summary>
        public float SpeedMul(Vector3 p)
        {
            if (OnBridge(p)) return 1f;
            var q = new Vector2(p.x, p.z);
            if (hasRiver && Mathf.Abs(p.z - riverZ) < RiverHalfWidth) return RiverMul;
            foreach (var f in forests) if ((q - f.c).sqrMagnitude < f.r * f.r) return ForestMul;
            if (RoadDistance(q) < RoadHalfWidth) return RoadMul;
            return 1f;
        }

        float RoadDistance(Vector2 q)
        {
            float best = float.MaxValue;
            foreach (var lane in lanes)
                for (int i = 0; i + 1 < lane.Length; i++)
                    best = Mathf.Min(best, SegmentDistance(q, new Vector2(lane[i].x, lane[i].z), new Vector2(lane[i + 1].x, lane[i + 1].z)));
            return best;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // ---------------------------------------------------------------- generation

        public void Build(Transform root, int seed, Biome biome, IList<int> fronts, Vector3[] slotPos)
        {
            bumps.Clear(); forests.Clear(); bridges.Clear(); lanes.Clear();
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            foreach (int f in fronts)
            {
                lanes.Add(LanePath(f, false));
                if (f == 3) lanes.Add(LanePath(f, true));
            }

            hasRiver = biome != Biome.Desert || rng.NextDouble() < 0.3;
            riverZ = R(4.5f, 8f);

            // High ground among our unit slots.
            HillSlots = new bool[slotPos.Length];
            int hillCount = 4 + rng.Next(2);
            for (int k = 0, guard = 0; k < hillCount && guard < 100; guard++)
            {
                int s = rng.Next(slotPos.Length);
                if (HillSlots[s]) continue;
                HillSlots[s] = true;
                k++;
                bumps.Add(new Bump { c = new Vector2(slotPos[s].x, slotPos[s].z), r = 1.0f, h = 0.75f });
            }
            // Big hills and ridges across the battlefield.
            int ridges = biome == Biome.Desert ? 7 : 5;
            for (int k = 0; k < ridges; k++)
            {
                var c = new Vector2(R(-18f, 18f), R(2f, 24f));
                if (RoadDistance(c) < 3f) c.x += c.x >= 0 ? 4f : -4f;
                bumps.Add(new Bump { c = c, r = R(2f, 4f), h = R(1.2f, biome == Biome.Snow ? 3.5f : 2.5f) });
            }
            // Side hills framing our position.
            bumps.Add(new Bump { c = new Vector2(-14f, -6f), r = 4f, h = 2f });
            bumps.Add(new Bump { c = new Vector2(14f, -6f), r = 4f, h = 2f });

            BuildGround(root, biome, seed);
            if (hasRiver) BuildRiver(root, biome);
            BuildForests(root, biome, rng, R);
            BuildTown(root, biome, rng, R);
            BuildRocks(root, biome, rng, R);
            BuildSandbags(root);
        }

        void BuildGround(Transform root, Biome biome, int seed)
        {
            int nx = Mathf.CeilToInt((MaxX - MinX) / Cell) + 1;
            int nz = Mathf.CeilToInt((MaxZ - MinZ) / Cell) + 1;
            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = MinX + i * Cell, z = MinZ + j * Cell;
                verts[j * nx + i] = new Vector3(x, Height(x, z), z);
                uvs[j * nx + i] = new Vector2((float)i / (nx - 1), (float)j / (nz - 1));
            }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var mesh = new Mesh { name = "Battlefield" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // Paint the ground: biome colour, height tint, roads, river banks.
            const int tw = 320, th = 304;
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[tw * th];
            Color baseCol = Ground(biome);
            Color high = biome == Biome.Snow ? Color.white : biome == Biome.Desert ? new Color(0.88f, 0.78f, 0.55f) : new Color(0.45f, 0.48f, 0.3f);
            Color road = biome == Biome.Snow ? new Color(0.5f, 0.5f, 0.52f) : new Color(0.42f, 0.37f, 0.3f);
            Color bank = biome == Biome.Snow ? new Color(0.7f, 0.72f, 0.75f) : new Color(0.55f, 0.48f, 0.35f);
            var noise = new System.Random(seed + 1);
            for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                float wx = Mathf.Lerp(MinX, MaxX, (x + 0.5f) / tw), wz = Mathf.Lerp(MinZ, MaxZ, (y + 0.5f) / th);
                float h = Height(wx, wz);
                Color c = Color.Lerp(baseCol, high, Mathf.Clamp01(h / 2.5f));
                c *= 0.93f + 0.14f * (float)noise.NextDouble();
                if (hasRiver && Mathf.Abs(wz - riverZ) < RiverHalfWidth * 1.5f) c = Color.Lerp(bank, c, 0.3f);
                float rd = RoadDistance(new Vector2(wx, wz));
                if (rd < RoadHalfWidth) c = road * (0.95f + 0.1f * (float)noise.NextDouble());
                else if (rd < RoadHalfWidth + 0.25f) c = Color.Lerp(road, c, 0.5f);
                c.a = 1f;
                px[y * tw + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();

            var go = new GameObject("Ground");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shapes.Mat(Color.white)) { mainTexture = tex };
            mat.SetFloat("_Glossiness", 0.05f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void BuildRiver(Transform root, Biome biome)
        {
            var water = biome == Biome.Snow ? new Color(0.6f, 0.78f, 0.92f) : new Color(0.18f, 0.42f, 0.7f);
            Shapes.Prim(PrimitiveType.Cube, "Water", root, water, new Vector3(0, -0.2f, riverZ),
                new Vector3(MaxX - MinX, 0.02f, RiverHalfWidth * 2.2f), false);

            // A bridge wherever a lane crosses the river.
            var deck = new Color(0.45f, 0.32f, 0.2f);
            foreach (var lane in lanes)
                for (int i = 0; i + 1 < lane.Length; i++)
                {
                    Vector3 a = lane[i], b = lane[i + 1];
                    if ((a.z - riverZ) * (b.z - riverZ) > 0f) continue;
                    float t = (riverZ - a.z) / (b.z - a.z);
                    float x = Mathf.Lerp(a.x, b.x, t);
                    var r = new Rect(x - 1.0f, riverZ - RiverHalfWidth - 0.4f, 2.0f, RiverHalfWidth * 2 + 0.8f);
                    bridges.Add(r);
                    Shapes.Prim(PrimitiveType.Cube, "Bridge", root, deck, new Vector3(x, 0.05f, riverZ), new Vector3(2.0f, 0.12f, r.height));
                    Shapes.Prim(PrimitiveType.Cube, "Rail", root, deck * 0.7f, new Vector3(x - 1.0f, 0.3f, riverZ), new Vector3(0.1f, 0.4f, r.height));
                    Shapes.Prim(PrimitiveType.Cube, "Rail", root, deck * 0.7f, new Vector3(x + 1.0f, 0.3f, riverZ), new Vector3(0.1f, 0.4f, r.height));
                }
        }

        bool Blocked(Vector2 c, float clearance)
        {
            if (RoadDistance(c) < RoadHalfWidth + clearance) return true;
            if (Mathf.Abs(c.x) < 6.8f && c.y > -8.5f && c.y < 1.2f) return true;   // our unit grid and city
            if (hasRiver && Mathf.Abs(c.y - riverZ) < RiverHalfWidth + clearance) return true;
            return false;
        }

        void BuildForests(Transform root, Biome biome, System.Random rng, System.Func<float, float, float> R)
        {
            int count = biome == Biome.Desert ? 2 : biome == Biome.Snow ? 8 : 7;
            var leaf = biome == Biome.Desert ? new Color(0.5f, 0.5f, 0.28f)
                     : biome == Biome.Snow ? new Color(0.18f, 0.32f, 0.28f) : new Color(0.14f, 0.34f, 0.14f);
            var trunk = new Color(0.33f, 0.24f, 0.15f);
            for (int f = 0; f < count; f++)
            {
                Vector2 c = default;
                for (int guard = 0; guard < 60; guard++)
                {
                    c = new Vector2(R(-17f, 17f), R(-4f, 22f));
                    if (!Blocked(c, 1.5f)) break;
                }
                float r = R(1.5f, 2.6f);
                forests.Add(new Circle { c = c, r = r });
                var grove = new GameObject("Forest").transform;
                grove.SetParent(root, false);
                int trees = 8 + rng.Next(8);
                for (int k = 0; k < trees; k++)
                {
                    float a = R(0, Mathf.PI * 2), d = R(0, r);
                    float x = c.x + Mathf.Cos(a) * d, z = c.y + Mathf.Sin(a) * d;
                    float y = Height(x, z), h = R(0.8f, 1.6f);
                    Shapes.Prim(PrimitiveType.Cylinder, "Trunk", grove, trunk, new Vector3(x, y + h * 0.5f, z), new Vector3(0.14f, h * 0.5f, 0.14f));
                    if (biome == Biome.Snow)
                    {
                        Shapes.Prim(PrimitiveType.Cube, "Pine", grove, leaf, new Vector3(x, y + h + 0.3f, z), new Vector3(0.7f, 0.9f, 0.7f)).transform.rotation = Quaternion.Euler(0, R(0, 90), 0);
                        Shapes.Prim(PrimitiveType.Cube, "Snow", grove, Color.white, new Vector3(x, y + h + 0.8f, z), new Vector3(0.45f, 0.25f, 0.45f));
                    }
                    else
                        Shapes.Prim(PrimitiveType.Sphere, "Leaves", grove, leaf, new Vector3(x, y + h + 0.35f, z), Vector3.one * R(0.8f, 1.3f));
                }
            }
        }

        void BuildTown(Transform root, Biome biome, System.Random rng, System.Func<float, float, float> R)
        {
            Color[] walls = biome == Biome.Desert
                ? new[] { new Color(0.85f, 0.78f, 0.62f), new Color(0.8f, 0.7f, 0.5f) }
                : new[] { new Color(0.62f, 0.6f, 0.58f), new Color(0.7f, 0.66f, 0.6f), new Color(0.55f, 0.5f, 0.48f) };
            var roof = biome == Biome.Snow ? Color.white : new Color(0.45f, 0.2f, 0.15f);
            int count = 10 + rng.Next(6);
            for (int k = 0, guard = 0; k < count && guard < 200; guard++)
            {
                // Houses line the roads in the middle of the field.
                var lane = lanes[rng.Next(lanes.Count)];
                int seg = rng.Next(lane.Length - 1);
                float t = R(0f, 1f);
                Vector3 p = Vector3.Lerp(lane[seg], lane[seg + 1], t);
                Vector3 dir = (lane[seg + 1] - lane[seg]).normalized;
                Vector3 side = new Vector3(dir.z, 0, -dir.x) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                p += side * R(1.8f, 3.2f);
                var c = new Vector2(p.x, p.z);
                if (c.y < 2f || Blocked(c, 0.9f)) continue;
                k++;
                float w = R(0.8f, 1.5f), d = R(0.8f, 1.5f), h = R(0.6f, 1.8f);
                float y = Height(p.x, p.z);
                var house = new GameObject("House").transform;
                house.SetParent(root, false);
                house.position = new Vector3(p.x, y, p.z);
                house.rotation = Quaternion.LookRotation(dir);
                Shapes.Prim(PrimitiveType.Cube, "Walls", house, walls[rng.Next(walls.Length)], new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d));
                Shapes.Prim(PrimitiveType.Cube, "Roof", house, roof, new Vector3(0, h + 0.08f, 0), new Vector3(w + 0.1f, 0.16f, d + 0.1f));
            }
        }

        void BuildRocks(Transform root, Biome biome, System.Random rng, System.Func<float, float, float> R)
        {
            var rock = biome == Biome.Desert ? new Color(0.6f, 0.5f, 0.38f) : new Color(0.45f, 0.45f, 0.47f);
            int count = biome == Biome.Desert ? 14 : 9;
            for (int k = 0, guard = 0; k < count && guard < 100; guard++)
            {
                var c = new Vector2(R(-18f, 18f), R(-3f, 23f));
                if (Blocked(c, 0.6f)) continue;
                k++;
                float s = R(0.4f, 1.2f);
                Shapes.Prim(PrimitiveType.Sphere, "Rock", root, rock, new Vector3(c.x, Height(c.x, c.y) + s * 0.2f, c.y),
                    new Vector3(s * R(1f, 1.6f), s * 0.7f, s)).transform.rotation = Quaternion.Euler(0, R(0, 180), 0);
            }
        }

        void BuildSandbags(Transform root)
        {
            // A sandbag line in front of our position, open where roads pass.
            var bag = new Color(0.62f, 0.55f, 0.4f);
            for (float x = -6.6f; x <= 6.6f; x += 0.6f)
            {
                var c = new Vector2(x, 1.3f);
                if (RoadDistance(c) < RoadHalfWidth + 0.2f) continue;
                Shapes.Prim(PrimitiveType.Cube, "Sandbag", root, bag, new Vector3(x, Height(x, 1.3f) + 0.15f, 1.3f), new Vector3(0.55f, 0.3f, 0.35f));
            }
        }

        public static Biome BiomeOf(string country)
        {
            switch (country)
            {
                case "사우디": case "이집트": case "이란": case "호주": return Biome.Desert;
                case "러시아": case "캐나다": case "몽골": return Biome.Snow;
                default: return Biome.Temperate;
            }
        }
    }
}
