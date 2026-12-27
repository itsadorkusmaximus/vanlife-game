using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Builds the camper van and RV with a hollow, walk-in living space and a real exterior.</summary>
    public static class VehicleFactory
    {
        /// <summary>Creates a vehicle. A derelict vehicle is an abandoned wreck that the player can restore and upgrade.</summary>
        public static VehicleHome Create(PlaceableDef def, Vector3 pos, float yaw, Transform parent, int id, bool staticWorld, bool derelict = false)
        {
            AssetLibrary.EnsureReady();
            bool rv = def.PieceType == BuildPieceType.VehicleRV;
            var root = new GameObject(def.Name);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            root.layer = Layers.Structure;
            var vh = root.AddComponent<VehicleHome>();

            float W = rv ? 2.4f : 2.2f;
            float L = rv ? 7.0f : 5.6f;
            float floorTop = rv ? 0.78f : 0.62f;
            float interiorH = rv ? 2.15f : 1.88f;
            float ceiling = floorTop + interiorH;
            float wallT = 0.1f;
            float outerHalf = W * 0.5f;
            float innerHalf = outerHalf - wallT;
            float rearZ = -L * 0.5f;
            float frontZ = L * 0.5f;
            float livingFrontZ = rv ? 2.35f : 1.05f;
            float livingLen = livingFrontZ - rearZ;
            float livingCenter = (livingFrontZ + rearZ) * 0.5f;
            float rearInner = rearZ + wallT;
            float frontInner = livingFrontZ - wallT;
            // Wide rear doorway (1.05 m) so a player can walk in; the door hinges on the right edge.
            float doorX0 = -0.25f, doorX1 = 0.80f, doorW = doorX1 - doorX0;
            float doorH = Mathf.Min(1.9f, interiorH - 0.02f);
            // The wheels stay below the floor line, so the tyres never cut through the interior floor.
            float axleR = rv ? 0.37f : 0.29f;
            float wheelW = rv ? 0.28f : 0.24f;
            float rearAxleZ = rv ? -2.15f : -1.65f;
            float frontAxleZ = frontZ - (rv ? 1.12f : 1.02f);
            float cabLen = frontZ - livingFrontZ;
            float roofTop = ceiling + 0.16f;

            var t = root.transform;
            var bodyMat = rv ? AssetLibrary.BodyWhite : AssetLibrary.BodyTeal;
            var upperMat = rv ? AssetLibrary.BodyWhite : AssetLibrary.BodyCream;   // two-tone paint: cream top over teal
            var stripeMat = rv ? AssetLibrary.BodyStripe : AssetLibrary.WoodFurniture;
            var trimMat = AssetLibrary.MetalDark;
            var lensMat = AssetLibrary.HeadlightOn;
            var tailMat = AssetLibrary.TailLightOn;

            vh.Configure(def, id, staticWorld, floorTop);

            // ---- Rescue gear on the rear wall: a red first-aid box and a coiled tow strap ----------------
            var rescue = new GameObject("RescueKit"); rescue.transform.SetParent(t, false);
            VisualFactory.Round(rescue.transform, "RescueBox", new Vector3(-0.675f, floorTop + 0.6f, rearZ - 0.07f), new Vector3(0.36f, 0.26f, 0.12f), 0.03f, AssetLibrary.AccentRed);
            VisualFactory.Box(rescue.transform, "CrossV", new Vector3(-0.675f, floorTop + 0.6f, rearZ - 0.132f), new Vector3(0.055f, 0.15f, 0.012f), AssetLibrary.TrimWhite);
            VisualFactory.Box(rescue.transform, "CrossH", new Vector3(-0.675f, floorTop + 0.6f, rearZ - 0.132f), new Vector3(0.15f, 0.055f, 0.012f), AssetLibrary.TrimWhite);
            VisualFactory.Prim(rescue.transform, PrimitiveType.Cylinder, "TowStrap", new Vector3(-0.675f, floorTop + 0.38f, rearZ - 0.09f), new Vector3(0.2f, 0.11f, 0.2f), AssetLibrary.Leather, new Vector3(0f, 0f, 90f));

            // ---- Headlight beams (spot lights that come on at night while driving) -----------------------
            var hlL = new GameObject("HeadlightBeamL"); hlL.transform.SetParent(t, false);
            hlL.transform.localPosition = new Vector3(-(outerHalf - 0.28f), floorTop + 0.31f, frontZ + 0.16f);
            hlL.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
            var beamL = hlL.AddComponent<Light>(); beamL.type = LightType.Spot; beamL.range = 34f; beamL.spotAngle = 62f; beamL.innerSpotAngle = 34f;
            beamL.intensity = 7f; beamL.color = new Color(1f, 0.95f, 0.82f); beamL.shadows = LightShadows.None; beamL.enabled = false;
            var hlR = new GameObject("HeadlightBeamR"); hlR.transform.SetParent(t, false);
            hlR.transform.localPosition = new Vector3(outerHalf - 0.28f, floorTop + 0.31f, frontZ + 0.16f);
            hlR.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
            var beamR = hlR.AddComponent<Light>(); beamR.type = LightType.Spot; beamR.range = 34f; beamR.spotAngle = 62f; beamR.innerSpotAngle = 34f;
            beamR.intensity = 7f; beamR.color = new Color(1f, 0.95f, 0.82f); beamR.shadows = LightShadows.None; beamR.enabled = false;
            vh.Headlights = new[] { beamL, beamR };

            // ---- Chassis / underbody ------------------------------------------------------------
            // The underbody is a narrow central chassis rail between the wheels. Its top stays 1 cm below
            // the floor surface, so it never pokes up through the interior floor.
            float wheelX = outerHalf - wheelW * 0.5f + 0.01f;      // outer tyre face sits 1 cm proud of the body side
            float wheelInner = wheelX - wheelW * 0.5f;
            float chassisW = wheelInner * 2f - 0.08f;
            float archHalf = axleR + 0.085f;                        // half length of each wheel arch opening
            float skirtH = 0.26f, skirtBottom = floorTop - skirtH;  // rocker panel below the floor
            VisualFactory.Round(t, "Underbody", new Vector3(0, floorTop - 0.112f, 0f), new Vector3(chassisW, 0.2f, L - 0.22f), 0.05f, AssetLibrary.MetalDark);
            VisualFactory.Round(t, "BumperRear", new Vector3(0, floorTop - 0.27f, rearZ - 0.04f), new Vector3(W + 0.02f, 0.2f, 0.18f), 0.04f, trimMat);
            VisualFactory.Round(t, "BumperFront", new Vector3(0, floorTop - 0.23f, frontZ + 0.04f), new Vector3(W + 0.02f, 0.22f, 0.2f), 0.05f, trimMat);
            VisualFactory.Box(t, "PlateRear", new Vector3(-0.45f, floorTop - 0.1f, rearZ - 0.1f), new Vector3(0.42f, 0.13f, 0.025f), AssetLibrary.TrimWhite);
            VisualFactory.Box(t, "PlateFront", new Vector3(0f, floorTop - 0.2f, frontZ + 0.15f), new Vector3(0.42f, 0.13f, 0.025f), AssetLibrary.TrimWhite);

            // ---- Wheels (pivots so they can spin and the front pair can steer) --------------------
            var wheels = new Transform[4];
            var frontFlags = new bool[4];
            wheels[0] = BuildWheel(t, "WheelRL", new Vector3(-wheelX, axleR, rearAxleZ), axleR, wheelW, -1f);
            wheels[1] = BuildWheel(t, "WheelRR", new Vector3(wheelX, axleR, rearAxleZ), axleR, wheelW, 1f);
            wheels[2] = BuildWheel(t, "WheelFL", new Vector3(-wheelX, axleR, frontAxleZ), axleR, wheelW, -1f);
            wheels[3] = BuildWheel(t, "WheelFR", new Vector3(wheelX, axleR, frontAxleZ), axleR, wheelW, 1f);
            frontFlags[2] = true; frontFlags[3] = true;
            vh.ConfigureWheels(wheels, frontFlags, axleR, W * 0.5f, L * 0.5f, frontAxleZ - rearAxleZ);
            float[] archZ = { rearAxleZ, frontAxleZ };
            for (int s = -1; s <= 1; s += 2)
            {
                // Rocker panels below the floor, split around the wheel arches so the tyres show in full.
                float xs = s * (outerHalf - wallT * 0.5f);
                AddPanel(t, "Rocker", xs, wallT, rearZ, rearAxleZ - archHalf, skirtBottom, floorTop, bodyMat, Layers.Structure);
                AddPanel(t, "Rocker", xs, wallT, rearAxleZ + archHalf, frontAxleZ - archHalf, skirtBottom, floorTop, bodyMat, Layers.Structure);
                AddPanel(t, "Rocker", xs, wallT, frontAxleZ + archHalf, frontZ, skirtBottom, floorTop, bodyMat, Layers.Structure);
                for (int a = 0; a < archZ.Length; a++)
                {
                    float az = archZ[a];
                    // Dark wheel-well liner inboard of the tyre, so the arch reads as a deep opening.
                    VisualFactory.Box(t, "WheelWell", new Vector3(s * (wheelInner - 0.04f), axleR + 0.02f, az), new Vector3(0.05f, axleR * 2f + 0.05f, archHalf * 2f + 0.04f), AssetLibrary.BlackPlastic);
                    // Black arch trim: one bar over the opening and one on each side.
                    VisualFactory.Round(t, "ArchTrimTop", new Vector3(s * (outerHalf - 0.012f), floorTop + 0.012f, az), new Vector3(0.05f, 0.055f, archHalf * 2f + 0.17f), 0.02f, trimMat);
                    for (int e = -1; e <= 1; e += 2)
                        VisualFactory.Round(t, "ArchTrimSide", new Vector3(s * (outerHalf - 0.012f), (skirtBottom + floorTop) * 0.5f, az + e * (archHalf + 0.045f)), new Vector3(0.05f, skirtH + 0.02f, 0.09f), 0.02f, trimMat);
                }
                // Mud flap behind each rear wheel.
                VisualFactory.Box(t, "MudFlap", new Vector3(s * wheelX, axleR * 0.62f, rearAxleZ - archHalf - 0.035f), new Vector3(wheelW + 0.02f, axleR * 1.1f, 0.03f), AssetLibrary.Rubber);
            }

            // ---- Interior floor and walk surface -------------------------------------------------
            VisualFactory.Round(t, "FloorFinish", new Vector3(0, floorTop - 0.017f, (rearInner + frontInner) * 0.5f), new Vector3(innerHalf * 2f + 0.02f, 0.034f, frontInner - rearInner + 0.02f), 0.008f, AssetLibrary.WoodFloor);
            VisualFactory.Box(t, "FloorCollider", new Vector3(0, floorTop - 0.05f, (rearInner + frontInner) * 0.5f), new Vector3(innerHalf * 2f + 0.04f, 0.1f, frontInner - rearInner + 0.04f), AssetLibrary.WoodFloor, default, true, Layers.Surface);
            // Threshold + exterior step
            VisualFactory.Box(t, "Threshold", new Vector3((doorX0 + doorX1) * 0.5f, floorTop - 0.025f, rearZ + 0.04f), new Vector3(doorW + 0.02f, 0.05f, 0.18f), trimMat, default, true, Layers.Surface);
            VisualFactory.Box(t, "RearStep", new Vector3((doorX0 + doorX1) * 0.5f, 0.17f, rearZ - 0.2f), new Vector3(doorW + 0.16f, 0.34f, 0.38f), trimMat, default, true, Layers.Structure);
            VisualFactory.Box(t, "StepTread", new Vector3((doorX0 + doorX1) * 0.5f, 0.345f, rearZ - 0.2f), new Vector3(doorW + 0.06f, 0.02f, 0.3f), AssetLibrary.MetalLight);

            // ---- Roof ----------------------------------------------------------------------------
            VisualFactory.Box(t, "Roof", new Vector3(0, ceiling + 0.08f, 0f), new Vector3(W + 0.06f, 0.16f, L + 0.08f), upperMat, default, true, Layers.Structure);
            VisualFactory.Box(t, "Headliner", new Vector3(0, ceiling - 0.02f, (rearInner + frontInner) * 0.5f), new Vector3(innerHalf * 2f + 0.02f, 0.035f, frontInner - rearInner + 0.02f), AssetLibrary.Cream);
            // roof rails
            for (int s = -1; s <= 1; s += 2)
                VisualFactory.Box(t, "RoofRail", new Vector3(s * (outerHalf - 0.16f), roofTop + 0.06f, -0.4f), new Vector3(0.05f, 0.05f, livingLen * 0.72f), trimMat);
            if (rv)
            {
                VisualFactory.Round(t, "RoofAC", new Vector3(0, roofTop + 0.11f, -0.5f), new Vector3(0.9f, 0.2f, 1.2f), 0.05f, AssetLibrary.WhitePlastic);
                VisualFactory.Box(t, "ACVent", new Vector3(0, roofTop + 0.11f, -0.5f + 0.605f), new Vector3(0.62f, 0.1f, 0.02f), AssetLibrary.MetalDark);
            }
            else
            {
                VisualFactory.Round(t, "RoofVent", new Vector3(0, roofTop + 0.055f, -0.5f), new Vector3(0.56f, 0.1f, 0.56f), 0.045f, AssetLibrary.WhitePlastic);
                VisualFactory.Round(t, "RoofVentCap", new Vector3(0, roofTop + 0.15f, -0.5f), new Vector3(0.6f, 0.045f, 0.6f), 0.04f, bodyMat);
                VisualFactory.Box(t, "RoofVentGap", new Vector3(0, roofTop + 0.12f, -0.5f), new Vector3(0.42f, 0.03f, 0.42f), AssetLibrary.BlackPlastic);
            }

            // ---- Living box side walls ------------------------------------------------------------
            Vector2[] windows = rv
                ? new[] { new Vector2(0.62f, 1.55f), new Vector2(2.02f, 2.95f), new Vector2(3.42f, 4.35f), new Vector2(4.82f, 5.55f) }
                : new[] { new Vector2(0.7f, 1.65f), new Vector2(2.05f, 3.0f) };
            float sillH = 0.55f, topBand = 0.47f;
            float bandBottom = floorTop + sillH;
            float bandTop = ceiling - topBand;
            float bandH = bandTop - bandBottom;
            for (int s = -1; s <= 1; s += 2)
            {
                float xOuter = s * (outerHalf - wallT * 0.5f);
                float xInner = s * (outerHalf - wallT - 0.008f);
                // lower band, upper band
                VisualFactory.Box(t, "WallLower", new Vector3(xOuter, floorTop + sillH * 0.5f, livingCenter), new Vector3(wallT, sillH, livingLen), bodyMat, default, true, Layers.Structure);
                VisualFactory.Box(t, "WallUpper", new Vector3(xOuter, ceiling - topBand * 0.5f, livingCenter), new Vector3(wallT, topBand, livingLen), upperMat, default, true, Layers.Structure);
                // interior liners
                VisualFactory.Box(t, "Wainscot", new Vector3(xInner, floorTop + sillH * 0.5f, livingCenter), new Vector3(0.018f, sillH - 0.01f, livingLen - 0.02f), AssetLibrary.InteriorWood);
                VisualFactory.Box(t, "UpperLiner", new Vector3(xInner, ceiling - topBand * 0.5f, livingCenter), new Vector3(0.018f, topBand - 0.01f, livingLen - 0.02f), AssetLibrary.Cream);
                VisualFactory.Box(t, "TrimBand", new Vector3(s * (innerHalf - 0.045f), floorTop + sillH - 0.02f, livingCenter), new Vector3(0.07f, 0.035f, livingLen - 0.02f), AssetLibrary.WoodTrim);
                VisualFactory.Box(t, "TrimTop", new Vector3(s * (innerHalf - 0.045f), ceiling - topBand + 0.015f, livingCenter), new Vector3(0.07f, 0.03f, livingLen - 0.02f), AssetLibrary.WoodTrim);
                // exterior stripe on the lower band
                float stripeY = rv ? floorTop + 0.33f : floorTop + 0.47f;
                float stripeH = rv ? 0.17f : 0.055f;
                VisualFactory.Box(t, "Stripe", new Vector3(s * (outerHalf + 0.006f), stripeY, livingCenter), new Vector3(0.015f, stripeH, livingLen + 0.01f), stripeMat);
                // window band: pillars + glass
                float cursor = 0f;
                for (int wi = 0; wi < windows.Length; wi++)
                {
                    float a = windows[wi].x, b = windows[wi].y;
                    if (a > cursor)
                        VisualFactory.Box(t, "Pillar", new Vector3(xOuter, bandBottom + bandH * 0.5f, rearZ + (cursor + a) * 0.5f), new Vector3(wallT, bandH, a - cursor), bodyMat, default, true, Layers.Structure);
                    float gapLen = b - a; float midZ = rearZ + (a + b) * 0.5f;
                    VisualFactory.Box(t, "WindowGlass", new Vector3(s * (outerHalf - 0.032f), bandBottom + bandH * 0.5f, midZ), new Vector3(0.025f, bandH, gapLen), AssetLibrary.Glass, default, true, Layers.Structure, false);
                    // thin window frame
                    VisualFactory.Box(t, "FrameB", new Vector3(s * (outerHalf + 0.008f), bandBottom - 0.015f, midZ), new Vector3(0.03f, 0.035f, gapLen + 0.06f), trimMat);
                    VisualFactory.Box(t, "FrameT", new Vector3(s * (outerHalf + 0.008f), bandTop + 0.015f, midZ), new Vector3(0.03f, 0.035f, gapLen + 0.06f), trimMat);
                    cursor = b;
                }
                if (cursor < livingLen)
                    VisualFactory.Box(t, "PillarEnd", new Vector3(xOuter, bandBottom + bandH * 0.5f, rearZ + (cursor + livingLen) * 0.5f), new Vector3(wallT, bandH, livingLen - cursor), bodyMat, default, true, Layers.Structure);
            }

            // ---- Rear wall with a real door opening ------------------------------------------------
            {
                float zr = rearZ + wallT * 0.5f;
                float leftW = doorX0 + outerHalf;
                VisualFactory.Box(t, "RearLeft", new Vector3(-outerHalf + leftW * 0.5f, floorTop + interiorH * 0.5f, zr), new Vector3(leftW, interiorH, wallT), bodyMat, default, true, Layers.Structure);
                float rightW = outerHalf - doorX1;
                VisualFactory.Box(t, "RearRight", new Vector3(doorX1 + rightW * 0.5f, floorTop + interiorH * 0.5f, zr), new Vector3(rightW, interiorH, wallT), bodyMat, default, true, Layers.Structure);
                float headH = interiorH - doorH;
                VisualFactory.Box(t, "RearHeader", new Vector3((doorX0 + doorX1) * 0.5f, floorTop + doorH + headH * 0.5f, zr), new Vector3(doorW, headH, wallT), bodyMat, default, true, Layers.Structure);
                // door frame trim
                VisualFactory.Box(t, "DoorFrameL", new Vector3(doorX0 - 0.03f, floorTop + doorH * 0.5f, rearZ - 0.012f), new Vector3(0.06f, doorH + 0.08f, 0.03f), trimMat);
                VisualFactory.Box(t, "DoorFrameR", new Vector3(doorX1 + 0.03f, floorTop + doorH * 0.5f, rearZ - 0.012f), new Vector3(0.06f, doorH + 0.08f, 0.03f), trimMat);
                VisualFactory.Box(t, "DoorFrameT", new Vector3((doorX0 + doorX1) * 0.5f, floorTop + doorH + 0.035f, rearZ - 0.012f), new Vector3(doorW + 0.12f, 0.07f, 0.03f), trimMat);
                // interior rear trim / window on the solid left side
                float iw = Mathf.Min(0.62f, leftW - 0.26f);
                if (iw > 0.2f)
                {
                    VisualFactory.Round(t, "RearWindow", new Vector3(-outerHalf + leftW * 0.5f, floorTop + 1.35f, zr + wallT * 0.5f + 0.008f), new Vector3(iw, 0.5f, 0.028f), 0.04f, AssetLibrary.ScreenOff);
                    VisualFactory.Box(t, "RearWindowTrim", new Vector3(-outerHalf + leftW * 0.5f, floorTop + 1.35f, zr + wallT * 0.5f + 0.004f), new Vector3(iw + 0.08f, 0.58f, 0.02f), AssetLibrary.TrimWhite);
                }
                // Rear door, hinged at the right edge. It starts open and closes with [E].
                var hinge = new GameObject("RearDoor");
                hinge.transform.SetParent(t, false); hinge.transform.localPosition = new Vector3(doorX1, floorTop, rearZ - 0.01f);
                hinge.layer = Layers.Structure;
                hinge.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // closed: the door covers the doorway
                VisualFactory.Round(hinge.transform, "DoorSkin", new Vector3(doorW * 0.5f, doorH * 0.5f, 0), new Vector3(doorW, doorH, 0.06f), 0.03f, bodyMat);
                VisualFactory.Round(hinge.transform, "DoorTrim", new Vector3(doorW * 0.5f, doorH * 0.5f, 0.033f), new Vector3(doorW * 0.82f, doorH * 0.88f, 0.012f), 0.02f, AssetLibrary.InteriorWood);
                VisualFactory.Round(hinge.transform, "DoorGlass", new Vector3(doorW * 0.5f, doorH * 0.65f, 0.04f), new Vector3(doorW * 0.62f, doorH * 0.34f, 0.012f), 0.02f, AssetLibrary.ScreenOff, default, false);
                VisualFactory.Box(hinge.transform, "DoorHandle", new Vector3(doorW - 0.13f, doorH * 0.48f, -0.055f), new Vector3(0.035f, 0.17f, 0.035f), AssetLibrary.Chrome);
                var doorCol = hinge.AddComponent<BoxCollider>();
                doorCol.center = new Vector3(doorW * 0.5f, doorH * 0.5f + 0.02f, 0f);
                doorCol.size = new Vector3(doorW - 0.02f, doorH, 0.1f);
                var rearDoor = hinge.AddComponent<DoorInteractable>();
                rearDoor.Label = "rear door";
                rearDoor.Initialize(hinge.transform, -90f);   // open: straight back along the rear, clear of the doorway
                rearDoor.IsOpen = !derelict;                  // a wreck waits with its rear door shut behind the boards
                // tail lights
                for (int s = -1; s <= 1; s += 2)
                {
                    VisualFactory.Round(t, "TailLightBezel", new Vector3(s * (outerHalf - 0.16f), floorTop + 0.36f, rearZ - 0.002f), new Vector3(0.22f, 0.34f, 0.03f), 0.03f, AssetLibrary.Chrome);
                    VisualFactory.Round(t, "TailLight", new Vector3(s * (outerHalf - 0.16f), floorTop + 0.36f, rearZ - 0.014f), new Vector3(0.17f, 0.28f, 0.035f), 0.03f, tailMat);
                    VisualFactory.Round(t, "TailIndicator", new Vector3(s * (outerHalf - 0.16f), floorTop + 0.2f, rearZ - 0.014f), new Vector3(0.13f, 0.07f, 0.032f), 0.025f, AssetLibrary.IndicatorAmber);
                }
            }

            // ---- Front living wall (separates the cab). Plain and flush: nothing sticks into the living space. ----
            VisualFactory.Box(t, "FrontWall", new Vector3(0, floorTop + interiorH * 0.5f, livingFrontZ - wallT * 0.5f), new Vector3(W - 0.02f, interiorH, wallT), AssetLibrary.Cream, default, true, Layers.Structure);

            // ---- Cab exterior ------------------------------------------------------------------------
            float hoodTop = floorTop + 0.555f;
            float cabRoofY = floorTop + 1.82f;
            float hoodLen = rv ? 0.78f : 0.92f;
            float windshieldZ = livingFrontZ + cabLen * 0.5f + 0.03f;   // centre of the windshield
            float doorEndZ = windshieldZ - 0.02f;                        // front edge of the cab door
            Vector3 cabCenter = new Vector3(0, 0, livingFrontZ + cabLen * 0.5f);
            VisualFactory.Round(t, "CabHood", new Vector3(0, floorTop + 0.29f, frontZ - hoodLen * 0.5f - 0.02f), new Vector3(W - 0.18f, 0.55f, hoodLen), 0.1f, bodyMat);
            VisualFactory.Box(t, "CabNose", new Vector3(0, floorTop + 0.12f, frontZ - 0.07f), new Vector3(W - 0.08f, 0.58f, 0.2f), bodyMat, default, true, Layers.Structure);
            VisualFactory.Round(t, "Grille", new Vector3(0, floorTop + 0.28f, frontZ + 0.04f), new Vector3(0.86f, 0.28f, 0.03f), 0.025f, AssetLibrary.BlackPlastic);
            for (int i = -1; i <= 1; i++)
                VisualFactory.Box(t, "GrilleBar", new Vector3(0, floorTop + 0.28f + i * 0.07f, frontZ + 0.06f), new Vector3(0.8f, 0.022f, 0.02f), AssetLibrary.Chrome);
            VisualFactory.Round(t, "GrilleBadge", new Vector3(0, floorTop + 0.28f, frontZ + 0.075f), new Vector3(0.15f, 0.085f, 0.03f), 0.02f, AssetLibrary.Chrome);
            VisualFactory.Round(t, "GrilleBadgeInset", new Vector3(0, floorTop + 0.28f, frontZ + 0.088f), new Vector3(0.09f, 0.045f, 0.02f), 0.01f, AssetLibrary.AccentTeal);
            for (int s = -1; s <= 1; s += 2)
            {
                VisualFactory.Round(t, "HeadlightBezel", new Vector3(s * (outerHalf - 0.28f), floorTop + 0.31f, frontZ + 0.03f), new Vector3(0.37f, 0.21f, 0.045f), 0.075f, AssetLibrary.Chrome);
                VisualFactory.Round(t, "Headlight", new Vector3(s * (outerHalf - 0.28f), floorTop + 0.31f, frontZ + 0.05f), new Vector3(0.31f, 0.155f, 0.065f), 0.065f, lensMat);
                VisualFactory.Round(t, "HeadlightInner", new Vector3(s * (outerHalf - 0.28f), floorTop + 0.31f, frontZ + 0.075f), new Vector3(0.15f, 0.09f, 0.03f), 0.03f, AssetLibrary.WhitePlastic);
                VisualFactory.Round(t, "Indicator", new Vector3(s * (outerHalf - 0.07f), floorTop + 0.31f, frontZ + 0.05f), new Vector3(0.09f, 0.15f, 0.06f), 0.045f, AssetLibrary.IndicatorAmber);
                VisualFactory.Round(t, "FogLightBezel", new Vector3(s * (outerHalf - 0.28f), floorTop - 0.05f, frontZ + 0.11f), new Vector3(0.2f, 0.105f, 0.04f), 0.04f, AssetLibrary.BlackPlastic);
                VisualFactory.Round(t, "FogLight", new Vector3(s * (outerHalf - 0.28f), floorTop - 0.05f, frontZ + 0.125f), new Vector3(0.14f, 0.065f, 0.035f), 0.03f, AssetLibrary.HeadlightOn);
                // Cab door: panel below the window, tinted glass and a top band up to the roof.
                AddPanel(t, "CabDoorLower", s * (outerHalf - wallT * 0.5f), wallT, livingFrontZ, doorEndZ, floorTop, floorTop + 0.96f, bodyMat, Layers.Structure);
                AddPanel(t, "CabDoorUpper", s * (outerHalf - wallT * 0.5f), wallT, livingFrontZ, doorEndZ, floorTop + 1.54f, cabRoofY - 0.05f, bodyMat, Layers.Structure);
                VisualFactory.Round(t, "CabSideGlass", new Vector3(s * (outerHalf - 0.035f), floorTop + 1.26f, (livingFrontZ + doorEndZ) * 0.5f), new Vector3(0.04f, 0.58f, Mathf.Max(0.3f, (doorEndZ - livingFrontZ) * 0.8f)), 0.04f, AssetLibrary.ScreenOff, new Vector3(0, 0, s * -3f));
                // Door seams and handle.
                float seamY = floorTop + (1.53f - skirtH + 0.02f) * 0.5f, seamH = 1.53f + skirtH - 0.02f;
                VisualFactory.Box(t, "DoorSeam", new Vector3(s * (outerHalf + 0.006f), seamY, livingFrontZ + 0.07f), new Vector3(0.012f, seamH, 0.016f), AssetLibrary.BlackPlastic, default, false, -1, false);
                VisualFactory.Box(t, "DoorSeam", new Vector3(s * (outerHalf + 0.006f), seamY, doorEndZ - 0.06f), new Vector3(0.012f, seamH, 0.016f), AssetLibrary.BlackPlastic, default, false, -1, false);
                VisualFactory.Box(t, "DoorHandle", new Vector3(s * (outerHalf + 0.016f), floorTop + 0.86f, doorEndZ - 0.2f), new Vector3(0.03f, 0.04f, 0.15f), AssetLibrary.BlackPlastic);
                // Fender over the front wheel, level with the hood.
                AddPanel(t, "CabFender", s * (outerHalf - wallT * 0.5f), wallT, doorEndZ - 0.04f, frontZ, floorTop, hoodTop, bodyMat, Layers.Structure);
                // mirror
                VisualFactory.Box(t, "MirrorArm", new Vector3(s * (outerHalf + 0.08f), floorTop + 1.24f, livingFrontZ + 0.3f), new Vector3(0.2f, 0.035f, 0.045f), trimMat);
                VisualFactory.Round(t, "Mirror", new Vector3(s * (outerHalf + 0.19f), floorTop + 1.23f, livingFrontZ + 0.3f), new Vector3(0.07f, 0.26f, 0.18f), 0.035f, bodyMat);
                // A pillar beside the windshield
                VisualFactory.Round(t, "APillar", new Vector3(s * (outerHalf - 0.07f), floorTop + 1.12f, windshieldZ - 0.02f), new Vector3(0.075f, 1.34f, 0.095f), 0.035f, bodyMat, new Vector3(-34f, 0, 0));
            }
            // Windshield
            VisualFactory.Round(t, "Windshield", new Vector3(0, floorTop + 1.115f, windshieldZ), new Vector3(W - 0.26f, 1.3f, 0.055f), 0.07f, AssetLibrary.ScreenOff, new Vector3(-34f, 0, 0));
            VisualFactory.Round(t, "CabRoof", new Vector3(0, cabRoofY, livingFrontZ + cabLen * 0.5f), new Vector3(W - 0.12f, 0.13f, cabLen * 0.82f), 0.06f, upperMat);
            VisualFactory.Round(t, "CabRoofCap", new Vector3(0, cabRoofY + 0.075f, livingFrontZ + cabLen * 0.5f - 0.02f), new Vector3(W - 0.08f, 0.09f, cabLen * 0.92f), 0.04f, upperMat);
            VisualFactory.Box(t, "CabLowerSideTrim", new Vector3(0, floorTop + 0.02f, cabCenter.z), new Vector3(W - 0.02f, 0.06f, cabLen), trimMat);

            if (rv)
            {
                // Class C over-cab bunk
                float overLen = 1.5f;
                float overY = floorTop + 1.84f;
                VisualFactory.Round(t, "OverCabBunk", new Vector3(0, overY, livingFrontZ + overLen * 0.5f), new Vector3(W - 0.04f, 0.7f, overLen), 0.11f, bodyMat);
                VisualFactory.Round(t, "OverCabWindow", new Vector3(0, overY + 0.02f, livingFrontZ + overLen + 0.006f), new Vector3(0.8f, 0.26f, 0.035f), 0.03f, AssetLibrary.ScreenOff);
                VisualFactory.Box(t, "OverCabStripe", new Vector3(0, overY - 0.25f, livingFrontZ + overLen + 0.008f), new Vector3(W - 0.28f, 0.06f, 0.025f), stripeMat);
                VisualFactory.Box(t, "RVStripeFront", new Vector3(0, floorTop + 0.33f, frontZ + 0.011f), new Vector3(W - 0.2f, 0.17f, 0.02f), stripeMat);
            }
            else
            {
                // A small roof spoiler over the cab
                VisualFactory.Round(t, "CabSpoiler", new Vector3(0, cabRoofY + 0.09f, livingFrontZ + 0.02f), new Vector3(W - 0.1f, 0.09f, 0.3f), 0.04f, bodyMat);
            }

            // ---- Realism details: rounded roof cap, corner posts, trim, curtains, wipers, antenna, hitch ----
            VisualFactory.Round(t, "RoofShell", new Vector3(0, ceiling + 0.1f, 0f), new Vector3(W + 0.1f, 0.16f, L + 0.12f), 0.075f, upperMat);
            for (int s = -1; s <= 1; s += 2)
            {
                float xs = s * (outerHalf + 0.02f);
                // Drip rail along the roof edge and chrome belt line under the windows.
                VisualFactory.Round(t, "DripRail", new Vector3(xs, ceiling + 0.035f, 0f), new Vector3(0.04f, 0.04f, L + 0.04f), 0.015f, AssetLibrary.MetalLight);
                VisualFactory.Box(t, "BeltLine", new Vector3(s * (outerHalf + 0.008f), bandBottom - 0.035f, livingCenter), new Vector3(0.022f, 0.028f, livingLen), AssetLibrary.Chrome);
                // Amber side markers and a red rear reflector.
                VisualFactory.Round(t, "SideMarkerFront", new Vector3(s * (outerHalf + 0.01f), floorTop + 0.14f, frontZ - 0.32f), new Vector3(0.022f, 0.055f, 0.11f), 0.018f, AssetLibrary.IndicatorAmber);
                VisualFactory.Round(t, "SideMarkerRear", new Vector3(s * (outerHalf + 0.01f), floorTop + 0.14f, rearZ + 0.32f), new Vector3(0.022f, 0.055f, 0.11f), 0.018f, AssetLibrary.IndicatorAmber);
                VisualFactory.Round(t, "RearReflector", new Vector3(s * (outerHalf - 0.09f), floorTop - 0.19f, rearZ - 0.012f), new Vector3(0.12f, 0.045f, 0.025f), 0.018f, AssetLibrary.AccentRed);
                // Rounded corner posts on the living box soften the hard corners.
                for (int e = 0; e < 2; e++)
                {
                    float cz = e == 0 ? rearZ + 0.04f : livingFrontZ - 0.04f;
                    VisualFactory.Round(t, "CornerLower", new Vector3(s * (outerHalf - 0.04f), floorTop + sillH * 0.5f + 0.01f, cz), new Vector3(0.135f, sillH + 0.03f, 0.135f), 0.06f, bodyMat);
                    VisualFactory.Round(t, "CornerUpper", new Vector3(s * (outerHalf - 0.04f), (bandTop + ceiling) * 0.5f, cz), new Vector3(0.135f, ceiling - bandTop + 0.03f, 0.135f), 0.06f, upperMat);
                }
                // Mirrors: chrome face on the back of the mirror head.
                VisualFactory.Round(t, "MirrorGlass", new Vector3(s * (outerHalf + 0.19f), floorTop + 1.23f, livingFrontZ + 0.203f), new Vector3(0.125f, 0.21f, 0.02f), 0.02f, AssetLibrary.Chrome);
                // Round fuel cap on the driver side (non-RV) or both sides (RV).
                if (rv || s < 0)
                    VisualFactory.Prim(t, PrimitiveType.Cylinder, "FuelCap", new Vector3(s * (outerHalf + 0.002f), floorTop + 0.22f, livingCenter + 1.15f), new Vector3(0.17f, 0.012f, 0.17f), AssetLibrary.Chrome, new Vector3(0f, 0f, 90f));

                // Curtains: a gathered panel at each window edge and a soft valance over the top, inside the glass.
                for (int wi = 0; wi < windows.Length; wi++)
                {
                    float a = windows[wi].x, b = windows[wi].y;
                    float gap = b - a, midZ = rearZ + (a + b) * 0.5f;
                    float cy = bandBottom + bandH * 0.5f;
                    VisualFactory.Round(t, "CurtainRear", new Vector3(s * (innerHalf - 0.055f), cy, rearZ + a + 0.1f), new Vector3(0.05f, bandH + 0.06f, Mathf.Min(0.2f, gap * 0.32f)), 0.02f, AssetLibrary.Curtain);
                    VisualFactory.Round(t, "CurtainFront", new Vector3(s * (innerHalf - 0.055f), cy, rearZ + b - 0.1f), new Vector3(0.05f, bandH + 0.06f, Mathf.Min(0.2f, gap * 0.32f)), 0.02f, AssetLibrary.Curtain);
                    VisualFactory.Round(t, "CurtainValance", new Vector3(s * (innerHalf - 0.05f), bandTop - 0.07f, midZ), new Vector3(0.05f, 0.17f, gap - 0.02f), 0.02f, AssetLibrary.Curtain);
                    VisualFactory.Box(t, "CurtainRod", new Vector3(s * (innerHalf - 0.055f), bandTop + 0.035f, midZ), new Vector3(0.02f, 0.02f, gap + 0.04f), AssetLibrary.Chrome);
                }
            }
            // Windshield wipers, antenna and exhaust.
            Vector3 glassC = new Vector3(0f, floorTop + 1.115f, windshieldZ);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 wp = glassC + new Vector3(s * 0.3f, -0.35f, 0.29f);
                VisualFactory.Box(t, "WiperBlade", wp, new Vector3(0.032f, 0.56f, 0.028f), AssetLibrary.BlackPlastic, new Vector3(-34f, 0f, s * 38f), false, -1, false);
                VisualFactory.Box(t, "WiperArm", glassC + new Vector3(s * 0.48f, -0.5f, 0.33f), new Vector3(0.028f, 0.26f, 0.028f), AssetLibrary.MetalDark, new Vector3(-34f, 0f, s * 20f), false, -1, false);
            }
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "Antenna", new Vector3(outerHalf - 0.16f, hoodTop + 0.42f, frontZ - 0.5f), new Vector3(0.012f, 0.42f, 0.012f), AssetLibrary.MetalDark, new Vector3(-8f, 0f, 6f));
            VisualFactory.Prim(t, PrimitiveType.Sphere, "AntennaBase", new Vector3(outerHalf - 0.16f, hoodTop + 0.02f, frontZ - 0.5f), Vector3.one * 0.05f, AssetLibrary.BlackPlastic);
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "Exhaust", new Vector3(0.58f, floorTop - 0.36f, rearZ - 0.13f), new Vector3(0.065f, 0.14f, 0.065f), AssetLibrary.MetalDark, new Vector3(90f, 0f, 0f));
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "ExhaustTip", new Vector3(0.58f, floorTop - 0.36f, rearZ - 0.275f), new Vector3(0.075f, 0.03f, 0.075f), AssetLibrary.Chrome, new Vector3(90f, 0f, 0f));
            VisualFactory.Round(t, "TowHitch", new Vector3(0f, floorTop - 0.35f, rearZ - 0.11f), new Vector3(0.13f, 0.1f, 0.24f), 0.02f, AssetLibrary.MetalDark);
            VisualFactory.Prim(t, PrimitiveType.Sphere, "TowBall", new Vector3(0f, floorTop - 0.33f, rearZ - 0.25f), Vector3.one * 0.075f, AssetLibrary.Chrome);
            VisualFactory.Round(t, "ThirdBrakeLight", new Vector3(0f, ceiling + 0.06f, rearZ - 0.065f), new Vector3(0.36f, 0.04f, 0.035f), 0.015f, tailMat, default, false);
            VisualFactory.Round(t, "FrontSpoiler", new Vector3(0f, floorTop - 0.385f, frontZ + 0.06f), new Vector3(W - 0.14f, 0.095f, 0.16f), 0.03f, AssetLibrary.BlackPlastic);
            // Rolled awning case on the passenger side.
            VisualFactory.Round(t, "AwningCase", new Vector3(outerHalf + 0.07f, ceiling - 0.085f, livingCenter + 0.15f), new Vector3(0.12f, 0.14f, livingLen * 0.66f), 0.045f, AssetLibrary.WhitePlastic);
            for (int e = -1; e <= 1; e += 2)
                VisualFactory.Round(t, "AwningCap", new Vector3(outerHalf + 0.07f, ceiling - 0.085f, livingCenter + 0.15f + e * (livingLen * 0.33f)), new Vector3(0.135f, 0.155f, 0.04f), 0.02f, AssetLibrary.MetalLight);

            // ---- Free-asset helpers for the wreck and the upgrade parts ---------------------------------
            // Poly Haven models (toolbox, cardboard boxes) are placed on a small holder so their base sits on it.
            Transform PhHolder(Transform parent, string name, string key, float fit, Vector3 localPos, float yawDeg)
            {
                var holder = new GameObject(name); holder.transform.SetParent(parent, false);
                holder.transform.localPosition = localPos; holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                VisualFactory.PH(holder.transform, key, fit);
                return holder.transform;
            }

            if (derelict)
            {
                var wv = root.AddComponent<VehicleWreckVisuals>();

                // Derelict shell: swap paint, glass and trim for rusted versions; the clean ones are kept for step 2.
                var swap = new Dictionary<Material, Material>
                {
                    { AssetLibrary.BodyTeal, AssetLibrary.RustBody }, { AssetLibrary.BodyWhite, AssetLibrary.RustBody },
                    { AssetLibrary.BodyStripe, AssetLibrary.RustStripe }, { AssetLibrary.Glass, AssetLibrary.BrokenGlass },
                    { AssetLibrary.ScreenOff, AssetLibrary.BrokenGlass }, { AssetLibrary.Chrome, AssetLibrary.RustMetal },
                    { AssetLibrary.MetalLight, AssetLibrary.RustMetal }, { AssetLibrary.TrimWhite, AssetLibrary.FadedPaint },
                    { AssetLibrary.Cream, AssetLibrary.GrimePaint }, { AssetLibrary.InteriorWood, AssetLibrary.DirtWood },
                    { AssetLibrary.WoodFloor, AssetLibrary.DirtFloor }, { AssetLibrary.WoodTrim, AssetLibrary.DirtWood },
                    { AssetLibrary.WhitePlastic, AssetLibrary.FadedPaint }, { AssetLibrary.BodyCream, AssetLibrary.FadedPaint },
                    { AssetLibrary.HeadlightOn, AssetLibrary.FadedPaint }, { AssetLibrary.TailLightOn, AssetLibrary.BrokenGlass },
                    { AssetLibrary.IndicatorAmber, AssetLibrary.FadedPaint }, { AssetLibrary.Curtain, AssetLibrary.GrimePaint },
                    { AssetLibrary.BrakeDisc, AssetLibrary.RustMetal },
                };
                foreach (var rend in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = rend.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || !swap.TryGetValue(mats[i], out var dm) || dm == null) continue;
                        wv.RegisterSwap(rend, i, mats[i], dm); mats[i] = dm; changed = true;
                    }
                    if (changed) rend.sharedMaterials = mats;
                }

                float doorMidX = (doorX0 + doorX1) * 0.5f, boardY = floorTop + doorH * 0.5f;

                // ---- Step 1 removes this group: tarp, junk and the boarded rear doorway --------------------
                var debris = new GameObject("WreckDebris"); debris.transform.SetParent(t, false);
                VisualFactory.Round(debris.transform, "TarpTop", new Vector3(0f, roofTop + 0.07f, -0.4f), new Vector3(W + 0.34f, 0.09f, L * 0.62f), 0.04f, AssetLibrary.TarpCloth);
                for (int s = -1; s <= 1; s += 2)
                    VisualFactory.Round(debris.transform, "TarpSide", new Vector3(s * (outerHalf + 0.06f), floorTop + 1.0f, -0.4f), new Vector3(0.05f, 1.4f, L * 0.62f), 0.02f, AssetLibrary.TarpCloth, new Vector3(0f, 0f, s * -2f));
                // Boards nailed across the rear door (with a collider, so nobody can walk in yet).
                VisualFactory.Box(debris.transform, "DoorBoardA", new Vector3(doorMidX, boardY + 0.34f, rearZ - 0.115f), new Vector3(doorW + 0.36f, 0.2f, 0.05f), AssetLibrary.WoodSiding, new Vector3(0f, 0f, 4f), true, Layers.Structure);
                VisualFactory.Box(debris.transform, "DoorBoardB", new Vector3(doorMidX, boardY - 0.3f, rearZ - 0.115f), new Vector3(doorW + 0.36f, 0.2f, 0.05f), AssetLibrary.WoodSiding, new Vector3(0f, 0f, -5f), true, Layers.Structure);
                VisualFactory.Box(debris.transform, "DoorBoardC", new Vector3(doorMidX, boardY, rearZ - 0.165f), new Vector3(0.2f, doorH * 0.95f, 0.05f), AssetLibrary.WoodSiding, new Vector3(0f, 0f, 0f));
                // Junk left inside the living space: Poly Haven boxes and a toolbox, plus a loose plank.
                PhHolder(debris.transform, "JunkBoxA", "cardboard_box_01", 0.6f, new Vector3(-0.35f, floorTop + 0.02f, livingCenter - 0.55f), 22f);
                PhHolder(debris.transform, "JunkBoxB", "cardboard_box_01", 0.5f, new Vector3(0.32f, floorTop + 0.02f, livingCenter + 0.35f), -35f);
                PhHolder(debris.transform, "JunkBoxC", "cardboard_box_01", 0.44f, new Vector3(0.28f, floorTop + 0.02f, livingCenter - 0.95f), 64f);
                PhHolder(debris.transform, "JunkToolbox", "metal_toolbox", 0.52f, new Vector3(-0.2f, floorTop + 0.02f, livingCenter + 0.95f), 12f);
                VisualFactory.Box(debris.transform, "JunkPlank", new Vector3(0f, floorTop + 0.22f, livingCenter), new Vector3(0.22f, 0.05f, 1.7f), AssetLibrary.WoodSiding, new Vector3(0f, 25f, 8f));
                wv.Debris = debris;

                // ---- Step 2 removes this group and restores the clean shell materials ----------------------
                var damage = new GameObject("WreckDamage"); damage.transform.SetParent(t, false);
                for (int s = -1; s <= 1; s += 2)
                {
                    VisualFactory.Round(damage.transform, "RustPatch", new Vector3(s * (outerHalf + 0.007f), floorTop + 0.9f, livingCenter - 0.9f), new Vector3(0.02f, 0.62f, 0.9f), 0.02f, AssetLibrary.RustMetal);
                    VisualFactory.Round(damage.transform, "RustPatch", new Vector3(s * (outerHalf + 0.007f), floorTop + 0.42f, livingCenter + 1.1f), new Vector3(0.02f, 0.5f, 1.1f), 0.02f, AssetLibrary.RustStripe);
                    VisualFactory.Round(damage.transform, "RustPatch", new Vector3(s * (outerHalf + 0.007f), floorTop + 0.2f, rearZ + 0.9f), new Vector3(0.02f, 0.3f, 0.7f), 0.02f, AssetLibrary.RustMetal);
                }
                VisualFactory.Round(damage.transform, "HoodRust", new Vector3(0.35f, floorTop + 0.57f, frontZ - hoodLen * 0.5f), new Vector3(0.8f, 0.035f, 0.5f), 0.02f, AssetLibrary.RustMetal, new Vector3(0f, 12f, 0f));
                VisualFactory.Round(damage.transform, "RoofRust", new Vector3(-0.4f, roofTop + 0.014f, livingCenter + 0.4f), new Vector3(1.2f, 0.03f, 1.5f), 0.02f, AssetLibrary.RustBody);
                VisualFactory.Box(damage.transform, "BoardCabWindow", new Vector3(outerHalf + 0.004f, floorTop + 1.26f, (livingFrontZ + doorEndZ) * 0.5f), new Vector3(0.025f, 0.16f, 0.7f), AssetLibrary.WoodSiding, new Vector3(0f, 0f, 18f));
                wv.Damage = damage;

                // ---- Upgrade 1: roof rack with a Poly Haven toolbox and a cargo case -------------------------
                var rack = new GameObject("UpgradeRack"); rack.transform.SetParent(t, false);
                float rackZ = rearZ + 1.15f;
                for (int s = -1; s <= 1; s += 2)
                    VisualFactory.Box(rack.transform, "RackRail", new Vector3(s * (outerHalf - 0.16f), roofTop + 0.1f, rackZ), new Vector3(0.045f, 0.045f, 2.0f), AssetLibrary.MetalDark);
                for (int i = 0; i < 4; i++)
                {
                    VisualFactory.Box(rack.transform, "RackBar", new Vector3(0f, roofTop + 0.105f, rackZ - 0.8f + i * 0.533f), new Vector3(W - 0.3f, 0.04f, 0.045f), AssetLibrary.MetalDark);
                    VisualFactory.Box(rack.transform, "RackFoot", new Vector3((i % 2 == 0 ? -1f : 1f) * (outerHalf - 0.16f), roofTop + 0.02f, rackZ + (i < 2 ? -0.85f : 0.85f)), new Vector3(0.07f, 0.1f, 0.07f), AssetLibrary.MetalDark);
                }
                PhHolder(rack.transform, "CargoToolbox", "metal_toolbox", 0.56f, new Vector3(-0.35f, roofTop + 0.13f, rackZ - 0.35f), 90f);
                VisualFactory.Round(rack.transform, "CargoCase", new Vector3(0.4f, roofTop + 0.26f, rackZ + 0.3f), new Vector3(0.62f, 0.28f, 0.92f), 0.04f, AssetLibrary.WhitePlastic);
                VisualFactory.Box(rack.transform, "CargoStrap", new Vector3(0.4f, roofTop + 0.26f, rackZ + 0.3f), new Vector3(0.66f, 0.3f, 0.06f), AssetLibrary.FabricDark);
                wv.Rack = rack;

                // ---- Upgrade 2: solar panel on the roof and a warm cabin light -------------------------------
                var solar = new GameObject("UpgradeSolar"); solar.transform.SetParent(t, false);
                float solarZ = livingFrontZ - 1.05f;
                VisualFactory.Box(solar.transform, "SolarFrame", new Vector3(0f, roofTop + 0.11f, solarZ), new Vector3(W - 0.5f, 0.05f, 1.4f), AssetLibrary.MetalLight, new Vector3(-5f, 0f, 0f));
                VisualFactory.Box(solar.transform, "SolarCells", new Vector3(0f, roofTop + 0.145f, solarZ), new Vector3(W - 0.66f, 0.03f, 1.28f), AssetLibrary.SolarPanel, new Vector3(-5f, 0f, 0f));
                for (int s = -1; s <= 1; s += 2)
                    VisualFactory.Box(solar.transform, "SolarGrid", new Vector3(s * 0.3f, roofTop + 0.163f, solarZ), new Vector3(0.02f, 0.02f, 1.28f), AssetLibrary.MetalLight, new Vector3(-5f, 0f, 0f));
                VisualFactory.Box(solar.transform, "SolarLeg", new Vector3(0f, roofTop + 0.055f, solarZ), new Vector3(W - 0.7f, 0.08f, 0.1f), AssetLibrary.MetalDark);
                VisualFactory.Round(solar.transform, "CabinLamp", new Vector3(0f, ceiling - 0.05f, livingCenter), new Vector3(0.5f, 0.045f, 0.22f), 0.02f, AssetLibrary.LampOn);
                var cabinLight = VisualFactory.AddPointLight(solar.transform, "CabinLight", new Vector3(0f, ceiling - 0.35f, livingCenter), new Color(1f, 0.82f, 0.58f), 5.5f, 1.5f);
                cabinLight.enabled = true;
                wv.Solar = solar;

                // ---- Upgrade 3: off-road kit (bull bar, snorkel, spare wheel on the rear door) --------------
                var offroad = new GameObject("UpgradeOffroad"); offroad.transform.SetParent(t, false);
                VisualFactory.Round(offroad.transform, "BullBarTop", new Vector3(0f, floorTop + 0.3f, frontZ + 0.2f), new Vector3(W - 0.36f, 0.075f, 0.075f), 0.03f, AssetLibrary.MetalDark);
                VisualFactory.Round(offroad.transform, "BullBarLow", new Vector3(0f, floorTop - 0.1f, frontZ + 0.2f), new Vector3(W - 0.36f, 0.075f, 0.075f), 0.03f, AssetLibrary.MetalDark);
                for (int s = -1; s <= 1; s += 2)
                {
                    VisualFactory.Round(offroad.transform, "BullBarPost", new Vector3(s * 0.42f, floorTop + 0.1f, frontZ + 0.2f), new Vector3(0.075f, 0.52f, 0.075f), 0.03f, AssetLibrary.MetalDark);
                    VisualFactory.Box(offroad.transform, "BullBarMount", new Vector3(s * 0.42f, floorTop + 0.05f, frontZ + 0.1f), new Vector3(0.06f, 0.06f, 0.18f), AssetLibrary.MetalDark);
                }
                VisualFactory.Box(offroad.transform, "SkidPlate", new Vector3(0f, floorTop - 0.3f, frontZ + 0.12f), new Vector3(W - 0.5f, 0.04f, 0.3f), AssetLibrary.MetalLight, new Vector3(14f, 0f, 0f));
                VisualFactory.Round(offroad.transform, "Snorkel", new Vector3(-(outerHalf - 0.05f), floorTop + 1.05f, windshieldZ - 0.02f), new Vector3(0.085f, 1.42f, 0.085f), 0.03f, AssetLibrary.BlackPlastic, new Vector3(-20f, 0f, 0f));
                VisualFactory.Round(offroad.transform, "SnorkelHead", new Vector3(-(outerHalf - 0.05f), cabRoofY + 0.02f, livingFrontZ + cabLen * 0.62f), new Vector3(0.11f, 0.14f, 0.2f), 0.035f, AssetLibrary.BlackPlastic);
                var spare = BuildWheel(offroad.transform, "SpareWheel", new Vector3(doorMidX, floorTop + 0.95f, rearZ - 0.22f), axleR, wheelW, -1f);
                spare.localRotation = Quaternion.Euler(0f, 90f, 0f);
                wv.Offroad = offroad;

                // Abandoned: the wreck shows debris, hides damage, has no wheels and no upgrades.
                vh.Restorable = true;
                vh.ApplyRestoreVisuals();
            }

            return vh;
        }

        static Transform BuildWheel(Transform parent, string name, Vector3 pos, float radius, float width, float side)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = pos;
            // The pivot itself is upright at rest; VehicleHome.ApplyWheelPose turns it every frame.
            Transform p = pivot.transform;
            // Tyre: cylinder axis along X (the child rotation lays the cylinder down; the pivot spins around X).
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "Tyre", Vector3.zero, new Vector3(radius * 2f, width * 0.5f, radius * 2f), AssetLibrary.Rubber, new Vector3(0, 0, 90));
            // Sidewall ring: a slightly narrower, lighter black band that reads as the tyre shoulder.
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "Sidewall", Vector3.zero, new Vector3(radius * 1.94f, width * 0.47f, radius * 1.94f), AssetLibrary.Rubber, new Vector3(0, 0, 90));
            // Tread lugs around the outer circumference (staggered for a chevron look).
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * 360f;
                float rad = a * Mathf.Deg2Rad;
                float r = radius + 0.006f;
                VisualFactory.Box(p, "Tread", new Vector3((i % 2 == 0 ? -1f : 1f) * width * 0.22f, Mathf.Sin(rad) * r, Mathf.Cos(rad) * r), new Vector3(width * 0.46f, 0.022f, 0.065f), AssetLibrary.Rubber, new Vector3(90f - a, 0f, 0f));
            }
            // Brake disc inboard of the rim, alloy rim, raised chrome lip and dark hub.
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "BrakeDisc", new Vector3(side * (width * 0.1f), 0, 0), new Vector3(radius * 1.0f, width * 0.03f, radius * 1.0f), AssetLibrary.BrakeDisc, new Vector3(0, 0, 90));
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "Rim", new Vector3(side * (width * 0.43f), 0, 0), new Vector3(radius * 1.36f, width * 0.07f, radius * 1.36f), AssetLibrary.MetalLight, new Vector3(0, 0, 90));
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "RimLip", new Vector3(side * (width * 0.495f), 0, 0), new Vector3(radius * 1.42f, width * 0.025f, radius * 1.42f), AssetLibrary.Chrome, new Vector3(0, 0, 90));
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "RimWell", new Vector3(side * (width * 0.505f), 0, 0), new Vector3(radius * 1.26f, width * 0.02f, radius * 1.26f), AssetLibrary.MetalDark, new Vector3(0, 0, 90));
            VisualFactory.Prim(p, PrimitiveType.Cylinder, "Hub", new Vector3(side * (width * 0.52f), 0, 0), new Vector3(radius * 0.5f, width * 0.05f, radius * 0.5f), AssetLibrary.MetalLight, new Vector3(0, 0, 90));
            VisualFactory.Prim(p, PrimitiveType.Sphere, "HubCap", new Vector3(side * (width * 0.55f), 0, 0), Vector3.one * radius * 0.24f, AssetLibrary.Chrome);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                VisualFactory.Box(p, "RimSpoke", new Vector3(side * (width * 0.495f), sx * radius * 0.36f, cz * radius * 0.36f), new Vector3(0.022f, radius * 0.78f, 0.085f), AssetLibrary.MetalDark, new Vector3(i * 72f, 0, 0));
                VisualFactory.Box(p, "SpokeWindow", new Vector3(side * (width * 0.512f), Mathf.Sin(a + 0.63f) * radius * 0.34f, Mathf.Cos(a + 0.63f) * radius * 0.34f), new Vector3(0.02f, radius * 0.5f, 0.075f), AssetLibrary.Chrome, new Vector3(i * 72f + 36f, 0, 0));
                VisualFactory.Prim(p, PrimitiveType.Sphere, "LugNut", new Vector3(side * (width * 0.56f), sx * radius * 0.2f, cz * radius * 0.2f), Vector3.one * radius * 0.09f, AssetLibrary.MetalDark);
            }
            return p;
        }

        /// <summary>Adds a body panel box. z0/z1 are the front and rear limits, y0/y1 the bottom and top.</summary>
        static void AddPanel(Transform t, string name, float x, float thickness, float z0, float z1, float y0, float y1, Material mat, int layer)
        {
            if (z1 - z0 < 0.035f || y1 - y0 < 0.02f) return;
            VisualFactory.Box(t, name, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(thickness, y1 - y0, z1 - z0), mat, default, true, layer);
        }
    }
}
