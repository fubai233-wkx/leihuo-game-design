using System.Collections.Generic;
using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private const float UltimateChargePerHit = 0.1f;
        private const int UltimateDamage = 100;
        private const float UltimateCinematicTime = 1.15f;
        private const float UltimateTravelTime = 0.34f;
        private const float UltimateDistance = 6f;
        private float ultimateCharge;
        private bool ultimateActive;
        private bool ultimateHealed;
        private float ultimateTimer;
        private float ultimateHealTimer;
        private float ultimateTrailTimer;
        private int ultimateFacing;
        private Vector2 ultimateStart;
        private Vector2 ultimateFarthest;
        private readonly HashSet<EnemyBlock> ultimateHits = new HashSet<EnemyBlock>();
        private bool ultimateHitBoss;
        private Texture2D ultimateArt;
        private Texture2D ultimateOrb;
        private LineRenderer[] ultimateLines;
        private Material ultimateLineMaterial;
        private GUIStyle ultimateLabelStyle;

        private void CreateUltimateEffects()
        {
            ultimateArt = Resources.Load<Texture2D>("Ultimate/yone_cutscene");
            const int size = 64;
            ultimateOrb = new Texture2D(size, size, TextureFormat.RGBA32, false);
            ultimateOrb.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 31.5f) / 31.5f;
                float dy = (y - 31.5f) / 31.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 0.98f) continue;
                if (r > 0.84f) pixels[y * size + x] = new Color32(235, 175, 89, 255);
                else
                {
                    float shine = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.3f) * (dx + 0.3f) + (dy + 0.35f) * (dy + 0.35f)));
                    pixels[y * size + x] = new Color32((byte)(115 + shine * 140), (byte)(13 + shine * 65), (byte)(32 + shine * 40), 255);
                }
            }
            ultimateOrb.SetPixels32(pixels);
            ultimateOrb.Apply();
            Shader shader = Shader.Find("Sprites/Default");
            ultimateLineMaterial = new Material(shader);
            ultimateLines = new LineRenderer[3];
            for (int i = 0; i < ultimateLines.Length; i++)
            {
                GameObject line = new GameObject("UltimateSlash" + i);
                line.transform.SetParent(transform, false);
                LineRenderer renderer = line.AddComponent<LineRenderer>();
                renderer.material = ultimateLineMaterial;
                renderer.positionCount = 2;
                renderer.useWorldSpace = true;
                renderer.sortingLayerName = "Player";
                renderer.sortingOrder = 24 + i;
                renderer.startWidth = i == 0 ? 0.55f : (i == 1 ? 0.16f : 0.08f);
                renderer.endWidth = i == 0 ? 0.05f : 0.01f;
                renderer.startColor = renderer.endColor = i == 0 ? new Color(0.75f, 0.01f, 0.06f, 0.7f) :
                    (i == 1 ? new Color(1f, 0.18f, 0.2f, 1f) : Color.white);
                renderer.enabled = false;
                ultimateLines[i] = renderer;
            }
        }

        private void ChargeUltimate()
        {
            ultimateCharge = Mathf.Min(1f, ultimateCharge + UltimateChargePerHit);
        }

        private void TryStartUltimate()
        {
            if (ultimateActive || ultimateCharge < 0.999f || !player.CanAttack || !Input.GetKeyDown(KeyCode.Q)) return;
            ultimateCharge = 0f;
            ultimateActive = true;
            ultimateTimer = 0f;
            ultimateHealed = false;
            ultimateHitBoss = false;
            ultimateHits.Clear();
            ultimateFacing = player.Facing;
            ultimateStart = ultimateFarthest = player.Position;
            StopSpinSkill();
            ResetCombo();
            comboRecoveryTimer = 0f;
            player.SetDamageFlash(false);
        }

        private void UpdateUltimate(float deltaTime)
        {
            float previousTime = ultimateTimer;
            ultimateTimer += deltaTime;
            float dashTime = ultimateTimer - UltimateCinematicTime;
            if (dashTime > 0f)
            {
                Vector2 oldPosition = player.Position;
                float targetX;
                if (dashTime <= UltimateTravelTime)
                {
                    targetX = ultimateStart.x + ultimateFacing * UltimateDistance * Mathf.Clamp01(dashTime / UltimateTravelTime);
                }
                else
                {
                    if (previousTime <= UltimateCinematicTime + UltimateTravelTime) ultimateFarthest = player.Position;
                    targetX = Mathf.Lerp(ultimateFarthest.x, ultimateStart.x,
                        Mathf.Clamp01((dashTime - UltimateTravelTime) / UltimateTravelTime));
                }
                player.MoveForUltimate(targetX - player.Position.x);
                HitUltimateTargets(oldPosition, player.Position);
                DrawUltimateTrail(ultimateStart, dashTime <= UltimateTravelTime ? player.Position : ultimateFarthest);
            }
            if (ultimateTimer >= UltimateCinematicTime + UltimateTravelTime * 2f)
            {
                ultimateActive = false;
                ultimateTrailTimer = 0.3f;
                hitInvulnerabilityTimer = Mathf.Max(hitInvulnerabilityTimer, 0.3f);
            }
        }

        private void HitUltimateTargets(Vector2 from, Vector2 to)
        {
            if (!inBossBattle)
            {
                foreach (EnemyBlock enemy in enemies)
                {
                    if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive || ultimateHits.Contains(enemy)) continue;
                    if (!UltimatePathTouches(enemy.Bounds, from, to)) continue;
                    ultimateHits.Add(enemy);
                    enemy.TakeDamage(UltimateDamage, from);
                    HealFromUltimate();
                }
            }
            else if (!ultimateHitBoss && arenaBoss != null && !arenaBoss.Defeated && UltimatePathTouches(arenaBoss.BodyBounds, from, to))
            {
                ultimateHitBoss = true;
                arenaBoss.TakeDamage(UltimateDamage);
                HealFromUltimate();
            }
        }

        private static bool UltimatePathTouches(Bounds bounds, Vector2 from, Vector2 to)
        {
            Vector2 closestOnPath = new Vector2(Mathf.Clamp(bounds.center.x, Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x)), from.y);
            Vector2 closestOnTarget = bounds.ClosestPoint(closestOnPath);
            if (Physics2D.Linecast(closestOnPath, closestOnTarget, LayerMask.GetMask("Ground"))) return false;
            bounds.Expand(new Vector3(0.9f, 1.1f, 0f));
            if (bounds.Contains(from)) return true;
            Vector2 movement = to - from;
            if (movement.sqrMagnitude < 0.000001f) return false;
            float distance;
            return bounds.IntersectRay(new Ray(from, movement.normalized), out distance) && distance <= movement.magnitude;
        }

        private void HealFromUltimate()
        {
            if (ultimateHealed) return;
            ultimateHealed = true;
            if (currentHealth < MaxHealth)
            {
                currentHealth++;
                ultimateHealTimer = 1f;
            }
        }

        private void DrawUltimateTrail(Vector2 from, Vector2 to)
        {
            for (int i = 0; i < ultimateLines.Length; i++)
            {
                ultimateLines[i].enabled = true;
                Vector2 offset = Vector2.up * (i == 1 ? 0.18f : (i == 2 ? -0.14f : 0f));
                ultimateLines[i].SetPosition(0, from + offset);
                ultimateLines[i].SetPosition(1, to + offset);
            }
        }

        private void UpdateUltimateAftereffects(float deltaTime)
        {
            ultimateHealTimer = Mathf.Max(0f, ultimateHealTimer - deltaTime);
            if (ultimateTrailTimer <= 0f) return;
            ultimateTrailTimer -= deltaTime;
            if (ultimateTrailTimer <= 0f)
                foreach (LineRenderer line in ultimateLines) line.enabled = false;
        }

        private void ResetUltimate()
        {
            ultimateActive = false;
            ultimateCharge = 0f;
            ultimateHealTimer = ultimateTrailTimer = 0f;
            if (ultimateLines != null) foreach (LineRenderer line in ultimateLines) if (line != null) line.enabled = false;
        }

        private void DrawUltimateUI()
        {
            if (ultimateOrb == null) return;
            Rect orb = new Rect(80f, 56f, 65f, 65f);
            Color old = GUI.color;
            GUI.color = ultimateCharge >= 0.999f ? Color.white : new Color(0.4f, 0.4f, 0.4f, 0.9f);
            GUI.DrawTexture(orb, ultimateOrb, ScaleMode.ScaleToFit, true);
            GUI.color = old;
            if (ultimateLabelStyle == null)
                ultimateLabelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold };
            GUI.Label(orb, Mathf.RoundToInt(ultimateCharge * 100f) + "%", ultimateLabelStyle);
            GUI.Label(new Rect(orb.x + 23f, orb.yMax, 30f, 22f), "Q");
            if (ultimateHealTimer > 0f && Camera.main != null)
            {
                Vector3 p = Camera.main.WorldToScreenPoint(player.Position + Vector2.up * (1.4f + (1f - ultimateHealTimer)));
                GUI.color = new Color(0.3f, 1f, 0.4f, Mathf.Clamp01(ultimateHealTimer * 2f));
                GUI.Label(new Rect(p.x - 45f, Screen.height - p.y - 18f, 90f, 36f), "+1 HP", ultimateLabelStyle);
                GUI.color = old;
            }
            if (ultimateActive && ultimateTimer < UltimateCinematicTime) DrawUltimateCinematic();
        }

        private void DrawUltimateCinematic()
        {
            float t = ultimateTimer / UltimateCinematicTime;
            Color old = GUI.color;
            GUI.color = new Color(0.08f, 0f, 0.02f, 0.93f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (ultimateArt != null)
            {
                float shake = t < 0.25f ? Mathf.Sin(t * 90f) * 12f : 0f;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(-shake, Screen.height * 0.08f, Screen.width + 2f * shake, Screen.height * 0.84f), ultimateArt, ScaleMode.ScaleAndCrop);
            }
            Matrix4x4 matrix = GUI.matrix;
            for (int i = 0; i < 8; i++)
            {
                float y = Screen.height * (0.15f + i * 0.105f);
                float slide = t > 0.65f ? (t - 0.65f) * (i % 2 == 0 ? 180f : -180f) : 0f;
                Vector2 pivot = new Vector2(Screen.width * 0.5f + slide, y);
                GUIUtility.RotateAroundPivot(i % 2 == 0 ? -17f : -13f, pivot);
                GUI.color = i % 2 == 0 ? new Color(1f, 0.04f, 0.1f, 0.85f) : new Color(1f, 0.8f, 0.8f, 0.9f);
                GUI.DrawTexture(new Rect(-Screen.width * 0.2f + slide, y, Screen.width * 1.4f, i % 2 == 0 ? 3f : 1f), Texture2D.whiteTexture);
                GUI.matrix = matrix;
            }
            if (t < 0.1f || t > 0.92f)
            {
                GUI.color = new Color(1f, 0.3f, 0.3f, t < 0.1f ? 0.55f : (t - 0.92f) * 7f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private void DisposeUltimateEffects()
        {
            if (ultimateLines != null) foreach (LineRenderer line in ultimateLines) if (line != null) Destroy(line.gameObject);
            if (ultimateLineMaterial != null) Destroy(ultimateLineMaterial);
            if (ultimateOrb != null) Destroy(ultimateOrb);
        }
    }
}
