using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private static readonly Color JournalInk = new Color32(27, 43, 45, 245);
        private static readonly Color JournalLine = new Color32(106, 126, 109, 255);
        private static readonly Color Parchment = new Color32(241, 225, 185, 255);
        private static readonly Color MutedPaper = new Color32(174, 195, 177, 255);
        private static readonly Vector2[] NestSites = {
            new Vector2(15.85f, MiddleHighBoughHeight), new Vector2(34.45f, 8.05f), new Vector2(40.45f, 9.35f)
        };
        private static readonly Trait[] NestTraits = { Trait.Shot, Trait.Rush, Trait.Shield };
        private Texture2D expeditionCover;
        private Sprite recordedCreature;
        private Trait recordedTrait;
        private float discoveryTime;

        private void JournalPanel(Rect r)
        {
            IntroFill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, .04f, .06f, .36f));
            IntroFill(r, JournalLine);
            IntroFill(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), JournalInk);
            IntroFill(new Rect(r.x + 1, r.y + 1, Mathf.Min(26, r.width - 2), 2), IntroGold);
        }

        private void JournalText(Rect r, string text, float size, Color color, bool bold = false,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            IntroText(r, text, size, color, anchor, bold ? FontStyle.Bold : FontStyle.Normal);
        }

        private void MarkGUI(Rect rect, Trait trait, Color tint)
        {
            Sprite sprite = TraitMark(trait);
            if (sprite == null) return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, sprite.texture, ScaleMode.ScaleToFit);
            GUI.color = old;
        }

        private string CurrentObjective()
        {
            if (guardianArena) return forestBoss != null && !forestBoss.IsAlive ? "取回树心罗盘" : "树冠祭坛";
            int count = 0;
            foreach (Trait trait in NestTraits) if (Knows(trait)) count++;
            if (count < 3) return "净化林中魔物   " + count + " / 3";
            return ButtonPressed(WestGate) ? "穿过西树的栅门" : "沿高枝向西开门";
        }

        private string TrailHint()
        {
            if (forestNoticeTimer > 0f) return forestNotice;
            if (guardianArena) return GuardianArenaHint();
            Vector2 p = player.Position;
            if (CanConsultArchive(p)) return SteleHint();
            if (knownTraits == AllTraits && !ButtonPressed(WestGate))
            {
                if (p.x >= 29.2f && p.x <= 36f && Mathf.Abs(p.y - 14.4f) < 1.35f)
                    return ButtonPressed(0) ? "对岸高出一点。起跳后可以借角壳蜗的强冲再向左冲一段。"
                        : "脚边的铜钮连着一道栅门。";
                if (p.x >= 13f && p.x <= 20.5f && Mathf.Abs(p.y - 16.8f) < 1.3f)
                    return System.Array.IndexOf(slots, Trait.Shot) < 0 ? "西树门前有一座陶纹碑。换好射击，再回到这根高枝。"
                        : "对岸的铜钮嵌在窄缝里。这里能看见它的侧面。";
                if (p.x <= 10.5f && p.y > 16f) return "门下的铜线绕进了木龛。开口朝着对面的高枝。";
            }
            for (int i = 0; i < NestSites.Length; i++)
            {
                if (Knows(NestTraits[i]) || Mathf.Abs(p.y - NestSites[i].y - .8f) > 2.25f || Mathf.Abs(p.x - NestSites[i].x) > 5.2f) continue;
                if (i == 0) return "烛籽花锁定后会直射。避开红线，左键挥刀净化它。";
                if (i == 1) return "角壳蜗低头就要冲锋。越过它，趁它停下时反击。";
                return "镜翅蜂收盾蓄力后会用盾缘猛撞。绕到背后，或趁它收招时出刀。";
            }
            if (p.y > 12.8f && knownTraits != AllTraits)
                return !Knows(Trait.Shot) ? "烛籽花藏在中树左边的高枝上。" :
                    !Knows(Trait.Rush) ? "角壳蜗在东树的左低枝上巡游。" : "镜翅蜂守着东树的右低枝。";
            if (p.y > 12.8f && !ButtonPressed(WestGate)) return "沿高枝向西。顺着栅门旁的铜线找按钮。";
            return LessonHint();
        }

        private void DrawExpeditionHud()
        {
            float scale = Mathf.Min(Screen.width / 900f, Screen.height / 505f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale, height = Screen.height / scale;
            JournalPanel(new Rect(16, 14, 203, 50));
            JournalText(new Rect(27, 17, 116, 22), "探险家", 14, Parchment, true);
            JournalText(new Rect(147, 17, 60, 22), currentHealth + " / " + MaxHealth, 13, MutedPaper, false, TextAnchor.MiddleRight);
            IntroFill(new Rect(28, 43, 178, 10), new Color32(71, 57, 56, 255));
            float filled = 178f * currentHealth / MaxHealth;
            IntroFill(new Rect(28, 43, filled, 10), new Color32(198, 94, 81, 255));
            IntroFill(new Rect(28, 43, filled, 2), new Color32(250, 164, 118, 255));
            for (int i = 0; i < slots.Length; i++)
            {
                Rect box = new Rect(16 + i * 101, 69, 98, 34);
                Trait trait = slots[i];
                IntroFill(box, i == chosen ? IntroGold : JournalLine);
                IntroFill(new Rect(box.x+1,box.y+1,96,32), JournalInk);
                JournalText(new Rect(box.x+6,box.y+1,16,30), i == 0 ? "Q" : "E", 14, i == chosen ? IntroGold : MutedPaper, true);
                MarkGUI(new Rect(box.x+20,box.y+3,27,27), trait, Color.white);
                float cd = remaining[(int)trait];
                string state = trait == Trait.Empty ? "空槽" : cd > 0 ? cd.ToString("0.0") + "s" : TraitNames[(int)trait];
                JournalText(new Rect(box.x+48,box.y,47,32),state,14,trait == Trait.Empty ? MutedPaper : Parchment);
                if (cd > 0) IntroFill(new Rect(box.x+1,box.yMax-3,96 * (1f-cd / Cooldown[(int)trait]),2),IntroGold);
            }
            var goal = new Rect(width - 219, 14, 203, 50);
            JournalPanel(goal);
            JournalText(new Rect(goal.x+12,goal.y+2,179,19), guardianArena ? "守枝者" : "当前行程", 12, IntroGold, true);
            JournalText(new Rect(goal.x+12,goal.y+20,180,24), CurrentObjective(), 16, Parchment, true);
            if (guardianArena && forestBoss != null && forestBoss.IsAlive)
            {
                float bx = width * .5f - 105;
                IntroFill(new Rect(bx, 22, 210, 10), JournalInk);
                IntroFill(new Rect(bx + 2, 24, 206f * forestBoss.CurrentHealth / forestBoss.HealthLimit, 6), IntroGold);
                JournalText(new Rect(bx, 33, 210, 21), "守枝者", 14, Parchment, true, TextAnchor.MiddleCenter);
            }
            if (discoveryTime > 0f && recordedCreature != null)
            {
                float slide = Mathf.Clamp01((2.8f - discoveryTime) * 7f);
                float ax = width - 218f + (1f - slide) * 42f;
                var record = new Rect(ax, 72, 202, 61);
                JournalPanel(record);
                Texture2D atlas = recordedCreature.texture;
                Rect cell = recordedCreature.rect;
                GUI.DrawTextureWithTexCoords(new Rect(ax+2,73,57,57), atlas,
                    new Rect(cell.x/atlas.width,cell.y/atlas.height,cell.width/atlas.width,cell.height/atlas.height));
                JournalText(new Rect(ax+60,75,138,23),"已习得  ·  " + TraitNames[(int)recordedTrait],15,IntroGold,true);
                JournalText(new Rect(ax+60,99,138,25),"鼠标右键施放",14,Parchment);
            }
            float hintW = Mathf.Min(width - 44, 720);
            var hint = new Rect((width-hintW)*.5f,height-49,hintW,35);
            JournalPanel(hint);
            IntroText(new Rect(hint.x+9,hint.y,hint.width-18,hint.height),TrailHint(),16,Parchment,TextAnchor.MiddleCenter);
            GUI.matrix = old;
        }

        private const string CompassCollectedKey = "ForestDemo.Collection.HeartCompass";

        private void CloseTreasurePage()
        {
            if (!guardianArena)
            {
                forestEntry = ForestEntry.LevelSelect;
                return;
            }
            selectAfterGuardian = true;
            guardianDestination = LessonScenes[0];
            forestEntry = ForestEntry.None;
        }

        private void DrawTreasurePage(float width, float height, float u)
        {
            IntroFill(new Rect(0, 0, width, height), new Color(.045f, .09f, .10f, .87f));
            var page = new Rect((width - 620*u)*.5f, (height - 300*u)*.5f, 620*u, 300*u);
            JournalPanel(page);
            IntroFill(new Rect(page.x+203*u,page.y+26*u,1*u,244*u), JournalLine);
            if (treasureIllustration == null) treasureIllustration = TrailArt("CompassSeed").texture;
            GUI.DrawTexture(new Rect(page.x+11*u,page.y+38*u,185*u,202*u),treasureIllustration,ScaleMode.ScaleToFit);
            float x = page.x+228*u;
            IntroText(new Rect(x,page.y+31*u,353*u,32*u),"远征收藏   /   巨树森林",18*u,IntroGold,TextAnchor.MiddleLeft);
            IntroText(new Rect(x,page.y+69*u,353*u,58*u),"树心罗盘",40*u,Parchment,TextAnchor.MiddleLeft,FontStyle.Bold);
            IntroText(new Rect(x,page.y+139*u,360*u,66*u),"罗盘的针尖转向了古籍。我把它夹进两页纸之间，一片新叶从书脊里探了出来。",
                19*u,MutedPaper,TextAnchor.MiddleLeft);
            if (IntroButton(new Rect(x,page.y+227*u,235*u,44*u),guardianArena ? "收进手记   ›" : "返回选关   ›",u) && entryTime > .55f) CloseTreasurePage();
        }

        private Texture2D treasureIllustration;

        private Texture2D journeyCover;
        private Font journeyTitleFont;

        private void DrawExpeditionTitle(float width, float height, float unit)
        {
            if (journeyCover == null) journeyCover = Resources.Load<Texture2D>("ForestDemo/Expedition/SherdWorkbench");
            Rect screen = new Rect(0, 0, width, height);
            IntroFill(screen, IntroInk);
            if (journeyCover != null) GUI.DrawTexture(screen, journeyCover, ScaleMode.ScaleAndCrop);
            // Extend the shadow beneath the type on narrower viewports where the cover crops in.
            const int washes = 24;
            float shadeWidth = width * .61f;
            for (int i = 0; i < washes; i++)
            {
                float opacity = Mathf.Lerp(.72f, 0f, Mathf.SmoothStep(0f, 1f, i / (washes - 1f)));
                IntroFill(new Rect(i * shadeWidth / washes, 0f, shadeWidth / washes + 1f, height),
                    new Color(.024f,.067f,.068f,opacity));
            }

            float x = width * .074f, y = height * .37f;
            IntroFill(new Rect(x,y,36*unit,2*unit),IntroGold);
            Rect title = new Rect(x-3*unit,y+12*unit,445*unit,87*unit);
            if (journeyTitleFont == null)
                journeyTitleFont = Font.CreateDynamicFontFromOSFont(new[] { "SimSun", "Songti SC", "Microsoft YaHei" }, 68);
            Font previous = introLabel.font;
            if (journeyTitleFont != null) introLabel.font = journeyTitleFont;
            IntroText(title,"又一块陶片",65*unit,new Color32(255,237,201,255),TextAnchor.MiddleLeft,FontStyle.Bold);
            introLabel.font = previous;
            IntroText(new Rect(x,y+105*unit,386*unit,55*unit),"我把走过的地方画下来，\n再把带回的碎片，一块块拼好。",
                18*unit,Parchment,TextAnchor.UpperLeft);
            if (IntroButton(new Rect(x,y+179*unit,176*unit,46*unit),"开始探险   ›",unit))
                forestEntry = ForestEntry.LevelSelect;
            IntroText(new Rect(x,y+233*unit,250*unit,24*unit),"Enter / 空格   打开行程",14*unit,MutedPaper,TextAnchor.MiddleLeft);
        }
    }
}
