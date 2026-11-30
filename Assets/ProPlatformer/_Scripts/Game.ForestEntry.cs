using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private enum ForestEntry { None, Title, LevelSelect, Comic, Landing, Thoughts, Treasure }
        private static bool skipIntroOnNextLoad;
        private ForestEntry forestEntry;
        private float entryTime;
        private float comicPageTime;
        private int comicPanel;
        private int thoughtLine;
        private bool arrivalImpact;
        private int firstPlayFrame;
        private Texture2D comicArt;
        private GUIStyle introLabel;
        private GUIStyle introButton;
        private static readonly Color IntroInk = new Color(.035f,.067f,.076f,1f);
        private static readonly Color IntroGold = new Color(.96f,.78f,.42f,1f);
        private static readonly Rect[] ComicCells = {
            new Rect(0,.5f,.5f,.5f), new Rect(.5f,.5f,.5f,.5f),
            new Rect(0,0,.5f,.5f), new Rect(.5f,0,.5f,.5f)
        };
        private static readonly string[] ComicCaption = {
            "闭馆之后，她翻开了一本记录失落宝藏的古籍。",
            "泛黄的纸页上，巨树的图案亮了起来。",
            "她刚握住刀柄，裂隙就把她连同书页一起卷走。",
            "风声从耳边掠过。下方，一根覆苔的树枝越来越近。"
        };
        private static readonly string[] Thoughts = {
            "……还好刀没丢。下次翻这种书，得先找根绳子把自己拴住。",
            "古籍上说，魔物被净化时，会留下最拿手的招式。看来这本书，还缺几页野外笔记。"
        };

        private void StartForestEntry()
        {
            bool skip = skipIntroOnNextLoad || lesson != 0;
            skipIntroOnNextLoad = false;
            if (skip)
            {
                gameState = EGameState.Play;
                ForestMusic.Play(musicVolume);
                return;
            }

            ForestMusic.Stop();
            comicArt = Resources.Load<Texture2D>("ForestDemo/ForestPrologue");
            forestEntry = selectAfterGuardian ? ForestEntry.LevelSelect : ForestEntry.Title;
            selectAfterGuardian = false;
        }

        private bool UpdateForestEntry(float dt)
        {
            if (forestEntry == ForestEntry.None) return Time.frameCount <= firstPlayFrame;

            entryTime += dt;
            bool advance = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            switch (forestEntry)
            {
                case ForestEntry.Title:
                    if (advance) forestEntry = ForestEntry.LevelSelect;
                    break;
                case ForestEntry.LevelSelect:
                    if (Input.GetKeyDown(KeyCode.Escape)) forestEntry = ForestEntry.Title;
                    else if (advance) OpenComic();
                    break;
                case ForestEntry.Comic:
                    comicPageTime += dt;
                    if (advance || comicPageTime >= (comicPanel == 3 ? 4f : 3.1f)) AdvanceComic();
                    break;
                case ForestEntry.Treasure:
                    if (entryTime > .55f && (advance || Input.GetKeyDown(KeyCode.Escape))) CloseTreasurePage();
                    break;
                case ForestEntry.Landing:
                    AnimateArrival();
                    break;
                case ForestEntry.Thoughts:
                    if (advance && entryTime > .18f) AdvanceThought();
                    break;
            }
            return true;
        }

        private float timeScaleBeforePause;
        private int resumeInputFrame = -1;

        private bool UpdatePauseMenu()
        {
            if (gameState == EGameState.Pause)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ResumeFromPause();
                return true;
            }
            if (gameState != EGameState.Play) return false;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                timeScaleBeforePause = Time.timeScale;
                Time.timeScale = 0f;
                SetForestAudioPaused(true);
                gameState = EGameState.Pause;
                return true;
            }
            return Time.frameCount <= resumeInputFrame;
        }

        private void RestorePauseTimeScale()
        {
            if (gameState == EGameState.Pause) Time.timeScale = timeScaleBeforePause;
        }

        private void ResumeFromPause()
        {
            RestorePauseTimeScale();
            SaveAudioSettings();
            SetForestAudioPaused(false);
            gameState = EGameState.Play;
            resumeInputFrame = Time.frameCount + 1;
        }

        private void DrawPauseMenu()
        {
            PrepareIntroStyles();
            GUI.depth = -10;
            float width = Screen.width, height = Screen.height;
            float unit = Mathf.Min(width / 760f, height / 520f);
            IntroFill(new Rect(0, 0, width, height), new Color(.018f,.034f,.044f,.72f));
            var panel = new Rect((width - 430*unit)*.5f, (height - 374*unit)*.5f, 430*unit, 374*unit);
            IntroFill(panel, IntroInk);
            IntroFill(new Rect(panel.x,panel.y,panel.width,2*unit), IntroGold);
            IntroText(new Rect(panel.x, panel.y + 19*unit, panel.width, 54*unit), "游戏暂停",
                36*unit, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            DrawPauseVolume(panel, unit, 94f, "总音量", MasterVolumeKey, ref masterVolume);
            DrawPauseVolume(panel, unit, 144f, "音效", EffectsVolumeKey, ref effectsVolume);
            DrawPauseVolume(panel, unit, 194f, "BGM", MusicVolumeKey, ref musicVolume);
            if (Event.current.rawType == EventType.MouseUp) SaveAudioSettings();

            if (IntroButton(new Rect(panel.x+34*unit,panel.y+256*unit,175*unit,44*unit), "继续游戏", unit))
            {
                ResumeFromPause();
                return;
            }
            if (IntroButton(new Rect(panel.xMax-209*unit,panel.y+256*unit,175*unit,44*unit), "返回主菜单", unit))
            {
                RestorePauseTimeScale();
                SaveAudioSettings();
                gameState = EGameState.Load;
                skipIntroOnNextLoad = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(LessonScenes[0]);
                return;
            }
            IntroText(new Rect(panel.x,panel.y+318*unit,panel.width,30*unit), "Esc 继续",
                15*unit, IntroGold, TextAnchor.MiddleCenter);
        }

        private void DrawPauseVolume(Rect panel, float unit, float top, string label, string key, ref float volume)
        {
            float x = panel.x + 34*unit;
            float y = panel.y + top*unit;
            IntroText(new Rect(x,y,90*unit,28*unit), label, 18*unit, Color.white, TextAnchor.MiddleLeft);
            float next = GUI.HorizontalSlider(new Rect(x+92*unit,y+10*unit,205*unit,18*unit), volume, 0f, 1f);
            IntroText(new Rect(x+307*unit,y,55*unit,28*unit), Mathf.RoundToInt(next * 100f) + "%",
                16*unit, IntroGold, TextAnchor.MiddleRight);
            if (Mathf.Approximately(next, volume)) return;

            volume = next;
            PlayerPrefs.SetFloat(key, volume);
            audioSettingsDirty = true;
            ApplyAudioSettings();
        }

        private void OpenComic()
        {
            if (comicArt == null)
            {
                BeginArrival();
                return;
            }
            forestEntry = ForestEntry.Comic;
            comicPanel = 0;
            comicPageTime = 0;
        }

        private void AdvanceComic()
        {
            if (comicPageTime < .15f) return;
            comicPageTime = 0;
            if (comicPanel < 3) comicPanel++;
            else BeginArrival();
        }

        private void BeginArrival()
        {
            forestEntry = ForestEntry.Landing;
            entryTime = 0f;
            ForestMusic.Play(musicVolume);
            player.PoseForestArrival(heroMotion[JumpStart] ?? forestCharacterFrames[9], new Vector2(-1.8f,10f), Vector2.one);
        }

        private void AnimateArrival()
        {
            const float fallTime = .78f;
            Vector2 feet = Vector2.down * .03f;
            if (entryTime < fallTime)
            {
                float t = Mathf.Clamp01(entryTime / fallTime);
                Vector2 offset = new Vector2(-1.8f * (1f-t), Mathf.Lerp(10f,feet.y,t*t));
                int frame = 9 + Mathf.Min(4, Mathf.FloorToInt(t * 5f));
                player.PoseForestArrival(heroMotion[JumpStart + frame - 9] ?? forestCharacterFrames[frame], offset, new Vector2(.91f, 1.09f));
                return;
            }

            if (!arrivalImpact)
            {
                arrivalImpact = true;
                EffectControl.LandDust(level.StartPosition - Vector2.up * .8f, new Color(.65f,.72f,.32f));
            }
            if (entryTime < fallTime + .22f)
            {
                float recover = (entryTime - fallTime) / .22f;
                Vector2 scale = Vector2.Lerp(new Vector2(1.24f,.71f), Vector2.one, recover);
                player.PoseForestArrival(heroMotion[JumpLanding] ?? forestCharacterFrames[15], feet, scale);
                return;
            }

            player.PoseForestArrival(forestCharacterFrames[0], Vector2.zero, Vector2.one);
            forestEntry = ForestEntry.Thoughts;
            entryTime = 0;
        }

        private void AdvanceThought()
        {
            entryTime = 0;
            if (++thoughtLine < Thoughts.Length) return;
            forestEntry = ForestEntry.None;
            gameState = EGameState.Play;
            firstPlayFrame = Time.frameCount + 1;
            GameInput.Jump.ConsumeBuffer();
        }

        private bool DrawForestEntry()
        {
            if (forestEntry == ForestEntry.None) return false;
            if (forestEntry == ForestEntry.Landing)
            {
                float fade = Mathf.Clamp01(1f - entryTime / .34f);
                if (fade > 0f) IntroFill(new Rect(0,0,Screen.width,Screen.height), new Color(.035f,.067f,.076f,fade));
                return true;
            }
            PrepareIntroStyles();
            float width = Screen.width;
            float height = Screen.height;
            float unit = Mathf.Min(width / 1000f, height / 620f);
            GUI.depth = -10;

            if (forestEntry == ForestEntry.Treasure)
            {
                DrawTreasurePage(width, height, unit);
                return true;
            }
            if (forestEntry == ForestEntry.Title)
            {
                DrawExpeditionTitle(width, height, unit);
                return true;
            }

            if (forestEntry == ForestEntry.LevelSelect)
            {
                DrawLevelSelect(width, height);
                return true;
            }

            if (forestEntry == ForestEntry.Comic)
            {
                IntroFill(new Rect(0,0,width,height), IntroInk);
                float boardWidth = Mathf.Min(width * .92f, height * 1.14f);
                float boardHeight = boardWidth * .6667f;
                var board = new Rect((width-boardWidth)*.5f, (height-boardHeight)*.32f, boardWidth, boardHeight);
                float gutter = 7 * unit;
                float panelWidth = (board.width - gutter) * .5f;
                float panelHeight = (board.height - gutter) * .5f;
                for (int i = 0; i < ComicCells.Length; i++)
                {
                    var rect = new Rect(board.x+(i%2)*(panelWidth+gutter), board.y+(i/2)*(panelHeight+gutter), panelWidth, panelHeight);
                    IntroFill(new Rect(rect.x-1,rect.y-1,rect.width+2,rect.height+2),
                        i == comicPanel ? IntroGold : new Color(.26f,.37f,.35f));
                    IntroFill(rect, IntroInk);
                    if (i > comicPanel) continue;
                    Color saved = GUI.color;
                    if (i == comicPanel) GUI.color = new Color(1f,1f,1f,Mathf.Clamp01(comicPageTime * 4.5f));
                    GUI.DrawTextureWithTexCoords(rect, comicArt, ComicCells[i]);
                    GUI.color = saved;
                    if (i < comicPanel) IntroFill(rect,new Color(.02f,.05f,.06f,.29f));
                }

                IntroText(new Rect(board.x, board.yMax + 6*unit, board.width, 46*unit),
                    ComicCaption[comicPanel], 22*unit, Color.white, TextAnchor.MiddleLeft);
                if (IntroButton(new Rect(board.xMax - 165*unit, board.yMax + 59*unit,165*unit,38*unit),
                    comicPanel == 3 ? "进入森林" : "下一格  ›", unit)) AdvanceComic();
                return true;
            }

            float boxWidth = Mathf.Min(width*.9f, 890*unit);
            var dialogue = new Rect((width-boxWidth)*.5f,height-151*unit,boxWidth,125*unit);
            IntroFill(dialogue, new Color(.026f,.06f,.065f,.95f));
            IntroFill(new Rect(dialogue.x,dialogue.y,dialogue.width,2*unit),IntroGold);
            IntroText(new Rect(dialogue.x+18*unit,dialogue.y+9*unit,dialogue.width-36*unit,26*unit),
                "探险家 · 心想", 17*unit, IntroGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            IntroText(new Rect(dialogue.x+18*unit,dialogue.y+36*unit,dialogue.width-36*unit,50*unit),
                Thoughts[thoughtLine], 20*unit, Color.white, TextAnchor.MiddleLeft);
            if (IntroButton(new Rect(dialogue.xMax-155*unit,dialogue.yMax-32*unit,140*unit,25*unit),
                thoughtLine == Thoughts.Length-1 ? "开始探索  ›" : "继续  ›",unit)) AdvanceThought();
            return true;
        }

        private const int LevelCount = 10;

        private void DrawLevelSelect(float width, float height)
        {
            var screen = new Rect(0, 0, width, height);
            IntroFill(screen, IntroInk);
            if (expeditionCover == null) expeditionCover = Resources.Load<Texture2D>("ForestDemo/Expedition/ForestCover");
            if (expeditionCover != null) GUI.DrawTexture(screen, expeditionCover, ScaleMode.ScaleAndCrop);
            IntroFill(screen, new Color(.026f,.052f,.062f,.75f));

            int columns = width < height * .88f ? 2 : 5;
            int rows = (LevelCount + columns - 1) / columns;
            float designWidth = columns == 5 ? 920f : 440f;
            float unit = Mathf.Min(width * .9f / designWidth, height * .86f / (112 + rows * 103));
            float boardWidth = designWidth * unit;
            float left = (width - boardWidth) * .5f;
            float top = (height - (112 + rows * 103) * unit) * .5f;
            IntroFill(new Rect(left, top, 52 * unit, 2 * unit), IntroGold);
            IntroText(new Rect(left, top + 7 * unit, boardWidth, 48 * unit), "探险行程",
                38 * unit, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            var back = new Rect(left + boardWidth - 102 * unit, top + 15 * unit, 102 * unit, 33 * unit);
            if (IntroButton(back, "返回", unit))
            {
                forestEntry = ForestEntry.Title;
                return;
            }

            if (PlayerPrefs.GetInt(CompassCollectedKey, 0) == 1 &&
                IntroButton(new Rect(back.x - 139*unit, back.y, 128*unit, back.height), "查看藏品", unit))
            {
                forestEntry = ForestEntry.Treasure;
                entryTime = 0f;
                return;
            }
            float gap = 10 * unit;
            float cardWidth = (boardWidth - (columns - 1) * gap) / columns;
            for (int i = 0; i < LevelCount; i++)
            {
                var card = new Rect(left + i % columns * (cardWidth + gap),
                    top + 66 * unit + i / columns * 103 * unit, cardWidth, 93 * unit);
                if (i == 0)
                {
                    DrawForestLevelCard(card, unit);
                }
                else
                {
                    IntroFill(card, new Color(.19f,.27f,.29f));
                    IntroFill(new Rect(card.x+1, card.y+1, card.width-2, card.height-2), new Color(.075f,.121f,.133f));
                    IntroText(new Rect(card.x + 13*unit, card.y + 10*unit, card.width - 26*unit, 32*unit),
                        (i + 1).ToString("00"), 24*unit, new Color(.67f,.75f,.75f), TextAnchor.MiddleLeft, FontStyle.Bold);
                    DrawLevelLock(card.x + 15*unit, card.y + 59*unit, unit);
                    IntroText(new Rect(card.x + 37*unit, card.y + 52*unit, card.width - 45*unit, 29*unit),
                        "未解锁", 16*unit, new Color(.62f,.68f,.69f), TextAnchor.MiddleLeft);
                }
            }
            IntroText(new Rect(left, top + (72 + rows * 103) * unit, boardWidth, 26 * unit),
                "Enter / 空格进入第 1 关    Esc 返回", 15*unit, new Color(.72f,.79f,.76f), TextAnchor.MiddleLeft);
        }

        private void DrawForestLevelCard(Rect card, float unit)
        {
            bool hover = card.Contains(Event.current.mousePosition);
            IntroFill(card, hover ? Color.white : IntroGold);
            var art = new Rect(card.x + 2, card.y + 2, card.width - 4, card.height - 4);
            IntroFill(art, new Color(.19f,.29f,.22f));
            if (expeditionCover != null) GUI.DrawTexture(art, expeditionCover, ScaleMode.ScaleAndCrop);
            IntroFill(art, new Color(.037f,.061f,.052f,hover ? .28f : .53f));
            IntroText(new Rect(card.x + 13*unit, card.y + 10*unit, card.width - 26*unit, 32*unit),
                "01", 24*unit, IntroGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            IntroText(new Rect(card.x + 13*unit, card.y + 49*unit, card.width - 24*unit, 34*unit),
                "巨树森林  ›", 20*unit, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (ConfirmButton(card, GUIContent.none, GUIStyle.none)) OpenComic();
        }

        private static void DrawLevelLock(float x, float y, float unit)
        {
            var tint = new Color(.54f,.65f,.64f);
            IntroFill(new Rect(x+3*unit,y,8*unit,2*unit),tint);
            IntroFill(new Rect(x+2*unit,y+2*unit,2*unit,6*unit),tint);
            IntroFill(new Rect(x+10*unit,y+2*unit,2*unit,6*unit),tint);
            IntroFill(new Rect(x,y+7*unit,14*unit,9*unit),tint);
            IntroFill(new Rect(x+6*unit,y+10*unit,2*unit,3*unit),IntroInk);
        }

        private void PrepareIntroStyles()
        {
            if (introLabel != null) return;
            if (forestFont == null) forestFont = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 24);
            introLabel = new GUIStyle(GUI.skin.label) { font = forestFont, wordWrap = true };
            introButton = new GUIStyle(introLabel)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false
            };
            introButton.normal.textColor = IntroInk;
            introButton.hover.textColor = IntroInk;
            introButton.active.textColor = IntroInk;
        }

        private static void IntroFill(Rect rect, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color = saved;
        }

        private void IntroText(Rect rect, string value, float size, Color color, TextAnchor alignment,
            FontStyle fontStyle = FontStyle.Normal)
        {
            introLabel.fontSize = Mathf.Max(1,Mathf.RoundToInt(size));
            introLabel.fontStyle = fontStyle;
            introLabel.alignment = alignment;
            introLabel.normal.textColor = color;
            GUI.Label(rect, value, introLabel);
        }

        private bool IntroButton(Rect rect, string label, float scale)
        {
            IntroFill(rect,rect.Contains(Event.current.mousePosition) ? new Color(1f,.9f,.63f) : IntroGold);
            introButton.fontSize = Mathf.Max(1,Mathf.RoundToInt(18*scale));
            return ConfirmButton(rect, new GUIContent(label), introButton);
        }

        private bool ConfirmButton(Rect rect, GUIContent content, GUIStyle style)
        {
            if (!GUI.Button(rect, content, style)) return false;
            PlayUiConfirmSfx();
            return true;
        }
    }
}
