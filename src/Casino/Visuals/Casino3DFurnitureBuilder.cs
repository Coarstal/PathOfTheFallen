using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    /// <summary>
    /// Sculpts custom 3D Valheim Dvergr Casino furniture meshes mapped to our Nano Banana textures:
    /// - Semicircular leather-railed Blackjack Table with brass rivets, chip rack, card shoe & 4 curved stools
    /// - Oval padded-leather Texas Hold'em Poker Table with 5-card board layout & 4 curved stools
    /// - Shaped mahogany-and-brass European Roulette Table with sunken 3D multi-part spinning wheel & ivory ball
    /// - Carved sunken-gallery Dvergr Dice Table with live 3D tumbling 6-face ivory die
    /// - Arched Black-Marble, Bronze-Geared & Glowing Cyan Eitr-Tube Mechanical Slot Machine with 3 spinning 3D reels & side pull-lever
    /// </summary>
    public static class Casino3DFurnitureBuilder
    {
        public const float TableTopY = 0.82f;
        public const float BjMainCircleRadius = 0.128f;
        public const float BjSideCircleRadius = 0.035f;
        public const float PokerBetCircleRadius = 0.089f;

        /// <summary>
        /// Single source of truth for each Poker seat's 3D betting circle on the oval Poker felt,
        /// UV-matched directly to the 4 golden circles painted on Felt_Poker.png (1024x576).
        /// </summary>
        public static Vector3 GetPokerSeatCircleLocalPosition(int seatIdx)
        {
            Vector2[] pkSpots = new Vector2[4]
            {
                new Vector2(-0.6234f, -0.3258f),
                new Vector2(-0.2004f, -0.4328f),
                new Vector2( 0.2074f, -0.4340f),
                new Vector2( 0.6279f, -0.3258f)
            };
            Vector2 p = pkSpots[Mathf.Clamp(seatIdx, 0, 3)];
            return new Vector3(p.x, TableTopY, p.y);
        }

        /// <summary>
        /// Single source of truth for each Blackjack seat's Center Main Circle (UV-matched to Felt_Blackjack.png 768x432),
        /// Left «Pair» Side-Bet Circle, and Right «21+3» Side-Bet Circle in table-local coordinates.
        /// </summary>
        public static void GetBlackjackSeatCircleLocalPositions(
            int seatIdx,
            out Vector3 mainCirclePos,
            out Vector3 leftPairCirclePos,
            out Vector3 right21Plus3CirclePos,
            out Quaternion seatFacingRot)
        {
            Vector2[] bjSpots = new Vector2[4]
            {
                new Vector2(-0.6111f, -0.4095f),
                new Vector2(-0.2121f, -0.5621f),
                new Vector2( 0.2124f, -0.5621f),
                new Vector2( 0.6100f, -0.4084f)
            };
            int clamped = Mathf.Clamp(seatIdx, 0, 3);

            Vector2 p = bjSpots[clamped];
            mainCirclePos = new Vector3(p.x, TableTopY, p.y);

            // True polar radial frame aimed from the painted main circle straight to the Dealer arc origin (0, TableTopY, 0.44f)
            Vector3 lookDir = new Vector3(0f, TableTopY, 0.44f) - mainCirclePos;
            lookDir.y = 0f;
            seatFacingRot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir.normalized, Vector3.up) : Quaternion.identity;

            Vector3 inward = seatFacingRot * Vector3.forward;
            Vector3 right = seatFacingRot * Vector3.right;

            leftPairCirclePos = mainCirclePos - right * 0.160f - inward * 0.055f;
            right21Plus3CirclePos = mainCirclePos + right * 0.160f - inward * 0.055f;
        }

        public static void BuildTableVisualHierarchy(GameObject root, CasinoGameKind kind)
        {
            if (root == null) return;

            Material matLeather = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_LeatherRail.png", true), 0.12f, 0.42f, Color.white, Color.black);
            Material matWood = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_CarvedOak.png", true), 0.08f, 0.36f, Color.white, Color.black);
            Material matBrass = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_HammeredBrass.png", true), 0.82f, 0.72f, Color.white, Color.black);
            Material matMarble = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_BlackMarble.png", true), 0.35f, 0.65f, Color.white, Color.black);

            if (kind == CasinoGameKind.Blackjack)
            {
                BuildSemicircularBlackjackTable(root.transform, matLeather, matWood, matBrass, matMarble);
            }
            else if (kind == CasinoGameKind.Poker)
            {
                BuildOvalPokerTable(root.transform, matLeather, matWood, matBrass, matMarble);
            }
            else if (kind == CasinoGameKind.Roulette)
            {
                BuildEuropeanRouletteTable(root.transform, matLeather, matWood, matBrass, matMarble);
            }
            else if (kind == CasinoGameKind.Dice)
            {
                BuildDvergrDiceTable(root.transform, matLeather, matWood, matBrass, matMarble);
            }
        }

        // ====================================================================
        // 1) SEMICIRCULAR BLACKJACK «21» TABLE
        // ====================================================================
        private static void BuildSemicircularBlackjackTable(
            Transform root, Material matLeather, Material matWood, Material matBrass, Material matMarble)
        {
            const float rx = 1.18f;
            const float rz = 1.32f;
            const float dealerZ = 0.44f;

            Material matFelt = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Felt_Blackjack.png", false), 0.04f, 0.18f, Color.white, Color.black);

            // Semicircular tabletop felt & underside wood deck
            CreateMeshChild("BlackjackFeltTop", root, Vector3.zero, Quaternion.identity,
                BuildHalfMoonSlabMesh(rx, rz, dealerZ, TableTopY - 0.05f, TableTopY, -0.90f, 0.44f, 36), matFelt);
            CreateMeshChild("BlackjackWoodUnder", root, Vector3.zero, Quaternion.identity,
                BuildHalfMoonSlabMesh(rx + 0.06f, rz + 0.06f, dealerZ + 0.05f, TableTopY - 0.10f, TableTopY - 0.045f, -0.96f, 0.49f, 36), matWood);

            // Curved stitched dark-leather padded armrest rail along the 180-deg player arc
            List<Vector3> arcPts = new List<Vector3>(37);
            for (int i = 0; i <= 36; i++)
            {
                float t = (float)i / 36f * Mathf.PI; // 0 (+X) -> pi/2 (-Z front) -> pi (-X)
                float x = Mathf.Cos(t) * (rx + 0.04f);
                float z = dealerZ - Mathf.Sin(t) * (rz + 0.04f);
                arcPts.Add(new Vector3(x, TableTopY + 0.032f, z));
            }
            CreateMeshChild("LeatherArmrestArc", root, Vector3.zero, Quaternion.identity,
                BuildSweptTubeMesh(arcPts, 0.078f, 0.052f, 12, false), matLeather);

            // Hammered brass rivet studs along the curved leather rail
            for (int i = 1; i < 36; i += 3)
            {
                Vector3 p = arcPts[i];
                CreateMeshChild("BrassStud_" + i, root, p + new Vector3(0f, 0.046f, 0f), Quaternion.identity,
                    BuildCylinderDiscMesh(0.017f, 0.012f, 8), matBrass);
            }

            // Straight dealer mahogany & brass ledge along z = dealerZ
            CreateBoxChild("DealerBackRail", root, new Vector3(0f, TableTopY + 0.024f, dealerZ + 0.04f), Quaternion.identity,
                new Vector3(rx * 2f + 0.16f, 0.068f, 0.09f), matWood);
            CreateBoxChild("DealerBrassTrim", root, new Vector3(0f, TableTopY + 0.059f, dealerZ + 0.04f), Quaternion.identity,
                new Vector3(rx * 2f + 0.12f, 0.012f, 0.04f), matBrass);

            // Curved recessed Dvergr oak apron wall & brass-banded black-marble plinth legs
            BuildCurvedPedestalBase(root, rx * 0.78f, rz * 0.76f, dealerZ - 0.06f, true, matWood, matBrass, matMarble);

            // Dealer Chip Rack (brass frame + 8 colorful chip rolls)
            BuildDealerChipRack(root, new Vector3(0f, TableTopY + 0.012f, dealerZ - 0.11f), matBrass, matWood);

            // Angled Mahogany & Brass Card Shoe (right) + Brass Discard Tray (left)
            BuildCardShoeProp(root, new Vector3(0.68f, TableTopY + 0.005f, dealerZ - 0.16f), Quaternion.Euler(0f, -26f, 0f), matWood, matBrass);
            BuildDiscardHolderProp(root, new Vector3(-0.68f, TableTopY + 0.005f, dealerZ - 0.16f), Quaternion.Euler(0f, 22f, 0f), matBrass);

            // 4 Curved Dvergr Stools + Network/Camera SeatAnchors aligned directly behind the 4 golden betting circles,
            // plus sculpted 3D Left («ПАРА») & Right («21+3») golden side-bet circles flanking each seat's main circle!
            Material matSideGoldRing = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.42f, 0.56f, new Color(0.86f, 0.71f, 0.30f, 1f), new Color(0.12f, 0.09f, 0.02f, 1f));
            Material matSideInnerFelt = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.04f, 0.16f, new Color(0.05f, 0.21f, 0.13f, 1f), Color.black);
            Mesh sideOuterRingMesh = BuildTexturedAnnulusMesh(BjSideCircleRadius - 0.006f, BjSideCircleRadius, 28);
            Mesh sideInnerHairlineMesh = BuildTexturedAnnulusMesh(BjSideCircleRadius - 0.012f, BjSideCircleRadius - 0.0095f, 24);
            Mesh sideInnerDiscMesh = BuildTexturedTopDiscMesh(BjSideCircleRadius - 0.006f, 24);

            // Exact polar angles (126°, 102°, 78°, 54°) matching the 4 painted circles on Felt_Blackjack.png
            float[] seatAnglesDeg = new float[4] { 126f, 102f, 78f, 54f };
            Vector3 lookTarget = new Vector3(0f, TableTopY, 0.16f);
            for (int s = 0; s < 4; s++)
            {
                float rad = seatAnglesDeg[s] * Mathf.Deg2Rad;
                Vector3 stoolPos = new Vector3(Mathf.Cos(rad) * (rx + 0.42f), 0f, dealerZ - Mathf.Sin(rad) * (rz + 0.40f));
                PlaceStoolWithSeatAnchor(root, s, stoolPos, lookTarget);

                Vector3 mainPos, leftPairPos, right213Pos;
                Quaternion seatRot;
                GetBlackjackSeatCircleLocalPositions(s, out mainPos, out leftPairPos, out right213Pos, out seatRot);

                CreateMeshChild("BjSideFeltL_" + s, root, new Vector3(leftPairPos.x, TableTopY + 0.0008f, leftPairPos.z),
                    Quaternion.identity, sideInnerDiscMesh, matSideInnerFelt);
                CreateMeshChild("BjSideRingOuterL_" + s, root, new Vector3(leftPairPos.x, TableTopY + 0.0014f, leftPairPos.z),
                    Quaternion.identity, sideOuterRingMesh, matSideGoldRing);
                CreateMeshChild("BjSideRingInnerL_" + s, root, new Vector3(leftPairPos.x, TableTopY + 0.0014f, leftPairPos.z),
                    Quaternion.identity, sideInnerHairlineMesh, matSideGoldRing);

                CreateMeshChild("BjSideFeltR_" + s, root, new Vector3(right213Pos.x, TableTopY + 0.0008f, right213Pos.z),
                    Quaternion.identity, sideInnerDiscMesh, matSideInnerFelt);
                CreateMeshChild("BjSideRingOuterR_" + s, root, new Vector3(right213Pos.x, TableTopY + 0.0014f, right213Pos.z),
                    Quaternion.identity, sideOuterRingMesh, matSideGoldRing);
                CreateMeshChild("BjSideRingInnerR_" + s, root, new Vector3(right213Pos.x, TableTopY + 0.0014f, right213Pos.z),
                    Quaternion.identity, sideInnerHairlineMesh, matSideGoldRing);
            }
        }

        // ====================================================================
        // 2) OVAL STADIUM TEXAS HOLD'EM POKER TABLE
        // ====================================================================
        private static void BuildOvalPokerTable(
            Transform root, Material matLeather, Material matWood, Material matBrass, Material matMarble)
        {
            const float rx = 1.20f;
            const float rz = 0.70f;

            Material matFelt = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Felt_Poker.png", false), 0.04f, 0.18f, Color.white, Color.black);

            CreateMeshChild("PokerFeltTop", root, Vector3.zero, Quaternion.identity,
                BuildOvalSlabMesh(rx, rz, TableTopY - 0.05f, TableTopY, 44), matFelt);
            CreateMeshChild("PokerWoodUnder", root, Vector3.zero, Quaternion.identity,
                BuildOvalSlabMesh(rx + 0.07f, rz + 0.07f, TableTopY - 0.10f, TableTopY - 0.045f, 44), matWood);

            // Full 360-degree continuous padded dark-leather armrest rail with brass studs
            List<Vector3> loopPts = new List<Vector3>(45);
            for (int i = 0; i < 44; i++)
            {
                float t = (float)i / 44f * Mathf.PI * 2f;
                Vector2 p2 = EvalSuperEllipse(t, rx + 0.04f, rz + 0.04f, 2.35f);
                loopPts.Add(new Vector3(p2.x, TableTopY + 0.032f, p2.y));
            }
            CreateMeshChild("PokerLeatherRail", root, Vector3.zero, Quaternion.identity,
                BuildSweptTubeMesh(loopPts, 0.080f, 0.052f, 12, true), matLeather);

            for (int i = 0; i < 44; i += 4)
            {
                CreateMeshChild("PokerStud_" + i, root, loopPts[i] + new Vector3(0f, 0.047f, 0f), Quaternion.identity,
                    BuildCylinderDiscMesh(0.016f, 0.012f, 8), matBrass);
            }

            // Twin sculpted Dvergr oak, black-marble & brass pedestals
            BuildTwinTablePedestals(root, 0.56f, matWood, matBrass, matMarble);

            // Dealer Chip Rack & Card Shoe on +Z dealer side
            BuildDealerChipRack(root, new Vector3(0f, TableTopY + 0.012f, 0.47f), matBrass, matWood);
            BuildCardShoeProp(root, new Vector3(0.58f, TableTopY + 0.005f, 0.42f), Quaternion.Euler(0f, -20f, 0f), matWood, matBrass);

            // 4 Player Stools along curved -Z & side oval arc aligned directly behind the 4 golden betting circles
            // already painted onto Felt_Poker.png (no duplicate static 3D circles on top of the felt!)
            Vector3[] stoolPositions = new Vector3[4]
            {
                new Vector3(-1.02f, 0f, -0.72f),
                new Vector3(-0.34f, 0f, -1.04f),
                new Vector3( 0.34f, 0f, -1.04f),
                new Vector3( 1.02f, 0f, -0.72f)
            };
            Vector3 boardCenter = new Vector3(0f, TableTopY, 0.05f);
            for (int s = 0; s < 4; s++)
            {
                PlaceStoolWithSeatAnchor(root, s, stoolPositions[s], boardCenter);
            }
        }

        // ====================================================================
        // 3) EUROPEAN ROULETTE TABLE WITH SUNKEN 3D SPINNING WHEEL & BALL
        // ====================================================================
        private static void BuildEuropeanRouletteTable(
            Transform root, Material matLeather, Material matWood, Material matBrass, Material matMarble)
        {
            const float hw = 1.28f;
            const float hd = 0.64f;

            Material matFelt = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Felt_Roulette.png", false), 0.04f, 0.18f, Color.white, Color.black);
            Material matBowl = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Roulette_Bowl.png", false), 0.25f, 0.62f, Color.white, Color.black);
            Material matRotor = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Roulette_Rotor.png", false), 0.35f, 0.68f, Color.white, Color.black);
            Material matIvory = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.10f, 0.88f, new Color(0.98f, 0.96f, 0.90f, 1f), new Color(0.18f, 0.16f, 0.12f));

            // Main tabletop with Nano Banana Felt_Roulette (left wheel zone + right 0..36 golden grid)
            CreateMeshChild("RouletteFeltTop", root, Vector3.zero, Quaternion.identity,
                BuildRoundedRectSlabMesh(hw, hd, 0.16f, TableTopY - 0.05f, TableTopY, 28), matFelt);
            CreateMeshChild("RouletteWoodDeck", root, Vector3.zero, Quaternion.identity,
                BuildRoundedRectSlabMesh(hw + 0.08f, hd + 0.08f, 0.20f, TableTopY - 0.12f, TableTopY - 0.045f, 28), matWood);

            // Molded mahogany & padded leather outer gallery rails with hammered brass corner plates
            List<Vector3> perim = BuildRoundedRectPerimeterPoints(hw + 0.045f, hd + 0.045f, 0.18f, TableTopY + 0.032f, 32);
            CreateMeshChild("RouletteOuterRail", root, Vector3.zero, Quaternion.identity,
                BuildSweptTubeMesh(perim, 0.068f, 0.048f, 10, true), matWood);

            // Brass divider molding cleanly separating the left wheel bay from the green «0» betting cell (0 starts at X = -0.311f)
            CreateBoxChild("WheelBayBrassDivider", root, new Vector3(-0.344f, TableTopY + 0.014f, 0f), Quaternion.identity,
                new Vector3(0.024f, 0.028f, hd * 1.86f), matBrass);

            // Twin heavy carved Dvergr pedestals underneath
            BuildTwinTablePedestals(root, 0.74f, matWood, matBrass, matMarble);

            // ---- SUNKEN 3D MULTI-PART EUROPEAN ROULETTE WHEEL (CENTERED IN LEFT BAY, ZERO OVERLAP ON «0»!) ----
            Vector3 wheelCenter = new Vector3(-0.796f, TableTopY + 0.008f, 0.0f);
            Transform wheelRoot = new GameObject("RouletteWheelAssembly").transform;
            wheelRoot.SetParent(root, false);
            wheelRoot.localPosition = wheelCenter;
            wheelRoot.localScale = new Vector3(0.88f, 0.88f, 0.88f);

            Material matDarkWell = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.12f, 0.28f, new Color(0.08f, 0.05f, 0.04f, 1f), Color.black);

            // Deep recessed dark floor well 36mm below the rotor + hollow annular outer bowl ring (NO overlapping disc under the rotor!)
            CreateMeshChild("RouletteDeepWellFloor", wheelRoot, new Vector3(0f, 0.006f, 0f), Quaternion.identity,
                BuildTexturedTopDiscMesh(0.44f, 36), matDarkWell);
            CreateMeshChild("RouletteOuterBowlRing", wheelRoot, new Vector3(0f, 0.034f, 0f), Quaternion.identity,
                BuildTexturedAnnulusMesh(0.316f, 0.45f, 48), matBowl);
            CreateMeshChild("RouletteMahoganyCollar", wheelRoot, new Vector3(0f, 0.017f, 0f), Quaternion.identity,
                BuildHollowWallCylinderMesh(0.45f, 0.465f, 0.036f, 36), matWood);
            CreateMeshChild("RouletteBrassRimRing", wheelRoot, new Vector3(0f, 0.040f, 0f), Quaternion.identity,
                BuildTorusRingMesh(0.454f, 0.013f, 36, 8), matBrass);

            // Live Rotating 37-Pocket Inner Rotor Pivot cleanly elevated at y=0.042f with zero geometry directly beneath it!
            Transform rotorPivot = new GameObject("WheelRotorPivot").transform;
            rotorPivot.SetParent(wheelRoot, false);
            rotorPivot.localPosition = new Vector3(0f, 0.042f, 0f);

            CreateMeshChild("RouletteRotor37Disc", rotorPivot, Vector3.zero, Quaternion.identity,
                BuildTexturedTopDiscMesh(0.322f, 48), matRotor);

            // 3D Turned Brass Center Turret Spindle & 4 Crossbars (rotates together with WheelRotorPivot!)
            CreateMeshChild("TurretBase", rotorPivot, new Vector3(0f, 0.025f, 0f), Quaternion.identity,
                BuildCylinderDiscMesh(0.055f, 0.050f, 16), matBrass);
            CreateMeshChild("TurretShaft", rotorPivot, new Vector3(0f, 0.072f, 0f), Quaternion.identity,
                BuildCylinderDiscMesh(0.024f, 0.085f, 14), matBrass);
            CreateMeshChild("TurretFinial", rotorPivot, new Vector3(0f, 0.122f, 0f), Quaternion.identity,
                BuildUVSphereMesh(0.030f, 12, 10), matBrass);
            CreateBoxChild("TurretSpokeX", rotorPivot, new Vector3(0f, 0.088f, 0f), Quaternion.identity,
                new Vector3(0.20f, 0.014f, 0.014f), matBrass);
            CreateBoxChild("TurretSpokeZ", rotorPivot, new Vector3(0f, 0.088f, 0f), Quaternion.identity,
                new Vector3(0.014f, 0.014f, 0.20f), matBrass);

            // Live 3D Orbiting Ivory Roulette Ball!
            CreateMeshChild("WheelBall", wheelRoot, new Vector3(0f, 0.058f, 0.246f), Quaternion.identity,
                BuildUVSphereMesh(0.017f, 12, 10), matIvory);

            // 4 Player Stools along the front (-Z) and right end (+X) facing the wheel & grid
            PlaceStoolWithSeatAnchor(root, 0, new Vector3(-0.62f, 0f, -1.02f), new Vector3(-0.35f, TableTopY, 0f));
            PlaceStoolWithSeatAnchor(root, 1, new Vector3( 0.04f, 0f, -1.02f), new Vector3( 0.05f, TableTopY, 0f));
            PlaceStoolWithSeatAnchor(root, 2, new Vector3( 0.70f, 0f, -1.02f), new Vector3( 0.35f, TableTopY, 0f));
            PlaceStoolWithSeatAnchor(root, 3, new Vector3( 1.62f, 0f, -0.10f), new Vector3( 0.15f, TableTopY, 0f));
        }

        // ====================================================================
        // 4) CLASSIC HASBRO GAMING 40-SQUARE MONOPOLY TABLE (REPLACING DICE)
        // ====================================================================
        private static void BuildDvergrDiceTable(
            Transform root, Material matLeather, Material matWood, Material matBrass, Material matMarble)
        {
            const float hw = 1.10f;
            const float hd = 0.64f;

            Material matEmeraldFelt = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.0f, 0.04f, new Color(0.06f, 0.22f, 0.14f, 1f), Color.black);
            Material matBoard = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoMonopolyData.GetCleanMaskedBoardTexture(), 0.0f, 0.02f, Color.white, Color.black);
            Material matBoardFrame = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.16f, 0.10f, new Color(0.72f, 0.58f, 0.28f, 1f), Color.black);
            Material matDie = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetDie3DAtlasTexture(), 0.08f, 0.68f, Color.white, Color.black);
            Material matDeckPaperEdge = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.0f, 0.06f, new Color(0.95f, 0.91f, 0.82f, 1f), Color.black);
            Material matChanceCardTop = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("MonoCard_Chance.png", false, true), 0.0f, 0.04f, Color.white, Color.black);
            Material matChestCardTop = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("MonoCard_Chest.png", false, true), 0.0f, 0.04f, Color.white, Color.black);

            // Luxury emerald tabletop & carved mahogany deck
            CreateMeshChild("MonopolyFeltTop", root, Vector3.zero, Quaternion.identity,
                BuildRoundedRectSlabMesh(hw, hd, 0.15f, TableTopY - 0.05f, TableTopY, 24), matEmeraldFelt);
            CreateMeshChild("MonopolyWoodDeck", root, Vector3.zero, Quaternion.identity,
                BuildRoundedRectSlabMesh(hw + 0.08f, hd + 0.08f, 0.18f, TableTopY - 0.12f, TableTopY - 0.045f, 24), matWood);

            // Padded dark-leather outer armrest rail all around so all 4 seated players have an unobstructed view of the 40-square board!
            List<Vector3> perim = BuildRoundedRectPerimeterPoints(hw + 0.045f, hd + 0.045f, 0.16f, TableTopY + 0.028f, 28);
            CreateMeshChild("MonopolyOuterRail", root, Vector3.zero, Quaternion.identity,
                BuildSweptTubeMesh(perim, 0.064f, 0.044f, 10, true), matLeather);

            BuildTwinTablePedestals(root, 0.62f, matWood, matBrass, matMarble);

            // Matte antique-bronze-framed 1.08m x 1.08m Classic 40-Square Hasbro Monopoly Board (zero blinding glare in Top-Down view!)
            float boardSpan = CasinoMonopolyData.BoardHalfExtent3D * 2f;
            CreateBoxChild("MonopolyBoardBrassBase", root, new Vector3(0f, TableTopY + 0.0018f, 0f), Quaternion.identity,
                new Vector3(boardSpan + 0.024f, 0.0036f, boardSpan + 0.024f), matBoardFrame);
            CreateMeshChild("MonopolyBoardTop40", root, new Vector3(0f, TableTopY + 0.0040f, 0f), Quaternion.identity,
                BuildFlatCardQuadMesh(boardSpan, boardSpan), matBoard);

            // 3D Illustrated Chance («ШАНС ?») & Community Chest («ОБЩЕСТВЕННАЯ КАЗНА» with Treasure Chest) Card Stacks!
            Quaternion deckRot = Quaternion.Euler(0f, -45f, 0f);
            Mesh deckTopCardMesh = BuildFlatCardQuadMesh(0.138f, 0.088f);

            CreateBoxChild("CommunityChestStack3D", root, new Vector3(-0.2025f, TableTopY + 0.0125f, 0.2025f), deckRot,
                new Vector3(0.137f, 0.015f, 0.087f), matDeckPaperEdge);
            CreateMeshChild("CommunityChestCardTop3D", root, new Vector3(-0.2025f, TableTopY + 0.0195f, 0.2025f), deckRot,
                deckTopCardMesh, matChestCardTop);

            CreateBoxChild("ChanceDeckStack3D", root, new Vector3(0.2025f, TableTopY + 0.0125f, -0.2025f), deckRot,
                new Vector3(0.137f, 0.015f, 0.087f), matDeckPaperEdge);
            CreateMeshChild("ChanceDeckCardTop3D", root, new Vector3(0.2025f, TableTopY + 0.0195f, -0.2025f), deckRot,
                deckTopCardMesh, matChanceCardTop);

            // Banker Chip Trays flanking the Hasbro Board on Left (-X) and Right (+X) wings
            BuildDealerChipRack(root, new Vector3(-0.82f, TableTopY + 0.010f, 0.0f), matBrass, matWood);
            Transform leftRack = root.Find("DealerChipRack");
            if (leftRack != null) leftRack.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // Twin Live 3D Tumbling Ivory Dice resting straight and flat side-by-side below the central «МОНОПОЛИЯ» banner!
            Mesh dieMesh = Build3DDieCubeMesh(0.054f);
            CreateMeshChild("Live3DDie", root, new Vector3(-0.046f, TableTopY + 0.0324f, -0.205f), Quaternion.identity, dieMesh, matDie);
            CreateMeshChild("Live3DDie2", root, new Vector3(0.046f, TableTopY + 0.0324f, -0.205f), Quaternion.identity, dieMesh, matDie);

            // 4 Player Stools along the front facing the 40-square Hasbro Board
            Vector3 boardFocus = new Vector3(0f, TableTopY, 0.02f);
            for (int s = 0; s < 4; s++)
            {
                float sx = -0.78f + s * 0.52f;
                PlaceStoolWithSeatAnchor(root, s, new Vector3(sx, 0f, -1.02f), boardFocus);
            }
        }

        // ====================================================================
        // 5) STANDING MECHANICAL DVERGR EITR SLOT MACHINE
        // ====================================================================
        public static void BuildSlotMachineVisualHierarchy(GameObject root)
        {
            if (root == null) return;
            Transform t = root.transform;

            Material matMarble = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_BlackMarble.png", true), 0.38f, 0.68f, Color.white, Color.black);
            Material matBrass = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_HammeredBrass.png", true), 0.85f, 0.74f, Color.white, Color.black);
            Material matWood = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_CarvedOak.png", true), 0.10f, 0.40f, Color.white, Color.black);
            Material matEitrGlass = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.05f, 0.25f, new Color(0.14f, 0.54f, 0.50f, 1f), new Color(0.05f, 0.24f, 0.22f, 1f));
            Material matReelStrip = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Slot_ReelStrip.png", false), 0.18f, 0.52f, Color.white, Color.black);
            Material matDarkInterior = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.1f, 0.2f, new Color(0.05f, 0.05f, 0.07f, 1f), Color.black);

            // 1) Stepped Black-Marble & Brass Plinth Base (y = 0 .. 0.82)
            CreateBoxChild("MarbleFootPlinth", t, new Vector3(0f, 0.07f, 0f), Quaternion.identity,
                new Vector3(1.02f, 0.14f, 0.78f), matBrass);
            CreateBoxChild("MarbleLowerBody", t, new Vector3(0f, 0.48f, 0.02f), Quaternion.identity,
                new Vector3(0.94f, 0.72f, 0.68f), matMarble);

            // Slanted control deck & coin payout hopper tray on front (-Z)
            CreateBoxChild("ControlDeckLedge", t, new Vector3(0f, 0.86f, -0.34f), Quaternion.Euler(16f, 0f, 0f),
                new Vector3(0.92f, 0.10f, 0.22f), matMarble);
            CreateBoxChild("ControlDeckBrassTrim", t, new Vector3(0f, 0.89f, -0.43f), Quaternion.Euler(16f, 0f, 0f),
                new Vector3(0.94f, 0.04f, 0.04f), matBrass);
            for (int b = -2; b <= 2; b++)
            {
                CreateBoxChild("DeckBtn_" + b, t, new Vector3(b * 0.14f, 0.91f, -0.34f), Quaternion.Euler(16f, 0f, 0f),
                    new Vector3(0.08f, 0.03f, 0.06f), matBrass);
            }
            CreateBoxChild("CoinHopperTray", t, new Vector3(0f, 0.34f, -0.36f), Quaternion.identity,
                new Vector3(0.46f, 0.11f, 0.14f), matBrass);

            // 2) Upper Reel Housing & Arched Black-Marble Crown (y = 0.84 .. 1.98)
            CreateBoxChild("UpperBackBackplate", t, new Vector3(0f, 1.32f, 0.14f), Quaternion.identity,
                new Vector3(0.92f, 0.96f, 0.42f), matMarble);
            CreateBoxChild("SideWallL", t, new Vector3(-0.42f, 1.32f, -0.02f), Quaternion.identity,
                new Vector3(0.10f, 0.94f, 0.64f), matMarble);
            CreateBoxChild("SideWallR", t, new Vector3(0.42f, 1.32f, -0.02f), Quaternion.identity,
                new Vector3(0.10f, 0.94f, 0.64f), matMarble);
            CreateBoxChild("ReelShadowCavity", t, new Vector3(0f, 1.24f, -0.08f), Quaternion.identity,
                new Vector3(0.72f, 0.46f, 0.12f), matDarkInterior);

            // Arched Dvergr Top Dome
            CreateMeshChild("ArchedCrownMarble", t, new Vector3(0f, 1.78f, 0.01f), Quaternion.Euler(0f, 0f, 90f),
                BuildCylinderDiscMesh(0.32f, 0.90f, 24), matMarble);
            CreateMeshChild("ArchedCrownBrassTrim", t, new Vector3(0f, 1.78f, -0.31f), Quaternion.Euler(90f, 0f, 0f),
                BuildTorusRingMesh(0.32f, 0.028f, 24, 8), matBrass);

            // Forged Brass Window Frame & Dividers around the 3 Reels
            CreateBoxChild("ReelBezelTop", t, new Vector3(0f, 1.48f, -0.33f), Quaternion.identity,
                new Vector3(0.76f, 0.055f, 0.06f), matBrass);
            CreateBoxChild("ReelBezelBot", t, new Vector3(0f, 1.00f, -0.33f), Quaternion.identity,
                new Vector3(0.76f, 0.055f, 0.06f), matBrass);
            CreateBoxChild("PaylinePointerL", t, new Vector3(-0.37f, 1.24f, -0.35f), Quaternion.Euler(0f, 0f, 45f),
                new Vector3(0.045f, 0.045f, 0.03f), matEitrGlass);
            CreateBoxChild("PaylinePointerR", t, new Vector3(0.37f, 1.24f, -0.35f), Quaternion.Euler(0f, 0f, 45f),
                new Vector3(0.045f, 0.045f, 0.03f), matEitrGlass);

            // 3) THREE PHYSICAL 3D CURVED HORIZONTAL REEL DRUMS (UV-mapped to Nano Banana Slot_ReelStrip.png!)
            Mesh reelDrumMesh = BuildHorizontalSlotReelCylinderMesh(0.205f, 0.20f, 36);
            for (int r = 0; r < 3; r++)
            {
                float rx = -0.225f + r * 0.225f;
                GameObject reelGo = CreateMeshChild("LiveSlotReel_" + r, t, new Vector3(rx, 1.24f, -0.17f),
                    Quaternion.Euler(5f * 60f, 0f, 0f), reelDrumMesh, matReelStrip); // Default rest on 777 (sym 5)!
                if (r < 2)
                {
                    CreateMeshChild("ReelBrassRim_" + r, t, new Vector3(rx + 0.112f, 1.24f, -0.17f), Quaternion.Euler(0f, 90f, 0f),
                        BuildTorusRingMesh(0.208f, 0.010f, 28, 6), matBrass);
                }
            }

            // 4) GLOWING CYAN EITR CRYSTAL TUBES (Left Pillar, Right Pillar, Top Crown Tube — just like Concept 3!)
            CreateMeshChild("EitrTubeLeft", t, new Vector3(-0.42f, 1.26f, -0.33f), Quaternion.identity,
                BuildCylinderDiscMesh(0.036f, 0.56f, 14), matEitrGlass);
            CreateMeshChild("EitrTubeRight", t, new Vector3(0.42f, 1.26f, -0.33f), Quaternion.identity,
                BuildCylinderDiscMesh(0.036f, 0.56f, 14), matEitrGlass);
            CreateMeshChild("EitrTubeCrown", t, new Vector3(0f, 1.80f, -0.30f), Quaternion.Euler(0f, 0f, 90f),
                BuildCylinderDiscMesh(0.040f, 0.52f, 14), matEitrGlass);

            // Brass collars capping the Eitr tubes
            float[] capYs = new float[] { 0.98f, 1.54f };
            for (int c = 0; c < 2; c++)
            {
                CreateMeshChild("TubeCapL_" + c, t, new Vector3(-0.42f, capYs[c], -0.33f), Quaternion.identity,
                    BuildCylinderDiscMesh(0.050f, 0.045f, 12), matBrass);
                CreateMeshChild("TubeCapR_" + c, t, new Vector3(0.42f, capYs[c], -0.33f), Quaternion.identity,
                    BuildCylinderDiscMesh(0.050f, 0.045f, 12), matBrass);
            }

            // 5) EXPOSED SIDE BRONZE DVERGR COGWHEELS (rotate during spin!)
            Mesh gearLarge = BuildCogwheelMesh(0.14f, 0.03f, 12);
            Mesh gearSmall = BuildCogwheelMesh(0.09f, 0.03f, 8);
            CreateMeshChild("LiveSlotGear_0", t, new Vector3(0.485f, 1.46f, 0.04f), Quaternion.Euler(0f, 0f, 90f), gearLarge, matBrass);
            CreateMeshChild("LiveSlotGear_1", t, new Vector3(0.485f, 1.24f, 0.14f), Quaternion.Euler(0f, 0f, 90f), gearSmall, matBrass);
            CreateMeshChild("LiveSlotGear_2", t, new Vector3(0.485f, 0.56f, -0.02f), Quaternion.Euler(0f, 0f, 90f), gearLarge, matBrass);

            // 6) ARTICULATED 3D SIDE BRASS PULL-LEVER
            Transform leverPivot = new GameObject("LiveSlotLeverPivot").transform;
            leverPivot.SetParent(t, false);
            leverPivot.localPosition = new Vector3(0.50f, 1.06f, -0.06f);

            CreateMeshChild("LeverHub", leverPivot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                BuildCylinderDiscMesh(0.065f, 0.06f, 14), matBrass);
            CreateMeshChild("LeverShaft", leverPivot, new Vector3(0.03f, 0.24f, -0.08f), Quaternion.Euler(-18f, 0f, 0f),
                BuildCylinderDiscMesh(0.020f, 0.48f, 10), matBrass);
            CreateMeshChild("LeverGripKnob", leverPivot, new Vector3(0.03f, 0.48f, -0.16f), Quaternion.identity,
                BuildUVSphereMesh(0.058f, 12, 10), matWood);

            // 7) Player Stool & SeatAnchor_0 facing the reels
            PlaceStoolWithSeatAnchor(t, 0, new Vector3(0f, 0f, -0.96f), new Vector3(0f, 1.24f, -0.17f));
        }

        // ====================================================================
        // SHARED DVERGR PROPS & STOOL / SEAT-ANCHOR PLACEMENT
        // ====================================================================
        private static void PlaceStoolWithSeatAnchor(Transform stationRoot, int seatIndex, Vector3 localFloorPos, Vector3 lookAtLocalTarget)
        {
            Vector3 flatDir = lookAtLocalTarget - localFloorPos;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.001f) flatDir = Vector3.forward;
            Quaternion faceTableRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);

            float stoolTopY = 0.46f;
            GameObject stoolSrc = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab("dvergrprops_stool") : null;
            if (stoolSrc == null && ZNetScene.instance != null) stoolSrc = ZNetScene.instance.GetPrefab("dvergrprops_stool");

            if (stoolSrc != null)
            {
                Bounds sb = CasinoBuildingGenerator.GetPrefabRootLocalBounds("dvergrprops_stool");
                float yAdj = -sb.min.y;
                stoolTopY = Mathf.Clamp(sb.size.y, 0.40f, 0.56f);
                CasinoBuildingGenerator.AttachStaticDecorCloneDirect(
                    "dvergrprops_stool", stationRoot, localFloorPos + new Vector3(0f, yAdj, 0f), faceTableRot, Vector3.one);
            }

            // Dedicated SeatAnchor Transform (at stool top Y) for 1st-Person Seated Eye Camera & distance checks
            GameObject anchor = new GameObject("SeatAnchor_" + seatIndex);
            anchor.transform.SetParent(stationRoot, false);
            anchor.transform.localPosition = new Vector3(localFloorPos.x, stoolTopY, localFloorPos.z);
            anchor.transform.localRotation = faceTableRot;

            // Dedicated SeatSitPoint Transform for Player.AttachStart("attach_chair"):
            // In Valheim's "attach_chair" animation, Player.transform.position is the feet origin on the floor while the seated pelvis
            // is already raised ~0.45m above transform.position; placing SeatSitPoint at (stoolTopY - 0.46m) + 0.08m forward seats the
            // player's thighs/pelvis flush on the wooden stool top with boots resting on the floor!
            float sitFootY = Mathf.Max(-0.04f, stoolTopY - 0.46f);
            Vector3 fwdNudge = faceTableRot * new Vector3(0f, 0f, 0.08f);
            GameObject sitPoint = new GameObject("SeatSitPoint_" + seatIndex);
            sitPoint.transform.SetParent(stationRoot, false);
            sitPoint.transform.localPosition = new Vector3(localFloorPos.x + fwdNudge.x, sitFootY, localFloorPos.z + fwdNudge.z);
            sitPoint.transform.localRotation = faceTableRot;

            // Individual Stool Hitbox so players can aim directly at any of the 4 stools to choose that exact seat!
            GameObject hitbox = new GameObject("SeatStoolHitbox_" + seatIndex);
            hitbox.transform.SetParent(stationRoot, false);
            int pieceLayer = LayerMask.NameToLayer("piece");
            if (pieceLayer >= 0) hitbox.layer = pieceLayer;
            hitbox.transform.localPosition = new Vector3(localFloorPos.x, stoolTopY * 0.55f, localFloorPos.z);
            hitbox.transform.localRotation = faceTableRot;

            BoxCollider sbc = hitbox.AddComponent<BoxCollider>();
            sbc.size = new Vector3(0.56f, stoolTopY + 0.18f, 0.56f);
            hitbox.AddComponent<CasinoSeatStoolInteractable>();
        }

        private static void BuildCurvedPedestalBase(
            Transform root, float rx, float rz, float backZ, bool halfMoon, Material matWood, Material matBrass, Material matMarble)
        {
            // Sculpted central black-marble & carved oak apron + 3 brass-collared pillars
            CreateBoxChild("BackPedestalWall", root, new Vector3(0f, (TableTopY - 0.10f) * 0.5f + 0.04f, backZ - 0.08f), Quaternion.identity,
                new Vector3(rx * 1.75f, TableTopY - 0.14f, 0.22f), matWood);
            CreateBoxChild("BackMarbleFoot", root, new Vector3(0f, 0.05f, backZ - 0.08f), Quaternion.identity,
                new Vector3(rx * 1.85f, 0.10f, 0.30f), matMarble);

            float[] angles = new float[] { 145f, 90f, 35f };
            for (int i = 0; i < angles.Length; i++)
            {
                float rad = angles[i] * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(rad) * rx, 0f, backZ - Mathf.Sin(rad) * rz);
                BuildFlutedPillarLeg(root, "ArcPillar_" + i, p, TableTopY - 0.08f, matWood, matBrass, matMarble);
            }
        }

        private static void BuildTwinTablePedestals(Transform root, float halfSpanX, Material matWood, Material matBrass, Material matMarble)
        {
            float legH = TableTopY - 0.08f;
            BuildFlutedPillarLeg(root, "PedestalL", new Vector3(-halfSpanX, 0f, 0f), legH, matWood, matBrass, matMarble);
            BuildFlutedPillarLeg(root, "PedestalR", new Vector3( halfSpanX, 0f, 0f), legH, matWood, matBrass, matMarble);

            // Connecting carved oak & brass stretcher beam
            CreateBoxChild("StretcherBeam", root, new Vector3(0f, 0.18f, 0f), Quaternion.identity,
                new Vector3(halfSpanX * 2f, 0.09f, 0.12f), matWood);
            CreateBoxChild("StretcherBrassBand", root, new Vector3(0f, 0.18f, 0f), Quaternion.identity,
                new Vector3(0.18f, 0.11f, 0.14f), matBrass);
        }

        private static void BuildFlutedPillarLeg(Transform root, string name, Vector3 floorPos, float height, Material matWood, Material matBrass, Material matMarble)
        {
            Transform leg = new GameObject(name).transform;
            leg.SetParent(root, false);
            leg.localPosition = floorPos;

            CreateBoxChild("MarbleFoot", leg, new Vector3(0f, 0.045f, 0f), Quaternion.identity, new Vector3(0.34f, 0.09f, 0.34f), matMarble);
            CreateMeshChild("BrassBaseRing", leg, new Vector3(0f, 0.105f, 0f), Quaternion.identity, BuildCylinderDiscMesh(0.145f, 0.035f, 14), matBrass);
            CreateMeshChild("OakColumn", leg, new Vector3(0f, height * 0.52f, 0f), Quaternion.identity, BuildCylinderDiscMesh(0.122f, height - 0.16f, 14), matWood);
            CreateMeshChild("BrassTopCapital", leg, new Vector3(0f, height - 0.035f, 0f), Quaternion.identity, BuildCylinderDiscMesh(0.155f, 0.045f, 14), matBrass);
        }

        private static void BuildDealerChipRack(Transform root, Vector3 pos, Material matBrass, Material matWood)
        {
            Transform rack = new GameObject("DealerChipRack").transform;
            rack.SetParent(root, false);
            rack.localPosition = pos;

            CreateBoxChild("RackFrame", rack, Vector3.zero, Quaternion.identity, new Vector3(0.54f, 0.024f, 0.16f), matBrass);
            CreateBoxChild("RackWell", rack, new Vector3(0f, 0.006f, 0f), Quaternion.identity, new Vector3(0.50f, 0.020f, 0.125f), matWood);

            int[] denoms = new int[] { 1, 5, 10, 50, 100, 500, 1000, 5000 };
            Mesh rollMesh = BuildCasinoChipDiscMesh(0.024f, 0.095f, 24);
            for (int i = 0; i < denoms.Length; i++)
            {
                Material chipMat = CasinoAssetAtlas.CreateValheimMaterial(
                    CasinoAssetAtlas.GetChipTexture(denoms[i], true), 0.34f, 0.60f, Color.white, Color.black);
                float cx = -0.21f + i * 0.06f;
                CreateMeshChild("ChipRoll_" + i, rack, new Vector3(cx, 0.022f, 0f), Quaternion.Euler(90f, 0f, 0f), rollMesh, chipMat);
            }
        }

        private static void BuildCardShoeProp(Transform root, Vector3 pos, Quaternion rot, Material matWood, Material matBrass)
        {
            Transform shoe = new GameObject("DealerCardShoe").transform;
            shoe.SetParent(root, false);
            shoe.localPosition = pos;
            shoe.localRotation = rot;

            CreateBoxChild("ShoeBody", shoe, new Vector3(0f, 0.048f, 0.02f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.14f, 0.095f, 0.24f), matWood);
            CreateBoxChild("ShoeBrassMouth", shoe, new Vector3(0f, 0.036f, -0.095f), Quaternion.Euler(28f, 0f, 0f), new Vector3(0.146f, 0.072f, 0.04f), matBrass);

            Material cardBackMat = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("CardBack.png", false), 0.1f, 0.4f, Color.white, Color.black);
            CreateMeshChild("ShoeTopCard", shoe, new Vector3(0f, 0.038f, -0.08f), Quaternion.Euler(28f, 0f, 0f),
                BuildFlatCardQuadMesh(0.095f, 0.14f), cardBackMat);
        }

        private static void BuildDiscardHolderProp(Transform root, Vector3 pos, Quaternion rot, Material matBrass)
        {
            Transform tr = new GameObject("DiscardHolder").transform;
            tr.SetParent(root, false);
            tr.localPosition = pos;
            tr.localRotation = rot;

            CreateBoxChild("DiscardBase", tr, new Vector3(0f, 0.008f, 0f), Quaternion.identity, new Vector3(0.13f, 0.016f, 0.18f), matBrass);
            CreateBoxChild("DiscardWallL", tr, new Vector3(-0.06f, 0.05f, 0f), Quaternion.identity, new Vector3(0.012f, 0.085f, 0.17f), matBrass);
            CreateBoxChild("DiscardWallB", tr, new Vector3(0f, 0.05f, 0.08f), Quaternion.identity, new Vector3(0.13f, 0.085f, 0.012f), matBrass);
        }

        // ====================================================================
        // PROCEDURAL SCULPTED 3D MESH GENERATORS (ZERO VERTEX COLORS & UV2!)
        // ====================================================================
        public static GameObject CreateMeshChild(string name, Transform parent, Vector3 localPos, Quaternion localRot, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        public static GameObject CreateBoxChild(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 size, Material mat)
        {
            return CreateMeshChild(name, parent, localPos, localRot, BuildCleanBoxMesh(size), mat);
        }

        private static Mesh FinalizeValheimMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            // Critical for Valheim Custom/Piece shader: zero vertex colors & UV2 so vertices never spike/sway!
            m.colors = new Color[verts.Count];
            m.uv2 = new Vector2[verts.Count];
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void AddTriFacing(List<Vector3> verts, List<int> tris, int i0, int i1, int i2, Vector3 desiredNormal)
        {
            Vector3 n = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
            if (Vector3.Dot(n, desiredNormal) >= 0f)
            {
                tris.Add(i0); tris.Add(i1); tris.Add(i2);
            }
            else
            {
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
            }
        }

        private static void AddQuadFacing(List<Vector3> verts, List<int> tris, int i0, int i1, int i2, int i3, Vector3 desiredNormal)
        {
            AddTriFacing(verts, tris, i0, i1, i2, desiredNormal);
            AddTriFacing(verts, tris, i0, i2, i3, desiredNormal);
        }

        /// <summary>
        /// Extruded 3D slab bounded by a list of 2D XZ perimeter points (with clean top UVs mapped to [minX..maxX] x [minZ..maxZ]).
        /// </summary>
        private static Mesh BuildExtrudedPolygonSlabMesh(
            string name, List<Vector2> perimXZ, float yBot, float yTop, float uvMinX, float uvMaxX, float uvMinZ, float uvMaxZ)
        {
            int n = perimXZ.Count;
            List<Vector3> verts = new List<Vector3>(n * 4 + 2);
            List<Vector2> uvs = new List<Vector2>(n * 4 + 2);
            List<int> tris = new List<int>(n * 12);

            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < n; i++) centroid += perimXZ[i];
            centroid /= Mathf.Max(1, n);

            // Top face fan
            int topCenterIdx = verts.Count;
            verts.Add(new Vector3(centroid.x, yTop, centroid.y));
            uvs.Add(new Vector2(
                Mathf.InverseLerp(uvMinX, uvMaxX, centroid.x),
                Mathf.InverseLerp(uvMinZ, uvMaxZ, centroid.y)));

            int topRingStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = perimXZ[i];
                verts.Add(new Vector3(p.x, yTop, p.y));
                uvs.Add(new Vector2(
                    Mathf.InverseLerp(uvMinX, uvMaxX, p.x),
                    Mathf.InverseLerp(uvMinZ, uvMaxZ, p.y)));
            }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                AddTriFacing(verts, tris, topCenterIdx, topRingStart + i, topRingStart + next, Vector3.up);
            }

            // Bottom face fan
            int botCenterIdx = verts.Count;
            verts.Add(new Vector3(centroid.x, yBot, centroid.y));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int botRingStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = perimXZ[i];
                verts.Add(new Vector3(p.x, yBot, p.y));
                uvs.Add(new Vector2((float)i / n, 0f));
            }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                AddTriFacing(verts, tris, botCenterIdx, botRingStart + i, botRingStart + next, Vector3.down);
            }

            // Outer side skirt
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector2 p0 = perimXZ[i];
                Vector2 p1 = perimXZ[next];
                Vector2 mid = (p0 + p1) * 0.5f - centroid;
                Vector3 outDir = new Vector3(mid.x, 0f, mid.y).normalized;
                if (outDir.sqrMagnitude < 0.001f) outDir = Vector3.forward;

                int s0 = verts.Count;
                verts.Add(new Vector3(p0.x, yBot, p0.y)); uvs.Add(new Vector2(0f, 0f));
                verts.Add(new Vector3(p1.x, yBot, p1.y)); uvs.Add(new Vector2(1f, 0f));
                verts.Add(new Vector3(p1.x, yTop, p1.y)); uvs.Add(new Vector2(1f, 1f));
                verts.Add(new Vector3(p0.x, yTop, p0.y)); uvs.Add(new Vector2(0f, 1f));
                AddQuadFacing(verts, tris, s0, s0 + 1, s0 + 2, s0 + 3, outDir);
            }

            return FinalizeValheimMesh(name, verts, uvs, tris);
        }

        private static Mesh BuildHalfMoonSlabMesh(
            float rx, float rz, float straightBackZ, float yBot, float yTop, float uvMinZ, float uvMaxZ, int arcSegments)
        {
            List<Vector2> pts = new List<Vector2>(arcSegments + 1);
            for (int i = 0; i <= arcSegments; i++)
            {
                float t = (float)i / arcSegments * Mathf.PI; // 0 (+rx, backZ) -> pi/2 (0, backZ - rz) -> pi (-rx, backZ)
                pts.Add(new Vector2(Mathf.Cos(t) * rx, straightBackZ - Mathf.Sin(t) * rz));
            }
            return BuildExtrudedPolygonSlabMesh("HalfMoonSlab", pts, yBot, yTop, -rx, rx, uvMinZ, uvMaxZ);
        }

        private static Mesh BuildOvalSlabMesh(float rx, float rz, float yBot, float yTop, int segments)
        {
            List<Vector2> pts = new List<Vector2>(segments);
            for (int i = 0; i < segments; i++)
            {
                float t = (float)i / segments * Mathf.PI * 2f;
                pts.Add(EvalSuperEllipse(t, rx, rz, 2.35f));
            }
            return BuildExtrudedPolygonSlabMesh("OvalSlab", pts, yBot, yTop, -rx, rx, -rz, rz);
        }

        private static Vector2 EvalSuperEllipse(float angleRad, float rx, float rz, float exp)
        {
            float c = Mathf.Cos(angleRad);
            float s = Mathf.Sin(angleRad);
            float p = 2f / exp;
            return new Vector2(
                Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), p) * rx,
                Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), p) * rz);
        }

        private static Mesh BuildRoundedRectSlabMesh(float hw, float hd, float cornerR, float yBot, float yTop, int segs)
        {
            List<Vector3> p3 = BuildRoundedRectPerimeterPoints(hw, hd, cornerR, 0f, segs);
            List<Vector2> p2 = new List<Vector2>(p3.Count);
            for (int i = 0; i < p3.Count; i++) p2.Add(new Vector2(p3[i].x, p3[i].z));
            return BuildExtrudedPolygonSlabMesh("RoundedRectSlab", p2, yBot, yTop, -hw, hw, -hd, hd);
        }

        private static List<Vector3> BuildRoundedRectPerimeterPoints(float hw, float hd, float r, float y, int totalSegs)
        {
            int perCorner = Mathf.Max(3, totalSegs / 4);
            float cr = Mathf.Min(r, Mathf.Min(hw * 0.45f, hd * 0.45f));
            List<Vector3> pts = new List<Vector3>(perCorner * 4 + 4);

            Vector2[] centers = new Vector2[]
            {
                new Vector2( hw - cr,  hd - cr),
                new Vector2(-hw + cr,  hd - cr),
                new Vector2(-hw + cr, -hd + cr),
                new Vector2( hw - cr, -hd + cr)
            };
            float[] startDeg = new float[] { 0f, 90f, 180f, 270f };

            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= perCorner; s++)
                {
                    float ang = (startDeg[c] + (90f * s / perCorner)) * Mathf.Deg2Rad;
                    pts.Add(new Vector3(centers[c].x + Mathf.Cos(ang) * cr, y, centers[c].y + Mathf.Sin(ang) * cr));
                }
            }
            return pts;
        }

        /// <summary>
        /// Sweeps an elliptical padded-leather bolster tube along a 3D path (open arc or closed loop).
        /// </summary>
        private static Mesh BuildSweptTubeMesh(List<Vector3> path, float halfWidth, float halfHeight, int ringSides, bool closedLoop)
        {
            int count = path.Count;
            int rings = closedLoop ? count + 1 : count;
            List<Vector3> verts = new List<Vector3>(rings * (ringSides + 1) + 24);
            List<Vector2> uvs = new List<Vector2>(rings * (ringSides + 1) + 24);
            List<int> tris = new List<int>(rings * ringSides * 6 + 72);

            float distAccum = 0f;
            for (int i = 0; i < rings; i++)
            {
                int idx = i % count;
                Vector3 cur = path[idx];
                if (i > 0) distAccum += Vector3.Distance(path[(i - 1) % count], cur);

                Vector3 prev = closedLoop ? path[(idx - 1 + count) % count] : path[Mathf.Max(0, idx - 1)];
                Vector3 next = closedLoop ? path[(idx + 1) % count] : path[Mathf.Min(count - 1, idx + 1)];
                Vector3 tangent = (next - prev);
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 0.00001f) tangent = Vector3.right;
                tangent.Normalize();

                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;

                for (int s = 0; s <= ringSides; s++)
                {
                    float phi = (float)s / ringSides * Mathf.PI * 2f;
                    Vector3 offset = side * (Mathf.Cos(phi) * halfWidth) + Vector3.up * (Mathf.Sin(phi) * halfHeight);
                    verts.Add(cur + offset);
                    uvs.Add(new Vector2(distAccum * 1.4f, (float)s / ringSides));
                }
            }

            int stride = ringSides + 1;
            for (int i = 0; i < rings - 1; i++)
            {
                Vector3 c0 = path[i % count];
                Vector3 c1 = path[(i + 1) % count];
                Vector3 ringMid = (c0 + c1) * 0.5f;

                for (int s = 0; s < ringSides; s++)
                {
                    int a = i * stride + s;
                    int b = a + 1;
                    int c = (i + 1) * stride + s + 1;
                    int d = (i + 1) * stride + s;
                    Vector3 quadCenter = (verts[a] + verts[b] + verts[c] + verts[d]) * 0.25f;
                    AddQuadFacing(verts, tris, a, b, c, d, (quadCenter - ringMid).normalized);
                }
            }

            // End caps if open arc
            if (!closedLoop && count >= 2)
            {
                for (int end = 0; end < 2; end++)
                {
                    int ringIdx = (end == 0) ? 0 : (count - 1);
                    Vector3 center = path[ringIdx];
                    Vector3 capNormal = (end == 0)
                        ? (path[0] - path[1]).normalized
                        : (path[count - 1] - path[count - 2]).normalized;

                    int cIdx = verts.Count;
                    verts.Add(center);
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    int baseRing = ringIdx * stride;
                    for (int s = 0; s < ringSides; s++)
                    {
                        AddTriFacing(verts, tris, cIdx, baseRing + s, baseRing + s + 1, capNormal);
                    }
                }
            }

            return FinalizeValheimMesh("SweptLeatherRail", verts, uvs, tris);
        }

        public static Mesh BuildTexturedAnnulusMesh(float innerR, float outerR, int segments)
        {
            List<Vector3> verts = new List<Vector3>((segments + 1) * 2);
            List<Vector2> uvs = new List<Vector2>((segments + 1) * 2);
            List<int> tris = new List<int>(segments * 6);

            float innerFrac = Mathf.Clamp01(innerR / Mathf.Max(0.001f, outerR));
            for (int i = 0; i <= segments; i++)
            {
                float ang = (float)i / segments * Mathf.PI * 2f;
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);

                verts.Add(new Vector3(sx * innerR, 0f, cz * innerR));
                uvs.Add(new Vector2(0.5f + sx * 0.5f * innerFrac, 0.5f + cz * 0.5f * innerFrac));

                verts.Add(new Vector3(sx * outerR, 0f, cz * outerR));
                uvs.Add(new Vector2(0.5f + sx * 0.5f, 0.5f + cz * 0.5f));
            }

            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                AddQuadFacing(verts, tris, b, b + 1, b + 3, b + 2, Vector3.up);
            }
            return FinalizeValheimMesh("TopAnnulus", verts, uvs, tris);
        }

        public static Mesh BuildHollowWallCylinderMesh(float innerR, float outerR, float height, int segments)
        {
            List<Vector2> outerPts = new List<Vector2>(segments);
            float hh = height * 0.5f;
            List<Vector3> verts = new List<Vector3>((segments + 1) * 4);
            List<Vector2> uvs = new List<Vector2>((segments + 1) * 4);
            List<int> tris = new List<int>(segments * 12);

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float a = u * Mathf.PI * 2f;
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                verts.Add(new Vector3(sx * outerR, -hh, cz * outerR)); uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(sx * outerR,  hh, cz * outerR)); uvs.Add(new Vector2(u, 1f));
                verts.Add(new Vector3(sx * innerR,  hh, cz * innerR)); uvs.Add(new Vector2(u, 1f));
                verts.Add(new Vector3(sx * innerR, -hh, cz * innerR)); uvs.Add(new Vector2(u, 0f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 4;
                Vector3 outN = new Vector3(verts[b].x, 0f, verts[b].z).normalized;
                AddQuadFacing(verts, tris, b, b + 4, b + 5, b + 1, outN);
                AddQuadFacing(verts, tris, b + 1, b + 5, b + 6, b + 2, Vector3.up);
            }
            return FinalizeValheimMesh("HollowCollar", verts, uvs, tris);
        }

        public static Mesh BuildTexturedTopDiscMesh(float radius, int segments)
        {
            List<Vector3> verts = new List<Vector3>(segments + 2);
            List<Vector2> uvs = new List<Vector2>(segments + 2);
            List<int> tris = new List<int>(segments * 3);

            verts.Add(Vector3.zero);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i <= segments; i++)
            {
                float ang = (float)i / segments * Mathf.PI * 2f;
                // x = sin(ang), z = cos(ang) => ang=0 is 12 o'clock (+Z, UV=(0.5, 1.0)), ang=90 is 3 o'clock (+X, UV=(1.0, 0.5))!
                // Matches Roulette_Rotor.png & Roulette_Bowl.png clockwise from 12 o'clock 1-to-1!
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                verts.Add(new Vector3(sx * radius, 0f, cz * radius));
                uvs.Add(new Vector2(0.5f + sx * 0.5f, 0.5f + cz * 0.5f));
            }

            for (int i = 1; i <= segments; i++)
            {
                AddTriFacing(verts, tris, 0, i, i + 1, Vector3.up);
            }
            return FinalizeValheimMesh("TopDisc", verts, uvs, tris);
        }

        public static Mesh BuildCylinderDiscMesh(float radius, float height, int segments)
        {
            float hh = height * 0.5f;
            List<Vector3> verts = new List<Vector3>(segments * 4 + 6);
            List<Vector2> uvs = new List<Vector2>(segments * 4 + 6);
            List<int> tris = new List<int>(segments * 12);

            // Top cap
            int topC = verts.Count;
            verts.Add(new Vector3(0f, hh, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                verts.Add(new Vector3(sx * radius, hh, cz * radius));
                uvs.Add(new Vector2(0.5f + sx * 0.5f, 0.5f + cz * 0.5f));
            }
            for (int i = 0; i < segments; i++) AddTriFacing(verts, tris, topC, topC + 1 + i, topC + 2 + i, Vector3.up);

            // Bottom cap
            int botC = verts.Count;
            verts.Add(new Vector3(0f, -hh, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Sin(a) * radius, -hh, Mathf.Cos(a) * radius));
                uvs.Add(new Vector2(0.5f, 0.5f));
            }
            for (int i = 0; i < segments; i++) AddTriFacing(verts, tris, botC, botC + 1 + i, botC + 2 + i, Vector3.down);

            // Side wall
            int sideStart = verts.Count;
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float a = u * Mathf.PI * 2f;
                float x = Mathf.Sin(a) * radius;
                float z = Mathf.Cos(a) * radius;
                verts.Add(new Vector3(x, -hh, z)); uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(x,  hh, z)); uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = sideStart + i * 2;
                Vector3 outN = new Vector3(verts[b0].x + verts[b0 + 2].x, 0f, verts[b0].z + verts[b0 + 2].z).normalized;
                AddQuadFacing(verts, tris, b0, b0 + 2, b0 + 3, b0 + 1, outN);
            }

            return FinalizeValheimMesh("CylinderDisc", verts, uvs, tris);
        }

        /// <summary>
        /// High-segment 3D Viking casino chip disc mesh whose circular caps map cleanly inside the
        /// medallion rim (r = 0.472) and whose side wall samples radially around the 8-clasp outer rim.
        /// </summary>
        public static Mesh BuildCasinoChipDiscMesh(float radius, float height, int segments)
        {
            float hh = height * 0.5f;
            const float faceUvR = 0.472f;
            const float rimInnerUvR = 0.448f;
            const float rimOuterUvR = 0.468f;

            List<Vector3> verts = new List<Vector3>(segments * 4 + 6);
            List<Vector2> uvs = new List<Vector2>(segments * 4 + 6);
            List<int> tris = new List<int>(segments * 12);

            // Top cap
            int topC = verts.Count;
            verts.Add(new Vector3(0f, hh, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float sx = Mathf.Sin(a);
                float cz = Mathf.Cos(a);
                verts.Add(new Vector3(sx * radius, hh, cz * radius));
                uvs.Add(new Vector2(0.5f + sx * faceUvR, 0.5f + cz * faceUvR));
            }
            for (int i = 0; i < segments; i++) AddTriFacing(verts, tris, topC, topC + 1 + i, topC + 2 + i, Vector3.up);

            // Bottom cap
            int botC = verts.Count;
            verts.Add(new Vector3(0f, -hh, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float sx = Mathf.Sin(a);
                float cz = Mathf.Cos(a);
                verts.Add(new Vector3(sx * radius, -hh, cz * radius));
                uvs.Add(new Vector2(0.5f + sx * faceUvR, 0.5f - cz * faceUvR));
            }
            for (int i = 0; i < segments; i++) AddTriFacing(verts, tris, botC, botC + 1 + i, botC + 2 + i, Vector3.down);

            // Radial notched rim side wall
            int sideStart = verts.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float sx = Mathf.Sin(a);
                float cz = Mathf.Cos(a);
                float x = sx * radius;
                float z = cz * radius;
                verts.Add(new Vector3(x, -hh, z));
                uvs.Add(new Vector2(0.5f + sx * rimInnerUvR, 0.5f + cz * rimInnerUvR));
                verts.Add(new Vector3(x, hh, z));
                uvs.Add(new Vector2(0.5f + sx * rimOuterUvR, 0.5f + cz * rimOuterUvR));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = sideStart + i * 2;
                Vector3 outN = new Vector3(verts[b0].x + verts[b0 + 2].x, 0f, verts[b0].z + verts[b0 + 2].z).normalized;
                AddQuadFacing(verts, tris, b0, b0 + 2, b0 + 3, b0 + 1, outN);
            }

            return FinalizeValheimMesh("CasinoChipDisc", verts, uvs, tris);
        }

        public static Mesh BuildTorusRingMesh(float majorR, float minorR, int majorSegs, int minorSegs)
        {
            List<Vector3> pts = new List<Vector3>(majorSegs);
            for (int i = 0; i < majorSegs; i++)
            {
                float a = (float)i / majorSegs * Mathf.PI * 2f;
                pts.Add(new Vector3(Mathf.Cos(a) * majorR, 0f, Mathf.Sin(a) * majorR));
            }
            return BuildSweptTubeMesh(pts, minorR, minorR, minorSegs, true);
        }

        public static Mesh BuildUVSphereMesh(float radius, int lonSegs, int latSegs)
        {
            List<Vector3> verts = new List<Vector3>((lonSegs + 1) * (latSegs + 1));
            List<Vector2> uvs = new List<Vector2>((lonSegs + 1) * (latSegs + 1));
            List<int> tris = new List<int>(lonSegs * latSegs * 6);

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = (float)lat / latSegs;
                float theta = v * Mathf.PI;
                float sinT = Mathf.Sin(theta);
                float cosT = Mathf.Cos(theta);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = (float)lon / lonSegs;
                    float phi = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(sinT * Mathf.Cos(phi) * radius, cosT * radius, sinT * Mathf.Sin(phi) * radius));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int i0 = lat * stride + lon;
                    int i1 = i0 + 1;
                    int i2 = (lat + 1) * stride + lon + 1;
                    int i3 = (lat + 1) * stride + lon;
                    Vector3 outN = (verts[i0] + verts[i1] + verts[i2] + verts[i3]).normalized;
                    if (lat > 0) AddTriFacing(verts, tris, i0, i1, i2, outN);
                    if (lat < latSegs - 1) AddTriFacing(verts, tris, i0, i2, i3, outN);
                }
            }
            return FinalizeValheimMesh("UVSphere", verts, uvs, tris);
        }

        /// <summary>
        /// Horizontal X-axis slot reel drum where Quaternion.Euler(+60f * symbolIndex, 0, 0) places
        /// Nano Banana symbol `symbolIndex` (0..5) upright, un-mirrored, and centered toward -Z!
        /// </summary>
        public static Mesh BuildHorizontalSlotReelCylinderMesh(float radius, float width, int segs)
        {
            float hw = width * 0.5f;
            List<Vector3> verts = new List<Vector3>((segs + 1) * 2 + segs * 2 + 4);
            List<Vector2> uvs = new List<Vector2>((segs + 1) * 2 + segs * 2 + 4);
            List<int> tris = new List<int>(segs * 12);

            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float phi = (30f - t * 360f) * Mathf.Deg2Rad;
                float y = radius * Mathf.Sin(phi);
                float z = -radius * Mathf.Cos(phi);
                float v = 1f - t;

                verts.Add(new Vector3(-hw, y, z)); uvs.Add(new Vector2(0f, v));
                verts.Add(new Vector3( hw, y, z)); uvs.Add(new Vector2(1f, v));
            }

            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                Vector3 outN = new Vector3(0f, verts[b].y + verts[b + 2].y, verts[b].z + verts[b + 2].z).normalized;
                AddQuadFacing(verts, tris, b, b + 1, b + 3, b + 2, outN);
            }

            // Left & right end caps
            for (int side = 0; side < 2; side++)
            {
                float x = (side == 0) ? -hw : hw;
                Vector3 n = (side == 0) ? Vector3.left : Vector3.right;
                int cIdx = verts.Count;
                verts.Add(new Vector3(x, 0f, 0f)); uvs.Add(new Vector2(0.02f, 0.02f));
                int rStart = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = (float)i / segs * Mathf.PI * 2f;
                    verts.Add(new Vector3(x, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius));
                    uvs.Add(new Vector2(0.02f, 0.02f));
                }
                for (int i = 0; i < segs; i++) AddTriFacing(verts, tris, cIdx, rStart + i, rStart + i + 1, n);
            }

            return FinalizeValheimMesh("SlotReelDrum", verts, uvs, tris);
        }

        private static Mesh BuildCogwheelMesh(float outerR, float thickness, int teeth)
        {
            int n = teeth * 4;
            float innerR = outerR * 0.78f;
            List<Vector2> pts = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                float a = (float)i / n * Mathf.PI * 2f;
                float r = ((i % 4) < 2) ? outerR : innerR;
                pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return BuildExtrudedPolygonSlabMesh("DvergrCogwheel", pts, -thickness * 0.5f, thickness * 0.5f, -outerR, outerR, -outerR, outerR);
        }

        public static Mesh Build3DDieCubeMesh(float size)
        {
            float h = size * 0.5f;
            List<Vector3> verts = new List<Vector3>(24);
            List<Vector2> uvs = new List<Vector2>(24);
            List<int> tris = new List<int>(36);

            // Standard opposing die faces (sum = 7): +Y=1, -Y=6, -Z=2, +Z=5, +X=3, -X=4
            AddDieFaceQuad(verts, uvs, tris, 1, Vector3.up,
                new Vector3(-h, h, -h), new Vector3(h, h, -h), new Vector3(h, h, h), new Vector3(-h, h, h));
            AddDieFaceQuad(verts, uvs, tris, 6, Vector3.down,
                new Vector3(-h, -h, h), new Vector3(h, -h, h), new Vector3(h, -h, -h), new Vector3(-h, -h, -h));
            AddDieFaceQuad(verts, uvs, tris, 2, Vector3.back,
                new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(-h, h, -h));
            AddDieFaceQuad(verts, uvs, tris, 5, Vector3.forward,
                new Vector3(h, -h, h), new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(h, h, h));
            AddDieFaceQuad(verts, uvs, tris, 3, Vector3.right,
                new Vector3(h, -h, -h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(h, h, -h));
            AddDieFaceQuad(verts, uvs, tris, 4, Vector3.left,
                new Vector3(-h, -h, h), new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(-h, h, h));

            return FinalizeValheimMesh("IvoryDieCube", verts, uvs, tris);
        }

        private static void AddDieFaceQuad(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris, int face1To6, Vector3 normal,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            int col = (face1To6 - 1) % 3;
            int row = (face1To6 - 1) / 3;
            float u0 = col / 3f + 0.004f, u1 = (col + 1) / 3f - 0.004f;
            float t0 = row / 2f + 0.004f, t1 = (row + 1) / 2f - 0.004f;

            int b = verts.Count;
            verts.Add(v0); uvs.Add(new Vector2(u0, t0));
            verts.Add(v1); uvs.Add(new Vector2(u1, t0));
            verts.Add(v2); uvs.Add(new Vector2(u1, t1));
            verts.Add(v3); uvs.Add(new Vector2(u0, t1));
            AddQuadFacing(verts, tris, b, b + 1, b + 2, b + 3, normal);
        }

        public static Mesh BuildCleanBoxMesh(Vector3 size)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            List<Vector3> verts = new List<Vector3>(24);
            List<Vector2> uvs = new List<Vector2>(24);
            List<int> tris = new List<int>(36);

            AddSimpleBoxFace(verts, uvs, tris, Vector3.up,      new Vector3(-hx, hy, -hz),  new Vector3(hx, hy, -hz),  new Vector3(hx, hy, hz),   new Vector3(-hx, hy, hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.down,    new Vector3(-hx, -hy, hz),  new Vector3(hx, -hy, hz),  new Vector3(hx, -hy, -hz), new Vector3(-hx, -hy, -hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.back,    new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz),  new Vector3(-hx, hy, -hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.forward, new Vector3(hx, -hy, hz),   new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz),  new Vector3(hx, hy, hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.right,   new Vector3(hx, -hy, -hz),  new Vector3(hx, -hy, hz),  new Vector3(hx, hy, hz),   new Vector3(hx, hy, -hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.left,    new Vector3(-hx, -hy, hz),  new Vector3(-hx, -hy, -hz),new Vector3(-hx, hy, -hz), new Vector3(-hx, hy, hz));

            return FinalizeValheimMesh("CleanBox", verts, uvs, tris);
        }

        private static void AddSimpleBoxFace(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 n, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            int b = verts.Count;
            verts.Add(v0); uvs.Add(new Vector2(0f, 0f));
            verts.Add(v1); uvs.Add(new Vector2(1f, 0f));
            verts.Add(v2); uvs.Add(new Vector2(1f, 1f));
            verts.Add(v3); uvs.Add(new Vector2(0f, 1f));
            AddQuadFacing(verts, tris, b, b + 1, b + 2, b + 3, n);
        }

        public static Mesh BuildFlatCardQuadMesh(float width, float length)
        {
            float hw = width * 0.5f;
            float hl = length * 0.5f;
            List<Vector3> verts = new List<Vector3>(8);
            List<Vector2> uvs = new List<Vector2>(8);
            List<int> tris = new List<int>(12);

            // Top face (+Y): (-hw, 0, -hl) = bottom-left of card (0,0) -> (+hw, 0, +hl) = top-right (1,1)
            verts.Add(new Vector3(-hw, 0.0012f, -hl)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(new Vector3( hw, 0.0012f, -hl)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(new Vector3( hw, 0.0012f,  hl)); uvs.Add(new Vector2(1f, 1f));
            verts.Add(new Vector3(-hw, 0.0012f,  hl)); uvs.Add(new Vector2(0f, 1f));
            AddQuadFacing(verts, tris, 0, 1, 2, 3, Vector3.up);

            // Underside (-Y) so flipping cards in 3D never becomes invisible
            verts.Add(new Vector3( hw, -0.0012f, -hl)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(new Vector3(-hw, -0.0012f, -hl)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(new Vector3(-hw, -0.0012f,  hl)); uvs.Add(new Vector2(1f, 1f));
            verts.Add(new Vector3( hw, -0.0012f,  hl)); uvs.Add(new Vector2(0f, 1f));
            AddQuadFacing(verts, tris, 4, 5, 6, 7, Vector3.down);

            return FinalizeValheimMesh("FlatPlayingCard3D", verts, uvs, tris);
        }

        /// <summary>
        /// Single-piece 8-vertex flat hollow rectangular frame mesh (1x1 outer span, zero corner overlap, zero Z-fighting!).
        /// </summary>
        public static Mesh BuildHollowFlatFrameMesh(float borderThicknessFrac)
        {
            float o = 0.5f;
            float i = Mathf.Clamp(0.5f - borderThicknessFrac, 0.1f, 0.49f);
            List<Vector3> verts = new List<Vector3>(8)
            {
                new Vector3(-o, 0f, -o), // 0 outer BL
                new Vector3( o, 0f, -o), // 1 outer BR
                new Vector3( o, 0f,  o), // 2 outer TR
                new Vector3(-o, 0f,  o), // 3 outer TL
                new Vector3(-i, 0f, -i), // 4 inner BL
                new Vector3( i, 0f, -i), // 5 inner BR
                new Vector3( i, 0f,  i), // 6 inner TR
                new Vector3(-i, 0f,  i)  // 7 inner TL
            };
            List<Vector2> uvs = new List<Vector2>(8);
            for (int k = 0; k < 8; k++) uvs.Add(new Vector2(verts[k].x + 0.5f, verts[k].z + 0.5f));
            List<int> tris = new List<int>(24);
            AddQuadFacing(verts, tris, 0, 1, 5, 4, Vector3.up);
            AddQuadFacing(verts, tris, 1, 2, 6, 5, Vector3.up);
            AddQuadFacing(verts, tris, 2, 3, 7, 6, Vector3.up);
            AddQuadFacing(verts, tris, 3, 0, 4, 7, Vector3.up);
            return FinalizeValheimMesh("HollowFlatFrame", verts, uvs, tris);
        }

        /// <summary>
        /// Authentic 3D Monopoly Gable-Roofed House / Grand Hotel mesh (base at y=0, pitched roof peak at y=totalH).
        /// </summary>
        public static Mesh BuildPitchedRoofHouseMesh(float width, float wallH, float totalH, float depth)
        {
            float hx = width * 0.5f;
            float hz = depth * 0.5f;
            float ox = hx * 1.12f;
            float oz = hz * 1.08f;
            List<Vector3> verts = new List<Vector3>(40);
            List<Vector2> uvs = new List<Vector2>(40);
            List<int> tris = new List<int>(60);

            // 4 vertical walls (y = 0 .. wallH)
            AddSimpleBoxFace(verts, uvs, tris, Vector3.back,    new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz), new Vector3(hx, wallH, -hz),  new Vector3(-hx, wallH, -hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.forward, new Vector3(hx, 0f, hz),   new Vector3(-hx, 0f, hz), new Vector3(-hx, wallH, hz),  new Vector3(hx, wallH, hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.right,   new Vector3(hx, 0f, -hz),  new Vector3(hx, 0f, hz),  new Vector3(hx, wallH, hz),   new Vector3(hx, wallH, -hz));
            AddSimpleBoxFace(verts, uvs, tris, Vector3.left,    new Vector3(-hx, 0f, hz),  new Vector3(-hx, 0f, -hz),new Vector3(-hx, wallH, -hz), new Vector3(-hx, wallH, hz));

            // 2 triangular gable peaks (front -Z & back +Z)
            int gf = verts.Count;
            verts.Add(new Vector3(-ox, wallH, -oz)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(new Vector3( ox, wallH, -oz)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(new Vector3( 0f, totalH, -oz)); uvs.Add(new Vector2(0.5f, 1f));
            AddTriFacing(verts, tris, gf, gf + 1, gf + 2, Vector3.back);

            int gb = verts.Count;
            verts.Add(new Vector3( ox, wallH, oz)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(new Vector3(-ox, wallH, oz)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(new Vector3( 0f, totalH, oz)); uvs.Add(new Vector2(0.5f, 1f));
            AddTriFacing(verts, tris, gb, gb + 1, gb + 2, Vector3.forward);

            // 2 pitched roof slopes (-X and +X with slight eave overhang)
            Vector3 leftRoofN = new Vector3(-(totalH - wallH), ox, 0f).normalized;
            Vector3 rightRoofN = new Vector3(totalH - wallH, ox, 0f).normalized;
            AddSimpleBoxFace(verts, uvs, tris, leftRoofN,  new Vector3(-ox, wallH, oz),  new Vector3(-ox, wallH, -oz), new Vector3(0f, totalH, -oz), new Vector3(0f, totalH, oz));
            AddSimpleBoxFace(verts, uvs, tris, rightRoofN, new Vector3(ox, wallH, -oz),  new Vector3(ox, wallH, oz),   new Vector3(0f, totalH, oz),  new Vector3(0f, totalH, -oz));

            return FinalizeValheimMesh("MonopolyHouse3D", verts, uvs, tris);
        }
    }
}
