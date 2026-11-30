using System.Collections.Generic;
using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private const float SpinDuration = 1.2f;
        private const float SpinCooldown = 8f;
        private const float SpinReach = 2.15f;
        private const int SpinDamage = 10;
        private float spinTimer;
        private float spinCooldownTimer;
        private bool spinActive;
        private int spinTurn;
        private bool spinHitBoss;
        private readonly HashSet<EnemyBlock> spinHitEnemies = new HashSet<EnemyBlock>();
        private Texture2D spinSwordTexture;
        private Sprite spinSwordSprite;
        private SpriteRenderer spinSwordRenderer;
        private GUIStyle spinCooldownStyle;

        private void CreateSpinSword()
        {
            const int width = 20, height = 40;
            spinSwordTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            spinSwordTexture.filterMode = FilterMode.Point;
            Color32[] pixels = new Color32[width * height];
            Color32 dark = new Color32(43, 49, 72, 255);
            Color32 steel = new Color32(183, 218, 239, 255);
            Color32 shine = new Color32(246, 252, 255, 255);
            Color32 gold = new Color32(245, 181, 49, 255);
            for (int y = 2; y < 10; y++)
                for (int x = 8; x <= 11; x++) pixels[y * width + x] = (x == 8 || x == 11) ? dark : gold;
            for (int y = 9; y <= 12; y++)
                for (int x = 3; x <= 16; x++) pixels[y * width + x] = (y == 9 || x == 3 || x == 16) ? dark : gold;
            for (int y = 13; y < 38; y++)
            {
                int half = y < 32 ? 4 : Mathf.Max(0, (38 - y) * 4 / 6);
                for (int x = 9 - half; x <= 10 + half; x++)
                    pixels[y * width + x] = (x == 9 - half || x == 10 + half) ? dark : (x <= 9 ? shine : steel);
            }
            spinSwordTexture.SetPixels32(pixels);
            spinSwordTexture.Apply();
            spinSwordSprite = Sprite.Create(spinSwordTexture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.1f), 16f);
            GameObject sword = new GameObject("SpinGreatsword");
            sword.transform.SetParent(transform, false);
            spinSwordRenderer = sword.AddComponent<SpriteRenderer>();
            spinSwordRenderer.sprite = spinSwordSprite;
            spinSwordRenderer.sortingLayerName = "Player";
            spinSwordRenderer.sortingOrder = 19;
            spinSwordRenderer.enabled = false;
        }

        private void UpdateSpinInput(float deltaTime)
        {
            spinCooldownTimer = Mathf.Max(0f, spinCooldownTimer - deltaTime);
            if (!spinActive && spinCooldownTimer <= 0f && player.CanAttack && Input.GetMouseButtonDown(1))
            {
                ResetCombo();
                comboRecoveryTimer = 0f;
                spinActive = true;
                spinTimer = 0f;
                spinTurn = 0;
                spinHitBoss = false;
                spinHitEnemies.Clear();
                spinCooldownTimer = SpinCooldown;
                spinSwordRenderer.enabled = true;
            }
        }

        private void UpdateSpinSkill(float deltaTime)
        {
            if (!spinActive) return;
            float previous = spinTimer;
            spinTimer = Mathf.Min(SpinDuration, spinTimer + deltaTime);
            // Sample the swept angle so a low frame rate cannot skip an enemy.
            int samples = Mathf.Max(1, Mathf.CeilToInt((spinTimer - previous) / SpinDuration * 720f / 10f));
            for (int i = 1; i <= samples; i++)
            {
                float t = Mathf.Lerp(previous, spinTimer, (float)i / samples);
                int turn = Mathf.Min(1, Mathf.FloorToInt(t / SpinDuration * 2f));
                if (turn != spinTurn)
                {
                    spinTurn = turn;
                    spinHitEnemies.Clear();
                    spinHitBoss = false;
                }
                float angle = 90f - t / SpinDuration * 720f;
                Vector2 direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                if (!inBossBattle)
                {
                    foreach (EnemyBlock enemy in enemies)
                    {
                        if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive || spinHitEnemies.Contains(enemy)) continue;
                        if (SpinBladeTouches(enemy.Bounds, direction))
                        {
                            spinHitEnemies.Add(enemy);
                            enemy.TakeDamage(SpinDamage, player.Position);
                            ChargeUltimate();
                        }
                    }
                }
                else if (!spinHitBoss && arenaBoss != null && !arenaBoss.Defeated && SpinBladeTouches(arenaBoss.BodyBounds, direction))
                {
                    spinHitBoss = true;
                    arenaBoss.TakeDamage(SpinDamage);
                    ChargeUltimate();
                }
            }
            spinSwordRenderer.transform.position = player.Position;
            spinSwordRenderer.transform.rotation = Quaternion.Euler(0f, 0f, -spinTimer / SpinDuration * 720f);
            if (spinTimer >= SpinDuration) StopSpinSkill();
        }

        private bool SpinBladeTouches(Bounds bounds, Vector2 direction)
        {
            Vector2 center = player.Position;
            Vector2 closest = bounds.ClosestPoint(center);
            if ((closest - center).sqrMagnitude > SpinReach * SpinReach) return false;
            bounds.Expand(0.25f);
            if (bounds.Contains(center)) return true;
            Ray ray = new Ray(center, direction);
            float distance;
            return bounds.IntersectRay(ray, out distance) && distance <= SpinReach;
        }

        private void StopSpinSkill()
        {
            spinActive = false;
            if (spinSwordRenderer != null) spinSwordRenderer.enabled = false;
            if (player != null) player.SetSpinSkillActive(false);
        }

        private void DrawSpinSkill()
        {
            if (spinSwordTexture == null) return;
            Rect box = new Rect(18f, 58f, 50f, 50f);
            Color previous = GUI.color;
            GUI.color = spinActive ? new Color(0.25f, 0.72f, 1f, 1f) : new Color(0.16f, 0.2f, 0.3f, 0.95f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(box.x + 8f, box.y + 3f, 34f, 42f), spinSwordTexture, ScaleMode.ScaleToFit, true);
            if (spinCooldownTimer > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.62f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (spinCooldownStyle == null)
                    spinCooldownStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
                GUI.Label(box, Mathf.CeilToInt(spinCooldownTimer).ToString(), spinCooldownStyle);
            }
            GUI.color = previous;
            GUI.Label(new Rect(box.x, box.yMax, 60f, 22f), "RMB");
        }
    }
}
