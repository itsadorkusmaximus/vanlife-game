using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Player options, changed in the Settings menu and stored with PlayerPrefs.</summary>
    public static class GameSettings
    {
        public const float DefaultSensitivity = 2.15f, DefaultFov = 68f, DefaultVolume = 0.8f;
        public static float MouseSensitivity = DefaultSensitivity;
        public static float FieldOfView = DefaultFov;
        public static float Volume = DefaultVolume;
        public static bool InvertY;

        public static void Load()
        {
            MouseSensitivity = PlayerPrefs.GetFloat("vh_sensitivity", DefaultSensitivity);
            FieldOfView = PlayerPrefs.GetFloat("vh_fov", DefaultFov);
            Volume = PlayerPrefs.GetFloat("vh_volume", DefaultVolume);
            InvertY = PlayerPrefs.GetInt("vh_inverty", 0) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("vh_sensitivity", MouseSensitivity);
            PlayerPrefs.SetFloat("vh_fov", FieldOfView);
            PlayerPrefs.SetFloat("vh_volume", Volume);
            PlayerPrefs.SetInt("vh_inverty", InvertY ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ResetToDefaults()
        {
            MouseSensitivity = DefaultSensitivity; FieldOfView = DefaultFov; Volume = DefaultVolume; InvertY = false;
        }
    }

    /// <summary>All game UI: start screen, HUD, build catalog, backpack + crafting, storage, pause menu and settings.</summary>
    public class GameUI : MonoBehaviour
    {
        GameManager game = null!;
        readonly List<Note> notes = new List<Note>();
        struct Note { public string text; public float until; }

        bool buildCatalogOpen, invOpen, paused;
        PlaceCategory catalogCategory = PlaceCategory.Structure;
        PlacedObject? activeStorage;
        VehicleHome? restoreVehicle;
        NpcController? activeNpc;
        // Menu pages: 0 = main buttons, 1 = settings, 2 = controls.
        int titlePage, pausePage;
        string savedNote = ""; float savedNoteUntil;

        public bool PauseMenuOpen => paused && game != null && game.Started;
        public bool ModalOpen => !game.Started || buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null || paused;
        public bool AnyModalOpen => buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null;
        bool LocalModalOpen => buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null;
        public bool RestorePanelOpen => restoreVehicle != null;
        public bool NpcPanelOpen => activeNpc != null;

        // virtual canvas is 1920 x 1080, scaled to screen height
        float vw = 1920f; const float VH = 1080f;

        static readonly Color Text = new Color(0.93f, 0.95f, 0.94f);
        static readonly Color Muted = new Color(0.65f, 0.71f, 0.74f);
        static readonly Color Accent = new Color(0.98f, 0.7f, 0.34f);
        static readonly Color Good = new Color(0.46f, 0.9f, 0.55f);
        static readonly Color Bad = new Color(1f, 0.42f, 0.36f);

        GUIStyle panel = null!, panelSoft = null!, button = null!, buttonCenter = null!, buttonAccent = null!, tab = null!, tabActive = null!, itemBtn = null!, recipeBtn = null!;
        GUIStyle label = null!, small = null!, tiny = null!, h1 = null!, h1Build = null!, h2 = null!, h3 = null!, center = null!, title = null!, subtitle = null!, big = null!, hotbarName = null!, hotKey = null!, overlay = null!;
        Texture2D whiteTex = null!;
        bool stylesReady;

        public void Initialize(GameManager gm)
        {
            game = gm;
            buildCatalogOpen = false; invOpen = false; paused = false; activeStorage = null;
            whiteTex = MakeSolid(Color.white);
        }

        public void AddNote(string message, float seconds = 4.2f)
        {
            if (string.IsNullOrEmpty(message)) return;
            notes.Add(new Note { text = message, until = Time.unscaledTime + Mathf.Max(1.5f, seconds) });
            if (notes.Count > 12) notes.RemoveAt(0);
        }

        public void OpenStorage(PlacedObject storage)
        {
            activeStorage = storage;
            buildCatalogOpen = false; invOpen = false; restoreVehicle = null; activeNpc = null;
        }

        /// <summary>Opens the restore-and-upgrade list of an abandoned camper or RV.</summary>
        public void OpenRestore(VehicleHome vehicle)
        {
            restoreVehicle = vehicle;
            buildCatalogOpen = false; invOpen = false; activeStorage = null; activeNpc = null;
        }

        /// <summary>Opens the talk window of a villager.</summary>
        public void OpenNpc(NpcController npc)
        {
            activeNpc = npc;
            buildCatalogOpen = false; invOpen = false; activeStorage = null; restoreVehicle = null;
        }

        public void OnGameStarted()
        {
            buildCatalogOpen = false; invOpen = false; paused = false; activeStorage = null; restoreVehicle = null; activeNpc = null;
            titlePage = 0; pausePage = 0; savedNote = "";
            UpdateCursor();
        }

        public void CloseAllModals()
        {
            buildCatalogOpen = false; invOpen = false; paused = false; activeStorage = null; restoreVehicle = null; activeNpc = null;
            UpdateCursor();
        }

        public void CloseAnyOpenPanel()
        {
            buildCatalogOpen = false; invOpen = false; activeStorage = null; restoreVehicle = null; activeNpc = null;
        }

        public void QuitToTitle()
        {
            if (game.Build != null && game.Build.IsBusy) game.Build.CancelPlacement(true);
            buildCatalogOpen = false; invOpen = false; activeStorage = null; restoreVehicle = null; activeNpc = null; paused = false;
            titlePage = 0; pausePage = 0;
            game.Started = false;
            UpdateCursor();
        }

        /// <summary>Page buttons call this. page: 0 = main, 1 = settings, 2 = controls.</summary>
        public void SetPage(bool titleMenu, int page)
        {
            if (titleMenu) titlePage = Mathf.Clamp(page, 0, 2); else pausePage = Mathf.Clamp(page, 0, 2);
        }

        public int CurrentPage(bool titleMenu) => titleMenu ? titlePage : pausePage;

        // ------------------------------------------------------------------------------------
        // Input and cursor
        // ------------------------------------------------------------------------------------
        void Update()
        {
            if (game == null) return;
            if (!game.Started) { UpdateCursor(); return; }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // Esc: leave placement, close a panel, step back a menu page, resume, or open the pause menu.
                if (game.Build != null && game.Build.IsBusy) { game.Build.CancelPlacement(true); }
                else if (LocalModalOpen) CloseAnyOpenPanel();
                else if (!game.Started) { if (titlePage != 0) titlePage = 0; }
                else if (paused) { if (pausePage != 0) pausePage = 0; else paused = false; }
                else paused = true;
                UpdateCursor(); return;
            }

            if (paused) { UpdateCursor(); return; }

            if (Input.GetKeyDown(KeyCode.B))
            {
                if (game.Build != null && game.Build.IsBusy) { game.Build.CancelPlacement(true); buildCatalogOpen = true; invOpen = false; activeStorage = null; restoreVehicle = null; activeNpc = null; }
                else if (buildCatalogOpen) buildCatalogOpen = false;
                else { buildCatalogOpen = true; invOpen = false; activeStorage = null; restoreVehicle = null; activeNpc = null; }
            }
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I))
            {
                if (game.Build != null && game.Build.IsBusy) game.Build.CancelPlacement(true);
                if (invOpen) invOpen = false;
                else { invOpen = true; buildCatalogOpen = false; activeStorage = null; restoreVehicle = null; activeNpc = null; }
            }
            UpdateCursor();
        }

        void LateUpdate() => UpdateCursor();

        void UpdateCursor()
        {
            if (game == null) return;
            bool lockCursor = game.Started && !LocalModalOpen && !paused && game.Player != null && !game.Player.IsDead;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        // ------------------------------------------------------------------------------------
        // Style helpers
        // ------------------------------------------------------------------------------------
        static Texture2D MakeSolid(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(new[] { c, c, c, c }); t.Apply();
            return t;
        }

        static Texture2D MakePanelTex(Color fill, Color line)
        {
            const int s = 16; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                bool border = x < 2 || y < 2 || x >= s - 2 || y >= s - 2;
                bool topLight = border && (x == 1 || y == 1) && x > 0 && y > 0 && x < s - 1 && y < s - 1;
                t.SetPixel(x, y, border ? line : fill);
            }
            t.Apply(); return t;
        }

        static GUIStyle MakeStyle(int fontSize, Color color, TextAnchor anchor, bool wrap = false, bool bold = false)
        {
            var s = new GUIStyle { fontSize = fontSize, alignment = anchor, wordWrap = wrap, richText = false, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, clipping = TextClipping.Clip };
            s.normal.textColor = color; s.hover.textColor = color; s.active.textColor = color; s.focused.textColor = color;
            s.padding = new RectOffset(0, 0, 0, 0); s.margin = new RectOffset(0, 0, 0, 0);
            return s;
        }

        static void StyleButton(GUIStyle s, int fontSize, TextAnchor anchor, Color fill, Color hover, Color active, Color textColor)
        {
            s.fontSize = fontSize; s.alignment = anchor; s.wordWrap = true; s.richText = true; s.fontStyle = FontStyle.Normal;
            s.border = new RectOffset(4, 4, 4, 4); s.padding = new RectOffset(14, 14, 8, 8); s.margin = new RectOffset(0, 0, 0, 0);
            s.normal.background = MakePanelTex(fill, new Color(1f, 1f, 1f, 0.16f)); s.normal.textColor = textColor;
            s.hover.background = MakePanelTex(hover, new Color(1f, 1f, 1f, 0.35f)); s.hover.textColor = Color.white;
            s.active.background = MakePanelTex(active, new Color(1f, 1f, 1f, 0.45f)); s.active.textColor = Color.white;
            s.focused.background = s.normal.background; s.focused.textColor = textColor;
        }

        void InitStyles()
        {
            if (stylesReady) return; stylesReady = true;

            whiteTex = MakeSolid(Color.white);
            panel = new GUIStyle { border = new RectOffset(5, 5, 5, 5), padding = new RectOffset(18, 18, 14, 14) };
            panel.normal.background = MakePanelTex(new Color(0.055f, 0.068f, 0.082f, 0.95f), new Color(0.95f, 0.72f, 0.38f, 0.5f));
            panelSoft = new GUIStyle(panel);
            panelSoft.normal.background = MakePanelTex(new Color(0.04f, 0.05f, 0.06f, 0.78f), new Color(1f, 1f, 1f, 0.12f));
            overlay = new GUIStyle();

            button = new GUIStyle(); StyleButton(button, 21, TextAnchor.MiddleLeft, new Color(0.12f, 0.15f, 0.18f, 0.96f), new Color(0.2f, 0.24f, 0.28f, 0.98f), new Color(0.3f, 0.25f, 0.16f, 1f), Text);
            buttonCenter = new GUIStyle(button); buttonCenter.alignment = TextAnchor.MiddleCenter;
            buttonAccent = new GUIStyle(button); StyleButton(buttonAccent, 22, TextAnchor.MiddleCenter, new Color(0.66f, 0.41f, 0.14f, 0.98f), new Color(0.82f, 0.52f, 0.2f, 1f), new Color(0.5f, 0.31f, 0.1f, 1f), Color.white);
            tab = new GUIStyle(); StyleButton(tab, 16, TextAnchor.MiddleCenter, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.18f, 0.22f, 0.26f, 1f), new Color(0.3f, 0.25f, 0.16f, 1f), Muted);
            tab.padding = new RectOffset(6, 6, 4, 4);
            tabActive = new GUIStyle(tab); StyleButton(tabActive, 16, TextAnchor.MiddleCenter, new Color(0.62f, 0.39f, 0.14f, 1f), new Color(0.72f, 0.46f, 0.18f, 1f), new Color(0.5f, 0.3f, 0.1f, 1f), Color.white);
            tabActive.padding = new RectOffset(6, 6, 4, 4);
            itemBtn = new GUIStyle(); StyleButton(itemBtn, 18, TextAnchor.MiddleLeft, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.17f, 0.21f, 0.25f, 1f), new Color(0.32f, 0.25f, 0.14f, 1f), Text);
            itemBtn.padding = new RectOffset(14, 12, 6, 6);
            recipeBtn = new GUIStyle(itemBtn); StyleButton(recipeBtn, 14, TextAnchor.MiddleLeft, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.17f, 0.21f, 0.25f, 1f), new Color(0.32f, 0.25f, 0.14f, 1f), Text);
            recipeBtn.padding = new RectOffset(10, 8, 4, 4);

            label = MakeStyle(20, Text, TextAnchor.MiddleLeft);
            small = MakeStyle(15, Muted, TextAnchor.UpperLeft, true);
            tiny = MakeStyle(13, Muted, TextAnchor.MiddleLeft, true);
            h1 = MakeStyle(44, Accent, TextAnchor.MiddleLeft, false, true);
            h1Build = MakeStyle(34, Accent, TextAnchor.MiddleLeft, false, true);
            h2 = MakeStyle(28, Text, TextAnchor.MiddleLeft, false, true);
            h3 = MakeStyle(21, Accent, TextAnchor.MiddleLeft, false, true);
            center = MakeStyle(20, Text, TextAnchor.MiddleCenter, true);
            title = MakeStyle(104, new Color(0.98f, 0.89f, 0.73f), TextAnchor.MiddleLeft, false, true);
            subtitle = MakeStyle(22, Accent, TextAnchor.MiddleLeft, false, true);
            big = MakeStyle(48, Text, TextAnchor.MiddleCenter, false, true);
            hotbarName = MakeStyle(15, Text, TextAnchor.MiddleCenter, false, true);
            hotKey = MakeStyle(15, Accent, TextAnchor.MiddleLeft, false, true);
        }

        // ------------------------------------------------------------------------------------
        // OnGUI
        // ------------------------------------------------------------------------------------
        void OnGUI()
        {
            if (game == null) return;
            InitStyles();
            float s = Screen.height / VH; vw = Screen.width / s;
            Matrix4x4 old = GUI.matrix; Color oldColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));

            if (!game.Started) { if (titlePage == 0) DrawStartMenu(); else DrawTitlePage(); GUI.matrix = old; GUI.color = oldColor; return; }

            DrawHud();

            if (paused) DrawPauseMenu();
            else if (buildCatalogOpen) DrawBuildCatalog();
            else if (invOpen) DrawInventory();
            else if (activeStorage != null) DrawStorage();
            else if (restoreVehicle != null) DrawRestorePanel();
            else if (activeNpc != null) DrawNpcPanel();

            GUI.matrix = old; GUI.color = oldColor;
        }

        void Fill(Rect r, Color c)
        {
            GUI.color = c; GUI.DrawTexture(r, whiteTex, ScaleMode.StretchToFill, true); GUI.color = Color.white;
        }

        void DrawStartMenu()
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.42f));
            DrawPanel(new Rect(0, 0, 840, VH), panel);
            GUI.Label(new Rect(74, 96, 760, 130), "VANLIFE", title);
            GUI.Label(new Rect(80, 222, 740, 36), "OPEN-WORLD SURVIVAL  ·  BUILDING  ·  WORKSTATIONS", subtitle);
            GUI.Label(new Rect(80, 286, 680, 90),
                "A quiet valley. A camper with an empty living space. Build a house or turn the camper and RV into a mobile home, scavenge the abandoned hamlet, and keep the lights on after dark.",
                small);

            float by = 420f;
            if (GameManager.HasSave)
            {
                if (GUI.Button(new Rect(80, by, 380, 62), "Continue Saved Game", buttonAccent)) game.StartFromMenu(true);
                by += 80f;
                if (GUI.Button(new Rect(80, by, 380, 54), "New Game", button)) game.StartFromMenu(false);
                by += 68f;
            }
            else
            {
                if (GUI.Button(new Rect(80, by, 380, 62), "Start New Game", buttonAccent)) game.StartFromMenu(false);
                by += 80f;
            }
            if (GUI.Button(new Rect(80, by, 186, 48), "Settings", button)) titlePage = 1;
            if (GUI.Button(new Rect(274, by, 186, 48), "Controls", button)) titlePage = 2;
            by += 58f;
            if (GUI.Button(new Rect(80, by, 380, 48), "Quit", button)) Application.Quit();
            by += 86f;

            string[] features =
            {
                "Explore: 240 m valley, lake, forest, dirt roads and an abandoned hamlet",
                "Build: foundations, walls, doors, windows, roofs and multi-story floors",
                "Furnish: real furniture, beds, stoves, storage, lighting and plants",
                "Workstations: PC towers, single / dual / triple monitors, laptops and more",
                "Vehicles: walk-in camper van and RV with compact furniture options",
                "Restore: rebuild abandoned vans and upgrade them",
                "Survive: hunger, thirst, warmth, stamina, weather, wildlife and crafting",
                "Save: json save with F5 / F9, or from the pause menu"
            };
            for (int i = 0; i < features.Length; i++)
                GUI.Label(new Rect(80, by + i * 28f, 700, 28), "›  " + features[i], MakeStyleCached(i));
            GUI.Label(new Rect(80, VH - 52, 700, 26), "Unity 6 · URP · CC0 Poly Haven models · Every asset and script is in this project", tiny);

            DrawPanel(new Rect(vw - 390, VH - 248, 356, 208), panelSoft);
            GUI.Label(new Rect(vw - 366, VH - 230, 310, 28), "FIELD CONTROLS", h3);
            GUI.Label(new Rect(vw - 366, VH - 194, 310, 140),
                "WASD move  ·  Mouse look\nShift sprint  ·  Space jump\nE interact  ·  F use item  ·  G move item\nL lock or unlock a door  ·  B build\nTab backpack and crafting  ·  Esc pause", small);
        }

        void DrawTitlePage()
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.5f));
            float w = 880f, h = VH - 220f, x = 40f, y = 110f;
            DrawPanel(new Rect(x, y, w, h), panel);
            if (titlePage == 1) DrawSettingsPanel(new Rect(x, y, w, h), true);
            else DrawControlsPanel(new Rect(x, y, w, h), true);
        }

        // ---- Shared settings and controls pages (used by the title screen and the pause menu) ----
        void DrawSettingsPanel(Rect r, bool titleMenu)
        {
            GUI.Label(new Rect(r.x + 30, r.y + 20, r.width - 200, 48), "SETTINGS", h1Build);
            if (GUI.Button(new Rect(r.x + r.width - 170, r.y + 26, 140, 38), "Back [Esc]", buttonCenter)) SetPage(titleMenu, 0);
            GUI.Label(new Rect(r.x + 32, r.y + 72, r.width - 64, 24), "Changes apply at once and are saved for the next start.", tiny);

            float lx = r.x + 36, lw = r.width - 72, y = r.y + 120;
            GUI.Label(new Rect(lx, y, lw, 28), $"Mouse sensitivity    {GameSettings.MouseSensitivity:0.00}", label);
            float s = GUI.HorizontalSlider(new Rect(lx, y + 32, lw, 22), GameSettings.MouseSensitivity, 0.8f, 4.5f);
            if (Mathf.Abs(s - GameSettings.MouseSensitivity) > 0.0001f) { GameSettings.MouseSensitivity = Mathf.Round(s * 20f) / 20f; GameSettings.Save(); }
            y += 86;
            GUI.Label(new Rect(lx, y, lw, 28), $"Field of view    {Mathf.RoundToInt(GameSettings.FieldOfView)}°", label);
            s = GUI.HorizontalSlider(new Rect(lx, y + 32, lw, 22), GameSettings.FieldOfView, 60f, 95f);
            if (Mathf.Abs(s - GameSettings.FieldOfView) > 0.0001f) { GameSettings.FieldOfView = Mathf.Round(s); GameSettings.Save(); }
            y += 86;
            GUI.Label(new Rect(lx, y, lw, 28), $"Master volume    {Mathf.RoundToInt(GameSettings.Volume * 100f)}%", label);
            s = GUI.HorizontalSlider(new Rect(lx, y + 32, lw, 22), GameSettings.Volume, 0f, 1f);
            if (Mathf.Abs(s - GameSettings.Volume) > 0.0001f) { GameSettings.Volume = Mathf.Round(s * 20f) / 20f; AudioListener.volume = GameSettings.Volume; GameSettings.Save(); }
            y += 90;
            if (GUI.Button(new Rect(lx, y, lw, 46), "Invert mouse Y:  " + (GameSettings.InvertY ? "ON" : "OFF"), button)) { GameSettings.InvertY = !GameSettings.InvertY; GameSettings.Save(); }
            y += 58;
            if (GUI.Button(new Rect(lx, y, 260, 44), "Reset to defaults", button))
            {
                GameSettings.ResetToDefaults(); AudioListener.volume = GameSettings.Volume; GameSettings.Save();
            }
        }

        void DrawControlsPanel(Rect r, bool titleMenu)
        {
            GUI.Label(new Rect(r.x + 30, r.y + 20, r.width - 200, 48), "CONTROLS", h1Build);
            if (GUI.Button(new Rect(r.x + r.width - 170, r.y + 26, 140, 38), "Back [Esc]", buttonCenter)) SetPage(titleMenu, 0);
            string[,] left =
            {
                { "W A S D", "Walk" }, { "Mouse", "Look around" }, { "Left Shift", "Sprint (uses stamina)" }, { "Space", "Jump. At a wall, vehicle or roof edge: climb up" },
                { "E", "Interact, doors, vehicles, restore a vehicle, talk to villagers" }, { "F", "Use the selected item (eat, drink, bandage)" },
                { "G", "Move or rotate the furniture you aim at" }, { "X", "Remove the piece or item you aim at (50% refund)" }, { "L", "Lock or unlock a door you aim at" },
                { "Left mouse", "Swing the axe, or place the ghost while building" }, { "1 - 6", "Select a hotbar slot" },
            };
            string[,] right =
            {
                { "B", "Build catalog (open or close)" }, { "Tab or I", "Backpack and crafting" }, { "R / Wheel", "Rotate the ghost (Shift = 15° steps)" },
                { "Left / Right", "Rotate the ghost" }, { "X", "Remove the aimed piece or item (also while placing)" }, { "Esc / RMB", "Cancel placement or close a panel" },
                { "U", "Open the restore and upgrade list of the camper or RV you aim at" },
                { "F5 / F9", "Quick save / quick load" }, { "Esc", "Pause menu" }, { "W S / A D", "While driving: drive or reverse / steer" },
                { "Space", "While driving: brake" },
            };
            float colW = (r.width - 96f) * 0.5f, y0 = r.y + 100f;
            for (int i = 0; i < left.GetLength(0); i++) DrawControlRow(r.x + 34, y0 + i * 46f, colW, left[i, 0], left[i, 1]);
            for (int i = 0; i < right.GetLength(0); i++) DrawControlRow(r.x + 62 + colW, y0 + i * 46f, colW, right[i, 0], right[i, 1]);
        }

        void DrawControlRow(float x, float y, float w, string key, string what)
        {
            Fill(new Rect(x, y, 136, 38), new Color(1f, 1f, 1f, 0.08f));
            GUI.Label(new Rect(x + 4, y, 128, 38), key, MakeStyle(16, Accent, TextAnchor.MiddleCenter, false, true));
            GUI.Label(new Rect(x + 146, y, w - 146, 44), what, MakeStyle(16, Text, TextAnchor.MiddleLeft, true));
        }

        bool Hover(Rect r)
            => r.Contains(GUIUtility.ScreenToGUIPoint(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)));

        GUIStyle[]? featureStyles;
        GUIStyle MakeStyleCached(int i)
        {
            if (featureStyles == null)
            {
                featureStyles = new GUIStyle[7];
                for (int k = 0; k < 7; k++) featureStyles[k] = MakeStyle(17, new Color(0.82f, 0.86f, 0.86f), TextAnchor.MiddleLeft);
            }
            return featureStyles[Mathf.Clamp(i, 0, 6)];
        }

        void DrawPanel(Rect r, GUIStyle style) => GUI.Box(r, GUIContent.none, style);

        // ------------------------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------------------------
        void DrawHud()
        {
            var p = game.Player; if (p == null) return;

            if (p.DamageFlash > 0.01f) Fill(new Rect(0, 0, vw, VH), new Color(0.75f, 0.05f, 0.03f, 0.26f * p.DamageFlash));

            // top-left time / weather panel
            DrawPanel(new Rect(24, 22, 340, 88), panelSoft);
            GUI.Label(new Rect(42, 32, 304, 34), $"DAY {game.Day}   ·   {game.FormatTime()}", h2);
            string cond = game.WeatherName();
            string note = game.IsNight ? "Night — cold and dangerous" : game.IsNearFire(p.transform.position) ? "Warmth: campfire" : "Valley daylight";
            GUI.Label(new Rect(42, 70, 308, 26), $"{cond}   ·   {note}", tiny);

            // vitals
            DrawPanel(new Rect(24, 120, 340, 204), panelSoft);
            DrawBar(42, 138, "HEALTH", p.Health, new Color(0.9f, 0.28f, 0.25f));
            DrawBar(42, 168, "HUNGER", p.Hunger, new Color(0.95f, 0.58f, 0.22f));
            DrawBar(42, 198, "THIRST", p.Thirst, new Color(0.27f, 0.64f, 0.92f));
            DrawBar(42, 228, "STAMINA", p.Stamina, new Color(0.42f, 0.8f, 0.42f));
            DrawBar(42, 258, "ENERGY", p.Energy, new Color(0.93f, 0.8f, 0.3f));
            DrawBar(42, 288, "WARMTH", p.Warmth, new Color(0.92f, 0.46f, 0.35f));

            // quick controls, bottom-left
            DrawPanel(new Rect(24, VH - 150, 640, 126), panelSoft);
            GUI.Label(new Rect(42, VH - 138, 610, 22), "WASD move · Shift sprint · Space jump / climb · E interact · F use · G move · L lock door", tiny);
            GUI.Label(new Rect(42, VH - 114, 610, 22), "B build · Tab/I backpack · X remove · F5 save · F9 load · Esc menu · Settings and Controls are in the pause menu", tiny);
            var bld = game.Build;
            string line3 = bld != null && bld.IsBusy
                ? "Placing: LMB place · R / Wheel / Arrows rotate · Shift = 15° · X demolish · Esc cancel"
                : p.Driving != null ? "Driving: W/S drive or reverse · A/D steer · Space brake · E exit · Esc menu" : "Aim at the camper or RV and press E to drive it. Aim at its floor to place furniture inside.";
            GUI.Label(new Rect(42, VH - 90, 610, 22), line3, tiny);
            GUI.Label(new Rect(42, VH - 66, 610, 22), "The grid, the highlighted cell and the ghost show where the piece lands. Green = can place, red = blocked.", tiny);

            // crosshair
            if (!paused && !LocalModalOpen && !p.IsDead)
            {
                Color cc = game.Build != null && game.Build.IsBusy ? (game.Build.GhostValid ? new Color(0.45f, 1f, 0.55f, 0.95f) : new Color(1f, 0.4f, 0.32f, 0.95f)) : new Color(1f, 1f, 1f, 0.85f);
                float cx = vw * 0.5f, cy = VH * 0.5f;
                Fill(new Rect(cx - 1f, cy - 10f, 2f, 7f), cc); Fill(new Rect(cx - 1f, cy + 3f, 2f, 7f), cc);
                Fill(new Rect(cx - 10f, cy - 1f, 7f, 2f), cc); Fill(new Rect(cx + 3f, cy - 1f, 7f, 2f), cc);
                Fill(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), cc);
            }

            // interaction prompt
            if (!string.IsNullOrEmpty(p.PromptText) && !p.IsDead)
            {
                // Measure with a non-wrapping style, or long prompts get clipped.
                Vector2 size = MakeStyle(21, Text, TextAnchor.MiddleCenter).CalcSize(new GUIContent(p.PromptText));
                float w = Mathf.Clamp(size.x + 90f, 360f, vw - 100f);
                Rect r = new Rect((vw - w) * 0.5f, VH - 200, w, 46);
                DrawPanel(r, panelSoft);
                GUIStyle ps = new GUIStyle(label); ps.alignment = TextAnchor.MiddleCenter; ps.fontSize = 21;
                GUI.Label(r, p.PromptText, ps);
            }
            else if (!string.IsNullOrEmpty(p.TargetHint) && !p.IsDead)
            {
                GUIStyle hs = new GUIStyle(MakeStyle(17, new Color(0.92f, 0.93f, 0.9f), TextAnchor.MiddleCenter));
                Vector2 size = hs.CalcSize(new GUIContent(p.TargetHint));
                Rect r = new Rect((vw - size.x - 36f) * 0.5f, VH * 0.5f + 36f, size.x + 36f, 34f);
                DrawPanel(r, panelSoft); GUI.Label(r, p.TargetHint, hs);
            }

            // build mode banner
            if (game.Build != null && game.Build.IsBusy)
            {
                var b = game.Build; var def = b.CurrentDef!;
                string line1, line2; Color color2;
                if (b.IsMoving) { line1 = $"MOVING {def.Name.ToUpperInvariant()}    [LMB] Place    [R / Wheel] Rotate    [Esc / RMB] Cancel"; }
                else { line1 = $"PLACING {def.Name.ToUpperInvariant()}    [LMB] Place    [R / Wheel] Rotate    [Esc / RMB] Cancel"; }
                if (!b.GhostHasSurface) { line2 = b.GhostReason; color2 = Bad; }
                else if (!b.GhostValid) { line2 = b.GhostReason; color2 = Bad; }
                else if (b.IsMoving) { line2 = "Position is free.  Green cell = placed here."; color2 = Good; }
                else if (def.IsStructural) { line2 = $"Cost: {def.CostText()}    ·    Stability {Mathf.RoundToInt(b.GhostStability)}%    ·    Snaps to the grid cell shown in green"; color2 = Good; }
                else { line2 = $"Cost: {def.CostText()}    ·    Position is free    ·    Snaps to the fine grid shown on the surface"; color2 = Good; }
                // Sits above the hotbar and its "Selected" line so the cost and reason stay readable.
                Rect r = new Rect((vw - 1080f) * 0.5f, VH - 264, 1080, 62);
                DrawPanel(r, panel);
                GUI.Label(new Rect(r.x + 20, r.y + 8, 1040, 24), line1, MakeStyle(17, Text, TextAnchor.MiddleCenter));
                GUI.Label(new Rect(r.x + 20, r.y + 33, 1040, 22), line2, MakeStyle(16, color2, TextAnchor.MiddleCenter));
            }

            // hotbar
            DrawHotbar(p);

            // notifications, newest first
            float ny = 22f; float now = Time.unscaledTime;
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var n = notes[i]; float left = n.until - now; if (left <= 0f) continue;
                float alpha = Mathf.Clamp01(left / 0.55f);
                GUIStyle ns = MakeStyle(19, new Color(0.95f, 0.96f, 0.95f, alpha), TextAnchor.MiddleCenter, true);
                Vector2 size = ns.CalcSize(new GUIContent(n.text));
                float w = Mathf.Clamp(size.x + 48f, 300f, 1000f); float h = 42f + (size.y > 26f ? 14f : 0f);
                Rect r = new Rect((vw - w) * 0.5f, ny, w, h);
                Color old = GUI.color; GUI.color = new Color(1f, 1f, 1f, alpha); GUI.Box(r, GUIContent.none, panel); GUI.color = old;
                GUI.Label(r, n.text, ns);
                ny += h + 6f;
            }
            for (int i = notes.Count - 1; i >= 0; i--) if (notes[i].until <= now - 0.1f) notes.RemoveAt(i);

            // death overlay
            if (p.IsDead)
            {
                Fill(new Rect(0, 0, vw, VH), new Color(0.02f, 0.01f, 0.01f, 0.62f));
                DrawPanel(new Rect((vw - 560f) * 0.5f, 360, 560, 170), panel);
                GUI.Label(new Rect((vw - 540f) * 0.5f, 384, 540, 58), "YOU COLLAPSED", big);
                GUI.Label(new Rect((vw - 520f) * 0.5f, 452, 520, 30), "Waking up at base camp. Your buildings and items are safe.", MakeStyle(18, Muted, TextAnchor.MiddleCenter));
            }
        }

        void DrawBar(float x, float y, string name, float value, Color color)
        {
            GUI.Label(new Rect(x, y - 4, 100, 24), name, tiny);
            Rect bg = new Rect(x + 92, y + 1, 186, 16);
            Fill(bg, new Color(0.01f, 0.015f, 0.02f, 0.88f));
            float v = Mathf.Clamp01(value / 100f);
            if (v > 0f) Fill(new Rect(bg.x + 1, bg.y + 1, (bg.width - 2) * v, bg.height - 2), color);
            Fill(new Rect(bg.x + bg.width + 6, bg.y, 36, 18), new Color(0, 0, 0, 0));
            GUI.Label(new Rect(bg.x + bg.width + 6, y - 4, 36, 24), Mathf.RoundToInt(value).ToString(), tiny);
        }

        void DrawHotbar(PlayerController p)
        {
            const int count = InventorySystem.HotbarCount; float slotW = 84f, gap = 8f, total = count * slotW + (count - 1) * gap;
            float x0 = (vw - total) * 0.5f, y0 = VH - 108f;
            for (int i = 0; i < count; i++)
            {
                var slot = game.Inventory.Slots[i]; bool sel = i == game.Inventory.SelectedIndex;
                Rect r = new Rect(x0 + i * (slotW + gap), y0, slotW, 84f);
                DrawPanel(r, sel ? panel : panelSoft);
                if (sel) Fill(new Rect(r.x + 6, r.y + 3, slotW - 12, 3), Accent);
                GUI.Label(new Rect(r.x + 9, r.y + 8, 24, 22), (i + 1).ToString(), hotKey);
                if (slot.count > 0)
                {
                    var idef = ItemCatalog.Get(slot.item);
                    Fill(new Rect(r.x + 14, r.y + 36, slotW - 28, 4), idef.UiColor);
                    GUI.Label(new Rect(r.x + 4, r.y + 43, slotW - 8, 20), HotbarName(idef.Name), hotbarName);
                    GUIStyle cs = MakeStyle(15, Accent, TextAnchor.MiddleCenter, false, true);
                    GUI.Label(new Rect(r.x + 6, r.y + 61, slotW - 12, 20), "x" + slot.count, cs);
                }
                else GUI.Label(new Rect(r.x + 6, r.y + 42, slotW - 12, 24), "empty", MakeStyle(14, new Color(0.5f, 0.55f, 0.58f), TextAnchor.MiddleCenter));
            }
            var selected = game.Inventory.Selected;
            if (selected.count > 0)
            {
                var idef = ItemCatalog.Get(selected.item);
                bool placing = game.Build != null && game.Build.IsBusy;
                string extra = placing ? "  ·  placing..." : idef.Consumable ? "  ·  [F] Use"
                    : idef.Tool ? (WeaponCatalog.TryGet(selected.item, out WeaponDef held) && held.Gun ? $"  ·  [LMB] Fire  ·  {ItemCatalog.Get(held.Ammo).Name}: {game.Inventory.Count(held.Ammo)}" : "  ·  [LMB] Swing / gather") : "";
                GUI.Label(new Rect(x0, y0 - 28, total, 24), $"Selected: {idef.Name}{extra}", MakeStyle(17, Text, TextAnchor.MiddleCenter, false, true));
            }
        }

        static string HotbarName(string n)
        {
            switch (n)
            {
                case "Purified Water": return "CleanWater";
                case "Cooked Meal": return "Hot Meal";
                case "Stone Axe": return "Stone Axe";
                default: return n;
            }
        }

        // ------------------------------------------------------------------------------------
        // Build catalog
        // ------------------------------------------------------------------------------------
        void DrawBuildCatalog()
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.36f));
            float px = 24f, py = 80f, pw = 560f, ph = VH - 150f;
            Rect pr = new Rect(px, py, pw, ph); DrawPanel(pr, panel);
            GUI.Label(new Rect(px + 24, py + 16, pw - 160, 44), "BUILD & PLACE", h1Build);
            if (GUI.Button(new Rect(px + pw - 148, py + 22, 124, 36), "Close [B]", buttonCenter)) { buildCatalogOpen = false; return; }
            GUI.Label(new Rect(px + 26, py + 60, pw - 52, 24), "Pick an item, then aim at a surface and click to place it.", tiny);

            float tx = px + 24, ty = py + 104, tw = (pw - 60f) / 3f, th = 36f;
            for (int i = 0; i < PlaceableCatalog.CategoryNames.Length; i++)
            {
                int col = i % 3, row = i / 3;
                Rect tr = new Rect(tx + col * (tw + 6f), ty + row * (th + 5f), tw, th);
                var cat = (PlaceCategory)i;
                if (GUI.Button(tr, PlaceableCatalog.CategoryNames[i], cat == catalogCategory ? tabActive : tab)) catalogCategory = cat;
            }

            int catRows = (PlaceableCatalog.CategoryNames.Length + 2) / 3;
            float listY = ty + catRows * (th + 5f) + 8f;
            var items = PlaceableCatalog.InCategory(catalogCategory);
            // Two columns when a category has many items, so every row keeps a readable size.
            int cols = items.Count > 8 ? 2 : 1;
            int rows = Mathf.CeilToInt(items.Count / (float)cols);
            float listH = py + ph - listY - 18f;
            float rowH = Mathf.Clamp(listH / Mathf.Max(1, rows) - 6f, 30f, 58f);
            float colW = (pw - 48f - (cols - 1) * 8f) / cols;
            string hovered = "";
            for (int i = 0; i < items.Count; i++)
            {
                var d = items[i];
                int col = i / rows, row = i % rows;
                Rect r = new Rect(px + 24 + col * (colW + 8f), listY + row * (rowH + 6f), colW, rowH);
                bool afford = game.Inventory.CanAfford(d.Costs);
                Color old = GUI.backgroundColor;
                if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                var content = new GUIContent(d.Name + "\n" + d.CostText(), d.Description + (afford ? "" : "  (missing materials)"));
                if (GUI.Button(r, content, itemBtn))
                {
                    buildCatalogOpen = false;
                    game.Build.BeginPlacement(d);
                }
                GUI.backgroundColor = old;
                if (Hover(r)) hovered = d.Description + (afford ? "" : "  (missing materials)");
            }

            Rect info = new Rect(px, py + ph + 10, pw, 62);
            DrawPanel(info, panelSoft);
            string hint = hovered != "" ? hovered : "Click an item, then aim at a surface and click to place it. Red rows need more materials.";
            GUI.Label(new Rect(info.x + 16, info.y + 6, info.width - 32, info.height - 10), hint, tiny);
        }

        // ------------------------------------------------------------------------------------
        // Backpack and crafting
        // ------------------------------------------------------------------------------------
        void DrawInventory()
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.4f));
            float w = 1180f, h = 690f, x = (vw - w) * 0.5f, y = (VH - h) * 0.5f - 10f;
            DrawPanel(new Rect(x, y, w, h), panel);
            GUI.Label(new Rect(x + 28, y + 18, 620, 48), "BACKPACK & CRAFTING", h1Build);
            if (GUI.Button(new Rect(x + w - 162, y + 24, 136, 36), "Close [Tab]", buttonCenter)) { invOpen = false; return; }

            // left: slots
            float gx = x + 28, gy = y + 92, sw = 122f, sh = 60f, sg = 8f;
            int used = 0; foreach (var sl in game.Inventory.Slots) if (sl.count > 0) used++;
            GUI.Label(new Rect(gx, y + 66, 520, 24), $"{used} / {InventorySystem.SlotCount} slots used  ·  hotbar = first 6 slots", tiny);
            for (int i = 0; i < InventorySystem.SlotCount; i++)
            {
                int col = i % 4, row = i / 4; var s = game.Inventory.Slots[i]; bool sel = i == game.Inventory.SelectedIndex;
                Rect r = new Rect(gx + col * (sw + sg), gy + row * (sh + sg), sw, sh);
                DrawPanel(r, sel ? panel : panelSoft);
                if (sel) Fill(new Rect(r.x + 6, r.y + 3, sw - 12, 3), Accent);
                if (Hover(r)) Fill(new Rect(r.x + 4, r.y + 4, sw - 8, sh - 8), new Color(1f, 1f, 1f, 0.07f));
                if (s.count > 0)
                {
                    var idef = ItemCatalog.Get(s.item);
                    Fill(new Rect(r.x + 10, r.y + 12, 6, sh - 22), idef.UiColor);
                    GUI.Label(new Rect(r.x + 24, r.y + 7, sw - 30, 24), idef.Name, MakeStyle(16, Text, TextAnchor.MiddleLeft, false, true));
                    GUI.Label(new Rect(r.x + 24, r.y + 30, sw - 30, 20), "x" + s.count, MakeStyle(14, Accent, TextAnchor.MiddleLeft, false, true));
                }
                else GUI.Label(new Rect(r.x, r.y + 16, sw, 24), "empty", MakeStyle(14, new Color(0.42f, 0.47f, 0.5f), TextAnchor.MiddleCenter));
                // Click a slot: hotbar slots become selected, backpack slots swap with the selected hotbar slot.
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) SlotClicked(i);
            }

            // selected item help
            var selSlot = game.Inventory.Selected; Rect hr = new Rect(gx, gy + 6 * (sh + sg) + 8f, 4 * sw + 3 * sg, 92f);
            DrawPanel(hr, panelSoft);
            if (selSlot.count > 0)
            {
                var idef = ItemCatalog.Get(selSlot.item); string hlp = idef.Description + (idef.Consumable ? "\nPress [F] in the world to use it." : "");
                GUI.Label(new Rect(hr.x + 16, hr.y + 10, hr.width - 32, 24), idef.Name, h3);
                GUI.Label(new Rect(hr.x + 16, hr.y + 38, hr.width - 32, 48), hlp, small);
            }
            else GUI.Label(new Rect(hr.x + 16, hr.y + 28, hr.width - 32, 30), "Click a slot to select it. Click a backpack slot to swap it with the selected hotbar slot (or use keys 1-6).", small);

            // right: crafting, two compact columns so every recipe fits on the panel
            float cx = x + 580, cy = y + 96, cw = w - 608;
            GUI.Label(new Rect(cx, y + 66, cw, 24), "CRAFTING", h3);
            int perCol = Mathf.CeilToInt(RecipeCatalog.All.Count / 2f);
            float colW = (cw - 8f) * 0.5f;
            string hoveredRecipe = "";
            for (int i = 0; i < RecipeCatalog.All.Count; i++)
            {
                var r = RecipeCatalog.All[i];
                bool afford = game.Inventory.CanAfford(r.Costs); bool blockAxe = r.Id == "axe" && game.Inventory.Count(ItemId.Axe) > 0;
                Color old = GUI.backgroundColor; if (!afford || blockAxe) GUI.backgroundColor = new Color(0.68f, 0.55f, 0.55f, 1f);
                int col = i / perCol, row = i % perCol;
                Rect br = new Rect(cx + col * (colW + 8f), cy + row * 62f, colW, 56f);
                string txt = $"<b>{r.Name}</b>   {r.CostText()}" + (blockAxe ? "  (owned)" : "");
                if (GUI.Button(br, txt, recipeBtn)) Craft(r);
                GUI.backgroundColor = old;
                if (Hover(br)) hoveredRecipe = r.Description + (afford ? "" : "  (missing materials)");
            }
            Rect tip = new Rect(cx, cy + perCol * 62f + 8f, cw, 84f);
            DrawPanel(tip, panelSoft);
            string craftHint = hoveredRecipe != "" ? hoveredRecipe : "Hover a recipe to see what it does. Building uses the same materials [B]. Cook meat at a campfire or stove, and fill water bottles at a lake, barrel or water system.";
            GUI.Label(new Rect(tip.x + 14, tip.y + 9, tip.width - 28, 68), craftHint, tiny);
        }

        /// <summary>Slot click in the backpack panel: first 6 slots select, the rest swap with the selected slot.</summary>
        public void SlotClicked(int i)
        {
            var inv = game.Inventory;
            if (i < 0 || i >= InventorySystem.SlotCount) return;
            if (i < InventorySystem.HotbarCount) { inv.SelectedIndex = i; return; }
            if (inv.Slots[i].count <= 0) { game.Notify("That slot is empty."); return; }
            int sel = Mathf.Clamp(inv.SelectedIndex, 0, InventorySystem.HotbarCount - 1);
            inv.SwapWithSelected(i);
            game.Notify($"Swapped with hotbar slot {sel + 1}.");
        }

        void Craft(RecipeDef r)
        {
            var inv = game.Inventory;
            if (r.Id == "axe" && inv.Count(ItemId.Axe) > 0) { game.Notify("You already have a Stone Axe."); return; }
            if (!inv.CanAfford(r.Costs)) { game.Notify("Missing materials for " + r.Name + ": " + r.CostText()); return; }
            inv.Spend(r.Costs);
            int added = inv.Add(r.Output, r.OutputCount);
            if (added < r.OutputCount)
            {
                if (added > 0) inv.Remove(r.Output, added);
                inv.Refund(r.Costs, 1f);
                game.Notify("Backpack is full. Crafting cancelled.");
                return;
            }
            game.Notify("Crafted " + r.Name + ".");
        }

        // ------------------------------------------------------------------------------------
        // Storage
        // ------------------------------------------------------------------------------------
        void DrawStorage()
        {
            if (activeStorage == null) return;
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.4f));
            float w = 880f, h = 590f, x = (vw - w) * 0.5f, y = (VH - h) * 0.5f;
            DrawPanel(new Rect(x, y, w, h), panel);
            GUI.Label(new Rect(x + 28, y + 18, w - 200, 46), activeStorage.Def.Name.ToUpperInvariant(), h1Build);
            if (GUI.Button(new Rect(x + w - 156, y + 24, 126, 36), "Close [Esc]", buttonCenter)) { activeStorage = null; return; }
            GUI.Label(new Rect(x + 30, y + 68, w - 60, 22), "Click [Take 1] to move one item to your backpack. Click [Store 1] to move one item into this container.", tiny);

            float colW = (w - 80f) * 0.5f, listY = y + 130f;
            float lx = x + 30f, rx = x + 50f + colW;
            float listH = h - 196f;

            // Left: container contents
            GUI.Label(new Rect(lx, listY - 28f, colW, 22), "IN THIS CONTAINER", h3);
            DrawPanel(new Rect(lx - 6, listY - 4, colW + 12, listH), panelSoft);
            var stored = activeStorage.Storage;
            int shown = 0;
            for (int i = 0; i < stored.Count && shown < PlacedObject.StorageSlots; i++)
            {
                if (stored[i].count <= 0) continue;
                Rect r = new Rect(lx + 2, listY + 2 + shown * 31f, colW - 4, 28);
                Fill(r, new Color(1f, 1f, 1f, 0.04f));
                var idef = ItemCatalog.Get(stored[i].item);
                Fill(new Rect(r.x + 6, r.y + 8, 5, 14), idef.UiColor);
                GUI.Label(new Rect(r.x + 18, r.y + 2, colW - 128, 24), idef.Name, MakeStyle(17, Text, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(r.x + colW - 190, r.y + 2, 78, 24), "x" + stored[i].count, MakeStyle(16, Accent, TextAnchor.MiddleRight, false, true));
                if (GUI.Button(new Rect(r.x + colW - 106, r.y + 2, 96, 24), "Take 1", buttonCenter)) activeStorage.TakeOne(game.Inventory, i);
                shown++;
            }
            if (shown == 0) GUI.Label(new Rect(lx + 2, listY + 24, colW - 4, 28), "This container is empty.", MakeStyle(17, Muted, TextAnchor.MiddleCenter));

            // Right: backpack items
            GUI.Label(new Rect(rx, listY - 28f, colW, 22), "IN YOUR BACKPACK", h3);
            DrawPanel(new Rect(rx - 6, listY - 4, colW + 12, listH), panelSoft);
            int shownBag = 0;
            for (int i = 0; i < InventorySystem.SlotCount && shownBag < 12; i++)
            {
                var s = game.Inventory.Slots[i]; if (s.count <= 0) continue;
                Rect r = new Rect(rx + 2, listY + 2 + shownBag * 31f, colW - 4, 28);
                Fill(r, new Color(1f, 1f, 1f, 0.04f));
                var idef = ItemCatalog.Get(s.item);
                Fill(new Rect(r.x + 6, r.y + 8, 5, 14), idef.UiColor);
                GUI.Label(new Rect(r.x + 18, r.y + 2, colW - 128, 24), idef.Name, MakeStyle(17, Text, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(r.x + colW - 190, r.y + 2, 78, 24), "x" + s.count, MakeStyle(16, Accent, TextAnchor.MiddleRight, false, true));
                if (GUI.Button(new Rect(r.x + colW - 106, r.y + 2, 96, 24), "Store 1", buttonCenter)) activeStorage.StoreOne(game.Inventory, s.item, 1);
                shownBag++;
            }
            if (shownBag == 0) GUI.Label(new Rect(rx + 2, listY + 24, colW - 4, 28), "Your backpack is empty.", MakeStyle(17, Muted, TextAnchor.MiddleCenter));

            if (GUI.Button(new Rect(x + 30, y + h - 82, 270, 48), "Store Raw Materials", button)) activeStorage.StoreMaterials(game.Inventory);
            if (GUI.Button(new Rect(x + 320, y + h - 82, 250, 48), "Take Everything", button)) activeStorage.TakeAll(game.Inventory);
            GUI.Label(new Rect(x + 600, y + h - 68, w - 630, 22), "Raw materials: Wood, Stone, Scrap, Electronics, Fiber,", tiny);
            GUI.Label(new Rect(x + 600, y + h - 50, w - 630, 22), "Cloth, Fuel, Herb.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Abandoned vehicle restoration and upgrades
        // ------------------------------------------------------------------------------------
        void DrawRestorePanel()
        {
            var vh = restoreVehicle; if (vh == null) return;
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.46f));
            float w = 1020f, h = 780f, x = (vw - w) * 0.5f, y = (VH - h) * 0.5f;
            DrawPanel(new Rect(x, y, w, h), panel);
            GUI.Label(new Rect(x + 30, y + 20, w - 220, 46), (vh.Restored ? "" : "RESTORE ") + vh.Def.Name.ToUpperInvariant(), h1Build);
            if (GUI.Button(new Rect(x + w - 196, y + 26, 166, 36), "Close [Esc]", buttonCenter)) { restoreVehicle = null; return; }
            string status = vh.Restored
                ? "Restored and ready to drive. Add upgrades below."
                : $"Abandoned. Repair step {vh.RestoreStage + 1} of 3.";
            GUI.Label(new Rect(x + 32, y + 68, w - 64, 24), status, tiny);

            float rowX = x + 30f, rowW = w - 60f, cy = y + 100f;
            var inv = game.Inventory;
            for (int i = 0; i < VehicleRestoreCatalog.Repairs.Length; i++)
            {
                var job = VehicleRestoreCatalog.Repairs[i];
                Rect r = new Rect(rowX, cy, rowW, 86f);
                bool done = i < vh.RestoreStage, current = i == vh.RestoreStage;
                DrawPanel(r, current ? panelSoft : panel);
                if (current) Fill(new Rect(r.x + 6, r.y + 3, rowW - 12, 3), Accent);
                Color titleCol = done ? Good : (current ? Text : Muted);
                GUI.Label(new Rect(r.x + 18, r.y + 8, rowW - 250, 26), $"{i + 1}. {job.Name}", MakeStyle(19, titleCol, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 34, rowW - 250, 20), job.Desc, tiny);
                Color costCol = done ? Muted : (current && !inv.CanAfford(job.Costs) ? Bad : Accent);
                GUI.Label(new Rect(r.x + 18, r.y + 57, rowW - 250, 20), "Cost: " + job.CostText(), MakeStyle(15, costCol, TextAnchor.MiddleLeft, false, true));
                if (done) GUI.Label(new Rect(r.x + rowW - 190, r.y + 24, 172, 36), "DONE", MakeStyle(18, Good, TextAnchor.MiddleCenter, false, true));
                else if (current)
                {
                    bool afford = inv.CanAfford(job.Costs);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 190, r.y + 20, 172, 44), "Repair", buttonCenter))
                    {
                        vh.TryRepair(inv, out string msg);
                        game.Notify(msg);
                    }
                    GUI.backgroundColor = old;
                }
                else GUI.Label(new Rect(r.x + rowW - 190, r.y + 24, 172, 36), "LOCKED", MakeStyle(17, Muted, TextAnchor.MiddleCenter, false, true));
                cy += 92f;
            }

            cy += 12f;
            GUI.Label(new Rect(rowX, cy, rowW, 26), "UPGRADES", h3);
            cy += 32f;
            for (int i = 0; i < VehicleRestoreCatalog.Upgrades.Length; i++)
            {
                var job = VehicleRestoreCatalog.Upgrades[i];
                Rect r = new Rect(rowX, cy, rowW, 74f);
                bool owned = vh.HasUpgrade(job.Flag);
                DrawPanel(r, panelSoft);
                GUI.Label(new Rect(r.x + 18, r.y + 6, rowW - 250, 26), job.Name, MakeStyle(19, owned ? Good : Text, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 32, rowW - 250, 20), job.Desc, tiny);
                GUI.Label(new Rect(r.x + 18, r.y + 51, rowW - 250, 20), "Cost: " + job.CostText(), MakeStyle(15, owned ? Muted : Accent, TextAnchor.MiddleLeft, false, true));
                if (owned) GUI.Label(new Rect(r.x + rowW - 190, r.y + 18, 172, 36), "INSTALLED", MakeStyle(17, Good, TextAnchor.MiddleCenter, false, true));
                else if (!vh.Restored) GUI.Label(new Rect(r.x + rowW - 190, r.y + 12, 172, 48), "Restore the vehicle first", MakeStyle(14, Muted, TextAnchor.MiddleCenter, true));
                else
                {
                    bool afford = inv.CanAfford(job.Costs);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 190, r.y + 15, 172, 44), "Install", buttonCenter))
                    {
                        vh.TryUpgrade(job.Flag, inv, out string msg);
                        game.Notify(msg);
                    }
                    GUI.backgroundColor = old;
                }
                cy += 80f;
            }
            GUI.Label(new Rect(x + 30, y + h - 44, w - 60, 22), "Aim at an abandoned camper or RV and press [E] for this list. On a restored vehicle press [U] to come back for upgrades.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Villager talk window: trades and requests
        // ------------------------------------------------------------------------------------
        void DrawNpcPanel()
        {
            var npc = activeNpc; if (npc == null) return;
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.46f));
            int offers = npc.HasOffers ? npc.OfferCosts.Length : 0;
            float questH = npc.HasQuest ? 176f : 0f;
            float w = 1000f, h = 240f + offers * 78f + questH, x = (vw - w) * 0.5f, y = (VH - h) * 0.5f;
            DrawPanel(new Rect(x, y, w, h), panel);
            GUI.Label(new Rect(x + 30, y + 20, w - 220, 46), (npc.DisplayName + " — " + npc.RoleName).ToUpperInvariant(), h1Build);
            if (GUI.Button(new Rect(x + w - 196, y + 26, 166, 36), "Close [Esc]", buttonCenter)) { activeNpc = null; return; }
            GUI.Label(new Rect(x + 32, y + 72, w - 64, 50), "\"" + npc.Greeting + "\"", MakeStyle(18, Text, TextAnchor.UpperLeft, true));

            float rowX = x + 30f, rowW = w - 60f, cy = y + 134f;
            var inv = game.Inventory;
            if (offers > 0)
            {
                GUI.Label(new Rect(rowX, cy, rowW, 26), "TRADES", h3);
                cy += 32f;
                for (int i = 0; i < offers; i++)
                {
                    Rect r = new Rect(rowX, cy, rowW, 70f);
                    bool afford = npc.CanAffordOffer(i, inv);
                    DrawPanel(r, panelSoft);
                    GUI.Label(new Rect(r.x + 18, r.y + 8, rowW - 220, 26), npc.OfferText[i], MakeStyle(19, Text, TextAnchor.MiddleLeft, false, true));
                    GUI.Label(new Rect(r.x + 18, r.y + 36, rowW - 220, 22),
                        "You give: " + NpcController.CostText(npc.OfferCosts[i]) + "     You get: " + NpcController.CostText(npc.OfferRewards[i]),
                        MakeStyle(15, afford ? Accent : Bad, TextAnchor.MiddleLeft, false, true));
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 180, r.y + 13, 162, 44), "Trade", buttonCenter))
                    {
                        npc.TryOffer(i, inv, out string msg);
                        game.Notify(msg);
                    }
                    GUI.backgroundColor = old;
                    cy += 78f;
                }
            }

            if (npc.HasQuest)
            {
                cy += 6f;
                Rect r = new Rect(rowX, cy, rowW, 152f);
                DrawPanel(r, panelSoft);
                if (npc.QuestDone) Fill(new Rect(r.x + 6, r.y + 3, rowW - 12, 3), Good);
                GUI.Label(new Rect(r.x + 18, r.y + 8, rowW - 230, 26), "REQUEST — " + npc.QuestTitle, MakeStyle(19, npc.QuestDone ? Good : Text, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 38, rowW - 230, 40), npc.QuestDesc, MakeStyle(15, Muted, TextAnchor.UpperLeft, true));
                GUI.Label(new Rect(r.x + 18, r.y + 86, rowW - 230, 20), "Bring: " + NpcController.CostText(npc.QuestCosts), MakeStyle(15, npc.QuestDone ? Muted : (inv.CanAfford(npc.QuestCosts) ? Accent : Bad), TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 110, rowW - 230, 20), "Reward: " + NpcController.CostText(npc.QuestRewards) + (npc.QuestDone ? "  (paid)" : ""), MakeStyle(15, Muted, TextAnchor.MiddleLeft, false, true));
                if (npc.QuestDone) GUI.Label(new Rect(r.x + rowW - 190, r.y + 56, 172, 36), "DONE", MakeStyle(18, Good, TextAnchor.MiddleCenter, false, true));
                else
                {
                    bool afford = inv.CanAfford(npc.QuestCosts);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 190, r.y + 52, 172, 44), "Give items", buttonCenter))
                    {
                        npc.TryCompleteQuest(inv, out string msg);
                        game.Notify(msg);
                    }
                    GUI.backgroundColor = old;
                }
            }
            GUI.Label(new Rect(x + 30, y + h - 34, w - 60, 22), "Aim at a villager and press [E] to talk. Trades take materials from your backpack.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Pause menu
        // ------------------------------------------------------------------------------------
        void DrawPauseMenu()
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.62f));
            float w = pausePage == 0 ? 480f : 1040f, h = pausePage == 0 ? 600f : 720f;
            float x = (vw - w) * 0.5f, y = (VH - h) * 0.5f;
            DrawPanel(new Rect(x, y, w, h), panel);
            if (pausePage == 1) { DrawSettingsPanel(new Rect(x, y, w, h), false); return; }
            if (pausePage == 2) { DrawControlsPanel(new Rect(x, y, w, h), false); return; }
            GUI.Label(new Rect(x + 30, y + 22, w - 60, 58), "PAUSED", big);
            GUI.Label(new Rect(x + 30, y + 82, w - 60, 26), $"Day {game.Day} · {game.FormatTime()} · {game.WeatherName()}", center);
            float by = y + 124f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 54), "Resume  [Esc]", buttonAccent)) { paused = false; return; }
            by += 64f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Save Game  [F5]", button))
            {
                if (game.SaveGame()) { savedNote = "Saved."; savedNoteUntil = Time.unscaledTime + 3f; }
            }
            by += 54f;
            if (GameManager.HasSave)
            {
                if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Load Game  [F9]", button)) { game.LoadGame(); return; }
            }
            else GUI.Label(new Rect(x + 40, by, w - 80, 46), "No saved game yet", MakeStyle(18, Muted, TextAnchor.MiddleCenter));
            by += 54f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Settings", button)) { pausePage = 1; return; }
            by += 54f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Controls", button)) { pausePage = 2; return; }
            by += 54f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Quit to Title", button)) { QuitToTitle(); return; }
            by += 54f;
            if (GUI.Button(new Rect(x + 40, by, w - 80, 46), "Quit Game", button)) Application.Quit();
            by += 58f;
            if (Time.unscaledTime < savedNoteUntil) GUI.Label(new Rect(x + 40, by, w - 80, 26), savedNote, MakeStyle(18, Good, TextAnchor.MiddleCenter, false, true));
            else GUI.Label(new Rect(x + 40, by, w - 80, 40), "The game saves when you press F5 or choose Save Game.", tiny);
        }
    }
}
