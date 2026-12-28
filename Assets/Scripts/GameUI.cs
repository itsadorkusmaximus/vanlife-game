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

    /// <summary>
    /// All game UI: start screen, HUD, and the tablet. In the world the tablet (Tab, B, storage, villager,
    /// restore) holds every app: backpack, crafting, build, storage, villager and restore. The pause menu
    /// is the tablet home screen and shares its Settings and Controls apps with the title screen.
    /// </summary>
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
        // Menu pages: 0 = main, 1 = settings, 2 = controls.
        int titlePage, pausePage;
        int craftFilter;   // crafting app filter: 0 = all, 1 = weapons and ammo, 2 = survival
        string savedNote = ""; float savedNoteUntil;

        public bool PauseMenuOpen => paused && game != null && game.Started;
        public bool ModalOpen => !game.Started || buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null || paused;
        public bool AnyModalOpen => buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null;
        bool LocalModalOpen => buildCatalogOpen || invOpen || activeStorage != null || restoreVehicle != null || activeNpc != null;
        public bool RestorePanelOpen => restoreVehicle != null;
        public bool NpcPanelOpen => activeNpc != null;
        /// <summary>Name of the app shown on the tablet right now, or an empty string.</summary>
        public string TabletApp => invOpen ? "backpack" : buildCatalogOpen ? "build" : activeStorage != null ? "storage" : activeNpc != null ? "villager" : restoreVehicle != null ? "restore" : "";

        // virtual canvas is 1920 x 1080, scaled to screen height
        float vw = 1920f; const float VH = 1080f;
        const float TabletW = 1420f, TabletH = 880f, Bez = 26f;

        static readonly Color Text = new Color(0.93f, 0.95f, 0.94f);
        static readonly Color Muted = new Color(0.65f, 0.71f, 0.74f);
        static readonly Color Accent = new Color(0.98f, 0.7f, 0.34f);
        static readonly Color Good = new Color(0.46f, 0.9f, 0.55f);
        static readonly Color Bad = new Color(1f, 0.42f, 0.36f);

        GUIStyle panel = null!, panelSoft = null!, button = null!, buttonCenter = null!, buttonAccent = null!, tab = null!, tabActive = null!, itemBtn = null!, recipeBtn = null!;
        GUIStyle label = null!, small = null!, tiny = null!, h1 = null!, h1Build = null!, h2 = null!, h3 = null!, center = null!, title = null!, subtitle = null!, big = null!, hotbarName = null!, hotKey = null!, overlay = null!;
        // tablet shell and app styles
        GUIStyle tabletShadow = null!, tabletBody = null!, tabletScreen = null!, boxRound = null!, tileBtn = null!, tilePrimary = null!, tileDisabled = null!;
        GUIStyle pill = null!, pillActive = null!, appBtn = null!, appBtnAccent = null!, chip = null!, chipActive = null!, tabPill = null!, tabPillActive = null!;
        Texture2D whiteTex = null!;
        bool stylesReady;

        public void Initialize(GameManager gm)
        {
            game = gm;
            buildCatalogOpen = false; invOpen = false; paused = false; activeStorage = null;
            whiteTex = MakeSolid(Color.white);
        }

        const int MaxNotes = 4;

        public void AddNote(string message, float seconds = 4.2f)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            message = message.Trim();
            float until = Time.unscaledTime + Mathf.Max(1.5f, Mathf.Min(seconds, 6f));
            // Keep the list clean: the same text is refreshed in place, the opposite of a toggle ("Light on."
            // after "Light off.") replaces the old line, and only the newest MaxNotes lines stay on screen.
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                string old = notes[i].text;
                if (old == message || IsTogglePair(old, message)) notes.RemoveAt(i);
            }
            notes.Add(new Note { text = message, until = until });
            while (notes.Count > MaxNotes) notes.RemoveAt(0);
        }

        /// <summary>Virtual-canvas rect of the small notes feed panel drawn into the HUD tablet column. Zero when no note shows.</summary>
        public Rect NotePanelRect { get; private set; }

        /// <summary>Number of notes in the notes feed (oldest first).</summary>
        public int NoteCount => notes.Count;
        public string NoteText(int index) => index >= 0 && index < notes.Count ? notes[index].text : "";
        public void ClearNotes() => notes.Clear();

        /// <summary>True when two notes are the on/off pair of the same thing, for example "Light on." and "Light off.".</summary>
        static bool IsTogglePair(string a, string b)
        {
            return a.Replace(" off.", " on.") == b || a.Replace(" on.", " off.") == b
                || a.Replace(" on.", " off.") == b.Replace(" on.", " off.");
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

        /// <summary>Opens one tablet app: "backpack", "build", "storage", "villager" or "restore".</summary>
        public void OpenTabletApp(string app)
        {
            if (game.Build != null && game.Build.IsBusy && app != "build") game.Build.CancelPlacement(true);
            bool keepStorage = app == "storage" && activeStorage != null;
            bool keepNpc = app == "villager" && activeNpc != null;
            bool keepRestore = app == "restore" && restoreVehicle != null;
            buildCatalogOpen = app == "build";
            invOpen = app == "backpack";
            if (!keepStorage) activeStorage = null;
            if (!keepNpc) activeNpc = null;
            if (!keepRestore) restoreVehicle = null;
        }

        public void OnGameStarted()
        {
            buildCatalogOpen = false; invOpen = false; paused = false; activeStorage = null; restoreVehicle = null; activeNpc = null;
            titlePage = 0; pausePage = 0; savedNote = ""; craftFilter = 0;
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
                // Esc: leave placement, close the tablet, step back a menu page, resume, or open the pause tablet.
                if (game.Build != null && game.Build.IsBusy) { game.Build.CancelPlacement(true); }
                else if (LocalModalOpen) CloseAnyOpenPanel();
                else if (paused) { if (pausePage != 0) pausePage = 0; else paused = false; }
                else paused = true;
                UpdateCursor(); return;
            }

            if (paused) { UpdateCursor(); return; }

            if (Input.GetKeyDown(KeyCode.B))
            {
                if (game.Build != null && game.Build.IsBusy) game.Build.CancelPlacement(true);
                if (buildCatalogOpen) buildCatalogOpen = false;
                else OpenTabletApp("build");
            }
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I))
            {
                if (game.Build != null && game.Build.IsBusy) game.Build.CancelPlacement(true);
                if (invOpen) invOpen = false;
                else OpenTabletApp("backpack");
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
                t.SetPixel(x, y, border ? line : fill);
            }
            t.Apply(); return t;
        }

        /// <summary>A round-cornered rectangle texture for the tablet, its tiles and its pill buttons.</summary>
        static Texture2D MakeRoundTex(Color fill, Color border, float radius, float borderW)
        {
            const int s = 44;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float cx = x + 0.5f, cy = y + 0.5f;
                float qx = Mathf.Max(radius - cx, cx - (s - radius), 0f), qy = Mathf.Max(radius - cy, cy - (s - radius), 0f);
                float dist = Mathf.Min(Mathf.Min(cx, s - cx), Mathf.Min(cy, s - cy));
                if (qx > 0f && qy > 0f) dist = radius - Mathf.Sqrt(qx * qx + qy * qy);
                float a = Mathf.Clamp01(dist + 0.5f);
                Color c = borderW > 0f && dist < borderW ? Color.Lerp(border, fill, Mathf.Clamp01(dist / borderW)) : fill;
                c.a *= a;
                px[y * s + x] = c;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static GUIStyle MakeRoundStyle(Color fill, Color hover, Color active, int fontSize, TextAnchor anchor, Color textColor, int padX = 12, int padY = 6)
        {
            var n = MakeRoundTex(fill, new Color(1f, 1f, 1f, 0.16f), 13f, 2f);
            var h = MakeRoundTex(hover, new Color(1f, 1f, 1f, 0.45f), 13f, 2f);
            var a = MakeRoundTex(active, new Color(1f, 1f, 1f, 0.6f), 13f, 2f);
            var st = new GUIStyle { fontSize = fontSize, alignment = anchor, wordWrap = true, richText = true, fontStyle = FontStyle.Normal, clipping = TextClipping.Clip };
            st.border = new RectOffset(14, 14, 14, 14);
            st.padding = new RectOffset(padX, padX, padY, padY); st.margin = new RectOffset(0, 0, 0, 0);
            st.normal.background = n; st.normal.textColor = textColor;
            st.hover.background = h; st.hover.textColor = Color.white;
            st.active.background = a; st.active.textColor = Color.white;
            st.focused.background = n; st.focused.textColor = textColor;
            return st;
        }

        static GUIStyle MakePlainRound(Color fill, Color border, float radius, float borderW)
        {
            var st = new GUIStyle();
            st.border = new RectOffset(16, 16, 16, 16);
            st.normal.background = MakeRoundTex(fill, border, radius, borderW);
            return st;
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
            buttonAccent = new GUIStyle(); StyleButton(buttonAccent, 22, TextAnchor.MiddleCenter, new Color(0.66f, 0.41f, 0.14f, 0.98f), new Color(0.82f, 0.52f, 0.2f, 1f), new Color(0.5f, 0.31f, 0.1f, 1f), Color.white);
            tab = new GUIStyle(); StyleButton(tab, 16, TextAnchor.MiddleCenter, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.18f, 0.22f, 0.26f, 1f), new Color(0.3f, 0.25f, 0.16f, 1f), Muted);
            tab.padding = new RectOffset(6, 6, 4, 4);
            tabActive = new GUIStyle(tab); StyleButton(tabActive, 16, TextAnchor.MiddleCenter, new Color(0.62f, 0.39f, 0.14f, 1f), new Color(0.72f, 0.46f, 0.18f, 1f), new Color(0.5f, 0.3f, 0.1f, 1f), Color.white);
            tabActive.padding = new RectOffset(6, 6, 4, 4);
            itemBtn = new GUIStyle(); StyleButton(itemBtn, 18, TextAnchor.MiddleLeft, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.17f, 0.21f, 0.25f, 1f), new Color(0.32f, 0.25f, 0.14f, 1f), Text);
            itemBtn.padding = new RectOffset(14, 12, 6, 6);
            recipeBtn = new GUIStyle(itemBtn); StyleButton(recipeBtn, 14, TextAnchor.MiddleLeft, new Color(0.1f, 0.125f, 0.15f, 0.96f), new Color(0.17f, 0.21f, 0.25f, 1f), new Color(0.32f, 0.25f, 0.14f, 1f), Text);
            recipeBtn.padding = new RectOffset(10, 8, 4, 4);

            // Tablet shell and app chrome: rounded, flat and calm.
            tabletShadow = MakePlainRound(new Color(0f, 0f, 0f, 0.45f), new Color(0f, 0f, 0f, 0f), 22f, 0f);
            tabletBody = MakePlainRound(new Color(0.075f, 0.085f, 0.1f, 0.99f), new Color(0.42f, 0.47f, 0.52f, 0.9f), 22f, 3f);
            tabletScreen = MakePlainRound(new Color(0.035f, 0.048f, 0.062f, 0.995f), new Color(0.14f, 0.17f, 0.21f, 1f), 14f, 2f);
            boxRound = MakePlainRound(new Color(0.07f, 0.085f, 0.105f, 0.9f), new Color(1f, 1f, 1f, 0.1f), 12f, 1.5f);
            tileBtn = MakeRoundStyle(new Color(0.09f, 0.11f, 0.14f, 0.98f), new Color(0.15f, 0.19f, 0.24f, 1f), new Color(0.22f, 0.27f, 0.33f, 1f), 22, TextAnchor.MiddleLeft, Text, 20, 14);
            tilePrimary = MakeRoundStyle(new Color(0.62f, 0.39f, 0.14f, 0.98f), new Color(0.78f, 0.5f, 0.19f, 1f), new Color(0.58f, 0.35f, 0.12f, 1f), 22, TextAnchor.MiddleLeft, Color.white, 20, 14);
            tileDisabled = MakePlainRound(new Color(0.06f, 0.07f, 0.085f, 0.7f), new Color(1f, 1f, 1f, 0.06f), 12f, 1.5f);
            pill = MakeRoundStyle(new Color(0.085f, 0.105f, 0.135f, 0.96f), new Color(0.16f, 0.2f, 0.25f, 1f), new Color(0.24f, 0.29f, 0.35f, 1f), 17, TextAnchor.MiddleCenter, Muted, 10, 4);
            pillActive = MakeRoundStyle(new Color(0.66f, 0.42f, 0.16f, 0.98f), new Color(0.8f, 0.52f, 0.2f, 1f), new Color(0.6f, 0.37f, 0.13f, 1f), 17, TextAnchor.MiddleCenter, Color.white, 10, 4);
            // Smaller tab labels for the build app: nine category tabs fit in one row.
            tabPill = new GUIStyle(pill) { fontSize = 15, padding = new RectOffset(4, 4, 4, 4) };
            tabPillActive = new GUIStyle(pillActive) { fontSize = 15, padding = new RectOffset(4, 4, 4, 4) };
            appBtn = MakeRoundStyle(new Color(0.1f, 0.13f, 0.16f, 0.98f), new Color(0.18f, 0.23f, 0.29f, 1f), new Color(0.27f, 0.33f, 0.4f, 1f), 16, TextAnchor.MiddleCenter, Text, 10, 4);
            appBtnAccent = MakeRoundStyle(new Color(0.55f, 0.34f, 0.12f, 0.98f), new Color(0.72f, 0.46f, 0.17f, 1f), new Color(0.5f, 0.3f, 0.1f, 1f), 16, TextAnchor.MiddleCenter, Color.white, 10, 4);
            chip = MakeRoundStyle(new Color(0.07f, 0.09f, 0.115f, 0.95f), new Color(0.15f, 0.19f, 0.24f, 1f), new Color(0.24f, 0.29f, 0.35f, 1f), 14, TextAnchor.MiddleCenter, Muted, 8, 2);
            chipActive = MakeRoundStyle(new Color(0.28f, 0.36f, 0.44f, 0.98f), new Color(0.4f, 0.5f, 0.6f, 1f), new Color(0.3f, 0.38f, 0.46f, 1f), 14, TextAnchor.MiddleCenter, Color.white, 8, 2);

            label = MakeStyle(20, Text, TextAnchor.MiddleLeft);
            small = MakeStyle(15, Muted, TextAnchor.UpperLeft, true);
            tiny = MakeStyle(13, Muted, TextAnchor.MiddleLeft, true);
            h1 = MakeStyle(44, Accent, TextAnchor.MiddleLeft, false, true);
            h1Build = MakeStyle(30, Accent, TextAnchor.MiddleLeft, false, true);
            h2 = MakeStyle(28, Text, TextAnchor.MiddleLeft, false, true);
            h3 = MakeStyle(21, Accent, TextAnchor.MiddleLeft, false, true);
            center = MakeStyle(20, Text, TextAnchor.MiddleCenter, true);
            title = MakeStyle(104, new Color(0.98f, 0.89f, 0.73f), TextAnchor.MiddleLeft, false, true);
            subtitle = MakeStyle(22, Accent, TextAnchor.MiddleLeft, false, true);
            big = MakeStyle(48, Text, TextAnchor.MiddleCenter, false, true);
            hotbarName = MakeStyle(14, Text, TextAnchor.MiddleCenter, false, true);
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

            if (paused) DrawPauseTablet();
            else if (buildCatalogOpen) DrawTabletShell("Build & Place", 0, DrawBuildApp);
            else if (invOpen) DrawTabletShell("Backpack & Crafting", 0, DrawInventoryApp);
            else if (activeStorage != null) DrawTabletShell("Storage", 0, DrawStorageApp);
            else if (restoreVehicle != null) DrawTabletShell(restoreVehicle.Restored ? "Upgrades" : "Restore Vehicle", 0, DrawRestoreApp);
            else if (activeNpc != null) DrawTabletShell("Villager", 0, DrawNpcApp);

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
                "Tablet: your backpack, crafting, build catalog, storage and more in one place"
            };
            for (int i = 0; i < features.Length; i++)
                GUI.Label(new Rect(80, by + i * 28f, 700, 28), "›  " + features[i], MakeStyleCached(i));
            GUI.Label(new Rect(80, VH - 52, 700, 26), "Unity 6 · URP · CC0 Poly Haven models · Every asset and script is in this project", tiny);

            DrawPanel(new Rect(vw - 390, VH - 248, 356, 208), panelSoft);
            GUI.Label(new Rect(vw - 366, VH - 230, 310, 28), "FIELD CONTROLS", h3);
            GUI.Label(new Rect(vw - 366, VH - 194, 310, 140),
                "WASD move  ·  Mouse look\nShift sprint  ·  Space jump\nE interact  ·  F use item  ·  G move item\nL lock or unlock a door  ·  B build\nTab tablet  ·  Wheel change slot  ·  Esc pause", small);
        }

        void DrawTitlePage()
        {
            if (titlePage == 1) DrawTabletShell("Settings", 2, DrawSettingsBody);
            else DrawTabletShell("Controls", 2, DrawControlsBody);
        }

        bool Hover(Rect r)
            => r.Contains(GUIUtility.ScreenToGUIPoint(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)));

        GUIStyle[]? featureStyles;
        GUIStyle MakeStyleCached(int i)
        {
            if (featureStyles == null)
            {
                featureStyles = new GUIStyle[8];
                for (int k = 0; k < 8; k++) featureStyles[k] = MakeStyle(17, new Color(0.82f, 0.86f, 0.86f), TextAnchor.MiddleLeft);
            }
            return featureStyles[Mathf.Clamp(i, 0, 7)];
        }

        void DrawPanel(Rect r, GUIStyle style) => GUI.Box(r, GUIContent.none, style);

        // ------------------------------------------------------------------------------------
        // Tablet shell: bezel, screen, status bar, app tabs and a content rect for the app
        // ------------------------------------------------------------------------------------
        void DrawTabletShell(string appName, int tabMode, System.Action<Rect> body)
        {
            Fill(new Rect(0, 0, vw, VH), new Color(0.01f, 0.015f, 0.02f, 0.58f));
            Rect outer = new Rect((vw - TabletW) * 0.5f, (VH - TabletH) * 0.5f, TabletW, TabletH);
            DrawPanel(new Rect(outer.x + 8f, outer.y + 14f, outer.width, outer.height), tabletShadow);
            DrawPanel(outer, tabletBody);
            // front camera dot in the top bezel
            Fill(new Rect(outer.center.x - 5f, outer.y + 10f, 10f, 10f), new Color(0.02f, 0.025f, 0.03f));
            Fill(new Rect(outer.center.x - 2f, outer.y + 13f, 4f, 4f), new Color(0.08f, 0.12f, 0.22f));
            Rect scr = new Rect(outer.x + Bez, outer.y + Bez, outer.width - Bez * 2f, outer.height - Bez * 2f);
            DrawPanel(scr, tabletScreen);
            DrawTabletStatus(new Rect(scr.x + 24f, scr.y + 10f, scr.width - 48f, 32f), appName, tabMode);
            DrawTabletTabs(new Rect(scr.x + 16f, scr.y + 48f, scr.width - 32f, 48f), tabMode);
            Fill(new Rect(scr.x + 16f, scr.y + 104f, scr.width - 32f, 1.5f), new Color(1f, 1f, 1f, 0.08f));
            Rect content = new Rect(scr.x + 24f, scr.y + 116f, scr.width - 48f, scr.height - 130f);
            body(content);
        }

        void DrawTabletStatus(Rect r, string appName, int tabMode)
        {
            GUI.Label(new Rect(r.x, r.y, 560f, r.height), appName.ToUpperInvariant(), MakeStyle(19, Accent, TextAnchor.MiddleLeft, false, true));
            string mid = tabMode == 2 || !game.Started ? "VANLIFE TABLET" : $"DAY {game.Day}  ·  {game.FormatTime()}  ·  {game.WeatherName()}";
            GUI.Label(new Rect(r.x, r.y, r.width, r.height), mid, MakeStyle(16, Muted, TextAnchor.MiddleCenter, false, true));
            // signal bars and a battery icon on the right
            float by = r.y + (r.height - 18f) * 0.5f;
            for (int i = 0; i < 4; i++) Fill(new Rect(r.xMax - 110f + i * 8f, by + 18f - 5f - i * 4f, 5f, 5f + i * 4f), new Color(1f, 1f, 1f, i < 3 ? 0.75f : 0.25f));
            float bx = r.xMax - 62f;
            Fill(new Rect(bx, by, 52f, 18f), new Color(1f, 1f, 1f, 0.6f));
            Fill(new Rect(bx + 2f, by + 2f, 48f, 14f), new Color(0.05f, 0.07f, 0.09f, 1f));
            Fill(new Rect(bx + 4f, by + 4f, 35f, 10f), Good);
            Fill(new Rect(bx + 53f, by + 5f, 4f, 8f), new Color(1f, 1f, 1f, 0.6f));
        }

        void DrawTabletTabs(Rect r, int tabMode)
        {
            if (tabMode == 1)
            {
                // Pause: tablet home screen with three tabs.
                string[] names = { "Home", "Settings", "Controls" };
                for (int i = 0; i < names.Length; i++)
                    if (GUI.Button(new Rect(r.x + i * 198f, r.y, 190f, r.height), names[i], pausePage == i ? pillActive : pill)) pausePage = i;
                if (GUI.Button(new Rect(r.xMax - 190f, r.y, 190f, r.height), "Resume  [Esc]", tilePrimary)) { paused = false; UpdateCursor(); }
                return;
            }
            if (tabMode == 2)
            {
                if (GUI.Button(new Rect(r.x, r.y, 190f, r.height), "‹ Back  [Esc]", pill)) SetPage(true, 0);
                string[] names = { "Settings", "Controls" };
                for (int i = 0; i < 2; i++)
                    if (GUI.Button(new Rect(r.x + 198f + i * 198f, r.y, 190f, r.height), names[i], titlePage == i + 1 ? pillActive : pill)) SetPage(true, i + 1);
                return;
            }

            // In-game apps: switch directly with the tab row.
            if (GUI.Button(new Rect(r.x, r.y, 176f, r.height), "Backpack", invOpen ? pillActive : pill)) OpenTabletApp("backpack");
            if (GUI.Button(new Rect(r.x + 184f, r.y, 176f, r.height), "Build", buildCatalogOpen ? pillActive : pill)) OpenTabletApp("build");
            float tx = r.x + 368f;
            if (activeStorage != null) { if (GUI.Button(new Rect(tx, r.y, 176f, r.height), "Storage", pillActive)) OpenTabletApp("storage"); tx += 184f; }
            if (activeNpc != null) { if (GUI.Button(new Rect(tx, r.y, 176f, r.height), activeNpc.DisplayName, pillActive)) OpenTabletApp("villager"); tx += 184f; }
            if (restoreVehicle != null) { if (GUI.Button(new Rect(tx, r.y, 176f, r.height), "Restore", pillActive)) OpenTabletApp("restore"); tx += 184f; }
            if (GUI.Button(new Rect(r.xMax - 176f, r.y, 176f, r.height), "Close  [Esc]", pill)) { CloseAnyOpenPanel(); UpdateCursor(); }
        }

        // ------------------------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------------------------
        void DrawHud()
        {
            var p = game.Player; if (p == null) return;

            if (p.DamageFlash > 0.01f) Fill(new Rect(0, 0, vw, VH), new Color(0.75f, 0.05f, 0.03f, 0.26f * p.DamageFlash));

            // top-left time / weather panel, with the cash on hand
            DrawPanel(new Rect(24, 22, 340, 112), panelSoft);
            GUI.Label(new Rect(42, 32, 304, 34), $"DAY {game.Day}   ·   {game.FormatTime()}", h2);
            string cond = game.WeatherName();
            string note = game.IsNight ? "Night — cold and dangerous" : game.IsNearFire(p.transform.position) ? "Warmth: campfire" : "Valley daylight";
            GUI.Label(new Rect(42, 70, 308, 24), $"{cond}   ·   {note}", tiny);
            GUI.Label(new Rect(42, 94, 304, 26), $"CASH   ${game.Inventory.Count(ItemId.Cash)}", MakeStyle(17, Good, TextAnchor.MiddleLeft, false, true));

            // vitals
            DrawPanel(new Rect(24, 144, 340, 204), panelSoft);
            DrawBar(42, 162, "HEALTH", p.Health, new Color(0.9f, 0.28f, 0.25f));
            DrawBar(42, 192, "HUNGER", p.Hunger, new Color(0.95f, 0.58f, 0.22f));
            DrawBar(42, 222, "THIRST", p.Thirst, new Color(0.27f, 0.64f, 0.92f));
            DrawBar(42, 252, "STAMINA", p.Stamina, new Color(0.42f, 0.8f, 0.42f));
            DrawBar(42, 282, "ENERGY", p.Energy, new Color(0.93f, 0.8f, 0.3f));
            DrawBar(42, 312, "WARMTH", p.Warmth, new Color(0.92f, 0.46f, 0.35f));

            // quick controls, bottom-left: three short lines
            DrawPanel(new Rect(24, VH - 124, 596, 100), panelSoft);
            GUI.Label(new Rect(40, VH - 114, 564, 22), "WASD move · Shift sprint · Space jump · E interact · F use · G move · L lock", tiny);
            GUI.Label(new Rect(40, VH - 92, 564, 22), "Tab tablet · B build · Wheel/1-6 slot · R reload · X remove · F5/F9 save/load · Esc", tiny);
            var bld = game.Build;
            string line3 = bld != null && bld.IsBusy
                ? "Placing: LMB place · R / Wheel rotate · T free-form / grid · Shift = 15° · X demolish · Esc cancel"
                : p.Driving != null ? "Driving: W/S drive · A/D steer · Space brake · H rescue gear · E exit" : "Aim at a camper, RV, crate, chest, workbench or villager and press E.";
            GUI.Label(new Rect(40, VH - 70, 564, 22), line3, tiny);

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
                Rect r = new Rect((vw - w) * 0.5f, VH - 206, w, 46);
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
                string mode = b.FreeForm ? "FREE-FORM" : "GRID SNAP";
                if (b.IsMoving) { line1 = $"MOVING {def.Name.ToUpperInvariant()}    [LMB] Place    [R / Wheel] Rotate    [T] {mode}    [Esc / RMB] Cancel"; }
                else { line1 = $"PLACING {def.Name.ToUpperInvariant()}    [LMB] Place    [R / Wheel] Rotate    [T] {mode}    [Esc / RMB] Cancel"; }
                if (!b.GhostHasSurface) { line2 = b.GhostReason; color2 = Bad; }
                else if (!b.GhostValid) { line2 = b.GhostReason; color2 = Bad; }
                else if (b.IsMoving) { line2 = "Position is free.  Green cell = placed here."; color2 = Good; }
                else if (b.FreeForm) { line2 = def.IsStructural ? $"Cost: {def.CostText()}    ·    Stability {Mathf.RoundToInt(b.GhostStability)}%    ·    Free-form: stays where you aim, at any angle" : $"Cost: {def.CostText()}    ·    Free-form: stays where you aim, at any angle"; color2 = Good; }
                else if (def.IsStructural) { line2 = $"Cost: {def.CostText()}    ·    Stability {Mathf.RoundToInt(b.GhostStability)}%    ·    Snaps to the grid cell shown in green"; color2 = Good; }
                else { line2 = $"Cost: {def.CostText()}    ·    Position is free    ·    Snaps to the fine grid shown on the surface"; color2 = Good; }
                // Sits above the hotbar and its "Selected" line so the cost and reason stay readable.
                Rect r = new Rect((vw - 1080f) * 0.5f, VH - 272, 1080, 62);
                DrawPanel(r, panel);
                GUI.Label(new Rect(r.x + 20, r.y + 8, 1040, 24), line1, MakeStyle(17, Text, TextAnchor.MiddleCenter));
                GUI.Label(new Rect(r.x + 20, r.y + 33, 1040, 22), line2, MakeStyle(16, color2, TextAnchor.MiddleCenter));
            }

            // hotbar
            DrawHotbar(p);

            // Notifications are a small tablet-style feed panel under the vitals, not popups across the screen.
            // The newest line is on top; long lines wrap inside the 340 px column and older lines fade a little.
            NotePanelRect = new Rect(0f, 0f, 0f, 0f);
            float now = Time.unscaledTime;
            const float noteW = 340f, notePad = 12f, noteMaxH = 218f;
            float noteTextW = noteW - notePad * 2f;
            var vis = new List<Note>();
            for (int i = notes.Count - 1; i >= 0 && vis.Count < MaxNotes; i--)
            {
                if (notes[i].until - now <= 0f) continue;
                vis.Add(notes[i]);
            }
            if (vis.Count > 0)
            {
                // Measure first, so the panel takes only the room its lines need.
                GUIStyle ms = MakeStyle(15, Text, TextAnchor.UpperLeft, true);
                var heights = new float[vis.Count];
                float h = 14f;
                for (int i = 0; i < vis.Count; i++)
                {
                    heights[i] = Mathf.Max(21f, ms.CalcHeight(new GUIContent("› " + vis[i].text), noteTextW));
                    h += heights[i] + 3f;
                }
                h = Mathf.Min(h, noteMaxH);
                Rect pr = new Rect(24f, 356f, noteW, h);
                NotePanelRect = pr;
                DrawPanel(pr, panelSoft);
                float y = pr.y + 7f;
                for (int i = 0; i < vis.Count && y < pr.yMax - 8f; i++)
                {
                    var n = vis[i];
                    float alpha = Mathf.Clamp01((n.until - now) / 0.45f) * (i == 0 ? 1f : 0.86f);
                    GUIStyle ns = new GUIStyle(ms);
                    ns.normal.textColor = new Color(0.95f, 0.96f, 0.95f, alpha); ns.clipping = TextClipping.Clip;
                    GUI.Label(new Rect(pr.x + notePad, y, noteTextW, heights[i]), "› " + n.text, ns);
                    y += heights[i] + 3f;
                }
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
            const int count = InventorySystem.HotbarCount; float slotW = 104f, gap = 8f, total = count * slotW + (count - 1) * gap;
            float x0 = (vw - total) * 0.5f, y0 = VH - 116f;
            for (int i = 0; i < count; i++)
            {
                var slot = game.Inventory.Slots[i]; bool sel = i == game.Inventory.SelectedIndex;
                Rect r = new Rect(x0 + i * (slotW + gap), y0, slotW, 90f);
                DrawPanel(r, sel ? panel : panelSoft);
                if (sel) Fill(new Rect(r.x + 6, r.y + 3, slotW - 12, 3), Accent);
                GUI.Label(new Rect(r.x + 9, r.y + 8, 24, 22), (i + 1).ToString(), hotKey);
                if (slot.count > 0)
                {
                    var idef = ItemCatalog.Get(slot.item);
                    bool gun = WeaponCatalog.TryGet(slot.item, out WeaponDef wd) && wd.Gun;
                    Fill(new Rect(r.x + 14, r.y + 36, slotW - 28, 4), idef.UiColor);
                    GUI.Label(new Rect(r.x + 4, r.y + 43, slotW - 8, 20), HotbarName(idef.Name), hotbarName);
                    if (gun)
                    {
                        // Guns show loaded / spare rounds right on the slot: 2/24 means 2 loaded, 24 in the backpack.
                        int ld = p.LoadedRounds(wd), rs = game.Inventory.Count(wd.Ammo);
                        Color ac = ld > 0 ? Accent : (rs > 0 ? new Color(1f, 0.8f, 0.42f) : Bad);
                        GUI.Label(new Rect(r.x + 4, r.y + 63, slotW - 8, 20), ld + "/" + rs, MakeStyle(13, ac, TextAnchor.MiddleCenter, false, true));
                    }
                    else GUI.Label(new Rect(r.x + 6, r.y + 61, slotW - 12, 20), "x" + slot.count, MakeStyle(15, Accent, TextAnchor.MiddleCenter, false, true));
                }
                else GUI.Label(new Rect(r.x + 6, r.y + 42, slotW - 12, 24), "empty", MakeStyle(14, new Color(0.5f, 0.55f, 0.58f), TextAnchor.MiddleCenter));
            }
            var selected = game.Inventory.Selected;
            if (selected.count > 0)
            {
                var idef = ItemCatalog.Get(selected.item);
                bool placing = game.Build != null && game.Build.IsBusy;
                bool heldGun = WeaponCatalog.TryGet(selected.item, out WeaponDef held) && held.Gun;
                string extra = placing ? "  ·  placing..." : idef.Consumable ? "  ·  [F] Use"
                    : heldGun ? $"  ·  Fire [LMB] · Reload [R] · {p.LoadedRounds(held)}/{held.MagSize}+{game.Inventory.Count(held.Ammo)}"
                    : idef.Tool ? "  ·  [LMB] Swing / gather" : "";
                // Left aligned from the first slot, so the line never slides under the help panel on the left.
                GUI.Label(new Rect(x0, y0 - 28, total + 120, 24), $"{idef.Name}{extra}", MakeStyle(15, Text, TextAnchor.MiddleLeft, false, true));
            }
        }

        static string HotbarName(string n)
        {
            switch (n)
            {
                case "Purified Water": return "CleanWater";
                case "Cooked Meal": return "Hot Meal";
                case "Cooked Meat": return "Roast Meat";
                case "Shotgun Shells": return "Shells";
                case "Animal Hide": return "Hide";
                default: return n;
            }
        }

        // ------------------------------------------------------------------------------------
        // Tablet app: Build & Place
        // ------------------------------------------------------------------------------------
        void DrawBuildApp(Rect c)
        {
            GUI.Label(new Rect(c.x, c.y, 280f, 40f), "BUILD & PLACE", h1Build);
            GUI.Label(new Rect(c.x + 292f, c.y + 10f, c.width - 292f, 24f), "Pick an item, then aim at a surface and click to place it. Red rows need more materials.", tiny);

            int cats = PlaceableCatalog.CategoryNames.Length;
            float gap = 8f, tw = (c.width - (cats - 1) * gap) / cats, ty = c.y + 50f, th = 40f;
            for (int i = 0; i < cats; i++)
            {
                Rect tr = new Rect(c.x + i * (tw + gap), ty, tw, th);
                var cat = (PlaceCategory)i;
                if (GUI.Button(tr, PlaceableCatalog.CategoryNames[i], cat == catalogCategory ? tabPillActive : tabPill)) catalogCategory = cat;
            }

            var items = PlaceableCatalog.InCategory(catalogCategory);
            float listY = ty + th + 12f;
            float infoH = 62f, listH = c.y + c.height - listY - infoH - 8f;
            int cols = items.Count > 10 ? 3 : 2;
            int rows = Mathf.CeilToInt(items.Count / (float)cols);
            float rowH = Mathf.Clamp(listH / Mathf.Max(1, rows) - 6f, 34f, 62f);
            float colW = (c.width - (cols - 1) * 8f) / cols;
            string hovered = "";
            for (int i = 0; i < items.Count; i++)
            {
                var d = items[i];
                int col = i / rows, row = i % rows;
                Rect r = new Rect(c.x + col * (colW + 8f), listY + row * (rowH + 6f), colW, rowH);
                bool afford = game.Inventory.CanAfford(d.Costs);
                Color old = GUI.backgroundColor;
                if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                var content = new GUIContent(d.Name + "\n" + d.CostText(), d.Description + (afford ? "" : "  (missing materials)"));
                if (GUI.Button(r, content, rowH < 46f ? recipeBtn : itemBtn))
                {
                    CloseAnyOpenPanel();
                    game.Build.BeginPlacement(d);
                    return;
                }
                GUI.backgroundColor = old;
                if (Hover(r)) hovered = d.Description + (afford ? "" : "  (missing materials)");
            }

            Rect info = new Rect(c.x, c.y + c.height - infoH, c.width, infoH);
            DrawPanel(info, panelSoft);
            string hint = hovered != "" ? hovered : "Click an item, then aim at a surface and click to place it. Press B to open or close this app.";
            GUI.Label(new Rect(info.x + 16f, info.y + 8f, info.width - 32f, info.height - 16f), hint, small);
        }

        // ------------------------------------------------------------------------------------
        // Tablet app: Backpack and crafting
        // ------------------------------------------------------------------------------------
        static int RecipeGroup(RecipeDef r)
        {
            if (r.Output == ItemId.Ammo || r.Output == ItemId.Shells) return 1;
            WeaponCatalog.TryGet(r.Output, out WeaponDef wd);
            if (wd.Reach > 0f) return 1;
            return 2;
        }

        void DrawInventoryApp(Rect c)
        {
            var inv = game.Inventory;
            GUI.Label(new Rect(c.x, c.y, 240f, 40f), "BACKPACK", h1Build);
            int used = 0; foreach (var sl in inv.Slots) if (sl.count > 0) used++;
            GUI.Label(new Rect(c.x + 214f, c.y + 10f, 360f, 26f), $"{used} / {InventorySystem.SlotCount} slots  ·  hotbar = first 6", tiny);

            // left: 24 slots, 4 x 6
            float gx = c.x, gy = c.y + 52f, sw = 134f, sh = 66f, sg = 8f;
            for (int i = 0; i < InventorySystem.SlotCount; i++)
            {
                int col = i % 4, row = i / 4; var s = inv.Slots[i]; bool sel = i == inv.SelectedIndex;
                Rect r = new Rect(gx + col * (sw + sg), gy + row * (sh + sg), sw, sh);
                DrawPanel(r, sel ? panel : panelSoft);
                if (sel) Fill(new Rect(r.x + 6, r.y + 3, sw - 12, 3), Accent);
                if (Hover(r)) Fill(new Rect(r.x + 4, r.y + 4, sw - 8, sh - 8), new Color(1f, 1f, 1f, 0.07f));
                if (s.count > 0)
                {
                    var idef = ItemCatalog.Get(s.item);
                    Fill(new Rect(r.x + 10, r.y + 12, 6, sh - 22), idef.UiColor);
                    GUI.Label(new Rect(r.x + 24, r.y + 8, sw - 28, 24), idef.Name, MakeStyle(16, Text, TextAnchor.MiddleLeft, false, true));
                    string sub = s.count > 1 ? "x" + s.count : "";
                    if (WeaponCatalog.TryGet(s.item, out WeaponDef wid) && wid.Gun)
                    {
                        int ld = game.Player != null ? game.Player.LoadedRounds(wid) : 0;
                        string ammo = ld + "/" + inv.Count(wid.Ammo) + " rounds";
                        sub = sub.Length > 0 ? sub + "  ·  " + ammo : ammo;
                    }
                    GUI.Label(new Rect(r.x + 24, r.y + 36, sw - 28, 22), sub, MakeStyle(13, Accent, TextAnchor.MiddleLeft, false, true));
                }
                else GUI.Label(new Rect(r.x, r.y + 18, sw, 24), "empty", MakeStyle(14, new Color(0.42f, 0.47f, 0.5f), TextAnchor.MiddleCenter));
                // Click a slot: hotbar slots become selected, backpack slots swap with the selected hotbar slot.
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) SlotClicked(i);
            }

            // selected item help
            var selSlot = inv.Selected; Rect hr = new Rect(gx, gy + 6 * (sh + sg) + 10f, 4 * sw + 3 * sg, 104f);
            DrawPanel(hr, boxRound);
            if (selSlot.count > 0)
            {
                var idef = ItemCatalog.Get(selSlot.item); string hlp = idef.Description + (idef.Consumable ? "  Press [F] in the world to use it." : "");
                GUI.Label(new Rect(hr.x + 16, hr.y + 10, hr.width - 32, 24), idef.Name, h3);
                GUI.Label(new Rect(hr.x + 16, hr.y + 38, hr.width - 32, 58), hlp, small);
            }
            else GUI.Label(new Rect(hr.x + 16, hr.y + 34, hr.width - 32, 30), "Click a slot to select it. Click a backpack slot to swap it with the selected hotbar slot (or scroll the mouse wheel).", small);

            // right: crafting with filter chips
            float cx = c.x + 590f, cw = c.width - 590f, cy = c.y + 52f;
            GUI.Label(new Rect(cx, c.y, 240f, 40f), "CRAFTING", h1Build);
            string[] chips = { "All", "Weapons & Ammo", "Survival" };
            float[] chipW = { 74f, 176f, 116f };
            float chx = c.xMax - (chipW[0] + chipW[1] + chipW[2] + 16f);
            for (int i = 0; i < chips.Length; i++)
            {
                Rect cr = new Rect(chx, c.y + 4f, chipW[i], 34f);
                if (GUI.Button(cr, chips[i], craftFilter == i ? chipActive : chip)) craftFilter = i;
                chx += chipW[i] + 8f;
            }
            var shown = new List<RecipeDef>();
            foreach (var rc in RecipeCatalog.All) if (craftFilter == 0 || RecipeGroup(rc) == craftFilter) shown.Add(rc);
            int perCol = Mathf.CeilToInt(shown.Count / 2f);
            float colW = (cw - 8f) * 0.5f;
            string hoveredRecipe = "";
            for (int i = 0; i < shown.Count; i++)
            {
                var r = shown[i];
                bool afford = inv.CanAfford(r.Costs); bool blockAxe = r.Id == "axe" && inv.Count(ItemId.Axe) > 0;
                Color old = GUI.backgroundColor; if (!afford || blockAxe) GUI.backgroundColor = new Color(0.68f, 0.55f, 0.55f, 1f);
                int col = i / perCol, row = i % perCol;
                Rect br = new Rect(cx + col * (colW + 8f), cy + row * 62f, colW, 56f);
                string txt = $"<b>{r.Name}</b>   {r.CostText()}" + (blockAxe ? "  (owned)" : "");
                if (GUI.Button(br, txt, recipeBtn)) Craft(r);
                GUI.backgroundColor = old;
                if (Hover(br)) hoveredRecipe = r.Description + (afford ? "" : "  (missing materials)");
            }
            if (shown.Count == 0) GUI.Label(new Rect(cx, cy + 10f, cw, 30f), "No recipes in this filter.", small);
            Rect tip = new Rect(cx, gy + 6 * (sh + sg) + 10f, cw, 104f);
            DrawPanel(tip, boxRound);
            string craftHint = hoveredRecipe != "" ? hoveredRecipe : "Pick a filter to find weapons, ammo or survival items fast. Hover a recipe to read what it does. Building uses the same materials. Cook meat at a campfire or stove, and fill water bottles at a lake, barrel or water system.";
            GUI.Label(new Rect(tip.x + 14, tip.y + 9, tip.width - 28, 84), craftHint, tiny);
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
        // Tablet app: Storage
        // ------------------------------------------------------------------------------------
        void DrawStorageApp(Rect c)
        {
            var st = activeStorage; if (st == null) return;
            GUI.Label(new Rect(c.x, c.y, c.width, 40f), st.Def.Name.ToUpperInvariant(), h1Build);
            GUI.Label(new Rect(c.x, c.y + 42f, c.width, 24f), "Click [Take 1] to move one item into your backpack. Click [Store 1] to move one item into this container.", tiny);

            float colW = (c.width - 24f) * 0.5f, listY = c.y + 100f, listH = c.height - 100f - 74f;
            int maxRows = Mathf.Max(1, Mathf.FloorToInt((listH - 8f) / 37f));
            float lx = c.x, rx = c.x + colW + 24f;

            // Left: container contents
            GUI.Label(new Rect(lx, listY - 28f, colW, 22f), "IN THIS CONTAINER", h3);
            DrawPanel(new Rect(lx, listY - 4, colW, listH), boxRound);
            var stored = st.Storage;
            int shown = 0;
            for (int i = 0; i < stored.Count && shown < maxRows; i++)
            {
                if (stored[i].count <= 0) continue;
                Rect r = new Rect(lx + 8, listY + 4 + shown * 37f, colW - 16, 33f);
                Fill(r, new Color(1f, 1f, 1f, 0.04f));
                var idef = ItemCatalog.Get(stored[i].item);
                Fill(new Rect(r.x + 8, r.y + 9, 5, 15), idef.UiColor);
                GUI.Label(new Rect(r.x + 20, r.y + 4, colW - 210, 25), idef.Name, MakeStyle(17, Text, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(r.x + colW - 290, r.y + 4, 82, 25), "x" + stored[i].count, MakeStyle(16, Accent, TextAnchor.MiddleRight, false, true));
                if (GUI.Button(new Rect(r.x + colW - 200, r.y + 2, 112, 29), "Take 1", appBtn)) st.TakeOne(game.Inventory, i);
                shown++;
            }
            if (shown == 0) GUI.Label(new Rect(lx + 8, listY + 26, colW - 16, 28), "This container is empty.", MakeStyle(17, Muted, TextAnchor.MiddleCenter));

            // Right: backpack items
            GUI.Label(new Rect(rx, listY - 28f, colW, 22f), "IN YOUR BACKPACK", h3);
            DrawPanel(new Rect(rx, listY - 4, colW, listH), boxRound);
            int shownBag = 0;
            for (int i = 0; i < InventorySystem.SlotCount && shownBag < maxRows; i++)
            {
                var s = game.Inventory.Slots[i]; if (s.count <= 0) continue;
                Rect r = new Rect(rx + 8, listY + 4 + shownBag * 37f, colW - 16, 33f);
                Fill(r, new Color(1f, 1f, 1f, 0.04f));
                var idef = ItemCatalog.Get(s.item);
                Fill(new Rect(r.x + 8, r.y + 9, 5, 15), idef.UiColor);
                GUI.Label(new Rect(r.x + 20, r.y + 4, colW - 210, 25), idef.Name, MakeStyle(17, Text, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(r.x + colW - 290, r.y + 4, 82, 25), "x" + s.count, MakeStyle(16, Accent, TextAnchor.MiddleRight, false, true));
                if (GUI.Button(new Rect(r.x + colW - 200, r.y + 2, 112, 29), "Store 1", appBtn)) st.StoreOne(game.Inventory, s.item, 1);
                shownBag++;
            }
            if (shownBag == 0) GUI.Label(new Rect(rx + 8, listY + 26, colW - 16, 28), "Your backpack is empty.", MakeStyle(17, Muted, TextAnchor.MiddleCenter));

            float by = c.y + c.height - 56f;
            if (GUI.Button(new Rect(c.x, by, 270f, 46f), "Store Raw Materials", appBtnAccent)) st.StoreMaterials(game.Inventory);
            if (GUI.Button(new Rect(c.x + 286f, by, 240f, 46f), "Take Everything", appBtn)) st.TakeAll(game.Inventory);
            GUI.Label(new Rect(c.x + 546f, by + 4f, c.width - 546f, 40f), "Raw materials: Wood, Stone, Scrap, Electronics, Fiber, Cloth, Fuel, Herb.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Tablet app: Restore and upgrade a vehicle
        // ------------------------------------------------------------------------------------
        void DrawRestoreApp(Rect c)
        {
            var vh = restoreVehicle; if (vh == null) return;
            var inv = game.Inventory;
            GUI.Label(new Rect(c.x, c.y, 520f, 40f), vh.Def.Name.ToUpperInvariant(), h1Build);
            string status = vh.Restored ? "Restored and ready to drive. Add upgrades below." : $"Abandoned. Repair step {vh.RestoreStage + 1} of 3.";
            GUI.Label(new Rect(c.x + 360f, c.y + 10f, c.width - 360f, 24f), status, tiny);

            float rowW = c.width, cy = c.y + 52f;
            for (int i = 0; i < VehicleRestoreCatalog.Repairs.Length; i++)
            {
                var job = VehicleRestoreCatalog.Repairs[i];
                Rect r = new Rect(c.x, cy, rowW, 84f);
                bool done = i < vh.RestoreStage, current = i == vh.RestoreStage;
                DrawPanel(r, current ? boxRound : panelSoft);
                if (current) Fill(new Rect(r.x + 6, r.y + 3, rowW - 12, 3), Accent);
                Color titleCol = done ? Good : (current ? Text : Muted);
                GUI.Label(new Rect(r.x + 18, r.y + 8, rowW - 260, 26), $"{i + 1}. {job.Name}", MakeStyle(19, titleCol, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 34, rowW - 260, 20), job.Desc, tiny);
                Color costCol = done ? Muted : (current && !inv.CanAfford(job.Costs) ? Bad : Accent);
                GUI.Label(new Rect(r.x + 18, r.y + 56, rowW - 260, 20), "Cost: " + job.CostText(), MakeStyle(15, costCol, TextAnchor.MiddleLeft, false, true));
                if (done) GUI.Label(new Rect(r.x + rowW - 200, r.y + 24, 180, 36), "DONE", MakeStyle(18, Good, TextAnchor.MiddleCenter, false, true));
                else if (current)
                {
                    bool afford = inv.CanAfford(job.Costs);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 200, r.y + 20, 180, 44), "Repair", appBtnAccent)) { vh.TryRepair(inv, out string msg); game.Notify(msg); }
                    GUI.backgroundColor = old;
                }
                else GUI.Label(new Rect(r.x + rowW - 200, r.y + 24, 180, 36), "LOCKED", MakeStyle(17, Muted, TextAnchor.MiddleCenter, false, true));
                cy += 90f;
            }

            cy += 8f;
            GUI.Label(new Rect(c.x, cy, rowW, 26), "UPGRADES", h3);
            cy += 32f;
            for (int i = 0; i < VehicleRestoreCatalog.Upgrades.Length; i++)
            {
                var job = VehicleRestoreCatalog.Upgrades[i];
                Rect r = new Rect(c.x, cy, rowW, 74f);
                bool owned = vh.HasUpgrade(job.Flag);
                DrawPanel(r, boxRound);
                GUI.Label(new Rect(r.x + 18, r.y + 6, rowW - 260, 26), job.Name, MakeStyle(19, owned ? Good : Text, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 32, rowW - 260, 20), job.Desc, tiny);
                GUI.Label(new Rect(r.x + 18, r.y + 51, rowW - 260, 20), "Cost: " + job.CostText(), MakeStyle(15, owned ? Muted : Accent, TextAnchor.MiddleLeft, false, true));
                if (owned) GUI.Label(new Rect(r.x + rowW - 200, r.y + 19, 180, 36), "INSTALLED", MakeStyle(17, Good, TextAnchor.MiddleCenter, false, true));
                else if (!vh.Restored) GUI.Label(new Rect(r.x + rowW - 200, r.y + 13, 180, 48), "Restore the vehicle first", MakeStyle(14, Muted, TextAnchor.MiddleCenter, true));
                else
                {
                    bool afford = inv.CanAfford(job.Costs);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 200, r.y + 15, 180, 44), "Install", appBtnAccent)) { vh.TryUpgrade(job.Flag, inv, out string msg); game.Notify(msg); }
                    GUI.backgroundColor = old;
                }
                cy += 80f;
            }
            GUI.Label(new Rect(c.x, c.y + c.height - 24f, c.width, 22f), "Aim at an abandoned camper or RV and press [E] for this app. On a restored vehicle press [U] to come back for upgrades.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Tablet app: Villager talk window
        // ------------------------------------------------------------------------------------
        void DrawNpcApp(Rect c)
        {
            var npc = activeNpc; if (npc == null) return;
            var inv = game.Inventory;
            GUI.Label(new Rect(c.x, c.y, 520f, 40f), npc.DisplayName.ToUpperInvariant(), h1Build);
            GUI.Label(new Rect(c.x + 240f, c.y + 10f, c.width - 240f, 24f), npc.RoleName, tiny);
            DrawPanel(new Rect(c.x, c.y + 48f, c.width, 56f), boxRound);
            GUI.Label(new Rect(c.x + 16f, c.y + 54f, c.width - 32f, 44f), "\"" + npc.Greeting + "\"", MakeStyle(18, Text, TextAnchor.MiddleLeft, true));

            int offers = npc.HasOffers ? npc.OfferCosts.Length : 0;
            float rowX = c.x, rowW = c.width, cy = c.y + 120f;
            if (offers > 0)
            {
                GUI.Label(new Rect(rowX, cy, rowW, 26), "TRADES  ·  CASH  $" + inv.Count(ItemId.Cash), h3);
                cy += 32f;
                int cols = offers > 4 ? 2 : 1, perCol = Mathf.CeilToInt(offers / (float)cols);
                float colW = (rowW - (cols - 1) * 12f) / cols;
                for (int i = 0; i < offers; i++)
                {
                    int col = i / perCol, row = i % perCol;
                    Rect r = new Rect(rowX + col * (colW + 12f), cy + row * 78f, colW, 70f);
                    bool afford = npc.CanAffordOffer(i, inv);
                    DrawPanel(r, boxRound);
                    GUI.Label(new Rect(r.x + 18, r.y + 8, colW - 230, 26), npc.OfferText[i], MakeStyle(19, Text, TextAnchor.MiddleLeft, false, true));
                    GUI.Label(new Rect(r.x + 18, r.y + 36, colW - 230, 22),
                        "You give: " + NpcController.CostText(npc.OfferCosts[i]) + "     You get: " + NpcController.CostText(npc.OfferRewards[i]),
                        MakeStyle(15, afford ? Accent : Bad, TextAnchor.MiddleLeft, false, true));
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + colW - 190, r.y + 13, 172, 44), "Trade", appBtnAccent)) { npc.TryOffer(i, inv, out string msg); game.Notify(msg); }
                    GUI.backgroundColor = old;
                }
                cy += perCol * 78f + 4f;
            }

            if (npc.HasQuest)
            {
                cy += 6f;
                Rect r = new Rect(rowX, cy, rowW, 152f);
                DrawPanel(r, boxRound);
                if (npc.QuestDone) Fill(new Rect(r.x + 6, r.y + 3, rowW - 12, 3), Good);
                GUI.Label(new Rect(r.x + 18, r.y + 8, rowW - 240, 26), "REQUEST — " + npc.QuestTitle, MakeStyle(19, npc.QuestDone ? Good : Text, TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 38, rowW - 240, 40), npc.QuestDesc, MakeStyle(15, Muted, TextAnchor.UpperLeft, true));
                GUI.Label(new Rect(r.x + 18, r.y + 86, rowW - 240, 20), "Bring: " + NpcController.CostText(npc.QuestCosts), MakeStyle(15, npc.QuestDone ? Muted : (inv.CanAfford(npc.QuestCosts) ? Accent : Bad), TextAnchor.MiddleLeft, false, true));
                GUI.Label(new Rect(r.x + 18, r.y + 110, rowW - 240, 20), "Reward: " + NpcController.CostText(npc.QuestRewards) + (npc.QuestDone ? "  (paid)" : ""), MakeStyle(15, Muted, TextAnchor.MiddleLeft, false, true));
                if (npc.QuestDone) GUI.Label(new Rect(r.x + rowW - 200, r.y + 56, 180, 36), "DONE", MakeStyle(18, Good, TextAnchor.MiddleCenter, false, true));
                else
                {
                    bool afford = inv.CanAfford(npc.QuestCosts);
                    Color old = GUI.backgroundColor; if (!afford) GUI.backgroundColor = new Color(0.72f, 0.55f, 0.55f, 1f);
                    if (GUI.Button(new Rect(r.x + rowW - 200, r.y + 52, 180, 44), "Give items", appBtnAccent)) { npc.TryCompleteQuest(inv, out string msg); game.Notify(msg); }
                    GUI.backgroundColor = old;
                }
            }
            GUI.Label(new Rect(c.x, c.y + c.height - 24f, c.width, 22f), "Aim at a villager and press [E] to talk. Trades take materials from your backpack.", tiny);
        }

        // ------------------------------------------------------------------------------------
        // Pause tablet: home screen, Settings and Controls
        // ------------------------------------------------------------------------------------
        void DrawPauseTablet()
        {
            if (pausePage == 1) DrawTabletShell("Settings", 1, DrawSettingsBody);
            else if (pausePage == 2) DrawTabletShell("Controls", 1, DrawControlsBody);
            else DrawTabletShell("Home", 1, DrawPauseHome);
        }

        bool Tile(float x, float y, float w, float h, string title, string sub, bool primary)
        {
            Rect r = new Rect(x, y, w, h);
            bool clicked = GUI.Button(r, GUIContent.none, primary ? tilePrimary : tileBtn);
            GUI.Label(new Rect(x + 24f, y + 26f, w - 48f, 40f), title, MakeStyle(28, primary ? Color.white : Text, TextAnchor.MiddleLeft, false, true));
            GUI.Label(new Rect(x + 24f, y + 72f, w - 48f, 48f), sub, MakeStyle(16, primary ? new Color(1f, 0.94f, 0.82f) : Muted, TextAnchor.UpperLeft, true));
            return clicked;
        }

        void TileDisabled(float x, float y, float w, float h, string title, string sub)
        {
            Rect r = new Rect(x, y, w, h);
            DrawPanel(r, tileDisabled);
            GUI.Label(new Rect(x + 24f, y + 26f, w - 48f, 40f), title, MakeStyle(28, Muted, TextAnchor.MiddleLeft, false, true));
            GUI.Label(new Rect(x + 24f, y + 72f, w - 48f, 48f), sub, MakeStyle(16, Muted, TextAnchor.UpperLeft, true));
        }

        void DrawPauseHome(Rect c)
        {
            GUI.Label(new Rect(c.x, c.y, c.width, 50f), "PAUSED", big);
            var pl = game.Player;
            string vitals = pl != null ? $"Health {Mathf.RoundToInt(pl.Health)}  ·  Hunger {Mathf.RoundToInt(pl.Hunger)}  ·  Thirst {Mathf.RoundToInt(pl.Thirst)}  ·  Warmth {Mathf.RoundToInt(pl.Warmth)}" : "";
            GUI.Label(new Rect(c.x, c.y + 56f, c.width, 26f), vitals, MakeStyle(20, Muted, TextAnchor.MiddleLeft, false, true));
            GUI.Label(new Rect(c.x, c.y + 88f, c.width, 24f), "Your valley is waiting. Pick an app below. Esc resumes the game.", tiny);

            float gap = 16f, tw = (c.width - 2f * gap) / 3f, th = 160f;
            float gx = c.x, gy = c.y + 140f;
            if (Tile(gx, gy, tw, th, "Resume", "Back to the valley  ·  Esc", true)) { paused = false; UpdateCursor(); return; }
            if (Tile(gx + tw + gap, gy, tw, th, "Save Game", "Write your progress  ·  F5", false)) { if (game.SaveGame()) { savedNote = "Game saved."; savedNoteUntil = Time.unscaledTime + 3f; } }
            if (GameManager.HasSave)
            {
                if (Tile(gx + 2f * (tw + gap), gy, tw, th, "Load Game", "Return to your last save  ·  F9", false)) { game.LoadGame(); return; }
            }
            else TileDisabled(gx + 2f * (tw + gap), gy, tw, th, "Load Game", "No saved game yet");
            gy += th + gap;
            if (Tile(gx, gy, tw, th, "Settings", "Mouse, field of view and volume", false)) { pausePage = 1; return; }
            if (Tile(gx + tw + gap, gy, tw, th, "Controls", "Every key in one list", false)) { pausePage = 2; return; }
            if (Tile(gx + 2f * (tw + gap), gy, tw, th, "Quit to Title", "Back to the main menu", false)) { QuitToTitle(); return; }
            gy += th + gap;
            if (GUI.Button(new Rect(gx, gy, tw, 54f), "Quit Game", button)) Application.Quit();
            if (Time.unscaledTime < savedNoteUntil) GUI.Label(new Rect(gx + tw + gap, gy, c.width - tw - gap, 54f), savedNote, MakeStyle(20, Good, TextAnchor.MiddleLeft, false, true));
            else GUI.Label(new Rect(gx + tw + gap, gy, c.width - tw - gap, 54f), "The game also saves when you press F5 in the world.", tiny);
        }

        // ---- Shared Settings and Controls apps (used by the title screen and the pause tablet) ----
        void DrawSettingsBody(Rect c)
        {
            GUI.Label(new Rect(c.x, c.y, c.width, 40f), "SETTINGS", h1Build);
            GUI.Label(new Rect(c.x + 2f, c.y + 46f, c.width, 24f), "Changes apply at once and are saved for the next start.", tiny);

            float lx = c.x + 2f, lw = Mathf.Min(c.width - 4f, 980f), y = c.y + 96f;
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
            if (GUI.Button(new Rect(lx, y, 420f, 46), "Invert mouse Y:  " + (GameSettings.InvertY ? "ON" : "OFF"), appBtn)) { GameSettings.InvertY = !GameSettings.InvertY; GameSettings.Save(); }
            if (GUI.Button(new Rect(lx + 436f, y, 260f, 46), "Reset to defaults", appBtn)) { GameSettings.ResetToDefaults(); AudioListener.volume = GameSettings.Volume; GameSettings.Save(); }
        }

        void DrawControlsBody(Rect c)
        {
            GUI.Label(new Rect(c.x, c.y, c.width, 40f), "CONTROLS", h1Build);
            GUI.Label(new Rect(c.x + 2f, c.y + 46f, c.width, 24f), "Keyboard and mouse. The tablet opens with Tab, B, or when you interact with a crate, chest, workbench, vehicle or villager.", tiny);
            string[,] left =
            {
                { "W A S D", "Walk" }, { "Mouse", "Look around" }, { "Left Shift", "Sprint (uses stamina)" }, { "Space", "Jump. At a wall, vehicle or roof edge: climb up" },
                { "E", "Interact, doors, vehicles, restore a vehicle, talk to villagers" }, { "F", "Use the selected item (eat, drink, bandage)" },
                { "Mouse wheel", "Change the hotbar slot (skips empty slots)" }, { "1 - 6", "Select a hotbar slot directly" },
                { "Left mouse", "Swing the weapon, fire the gun, or place the ghost while building" }, { "R (holding a gun)", "Reload the gun from the rounds in your backpack" },
                { "G", "Move or rotate the furniture you aim at" }, { "X", "Remove the piece or item you aim at (50% refund)" },
            };
            string[,] right =
            {
                { "Tab or I", "Open or close the tablet (backpack and crafting)" }, { "B", "Open or close the tablet build app" },
                { "Esc", "Close the tablet, cancel placement, step back, or pause" }, { "L", "Lock or unlock a door you aim at" },
                { "U", "Open the tablet restore app for the vehicle you aim at" }, { "R / Wheel", "Rotate the ghost while placing (Shift = 15° steps)" },
                { "T (placing)", "Switch grid snap / free-form build: free-form keeps the piece where you aim, at any angle" }, { "F5 / F9", "Quick save / quick load" },
                { "W S / A D", "While driving: drive or reverse / steer" }, { "Space", "While driving: brake" },
                { "H (driving)", "Rescue gear: winch the vehicle to open ground (3 uses)" }, { "Right mouse", "Cancel placement" },
            };
            float colW = (c.width - 60f) * 0.5f, y0 = c.y + 92f;
            for (int i = 0; i < left.GetLength(0); i++) DrawControlRow(c.x + 2, y0 + i * 46f, colW, left[i, 0], left[i, 1]);
            for (int i = 0; i < right.GetLength(0); i++) DrawControlRow(c.x + 46 + colW, y0 + i * 46f, colW, right[i, 0], right[i, 1]);
        }

        void DrawControlRow(float x, float y, float w, string key, string what)
        {
            DrawPanel(new Rect(x, y, 140, 38), boxRound);
            GUI.Label(new Rect(x + 4, y, 132, 38), key, MakeStyle(15, Accent, TextAnchor.MiddleCenter, false, true));
            GUI.Label(new Rect(x + 150, y, w - 150, 44), what, MakeStyle(16, Text, TextAnchor.MiddleLeft, true));
        }
    }
}
