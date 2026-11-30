using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private const int ForestPixelsPerUnit = 16;
        private static readonly Color32[] Bark = {
            new Color32(36,30,39,255), new Color32(62,40,44,255),
            new Color32(101,59,48,255), new Color32(145,86,56,255),
            new Color32(185,119,69,255)
        };
        private static readonly Color32[] Fern = {
            new Color32(36,57,46,255), new Color32(65,85,43,255),
            new Color32(111,131,51,255), new Color32(164,177,65,255),
            new Color32(211,208,105,255)
        };
        private const float BranchUnderhang = 1.5f;
        private float[] branchTrees;
        private Transform distantForest;

        private Sprite PaintPixels(int width, int height, System.Func<int, int, Color32> sample)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = sample(x, y);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f,
                ForestPixelsPerUnit, 0, SpriteMeshType.FullRect);
            forestTextures.Add(texture);
            forestSprites.Add(sprite);
            return sprite;
        }

        private static readonly Color32 TrunkShade = new Color32(51, 70, 71, 255);

        private void BuildGiantTrunks(float[] anchors, int area)
        {
            branchTrees = anchors;
            for (int i = 0; i < anchors.Length; i++)
            {
                float x = anchors[i];
                bool dominant = (i + area) % 2 == 0;
                float leftGap = i == 0 ? 13f : x - anchors[i - 1];
                float rightGap = i == anchors.Length - 1 ? 13f : anchors[i + 1] - x;
                float width = Mathf.Min(dominant ? 17f : 13.5f, Mathf.Min(leftGap, rightGap) * .94f);
                float seed = x + area * 17f;
                float crownY = dominant ? 22.8f : 21.35f;
                float trunkBottom = -6.5f;
                Vector2 size = new Vector2(width * 1.23f, crownY + 2f - trunkBottom);
                ForestBlock("Ancient trunk • background", new Vector2(x, trunkBottom + size.y * .5f),
                    size, Color.white, false, -12, PaintGiantTrunk(size, seed));
                var crownSize = new Vector2(width * 1.42f, dominant ? 7.6f : 7f);
                ForestBlock("Ancient crown • background", new Vector2(x, crownY), crownSize,
                    Color.white, false, -11, PaintGiantCrown(crownSize, seed));
                var leafSize = new Vector2(width * .38f, 1.9f);
                float side = dominant ? -1f : 1f;
                ForestBlock("Side foliage • background", new Vector2(x + width * .29f * side, crownY - 7.3f),
                    leafSize, new Color(.74f, .79f, .71f), false, -13, PaintGiantCrown(leafSize, seed + 13f));
                ForestBlock("Side foliage • background", new Vector2(x - width * .32f * side, crownY - 12.4f),
                    leafSize, new Color(.62f, .72f, .68f), false, -13, PaintGiantCrown(leafSize, seed + 26f));
            }
        }

        private Sprite PaintGiantTrunk(Vector2 size, float seed)
        {
            const int grainWidth = 360;
            const int grainHeight = 80;
            trunkGrain ??= ReadTreeArt("TrunkGrain", new RectInt(295, 488, grainWidth, grainHeight));
            int width = Mathf.RoundToInt(size.x * ForestPixelsPerUnit);
            int height = Mathf.RoundToInt(size.y * ForestPixelsPerUnit);
            return PaintPixels(width, height, (x, y) =>
            {
                float lift = y / (float)height;
                float sway = Mathf.Sin(lift * 8f + seed) * .065f + Mathf.Sin(lift * 19f + seed) * .013f;
                float u = (x + .5f) / width - .5f - sway;
                float baseFlare = Mathf.Pow(1f - Mathf.Clamp01(lift / .34f), 1.6f);
                float upper = Mathf.InverseLerp(.64f, 1f, lift);
                float waist = Mathf.Lerp(.292f, .186f, lift) + baseFlare * .14f - upper * .10f;
                float edgeWaver = Mathf.Sin(y * .088f + seed) * .007f;
                float centerBark = Mathf.Abs(u) / (waist + edgeWaver);
                float barkEdge = centerBark;
                if (upper > 0f)
                {
                    float spread = Mathf.Pow(upper, .81f);
                    float forkWidth = Mathf.Lerp(.113f, .040f, upper);
                    float leftFork = Mathf.Abs(u + spread * .31f) / forkWidth;
                    float rightFork = Mathf.Abs(u - spread * .34f) / (forkWidth * .86f);
                    barkEdge = Mathf.Min(barkEdge, Mathf.Min(leftFork, rightFork));
                }
                if (barkEdge > 1f) return default;

                float grainX = u * width + y * .054f + Mathf.Sin(y * .041f + u * 15f + seed) * 8f;
                float furrow = Mathf.PerlinNoise(grainX * .097f + 51f, y * .023f + seed);
                float grain = Mathf.PerlinNoise(grainX * .034f + seed + 30f, y * .011f + 11f);
                float facingLight = Mathf.Clamp01(1f - Mathf.Abs(u + .05f) * 2.9f);
                float edgeShade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, barkEdge));
                int band = Mathf.Clamp(Mathf.FloorToInt(furrow * 3.5f + grain * 2f + facingLight * .68f - edgeShade * 1.75f), 0, 4);
                int barkX = Mathf.RoundToInt(Mathf.Clamp01(.5f + (grainX - y * .048f) / (width * .94f)) * (grainWidth - 1));
                int barkY = Mathf.FloorToInt(Mathf.PingPong(y * .57f + seed, grainHeight - 1));
                Color32 fragment = trunkGrain[barkY * grainWidth + barkX];
                Color wood = fragment.a == 0 ? Bark[band] : Color32.Lerp(Bark[band], fragment, .38f);

                float knotY = Mathf.Repeat(lift * 2.6f + seed * .049f, 1f) - .57f;
                float knotX = u - .11f * Mathf.Sin(Mathf.Floor(lift * 2.6f + seed * .049f) * 4f + seed);
                float knotAcross = (knotX + knotY * .21f) / .042f;
                float knotAlong = knotY / .077f;
                float knot = knotAcross * knotAcross + knotAlong * knotAlong;
                if (knot < .89f + (furrow - .5f) * .55f && centerBark < .79f)
                    wood = Color.Lerp(wood, knot < .50f ? Bark[0] : Bark[3], .72f);

                // Narrow, interrupted ridges follow the trunk around knots. Their lit edges
                // keep the old bark legible without giving the scenery a platform outline.
                float grainLine = grainX * .102f + Mathf.Sin(y * .019f + seed) * .65f + grain * 1.7f;
                grainLine += Mathf.Exp(-Mathf.Abs(knot - 1f) * 1.8f) * .42f;
                float ridge = Mathf.Repeat(grainLine, 1f);
                if (furrow > .35f && ridge < .15f)
                    wood = Color.Lerp(wood, Bark[0], furrow > .51f ? .55f : .27f);
                else if (ridge < .30f && ridge >= .15f && grain > .44f)
                    wood = Color.Lerp(wood, Bark[4], .40f);
                float moss = Mathf.PerlinNoise(grainX * .079f + seed + 35f, y * .028f);
                if (moss > .66f && band > 1 && ridge < .52f)
                    wood = Color.Lerp(wood, Fern[moss > .76f && ridge < .28f ? 3 : 1], .51f);
                return Color.Lerp(wood, TrunkShade, .26f + edgeShade * .25f);
            });
        }

        private Sprite PaintGiantCrown(Vector2 size, float seed)
        {
            int width = Mathf.RoundToInt(size.x * ForestPixelsPerUnit);
            int height = Mathf.RoundToInt(size.y * ForestPixelsPerUnit);
            var lobes = new[] {
                new Vector4(.15f, .43f, .17f, .26f), new Vector4(.29f, .57f, .23f, .33f),
                new Vector4(.50f, .64f, .24f, .32f), new Vector4(.72f, .56f, .24f, .31f),
                new Vector4(.87f, .40f, .17f, .25f), new Vector4(.45f, .36f, .32f, .26f)
            };
            var positions = new System.Random(Mathf.RoundToInt(seed * 71f));
            for (int i = 0; i < lobes.Length; i++)
                lobes[i].y += (float)positions.NextDouble() * .12f - .06f;
            return PaintPixels(width, height, (x, y) =>
            {
                float u = x / (float)width;
                float v = y / (float)height;
                float fullness = 0f;
                foreach (Vector4 lobe in lobes)
                {
                    float dx = (u - lobe.x) / lobe.z;
                    float dy = (v - lobe.y) / lobe.w;
                    fullness = Mathf.Max(fullness, 1f - dx * dx - dy * dy);
                }
                float cluster = Mathf.PerlinNoise(x * .109f + seed, y * .14f + 12f);
                float leaf = Mathf.PerlinNoise(x * .44f + seed, y * .47f);
                if (fullness <= 0f || fullness < .28f - cluster * .34f ||
                    (fullness < .24f && leaf < .27f)) return default;
                float lit = (v - .22f) * 1.55f + (cluster - .5f) * 2.25f + (leaf - .5f) * .56f;
                int tone = Mathf.Clamp(Mathf.FloorToInt(lit * 3.1f), 0, 4);
                return Color32.Lerp(Fern[tone], TrunkShade, tone <= 1 ? .35f : .13f);
            });
        }

        private void AddBoughRoot(float left, float right, float top, float rootX)
        {
            float trunkX = branchTrees[0];
            foreach (float candidate in branchTrees)
                if (Mathf.Abs(candidate - rootX) < Mathf.Abs(trunkX - rootX)) trunkX = candidate;

            float width = right - left;
            float direction = rootX > (left + right) * .5f ? -1f : 1f;
            float joinX = rootX + direction * Mathf.Min(width * .29f, 3.1f);
            // Start inside live bark even when the walkable shelf begins several units away.
            float baseX = direction > 0f ? Mathf.Min(trunkX - .85f, joinX - 1.9f)
                : Mathf.Max(trunkX + .85f, joinX + 1.9f);
            float drop = Mathf.Clamp(1.65f + Mathf.Abs(joinX - baseX) * .31f, 2.25f, 4.5f);
            float artLeft = Mathf.Min(baseX, joinX);
            float artWidth = Mathf.Abs(joinX - baseX);
            float artHeight = drop + 1.7f;
            int pixelsX = Mathf.CeilToInt(artWidth * ForestPixelsPerUnit);
            int pixelsY = Mathf.CeilToInt(artHeight * ForestPixelsPerUnit);
            float seed = Mathf.Abs(rootX * 4.7f + top * 11.3f);
            Sprite art = PaintPixels(pixelsX, pixelsY, (x, y) =>
            {
                float u = (x + .5f) / pixelsX;
                if (direction < 0f) u = 1f - u;
                float depth = (pixelsY - y - .5f) / pixelsY * artHeight;
                float curve = Mathf.Lerp(.32f, drop, Mathf.Pow(1f - u, 1.7f));
                curve += Mathf.Sin(u * Mathf.PI * 2f + seed) * .21f * Mathf.Sin(u * Mathf.PI);
                float radius = Mathf.Lerp(.39f, 1.22f, Mathf.Pow(1f - u, .68f));
                float edge = (depth - curve) / radius;
                if (Mathf.Abs(edge) > 1f) return default;

                float flow = Mathf.PerlinNoise(u * 8.8f + seed, edge * 2.3f + Mathf.Sin(u * 8f) * .52f + 6f);
                int band = Mathf.Clamp(Mathf.FloorToInt(flow * 4.3f + 1.4f - Mathf.Max(0f, edge) * 1.55f), 1, 4);
                if (edge > .88f && u > .50f) band = 1;
                Color wood = Color.Lerp(Bark[band], TrunkShade, Mathf.Lerp(.39f, .15f, u));
                wood.a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / .32f)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / .075f));
                return wood;
            });
            ForestBlock("Bough root • background", new Vector2(artLeft + artWidth * .5f, top - artHeight * .5f),
                new Vector2(artWidth, artHeight), Color.white, false, -3, art);
        }

        private Sprite PaintTrunk(Vector2 size, float seed, bool climbable)
        {
            int width = Mathf.RoundToInt(size.x * ForestPixelsPerUnit);
            int height = Mathf.RoundToInt(size.y * ForestPixelsPerUnit);
            return PaintPixels(width, height, (x, y) =>
            {
                float bend = Mathf.Sin(y * .012f + seed) * width * .08f;
                float center = width * .5f + bend;
                float distance = Mathf.Abs(x - center);
                float edge = width * (.39f + .035f * Mathf.Sin(y * .026f + seed));
                if (!climbable && distance > edge) return default;
                float warp = y * .07f + Mathf.Sin(y * .041f + x * .09f + seed) * 4f;
                float ridges = Mathf.PerlinNoise((x - bend + warp) * .16f + 30f, y * .018f + seed);
                float splits = Mathf.PerlinNoise((x - bend + warp) * .066f + 12f, y * .009f + 8f);
                int band = Mathf.Clamp(Mathf.FloorToInt((ridges * .61f + splits * .39f) * 5.8f), 0, 4);
                if (!climbable && distance > edge - 4) band = Mathf.Min(band, 1);
                Color wood = Bark[band];
                float moss = Mathf.PerlinNoise(x * .039f + seed, y * .035f);
                if (moss > .69f && band > 1) wood = Color.Lerp(wood, Fern[2], .64f);
                return climbable ? wood : Color.Lerp(wood, new Color32(46,67,70,255), .49f);
            });
        }

        private const string TreeArtPath = "ForestDemo/AncientTree/";
        private static readonly RectInt[] TipCrops = {
            new RectInt(81, 355, 928, 274),
            new RectInt(48, 138, 984, 400),
            new RectInt(73, 273, 929, 361),
            new RectInt(0, 301, 932, 520)
        };
        private readonly TreeArtStrip[] boughTips = new TreeArtStrip[4];
        private TreeArtStrip boughMiddle;
        private Color32[] trunkGrain;

        private sealed class TreeArtStrip
        {
            private readonly Color32[] pixels;
            private readonly int[] surface;
            private readonly int width;
            private readonly int height;
            public TreeArtStrip(Color32[] pixels, int width, int height)
            {
                this.pixels = pixels;
                this.width = width;
                this.height = height;
                surface = new int[width];
                for (int x = 0; x < width; x++)
                {
                    int y = 0;
                    while (y < height && pixels[y * width + x].a == 0) y++;
                    surface[x] = y;
                }
            }

            public Color32 Sample(float u, float depth)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt(u * width), 0, width - 1);
                int y = surface[x] + Mathf.RoundToInt(depth);
                return y >= 0 && y < height ? pixels[y * width + x] : default;
            }
        }

        private static Color32[] ReadTreeArt(string name, RectInt crop)
        {
            var texture = Resources.Load<Texture2D>(TreeArtPath + name);
            var source = texture.GetPixels32();
            int width = texture.width;
            int height = texture.height;
            var pixels = new Color32[crop.width * crop.height];
            // Read the original plate from its top edge, masking its pale backing.
            for (int y = 0; y < crop.height; y++)
            for (int x = 0; x < crop.width; x++)
            {
                Color32 pixel = source[(height - 1 - crop.y - y) * width + crop.x + x];
                if (pixel.r > 178 && pixel.g > 178 && pixel.b > 172 &&
                    Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) - Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b)) < 28)
                    pixel.a = 0;
                pixels[y * crop.width + x] = pixel;
            }
            Resources.UnloadAsset(texture);
            return pixels;
        }

        private Sprite PaintBranch(float left, float right, float top, float rootX)
        {
            const int height = 37;
            int width = Mathf.CeilToInt((right - left) * ForestPixelsPerUnit);
            bool towardLeft = rootX > (left + right) * .5f;
            int style = Mathf.Abs(Mathf.RoundToInt(left * 13f + right * 71f + top * 123f)) % TipCrops.Length;
            RectInt tipCrop = TipCrops[style];
            if (boughTips[style] == null)
                boughTips[style] = new TreeArtStrip(ReadTreeArt("Tip0" + (style + 1), tipCrop),
                    tipCrop.width, tipCrop.height);
            if (boughMiddle == null)
            {
                var middleCrop = new RectInt(1, 278, 796, 377);
                boughMiddle = new TreeArtStrip(ReadTreeArt("BoughMiddle", middleCrop),
                    middleCrop.width, middleCrop.height);
            }

            TreeArtStrip tip = boughTips[style];
            float tipWidth = Mathf.Min(width * .58f, 76f);
            float middleWidth = width - tipWidth;
            return PaintPixels(width, height, (x, y) =>
            {
                int along = towardLeft ? width - 1 - x : x;
                int depth = height - 1 - y;
                // The grassy surface stays aligned with the single walkable collider.
                int mossStep = Mathf.PerlinNoise(along * .18f, top + 30f) > .58f ? 0 : 1;
                if (depth < mossStep) return default;
                float shoulder = Mathf.Clamp01(1f - along / Mathf.Max(8f, middleWidth));
                float sourceDepth = (depth - mossStep) * Mathf.Lerp(14f, 10.5f, shoulder);
                Color32 pixel;
                if (along < middleWidth - 2f)
                    pixel = boughMiddle.Sample(along / middleWidth, sourceDepth);
                else
                {
                    Color32 tipPixel = tip.Sample((along - middleWidth) / tipWidth, sourceDepth * (style == 3 ? 1.28f : 1.08f));
                    Color32 middlePixel = boughMiddle.Sample(along / middleWidth, sourceDepth);
                    pixel = Color32.Lerp(middlePixel, tipPixel, Mathf.InverseLerp(middleWidth - 2f, middleWidth + 3f, along));
                }
                bool moss = pixel.g > pixel.r * .94f && pixel.g > pixel.b * 1.28f;
                Color32 toned = Color32.Lerp(pixel, moss ? Fern[3] : Bark[2], moss ? .16f : .08f);
                toned.a = pixel.a;
                return toned;
            });
        }

        private readonly Sprite[,] branchPlants = new Sprite[3, 4];

        private void AddBranchPlants(float left, float right, float top, float? stumpX, bool hangVines = true)
        {
            float width = right - left;
            int seed = Mathf.Abs(Mathf.RoundToInt(left * 113f + right * 67f + top * 249f));
            var random = new System.Random(seed);
            int count = width < 4.5f ? random.Next(2) : width < 8f ? 1 : width < 13f ? 2 : 3;
            int kind = random.Next(3);
            int variant = random.Next(4);
            for (int i = 0; i < count; i++)
            {
                float fraction = (i + .32f + .36f * (float)random.NextDouble()) / count;
                float x = Mathf.Lerp(left + .65f, right - .65f, fraction);
                if (stumpX.HasValue && Mathf.Abs(stumpX.Value - x) < 1.18f) continue;
                int plant = (kind + i) % 3;
                int style = (variant + i * 3) % 4;
                Sprite art = branchPlants[plant, style];
                if (art == null)
                {
                    switch (plant)
                    {
                        case 0: art = PaintShelfMushrooms(style); break;
                        case 1: art = PaintTulips(style); break;
                        default: art = PaintBerryShrub(style); break;
                    }
                    branchPlants[plant, style] = art;
                }
                Vector2 size = art.bounds.size * (plant == 2 ? .82f : .73f);
                var prop = ForestBlock(plant == 0 ? "Mushrooms" : plant == 1 ? "Tulips" : "Berry shrub",
                    new Vector2(x, top + size.y * .5f - .085f), size, Color.white, false, -1, art);
                prop.GetComponentInChildren<SpriteRenderer>().flipX = random.Next(2) == 0;
            }

            if (hangVines && width >= 5f && random.Next(5) != 0)
            {
                float x = Mathf.Lerp(left, right, .24f + .49f * (float)random.NextDouble());
                DrawVine(new Vector2(x, top - .28f), .95f + (float)random.NextDouble() * 1.15f, -2);
            }
        }

        private static readonly Color32[] MushroomRed = {
            new Color32(71, 40, 44, 255), new Color32(149, 63, 56, 255),
            new Color32(216, 88, 68, 255), new Color32(246, 157, 104, 255)
        };
        private static readonly Color32[] MushroomBlue = {
            new Color32(38, 56, 77, 255), new Color32(54, 93, 135, 255),
            new Color32(77, 139, 176, 255), new Color32(141, 199, 208, 255)
        };

        private Sprite PaintShelfMushrooms(int style)
        {
            int width = style % 2 == 0 ? 22 : 18;
            return PaintPixels(width, 16, (x, y) =>
            {
                Color32 main = MushroomPixel(x - (width - 8), y, 6, 14 + style % 2, style >= 2);
                if (main.a != 0) return main;
                return MushroomPixel(x - 5, y, 4 + style % 2, 9 + style % 2, style == 3);
            });
        }

        private static Color32 MushroomPixel(int x, int y, int radius, int top, bool blue)
        {
            Color32[] caps = blue ? MushroomBlue : MushroomRed;
            int capBase = top / 2;
            int half = radius - Mathf.Max(0, y - top + 3) - (y == capBase ? 1 : 0);
            if (y >= capBase && y <= top && Mathf.Abs(x) <= half)
            {
                if (y == capBase || Mathf.Abs(x) == half) return caps[0];
                if ((x == -2 && y == top - 1) || (x == 2 && y == top - 3) ||
                    (x == 0 && y == capBase + 2) || (x == -4 && y == capBase + 2))
                    return new Color32(247, 226, 182, 255);
                return caps[y <= capBase + 1 ? 1 : y >= top - 1 ? 3 : 2];
            }
            if (y < capBase && Mathf.Abs(x) <= (y <= 2 ? 2 : 1))
            {
                if (y == 0 || x == 2) return Bark[2];
                return x < 0 ? new Color32(237, 206, 153, 255) : new Color32(169, 123, 88, 255);
            }
            return default;
        }

        private static readonly Color32[] TulipPetals = {
            new Color32(221, 123, 120, 255), new Color32(231, 184, 98, 255),
            new Color32(150, 138, 208, 255), new Color32(129, 187, 197, 255)
        };

        private Sprite PaintTulips(int style)
        {
            int height = 15 + style % 2;
            return PaintPixels(16, height, (x, y) =>
            {
                int stem = y > 5 ? 7 + (style & 1) : 7;
                int dx = x - stem;
                if (y >= height - 6)
                {
                    int crown = y == height - 1 ? 2 : 3 - (y == height - 6 ? 1 : 0);
                    if (Mathf.Abs(dx) > crown || (dx == 0 && y == height - 1)) return default;
                    Color petal = TulipPetals[style];
                    if (y == height - 6 || dx == crown) return Color.Lerp(petal, Bark[1], .55f);
                    return dx < 0 ? Color.Lerp(petal, Color.white, .25f) : petal;
                }
                if (dx == 0) return Fern[3];
                int side = dx < 0 ? -1 : 1;
                int foot = 1 + (side < 0 ? style % 3 : 2);
                if (Mathf.Abs(dx) < 6 && y >= foot + Mathf.Abs(dx) / 2 &&
                    y <= foot + 2 + Mathf.Abs(dx) / 2)
                    return y == foot + 2 + Mathf.Abs(dx) / 2 ? Fern[3] : Fern[1];
                if (style >= 2 && x >= 10 && x <= 13 && y == 10) return TulipPetals[(style + 1) % 4];
                if (style >= 2 && x == 11 && y >= 5 && y < 10) return Fern[2];
                return default;
            });
        }

        private Sprite PaintBerryShrub(int style)
        {
            int width = 21 + style * 2;
            int height = 13 + style % 2 * 2;
            return PaintPixels(width, height, (x, y) =>
            {
                float u = (x + .5f) / width;
                float v = (y + .5f) / height;
                float a = 1f - Mathf.Pow((u - .28f) / .29f, 2f) - Mathf.Pow((v - .31f) / .36f, 2f);
                float b = 1f - Mathf.Pow((u - (.49f + style * .02f)) / .29f, 2f) - Mathf.Pow((v - .51f) / .49f, 2f);
                float c = 1f - Mathf.Pow((u - .77f) / .24f, 2f) - Mathf.Pow((v - .32f) / .32f, 2f);
                float edge = Mathf.Max(a, Mathf.Max(b, c));
                float fleck = Mathf.PerlinNoise(x * .36f + style * 13, y * .44f + 11f);
                if (edge < .07f + (fleck - .5f) * .35f) return default;
                if (edge < .28f || y == 0) return Fern[0];
                if ((x == width / 3 && y == 5 + (style & 1)) ||
                    (style != 0 && x >= width * .69f && x <= width * .76f && y == 6) ||
                    (x == width / 2 && y == height - 5))
                    return new Color32(200, 103, 86, 255);
                int band = Mathf.Clamp(Mathf.FloorToInt(fleck * 4.2f + v * .7f), 1, 3);
                return Fern[band];
            });
        }

        private void AddForestStump(float x, float top)
        {
            int style = Mathf.Abs(Mathf.RoundToInt(x * 39f + top * 71f)) % 4;
            var size = new Vector2(1.05f + style * .10f, .43f + style * .035f);
            Sprite art = PaintPixels(23, 13, (px, py) =>
            {
                float u = (px - 11f) / 11f;
                float y = 12f - py;
                float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float lid = 2f - cap * 2.1f;
                float rim = 2f + cap * 2.25f;
                if (y < lid || Mathf.Abs(u) > 1f || (y > 11 && Mathf.Abs(u) > .81f)) return default;
                float weather = Mathf.PerlinNoise(px * .22f + style * 16f, py * .34f);
                if (y <= rim)
                {
                    if (weather > .56f && (style % 2 == 0 ? u < .58f : u > -.32f))
                        return Fern[y < lid + 1.2f ? 4 : 3];
                    int rings = Mathf.FloorToInt(Mathf.Sqrt(u * u * 6.4f + Mathf.Pow((y - 2f) * .35f, 2f)) * 3f);
                    return rings % 2 == 0 ? new Color32(220, 164, 101, 255) : Bark[3];
                }
                if (y >= 11.5f || Mathf.Abs(u) > .9f) return Bark[0];
                if (y <= rim + 2f && weather > .65f) return Fern[2];
                float grain = Mathf.PerlinNoise((px + y * y * .022f) * .23f + style * 6f, 8f + y * .09f);
                return Bark[Mathf.Clamp(Mathf.FloorToInt(grain * 4.65f + .7f), 1, 4)];
            });
            var stump = ForestBlock("Mossy stump", new Vector2(x, top + size.y * .5f), size,
                Color.white, true, 1, art);
            stump.GetComponent<Ground>().GroundColor = Bark[3];
        }

        private void DrawVine(Vector2 top, float height, int order, bool climbable = false)
        {
            int variant = Mathf.Abs(Mathf.RoundToInt(top.x * 13f + top.y * 26f + height * 11f)) % 5;
            int rows = Mathf.Max(5, Mathf.RoundToInt(height * ForestPixelsPerUnit));
            int width = climbable ? 19 : 15;
            int[] stem = new int[rows];
            for (int depth = 0; depth < rows; depth++)
            {
                float bend = Mathf.Sin(depth * (.14f + variant * .017f) + variant * .71f) * (1.3f + variant * .23f);
                stem[depth] = width / 2 + Mathf.RoundToInt(bend + Mathf.Sin(depth * .092f) * .75f);
            }

            int spacing = (climbable ? 12 : 10) + variant % 3;
            Sprite art = PaintPixels(width, rows, (x, y) =>
            {
                int depth = rows - 1 - y;
                int dx = x - stem[depth];
                bool thinTip = depth > rows - 5;
                if (dx == 0) return climbable ? Fern[3] : Fern[2];
                if (Mathf.Abs(dx) == 1 && !thinTip) return climbable ? Fern[2] : Fern[1];
                if (climbable && depth % 18 < 12 && dx == -2 - variant % 2) return Fern[1];

                int joint = (depth + variant * 2) / spacing;
                int leafRow = (depth + variant * 2) % spacing;
                int side = (joint + variant) % 2 == 0 ? -1 : 1;
                int fromStem = dx * side;
                int reach = climbable ? 6 : 4 + joint % 2;
                // A leaf starts at its stem and droops into a tapered point.
                if (fromStem > 0 && fromStem <= reach && leafRow >= fromStem / 2 &&
                    leafRow <= Mathf.Min(6, fromStem / 2 + Mathf.Min(fromStem, reach - fromStem + 1)) && !thinTip)
                    return Fern[leafRow < fromStem / 2 + 2 ? (climbable ? 4 : 3) : (climbable ? 3 : 2)];
                return default;
            });
            ForestBlock(climbable ? "Climbing vine" : "Hanging vine", top + Vector2.down * (height * .5f),
                new Vector2(width / (float)ForestPixelsPerUnit, height), Color.white, false, order, art);
        }

        private Sprite PaintLantern(bool lit)
        {
            return PaintPixels(12, 14, (x, y) =>
            {
                if (y == 13 || y == 0)
                    return x >= 4 && x <= 7 ? Bark[2] : default;
                if (y >= 11 || y <= 2)
                    return x >= 1 && x <= 10 ? Bark[1] : default;
                if (x == 0 || x == 11) return default;
                if (x <= 2 || x >= 9) return Bark[2];
                if (!lit) return new Color32(65, 58, 51, 255);
                return y >= 5 && y <= 9 && x >= 4 && x <= 7
                    ? new Color32(255, 239, 161, 255) : new Color32(229, 157, 65, 255);
            });
        }

        private void BuildForestDistance()
        {
            var layer = new GameObject("Distant forest • parallax");
            distantForest = layer.transform;
            distantForest.SetParent(forestRoot.transform, false);
            Sprite mist = TrailArt("Mistwood");
            if (mist == null)
            {
                mist = PaintPixels(640, 352, (x, y) =>
                {
                    float haze = Mathf.PerlinNoise(x * .014f + 3f, y * .016f);
                    float rays = Mathf.PerlinNoise((x + y * .51f) * .062f, 10f) * .46f;
                    float light = Mathf.Clamp01(Mathf.Floor((haze * .6f + rays) * 8f) / 8f + y / 880f);
                    return Color.Lerp(new Color32(22,48,58,255), new Color32(125,180,169,255), light);
                });
            }
            const float tileWidth = 52f;
            for (int i = -1; i <= 3; i++)
            {
                var tile = ForestBlock("Mist and distant trees", new Vector2(i * tileWidth, 5f),
                    new Vector2(tileWidth, 43f), new Color(.91f, .98f, .98f), false, -30, mist);
                tile.transform.SetParent(distantForest, false);
                if ((i & 1) != 0) tile.GetComponentInChildren<SpriteRenderer>().flipX = true;
            }
            Sprite oak = TrailArt("DistantOak");
            for (int i = -1; i < 6; i++)
            {
                float x = i * 17f + (i % 2) * 3.5f;
                var tree = ForestBlock("Mist oak", new Vector2(x, 7f), new Vector2(18f, 29f),
                    new Color(.78f, .91f, .9f, .69f), false, -24, oak);
                tree.transform.SetParent(distantForest, false);
                tree.GetComponentInChildren<SpriteRenderer>().flipX = (i & 1) == 0;
            }
        }

        private void MoveForestDistance(Vector2 cameraPosition)
        {
            if (distantForest == null) return;
            distantForest.localPosition = new Vector3(
                Mathf.Round(cameraPosition.x * .44f * ForestPixelsPerUnit) / ForestPixelsPerUnit,
                Mathf.Round(cameraPosition.y * .33f * ForestPixelsPerUnit) / ForestPixelsPerUnit, 0f);
        }
    }
}
