using System.Collections;
using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        // Both latches use the same contact and projectile rules. The western latch
        // sits deep inside an opening tall enough for a seed, too short for the explorer.
        private static readonly Vector2[] ButtonSites = {
            new Vector2(32.15f, 14.15f), new Vector2(7.65f, 16.63f)
        };
        private static readonly Vector2[] GateFeet = {
            new Vector2(30.52f, 13.6f), new Vector2(BossBoughDoorX, BossBoughHeight)
        };
        private const int WestGate = 1;
        private const float GateHeight = 2.24f;
        private const float ButtonRadius = .30f;
        private const int AllTraits = (1 << (int)Trait.Shot) | (1 << (int)Trait.Rush) | (1 << (int)Trait.Shield);
        private int knownTraits, pressedButtons;
        private static ExpeditionMemory pendingExpedition;
        private readonly Transform[] gateBars = new Transform[GateFeet.Length];
        private readonly float[] gateOpening = new float[GateFeet.Length];
        private readonly SpriteRenderer[] buttonFaces = new SpriteRenderer[ButtonSites.Length];
        private readonly SpriteRenderer[] gateLights = new SpriteRenderer[GateFeet.Length];
        private readonly SpriteRenderer[][] cableLights = new SpriteRenderer[GateFeet.Length][];
        private readonly Sprite[] buttonSprites = new Sprite[3];
        private static readonly Color32 Bronze = new Color32(76, 57, 47, 255);
        private static readonly Color32 Amber = new Color32(255, 189, 78, 255);
        private static readonly Color32 Jade = new Color32(126, 245, 175, 255);
        private Sprite sparkSprite;

        private sealed class ExpeditionMemory
        {
            public int known, buttons, active, lamp;
            public Trait[] loadout;
        }

        private bool Knows(Trait trait) => (knownTraits & (1 << (int)trait)) != 0;
        private bool ButtonPressed(int index) => (pressedButtons & (1 << index)) != 0;
        private static Sprite TrailArt(string name) => Resources.Load<Sprite>("ForestDemo/Expedition/" + name);
        private readonly Sprite[] traitMarks = new Sprite[4];

        private Sprite TraitMark(Trait trait)
        {
            int index = (int)trait;
            if (trait == Trait.Empty) return null;
            if (traitMarks[index] == null)
                traitMarks[index] = TrailArt(trait == Trait.Shot ? "MarkEye" : trait == Trait.Shield ? "MarkMirror" : "MarkFault");
            return traitMarks[index];
        }

        private void SaveExpeditionAtLantern()
        {
            pendingExpedition = new ExpeditionMemory { known = knownTraits, buttons = pressedButtons, active = chosen, lamp = respawnRoom, loadout = (Trait[])slots.Clone() };
        }

        private void BuildArchiveTrail()
        {
            if (skipIntroOnNextLoad && pendingExpedition != null)
            {
                knownTraits = pendingExpedition.known;
                pressedButtons = pendingExpedition.buttons;
                chosen = pendingExpedition.active;
                respawnRoom = pendingExpedition.lamp;
                pendingExpedition.loadout.CopyTo(slots, 0);
            }
            pendingExpedition = null;

            PlaceTrailProp("测绘营地", -1.75f, 0f, 2.56f, 1.51f, TrailArt("SurveyCamp"));
            PlaceTrailProp("镜蜂蜡巢", 40.8f, 7.09f, 1.28f, 1.52f, TrailArt("WaxNest"));
            Sprite stone = TrailArt("RuinStone"), fern = TrailArt("ForestFern");
            PlaceTrailProp("遗址 · 斜碑", -4.7f, 0f, 1.45f, 1.05f, stone);
            PlaceTrailProp("林下蕨", -4.4f, 0f, 1.17f, .71f, fern);
            PlaceTrailProp("石阶残片", 23.5f, 0f, 1.8f, 1.05f, stone);
            PlaceTrailProp("林下蕨", 30.45f, 0f, 1.49f, .95f, fern);
            PlaceTrailProp("花巢", 15.7f, MiddleHighBoughHeight, 1.1f, .64f, fern);
            PlaceTrailProp("角壳巢石", 35.5f, 8.05f, 1.01f, .64f, stone);
            PlaceTrailProp("镜蜂巢石", 43.4f, 9.35f, 1.23f, .73f, stone);

            PlaceTrailProp("西树古门", BossBoughDoorX, BossBoughHeight, 3.15f, 3.08f, TrailArt("ArchiveGate"));
            BuildTrailButtons();
            BuildLoadoutSteles();
        }

        private void BuildTrailButtons()
        {
            // The hood, sill and back are solid from both sides. The only open side faces east.
            Vector2 socket = ButtonSites[WestGate];
            foreach (float offset in new[] { -.41f, .41f })
                ForestBlock("按钮木龛横梁", socket + new Vector2(.46f, offset), new Vector2(1.96f, .32f),
                    Color.white, true, 3, PaintTrunk(new Vector2(1.96f, .32f), socket.x + offset, true));
            ForestBlock("木龛背板", socket + Vector2.left * .51f, new Vector2(.30f, .90f),
                Bronze, true, 3);
            ForestBlock("按钮铜座", ButtonSites[0] + Vector2.down * .32f, new Vector2(.20f, .54f), Bronze, false, 3);
            for (int state = 0; state < buttonSprites.Length; state++)
                buttonSprites[state] = PaintTrailButton(state);

            Sprite bars = PaintPixels(19, 35, (x, y) => {
                bool rail = y == 9 || y == 10 || y == 27 || y == 28;
                if (rail) return y == 10 || y == 28 ? new Color32(173, 132, 78, 255) : Bronze;
                int rib = x % 5;
                if (rib > 2 || (y == 0 && rib != 1)) return default;
                return rib == 1 ? new Color32(154, 142, 103, 255) : new Color32(61, 63, 55, 255);
            });
            for (int i = 0; i < GateFeet.Length; i++)
            {
                Vector2 foot = GateFeet[i];
                Vector2 head = foot + Vector2.up * GateHeight;
                float width = i == WestGate ? 1.34f : .84f;
                gateBars[i] = ForestBlock("升降栅门", foot + Vector2.up * GateHeight * .5f,
                    new Vector2(width, GateHeight), Color.white, true, 3, bars).transform;
                ForestBlock("门楣铜轨", head, new Vector2(width + .22f, .18f), Bronze, false, 4);
                gateLights[i] = WorldMark("门楣指示灯", head, .33f, buttonSprites[0]);
                buttonFaces[i] = WorldMark("铜扣按钮", ButtonSites[i], ButtonRadius * 2f, buttonSprites[0]);
                float side = foot.x + width * .5f + .13f;
                float underside = ButtonSites[i].y - .54f;
                Vector2[] route = { ButtonSites[i], new Vector2(ButtonSites[i].x, underside),
                    new Vector2(side, underside), new Vector2(side, head.y), head };
                cableLights[i] = new SpriteRenderer[route.Length - 1];
                for (int k = 0; k < route.Length - 1; k++)
                {
                    Vector2 span = route[k + 1] - route[k];
                    Vector2 size = new Vector2(Mathf.Abs(span.x), Mathf.Abs(span.y));
                    Vector2 center = (route[k] + route[k + 1]) * .5f;
                    ForestBlock("铜线外皮", center, size + Vector2.one * .11f, Bronze, false, 2);
                    cableLights[i][k] = ForestBlock("铜线", center, size + Vector2.one * .045f,
                        Amber, false, 3).GetComponent<SpriteRenderer>();
                }
                SetGateOpening(i, ButtonPressed(i) ? 1f : 0f);
            }
            RefreshButtons();
        }

        private Sprite PaintTrailButton(int state)
        {
            Color32 glass = state == 0 ? new Color32(95, 99, 83, 255) : state == 1 ? Amber : Jade;
            return PaintPixels(15, 15, (x, y) => {
                int dx = x - 7, dy = y - 7;
                int radius = dx * dx + dy * dy;
                if (radius > 54) return default;
                if (radius > 39) return Bronze;
                if (radius > 28) return x < 7 || y > 8 ? new Color32(225, 177, 101, 255) : new Color32(140, 103, 70, 255);
                if (radius > 18) return new Color32(46, 59, 52, 255);
                if (state == 2 && ((dx == -2 && dy == 0) || (dx == -1 && dy == -1) ||
                    (dx >= 0 && dx < 3 && dy == dx))) return Bronze;
                if (state == 1 && x >= 5 && x <= 7 && y == 9) return new Color32(255, 241, 181, 255);
                return glass;
            });
        }

        private void SetGateOpening(int index, float open)
        {
            gateOpening[index] = open;
            Transform bars = gateBars[index];
            float height = GateHeight * (1f - open);
            bars.localPosition = GateFeet[index] + Vector2.up * (GateHeight - height * .5f);
            bars.localScale = new Vector3(bars.localScale.x, Mathf.Max(.01f, height), 1f);
            bars.gameObject.SetActive(open < 1f);
        }

        private void PlaceTrailProp(string name, float x, float ground, float width, float height, Sprite sprite)
        {
            ForestBlock(name, new Vector2(x, ground + height * .5f), new Vector2(width, height), Color.white, false, -1, sprite);
        }

        private SpriteRenderer WorldMark(string name, Vector2 position, float size, Sprite art)
        {
            return ForestBlock(name, position, Vector2.one * size, Color.white, false, 6, art).GetComponentInChildren<SpriteRenderer>();
        }

        private static readonly Vector2[] SteleFeet = {
            new Vector2(38.15f, 9.35f), new Vector2(8.85f, BossBoughHeight)
        };

        private void BuildLoadoutSteles()
        {
            // One pixel pattern for both stations: an incised clay spiral set into a notched stone.
            string[] rows = {
                "      eeeee      ", "    eeaaaabe     ", "   eabbbbbbbe    ", "  eabbbbbbbbce   ",
                "  eabcccccbbce   ", "  eabcdddccbce   ", "  eacddhddccce   ", "  eacdhhhdccce   ",
                "  eacdhdhdccce   ", "  eacdhdhdccce   ", "  eacdhdddccce   ", "  eacdhhhhccce   ",
                "  eacdddddccce   ", "  eabccccbbcee   ", "  eabbbbbbcbce   ", "  eabbbbcbbbce   ",
                "  eabbbbcbbbce   ", "  eabbbbccbbce   ", "  eabbbbbcccee   ", " eaaabbbbbbccce  ",
                "eabbbbbbbbbbbcce ", "ecccccccccccccce "
            };
            Sprite stone = PaintPixels(17, rows.Length, (x,y) => {
                switch (rows[rows.Length - 1 - y].PadRight(17)[x]) {
                    case 'e': return new Color32(48, 54, 49, 255);
                    case 'a': return new Color32(169, 167, 123, 255);
                    case 'b': return new Color32(107, 125, 106, 255);
                    case 'c': return new Color32(73, 85, 77, 255);
                    case 'd': return new Color32(165, 94, 67, 255);
                    case 'h': return new Color32(255, 208, 130, 255);
                    default: return default;
                }
            });
            foreach (Vector2 feet in SteleFeet)
                ForestBlock("陶纹换技碑", feet + Vector2.up * .83f, new Vector2(1.28f, 1.66f), Color.white, false, 3, stone);
        }

        private bool CanConsultArchive(Vector2 p)
        {
            foreach (Vector2 feet in SteleFeet)
                if (Mathf.Abs(p.x - feet.x) <= 1.5f && Mathf.Abs(p.y - feet.y - .8f) <= .95f) return true;
            return false;
        }

        private Trait NextSteleTrait()
        {
            foreach (Trait trait in NestTraits)
                if (Knows(trait) && System.Array.IndexOf(slots, trait) < 0) return trait;
            return slots[1 - chosen];
        }

        private void ExchangeReserve()
        {
            Trait next = NextSteleTrait();
            if (next == Trait.Empty) return;
            int other = 1 - chosen;
            if (slots[other] == next) slots[other] = slots[chosen];
            slots[chosen] = next;
            ForestNotice("陶纹碑   ·   " + (chosen == 0 ? "Q" : "E") + " 已装备「" + TraitNames[(int)next] + "」");
        }

        private string SteleHint()
        {
            if (knownTraits == 0) return "陶纹碑   ·   净化魔物后，可以在这里更换特性。";
            Trait next = NextSteleTrait();
            return next == Trait.Empty ? "陶纹碑   ·   Q / E 选槽。净化更多魔物可获得其他特性。"
                : "陶纹碑   ·   Q / E 选槽     F 将「" + TraitNames[(int)next] + "」换入 " + (chosen == 0 ? "Q" : "E") + " 槽";
        }

        private void RefreshButtons()
        {
            for (int i = 0; i < ButtonSites.Length; i++)
            {
                int state = ButtonPressed(i) ? 2 : knownTraits == AllTraits ? 1 : 0;
                buttonFaces[i].sprite = gateLights[i].sprite = buttonSprites[state];
                foreach (var wire in cableLights[i])
                    wire.color = state == 2 ? (Color)Jade : state == 1 ? (Color)Amber : new Color32(116, 110, 85, 255);
            }
        }

        private void PressTrailButton(int index)
        {
            pressedButtons |= 1 << index;
            RefreshButtons();
            ForestNotice(index == WestGate ? "西树的栅门升起来了" : "栅门已开");
        }

        private bool TryPressButtonWithSeed(Vector2 origin, Vector2 direction, float distance)
        {
            if (guardianArena || knownTraits != AllTraits) return false;
            Vector2 end = origin + direction * distance;
            for (int i = 0; i < ButtonSites.Length; i++)
            {
                float reach = ButtonRadius + .09f;
                if (ButtonPressed(i) || PointSegmentDistanceSquared(ButtonSites[i], origin, end) > reach * reach) continue;
                PressTrailButton(i);
                return true;
            }
            return false;
        }

        private void TickTrailButtons(float dt)
        {
            if (knownTraits != AllTraits) return;
            Vector2 hero = player.Position;
            Rect body = new Rect(hero.x - .4f, hero.y - .8f, .8f, 1.1f);
            for (int i = 0; i < ButtonSites.Length; i++)
            {
                Vector2 button = ButtonSites[i];
                Vector2 nearest = new Vector2(Mathf.Clamp(button.x, body.xMin, body.xMax),
                    Mathf.Clamp(button.y, body.yMin, body.yMax));
                if (!ButtonPressed(i) && (button - nearest).sqrMagnitude <= ButtonRadius * ButtonRadius)
                    PressTrailButton(i);
                if (ButtonPressed(i) && gateOpening[i] < 1f)
                    SetGateOpening(i, Mathf.MoveTowards(gateOpening[i], 1f, dt * 2.8f));
            }
        }

        private Sprite ImpactSpark()
        {
            if (sparkSprite == null)
                sparkSprite = PaintPixels(13, 13, (x, y) => {
                    int ax = Mathf.Abs(x - 6), ay = Mathf.Abs(y - 6);
                    return (ax + ay <= 3 || ax == 0 || ay == 0) ? (Color32)Color.white : default;
                });
            return sparkSprite;
        }

        private void ShowBladeImpact(Vector2 point, int facing, bool heavy)
        {
            StartCoroutine(BladeSpark(point, facing, heavy));
        }

        private IEnumerator BladeSpark(Vector2 point, int facing, bool heavy)
        {
            var flash = WorldMark("刀击闪光", point, 1f, ImpactSpark());
            var root = flash.transform.parent;
            flash.sortingLayerName = "Player";
            flash.sortingOrder = 20;
            root.rotation = Quaternion.Euler(0, 0, facing * 32f);
            float duration = heavy ? .18f : .11f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float life = 1f - t / duration;
                root.localScale = new Vector3((heavy ? 1.35f : .8f) * life, .61f * life, 1f);
                flash.color = Color.Lerp(new Color(1f, .64f, .3f), Color.white, life);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        private IEnumerator RuneBurst(Vector2 point, Trait trait)
        {
            const int count = 7;
            var sparks = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var art = WorldMark("净化星屑", point, .17f, ImpactSpark());
                art.sortingLayerName = "Player";
                art.sortingOrder = 18;
                art.color = TraitColor(trait);
                sparks[i] = art.transform.parent;
            }
            for (float t = 0f; t < .46f; t += Time.deltaTime)
            {
                float u = t / .46f;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI * 2f / count + .32f;
                    sparks[i].position = point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.13f + u * .85f);
                    sparks[i].localScale = Vector3.one * (.18f * (1f - u));
                }
                yield return null;
            }
            foreach (var spark in sparks) Destroy(spark.gameObject);
        }

        private IEnumerator PurificationFlight(Vector2 start, Trait trait)
        {
            StartCoroutine(RuneBurst(start, trait));
            var rune = WorldMark("收录特性", start, .84f, TraitMark(trait));
            rune.sortingLayerName = "Player";
            rune.sortingOrder = 19;
            var root = rune.transform.parent;
            for (float t = 0f; t < .65f; t += Time.deltaTime)
            {
                float u = t / .65f;
                root.position = Vector2.Lerp(start, player.Position, u * u) + Vector2.up * (Mathf.Sin(u * Mathf.PI) * 1.15f);
                yield return null;
            }
            Destroy(root.gameObject);
        }
    }
}
