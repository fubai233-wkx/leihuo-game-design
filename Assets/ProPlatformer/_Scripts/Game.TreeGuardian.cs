using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private const float GuardianFloorLeft = 40f;
        private const float GuardianFloorRight = 59f;
        private const float GuardianFloorHeight = 1f;
        private const float GuardianRoomHeight = 7.8f;
        private bool guardianRoomLocked;
        private float guardianCameraBlend;
        private const float WhipReach = 3.35f;
        private const int WaveRows = 8;
        private enum TreeMove { None, Whip, Charge, Wave, Curse }
        private enum TreePhase { Ready, Warning, Strike, Recovery }
        private TreeMove treeMove, lastTreeMove;
        private TreePhase treePhase;
        private float treeTimer = .45f;
        private int treeFacing;
        private int waveCount;
        private bool treeHit;
        private float guardianFloor, guardianLeft, guardianRight;
        private readonly GameObject[] spikeRows = new GameObject[WaveRows];
        private readonly float[] spikeRiseAt = new float[WaveRows];
        private readonly GameObject[] vineZones = new GameObject[2];
        private readonly GameObject[] curseMarks = new GameObject[2];
        private GameObject treeWarning, treeWhip;
        private SpriteRenderer treeBody;
        private int treeGround;

        private void CreateTreeGuardian()
        {
            const int width = 32, height = 40;
            Sprite barkSpirit = PaintPixels(width, height, (x, y) =>
            {
                int distance = Mathf.Abs(x - 16);
                int trunk = 7 + y / 8;
                bool legs = y < 9 && (x >= 7 && x < 13 || x >= 19 && x <= 25);
                bool arms = y >= 11 && y <= 27 && distance < 15 && (x + y) % 13 != 0;
                bool crown = y >= 29 && Mathf.PerlinNoise(x * .19f, y * .21f + 10f) > .38f;
                if (!(legs || arms || crown || y >= 7 && y < 34 && distance <= trunk)) return default;
                if (crown) return Fern[Mathf.Clamp(1 + (y - 29) / 4 + x % 3 / 2, 1, 4)];
                if (y >= 23 && y <= 26 && (x >= 9 && x <= 12 || x >= 19 && x <= 22))
                    return new Color32(251,213,97,255);
                if (y >= 16 && y < 19 && distance < 6) return Bark[0];
                float grain = Mathf.PerlinNoise(x * .35f + Mathf.Sin(y * .24f), y * .055f);
                return Bark[Mathf.Clamp(Mathf.FloorToInt(grain * 6f), 0, distance > trunk ? 2 : 4)];
            });

            Vector2 local = new Vector2(50f, GuardianFloorHeight + barkSpirit.bounds.extents.y + .025f);
            var body = new GameObject("树精 · 守枝者");
            body.SetActive(false);
            body.transform.SetParent(buildRoom, false);
            body.transform.localPosition = local;
            treeBody = body.AddComponent<SpriteRenderer>();
            treeBody.sprite = barkSpirit;
            treeBody.sortingLayerName = "Player";
            treeBody.sortingOrder = 4;
            forestBoss = body.AddComponent<EnemyBlock>();
            body.SetActive(true);
            forestBoss.ConfigureForest(3, 160, Color.white);
            treeGround = LayerMask.GetMask("Ground");
            guardianLeft = buildRoom.position.x + GuardianFloorLeft;
            guardianRight = buildRoom.position.x + GuardianFloorRight;
            guardianFloor = buildRoom.position.y + GuardianFloorHeight;

            var briar = PaintPixels(48, 24, (x, y) =>
            {
                int stalk = x / 8;
                int tip = 12 + (stalk * 7 + 3) % 13;
                int center = stalk * 8 + 3 + y / 8 - 1;
                int dist = Mathf.Abs(x - center);
                if (y >= tip || dist > Mathf.Max(0, (tip - y) / 6)) return default;
                return dist == 0 ? new Color32(220,219,110,255) : Fern[1 + (x + y) % 2];
            });
            var vines = PaintPixels(48, 29, (x, y) =>
            {
                int column = x / 12;
                int stem = column * 12 + 5 + Mathf.RoundToInt(Mathf.Sin(y * .31f + column) * 3);
                if (Mathf.Abs(x - stem) < 2) return Fern[2 + column % 2];
                if ((x + y) % 9 < 2 && Mathf.Abs(x-stem) < 5) return Fern[4];
                return default;
            });
            var whip = PaintPixels(54, 26, (x, y) =>
            {
                float line = 8f + Mathf.Sin(x / 53f * Mathf.PI) * 11f + x * .12f;
                float dist = Mathf.Abs(y - line);
                if (dist > Mathf.Lerp(2.8f, .95f, x / 53f)) return default;
                return dist < 1f ? Fern[4] : Bark[2];
            });
            treeWhip = CreateGuardianArt("树精 · 荆鞭", whip, new Vector2(WhipReach,1.6f), 12);
            treeWarning = CreateGuardianArt("树精 · 前摇", null, new Vector2(1f,.12f), 9);
            for (int i = 0; i < spikeRows.Length; i++)
                spikeRows[i] = CreateGuardianArt("树精 · 尖刺地波", briar, new Vector2(1.35f,1.5f), 10);
            for (int i = 0; i < vineZones.Length; i++)
            {
                vineZones[i] = CreateGuardianArt("树精 · 缠身藤蔓", vines, new Vector2(2.65f,1.6f), 10);
                curseMarks[i] = CreateGuardianArt("树精 · 诅咒地板", null, new Vector2(2.65f,.14f), 9);
            }
        }

        private GameObject CreateGuardianArt(string label, Sprite art, Vector2 size, int order)
        {
            var obj = ForestBlock(label, Vector2.zero, size, Color.white, false, order, art);
            obj.SetActive(false);
            return obj;
        }

        private void TickTreeGuardian(float dt)
        {
            Vector2 hero = player.Position;
            if (!forestBoss.IsAlive)
            {
                ClearGuardianArt();
                return;
            }
            Vector2 boss = forestBoss.transform.position;
            treeTimer -= dt;
            switch (treePhase)
            {
                case TreePhase.Ready:
                    if (treeTimer <= 0f) TelegraphGuardian(hero, boss);
                    break;
                case TreePhase.Warning:
                    treeBody.color = Color.Lerp(Color.white, GuardianWarningColor(), .38f + .21f * Mathf.Sin(treeTimer * 32f));
                    if (treeTimer <= 0f)
                    {
                        BeginGuardianStrike(boss);
                        TickGuardianStrike(hero, boss, 0f);
                    }
                    break;
                case TreePhase.Strike:
                    TickGuardianStrike(hero, boss, dt);
                    if (treeTimer <= 0f) FinishGuardianStrike();
                    break;
                case TreePhase.Recovery:
                    if (treeTimer <= 0f)
                    {
                        treeBody.color = Color.white;
                        treePhase = TreePhase.Ready;
                    }
                    break;
            }
        }

        private void TelegraphGuardian(Vector2 hero, Vector2 boss)
        {
            float distance = Mathf.Abs(hero.x - boss.x);
            treeFacing = hero.x < boss.x ? -1 : 1;
            treeBody.flipX = treeFacing < 0;
            if (lastTreeMove == TreeMove.Wave)
                treeMove = TreeMove.Curse;
            else if (distance < WhipReach - .35f && lastTreeMove != TreeMove.Whip)
                treeMove = TreeMove.Whip;
            else if (distance >= 6.3f && lastTreeMove != TreeMove.Charge && hero.x >= guardianLeft)
                treeMove = TreeMove.Charge;
            else
                treeMove = TreeMove.Wave;
            lastTreeMove = treeMove;
            treePhase = TreePhase.Warning;
            treeHit = false;
            switch (treeMove)
            {
                case TreeMove.Whip: treeTimer = .42f; break;
                case TreeMove.Charge: treeTimer = .57f; break;
                case TreeMove.Wave: treeTimer = .66f; break;
                default: treeTimer = 1.08f; break;
            }

            if (treeMove == TreeMove.Curse)
            {
                const float edge = 1.45f;
                float first = Mathf.Clamp(hero.x, guardianLeft + edge, guardianRight - edge);
                float other = Mathf.Clamp(first + treeFacing * 4.2f, guardianLeft + edge, guardianRight - edge);
                if (Mathf.Abs(other - first) < 3f) other = first - treeFacing * 4.2f;
                for (int i = 0; i < curseMarks.Length; i++)
                    SetGuardianArt(curseMarks[i], new Vector2(i == 0 ? first : other, guardianFloor + .08f),
                        GuardianWarningColor());
                return;
            }

            float range = treeMove == TreeMove.Whip ? WhipReach : treeMove == TreeMove.Charge ? 9.6f : 12f;
            float end = Mathf.Clamp(boss.x + treeFacing * range, guardianLeft, guardianRight);
            treeWarning.transform.localScale = new Vector3(Mathf.Abs(end - boss.x), .12f, 1f);
            SetGuardianArt(treeWarning, new Vector2((boss.x + end) * .5f, guardianFloor + .12f), GuardianWarningColor());
        }

        private Color GuardianWarningColor()
        {
            switch (treeMove)
            {
                case TreeMove.Whip: return new Color(1f,.73f,.26f);
                case TreeMove.Charge: return new Color(1f,.37f,.22f);
                case TreeMove.Wave: return new Color(.87f,.93f,.39f);
                default: return new Color(.83f,.48f,1f);
            }
        }

        private void BeginGuardianStrike(Vector2 boss)
        {
            treePhase = TreePhase.Strike;
            treeWarning.SetActive(false);
            treeBody.color = Color.Lerp(Color.white, GuardianWarningColor(), .25f);
            waveCount = 0;
            if (treeMove == TreeMove.Whip)
            {
                PlayForestSfx(guardianWhipClip ? guardianWhipClip : bossAttackClip, .82f);
                treeTimer = .24f;
                treeWhip.GetComponentInChildren<SpriteRenderer>().flipX = treeFacing < 0;
                SetGuardianArt(treeWhip, boss + new Vector2(treeFacing * WhipReach * .5f, 0f), Color.white);
            }
            else if (treeMove == TreeMove.Charge)
            {
                PlayForestSfx(bossAttackClip, .74f);
                treeTimer = .55f;
            }
            else if (treeMove == TreeMove.Wave)
            {
                PlayForestSfx(bossAttackClip, .74f);
                for (int i = 0; i < WaveRows; i++)
                {
                    float x = boss.x + treeFacing * (1.15f + i * 1.33f);
                    if (x - .68f < guardianLeft || x + .68f > guardianRight) break;
                    spikeRows[i].transform.position = new Vector2(x, guardianFloor + .75f);
                    spikeRiseAt[i] = i * .105f;
                    waveCount++;
                }
                treeTimer = WaveDuration;
            }
            else
            {
                PlayForestSfx(guardianVinesClip ? guardianVinesClip : bossAttackClip, .63f);
                treeTimer = .72f;
                for (int i = 0; i < curseMarks.Length; i++)
                {
                    Vector2 center = curseMarks[i].transform.position;
                    curseMarks[i].SetActive(false);
                    SetGuardianArt(vineZones[i], new Vector2(center.x, guardianFloor + .8f), Color.white);
                }
            }
        }

        private float WaveDuration => .34f + Mathf.Max(0, waveCount - 1) * .105f;

        private void TickGuardianStrike(Vector2 hero, Vector2 boss, float dt)
        {
            var target = new Bounds(hero + Vector2.down * .25f, new Vector3(.8f,1.08f,1f));
            switch (treeMove)
            {
                case TreeMove.Whip:
                    var lash = new Bounds(boss + new Vector2(treeFacing * WhipReach * .5f, .15f),
                        new Vector3(WhipReach, 1.52f, 1f));
                    if (!treeHit && lash.Intersects(target) && !Physics2D.Linecast(boss, hero, treeGround))
                        HitFromTree(boss.x, new Vector2(treeFacing * 9.5f, 7.4f), .34f);
                    break;
                case TreeMove.Charge:
                    float next = Mathf.Clamp(boss.x + treeFacing * 16.5f * dt, guardianLeft + 1f, guardianRight - 1f);
                    float distance = Mathf.Abs(next - boss.x);
                    Bounds body = forestBoss.Bounds;
                    bool wall = distance > 0f && GuardianChargeBlocked(body, distance);
                    if (!wall) forestBoss.transform.position = new Vector2(next, boss.y);
                    body.center += Vector3.right * (wall ? 0f : (next - boss.x) * .5f);
                    if (!wall) body.Expand(new Vector3(distance, 0f, 0f));
                    if (!treeHit && body.Intersects(target)) HitFromTree(boss.x, new Vector2(treeFacing * 6f, 4.2f), .22f);
                    if (wall || (dt > 0f && distance < .001f)) treeTimer = 0f;
                    break;
                case TreeMove.Wave:
                    float elapsed = WaveDuration - treeTimer;
                    for (int i = 0; i < waveCount; i++)
                    {
                        float age = elapsed - spikeRiseAt[i];
                        spikeRows[i].SetActive(age >= 0f && age < .29f);
                        if (age < 0f || age >= .29f) continue;
                        float height = 1.5f * Mathf.Clamp01(age / .075f);
                        var spike = spikeRows[i].transform;
                        spike.localScale = new Vector3(1.35f, Mathf.Max(.02f, height), 1f);
                        spike.position = new Vector2(spike.position.x, guardianFloor + height * .5f);
                        if (!treeHit && age > .035f && new Bounds(spike.position, new Vector3(1.3f,height,1f)).Intersects(target))
                            HitFromTree(boss.x, Vector2.zero, 0f);
                    }
                    break;
                case TreeMove.Curse:
                    if (treeHit || hero.y - .80f > guardianFloor + .24f || hero.y < guardianFloor) break;
                    foreach (var zone in vineZones)
                    {
                        if (Mathf.Abs(hero.x - zone.transform.position.x) >= 1.42f) continue;
                        treeHit = true;
                        rushDistance = 0f;
                        ResetCombo();
                        player.ApplyTreeControl(.86f, Vector2.zero);
                        ForestNotice("藤蔓缠住了脚踝！");
                        break;
                    }
                    break;
            }
        }

        private bool GuardianChargeBlocked(Bounds body, float distance)
        {
            var size = new Vector2(body.size.x - .06f, body.size.y - .14f);
            return Physics2D.BoxCast(body.center + Vector3.up*.05f, size, 0f,
                Vector2.right * treeFacing, distance, treeGround);
        }

        private void HitFromTree(float originX, Vector2 velocity, float controlTime)
        {
            if (hitInvulnerabilityTimer > 0f) return;
            float side = originX - player.Position.x;
            if (shieldTime > 0f && side * shieldFacing > 0f)
            {
                treeHit = true;
                return;
            }

            treeHit = true;
            TakeDamage();
            if (gameState == EGameState.Play && controlTime > 0f)
            {
                rushDistance = 0f;
                player.ApplyTreeControl(controlTime, velocity);
            }
        }

        private void FinishGuardianStrike()
        {
            ClearGuardianArt();
            treeBody.color = new Color(.75f,.78f,.68f);
            treePhase = TreePhase.Recovery;
            treeTimer = treeMove == TreeMove.Charge ? .68f : .48f;
        }

        private void ClearGuardianArt()
        {
            treeWhip.SetActive(false);
            treeWarning.SetActive(false);
            foreach (var spike in spikeRows) spike.SetActive(false);
            foreach (var zone in vineZones) zone.SetActive(false);
            foreach (var mark in curseMarks) mark.SetActive(false);
        }

        private static void SetGuardianArt(GameObject art, Vector2 position, Color tint)
        {
            art.transform.position = position;
            art.GetComponentInChildren<SpriteRenderer>(true).color = tint;
            art.SetActive(true);
        }
    }
}
