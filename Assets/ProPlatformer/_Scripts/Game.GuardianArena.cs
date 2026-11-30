using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myd.Platform
{
    public partial class Game
    {
        private const string GuardianArenaScene = "GuardianCanopy";
        private static readonly Vector2 TreasureSite = new Vector2(57.1f, GuardianFloorHeight);
        private const float LeafLife = 1.15f;
        private const float LeafRecovery = 2.15f;
        private const float SceneFadeDuration = .38f;
        private static GuardianLoadout pendingGuardianLoadout;
        private static bool selectAfterGuardian;
        private bool guardianArena;
        private string guardianDestination;
        private float guardianSceneFade;
        private GameObject guardianExitMarker;
        private readonly RegrowingLeaf[] arenaLeaves = new RegrowingLeaf[3];

        private sealed class GuardianLoadout
        {
            public int health, selected;
            public Trait[] traits;
            public float[] cooldowns;
        }

        private sealed class RegrowingLeaf
        {
            public BoxCollider2D ground;
            public SpriteRenderer art;
            public Bounds bounds;
            public float timer;
            public bool countedDown;
        }

        private void CarryGuardianLoadout(int health, bool keepCooldowns)
        {
            pendingGuardianLoadout = new GuardianLoadout
            {
                health = health, selected = chosen, traits = (Trait[])slots.Clone(),
                cooldowns = keepCooldowns ? (float[])remaining.Clone() : new float[remaining.Length]
            };
        }

        private void StartGuardianArena()
        {
            if (pendingGuardianLoadout != null)
            {
                currentHealth = pendingGuardianLoadout.health;
                chosen = pendingGuardianLoadout.selected;
                pendingGuardianLoadout.traits.CopyTo(slots, 0);
                pendingGuardianLoadout.cooldowns.CopyTo(remaining, 0);
                pendingGuardianLoadout = null;
            }
            skipIntroOnNextLoad = false;
            gameState = EGameState.Play;
            ForestMusic.Play(musicVolume);
            guardianSceneFade = 1f;
            SetGameplayCamera(.48f);
            ForestNotice("树冠祭坛 · 守枝者");
        }

        private void BuildGuardianArena()
        {
            buildRoom = new GameObject("树冠祭坛").transform;
            buildRoom.SetParent(forestRoot.transform, false);
            BuildGiantTrunks(new[] { 44f, 55.5f }, LessonScenes.Length);
            Branch(GuardianFloorLeft, GuardianFloorRight, GuardianFloorHeight, 53.6f);
            CreateTreeGuardian();
            guardianRoomLocked = true;
            CreateForestShieldVisual();
            // The encounter has its own scene and an open canopy above the shelves.
            // Side colliders keep knockback and dashes inside the combat area.
            AddArenaBoundary(GuardianFloorLeft - .35f);
            AddArenaBoundary(GuardianFloorRight + .35f);
            BuildRegrowingLeaves();
            guardianExitMarker = ForestBlock("古树藏宝匣", TreasureSite + Vector2.up * .49f,
                new Vector2(1.25f, .98f), Color.white, false, 5, TrailArt("Reliquary"));
            var seed = WorldMark("树心罗盘", TreasureSite + Vector2.up * 1.50f, 1.30f, TrailArt("CompassSeed"));
            seed.transform.parent.SetParent(guardianExitMarker.transform, true);
            guardianExitMarker.SetActive(false);
            buildRoom = null;
            level.StartPosition = new Vector2(42f, GuardianFloorHeight + .85f);
            level.Bounds = new Bounds(new Vector3(49.5f,4.5f,0f),new Vector3(54f,30f,1f));
        }

        private void AddArenaBoundary(float x)
        {
            GameObject edge = ForestBlock("Altar edge", new Vector2(x, GuardianFloorHeight+9f),
                new Vector2(.7f,20f), Color.white, true, 0);
            edge.GetComponent<SpriteRenderer>().enabled = false;
        }

        private void CreateForestShieldVisual()
        {
            shieldVisual = ForestBlock("Guard",Vector2.zero,new Vector2(.85f,1.35f),new Color(.83f,1f,.95f,.94f),false,10, TrailArt("BarkShield"));
            shieldVisual.GetComponentInChildren<SpriteRenderer>().sortingLayerName = "Player";
            shieldVisual.SetActive(false);
        }

        private void BuildRegrowingLeaves()
        {
            Sprite leaf = PaintPixels(46, 11, (x,y) =>
            {
                float u = x / 45f;
                float depth = 2f + 7f * Mathf.Sin(u*Mathf.PI);
                if (10-y > depth) return default;
                if (y >= 9) return Fern[x % 7 < 4 ? 4 : 3];
                if (10-y > depth - 1.5f) return Fern[0];
                return Fern[1 + (x/4+y/2)%2];
            });
            Vector2[] supports = { new Vector2(44.9f,2.68f), new Vector2(49.5f,3.05f), new Vector2(54.6f,2.68f) };
            for (int i=0; i<arenaLeaves.Length; i++)
            {
                Vector2 size = new Vector2(2.8f,.34f);
                var obj = ForestBlock("Regrowing leaf", supports[i] - Vector2.up * size.y*.5f,
                    size, Color.white, true, 1, leaf, .35f);
                // The player handles the top face separately from the solid terrain layer.
                obj.layer = LayerMask.NameToLayer("Ignore Raycast");
                var ground = obj.GetComponent<BoxCollider2D>();
                arenaLeaves[i] = new RegrowingLeaf { ground = ground, art = obj.GetComponentInChildren<SpriteRenderer>() };
            }
        }

        private void TickRegrowingLeaves(float dt)
        {
            var hero = new Bounds(player.Position + Vector2.down*.25f,new Vector3(.8f,1.10f,1f));
            foreach (var leaf in arenaLeaves)
            {
                if (!leaf.countedDown)
                {
                    leaf.bounds = leaf.ground.bounds;
                    if (!player.OnGround || Mathf.Abs(hero.min.y-leaf.bounds.max.y) > .025f ||
                        hero.max.x < leaf.bounds.min.x || hero.min.x > leaf.bounds.max.x) continue;
                    leaf.countedDown = true;
                    leaf.timer = LeafLife;
                }
                leaf.timer -= dt;

                if (leaf.ground.enabled)
                {
                    if (leaf.timer <= 0f)
                    {
                        leaf.ground.enabled = false;
                        leaf.timer = LeafRecovery;
                    }
                    leaf.art.color = leaf.timer <= .42f && leaf.ground.enabled
                        ? new Color(1f,.82f,.45f,(Mathf.FloorToInt(leaf.timer*18f)&1)==0 ? .45f : 1f)
                        : leaf.ground.enabled ? Color.white : new Color(.45f,.7f,.42f,.16f);
                }
                else if (leaf.timer <= 0f && !leaf.bounds.Intersects(hero))
                {
                    leaf.ground.enabled = true;
                    leaf.art.color = Color.white;
                    leaf.countedDown = false;
                }
            }
        }

        private bool UpdateGuardianArena(float dt)
        {
            forestNoticeTimer = Mathf.Max(0, forestNoticeTimer-dt);
            TickRegrowingLeaves(dt);
            TickTraits(dt);
            if (player.Position.y < guardianFloor - 7f)
            {
                currentHealth = 0;
                gameState = EGameState.Fail;
                ResetCombo();
                StartCoroutine(RestartAfterGameOver());
                return true;
            }
            if (!forestBoss.IsAlive)
            {
                if (!guardianExitMarker.activeSelf)
                {
                    guardianExitMarker.SetActive(true);
                    StartCoroutine(RuneBurst(forestBoss.transform.position, Trait.Rush));
                    StartCoroutine(RuneBurst(TreasureSite + Vector2.up, Trait.Shot));
                    ForestNotice("守枝者已净化  ·  东侧树根露出了一只藏宝匣");
                }
                if ((player.Position - (TreasureSite + Vector2.up * .8f)).sqrMagnitude <= 1.30f * 1.30f)
                {
                    PlayerPrefs.SetInt(CompassCollectedKey, 1);
                    PlayerPrefs.Save();
                    forestEntry = ForestEntry.Treasure;
                    entryTime = 0f;
                    SetClimbSound(false);
                    return true;
                }
            }
            return false;
        }

        private bool TickGuardianSceneFade(float dt)
        {
            if (guardianDestination != null)
            {
                SetClimbSound(false);
                guardianSceneFade = Mathf.MoveTowards(guardianSceneFade, 1f, dt / SceneFadeDuration);
                if (guardianSceneFade >= 1f) SceneManager.LoadScene(guardianDestination);
                return true;
            }
            if (guardianSceneFade <= 0f) return false;
            guardianSceneFade = Mathf.MoveTowards(guardianSceneFade, 0f, dt / SceneFadeDuration);
            return guardianSceneFade > 0f;
        }

        private string GuardianArenaHint() => forestBoss.IsAlive
            ? "从下方跳上浮叶躲开地波，按 S 穿下。浮叶闪烁后会消失。"
            : "向右走近金色藏宝匣，取回古籍记载的宝物";
    }
}
