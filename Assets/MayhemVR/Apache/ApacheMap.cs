using UnityEngine;

namespace MayhemVR
{
    /// <summary>One island operation. The terrain is a deterministic height field so the same function can build
    /// the visible mesh and answer collision queries without any physics colliders.</summary>
    public sealed class ApacheMap
    {
        public string id;
        public string title;
        public string callsign;
        public string difficulty;
        public string blurb;
        public string intel;
        public string briefingText;
        public string briefingResource;

        public Color skyZenith;
        public Color skyHorizon;
        public Color sunColor;
        public Color fogColor;
        public Color waterDeep;
        public Color waterShallow;
        public Color sand;
        public Color grass;
        public Color rock;
        public Color foliage;
        public Color concrete;
        public Color metal;
        public Color darkMetal;
        public Color accent;
        public Color glow;
        public Color hazard;

        public Vector3 sunDirection;
        public float ambient = 0.42f;
        public float sunStrength = 0.72f;
        public float fogStart = 800f;
        public float fogEnd = 3600f;
        public float waveHeight = 1.0f;
        public float waveScale = 1.0f;
        public float night;
        public float starStrength;

        public float enemyRadius = 1000f;
        public float baseRadius = 215f;
        public float baseHeight = 58f;
        public float mountainHeight = 150f;
        public float passAngle = 180f;
        public float baseYaw;
        public int ridgeTowerCount = 4;
        public int aaCount = 4;
        public int siloCount = 5;
        /// <summary>Winding canyons cut from the sea through the mountain ring, each ending at an outlying depot.</summary>
        public int canyonCount = 0;
        public int perimeterTowerCount = 4;
        public int seed;

        public int weatherKind; // 0 clear, 1 snow, 2 rain, 3 ash
        public float weatherRate;
        public bool lava;
        public bool arctic;
        public bool desert;
        public bool jungle;

        public Vector3 enemyCenter = Vector3.zero;
        public Vector3 friendlyCenter = new Vector3(0f, 0f, -2450f);
        public float friendlyRadius = 300f;
        public float friendlyHeight = 25f;
        public Vector3 friendlyPadLocal = new Vector3(0f, 0f, 40f);

        public string BestKey => "ApacheStrike.Best." + id;
        public string DoneKey => "ApacheStrike.Done." + id;
        public Vector3 FriendlyPad
        {
            get
            {
                Vector3 p = friendlyCenter + friendlyPadLocal;
                p.y = FriendlyHeight(p.x, p.z);
                return p;
            }
        }

        static float Ramp(float edge0, float edge1, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, value));
        }

        static float Noise(float x, float z, int seed)
        {
            return Mathf.PerlinNoise(x + seed * 0.173f, z + seed * 0.311f);
        }

        public float Height(float x, float z)
        {
            return Mathf.Max(EnemyHeight(x, z), FriendlyHeight(x, z));
        }

        public float EnemyHeight(float x, float z)
        {
            float dx = x - enemyCenter.x;
            float dz = z - enemyCenter.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float radius = enemyRadius;
            if (d > radius * 1.35f) return -20f;
            float angle = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;

            float coast = 1f - Ramp(radius * 0.70f, radius * 1.08f, d);
            float height = Mathf.Lerp(-18f, baseHeight * 0.32f, coast);
            float inland = 1f - Ramp(radius * 0.38f, radius * 0.72f, d);
            height = Mathf.Lerp(height, baseHeight, inland);

            float ring = Ramp(radius * 0.50f, radius * 0.68f, d) * (1f - Ramp(radius * 0.88f, radius * 1.03f, d));
            float pass = 1f - Ramp(9f, 32f, Mathf.Abs(Mathf.DeltaAngle(angle, passAngle)));
            float ridge = Mathf.PerlinNoise(angle * 0.085f + seed * 0.071f, d * 0.013f + seed * 0.053f);
            float jag = Mathf.PerlinNoise(angle * 0.22f + seed * 0.131f + 7.1f, d * 0.031f) - 0.5f;
            height += ring * (1f - pass * 0.945f) * mountainHeight * (0.34f + ridge * 0.84f + jag * 0.28f);

            // Canyons: a flat floor with steep walls, cut down into whatever is there.
            var canyons = Canyons;
            for (int c = 0; c < canyons.Length; c++)
            {
                Rect box = canyonBounds[c];
                if (x < box.xMin || x > box.xMax || z < box.yMin || z > box.yMax) continue;
                float along, off = CanyonDistance(canyons[c], x, z, out along);
                if (off > CanyonFloor + CanyonWall) continue;
                float floor = Mathf.Lerp(-4f, baseHeight - 3f, Mathf.SmoothStep(0f, 1f, along));
                floor += (Noise(x * 0.05f, z * 0.05f, seed + 41) - 0.5f) * 2f;
                float wall = Ramp(CanyonFloor, CanyonFloor + CanyonWall, off);
                height = Mathf.Min(height, Mathf.Lerp(floor, height, wall * wall));
            }

            float plateau = baseHeight + (Noise(x * 0.035f, z * 0.035f, seed) - 0.5f) * 1.8f;
            float flat = 1f - Ramp(baseRadius * 0.86f, baseRadius * 1.15f, d);
            height = Mathf.Lerp(height, plateau, flat);

            // Each outlying fuel depot sits in its own levelled clearing.
            var outposts = Outposts;
            for (int i = 0; i < outposts.Length; i++)
            {
                float ox = x - outposts[i].x, oz = z - outposts[i].z;
                float pad = 1f - Ramp(40f, 66f, Mathf.Sqrt(ox * ox + oz * oz));
                if (pad > 0f) { height = Mathf.Lerp(height, baseHeight + 1.5f, pad); flat = Mathf.Max(flat, pad); }
            }

            if (coast > 0.01f)
            {
                float coastNoise = (Noise(x * 0.021f, z * 0.021f, seed + 17) - 0.5f) * 4.6f;
                height += coastNoise * (1f - flat) * Mathf.Clamp01(1f - Mathf.Abs(d - radius * 0.78f) / (radius * 0.45f));
            }

            // A shallow lagoon shelf on the approach side gives the water a bright turquoise ring.
            if (d > radius * 0.82f && d < radius * 1.03f)
                height = Mathf.Max(height, -7f + (Noise(x * 0.03f, z * 0.03f, seed + 29) - 0.5f) * 3f);

            return Mathf.Max(height, -22f);
        }

        public float FriendlyHeight(float x, float z)
        {
            float dx = x - friendlyCenter.x;
            float dz = z - friendlyCenter.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float radius = friendlyRadius;
            if (d > radius * 1.3f) return -20f;
            float coast = 1f - Ramp(radius * 0.72f, radius * 1.07f, d);
            float height = Mathf.Lerp(-18f, 7f, coast);
            float inland = 1f - Ramp(radius * 0.36f, radius * 0.76f, d);
            height = Mathf.Lerp(height, friendlyHeight, inland);
            float pad = 1f - Ramp(72f, 150f, d);
            height = Mathf.Lerp(height, friendlyHeight, pad);
            height += (Noise(x * 0.025f, z * 0.025f, seed + 71) - 0.5f) * 3.8f * (1f - pad) * coast;
            return Mathf.Max(height, -22f);
        }

        /// <summary>Two silos stay in the main base; every other silo is in its own outlying depot, spread around
        /// the island between the base and the mountain ring (never in the pass you fly in through).</summary>
        public int OutpostCount => Mathf.Max(0, siloCount - 2);
        Vector3[] outposts;
        public Vector3[] Outposts
        {
            get
            {
                if (outposts != null) return outposts;
                int n = OutpostCount;
                var list = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float jitter = (Mathf.PerlinNoise(seed * 0.37f, i * 1.7f) - 0.5f) * 22f;
                    float angle = (passAngle + (i + 1) * 360f / (n + 1) + jitter) * Mathf.Deg2Rad;
                    float distance = enemyRadius * (i % 2 == 0 ? 0.42f : 0.55f);
                    list[i] = enemyCenter + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                }
                outposts = list;
                for (int i = 0; i < n; i++) list[i].y = EnemyHeight(list[i].x, list[i].z);
                return outposts;
            }
        }
        public const float CanyonFloor = 30f, CanyonWall = 20f;
        Vector2[][] canyons;
        Rect[] canyonBounds;
        /// <summary>Each canyon is a polyline (x, z) from out at sea to the edge of an outlying depot's clearing,
        /// swinging left and right on the way so the walls hide you.</summary>
        public Vector2[][] Canyons
        {
            get
            {
                if (canyons != null) return canyons;
                var outs = Outposts; // only x and z are used, so this is safe while Outposts is still filling in heights
                int n = Mathf.Min(canyonCount, outs.Length);
                var list = new Vector2[n][];
                canyonBounds = new Rect[n];
                canyons = list;
                for (int c = 0; c < n; c++)
                {
                    Vector3 o = outs[c] - enemyCenter;
                    float endAngle = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg;
                    float endDistance = new Vector2(o.x, o.z).magnitude + 58f;
                    float startAngle = endAngle + (c % 2 == 0 ? 30f : -30f);
                    const int points = 28;
                    var path = new Vector2[points];
                    for (int i = 0; i < points; i++)
                    {
                        float t = i / (points - 1f);
                        float d = Mathf.Lerp(enemyRadius * 1.12f, endDistance, t);
                        float swing = Mathf.Sin(t * Mathf.PI * 2.4f + seed * 0.7f + c) * 9f * Mathf.Sin(t * Mathf.PI);
                        float a = (Mathf.Lerp(startAngle, endAngle, t) + swing) * Mathf.Deg2Rad;
                        path[i] = new Vector2(enemyCenter.x + Mathf.Sin(a) * d, enemyCenter.z + Mathf.Cos(a) * d);
                    }
                    list[c] = path;
                    Vector2 lo = path[0], hi = path[0];
                    foreach (var q in path) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                    float pad = CanyonFloor + CanyonWall;
                    canyonBounds[c] = Rect.MinMaxRect(lo.x - pad, lo.y - pad, hi.x + pad, hi.y + pad);
                }
                return canyons;
            }
        }

        /// <summary>Distance from (x, z) to a canyon's centre line, and how far along it (0 at sea, 1 at the depot).</summary>
        static float CanyonDistance(Vector2[] path, float x, float z, out float along)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue; along = 0f;
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector2 a = path[i], ab = path[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < best) { best = d; along = (i + t) / (path.Length - 1); }
            }
            return Mathf.Sqrt(best);
        }

        public bool NearOutpost(Vector3 p, float range)
        {
            foreach (var o in Outposts) { float dx = p.x - o.x, dz = p.z - o.z; if (dx * dx + dz * dz < range * range) return true; }
            return false;
        }

        public Vector3 BaseLocal(float localX, float localZ)
        {
            Quaternion rotation = Quaternion.Euler(0f, baseYaw, 0f);
            Vector3 p = enemyCenter + rotation * new Vector3(localX, 0f, localZ);
            p.y = EnemyHeight(p.x, p.z);
            return p;
        }

        public Vector3 BaseDirection(float localAngle)
        {
            return Quaternion.Euler(0f, baseYaw + localAngle, 0f) * Vector3.forward;
        }

        public static readonly ApacheMap[] All =
        {
            new ApacheMap
            {
                id = "coral", title = "CORAL REACH", callsign = "TALON 01", difficulty = "EASY",
                blurb = "A turquoise atoll ringed by limestone ridges. Their fuel depot sits in the open, but the southern pass is covered by four guard towers.",
                intel = "THREAT: LOW / WEATHER: CLEAR / TERRAIN: REEF & LIMESTONE",
                briefingText = "Firestorm One, this is Overlord. Your target is a fuel depot on Coral Reach, a fortified atoll ringed by limestone ridges. The only clean way in is the southern pass, and their guard towers have it zeroed. Take out the ridge towers, then hit the fuel silos in the revetments. Watch the gun emplacements around the airstrip. Good hunting.",
                briefingResource = "ApacheAudio/briefing_coral",
                skyZenith = Hex("2E78C8"), skyHorizon = Hex("FFC98C"), sunColor = Hex("FFE6B8"), fogColor = Hex("E9B98C"),
                waterDeep = Hex("063F55"), waterShallow = Hex("1EC4B2"), sand = Hex("F2DCA7"), grass = Hex("55945A"),
                rock = Hex("9CA38D"), foliage = Hex("2F7D45"), concrete = Hex("C8C2AE"), metal = Hex("52636A"),
                darkMetal = Hex("27343A"), accent = Hex("FFD166"), glow = Hex("FFE8A0"), hazard = Hex("FF5A2E"),
                sunDirection = new Vector3(-0.38f, 0.52f, -0.76f), fogStart = 1235f, fogEnd = 5070f,
                waveHeight = 0.85f, waveScale = 0.9f, seed = 101,
                ridgeTowerCount = 4, aaCount = 4, siloCount = 4, perimeterTowerCount = 4,
                weatherKind = 0, starStrength = 0.05f
            },
            new ApacheMap
            {
                id = "obsidian", title = "OBSIDIAN FORGE", callsign = "TALON 02", difficulty = "MEDIUM",
                blurb = "A black volcanic fortress under a burning sky. Lava vents light the ridges, and five fuel silos are dug into hardened revetments.",
                intel = "THREAT: MEDIUM / WEATHER: ASH / TERRAIN: BASALT & LAVA",
                briefingText = "Firestorm One, this is Overlord. Obsidian Forge is a basalt fortress built over an active vent field. Ash will cut visibility and their gunners know the approach. The pass is narrow. Drop the ridge towers first, then work the revetments and burn every silo. Keep clear of the lava glow on the north ridge. You are cleared hot.",
                briefingResource = "ApacheAudio/briefing_obsidian",
                skyZenith = Hex("2A1028"), skyHorizon = Hex("FF5A33"), sunColor = Hex("FFB45B"), fogColor = Hex("4B2522"),
                waterDeep = Hex("090D14"), waterShallow = Hex("1C3A44"), sand = Hex("2C2A2C"), grass = Hex("4B3A31"),
                rock = Hex("2B2026"), foliage = Hex("5B3B2B"), concrete = Hex("3C3A3B"), metal = Hex("5A4A45"),
                darkMetal = Hex("1A1719"), accent = Hex("FF7A2F"), glow = Hex("FFD27A"), hazard = Hex("FFCF3A"),
                sunDirection = new Vector3(0.18f, 0.25f, -0.95f), fogStart = 806f, fogEnd = 3900f,
                waveHeight = 1.25f, waveScale = 1.15f, night = 0.35f, starStrength = 0.35f, seed = 202,
                ridgeTowerCount = 4, aaCount = 4, siloCount = 5, perimeterTowerCount = 4,
                weatherKind = 3, weatherRate = 26f, lava = true, baseYaw = 15f, passAngle = 193f, canyonCount = 1
            },
            new ApacheMap
            {
                id = "whiteout", title = "WHITEOUT FJORD", callsign = "TALON 03", difficulty = "MEDIUM",
                blurb = "A frozen naval outpost wedged between snow-capped walls. Five silos hide beneath camouflage netting while flak batteries sweep the pass.",
                intel = "THREAT: MEDIUM / WEATHER: SNOW / TERRAIN: FJORD & ICE",
                briefingText = "Firestorm One, this is Overlord. Whiteout Fjord is a cold-weather fuel depot cut into a glacial pass. Snow is falling and the ridge towers are dug in above the approach. Their anti-air batteries are radar-guided, so use the terrain and hit the towers before you commit to the base. Five silos are under camo nets. Bring them down and get home.",
                briefingResource = "ApacheAudio/briefing_whiteout",
                skyZenith = Hex("6FA8D8"), skyHorizon = Hex("E8F4FF"), sunColor = Hex("FFF3D6"), fogColor = Hex("D4E6F0"),
                waterDeep = Hex("123B57"), waterShallow = Hex("4AA1B5"), sand = Hex("D8DDE0"), grass = Hex("CFD8D3"),
                rock = Hex("778A95"), foliage = Hex("3E6A63"), concrete = Hex("B9C4C8"), metal = Hex("6A7B83"),
                darkMetal = Hex("34454C"), accent = Hex("6FDCFF"), glow = Hex("B8F4FF"), hazard = Hex("FF8A3D"),
                sunDirection = new Vector3(-0.22f, 0.42f, -0.88f), fogStart = 676f, fogEnd = 3575f,
                waveHeight = 1.1f, waveScale = 1.0f, seed = 303,
                ridgeTowerCount = 4, aaCount = 5, siloCount = 5, perimeterTowerCount = 4,
                weatherKind = 1, weatherRate = 48f, arctic = true, baseYaw = -12f, passAngle = 167f, canyonCount = 2
            },
            new ApacheMap
            {
                id = "dune", title = "DUNE CITADEL", callsign = "TALON 04", difficulty = "HARD",
                blurb = "A desert fortress carved into a red mesa. Five silos sit behind blast walls, and every ridge gun has a clear shot down the canyon.",
                intel = "THREAT: HIGH / WEATHER: DUST / TERRAIN: MESA & CANYON",
                briefingText = "Firestorm One, this is Overlord. Dune Citadel is a desert fuel depot built into a red mesa. The canyon pass is wide but exposed, and they have five ridge towers watching every metre. AA batteries are dug into the base perimeter. Clear the towers, use the dust for cover, and put rockets into the revetments. Five silos. No mistakes.",
                briefingResource = "ApacheAudio/briefing_dune",
                skyZenith = Hex("2E6BB0"), skyHorizon = Hex("FFD08A"), sunColor = Hex("FFF0C0"), fogColor = Hex("E3B982"),
                waterDeep = Hex("1B5870"), waterShallow = Hex("2CB7B0"), sand = Hex("E7C27B"), grass = Hex("A58B4E"),
                rock = Hex("B78E55"), foliage = Hex("6B7C3A"), concrete = Hex("D2B47D"), metal = Hex("6D6658"),
                darkMetal = Hex("3B352C"), accent = Hex("FFB347"), glow = Hex("FFE1A0"), hazard = Hex("FF5A2E"),
                sunDirection = new Vector3(0.32f, 0.58f, -0.75f), fogStart = 1014f, fogEnd = 4290f,
                waveHeight = 0.75f, waveScale = 0.85f, seed = 404,
                ridgeTowerCount = 5, aaCount = 4, siloCount = 5, perimeterTowerCount = 4,
                weatherKind = 0, desert = true, baseYaw = 24f, passAngle = 180f, canyonCount = 2
            },
            new ApacheMap
            {
                id = "emerald", title = "EMERALD VEIL", callsign = "TALON 05", difficulty = "VETERAN",
                blurb = "A jungle fortress swallowed by green. Rain and mist hide six fuel silos, and the densest flak net in the theatre guards the final approach.",
                intel = "THREAT: VETERAN / WEATHER: MONSOON / TERRAIN: JUNGLE & RIVER",
                briefingText = "Firestorm One, this is Overlord. Emerald Veil is a jungle fuel complex hidden under the canopy. Monsoon rain will mask your run, but it will also mask their guns. Six silos are dispersed through the base. Five ridge towers and a heavy AA net cover the only pass. This is the deepest strike we have asked of you. Clear the ridge, find every silo, and bring the aircraft home.",
                briefingResource = "ApacheAudio/briefing_emerald",
                skyZenith = Hex("204C55"), skyHorizon = Hex("9BD3A8"), sunColor = Hex("E8FFCD"), fogColor = Hex("7FA48B"),
                waterDeep = Hex("073D3E"), waterShallow = Hex("27A08A"), sand = Hex("C9BB86"), grass = Hex("2D6B3D"),
                rock = Hex("5F7163"), foliage = Hex("1F5A31"), concrete = Hex("7D8B77"), metal = Hex("455852"),
                darkMetal = Hex("24332F"), accent = Hex("8DFF9D"), glow = Hex("D2FFB0"), hazard = Hex("FF6A3D"),
                sunDirection = new Vector3(-0.5f, 0.32f, -0.8f), fogStart = 546f, fogEnd = 3120f,
                waveHeight = 1.3f, waveScale = 1.2f, seed = 505,
                ridgeTowerCount = 5, aaCount = 5, siloCount = 6, perimeterTowerCount = 5,
                weatherKind = 2, weatherRate = 42f, jungle = true, baseYaw = 30f, passAngle = 208f
            }
        };

        static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return c;
            return Color.magenta;
        }
    }
}
