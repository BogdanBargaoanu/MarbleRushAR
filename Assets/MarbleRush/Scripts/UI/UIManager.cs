using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRush
{
    /// <summary>
    /// Builds and drives the whole screen-space UI (layout follows the Phase I sketch):
    /// A HUD, B contextual hint, E toolbar, G Play button, plus title, result and settings screens.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class UIManager : MonoBehaviour
    {
        public GameManager Game;

        static readonly Color Dark = new Color(0.08f, 0.1f, 0.14f, 0.78f);
        static readonly Color HintYellow = new Color(1f, 0.95f, 0.55f, 0.93f);
        static readonly Color Green = new Color(0.22f, 0.75f, 0.38f, 1f);
        static readonly Color Red = new Color(0.86f, 0.26f, 0.26f, 1f);
        static readonly Color Blue = new Color(0.24f, 0.48f, 0.9f, 1f);
        static readonly Color Orange = new Color(0.95f, 0.52f, 0.12f, 1f);
        static readonly Color Grey = new Color(0.32f, 0.35f, 0.4f, 1f);

        Canvas m_Canvas;
        CanvasScaler m_Scaler;
        RectTransform m_Root;
        Rect m_LastSafe;

        GameObject m_Hud;
        Text m_Score, m_Time, m_Pieces;
        GameObject m_Hint;
        Text m_HintText, m_LevelText;
        string m_HintValue;
        float m_HintPulse;
        GameObject m_Flash;
        Text m_FlashText;
        float m_FlashTimer;

        GameObject m_Toolbar;
        readonly Dictionary<PieceType, Button> m_Tools = new Dictionary<PieceType, Button>();
        readonly Dictionary<PieceType, Image> m_ToolBg = new Dictionary<PieceType, Image>();
        Button m_Play;
        Text m_PlayText;
        Image m_PlayImg;
        GameObject m_Selection, m_ObstacleEdit, m_ObstacleTools, m_Confirm;
        Text m_SelectionTitle;

        GameObject m_Title;
        Text m_ArStatus;
        readonly List<Image[]> m_TitleStars = new List<Image[]>();

        GameObject m_Result;
        Text m_ResultTitle, m_ResultReason, m_ResultScore, m_ResultDetails;
        Image[] m_ResultStars = new Image[3];
        Button m_ResultNext;

        GameObject m_Settings;
        Text m_SoundLbl, m_HapticsLbl, m_OcclusionLbl, m_FillLbl, m_FpsLbl;
        Text m_FpsText;
        bool m_ShowFps;
        float m_FpsAccum;
        int m_FpsFrames;

        class ToastItem { public Text Text; public Vector3 World; public float Age; public bool Active; }
        readonly List<ToastItem> m_Toasts = new List<ToastItem>();

        void Awake()
        {
            BuildCanvas();
            BuildHud();
            BuildBuildControls();
            BuildTitle();
            BuildResult();
            BuildSettings();
            BuildToasts();
            m_ShowFps = PlayerPrefs.GetInt("mr_fps", 0) == 1;
        }

        // ================================================================== construction

        void BuildCanvas()
        {
            var go = new GameObject("UI Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            m_Canvas = go.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = 10;
            m_Scaler = go.AddComponent<CanvasScaler>();
            m_Scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            m_Scaler.referenceResolution = new Vector2(1080, 1920);
            m_Scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            m_Root = UIFactory.Rect("SafeArea", go.transform).Anchor(0, 0, 1, 1);
        }

        void BuildHud()
        {
            var hud = UIFactory.Panel(m_Root, "HUD", Dark);
            hud.rectTransform.Anchor(0, 1, 1, 1, 24, -154, 24, 24);
            m_Hud = hud.gameObject;
            var row = UIFactory.Rect("Row", hud.transform).Anchor(0, 0, 1, 1, 24, 8, 12, 8);
            UIFactory.HRow(row, 10);
            m_Score = UIFactory.Label(row, "Score", "Score: 0", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            m_Time = UIFactory.Label(row, "Time", "Time: 00:00", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            m_Pieces = UIFactory.Label(row, "Pieces", "Pieces: 0/0", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var menu = UIFactory.Button(row, "Menu", "", Grey, OpenSettings);
            UIFactory.Layout(menu, -1, 110, 0);
            for (int i = 0; i < 3; i++)
            {
                var bar = UIFactory.Panel(menu.transform, "Bar", Color.white, false);
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, (i - 1) * 20), new Vector2(54, 9));
            }

            var hint = UIFactory.Panel(m_Root, "Hint", HintYellow, false);
            hint.rectTransform.Anchor(0, 1, 1, 1, 24, -350, 24, 170);
            m_Hint = hint.gameObject;
            m_LevelText = UIFactory.Label(hint.transform, "Level", "", 30, new Color(0.35f, 0.25f, 0f), TextAnchor.UpperLeft, FontStyle.Bold);
            m_LevelText.rectTransform.Anchor(0, 1, 1, 1, 28, -50, 28, 10);
            m_HintText = UIFactory.Label(hint.transform, "Text", "", 38, new Color(0.1f, 0.08f, 0.02f), TextAnchor.MiddleCenter);
            m_HintText.rectTransform.Anchor(0, 0, 1, 1, 28, 8, 28, 40);

            var flash = UIFactory.Panel(m_Root, "Flash", new Color(0.82f, 0.22f, 0.22f, 0.94f), false);
            flash.rectTransform.Place(new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 150));
            m_Flash = flash.gameObject;
            m_FlashText = UIFactory.Label(flash.transform, "Text", "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            m_FlashText.rectTransform.Anchor(0, 0, 1, 1, 24, 8, 24, 8);
            m_Flash.SetActive(false);

            m_FpsText = UIFactory.Label(m_Root, "FPS", "", 30, new Color(0.6f, 1f, 0.6f), TextAnchor.UpperLeft, FontStyle.Bold);
            m_FpsText.rectTransform.Anchor(0, 1, 0, 1, 30, -400, -400, 356);
            m_FpsText.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        void BuildBuildControls()
        {
            // Toolbar (E)
            var bar = UIFactory.Panel(m_Root, "Toolbar", Dark);
            bar.rectTransform.Anchor(0, 0, 1, 0, 24, 24, 24, -214);
            m_Toolbar = bar.gameObject;
            var row = UIFactory.Rect("Row", bar.transform).Anchor(0, 0, 1, 1, 14, 14, 14, 14);
            UIFactory.HRow(row, 14);
            foreach (PieceType t in System.Enum.GetValues(typeof(PieceType)))
            {
                var type = t;
                var b = UIFactory.Button(row, "Tool_" + t, Piece.DisplayName(t), new Color(0.2f, 0.23f, 0.3f, 1f), () => Game.Build.BeginPlace(type), 36);
                var lbl = UIFactory.LabelOf(b);
                lbl.rectTransform.Anchor(0, 0, 1, 0.55f, 4, 4, 4, 0);
                var icon = UIFactory.Panel(b.transform, "Icon", ToolColor(t), false);
                icon.rectTransform.Place(new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), Vector2.zero, ToolIconSize(t));
                m_Tools[t] = b;
                m_ToolBg[t] = b.GetComponent<Image>();
            }

            // Play button (G)
            m_Play = UIFactory.Button(m_Root, "Play", "PLAY", Green, OnPlayPressed, 46);
            m_PlayImg = m_Play.GetComponent<Image>();
            m_PlayImg.sprite = GameAssets.I.CircleSprite;
            m_PlayImg.type = Image.Type.Simple;
            m_Play.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 240), new Vector2(220, 220));
            m_PlayText = UIFactory.LabelOf(m_Play);
            m_Play.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);

            // Selection actions
            var sel = UIFactory.Panel(m_Root, "Selection", Dark);
            sel.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 240), new Vector2(760, 150));
            m_Selection = sel.gameObject;
            m_SelectionTitle = UIFactory.Label(sel.transform, "Title", "Selected", 28, new Color(0.8f, 0.9f, 1f), TextAnchor.UpperLeft, FontStyle.Bold);
            m_SelectionTitle.rectTransform.Anchor(0, 1, 1, 1, 20, -40, 20, 6);
            var srow = UIFactory.Rect("Row", sel.transform).Anchor(0, 0, 1, 1, 12, 12, 12, 44);
            UIFactory.HRow(srow, 12);
            UIFactory.Button(srow, "RotL", "-15°", Blue, () => Game.Build.RotateSelected(-GameConfig.RotateStep), 36);
            UIFactory.Button(srow, "RotR", "+15°", Blue, () => Game.Build.RotateSelected(GameConfig.RotateStep), 36);
            UIFactory.Button(srow, "Delete", "Delete", Red, () => Game.Build.DeleteSelected(), 36);

            var oe = UIFactory.Panel(m_Root, "ObstacleEdit", Dark);
            oe.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 404), new Vector2(760, 110));
            m_ObstacleEdit = oe.gameObject;
            var oerow = UIFactory.Rect("Row", oe.transform).Anchor(0, 0, 1, 1, 12, 12, 12, 12);
            UIFactory.HRow(oerow, 10);
            UIFactory.Button(oerow, "Taller", "Taller", Orange, () => Game.Build.ResizeSelected(new Vector3(0, 0.01f, 0)), 32);
            UIFactory.Button(oerow, "Shorter", "Shorter", Orange, () => Game.Build.ResizeSelected(new Vector3(0, -0.01f, 0)), 32);
            UIFactory.Button(oerow, "Bigger", "Wider", Orange, () => Game.Build.ResizeSelected(new Vector3(0.01f, 0, 0.01f)), 32);
            UIFactory.Button(oerow, "Smaller", "Narrower", Orange, () => Game.Build.ResizeSelected(new Vector3(-0.01f, 0, -0.01f)), 32);

            // Real-object tools (Scenario 3)
            var ot = UIFactory.Rect("ObstacleTools", m_Root).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 528), new Vector2(760, 120));
            m_ObstacleTools = ot.gameObject;
            UIFactory.HRow(ot, 14);
            UIFactory.Button(ot, "Scan", "Scan Object", Orange, () => Game.ScanObstacle(), 38);
            UIFactory.Button(ot, "AddBox", "Add Box", new Color(0.75f, 0.45f, 0.15f, 1f), () => Game.Build.BeginAddBox(), 38);

            // Placement confirmation
            m_Confirm = UIFactory.Button(m_Root, "Confirm", "Start Building", Green, () => Game.ConfirmPlacement(), 50).gameObject;
            ((RectTransform)m_Confirm.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(760, 170));
        }

        static Color ToolColor(PieceType t)
        {
            switch (t)
            {
                case PieceType.Ramp: return GameConfig.TrackColor;
                case PieceType.Bridge: return GameConfig.RailColor;
                case PieceType.Bumper: return GameConfig.BumperColor;
                default: return GameConfig.BoosterColor;
            }
        }

        static Vector2 ToolIconSize(PieceType t)
        {
            switch (t)
            {
                case PieceType.Ramp: return new Vector2(110, 26);
                case PieceType.Bridge: return new Vector2(120, 16);
                case PieceType.Bumper: return new Vector2(56, 56);
                default: return new Vector2(90, 36);
            }
        }

        void BuildTitle()
        {
            var bg = UIFactory.Panel(m_Root.parent, "Title", new Color(0.03f, 0.05f, 0.1f, 0.62f), true);
            bg.sprite = null;
            bg.type = Image.Type.Simple;
            bg.rectTransform.Anchor(0, 0, 1, 1);
            m_Title = bg.gameObject;
            var col = UIFactory.Rect("Column", bg.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1500));
            UIFactory.VCol(col, 26);
            UIFactory.Layout(UIFactory.Label(col, "Title", "Marble Rush AR", 104, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold), 150);
            UIFactory.Layout(UIFactory.Label(col, "Subtitle", "Build a marble run on your real table.\nReal objects become part of the level.", 40,
                new Color(0.8f, 0.88f, 1f), TextAnchor.MiddleCenter), 130);
            UIFactory.Layout(UIFactory.Rect("Spacer", col).gameObject.AddComponent<LayoutElement>(), 20);
            for (int i = 0; i < LevelData.Levels.Count; i++)
            {
                int idx = i;
                var lv = LevelData.Levels[i];
                var b = UIFactory.Button(col, "Level" + i, lv.Name, Blue, () => Game.StartLevel(idx), 46);
                UIFactory.Layout(b, 150);
                var lbl = UIFactory.LabelOf(b);
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.Anchor(0, 0, 1, 1, 40, 0, 260, 0);
                var stars = new Image[3];
                for (int s = 0; s < 3; s++)
                {
                    var st = UIFactory.Panel(b.transform, "Star", Color.white, false, GameAssets.I.StarSprite);
                    st.type = Image.Type.Simple;
                    st.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30 - (2 - s) * 70, 0), new Vector2(62, 62));
                    stars[s] = st;
                }
                m_TitleStars.Add(stars);
            }
            UIFactory.Layout(UIFactory.Button(col, "Settings", "Settings", Grey, OpenSettings, 40), 110);
            m_ArStatus = UIFactory.Label(col, "ARStatus", "", 30, new Color(0.7f, 0.8f, 0.9f), TextAnchor.MiddleCenter);
            UIFactory.Layout(m_ArStatus, 90);
            UIFactory.Layout(UIFactory.Label(col, "Footer", "VR Project - Phase II prototype\nBârgăoanu Bogdan Alexandru, IVA 1", 30,
                new Color(0.65f, 0.7f, 0.8f), TextAnchor.MiddleCenter), 100);
        }

        void BuildResult()
        {
            var bg = UIFactory.Panel(m_Root.parent, "Result", new Color(0f, 0f, 0f, 0.45f), true);
            bg.sprite = null;
            bg.type = Image.Type.Simple;
            bg.rectTransform.Anchor(0, 0, 1, 1);
            m_Result = bg.gameObject;
            var card = UIFactory.Panel(bg.transform, "Card", new Color(0.09f, 0.12f, 0.18f, 0.96f));
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 1180));
            var col = UIFactory.Rect("Column", card.transform).Anchor(0, 0, 1, 1, 40, 40, 40, 40);
            UIFactory.VCol(col, 18);
            m_ResultTitle = UIFactory.Label(col, "Title", "Level Complete!", 80, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Layout(m_ResultTitle, 120);
            m_ResultReason = UIFactory.Label(col, "Reason", "", 40, new Color(0.8f, 0.88f, 1f), TextAnchor.MiddleCenter);
            UIFactory.Layout(m_ResultReason, 70);
            var starRow = UIFactory.Rect("Stars", col);
            UIFactory.Layout(starRow.gameObject.AddComponent<LayoutElement>(), 210);
            for (int i = 0; i < 3; i++)
            {
                var st = UIFactory.Panel(starRow, "Star" + i, Color.white, false, GameAssets.I.StarSprite);
                st.type = Image.Type.Simple;
                float size = i == 1 ? 200 : 165;
                st.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 215, i == 1 ? 12 : -10), new Vector2(size, size));
                m_ResultStars[i] = st;
            }
            m_ResultScore = UIFactory.Label(col, "Score", "", 70, GameConfig.CoinColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Layout(m_ResultScore, 100);
            m_ResultDetails = UIFactory.Label(col, "Details", "", 38, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Layout(m_ResultDetails, 250);
            var row = UIFactory.Rect("Buttons", col);
            UIFactory.Layout(row.gameObject.AddComponent<LayoutElement>(), 140);
            UIFactory.HRow(row, 20);
            UIFactory.Button(row, "Retry", "Retry", Blue, () => Game.Retry(), 46);
            m_ResultNext = UIFactory.Button(row, "Next", "Next Level", Green, () => Game.NextLevel(), 46);
            UIFactory.Layout(UIFactory.Button(col, "Menu", "Main Menu", Grey, () => Game.EnterTitle(), 40), 110);
            m_Result.SetActive(false);
        }

        void BuildSettings()
        {
            var bg = UIFactory.Panel(m_Root.parent, "Settings", new Color(0f, 0f, 0f, 0.55f), true);
            bg.sprite = null;
            bg.type = Image.Type.Simple;
            bg.rectTransform.Anchor(0, 0, 1, 1);
            m_Settings = bg.gameObject;
            var card = UIFactory.Panel(bg.transform, "Card", new Color(0.09f, 0.12f, 0.18f, 0.97f));
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1420));
            var col = UIFactory.Rect("Column", card.transform).Anchor(0, 0, 1, 1, 40, 40, 40, 40);
            UIFactory.VCol(col, 18);
            UIFactory.Layout(UIFactory.Label(col, "Title", "Settings", 70, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold), 110);
            m_SoundLbl = UIFactory.LabelOf(Toggle(col, "Sound", () => { AudioManager.I.Enabled = !AudioManager.I.Enabled; })); 
            m_HapticsLbl = UIFactory.LabelOf(Toggle(col, "Haptics", () => { Haptics.Enabled = !Haptics.Enabled; Haptics.Medium(); }));
            m_OcclusionLbl = UIFactory.LabelOf(Toggle(col, "Occlusion", () =>
            {
                bool on = PlayerPrefs.GetInt("mr_occlusion", 1) == 0;
                PlayerPrefs.SetInt("mr_occlusion", on ? 1 : 0);
                Game.AR.SetOcclusion(on);
            }));
            m_FillLbl = UIFactory.LabelOf(Toggle(col, "Fill", () =>
            {
                RealObstacle.ShowFill = !RealObstacle.ShowFill;
                PlayerPrefs.SetInt("mr_fill", RealObstacle.ShowFill ? 1 : 0);
            }));
            m_FpsLbl = UIFactory.LabelOf(Toggle(col, "FPS", () =>
            {
                m_ShowFps = !m_ShowFps;
                PlayerPrefs.SetInt("mr_fps", m_ShowFps ? 1 : 0);
            }));
            UIFactory.Layout(UIFactory.Rect("Spacer", col).gameObject.AddComponent<LayoutElement>(), 10);
            UIFactory.Layout(UIFactory.Button(col, "Reanchor", "Re-anchor Playfield", Orange, () => { CloseSettings(); Game.ReAnchor(); }, 40), 110);
            UIFactory.Layout(UIFactory.Button(col, "Restart", "Restart Level", Blue, () => { CloseSettings(); Game.RestartLevel(); }, 40), 110);
            UIFactory.Layout(UIFactory.Button(col, "MainMenu", "Main Menu", Grey, () => { CloseSettings(); Game.EnterTitle(); }, 40), 110);
            UIFactory.Layout(UIFactory.Button(col, "Close", "Close", Green, CloseSettings, 44), 120);
            m_Settings.SetActive(false);
        }

        Button Toggle(Transform parent, string name, System.Action onClick)
        {
            var b = UIFactory.Button(parent, name, name, new Color(0.2f, 0.24f, 0.32f, 1f), () => { onClick(); RefreshSettings(); AudioManager.Play(Sfx.Click); }, 40);
            UIFactory.Layout(b, 110);
            return b;
        }

        void BuildToasts()
        {
            for (int i = 0; i < 8; i++)
            {
                var t = UIFactory.Label(m_Root, "Toast", "", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 80));
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.8f);
                o.effectDistance = new Vector2(3, -3);
                t.gameObject.SetActive(false);
                m_Toasts.Add(new ToastItem { Text = t });
            }
        }

        // ================================================================== state presentation

        public void ShowTitle(bool show)
        {
            m_Title.SetActive(show);
            if (!show) return;
            for (int i = 0; i < m_TitleStars.Count; i++)
            {
                int best = PlayerPrefs.GetInt("mr_stars_" + i, 0);
                for (int s = 0; s < 3; s++)
                    m_TitleStars[i][s].color = s < best ? GameConfig.CoinColor : new Color(1f, 1f, 1f, 0.22f);
            }
        }

        public void ApplyState(GameManager g)
        {
            var s = g.State;
            bool building = s == GameState.Building;
            m_Hud.SetActive(s == GameState.Building || s == GameState.Playing || s == GameState.Result);
            m_Hint.SetActive(s != GameState.Title && s != GameState.Result);
            m_Toolbar.SetActive(building);
            m_Play.gameObject.SetActive(building || s == GameState.Playing);
            m_PlayText.text = s == GameState.Playing ? "STOP" : "PLAY";
            m_PlayImg.color = s == GameState.Playing ? Red : Green;
            m_Confirm.SetActive(s == GameState.Placing);
            m_ObstacleTools.SetActive(building && g.Level != null && g.Level.ObstacleTools);
            if (s != GameState.Result) m_Result.SetActive(false);
            m_LevelText.text = g.Level != null ? "LEVEL " + g.Level.Name.ToUpperInvariant() : "";
            RefreshBuild(g);
        }

        public void RefreshBuild(GameManager g)
        {
            if (g.Level == null) return;
            bool building = g.State == GameState.Building;
            int left = g.Build.PiecesLeft;
            foreach (var kv in m_Tools)
            {
                bool allowed = System.Array.IndexOf(g.Level.Allowed, kv.Key) >= 0;
                kv.Value.interactable = allowed && (left > 0 || g.Build.PendingType == kv.Key);
                bool pending = g.Build.PendingType == kv.Key;
                m_ToolBg[kv.Key].color = pending ? new Color(0.25f, 0.6f, 0.35f, 1f) : new Color(0.2f, 0.23f, 0.3f, 1f);
                UIFactory.LabelOf(kv.Value).text = pending ? "Cancel" : Piece.DisplayName(kv.Key);
            }
            var sel = g.Build.Selected;
            m_Selection.SetActive(building && sel != null);
            m_ObstacleEdit.SetActive(building && sel is RealObstacle);
            if (sel != null)
                m_SelectionTitle.text = sel is RealObstacle ro ? (ro.FromDepth ? "Real object (from depth)" : "Real object (proxy box)") : "Selected: " + sel.name;
        }

        public void SetHint(string hint)
        {
            if (hint == m_HintValue) return;
            m_HintValue = hint;
            m_HintText.text = hint;
            m_HintPulse = 1f;
        }

        public void Flash(string msg)
        {
            m_FlashText.text = msg;
            m_Flash.SetActive(true);
            m_FlashTimer = 2.8f;
        }

        public void Toast(string text, Vector3 world)
        {
            ToastItem item = null;
            foreach (var t in m_Toasts) if (!t.Active) { item = t; break; }
            if (item == null) item = m_Toasts[0];
            item.Active = true;
            item.Age = 0f;
            item.World = world;
            item.Text.text = text;
            item.Text.gameObject.SetActive(true);
        }

        public void ShowResult(RunResult r)
        {
            m_Result.SetActive(true);
            m_ResultTitle.text = r.Success ? (r.Stars == 3 ? "Perfect!" : "Level Complete!") : "Try Again";
            m_ResultTitle.color = r.Success ? Color.white : new Color(1f, 0.6f, 0.55f);
            m_ResultReason.text = r.Reason;
            m_ResultScore.text = r.Success ? "Score " + r.Score : "";
            m_ResultDetails.text =
                (r.Success ? "Goal reached" : "Goal not reached") + "\n" +
                "Coins " + r.Coins + "/" + r.CoinsTotal + (r.Coins >= r.CoinsTotal ? "  (star)" : "") + "\n" +
                "Pieces used " + r.PiecesUsed + " (par " + r.ParPieces + ")" + (r.PiecesUsed <= r.ParPieces && r.Success ? "  (star)" : "") + "\n" +
                "Real-object hits " + r.RealHits + "    Time " + r.Time.ToString("0.0") + " s";
            m_ResultNext.gameObject.SetActive(r.Success);
            UIFactory.LabelOf(m_ResultNext).text = r.HasNext ? "Next Level" : "Finish";
            for (int i = 0; i < 3; i++)
            {
                var st = m_ResultStars[i];
                st.color = new Color(1f, 1f, 1f, 0.18f);
                st.rectTransform.localScale = Vector3.one;
                if (i < r.Stars)
                {
                    int idx = i;
                    Tween.Delay(0.35f + i * 0.35f, () =>
                    {
                        if (!m_Result.activeSelf) return;
                        st.color = GameConfig.CoinColor;
                        AudioManager.Play(Sfx.Star, 0.9f, 1f + idx * 0.18f);
                        Haptics.Light();
                        var tr = st.rectTransform;
                        Tween.Run(0.35f, p => tr.localScale = Vector3.one * Tween.EaseOutBack(p));
                    });
                }
            }
        }

        public void HideResult() => m_Result.SetActive(false);

        void OpenSettings()
        {
            RefreshSettings();
            m_Settings.SetActive(true);
            AudioManager.Play(Sfx.Click);
        }

        void CloseSettings()
        {
            m_Settings.SetActive(false);
        }

        void RefreshSettings()
        {
            m_SoundLbl.text = "Sound: " + OnOff(AudioManager.I != null && AudioManager.I.Enabled);
            m_HapticsLbl.text = "Haptics: " + OnOff(Haptics.Enabled);
            m_OcclusionLbl.text = "Depth occlusion: " + OnOff(PlayerPrefs.GetInt("mr_occlusion", 1) == 1);
            m_FillLbl.text = "Show real-object fill: " + OnOff(RealObstacle.ShowFill);
            m_FpsLbl.text = "FPS counter: " + OnOff(m_ShowFps);
        }

        static string OnOff(bool b) => b ? "ON" : "OFF";

        // ================================================================== per frame

        public void UpdateHud(GameManager g)
        {
            ApplySafeArea();
            m_Scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;

            if (m_Hud.activeSelf)
            {
                m_Score.text = "Score: " + g.Score;
                int secs = Mathf.FloorToInt(g.RunTime);
                m_Time.text = string.Format("Time: {0:00}:{1:00}", secs / 60, secs % 60);
                if (g.Level != null) m_Pieces.text = "Pieces: " + g.Build.PiecesUsed + "/" + g.Level.PieceBudget;
            }

            if (m_HintPulse > 0f)
            {
                m_HintPulse = Mathf.Max(0f, m_HintPulse - Time.deltaTime * 3f);
                m_Hint.transform.localScale = Vector3.one * (1f + Mathf.Sin(m_HintPulse * Mathf.PI) * 0.04f);
            }

            if (m_FlashTimer > 0f)
            {
                m_FlashTimer -= Time.deltaTime;
                if (m_FlashTimer <= 0f) m_Flash.SetActive(false);
            }

            if (m_Title.activeSelf) m_ArStatus.text = g.AR.Status + (g.AR.Fallback ? "" : (g.AR.HasHorizontalPlane ? "  |  table detected" : ""));

            UpdateToasts(g);
            UpdateFps();
        }

        void UpdateToasts(GameManager g)
        {
            var cam = g.AR.Cam;
            var canvasRect = (RectTransform)m_Root;
            foreach (var t in m_Toasts)
            {
                if (!t.Active) continue;
                t.Age += Time.deltaTime;
                if (t.Age > 1.2f || cam == null)
                {
                    t.Active = false;
                    t.Text.gameObject.SetActive(false);
                    continue;
                }
                var sp = cam.WorldToScreenPoint(t.World);
                if (sp.z < 0f) { t.Text.gameObject.SetActive(false); continue; }
                t.Text.gameObject.SetActive(true);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var local);
                t.Text.rectTransform.anchoredPosition = local + Vector2.up * (60f + t.Age * 140f);
                var c = t.Text.color;
                c.a = 1f - Mathf.Clamp01((t.Age - 0.7f) / 0.5f);
                t.Text.color = c;
                t.Text.rectTransform.localScale = Vector3.one * (t.Age < 0.15f ? Tween.EaseOutBack(t.Age / 0.15f) : 1f);
            }
        }

        void UpdateFps()
        {
            m_FpsText.gameObject.SetActive(m_ShowFps);
            if (!m_ShowFps) return;
            m_FpsAccum += Time.unscaledDeltaTime;
            m_FpsFrames++;
            if (m_FpsAccum >= 0.5f)
            {
                m_FpsText.text = Mathf.RoundToInt(m_FpsFrames / m_FpsAccum) + " FPS";
                m_FpsAccum = 0f;
                m_FpsFrames = 0;
            }
        }

        void ApplySafeArea()
        {
            var safe = Screen.safeArea;
            if (safe == m_LastSafe || Screen.width == 0 || Screen.height == 0) return;
            m_LastSafe = safe;
            var min = safe.position;
            var max = safe.position + safe.size;
            m_Root.anchorMin = new Vector2(min.x / Screen.width, min.y / Screen.height);
            m_Root.anchorMax = new Vector2(max.x / Screen.width, max.y / Screen.height);
            m_Root.offsetMin = m_Root.offsetMax = Vector2.zero;
        }

        void OnPlayPressed()
        {
            if (Game.State == GameState.Playing) Game.StopRun();
            else Game.Play();
        }
    }
}
