using System.Collections.Generic;
using UnityEngine;

namespace WW3D
{
    public enum Biome { Temperate, Desert, Snow }

    /// <summary>
    /// Generates the battlefield's terrain features and answers gameplay questions about them.
    /// Hills: units on them get +30% range. Forest: enemies move at 60%. River: 40% except on bridges.
    /// Road: enemies move at 130%. The layout is seeded per country so each invasion has its own map.
    /// </summary>
    public class BattleTerrain
    {
        public const float HillRangeMul = 1.3f;
        const float ForestMul = 0.6f, RiverMul = 0.4f, RoadMul = 1.3f;

        struct Circle { public Vector2 c; public float r; }

        readonly List<Circle> forests = new List<Circle>();
        readonly List<Rect> rivers = new List<Rect>();
        readonly List<Rect> bridges = new List<Rect>();
        readonly List<Rect> roads = new List<Rect>();
        public bool[] HillSlots { get; private set; }

        public static Color Ground(Biome b) =>
            b == Biome.Desert ? new Color(0.78f, 0.68f, 0.45f) :
            b == Biome.Snow ? new Color(0.85f, 0.88f, 0.9f) :
            new Color(0.32f, 0.5f, 0.27f);

        public void Build(Transform root, int seed, Biome biome, Vector3[] slotPos, int capitalSlot,
                          float halfX, float halfZ)
        {
            forests.Clear(); rivers.Clear(); bridges.Clear(); roads.Clear();
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            Shapes.Prim(PrimitiveType.Cube, "Ground", root, Ground(biome), new Vector3(0, -0.1f, 0),
                new Vector3(halfX * 2 + 6, 0.2f, halfZ * 2 + 6));

            // Roads: the main attack routes, a cross through the city.
            var roadColor = biome == Biome.Snow ? new Color(0.55f, 0.55f, 0.58f) : new Color(0.38f, 0.36f, 0.34f);
            AddStrip(roads, root, "Road", roadColor, new Rect(-0.6f, -halfZ - 3, 1.2f, halfZ * 2 + 6), 0.011f);
            AddStrip(roads, root, "Road", roadColor, new Rect(-halfX - 3, -0.6f, halfX * 2 + 6, 1.2f), 0.011f);

            // River: crosses the field outside the unit grid, bridged where the road crosses plus one more.
            if (biome != Biome.Desert || rng.NextDouble() < 0.3)
            {
                var water = biome == Biome.Snow ? new Color(0.55f, 0.75f, 0.9f) : new Color(0.2f, 0.45f, 0.75f);
                var bridge = new Color(0.45f, 0.32f, 0.2f);
                bool horizontal = rng.NextDouble() < 0.5;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                if (horizontal)
                {
                    float z = side * R(5.2f, 6.2f);
                    AddStrip(rivers, root, "River", water, new Rect(-halfX - 3, z - 0.7f, halfX * 2 + 6, 1.4f), 0.012f);
                    AddStrip(bridges, root, "Bridge", bridge, new Rect(-0.9f, z - 0.9f, 1.8f, 1.8f), 0.03f);
                    float bx = R(-8f, 8f);
                    if (Mathf.Abs(bx) < 2f) bx += 4f;
                    AddStrip(bridges, root, "Bridge", bridge, new Rect(bx - 0.9f, z - 0.9f, 1.8f, 1.8f), 0.03f);
                }
                else
                {
                    float x = side * R(8f, 10f);
                    AddStrip(rivers, root, "River", water, new Rect(x - 0.7f, -halfZ - 3, 1.4f, halfZ * 2 + 6), 0.012f);
                    AddStrip(bridges, root, "Bridge", bridge, new Rect(x - 0.9f, -0.9f, 1.8f, 1.8f), 0.03f);
                    float bz = R(-5f, 5f);
                    if (Mathf.Abs(bz) < 2f) bz += 3f;
                    AddStrip(bridges, root, "Bridge", bridge, new Rect(x - 0.9f, bz - 0.9f, 1.8f, 1.8f), 0.03f);
                }
            }

            // Forests outside the unit grid (snow: pines, desert: rocky scrub).
            int forestCount = biome == Biome.Desert ? 2 : biome == Biome.Snow ? 6 : 5;
            var leaf = biome == Biome.Desert ? new Color(0.55f, 0.5f, 0.3f)
                     : biome == Biome.Snow ? new Color(0.2f, 0.35f, 0.3f) : new Color(0.15f, 0.35f, 0.15f);
            var trunk = new Color(0.35f, 0.25f, 0.15f);
            for (int f = 0; f < forestCount; f++)
            {
                Vector2 c;
                int guard = 0;
                do c = new Vector2(R(-halfX + 1, halfX - 1), R(-halfZ + 1, halfZ - 1));
                while (((Mathf.Abs(c.x) < 6.5f && Mathf.Abs(c.y) < 4.5f) || Mathf.Abs(c.x) < 1.5f || Mathf.Abs(c.y) < 1.5f) && ++guard < 50);
                float r = R(1.0f, 1.8f);
                forests.Add(new Circle { c = c, r = r });
                var grove = new GameObject("Forest").transform;
                grove.SetParent(root, false);
                int trees = 4 + rng.Next(4);
                for (int t = 0; t < trees; t++)
                {
                    float a = R(0, Mathf.PI * 2), d = R(0, r * 0.85f);
                    var p = new Vector3(c.x + Mathf.Cos(a) * d, 0, c.y + Mathf.Sin(a) * d);
                    float h = R(0.6f, 1.1f);
                    Shapes.Prim(PrimitiveType.Cylinder, "Trunk", grove, trunk, p + Vector3.up * h * 0.5f, new Vector3(0.12f, h * 0.5f, 0.12f));
                    Shapes.Prim(PrimitiveType.Sphere, "Leaves", grove, leaf, p + Vector3.up * (h + 0.25f), Vector3.one * R(0.6f, 0.9f));
                }
            }

            // Hills: a few unit slots sit on high ground.
            HillSlots = new bool[slotPos.Length];
            var hill = biome == Biome.Desert ? new Color(0.68f, 0.56f, 0.35f)
                     : biome == Biome.Snow ? new Color(0.75f, 0.78f, 0.8f) : new Color(0.42f, 0.45f, 0.25f);
            int hills = 4 + rng.Next(3);
            for (int k = 0, guard = 0; k < hills && guard < 100; guard++)
            {
                int s = rng.Next(slotPos.Length);
                if (s == capitalSlot || HillSlots[s]) continue;
                HillSlots[s] = true;
                k++;
                Shapes.Prim(PrimitiveType.Sphere, "Hill", root, hill, slotPos[s], new Vector3(1.9f, 1.0f, 1.9f));
            }
        }

        void AddStrip(List<Rect> list, Transform root, string name, Color color, Rect r, float y)
        {
            list.Add(r);
            Shapes.Prim(PrimitiveType.Cube, name, root, color, new Vector3(r.center.x, y, r.center.y),
                new Vector3(r.width, 0.02f, r.height), false);
        }

        /// <summary>Movement multiplier for an enemy at this position.</summary>
        public float SpeedMul(Vector3 pos)
        {
            var q = new Vector2(pos.x, pos.z);
            foreach (var b in bridges) if (b.Contains(q)) return 1f;
            foreach (var r in rivers) if (r.Contains(q)) return RiverMul;
            foreach (var f in forests) if ((q - f.c).sqrMagnitude < f.r * f.r) return ForestMul;
            foreach (var r in roads) if (r.Contains(q)) return RoadMul;
            return 1f;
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
