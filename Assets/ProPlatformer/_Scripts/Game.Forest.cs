using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myd.Platform
{
    public partial class Game
    {
        private bool forestMode;
        private float forestNoticeTimer;
        private string forestNotice;
        private GameObject forestRoot;
        private EnemyBlock forestBoss;
        private Texture2D forestPixelTexture;
        private Sprite forestPixel;
        private readonly Sprite[] forestCharacterFrames = new Sprite[16];
        private readonly Sprite[] heroMotion = new Sprite[32];
        private const int DashWindupFrameCount = 4;
        private const int DashTravelFrameCount = 3;
        private const int DashRecoveryStart = DashWindupFrameCount + DashTravelFrameCount;
        private static readonly int[] DashFrameOrder = { 1, 2, 3, 4, 5, 6, 7, 9, 10 };
        private readonly Sprite[] dashFrames = new Sprite[DashFrameOrder.Length];
        private const float DashSettleTime = .09f;
        private bool forestWasDashing;
        private float forestDashElapsed;
        private float forestDashSettle;
        private const float MotionFrameTime = .1f;
        private const int JumpStart = 8, JumpLanding = 15, AttackStart = 23, AttackCount = 9;
        private static readonly int[] HurtFrames = { 16, 17, 19, 20, 21, 22 };
        private float hurtAnimationRemaining;
        private float forestAnimationTime;
        private int locomotionClip = -1;
        private float forestAirTime;
        private float forestAirPeakY;
        private const float MinLandingPoseDescent = .22f;
        private float forestLandingTime;
        private bool forestWasAirborne;
        private Font forestFont;
        private readonly List<Texture2D> forestTextures = new List<Texture2D>();
        private readonly List<Sprite> forestSprites = new List<Sprite>();

        private void CreateForest()
        {
            forestRoot = new GameObject("Forest Demo - Runtime Geometry");
            forestRoot.transform.SetParent(transform, false);
            forestPixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            forestPixelTexture.SetPixel(0, 0, Color.white);
            forestPixelTexture.Apply();
            forestPixel = Sprite.Create(forestPixelTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

            if (guardianArena) BuildGuardianArena();
            else BuildCanopyWorld();
            BuildForestDistance();
            for (int i = 0; i < heroMotion.Length; i++)
                heroMotion[i] = Resources.Load<Sprite>("ForestDemo/HeroMotion/hero-" + (i + 1).ToString("00"));
            for (int i = 0; i < dashFrames.Length; i++)
                dashFrames[i] = Resources.Load<Sprite>("ForestDemo/HeroDash/dash-" + DashFrameOrder[i].ToString("00"));
            for (int i = 0; i < forestCharacterFrames.Length; i++)
            {
                forestCharacterFrames[i] = Resources.Load<Sprite>("ForestDemo/character-" + i.ToString("00"));
            }
        }

        private GameObject ForestBlock(string name, Vector2 position, Vector2 size, Color color, bool solid, int order, Sprite artwork = null, float underhang = 0f)
        {
            GameObject block = new GameObject(name);
            block.transform.SetParent(buildRoom != null ? buildRoom : forestRoot.transform, false);
            block.transform.localPosition = position;
            block.transform.localScale = new Vector3(size.x, size.y, 1f);
            Transform visual = block.transform;
            if (artwork != null)
            {
                // Size the illustration independently of the parent's unit-box collider.
                visual = new GameObject("Bark").transform;
                visual.SetParent(block.transform, false);
                Vector2 artSize = artwork.bounds.size;
                float addedHeight = underhang / size.y;
                visual.localScale = new Vector3(1f / artSize.x, (1f + addedHeight) / artSize.y, 1f);
                visual.localPosition = Vector3.down * (addedHeight * .5f)
                    - Vector3.Scale(artwork.bounds.center, visual.localScale);
            }
            SpriteRenderer renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = artwork != null ? artwork : forestPixel;
            renderer.color = color;
            renderer.sortingOrder = order;
            if (solid)
            {
                block.layer = LayerMask.NameToLayer("Ground");
                block.AddComponent<BoxCollider2D>().size = Vector2.one;
                block.AddComponent<Ground>().GroundColor = color;
            }
            return block;
        }

        private void ForestGround(string name, Vector2 position, Vector2 size)
        {
            ForestBlock(name, position, size, Color.white, true, 0, PaintTrunk(size, position.x, true));
            ForestBlock(name + " moss", new Vector2(position.x, position.y + size.y * 0.5f - 0.09f),
                new Vector2(size.x, 0.18f), new Color(0.32f, 0.58f, 0.3f), false, 1);
        }

        private EnemyBlock MakeForestEnemy(string name, Vector2 position, int kind, int health, string sheetName)
        {
            Texture2D sheet = Resources.Load<Texture2D>("ForestDemo/Expedition/" + sheetName);
            const int cell = 48;
            var frames = new Sprite[sheet.width / cell];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = Sprite.Create(sheet, new Rect(i * cell, 0, cell, cell),
                    new Vector2(.5f, .32f), 26f, 0, SpriteMeshType.FullRect);
                forestSprites.Add(frames[i]);
            }
            var obj = new GameObject(name);
            obj.SetActive(false);
            obj.transform.SetParent(buildRoom, false);
            obj.transform.localPosition = position;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingLayerName = "Player";
            renderer.sortingOrder = 4;
            var enemy = obj.AddComponent<EnemyBlock>();
            obj.SetActive(true);
            enemy.ConfigureForest(kind, health, Color.white);
            enemy.SetCreatureFrames(frames);
            return enemy;
        }

        private void ForestNotice(string message) { forestNotice = message; forestNoticeTimer = 2f; }
        private bool HasDrawnAttack => forestMode && heroMotion[AttackStart] != null;
        private bool PlayingHurtPose => hurtAnimationRemaining > 0f && heroMotion[HurtFrames[0]] != null;

        private int UpdateForestDashFrame(float dt)
        {
            bool dashing = player.IsDashing;
            if (dashing && !forestWasDashing)
            {
                forestDashElapsed = 0f;
                forestDashSettle = 0f;
            }
            else if (!dashing && forestWasDashing && player.DashCompletedNormally)
            {
                forestDashSettle = DashSettleTime;
            }
            forestWasDashing = dashing;

            if (dashing)
            {
                float progress = Mathf.Clamp01(forestDashElapsed / Mathf.Max(.01f, Constants.DashTime));
                forestDashElapsed += dt;
                if (progress < .28f) return Mathf.Min(DashWindupFrameCount - 1, Mathf.FloorToInt(progress / .28f * DashWindupFrameCount));
                int travelFrame = Mathf.FloorToInt((progress - .28f) / .72f * DashTravelFrameCount);
                return DashWindupFrameCount + Mathf.Min(DashTravelFrameCount - 1, travelFrame);
            }
            if (forestDashSettle <= 0f) return -1;

            int frame = forestDashSettle > DashSettleTime * .5f ? DashRecoveryStart : DashRecoveryStart + 1;
            forestDashSettle = Mathf.Max(0f, forestDashSettle - dt);
            return frame;
        }

        private void UpdateForestCharacterAnimation(float dt)
        {
            int dashFrame = UpdateForestDashFrame(dt);
            float playerY = player.Position.y;
            if (!player.OnGround)
            {
                if (!forestWasAirborne)
                {
                    forestAirTime = 0f;
                    forestAirPeakY = playerY;
                }
                forestWasAirborne = true;
                forestAirTime += dt;
                forestAirPeakY = Mathf.Max(forestAirPeakY, playerY);
                forestLandingTime = 0f;
            }
            else if (forestWasAirborne)
            {
                forestWasAirborne = false;
                if (forestAirPeakY - playerY >= MinLandingPoseDescent)
                    forestLandingTime = MotionFrameTime;
            }

            if (PlayingHurtPose)
            {
                int frame = Mathf.Clamp(HurtFrames.Length - Mathf.CeilToInt(hurtAnimationRemaining / MotionFrameTime), 0, HurtFrames.Length - 1);
                player.SetForestAnimationFrame(heroMotion[HurtFrames[frame]]);
                return;
            }

            if (dashFrame >= 0 && player.IsDashing && dashFrames[dashFrame] != null)
            {
                player.SetForestAnimationFrame(dashFrames[dashFrame], player.DashFacing);
                return;
            }

            if (HasDrawnAttack && knifeSwingTimer > 0f)
            {
                float progress = 1f - knifeSwingTimer / swingDuration;
                int frame = Mathf.Clamp(Mathf.FloorToInt(progress * AttackCount), 0, AttackCount - 1);
                if (swingStep == 2) frame = AttackCount - 1 - frame;
                player.SetForestAnimationFrame(heroMotion[AttackStart + frame], swingFacing);
                return;
            }

            if (dashFrame >= 0 && dashFrames[dashFrame] != null)
            {
                player.SetForestAnimationFrame(dashFrames[dashFrame]);
                return;
            }

            if (!player.OnGround)
            {
                int frame = Mathf.Min(6, Mathf.FloorToInt(forestAirTime / MotionFrameTime));
                player.SetForestAnimationFrame(heroMotion[JumpStart + frame] ?? forestCharacterFrames[9 + Mathf.Min(5, frame)]);
                return;
            }

            if (forestLandingTime > 0f)
            {
                forestLandingTime -= dt;
                player.SetForestAnimationFrame(heroMotion[JumpLanding] ?? forestCharacterFrames[15]);
                return;
            }

            float speed = Mathf.Abs(player.HorizontalSpeed);
            int clip = speed < .5f ? 0 : speed < Constants.MaxRun * .72f ? 1 : 2;
            if (clip != locomotionClip)
            {
                locomotionClip = clip;
                forestAnimationTime = 0f;
            }
            int step = Mathf.FloorToInt(forestAnimationTime / MotionFrameTime);
            forestAnimationTime += dt;
            Sprite frameSprite = clip == 0 ? forestCharacterFrames[step % 5]
                : heroMotion[(clip - 1) * 4 + step % 4] ?? forestCharacterFrames[5 + step % 4];
            player.SetForestAnimationFrame(frameSprite);
        }

        private void DrawForestInterface()
        {
            if (!forestMode) return;
            PrepareIntroStyles();
            DrawExpeditionHud();
        }

        private void DisposeForest()
        {
            if (forestPixel != null) Destroy(forestPixel);
            if (forestPixelTexture != null) Destroy(forestPixelTexture);
            foreach (Sprite sprite in forestSprites) if (sprite != null) Destroy(sprite);
            foreach (Texture2D texture in forestTextures) if (texture != null) Destroy(texture);
            if (journeyTitleFont != null) Destroy(journeyTitleFont);
            if (forestFont != null) Destroy(forestFont);
        }
    }
}
