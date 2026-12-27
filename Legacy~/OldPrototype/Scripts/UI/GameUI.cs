using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vanlife
{
    public class GameUI : MonoBehaviour
    {
        Game g;
        Canvas canvas;
        RectTransform root;
        Text promptText, infoText, msgText, driveText, buildText;
        Image[] bars = new Image[5];
        Text[] barVals = new Text[5];
        static readonly string[] statNames = { "Health", "Hunger", "Thirst", "Warmth", "Stamina" };

        RectTransform helpPanel, invPanel, craftPanel, vanPanel, dialogPanel, deadPanel;
        RectTransform invContent, invVanContent, craftContent, vanContent;
        Text dialogName, dialogText, invBagHeader, invVanHeader;
        bool helpOpen, invOpen, craftOpen, vanOpen, dialogOpen, deadOpen;

        List<string> msgs = new List<string>();
        float msgTime;

        public bool AnyOpen { get { return helpOpen || invOpen || craftOpen || vanOpen || dialogOpen || deadOpen; } }

        void Awake()
        {
            g = Game.I;
            BuildCanvas();
            BuildHud();
            BuildPanels();
            UpdateCursor();
        }

        public void SetGame(Game game) { g = game; }

        // ---------- Build ----------
        void BuildCanvas()
        {
            var go = new GameObject("UI");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            root = go.GetComponent<RectTransform>();
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        void BuildHud()
        {
            UIF.Img(root, "Crosshair", new Color(1f, 1f, 1f, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3f, -3f), new Vector2(3f, 3f));

            UIF.Img(root, "StatsBg", new Color(0f, 0f, 0f, 0.38f), Vector2.zero, Vector2.zero, new Vector2(18f, 18f), new Vector2(382f, 198f));
            Color[] cols = { new Color(0.9f, 0.25f, 0.25f), new Color(0.95f, 0.65f, 0.2f), new Color(0.25f, 0.6f, 0.95f), new Color(0.95f, 0.5f, 0.2f), new Color(0.35f, 0.85f, 0.4f) };
            for (int i = 0; i < 5; i++)
            {
                float rb = 198f - 12f - (i + 1) * 34f;
                UIF.Txt(root, "StatName" + i, statNames[i], 18, TextAnchor.MiddleLeft, Color.white, Vector2.zero, Vector2.zero, new Vector2(28f, rb), new Vector2(118f, rb + 30f));
                Image bg = UIF.Img(root, "BarBg" + i, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.zero, new Vector2(120f, rb + 7f), new Vector2(300f, rb + 23f));
                Image fill = UIF.Img(bg.transform, "Fill", cols[i], Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 1f;
                bars[i] = fill;
                barVals[i] = UIF.Txt(root, "StatVal" + i, "100", 18, TextAnchor.MiddleLeft, Color.white, Vector2.zero, Vector2.zero, new Vector2(308f, rb), new Vector2(372f, rb + 30f));
            }

            infoText = UIF.Txt(root, "Info", "", 22, TextAnchor.UpperRight, Color.white, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-470f, -100f), new Vector2(-20f, -20f));
            promptText = UIF.Txt(root, "Prompt", "", 25, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500f, -120f), new Vector2(500f, -76f));
            msgText = UIF.Txt(root, "Messages", "", 22, TextAnchor.LowerCenter, Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-650f, 200f), new Vector2(650f, 330f));
            driveText = UIF.Txt(root, "Drive", "", 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-460f, 24f), new Vector2(460f, 84f));
            buildText = UIF.Txt(root, "BuildHint", "", 22, TextAnchor.MiddleCenter, new Color(0.8f, 1f, 0.8f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-520f, -152f), new Vector2(520f, -110f));
        }

        RectTransform Panel(string name, float w, float h, Color bg)
        {
            RectTransform rt = UIF.NewRect(name, root);
            UIF.Anchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-w * 0.5f, -h * 0.5f), new Vector2(w * 0.5f, h * 0.5f));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = true;
            return rt;
        }

        Text Title(RectTransform panel, string text)
        {
            return UIF.Txt(panel, "Title", text, 30, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(0f, -12f));
        }

        void BuildPanels()
        {
            Color bg = new Color(0.06f, 0.08f, 0.11f, 0.94f);

            // --- Help ---
            helpPanel = Panel("HelpPanel", 1000f, 620f, bg);
            Title(helpPanel, "VAN LIFE - HOW TO PLAY");
            Text body = UIF.Txt(helpPanel, "Body",
                "CONTROLS\n" +
                "WASD move  |  Shift run  |  Space jump  |  Mouse look\n" +
                "E interact, talk, get in or out of the van\n" +
                "Tab backpack and van storage  |  C crafting  |  V van workshop (near the van)\n" +
                "B build mode (cabin)  |  F5 save  |  F9 load  |  Esc close panels\n" +
                "\nHOW TO PLAY\n" +
                "1. Take the supply crate at the camp. Then find 5 wrecks on the road loop.\n" +
                "2. Wrecks hold van parts (Battery, Tires, Radiator, Engine Part), Scrap and Fuel Cans.\n" +
                "3. Go to the van and press V. Install the 4 parts. Add fuel and coolant.\n" +
                "4. Press E at the van door to drive. W/S throttle, A/D steer, Space handbrake.\n" +
                "5. Gather wood and scrap. Boil dirty water and cook meat with C.\n" +
                "6. Eat, drink and stay warm. At night sleep in the van after you build a bed.\n" +
                "7. Build your own cabin anywhere with B. Craft kits from wood first.\n" +
                "Watch Health, Hunger, Thirst, Warmth and Stamina (bottom left).",
                21, TextAnchor.UpperLeft, Color.white, Vector2.zero, Vector2.one, new Vector2(42f, 86f), new Vector2(-42f, -68f));
            body.lineSpacing = 1.15f;
            UIF.Btn(helpPanel, "Close (Esc)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 22f), new Vector2(110f, 68f), CloseAll);
            helpPanel.gameObject.SetActive(false);

            // --- Inventory ---
            invPanel = Panel("InvPanel", 1140f, 800f, bg);
            Title(invPanel, "BACKPACK AND VAN STORAGE");
            invBagHeader = UIF.Txt(invPanel, "BagHead", "BACKPACK", 20, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.5f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(30f, -98f), new Vector2(-10f, -64f));
            invVanHeader = UIF.Txt(invPanel, "VanHead", "VAN STORAGE", 20, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(10f, -98f), new Vector2(-30f, -64f));
            invContent = UIF.NewRect("InvContent", invPanel);
            UIF.Anchor(invContent, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(30f, 22f), new Vector2(-10f, -102f));
            invVanContent = UIF.NewRect("InvVanContent", invPanel);
            UIF.Anchor(invVanContent, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(10f, 22f), new Vector2(-30f, -102f));
            invPanel.gameObject.SetActive(false);

            // --- Craft ---
            craftPanel = Panel("CraftPanel", 840f, 800f, bg);
            Title(craftPanel, "CRAFTING");
            craftContent = UIF.NewRect("CraftContent", craftPanel);
            UIF.Anchor(craftContent, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(30f, 22f), new Vector2(-30f, -100f));
            craftPanel.gameObject.SetActive(false);

            // --- Van workshop ---
            vanPanel = Panel("VanPanel", 960f, 740f, bg);
            Title(vanPanel, "VAN WORKSHOP");
            vanContent = UIF.NewRect("VanContent", vanPanel);
            UIF.Anchor(vanContent, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(30f, 58f), new Vector2(-30f, -100f));
            UIF.Txt(vanPanel, "VanHint", "Install needs the part item. Repair needs Scrap and Duct Tape. Parts are in the road wrecks.", 17, TextAnchor.MiddleCenter, new Color(0.75f, 0.8f, 0.85f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 14f), new Vector2(-10f, 50f));
            vanPanel.gameObject.SetActive(false);

            // --- Dialog ---
            dialogPanel = UIF.NewRect("DialogPanel", root);
            UIF.Anchor(dialogPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-430f, 210f), new Vector2(430f, 520f));
            var di = dialogPanel.gameObject.AddComponent<Image>();
            di.color = bg;
            di.raycastTarget = true;
            dialogName = UIF.Txt(dialogPanel, "Name", "", 27, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.5f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -56f), new Vector2(-28f, -10f));
            dialogText = UIF.Txt(dialogPanel, "Text", "", 23, TextAnchor.UpperLeft, Color.white, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(28f, 76f), new Vector2(-28f, -62f));
            dialogText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIF.Btn(dialogPanel, "Close (Esc)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-100f, 16f), new Vector2(100f, 60f), CloseAll);
            dialogPanel.gameObject.SetActive(false);

            // --- Dead ---
            deadPanel = UIF.NewRect("DeadPanel", root);
            UIF.Anchor(deadPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dimg = deadPanel.gameObject.AddComponent<Image>();
            dimg.color = new Color(0f, 0f, 0f, 0.8f);
            dimg.raycastTarget = true;
            UIF.Txt(deadPanel, "DeadTitle", "YOU COLLAPSED", 56, TextAnchor.MiddleCenter, new Color(0.95f, 0.35f, 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500f, 20f), new Vector2(500f, 100f));
            UIF.Txt(deadPanel, "DeadSub", "Hunger, thirst and cold can kill. Your van and camp stay where they are.", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-600f, -50f), new Vector2(600f, 0f));
            UIF.Btn(deadPanel, "Respawn at camp", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-140f, -140f), new Vector2(140f, -86f), () => g.Respawn(), 22);
            deadPanel.gameObject.SetActive(false);
        }

        // ---------- Open / close ----------
        void UpdateCursor()
        {
            bool open = AnyOpen;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        public void CloseAll()
        {
            helpOpen = invOpen = craftOpen = vanOpen = dialogOpen = false;
            if (helpPanel != null) helpPanel.gameObject.SetActive(false);
            if (invPanel != null) invPanel.gameObject.SetActive(false);
            if (craftPanel != null) craftPanel.gameObject.SetActive(false);
            if (vanPanel != null) vanPanel.gameObject.SetActive(false);
            if (dialogPanel != null) dialogPanel.gameObject.SetActive(false);
            UpdateCursor();
        }

        public void ShowHelpOnStart()
        {
            CloseAll();
            helpOpen = true;
            helpPanel.gameObject.SetActive(true);
            UpdateCursor();
        }

        public void ToggleHelp()
        {
            bool want = !helpOpen;
            CloseAll();
            if (want) { helpOpen = true; helpPanel.gameObject.SetActive(true); }
            UpdateCursor();
        }

        public void ToggleInventory()
        {
            bool want = !invOpen;
            CloseAll();
            if (want) { invOpen = true; invPanel.gameObject.SetActive(true); RefreshInventory(); }
            UpdateCursor();
        }

        public void ToggleCraft()
        {
            bool want = !craftOpen;
            CloseAll();
            if (want) { craftOpen = true; craftPanel.gameObject.SetActive(true); RefreshCraft(); }
            UpdateCursor();
        }

        public void ToggleVan()
        {
            bool want = !vanOpen;
            CloseAll();
            if (want) { vanOpen = true; vanPanel.gameObject.SetActive(true); RefreshWorkshop(); }
            UpdateCursor();
        }

        public void ShowDialog(string name, string text)
        {
            CloseAll();
            dialogOpen = true;
            dialogName.text = name;
            dialogText.text = text;
            dialogPanel.gameObject.SetActive(true);
            UpdateCursor();
        }

        public void ShowDead(bool show)
        {
            CloseAll();
            deadOpen = show;
            deadPanel.gameObject.SetActive(show);
            UpdateCursor();
        }

        // ---------- Refresh ----------
        void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        RectTransform MakeRow(Transform content, int index, float h)
        {
            RectTransform rt = UIF.NewRect("Row" + index, content);
            UIF.Anchor(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -h * (index + 1)), new Vector2(0f, -h * index));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, index % 2 == 0 ? 0.06f : 0.02f);
            img.raycastTarget = false;
            return rt;
        }

        public void RefreshInventoryIfOpen() { if (invOpen) RefreshInventory(); }
        public void RefreshCraftIfOpen() { if (craftOpen) RefreshCraft(); }
        public void RefreshWorkshopIfOpen() { if (vanOpen) RefreshWorkshop(); }

        public void RefreshAll()
        {
            RefreshInventoryIfOpen();
            RefreshCraftIfOpen();
            RefreshWorkshopIfOpen();
        }

        void RefreshInventory()
        {
            if (g == null || invContent == null) return;
            ClearChildren(invContent);
            ClearChildren(invVanContent);
            invBagHeader.text = "BACKPACK  (" + g.inventory.Total() + " / " + g.inventory.capacity + ")";
            invVanHeader.text = "VAN STORAGE  (" + g.van.storage.Total() + " / " + g.van.storage.capacity + ")";

            for (int i = 0; i < g.inventory.stacks.Count; i++)
            {
                Stack s = g.inventory.stacks[i];
                RectTransform row = MakeRow(invContent, i, 32f);
                bool usable = Items.Get(s.id).usable;
                UIF.Txt(row, "Name", Items.Name(s.id) + " x" + s.count, 19, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(usable ? 0.46f : 0.64f, 1f), new Vector2(8f, 0f), Vector2.zero);
                if (usable)
                {
                    ItemId id = s.id;
                    UIF.Btn(row, "Use", new Vector2(0.47f, 0f), new Vector2(0.63f, 1f), new Vector2(0f, 4f), new Vector2(-4f, -4f), () => g.UseItem(id), 16);
                }
                ItemId mid = s.id;
                UIF.Btn(row, "> Van", new Vector2(0.66f, 0f), new Vector2(0.86f, 1f), new Vector2(0f, 4f), new Vector2(-4f, -4f), () => g.MoveItem(mid, true), 16);
            }
            for (int i = 0; i < g.van.storage.stacks.Count; i++)
            {
                Stack s = g.van.storage.stacks[i];
                RectTransform row = MakeRow(invVanContent, i, 32f);
                UIF.Txt(row, "Name", Items.Name(s.id) + " x" + s.count, 19, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(0.64f, 1f), new Vector2(8f, 0f), Vector2.zero);
                ItemId mid = s.id;
                UIF.Btn(row, "< Bag", new Vector2(0.66f, 0f), new Vector2(0.86f, 1f), new Vector2(0f, 4f), new Vector2(-4f, -4f), () => g.MoveItem(mid, false), 16);
            }
        }

        public string RecipeText(Recipe r)
        {
            string s = r.name + ": ";
            for (int i = 0; i < r.inputs.Length; i++)
            {
                if (i > 0) s += " + ";
                s += Items.Name(r.inputs[i]) + " x" + r.counts[i];
            }
            return s;
        }

        void RefreshCraft()
        {
            if (g == null || craftContent == null) return;
            ClearChildren(craftContent);
            for (int i = 0; i < g.recipes.Count; i++)
            {
                int idx = i;
                Recipe r = g.recipes[i];
                RectTransform row = MakeRow(craftContent, i, 46f);
                UIF.Txt(row, "Name", RecipeText(r), 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(0.72f, 1f), new Vector2(10f, 0f), Vector2.zero);
                UIF.Btn(row, "Craft", new Vector2(0.74f, 0f), new Vector2(0.98f, 1f), new Vector2(0f, 7f), new Vector2(-4f, -7f), () => g.Craft(idx), 17);
            }
        }

        void RefreshWorkshop()
        {
            if (g == null || vanContent == null) return;
            ClearChildren(vanContent);
            VanController v = g.van;
            int row = 0;
            for (int p = 0; p < 4; p++)
            {
                int pp = p;
                bool inst = v.installed[p];
                float cond = v.condition[p];
                string label = VanController.PartNames[p] + ":  " + (inst ? "installed, condition " + Mathf.RoundToInt(cond) + "%" : "missing  (needs " + Items.Name(VanController.PartItem(p)) + ")");
                string btn = !inst ? "Install" : (cond < 99.5f ? "Repair" : "OK");
                AddWorkshopRow(row++, label, btn, () => { if (!v.installed[pp]) v.Install(pp); else v.Repair(pp); });
            }
            AddWorkshopRow(row++, "Fuel:  " + v.fuel.ToString("0.0") + " / " + VanController.Tank.ToString("0") + " L", "Add Fuel Can", () => v.AddFuel());
            AddWorkshopRow(row++, "Coolant:  " + Mathf.RoundToInt(v.coolant) + "%", "Add Water Bottle", () => v.AddCoolant());
            AddWorkshopRow(row++, "Bed:  " + (v.hasBed ? "built" : "not built  (5 Wood + 3 Cloth)"), v.hasBed ? "Built" : "Build Bed", () => v.InstallInterior(0));
            AddWorkshopRow(row++, "Kitchen:  " + (v.hasKitchen ? "built" : "not built  (5 Wood + 4 Scrap)"), v.hasKitchen ? "Built" : "Build Kitchen", () => v.InstallInterior(1));
        }

        void AddWorkshopRow(int index, string label, string btn, UnityEngine.Events.UnityAction action)
        {
            RectTransform row = MakeRow(vanContent, index, 46f);
            UIF.Txt(row, "Name", label, 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(10f, 0f), Vector2.zero);
            UIF.Btn(row, btn, new Vector2(0.70f, 0f), new Vector2(0.98f, 1f), new Vector2(0f, 7f), new Vector2(-4f, -7f), action, 17);
        }

        // ---------- HUD ----------
        public void Message(string m)
        {
            if (string.IsNullOrEmpty(m)) return;
            msgs.Add(m);
            while (msgs.Count > 3) msgs.RemoveAt(0);
            msgTime = Time.unscaledTime;
        }

        public void SetPrompt(string s)
        {
            if (promptText != null) promptText.text = s ?? "";
        }

        void Update()
        {
            if (g == null) g = Game.I;
            if (g == null) return;

            if (Input.GetKeyDown(KeyCode.Escape) && AnyOpen && !deadOpen) CloseAll();
            if (AnyOpen && !dialogOpen && !deadOpen)
            {
                if (Input.GetKeyDown(KeyCode.F1)) ToggleHelp();
                else if (Input.GetKeyDown(KeyCode.Tab)) ToggleInventory();
                else if (Input.GetKeyDown(KeyCode.C)) ToggleCraft();
                else if (Input.GetKeyDown(KeyCode.V)) ToggleVan();
            }

            UpdateHud();
        }

        void UpdateHud()
        {
            if (g.survival == null || g.clock == null) return;
            var s = g.survival;
            float[] vals = { s.health, s.hunger, s.thirst, s.warmth, s.stamina };
            for (int i = 0; i < 5; i++)
            {
                bars[i].fillAmount = Mathf.Clamp01(vals[i] / 100f);
                barVals[i].text = Mathf.RoundToInt(vals[i]).ToString();
            }
            infoText.text = g.clock.TimeString + "\n" + g.clock.SeasonName + "  |  " + g.clock.weather + "\n" + Mathf.RoundToInt(g.clock.Temperature) + " C";

            string prompt = "";
            if (!AnyOpen && g.player != null && !g.player.driving && g.player.focus != null) prompt = "[E] " + g.player.focus.Prompt;
            promptText.text = prompt;

            // messages
            if (msgs.Count > 0 && Time.unscaledTime - msgTime < 5f)
            {
                float a = Mathf.Clamp01((5f - (Time.unscaledTime - msgTime)) / 1f);
                msgText.text = string.Join("\n", msgs);
                msgText.color = new Color(1f, 1f, 1f, a);
            }
            else msgText.text = "";

            // drive hud
            if (g.player != null && g.player.driving && g.van != null)
            {
                VanController v = g.van;
                string d = "Speed " + Mathf.RoundToInt(v.SpeedKmh) + " km/h   Fuel " + v.fuel.ToString("0.0") + " L   Heat " + Mathf.RoundToInt(v.heat) + " C   Coolant " + Mathf.RoundToInt(v.coolant) + "%";
                if (v.stalled) d += "\nENGINE OVERHEATED - STOP AND WAIT";
                else if (v.fuel <= 0.01f) d += "\nOUT OF FUEL";
                driveText.text = d;
            }
            else driveText.text = "";

            // build hint
            if (g.build != null && g.build.active && !AnyOpen)
                buildText.text = "BUILD MODE: " + BuildSystem.PieceNames[g.build.pieceType] + " (" + Items.Name(BuildSystem.PieceKits[g.build.pieceType]) + ")   |   LMB place   R rotate   Wheel change   B exit";
            else buildText.text = "";
        }
    }
}
