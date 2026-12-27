using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Vanlife
{
    /// <summary>First-person movement, mouse look, survival stats, gathering, combat and interaction.</summary>
    public class PlayerController : MonoBehaviour
    {
        public GameManager game = null!;
        public CharacterController CC = null!;
        public Camera Cam = null!;
        public Transform CamPivot = null!;
        public InventorySystem Inventory => game.Inventory;

        public float Yaw;
        public float Pitch;
        public float Health = 100f, Hunger = 86f, Thirst = 82f, Stamina = 100f, Energy = 82f, Warmth = 92f;
        public bool IsDead;
        public bool IsSwimming;
        public VehicleHome? Driving;
        public string PromptText = "";
        public string TargetHint = "";
        public float DamageFlash;

        float verticalVel;
        float bobTimer;
        float staminaDelay;
        float attackCooldown;
        float interactCooldown;
        float lastDamageTime = -99f;
        float swimDelay;
        Transform?[] viewWeapons = new Transform?[8];   // 0 axe, 1 spear, 2 machete, 3 club, 4 pistol, 5 revolver, 6 rifle, 7 shotgun
        Transform?[] viewFlashes = new Transform?[8];
        readonly int[] gunLoaded = new int[8];   // rounds loaded in each gun, by weapon Style
        float swingT, flashT, reloadT;
        bool shelteredNow;

        /// <summary>True while the player stands under a roof or inside a building or vehicle.</summary>
        public bool IsSheltered => shelteredNow;
        InteractableBase? targetInteractable;
        PlacedObject? targetPlaced;
        VehicleHome? targetVehicle;
        NpcController? targetNpc;
        bool climbing;
        float climbT, climbCooldown;
        Vector3 climbFrom, climbTo;
        const float ClimbTime = 0.42f, ClimbMax = 3.9f;
        const float DayLengthSeconds = 720f;

        public Vector3 EyePosition => Cam != null ? Cam.transform.position : transform.position + Vector3.up * 1.62f;

        public void Setup(GameManager gm)
        {
            game = gm;
            gameObject.name = "Player";
            CC = gameObject.AddComponent<CharacterController>();
            CC.height = 1.8f; CC.radius = 0.3f; CC.center = new Vector3(0, 0.9f, 0); CC.stepOffset = 0.42f; CC.slopeLimit = 46f; CC.skinWidth = 0.04f; CC.minMoveDistance = 0f;

            CamPivot = new GameObject("CameraPivot").transform;
            CamPivot.SetParent(transform, false); CamPivot.localPosition = new Vector3(0, 1.62f, 0);

            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(CamPivot, false);
            camGo.tag = "MainCamera";
            Cam = camGo.AddComponent<Camera>();
            Cam.fieldOfView = GameSettings.FieldOfView; Cam.nearClipPlane = 0.06f; Cam.farClipPlane = 420f;
            Cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = Cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;

            BuildViewWeapons();
        }

        /// <summary>First-person view models for each weapon. Only the selected weapon is shown.</summary>
        void BuildViewWeapons()
        {
            // 0: Stone Axe
            var axe = new GameObject("ViewAxe").transform;
            axe.SetParent(Cam.transform, false);
            axe.localPosition = new Vector3(0.33f, -0.32f, 0.55f);
            axe.localRotation = Quaternion.Euler(-18f, -28f, 12f);
            axe.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(axe, "Handle", new Vector3(0, 0.03f, 0), new Vector3(0.04f, 0.52f, 0.045f), 0.016f, AssetLibrary.WoodTrim, default, false);
            VisualFactory.Round(axe, "Grip", new Vector3(0, -0.12f, 0), new Vector3(0.046f, 0.2f, 0.051f), 0.018f, AssetLibrary.FabricDark, default, false);
            VisualFactory.Round(axe, "Head", new Vector3(-0.075f, 0.27f, 0), new Vector3(0.21f, 0.12f, 0.06f), 0.022f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(axe, "Blade", new Vector3(-0.165f, 0.255f, 0), new Vector3(0.1f, 0.17f, 0.035f), 0.015f, AssetLibrary.Chrome, new Vector3(0, 0, 8f), false);
            VisualFactory.Round(axe, "Back", new Vector3(0.035f, 0.27f, 0), new Vector3(0.075f, 0.1f, 0.065f), 0.02f, AssetLibrary.MetalDark, default, false);
            viewWeapons[0] = axe;

            // 1: Stone Spear: a long shaft that reaches forward from the lower right corner
            var spear = new GameObject("ViewSpear").transform;
            spear.SetParent(Cam.transform, false);
            spear.localPosition = new Vector3(0.3f, -0.36f, 0.62f);
            spear.localRotation = Quaternion.Euler(72f, -14f, 8f);
            spear.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(spear, "Shaft", new Vector3(0f, 0.55f, 0f), new Vector3(0.036f, 1.8f, 0.036f), 0.015f, AssetLibrary.WoodTrim, default, false);
            VisualFactory.Round(spear, "ShaftLow", new Vector3(0f, -0.1f, 0f), new Vector3(0.044f, 0.36f, 0.044f), 0.018f, AssetLibrary.FabricDark, default, false);
            VisualFactory.Round(spear, "Bind", new Vector3(0f, 1.36f, 0f), new Vector3(0.06f, 0.13f, 0.06f), 0.022f, AssetLibrary.FabricDark, default, false);
            VisualFactory.Round(spear, "Point", new Vector3(0f, 1.5f, 0f), new Vector3(0.08f, 0.24f, 0.05f), 0.02f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(spear, "Tip", new Vector3(0f, 1.65f, 0f), new Vector3(0.03f, 0.1f, 0.028f), 0.012f, AssetLibrary.Chrome, default, false);
            viewWeapons[1] = spear;

            // 2: Scrap Machete
            var machete = new GameObject("ViewMachete").transform;
            machete.SetParent(Cam.transform, false);
            machete.localPosition = new Vector3(0.33f, -0.32f, 0.55f);
            machete.localRotation = Quaternion.Euler(-18f, -28f, 12f);
            machete.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(machete, "Grip", new Vector3(0, -0.02f, 0), new Vector3(0.045f, 0.22f, 0.05f), 0.018f, AssetLibrary.WoodDark, default, false);
            VisualFactory.Round(machete, "Guard", new Vector3(0, 0.1f, 0), new Vector3(0.11f, 0.035f, 0.06f), 0.014f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(machete, "Blade", new Vector3(0.01f, 0.36f, 0), new Vector3(0.085f, 0.52f, 0.02f), 0.008f, AssetLibrary.Chrome, default, false);
            VisualFactory.Round(machete, "BladeTip", new Vector3(0.035f, 0.63f, 0), new Vector3(0.05f, 0.12f, 0.02f), 0.008f, AssetLibrary.MetalLight, new Vector3(0, 0, -18f), false);
            viewWeapons[2] = machete;

            // 3: Stone Club
            var club = new GameObject("ViewClub").transform;
            club.SetParent(Cam.transform, false);
            club.localPosition = new Vector3(0.34f, -0.33f, 0.55f);
            club.localRotation = Quaternion.Euler(-18f, -28f, 12f);
            club.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(club, "Handle", new Vector3(0, -0.02f, 0), new Vector3(0.05f, 0.4f, 0.055f), 0.02f, AssetLibrary.WoodTrim, default, false);
            VisualFactory.Round(club, "Head", new Vector3(0, 0.3f, 0), new Vector3(0.13f, 0.28f, 0.13f), 0.055f, AssetLibrary.WoodDark, default, false);
            VisualFactory.Round(club, "Wrap", new Vector3(0, 0.17f, 0), new Vector3(0.07f, 0.12f, 0.075f), 0.025f, AssetLibrary.FabricDark, default, false);
            VisualFactory.Round(club, "Spike", new Vector3(0.1f, 0.3f, 0), new Vector3(0.07f, 0.09f, 0.07f), 0.02f, AssetLibrary.StoneTop, default, false);
            viewWeapons[3] = club;

            // 4: 9mm Pistol
            var pistol = new GameObject("ViewPistol").transform;
            pistol.SetParent(Cam.transform, false);
            pistol.localPosition = new Vector3(0.3f, -0.3f, 0.52f);
            pistol.localRotation = Quaternion.Euler(-6f, -8f, 0f);
            pistol.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(pistol, "Slide", new Vector3(0, 0.05f, 0.05f), new Vector3(0.06f, 0.075f, 0.34f), 0.012f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(pistol, "Barrel", new Vector3(0, 0.045f, 0.21f), new Vector3(0.035f, 0.035f, 0.1f), 0.01f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(pistol, "Frame", new Vector3(0, -0.005f, 0.02f), new Vector3(0.055f, 0.05f, 0.24f), 0.012f, AssetLibrary.BlackPlastic, default, false);
            VisualFactory.Round(pistol, "Grip", new Vector3(0, -0.12f, -0.05f), new Vector3(0.055f, 0.2f, 0.09f), 0.018f, AssetLibrary.BlackPlastic, new Vector3(-14f, 0f, 0f), false);
            VisualFactory.Round(pistol, "TriggerGuard", new Vector3(0, -0.055f, 0.03f), new Vector3(0.03f, 0.03f, 0.09f), 0.008f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(pistol, "SightRear", new Vector3(0, 0.095f, -0.07f), new Vector3(0.05f, 0.022f, 0.025f), 0.006f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(pistol, "SightFront", new Vector3(0, 0.095f, 0.2f), new Vector3(0.02f, 0.025f, 0.02f), 0.005f, AssetLibrary.MetalDark, default, false);
            viewWeapons[4] = pistol;
            viewFlashes[4] = MuzzleFlash(pistol, new Vector3(0f, 0.045f, 0.29f));

            // 5: Revolver
            var revolver = new GameObject("ViewRevolver").transform;
            revolver.SetParent(Cam.transform, false);
            revolver.localPosition = new Vector3(0.3f, -0.31f, 0.54f);
            revolver.localRotation = Quaternion.Euler(-8f, -10f, 0f);
            revolver.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(revolver, "Barrel", new Vector3(0, 0.04f, 0.2f), new Vector3(0.04f, 0.05f, 0.3f), 0.012f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(revolver, "Underlug", new Vector3(0, 0.01f, 0.16f), new Vector3(0.03f, 0.03f, 0.24f), 0.01f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(revolver, "Cylinder", new Vector3(0, 0.03f, 0f), new Vector3(0.08f, 0.088f, 0.13f), 0.03f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(revolver, "Frame", new Vector3(0, 0.02f, -0.06f), new Vector3(0.055f, 0.09f, 0.16f), 0.014f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(revolver, "TopStrap", new Vector3(0, 0.078f, -0.02f), new Vector3(0.03f, 0.02f, 0.22f), 0.008f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(revolver, "Grip", new Vector3(0, -0.1f, -0.11f), new Vector3(0.055f, 0.19f, 0.09f), 0.02f, AssetLibrary.WoodFurniture, new Vector3(-18f, 0f, 0f), false);
            VisualFactory.Round(revolver, "Hammer", new Vector3(0, 0.09f, -0.13f), new Vector3(0.025f, 0.045f, 0.03f), 0.008f, AssetLibrary.MetalDark, new Vector3(20f, 0f, 0f), false);
            VisualFactory.Round(revolver, "TriggerGuard", new Vector3(0, -0.05f, 0.02f), new Vector3(0.03f, 0.035f, 0.08f), 0.01f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(revolver, "SightFront", new Vector3(0, 0.082f, 0.31f), new Vector3(0.015f, 0.02f, 0.02f), 0.005f, AssetLibrary.MetalDark, default, false);
            viewWeapons[5] = revolver;
            viewFlashes[5] = MuzzleFlash(revolver, new Vector3(0f, 0.04f, 0.37f));

            // 6: Hunting Rifle with a wooden stock and a scope
            var rifle = new GameObject("ViewRifle").transform;
            rifle.SetParent(Cam.transform, false);
            rifle.localPosition = new Vector3(0.27f, -0.27f, 0.42f);
            rifle.localRotation = Quaternion.Euler(-3f, -5f, 0f);
            rifle.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(rifle, "Stock", new Vector3(0, -0.06f, -0.26f), new Vector3(0.07f, 0.14f, 0.42f), 0.02f, AssetLibrary.WoodFurniture, new Vector3(-8f, 0f, 0f), false);
            VisualFactory.Round(rifle, "Butt", new Vector3(0, -0.09f, -0.47f), new Vector3(0.075f, 0.17f, 0.08f), 0.025f, AssetLibrary.WoodDark, default, false);
            VisualFactory.Round(rifle, "Receiver", new Vector3(0f, 0f, 0f), new Vector3(0.075f, 0.1f, 0.34f), 0.018f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(rifle, "Barrel", new Vector3(0f, 0.03f, 0.55f), new Vector3(0.035f, 0.035f, 0.8f), 0.015f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(rifle, "BarrelBand", new Vector3(0f, 0.02f, 0.22f), new Vector3(0.06f, 0.065f, 0.05f), 0.012f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(rifle, "Forend", new Vector3(0f, -0.025f, 0.3f), new Vector3(0.065f, 0.06f, 0.3f), 0.02f, AssetLibrary.WoodFurniture, default, false);
            VisualFactory.Round(rifle, "Scope", new Vector3(0f, 0.12f, 0.04f), new Vector3(0.05f, 0.05f, 0.32f), 0.024f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(rifle, "ScopeBell", new Vector3(0f, 0.12f, 0.22f), new Vector3(0.07f, 0.07f, 0.08f), 0.034f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(rifle, "ScopeEye", new Vector3(0f, 0.12f, -0.14f), new Vector3(0.065f, 0.065f, 0.07f), 0.03f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Box(rifle, "MountA", new Vector3(0f, 0.085f, 0.16f), new Vector3(0.03f, 0.05f, 0.04f), AssetLibrary.MetalDark);
            VisualFactory.Box(rifle, "MountB", new Vector3(0f, 0.085f, -0.08f), new Vector3(0.03f, 0.05f, 0.04f), AssetLibrary.MetalDark);
            VisualFactory.Round(rifle, "TriggerGuard", new Vector3(0f, -0.08f, -0.06f), new Vector3(0.03f, 0.035f, 0.1f), 0.01f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(rifle, "Bolt", new Vector3(0.055f, 0.02f, -0.04f), new Vector3(0.05f, 0.028f, 0.028f), 0.01f, AssetLibrary.MetalLight, default, false);
            viewWeapons[6] = rifle;
            viewFlashes[6] = MuzzleFlash(rifle, new Vector3(0f, 0.03f, 0.98f));

            // 7: Pump Shotgun
            var shotgun = new GameObject("ViewShotgun").transform;
            shotgun.SetParent(Cam.transform, false);
            shotgun.localPosition = new Vector3(0.28f, -0.28f, 0.44f);
            shotgun.localRotation = Quaternion.Euler(-4f, -6f, 0f);
            shotgun.localScale = Vector3.one * 0.62f;
            VisualFactory.Round(shotgun, "Stock", new Vector3(0, -0.06f, -0.26f), new Vector3(0.07f, 0.14f, 0.42f), 0.02f, AssetLibrary.WoodFurniture, new Vector3(-8f, 0f, 0f), false);
            VisualFactory.Round(shotgun, "Butt", new Vector3(0, -0.09f, -0.47f), new Vector3(0.075f, 0.17f, 0.08f), 0.025f, AssetLibrary.WoodDark, default, false);
            VisualFactory.Round(shotgun, "Receiver", new Vector3(0f, 0f, 0f), new Vector3(0.075f, 0.1f, 0.3f), 0.018f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(shotgun, "Barrel", new Vector3(0f, 0.035f, 0.5f), new Vector3(0.042f, 0.042f, 0.72f), 0.018f, AssetLibrary.MetalDark, default, false);
            VisualFactory.Round(shotgun, "MagTube", new Vector3(0f, -0.02f, 0.42f), new Vector3(0.04f, 0.04f, 0.6f), 0.017f, AssetLibrary.MetalLight, default, false);
            VisualFactory.Round(shotgun, "Pump", new Vector3(0f, -0.025f, 0.3f), new Vector3(0.07f, 0.065f, 0.22f), 0.022f, AssetLibrary.WoodFurniture, default, false);
            VisualFactory.Round(shotgun, "Bead", new Vector3(0f, 0.062f, 0.86f), new Vector3(0.018f, 0.018f, 0.018f), 0.008f, AssetLibrary.Chrome, default, false);
            for (int sh = 0; sh < 3; sh++)
                VisualFactory.Round(shotgun, "Shell", new Vector3(0.048f, 0.01f, -0.1f + sh * 0.052f), new Vector3(0.026f, 0.07f, 0.026f), 0.01f, sh == 0 ? AssetLibrary.AccentRed : AssetLibrary.Copper, default, false);
            viewWeapons[7] = shotgun;
            viewFlashes[7] = MuzzleFlash(shotgun, new Vector3(0f, 0.035f, 0.88f));

            HideWeaponViews();
        }

        Transform MuzzleFlash(Transform gun, Vector3 localPos)
        {
            var flash = VisualFactory.Prim(gun, PrimitiveType.Sphere, "MuzzleFlash", localPos, new Vector3(0.2f, 0.2f, 0.34f), AssetLibrary.MuzzleFlash, default, false, -1, false);
            flash.gameObject.SetActive(false);
            return flash;
        }

        void HideWeaponViews()
        {
            for (int i = 0; i < viewWeapons.Length; i++)
                if (viewWeapons[i] != null && viewWeapons[i]!.gameObject.activeSelf) viewWeapons[i]!.gameObject.SetActive(false);
            for (int i = 0; i < viewFlashes.Length; i++)
                if (viewFlashes[i] != null && viewFlashes[i]!.gameObject.activeSelf) viewFlashes[i]!.gameObject.SetActive(false);
        }

        public void Teleport(Vector3 pos, float yaw, float pitch = 0f)
        {
            if (Driving != null) StopDriving(false);
            climbing = false; climbCooldown = 0f; CC.enabled = true;
            bool was = CC.enabled; CC.enabled = false;
            transform.position = pos; Yaw = yaw; Pitch = pitch; verticalVel = 0f;
            transform.rotation = Quaternion.Euler(0, Yaw, 0); CamPivot.localRotation = Quaternion.Euler(Pitch, 0, 0);
            CC.enabled = was;
            Physics.SyncTransforms();
        }

        public void ResetStats()
        {
            Health = 100f; Hunger = 88f; Thirst = 86f; Stamina = 100f; Energy = 84f; Warmth = 95f; IsDead = false; DamageFlash = 0;
        }

        public void RestoreAfterSleep()
        {
            Energy = 100f; Stamina = 100f; Health = Mathf.Min(100f, Health + 22f);
            Hunger = Mathf.Max(5f, Hunger - 12f); Thirst = Mathf.Max(5f, Thirst - 15f); Warmth = Mathf.Min(100f, Warmth + 45f);
        }

        void Update()
        {
            if (!game.Started || game.Ui == null) return;
            if (game.Ui.PauseMenuOpen) { HideWeaponViews(); return; }

            float dt = Time.deltaTime;
            // Apply live settings (menu sliders / toggles take effect at once).
            if (Cam != null && Mathf.Abs(Cam.fieldOfView - GameSettings.FieldOfView) > 0.01f) Cam.fieldOfView = GameSettings.FieldOfView;
            AudioListener.volume = GameSettings.Volume;
            DamageFlash = Mathf.Max(0f, DamageFlash - dt * 2.5f);
            UpdateSurvival(dt);
            if (IsDead) { if (Driving != null) StopDriving(false); PromptText = ""; TargetHint = ""; HideWeaponViews(); return; }
            if (climbCooldown > 0f) climbCooldown -= dt;
            if (game.InputBlocked || game.Ui.AnyModalOpen)
            {
                PromptText = ""; TargetHint = ""; targetInteractable = null; targetPlaced = null; targetVehicle = null; targetNpc = null;
                HideWeaponViews();
                return;
            }

            HandleHotbar();
            if (Driving != null) { UpdateDriving(); return; }
            HandleLook();
            HandleMovement(dt);
            // While placing a piece the player keeps looking and walking to aim the ghost,
            // but interactions, eating and axe swings wait until placement ends.
            if (game.Build != null && game.Build.IsBusy)
            {
                PromptText = ""; TargetHint = ""; targetInteractable = null; targetPlaced = null; targetVehicle = null; targetNpc = null;
            }
            else
            {
                UpdateTarget();
                HandleActions(dt);
            }
            UpdateViewModel(dt);
        }

        // ------------------------------------------------------------------------------------
        // Survival
        // ------------------------------------------------------------------------------------
        /// <summary>Empties every gun magazine (new game, load).</summary>
        public void ResetGuns()
        {
            for (int i = 0; i < gunLoaded.Length; i++) gunLoaded[i] = 0;
            reloadT = 0f;
        }

        /// <summary>Rounds loaded in a gun right now.</summary>
        public int LoadedRounds(WeaponDef wd)
            => wd.Gun && wd.Style >= 0 && wd.Style < gunLoaded.Length ? gunLoaded[wd.Style] : 0;

        /// <summary>Loads rounds from the backpack into a gun, up to its magazine size. Returns false when nothing moved.</summary>
        public bool Reload(WeaponDef wd)
        {
            if (!wd.Gun) return false;
            int style = Mathf.Clamp(wd.Style, 0, gunLoaded.Length - 1);
            int mag = Mathf.Max(1, wd.MagSize);
            int need = mag - gunLoaded[style];
            string gunName = ItemCatalog.Get(wd.Id).Name, ammoName = ItemCatalog.Get(wd.Ammo).Name;
            if (need <= 0) { if (game != null) game.Notify($"{gunName} is already loaded ({gunLoaded[style]}/{mag}).", 2f); return false; }
            var inv = Inventory;
            int have = inv != null ? inv.Count(wd.Ammo) : 0;
            if (have < 1) { if (game != null) game.Notify($"No {ammoName} to reload. Craft more in the backpack [Tab] or buy them from Mara for cash.", 3.5f); return false; }
            int take = Mathf.Min(need, have);
            inv!.Remove(wd.Ammo, take);
            gunLoaded[style] += take;
            reloadT = 1f; attackCooldown = Mathf.Max(attackCooldown, 0.5f);
            if (game != null) game.Notify($"Reloaded {gunName}: {gunLoaded[style]}/{mag} loaded, {inv.Count(wd.Ammo)} in the backpack.", 2.5f);
            return true;
        }

        void UpdateSurvival(float dt)
        {
            bool moving = CC != null && CC.velocity.sqrMagnitude > 0.5f;
            shelteredNow = IsShelteredNow();
            bool sheltered = shelteredNow;
            bool nearFire = game.IsNearFire(transform.position);
            bool coldWeather = game.Weather == WeatherKind.Rain || game.Weather == WeatherKind.Storm;
            float hungerRate = 0.075f + (moving ? 0.015f : 0f) + (Energy < 15f ? 0f : 0f);
            Hunger = Mathf.Max(0f, Hunger - hungerRate * dt);
            Thirst = Mathf.Max(0f, Thirst - 0.115f * dt);
            Energy = Mathf.Max(0f, Energy - (0.038f + (moving ? 0.014f : 0f)) * dt);

            if (nearFire) Warmth = Mathf.Min(100f, Warmth + 4.5f * dt);
            else if ((game.IsNight || coldWeather) && !sheltered) Warmth = Mathf.Max(0f, Warmth - (coldWeather ? 0.55f : 0.36f) * dt);
            else Warmth = Mathf.Min(100f, Warmth + (sheltered ? 0.7f : 0.3f) * dt);

            if (Hunger <= 0.01f) Health -= 0.32f * dt;
            if (Thirst <= 0.01f) Health -= 0.5f * dt;
            if (Warmth <= 0.01f) Health -= 0.45f * dt;
            if (Health < 99f && Hunger > 40f && Thirst > 40f && Warmth > 30f && Time.time - lastDamageTime > 5f) Health += 0.32f * dt;

            if (Health <= 0f && !IsDead)
            {
                Health = 0f; IsDead = true;
                game.OnPlayerDied();
            }
            Health = Mathf.Clamp(Health, 0f, 100f);
        }

        bool IsShelteredNow()
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            return Physics.Raycast(origin, Vector3.up, 10f, Layers.StructureBit | Layers.GroundBit, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------------------------
        /// <summary>Steps through the hotbar slots, wrapping both ways and skipping empty slots. Used by the mouse wheel.</summary>
        public void CycleHotbar(int dir)
        {
            int n = InventorySystem.HotbarCount;
            if (dir == 0) return;
            int cur = Mathf.Clamp(Inventory.SelectedIndex, 0, n - 1);
            int step = dir > 0 ? 1 : -1;
            for (int k = 1; k <= n; k++)
            {
                int idx = ((cur + step * k) % n + n) % n;
                if (Inventory.Slots[idx].count > 0) { Inventory.SelectedIndex = idx; return; }
            }
        }

        void HandleHotbar()
        {
            for (int i = 0; i < InventorySystem.HotbarCount; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { Inventory.SelectedIndex = i; }
            // Mouse wheel cycles weapon and tool slots; while placing a piece the wheel rotates the ghost instead.
            if (game.Build != null && game.Build.IsBusy) return;
            float scroll = Input.mouseScrollDelta.y;
            if (scroll > 0.05f) CycleHotbar(-1);
            else if (scroll < -0.05f) CycleHotbar(1);
        }

        void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            float mx = Input.GetAxisRaw("Mouse X") * GameSettings.MouseSensitivity;
            float my = Input.GetAxisRaw("Mouse Y") * GameSettings.MouseSensitivity * (GameSettings.InvertY ? -1f : 1f);
            Yaw += mx; Pitch = Mathf.Clamp(Pitch - my, -82f, 82f);
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            CamPivot.localRotation = Quaternion.Euler(Pitch, 0, 0);
        }

        void HandleMovement(float dt)
        {
            if (climbing) { UpdateClimb(dt); return; }
            float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
            Vector3 input = new Vector3(h, 0, v); if (input.sqrMagnitude > 1f) input.Normalize();
            Quaternion yawRot = Quaternion.Euler(0, Yaw, 0);
            Vector3 wish = yawRot * input;

            Vector3 pos = transform.position;
            float lakeH = WorldBuilder.HeightAt(pos.x, pos.z);
            if (lakeH < WorldBuilder.WaterLevel - 0.25f && pos.y < WorldBuilder.WaterLevel - 0.82f) IsSwimming = true;
            else if (lakeH > WorldBuilder.WaterLevel - 0.1f) IsSwimming = false;

            bool grounded = CC.isGrounded;
            bool wantsSprint = Input.GetKey(KeyCode.LeftShift) && v > 0.1f && !IsSwimming && Stamina > 1f;
            float speed = IsSwimming ? 2.7f : (wantsSprint ? 6.4f : 4.25f);
            if (Energy <= 5f) speed *= 0.8f;

            if (wantsSprint && input.sqrMagnitude > 0.05f)
            {
                Stamina = Mathf.Max(0f, Stamina - 13f * dt); staminaDelay = 0.6f;
                Energy = Mathf.Max(0f, Energy - 0.05f * dt);
            }
            else
            {
                if (staminaDelay > 0f) staminaDelay -= dt;
                else Stamina = Mathf.Min(100f, Stamina + 17f * dt);
            }

            if (grounded && !IsSwimming && Input.GetKeyDown(KeyCode.Space) && Stamina > 8f)
            {
                // Walking into a wall, vehicle side or roof edge and pressing Space climbs onto it.
                if (v > 0.1f && climbCooldown <= 0f && Stamina > 14f && TryClimbUp(transform.forward)) { }
                else { verticalVel = 6.6f; Stamina = Mathf.Max(0f, Stamina - 8f); grounded = false; }
            }

            if (IsSwimming)
            {
                swimDelay += dt;
                float targetFloat = WorldBuilder.WaterLevel - 1.25f; // eye stays above the surface
                float err = targetFloat - pos.y;
                if (pos.y < targetFloat - 0.05f) verticalVel = Mathf.MoveTowards(verticalVel, Mathf.Clamp(err * 4.5f, -1.8f, 3.4f), 16f * dt);
                else verticalVel = Mathf.MoveTowards(verticalVel, grounded ? 0f : (err - 0.05f) * 2f, 10f * dt);
                if (grounded && err < 0f) verticalVel = Mathf.Max(verticalVel, 1.6f);
            }
            else
            {
                swimDelay = 0f;
                if (grounded && verticalVel < 0f) verticalVel = -2.5f;
                verticalVel -= 22f * dt;
                if (verticalVel < -30f) verticalVel = -30f;
            }

            Vector3 move = wish * speed * dt + Vector3.up * verticalVel * dt;
            CC.Move(move);

            // Keep the player inside the mountain ring.
            Vector3 p = transform.position;
            if (Mathf.Abs(p.x) > 114f || Mathf.Abs(p.z) > 114f || p.y < -20f)
            {
                float cx = Mathf.Clamp(p.x, -113f, 113f), cz = Mathf.Clamp(p.z, -113f, 113f);
                if (p.y < -20f) { cx = WorldBuilder.CampCenter.x; cz = WorldBuilder.CampCenter.z + 2f; }
                Teleport(new Vector3(cx, WorldBuilder.HeightAt(cx, cz) + 0.15f, cz), Yaw, Pitch);
            }

            // Camera head-bob
            bool moving = wish.sqrMagnitude > 0.05f && (grounded || IsSwimming);
            if (moving) bobTimer += dt * (wantsSprint ? 11.5f : 8.2f);
            float bob = moving ? Mathf.Sin(bobTimer) * (wantsSprint ? 0.035f : 0.022f) : 0f;
            float targetY = 1.62f + (IsSwimming ? 0.03f : 0f) + bob;
            CamPivot.localPosition = new Vector3(CamPivot.localPosition.x, Mathf.Lerp(CamPivot.localPosition.y, targetY, dt * 10f), CamPivot.localPosition.z);
        }

        // ------------------------------------------------------------------------------------
        // Driving
        // ------------------------------------------------------------------------------------
        public bool StartDriving(VehicleHome vh)
        {
            if (vh == null || Driving != null || IsDead) return false;
            if (!vh.Restored) { game.Notify($"The {vh.Def.Name} is abandoned. Restore it first."); return false; }
            if (vh.Wrecked) { game.Notify($"The {vh.Def.Name} is wrecked. Aim at it and press [Q] to repair it with Scrap.", 4f); return false; }
            if (game.Build != null && game.Build.IsBusy) return false;
            Driving = vh; vh.BeginDriving();
            CC.enabled = false; verticalVel = 0f; IsSwimming = false;
            HideWeaponViews();
            PromptText = ""; TargetHint = ""; targetInteractable = null; targetVehicle = null; targetPlaced = null;
            game.Notify($"Driving {vh.Def.Name}. W/S drive or reverse, A/D steer, Space brake, E exit.", 5f);
            return true;
        }

        public void StopDriving(bool placePlayer)
        {
            var vh = Driving;
            if (vh == null) return;
            Driving = null;
            vh.EndDriving();
            CamPivot.localPosition = new Vector3(0f, 1.62f, 0f);
            CamPivot.localRotation = Quaternion.identity;
            CC.enabled = true;
            if (placePlayer && vh != null)
            {
                Vector3 p = vh.ExitPoint();
                Teleport(p, vh.DriveYaw, 2f);
            }
            PromptText = ""; TargetHint = "";
            if (game != null) game.Notify("You left the vehicle.");
        }

        void UpdateDriving()
        {
            var vh = Driving!;
            Vector3 vp = vh.transform.position;
            transform.position = new Vector3(vp.x, vp.y + 1f, vp.z);
            Yaw = vh.DriveYaw; Pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
            // Chase camera behind and above the vehicle. A recent crash shakes the view.
            float shake = vh.CrashShake;
            CamPivot.localPosition = new Vector3(Mathf.Sin(Time.time * 53f) * shake * 0.16f, 3.7f + Mathf.Sin(Time.time * 61f) * shake * 0.22f, -8.4f);
            CamPivot.localRotation = Quaternion.Euler(13f + Mathf.Sin(Time.time * 47f) * shake * 4.5f, Mathf.Cos(Time.time * 39f) * shake * 4f, Mathf.Sin(Time.time * 43f) * shake * 5f);
            HideWeaponViews();
            // The bottom-left control panel switches to the driving keys while driving.
            TargetHint = "";
            PromptText = "";
            if (Input.GetKeyDown(KeyCode.H))
            {
                vh.UseRescueGear(out string rescueMsg);
                game.Notify(rescueMsg, 3.5f);
            }
            if (Input.GetKeyDown(KeyCode.E)) StopDriving(true);
        }

        // ------------------------------------------------------------------------------------
        // Climbing: walk into a wall, a vehicle side or the edge of a roof and press Space
        // ------------------------------------------------------------------------------------
        void UpdateClimb(float dt)
        {
            climbT += dt / ClimbTime;
            float t = Mathf.Clamp01(climbT);
            float k = t * t * (3f - 2f * t);
            Vector3 p = Vector3.Lerp(climbFrom, climbTo, k);
            p.y = Mathf.Lerp(climbFrom.y, climbTo.y, Mathf.Clamp01(k * 1.35f)); // up first, then over the edge
            transform.position = p;
            if (t >= 1f)
            {
                transform.position = climbTo; CC.enabled = true; climbing = false; verticalVel = 0f; climbCooldown = 0.25f;
            }
        }

        /// <summary>True while the player is moving up onto a ledge.</summary>
        public bool IsClimbing => climbing;

        /// <summary>Starts a climb onto a roof, floor or other ledge straight ahead. Returns false when there is no ledge in reach.</summary>
        public bool TryClimbUp(Vector3 forward)
        {
            if (climbing || IsDead) return false;
            forward.y = 0f; if (forward.sqrMagnitude < 0.001f) forward = transform.forward; forward.Normalize();
            int mask = Layers.StructureBit | Layers.PlacedBit | Layers.GroundBit | Layers.SurfaceBit;
            Vector3 pos = transform.position;
            // 1) A wall or vehicle side must be right ahead at chest height.
            if (!Physics.Raycast(pos + Vector3.up * 1.05f, forward, out RaycastHit wall, 1.0f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (wall.normal.y > 0.4f) return false;
            // 2) Find the ledge top near the wall face: just past it (outside a vehicle or house), or just
            //    behind it (inside a building, the floor above is on the player's side of the wall).
            int blockMask = Layers.StructureBit | Layers.PlacedBit;
            for (int side = 0; side < 2; side++)
            {
                Vector3 probe = wall.point + forward * (side == 0 ? 0.30f : -0.28f);
                if (!Physics.Raycast(new Vector3(probe.x, pos.y + ClimbMax + 0.3f, probe.z), Vector3.down, out RaycastHit top, ClimbMax + 0.6f, mask, QueryTriggerInteraction.Ignore)) continue;
                float rise = top.point.y - pos.y;
                if (rise < 0.55f || rise > ClimbMax) continue;
                // 3) The landing spot must have room for the player; step away from the wall when it is in the way.
                Vector3 land = top.point + Vector3.up * 0.06f;
                if (!LandingFree(land, blockMask)) land += (side == 0 ? forward : -forward) * 0.45f;
                if (!LandingFree(land, blockMask)) continue;
                climbing = true; climbT = 0f; climbFrom = pos; climbTo = land;
                CC.enabled = false; verticalVel = 0f;
                Stamina = Mathf.Max(0f, Stamina - 14f);
                Yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
                return true;
            }
            return false;
        }

        static bool LandingFree(Vector3 feet, int mask)
            => !Physics.CheckCapsule(feet + Vector3.up * 0.34f, feet + Vector3.up * 1.42f, 0.27f, mask, QueryTriggerInteraction.Ignore);

        // ------------------------------------------------------------------------------------
        // Target and actions
        // ------------------------------------------------------------------------------------
        void UpdateTarget()
        {
            PromptText = ""; TargetHint = ""; targetInteractable = null; targetPlaced = null; targetVehicle = null; targetNpc = null;
            var heldSlot = Inventory.Selected;
            string gunHint = "";
            if (heldSlot.count > 0 && WeaponCatalog.TryGet(heldSlot.item, out WeaponDef heldGun) && heldGun.Gun)
                gunHint = $"Loaded {LoadedRounds(heldGun)}/{heldGun.MagSize}  ·  {ItemCatalog.Get(heldGun.Ammo).Name} in backpack: {Inventory.Count(heldGun.Ammo)}  ·  [R] Reload";
            Ray ray = new Ray(Cam.transform.position, Cam.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, 4.3f, Layers.InteractMask, QueryTriggerInteraction.Collide))
            {
                if (gunHint != "") TargetHint = gunHint;
                return;
            }
            targetInteractable = hit.collider.GetComponentInParent<InteractableBase>();
            targetPlaced = targetInteractable as PlacedObject;
            if (targetInteractable != null)
            {
                string p = targetInteractable.Prompt(this);
                if (!string.IsNullOrEmpty(p)) PromptText = p + (targetPlaced != null && !targetPlaced.IsStaticWorld ? "     [G] Move     [X] Remove" : "");
                else if (targetPlaced != null && !targetPlaced.IsStaticWorld) PromptText = "[G] Move / rotate " + targetPlaced.Def.Name + "     [X] Remove";
            }
            else
            {
                var vh = hit.collider.GetComponentInParent<VehicleHome>();
                if (vh != null)
                {
                    targetVehicle = vh;
                    if (vh.Restorable && !vh.Restored)
                    {
                        var job = VehicleRestoreCatalog.Repairs[Mathf.Clamp(vh.RestoreStage, 0, VehicleRestoreCatalog.Repairs.Length - 1)];
                        PromptText = $"[E] Restore {vh.Def.Name} — step {vh.RestoreStage + 1}/3: {job.Name}";
                        TargetHint = $"Abandoned {vh.Def.Name} — needs {job.CostText()}. Press [E] for the repair list.";
                    }
                    else
                    {
                        if (vh.Wrecked)
                            PromptText = $"[Q] Repair {vh.Def.Name} (Scrap x{VehicleHome.ScrapForRepair(vh.Condition)})     [U] Upgrades";
                        else
                            PromptText = $"[E] Drive {vh.Def.Name}" + (vh.Restorable && !vh.HasAllUpgrades ? "     [U] Upgrades" : "");
                        TargetHint = (vh.Restorable
                            ? vh.Def.Name + " — restored. [U] opens upgrades. W/S drive, A/D steer, Space brake."
                            : vh.Def.Name + " — W/S drive, A/D steer, Space brake. Walk in at the rear to place furniture.")
                            + (vh.Condition < 99.5f ? "  Condition " + Mathf.RoundToInt(vh.Condition) + "%" + (vh.Wrecked ? " (wrecked)" : "") + " — [Q] repair with Scrap." : "");
                    }
                }
                var npc = hit.collider.GetComponentInParent<NpcController>();
                if (npc != null)
                {
                    targetNpc = npc;
                    if (npc.KnockedOut) { PromptText = "[R] Steal from " + npc.DisplayName; TargetHint = npc.DisplayName + " is knocked out. Press [R] to steal from them."; }
                    else if (npc.Dead)
                    {
                        int left = npc.StockTotal();
                        PromptText = left > 0 ? $"[E] Search {npc.DisplayName} ({left} left)" : $"{npc.DisplayName} (nothing left)";
                        TargetHint = left > 0 ? npc.DisplayName + " is dead. Press [E] to take what they carry." : "There is nothing left to take from " + npc.DisplayName + ".";
                    }
                    else if (npc.Angry) { PromptText = "[E] Talk to " + npc.DisplayName; TargetHint = npc.DisplayName + " is angry. They will not talk or trade."; }
                    else { PromptText = npc.Prompt; TargetHint = npc.Hint + "  You can attack with a weapon [1-6] and click."; }
                }
                var ai = hit.collider.GetComponentInParent<AnimalAI>();
                if (ai != null) TargetHint = ai.DisplayName + " — select a weapon [1-6] and click to hunt.";
                // Buildings can be broken apart with a few weapon hits (or a fast vehicle). Your own pieces can also be removed with X.
                var bAim = hit.collider.GetComponentInParent<BuildingPiece>();
                if (bAim != null && !bAim.Broken)
                {
                    int hitsLeft = Mathf.CeilToInt(bAim.Health - 0.001f);
                    string pieceHint = "Attack the " + bAim.Def.Name + " to break it (" + hitsLeft + " hit" + (hitsLeft == 1 ? "" : "s") + " left)";
                    if (!bAim.StaticWorld) pieceHint += "  ·  [X] remove (50% refund)";
                    TargetHint = (TargetHint.Length > 0 ? TargetHint + "  " : "") + pieceHint + ".";
                }
            }
            if (gunHint != "") TargetHint = (TargetHint.Length > 0 ? TargetHint + "  " : "") + gunHint;
        }

        void HandleActions(float dt)
        {
            attackCooldown -= dt; interactCooldown -= dt;
            if (Input.GetKeyDown(KeyCode.F)) UseSelected();
            if (Input.GetKeyDown(KeyCode.L) && interactCooldown <= 0f && targetInteractable is DoorInteractable aimedDoor)
            {
                aimedDoor.ToggleLock();
                interactCooldown = 0.3f;
                return;
            }
            if (Input.GetKeyDown(KeyCode.Q) && interactCooldown <= 0f && targetVehicle != null && targetVehicle.Condition < 99.5f && targetInteractable == null)
            {
                // Repair a damaged or wrecked vehicle with Scrap.
                targetVehicle.Repair(Inventory, out string repairMsg);
                game.Notify(repairMsg, 3.5f);
                interactCooldown = 0.35f;
            }
            if (Input.GetKeyDown(KeyCode.E) && interactCooldown <= 0f && targetVehicle != null && targetInteractable == null)
            {
                if (targetVehicle!.Restorable && !targetVehicle.Restored) { game.OpenRestore(targetVehicle); interactCooldown = 0.35f; }
                else if (StartDriving(targetVehicle!)) interactCooldown = 0.7f;
            }
            if (Input.GetKeyDown(KeyCode.U) && interactCooldown <= 0f && targetVehicle != null && targetVehicle.Restorable && targetInteractable == null)
            {
                game.OpenRestore(targetVehicle!);
                interactCooldown = 0.35f;
            }
            if (Input.GetKeyDown(KeyCode.E) && interactCooldown <= 0f && targetInteractable != null)
            {
                targetInteractable.Interact(this);
                interactCooldown = 0.35f;
            }
            if (Input.GetKeyDown(KeyCode.E) && interactCooldown <= 0f && targetNpc != null && targetInteractable == null && targetVehicle == null)
            {
                if (targetNpc!.KnockedOut) game.Notify(targetNpc.DisplayName + " is knocked out. Press [R] to steal from them.");
                else if (targetNpc.Dead) { targetNpc.TrySteal(Inventory, out string lootMsg); game.Notify(lootMsg); }
                else if (targetNpc.Angry) game.Notify(targetNpc.DisplayName + " is angry and will not talk to you.");
                else game.OpenNpc(targetNpc);
                interactCooldown = 0.35f;
            }
            if (Input.GetKeyDown(KeyCode.R) && interactCooldown <= 0f && targetNpc != null && (targetNpc.KnockedOut || targetNpc.Dead))
            {
                targetNpc.TrySteal(Inventory, out string stealMsg);
                game.Notify(stealMsg);
                interactCooldown = 0.3f;
            }
            else if (Input.GetKeyDown(KeyCode.R) && attackCooldown <= 0f)
            {
                // R reloads the held gun; while aiming at a knocked-out villager it steals instead.
                var rslot = Inventory.Selected;
                if (rslot.count > 0 && WeaponCatalog.TryGet(rslot.item, out WeaponDef rwd) && rwd.Gun) Reload(rwd);
            }
            if ((Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete)) && interactCooldown <= 0f)
            {
                game.Build.TryRemoveAimedPiece();
                interactCooldown = 0.3f;
            }
            if (Input.GetKeyDown(KeyCode.G) && targetPlaced != null)
            {
                if (targetPlaced.IsStaticWorld) game.Notify("That furniture is fixed in place.");
                else if (game.Build.BeginMove(targetPlaced)) { PromptText = ""; }
                return;
            }
            if (Input.GetMouseButtonDown(0) && attackCooldown <= 0f)
            {
                var slot = Inventory.Selected;
                if (slot.count > 0 && WeaponCatalog.TryGet(slot.item, out WeaponDef wd))
                {
                    if (wd.Gun) FireGun(wd);
                    else SwingWeapon(wd);
                }
            }
        }

        /// <summary>
        /// Fires a gun along the view ray. Uses one round loaded in the gun. When the magazine is empty it
        /// reloads first if the backpack holds rounds. A shotgun fires several pellets with spread.
        /// </summary>
        public bool FireGun(WeaponDef wd)
        {
            if (!wd.Gun || Cam == null) return false;
            var inv = Inventory;
            if (inv == null) return false;
            int style = Mathf.Clamp(wd.Style, 0, gunLoaded.Length - 1);
            int mag = Mathf.Max(1, wd.MagSize);
            if (gunLoaded[style] < 1)
            {
                attackCooldown = 0.3f;
                if (inv.Count(wd.Ammo) > 0) { Reload(wd); return false; }
                if (game != null) game.Notify($"Out of {ItemCatalog.Get(wd.Ammo).Name}. Craft more in the backpack [Tab] or buy them from Mara for cash.", 3.5f);
                return false;
            }
            gunLoaded[style]--;
            attackCooldown = wd.Cooldown; swingT = 1f; flashT = 0.055f;
            int pellets = Mathf.Max(1, wd.Pellets);
            int mask = Layers.InteractBit | Layers.StructureBit | Layers.PlacedBit | Layers.GroundBit | Layers.SurfaceBit;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = Cam.transform.forward;
                if (wd.Spread > 0.001f)
                {
                    float ang = Random.value * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(Random.value) * wd.Spread;
                    Vector3 axis = Cam.transform.right * Mathf.Cos(ang) + Cam.transform.up * Mathf.Sin(ang);
                    dir = Quaternion.AngleAxis(rad, axis) * dir;
                }
                var hits = Physics.RaycastAll(new Ray(Cam.transform.position, dir), wd.Reach, mask, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var hit in hits)
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                    var npc = hit.collider.GetComponentInParent<NpcController>();
                    if (npc != null) { npc.TakeHit(wd.Damage, this); break; }
                    var animal = hit.collider.GetComponentInParent<AnimalAI>();
                    if (animal != null) { animal.DamageFrom(wd.Damage, transform.position); break; }
                    // Bullets break fences, crates, barrels and chop at trees and rocks.
                    var breakable = hit.collider.GetComponentInParent<Destructible>();
                    if (breakable != null) { breakable.TakeDamage(wd.Damage, transform.position); break; }
                    var hitNode = hit.collider.GetComponentInParent<ResourceNode>();
                    if (hitNode != null && (hitNode.Kind == ResourceKind.Wood || hitNode.Kind == ResourceKind.Stone || hitNode.Kind == ResourceKind.Plant || hitNode.Kind == ResourceKind.Berry))
                    { hitNode.TakeDamage(wd.Damage * 0.5f, transform.position); break; }
                    // Bullets crack walls, doors, windows, floors and roofs; six hits break a piece.
                    var hitPiece = hit.collider.GetComponentInParent<BuildingPiece>();
                    if (hitPiece != null) { if (game != null && game.Build != null) game.Build.DamagePiece(hitPiece, 0.5f, transform.position); break; }
                    // A wall, a vehicle, the ground or a carcass stops the bullet.
                    break;
                }
            }
            // The shot rings out over the valley: nearby wildlife bolts.
            AnimalAI.ScareFrom(Cam.transform.position, 48f);
            return true;
        }

        /// <summary>Swings the selected weapon along the view ray. It hits villagers, animals and gatherable nodes.</summary>
        public void SwingWeapon(WeaponDef wd)
        {
            attackCooldown = wd.Cooldown; swingT = 1f;
            Ray ray = new Ray(Cam.transform.position, Cam.transform.forward);
            var hits = Physics.RaycastAll(ray, wd.Reach, Layers.InteractBit | Layers.StructureBit, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var npc = hit.collider.GetComponentInParent<NpcController>();
                if (npc != null) { npc.TakeHit(wd.Damage, this); return; }
                var animal = hit.collider.GetComponentInParent<AnimalAI>();
                if (animal != null) { animal.DamageFrom(wd.Damage, transform.position); return; }
                var breakable = hit.collider.GetComponentInParent<Destructible>();
                if (breakable != null) { breakable.TakeDamage(wd.Damage, transform.position); return; }
                var node = hit.collider.GetComponentInParent<ResourceNode>();
                if (node != null)
                {
                    if (node.Kind == ResourceKind.Wood || node.Kind == ResourceKind.Stone || node.Kind == ResourceKind.Plant || node.Kind == ResourceKind.Berry)
                    {
                        node.Gather(this, true);
                        attackCooldown = Mathf.Max(attackCooldown, 0.72f);
                    }
                    else if (node.Kind == ResourceKind.Water) game.Notify("Hold [E] at the shore to collect water.");
                    return;
                }
                // Any wall, door, window, floor, roof or foundation (yours or one in the abandoned hamlet) breaks in a few hits.
                var hitPiece = hit.collider.GetComponentInParent<BuildingPiece>();
                if (hitPiece != null)
                {
                    if (game.Build != null && game.Build.DamagePiece(hitPiece, 1f, transform.position)) attackCooldown = Mathf.Max(attackCooldown, 0.5f);
                    return;
                }
                if (hit.collider.GetComponentInParent<VehicleHome>() != null) return;
            }
        }

        void UseSelected()
        {
            var slot = Inventory.Selected;
            if (slot.count <= 0)
            {
                int idx = -1;
                for (int i = 0; i < InventorySystem.HotbarCount; i++) if (Inventory.Slots[i].count > 0) { idx = i; break; }
                if (idx < 0) return;
                Inventory.SelectedIndex = idx; slot = Inventory.Selected;
            }
            bool used = true; string msg = "";
            switch (slot.item)
            {
                case ItemId.Food: Hunger = Mathf.Min(100f, Hunger + 34f); Health = Mathf.Min(100f, Health + 2f); msg = "Ate some food."; break;
                case ItemId.Water: Thirst = Mathf.Min(100f, Thirst + 40f); msg = "Drank water."; break;
                case ItemId.Meal: Hunger = Mathf.Min(100f, Hunger + 68f); Health = Mathf.Min(100f, Health + 16f); msg = "Ate a hot meal."; break;
                case ItemId.CleanWater: Thirst = Mathf.Min(100f, Thirst + 72f); Health = Mathf.Min(100f, Health + 5f); msg = "Drank purified water."; break;
                case ItemId.RawMeat: Hunger = Mathf.Min(100f, Hunger + 18f); Health = Mathf.Max(1f, Health - 6f); msg = "Ate raw meat. You feel a little sick. Cook it next time."; break;
                case ItemId.CookedMeat: Hunger = Mathf.Min(100f, Hunger + 52f); Health = Mathf.Min(100f, Health + 10f); msg = "Ate cooked meat."; break;
                case ItemId.Bandage:
                    if (Health >= 99.5f) { game.Notify("You do not need a bandage now."); used = false; break; }
                    Health = Mathf.Min(100f, Health + 38f); msg = "Bandaged your wounds."; break;
                default: used = false; break;
            }
            if (!used) return;
            Inventory.Remove(slot.item, 1);
            game.Notify(msg);
            Inventory.EnsureSelectedValid();
        }

        void UpdateViewModel(float dt)
        {
            int style = -1;
            if (!(game.Build != null && game.Build.IsBusy))
            {
                var slot = Inventory.Selected;
                if (slot.count > 0 && WeaponCatalog.TryGet(slot.item, out WeaponDef wd)) style = wd.Style;
            }
            for (int i = 0; i < viewWeapons.Length; i++)
            {
                var v = viewWeapons[i]; if (v == null) continue;
                bool show = i == style;
                if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
            }
            if (style < 0 || viewWeapons[style] == null) return;
            var view = viewWeapons[style]!;
            swingT = Mathf.Max(0f, swingT - dt * 4.4f);
            reloadT = Mathf.Max(0f, reloadT - dt * 1.9f);
            float rd = Mathf.Sin(Mathf.Clamp01(reloadT) * Mathf.PI);
            float sw = Mathf.Sin(swingT * Mathf.PI);
            float bob = Mathf.Abs(Mathf.Sin(bobTimer)) * 0.006f;
            flashT = Mathf.Max(0f, flashT - dt);
            var flash = viewFlashes[style];
            if (flash != null)
            {
                bool on = flashT > 0f;
                if (flash.gameObject.activeSelf != on) flash.gameObject.SetActive(on);
                if (on) { float f = 0.8f + Random.value * 0.7f; flash.localScale = new Vector3(0.2f, 0.2f, 0.36f) * f; flash.localRotation = Quaternion.Euler(0f, 0f, Random.value * 360f); }
            }
            if (style == 1)
            {
                // Spear: thrust forward
                view.localPosition = new Vector3(0.3f - sw * 0.05f, -0.36f + sw * 0.05f - bob, 0.62f + sw * 0.3f);
                view.localRotation = Quaternion.Euler(72f - sw * 14f, -14f, 8f);
            }
            else if (style == 2)
            {
                // Machete: quick slash across the view
                view.localPosition = new Vector3(0.33f - sw * 0.16f, -0.32f + sw * 0.05f - bob, 0.55f + sw * 0.08f);
                view.localRotation = Quaternion.Euler(-18f - sw * 44f, -28f + sw * 34f, 12f - sw * 40f);
            }
            else if (style >= 4)
            {
                // Guns: the weapon kicks up and back from the shoulder.
                Vector3 basePos; Vector3 baseRot;
                if (style == 4) { basePos = new Vector3(0.3f, -0.3f, 0.52f); baseRot = new Vector3(-6f, -8f, 0f); }
                else if (style == 5) { basePos = new Vector3(0.3f, -0.31f, 0.54f); baseRot = new Vector3(-8f, -10f, 0f); }
                else if (style == 6) { basePos = new Vector3(0.27f, -0.27f, 0.42f); baseRot = new Vector3(-3f, -5f, 0f); }
                else { basePos = new Vector3(0.28f, -0.28f, 0.44f); baseRot = new Vector3(-4f, -6f, 0f); }
                view.localPosition = basePos + new Vector3(-sw * 0.02f, sw * 0.035f - bob - rd * 0.16f, -sw * 0.09f - rd * 0.03f);
                view.localRotation = Quaternion.Euler(baseRot.x - sw * 12f + rd * 26f, baseRot.y + sw * 2f, baseRot.z + rd * 10f);
            }
            else
            {
                // Axe and club: overhead swing
                view.localPosition = new Vector3(0.33f - sw * 0.12f, -0.32f + sw * 0.04f - bob, 0.55f + sw * 0.09f);
                view.localRotation = Quaternion.Euler(-18f - sw * 62f, -28f + sw * 18f, 12f - sw * 28f);
            }
        }

        // ------------------------------------------------------------------------------------
        // Damage
        // ------------------------------------------------------------------------------------
        public void TakeDamage(float amount, string source)
        {
            if (IsDead) return;
            Health -= amount; lastDamageTime = Time.time; DamageFlash = 1f;
            if (Health <= 0f)
            {
                Health = 0f; IsDead = true;
                game.OnPlayerDied();
            }
        }
    }
}
