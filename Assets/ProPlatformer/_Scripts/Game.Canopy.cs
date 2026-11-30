using UnityEngine;
using System.Collections.Generic;

namespace Myd.Platform
{
    public partial class Game
    {
        private static readonly string[] LessonScenes = { "ForestDemo", "CanopyJump", "CanopyClimb", "CanopyHunt" };
        private int lesson;
        private int respawnRoom;
        private static int litRestPoints;
        private readonly SpriteRenderer[] restLanterns = new SpriteRenderer[RestPoints.Length];
        private Sprite litRestLantern;
        private const float LeftEdge = -5f;
        private const float RightEdge = 45f;
        private const float VoidHeight = -5.5f;
        private const float CanopyFloorDepth = 6.5f;
        private const float FirstLeftBoughHeight = 4.5f;
        private const float FirstRightBoughHeight = 6f;
        private const float BossBoughHeight = 17.72f;
        private const float BossBoughDoorX = 5.1f;
        private const float TeachingVineX = 18.05f;
        private const float MiddleLeftBoughStart = 15.15f;
        private const float MiddleLeftBoughEnd = 19.1f;
        private const float MiddleHighBoughHeight = 10.8f;
        private static readonly Vector2 TeachingVineLimits = new Vector2(4.92f, MiddleHighBoughHeight + .88f);
        private static readonly Vector2[] RestPoints = {
            new Vector2(-3.2f, .83f), new Vector2(6.15f, FirstRightBoughHeight + .83f),
            new Vector2(16.3f, 4.98f), new Vector2(32.1f, 8.88f),
            new Vector2(33.8f, 14.43f), new Vector2(18.9f, 16.83f)
        };
        private readonly List<BoxCollider2D> upperBoughs = new List<BoxCollider2D>();
        private readonly List<Rect> spikePits = new List<Rect>();
        private readonly List<(BoxCollider2D Cap, float Speed, float HorizontalSpeed)> springCaps =
            new List<(BoxCollider2D, float, float)>();
        private readonly List<Transform> hangingSnakes = new List<Transform>();
        private Transform buildRoom;
        private float canopyTime;

        private void BuildCanopyWorld()
        {
            buildRoom = new GameObject("三棵古树").transform;
            buildRoom.SetParent(forestRoot.transform, false);
            BuildGiantTrunks(new[] { 2f, 19f, 36f }, 0);

            AddCanopyFloor();
            AddSpringMushroom(.15f, 0f, 27.4f, -4.2f);
            Branch(-3.5f, 2.1f, FirstLeftBoughHeight, 1.65f, upper: true);
            Branch(3f, 7.35f, FirstRightBoughHeight, 3.2f, upper: true);
            Branch(3.7f, 11.15f, BossBoughHeight, 3.9f, upper: true);


            Branch(MiddleLeftBoughStart, MiddleLeftBoughEnd, 4.15f, 18.9f, upper: true);
            Branch(20.15f, 24.8f, 4.85f, 20.35f, upper: true);
            AddSpringMushroom(22.05f, 4.85f, 33.5f, -4.8f);
            float vineTop = MiddleHighBoughHeight + .13f;
            DrawVine(new Vector2(TeachingVineX, vineTop), vineTop - 5.08f, 2, true);
            Branch(14.1f, 19.85f, MiddleHighBoughHeight, 19.15f, upper: true);
            Branch(20.95f, 24.10f, 14.45f, 21.35f, upper: true);
            Branch(13.35f, 20.15f, 16f, 19.8f, upper: true);

            AddSpringMushroom(36.25f, 0f, 41.5f, 4.8f);
            Branch(27.25f, 36f, 8.05f, 35.75f, upper: true);
            Branch(36.85f, 44.2f, 9.35f, 37.05f, upper: true);
            Branch(40.45f, 44.45f, 11f, 40.7f, upper: true);
            Branch(36.85f, 41f, 12.25f, 37.05f, upper: true);
            Branch(29.8f, 35.8f, 13.6f, 35.55f, upper: true);
            AddSnakeBough();

            AddSpikePit(8f, 15.15f);
            AddSpikePit(24.8f, 30f);
            MakeForestEnemy("烛籽花", new Vector2(15.85f, MiddleHighBoughHeight + .51f), 4, 30, "Sower");
            MakeForestEnemy("角壳蜗", new Vector2(34.45f, 8.56f), 1, 40, "Ram");
            MakeForestEnemy("镜翅蜂", new Vector2(40.45f, 9.86f), 5, 40, "Warden");
            respawnRoom = lesson;
            BuildArchiveTrail();
            CreateForestShieldVisual();
            BuildRestLanterns();
            buildRoom = null;
            level.Bounds = new Bounds(new Vector2(20f, 10f), new Vector3(64f, 41f, 1));
            level.StartPosition = RestPoints[respawnRoom];
        }

        private void BuildRestLanterns()
        {
            if (!skipIntroOnNextLoad) litRestPoints = 0;
            litRestPoints |= 1 | (1 << respawnRoom);
            litRestLantern = PaintLantern(true);
            Sprite unlit = PaintLantern(false);
            for (int i = 0; i < RestPoints.Length; i++)
            {
                Vector2 ground = RestPoints[i] - Vector2.up * .83f;
                ForestBlock("Checkpoint lantern post", ground + Vector2.up * .72f,
                    new Vector2(.14f, 1.44f), Bark[2], false, 2);
                Sprite art = (litRestPoints & (1 << i)) != 0 ? litRestLantern : unlit;
                var lantern = ForestBlock("Checkpoint lantern", ground + Vector2.up * 1.51f,
                    new Vector2(.65f, .76f), Color.white, false, 3, art);
                restLanterns[i] = lantern.GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void UpdateRestLanterns(Vector2 position)
        {
            for (int i = 0; i < RestPoints.Length; i++)
            {
                Vector2 offset = position - RestPoints[i];
                if (Mathf.Abs(offset.x) > .9f || Mathf.Abs(offset.y) > .24f) continue;
                if (respawnRoom != i) ForestNotice("已激活复活点");
                respawnRoom = i;
                litRestPoints |= 1 << i;
                restLanterns[i].sprite = litRestLantern;
                return;
            }
        }

        private void Branch(float left, float right, float top, float rootX, float? stumpX = null, bool upper = false)
        {
            Vector2 size = new Vector2(right - left, .68f);
            var branch = ForestBlock(rootX > (left + right) * .5f ? "Left-growing bough" : "Right-growing bough",
                new Vector2((left + right) * .5f, top - .34f), size,
                Color.white, true, 0, PaintBranch(left, right, top, rootX), BranchUnderhang);
            branch.GetComponent<Ground>().GroundColor = Fern[2];
            if (upper)
            {
                branch.layer = LayerMask.NameToLayer("OneWayGround");
                upperBoughs.Add(branch.GetComponent<BoxCollider2D>());
            }
            AddBoughRoot(left, right, top, rootX);
            AddBranchPlants(left, right, top, stumpX);
            if (stumpX.HasValue) AddForestStump(stumpX.Value, top);
        }

        private float? TeachingVineInReach()
        {
            Vector2 p = player.Position;
            return !guardianArena && p.y >= TeachingVineLimits.x - .08f && p.y <= TeachingVineLimits.y + .08f &&
                Mathf.Abs(p.x - TeachingVineX) <= .8f ? TeachingVineX : (float?)null;
        }

        private void AddSpringMushroom(float x, float top, float speed, float horizontalSpeed)
        {
            Vector2 size = new Vector2(1.65f, .84f);
            Sprite art = PaintPixels(27, 14, (px, py) => MushroomPixel(px - 13, py, 13, 13, false));
            var mushroom = ForestBlock("Spring mushroom", new Vector2(x, top + size.y * .5f), size, Color.white, false, 2, art);
            mushroom.layer = LayerMask.NameToLayer("Ignore Raycast");
            var cap = mushroom.AddComponent<BoxCollider2D>();
            cap.offset = new Vector2(0f, .34f);
            // The collider follows the whole visible cap. Previously its useful center was
            // much narrower than the art, so standing on a visible edge produced a normal jump.
            cap.size = new Vector2(.94f, .24f);
            mushroom.AddComponent<Ground>().GroundColor = Bark[3];
            upperBoughs.Add(cap);
            springCaps.Add((cap, speed, horizontalSpeed));
        }

        private Vector2 SpringJumpVelocity()
        {
            if (!Input.GetKeyDown(KeyCode.Space)) return Vector2.zero;
            Vector2 feet = player.Position + Vector2.down * .8f;
            foreach (var spring in springCaps)
            {
                Bounds cap = spring.Cap.bounds;
                bool aboveCap = feet.x >= cap.min.x - .08f && feet.x <= cap.max.x + .08f &&
                    feet.y >= cap.max.y - .09f && feet.y <= cap.max.y + .10f;
                if (aboveCap) return new Vector2(spring.HorizontalSpeed, spring.Speed);
            }
            return Vector2.zero;
        }

        private void AddCanopyFloor()
        {
            const float depth = CanopyFloorDepth;
            float width = RightEdge - LeftEdge + 14f;
            var floor = ForestBlock("Forest floor", new Vector2((LeftEdge + RightEdge) * .5f, -depth * .5f),
                new Vector2(width, depth), Color.white, true, 1);
            floor.GetComponent<SpriteRenderer>().enabled = false;
            Sprite soil = TrailArt("RootSoil");
            int tiles = Mathf.CeilToInt(width / 16f);
            float tileWidth = width / tiles;
            for (int i = 0; i < tiles; i++)
            {
                float x = floor.transform.position.x - width * .5f + (i + .5f) * tileWidth;
                ForestBlock("Moss and exposed roots", new Vector2(x, -depth * .5f),
                    new Vector2(tileWidth, depth), Color.white, false, 1, soil);
            }
            floor.GetComponent<Ground>().GroundColor = Fern[2];
            AddBranchPlants(LeftEdge, 8f, 0f, .15f, hangVines: false);
            AddBranchPlants(15.15f, 24.8f, 0f, null, hangVines: false);
            AddBranchPlants(30f, RightEdge, 0f, 36.25f, hangVines: false);
        }

        private void AddSpikePit(float left, float right)
        {
            const float height = .72f;
            float width = right - left;
            int pixels = Mathf.RoundToInt(width * ForestPixelsPerUnit);
            Sprite art = PaintPixels(pixels, 15, (x, y) =>
            {
                int side = x % 8;
                int peak = 11 + x / 8 % 3;
                if (y <= 1) return Bark[1];
                if (Mathf.Abs(side - 3) > (peak - y) * .3f) return default;
                return side <= 3 ? new Color32(246, 229, 160, 255) : new Color32(123, 115, 93, 255);
            });
            ForestBlock("Ground thorns", new Vector2((left + right) * .5f, height * .5f),
                new Vector2(width, height), Color.white, false, 3, art);
            spikePits.Add(new Rect(left, 0f, width, .58f));
        }

        private void AddSnakeBough()
        {
            const float top = 16.55f;
            ForestBlock("Snake roost", new Vector2(41.55f, top - .34f), new Vector2(6.9f, .68f),
                new Color(.71f, .72f, .59f), false, -1, PaintBranch(38.1f, 45f, top, 38.3f), BranchUnderhang);
            AddBoughRoot(38.1f, 45f, top, 38.3f);
            for (int i = 0; i < 3; i++)
            {
                float height = 2.45f + (i == 1 ? -.45f : .26f * i);
                var pivot = new GameObject("Hanging snake").transform;
                pivot.SetParent(buildRoom, false);
                pivot.localPosition = new Vector2(39.1f + i * 2.25f, top - .23f);
                Sprite art = PaintPixels(19, 48, (x, y) =>
                {
                    int center = 9 + Mathf.RoundToInt(4f * Mathf.Sin(y * .24f + i));
                    int side = x - center;
                    int span = y < 7 ? 5 : 2;
                    if (Mathf.Abs(side) > span || (y == 0 && Mathf.Abs(side) > 2)) return default;
                    if (y == 3 && side == 2) return new Color32(255, 219, 110, 255);
                    if (Mathf.Abs(side) == span || y == 0) return Fern[0];
                    return Fern[side < 0 ? 2 : side == 0 ? 4 : 3];
                });
                var snake = ForestBlock("Snake coils", (Vector2)pivot.position + Vector2.down * (height * .5f),
                    new Vector2(.9f, height), Color.white, false, 4, art);
                snake.transform.SetParent(pivot, true);
                hangingSnakes.Add(pivot);
            }
        }

        private bool UpdateForest(float dt)
        {
            if (guardianArena) return UpdateGuardianArena(dt);
            Vector2 position = player.Position;
            Rect body = new Rect(position.x - .32f, position.y - .75f, .64f, 1.03f);
            foreach (Rect pit in spikePits)
                if (pit.Overlaps(body)) return RecoverFromPit();
            if (position.y < VoidHeight) return RecoverFromPit();

            if (position.x > RightEdge + 1f || position.x < LeftEdge - 1f) return RecoverFromPit();
            if (player.OnGround) UpdateRestLanterns(position);

            canopyTime += dt;
            for (int i = 0; i < hangingSnakes.Count; i++)
            {
                Transform snake = hangingSnakes[i];
                snake.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(canopyTime * 2.1f + i * 1.7f) * 12f);
                Transform coil = snake.GetChild(0);
                for (int sample = 1; sample <= 4; sample++)
                {
                    Vector2 point = coil.TransformPoint(new Vector3(0f, .5f - sample * .235f, 0f));
                    float radius = sample == 4 ? .28f : .19f;
                    if (body.Overlaps(new Rect(point.x - radius, point.y - radius, 2f * radius, 2f * radius)))
                    {
                        TakeDamage();
                        if (gameState != EGameState.Play) return true;
                        break;
                    }
                }
            }

            forestNoticeTimer = Mathf.Max(0, forestNoticeTimer - dt);
            TickTraits(dt);
            TickTrailButtons(dt);
            if (gateOpening[WestGate] >= 1f && player.OnGround && Mathf.Abs(position.x - BossBoughDoorX) <= 1.12f &&
                position.y > BossBoughHeight + .7f && position.y < BossBoughHeight + 1.15f &&
                Application.CanStreamedLevelBeLoaded(GuardianArenaScene))
            {
                CarryGuardianLoadout(currentHealth, true);
                guardianDestination = GuardianArenaScene;
                return true;
            }
            return false;
        }

        private bool RecoverFromPit()
        {
            hitInvulnerabilityTimer = 0f;
            TakeDamage();
            if (gameState == EGameState.Play)
            {
                player.Reload(level.Bounds, RestPoints[respawnRoom]);
                SetGameplayCamera();
            }
            return true;
        }

        public bool IsMiddleBoughRecoveryDash(Vector2 position) =>
            forestMode && !guardianArena &&
            position.x >= MiddleLeftBoughStart && position.x <= MiddleLeftBoughEnd &&
            position.y >= .72f && position.y <= 1.1f;

        private string LessonHint()
        {
            Vector2 p = player.Position;
            if (p.x >= 30f && p.y < 3f) return "踩上树脚的大蘑菇，按空格并向左弹回低枝";
            if (p.x >= MiddleLeftBoughStart && p.x < 24.8f && p.y < 3.8f)
                return p.x <= MiddleLeftBoughEnd
                    ? "在左低枝正下方，按住 W 再按 Shift 向上冲"
                    : "先走到左低枝正下方，再按 W + Shift 向上冲";
            if (p.x < 10.4f && p.y < 2.2f)
                return p.x < -1.15f ? "WASD 移动   向右去找大蘑菇" : "先跳上大蘑菇，再按空格弹上左枝";
            if (p.x < 3f && p.y < FirstRightBoughHeight + .85f) return "按住空格往右跳，落在更高的右枝上";
            if (p.x < 13f && p.y < 8f) return "向右跳后按 Shift，冲过地刺上方的缺口";
            if (p.x >= 13f && p.x < 25.8f && p.y < 8.5f)
                return "跳到藤蔓旁，松开 A / D，按 W / S 攀爬。也可用右枝的大蘑菇弹回高枝";
            if (p.y > 16.8f && p.x < 10.5f) return ButtonPressed(WestGate) ? "穿过栅门，进入守枝者祭坛" : "铜线从门楣通向脚下的树枝。";
            if (p.y > 13f) return "沿高枝向左折返，跨过两道树间空隙";
            if (p.x >= 36.8f) return "借右侧台阶上升，避开悬蛇，再跳到左上枝";
            if (p.x >= 28f) return "沿右侧枝条往上走。击败魔物，将招式收入手记";
            return "沿高枝向右，在空中按 Shift 前往第三棵树";
        }
    }
}
