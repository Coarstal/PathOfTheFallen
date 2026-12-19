using System;
using System.Collections.Generic;
using UnityEngine;

namespace DvergrCasino
{
    public enum MonoTileKind
    {
        Start = 0,
        Street = 1,
        CommunityChest = 2,
        Tax = 3,
        Railroad = 4,
        Chance = 5,
        Jail = 6,
        Utility = 7,
        FreeParking = 8,
        GoToJail = 9
    }

    public enum MonoCardEffectKind
    {
        GiveCash = 0,          // +ParamA * scale from Bank
        PayBank = 1,           // -ParamA * scale to Bank
        MoveToTile = 2,        // Move forward to ParamA (collects +200*scale if passing Start)
        MoveBackSteps = 3,     // Move back ParamA tiles (e.g. 3 steps)
        GoToJail = 4,          // Immediate Jail without passing Start
        GetOutOfJailCard = 5,  // Keepable Get Out of Jail Free card
        StreetRepairs = 6,     // Pay ParamA*scale per House + ParamB*scale per Hotel
        CollectFromEach = 7,   // Collect ParamA*scale from every other living player/bot
        PayEachPlayer = 8,     // Pay ParamA*scale to every other living player/bot
        NearestRailroad2x = 9, // Advance to nearest Railroad (if owned, pay 2x rent; if unowned, may buy)
        NearestUtility10x = 10 // Advance to nearest Utility (if owned, pay 10x dice * scale)
    }

    public class MonoTileDef
    {
        public int Index;
        public MonoTileKind Kind;
        public int ColorGroup; // -1 for non-streets; 0=Brown, 1=LightBlue, 2=Pink, 3=Orange, 4=Red, 5=Yellow, 6=Green, 7=DarkBlue
        public string NameRu;
        public string ShortRu;
        public int BasePrice;      // At 1500 buy-in scale (1.0x)
        public int BaseHouseCost;  // 50, 100, 150, 200
        public int[] BaseRents;    // [0]=Base, [1]=1H, [2]=2H, [3]=3H, [4]=4H, [5]=Hotel (or Tax amount at [0])

        public bool IsBuyable
        {
            get { return Kind == MonoTileKind.Street || Kind == MonoTileKind.Railroad || Kind == MonoTileKind.Utility; }
        }
    }

    public class MonoDeckCardDef
    {
        public bool IsChance;
        public string TitleRu;
        public string TextRu;
        public MonoCardEffectKind Effect;
        public int ParamA;
        public int ParamB;
    }

    /// <summary>
    /// Official 40-Square Classic Hasbro Gaming Monopoly Board Definition,
    /// 16 Chance («Шанс ?») + 16 Community Chest («Общественная казна») cards,
    /// Buy-In proportional price scaler (min 1,500 Chips), 3D board coordinate mapper,
    /// and crisp procedural 1024x1024 3D Tabletop Board Texture generator.
    /// </summary>
    public static class CasinoMonopolyData
    {
        public const int MinBuyInChips = 1500;
        public const float BaseReferenceStack = 1500f;
        public const float BoardHalfExtent3D = 0.54f; // 1.08m x 1.08m square Hasbro board on 3D tabletop

        public static readonly Color[] GroupColors = new Color[8]
        {
            new Color(0.55f, 0.30f, 0.16f, 1f), // 0: Brown (Коричневая)
            new Color(0.42f, 0.78f, 0.96f, 1f), // 1: Light Blue (Голубая)
            new Color(0.86f, 0.26f, 0.62f, 1f), // 2: Pink (Розовая)
            new Color(0.95f, 0.56f, 0.12f, 1f), // 3: Orange (Оранжевая)
            new Color(0.88f, 0.18f, 0.18f, 1f), // 4: Red (Красная)
            new Color(0.94f, 0.84f, 0.16f, 1f), // 5: Yellow (Жёлтая)
            new Color(0.16f, 0.68f, 0.32f, 1f), // 6: Green (Зелёная)
            new Color(0.16f, 0.32f, 0.82f, 1f)  // 7: Dark Blue (Тёмно-синяя)
        };

        public static readonly string[] GroupNamesRu = new string[8]
        {
            "Коричневый квартал",
            "Голубой квартал",
            "Розовый квартал",
            "Оранжевый квартал",
            "Красный квартал",
            "Жёлтый квартал",
            "Зелёный квартал",
            "Тёмно-синий квартал"
        };

        public static readonly Color[] ActorTokenColors = new Color[6]
        {
            new Color(1.00f, 0.82f, 0.22f, 1f), // Seat 0: Gold
            new Color(0.30f, 0.88f, 0.56f, 1f), // Seat 1: Emerald
            new Color(0.36f, 0.70f, 1.00f, 1f), // Seat 2: Sapphire
            new Color(0.96f, 0.38f, 0.42f, 1f), // Seat 3: Ruby
            new Color(0.78f, 0.52f, 0.98f, 1f), // Actor 4: Дилер (Royal Amethyst)
            new Color(0.24f, 0.92f, 0.90f, 1f)  // Actor 5: «Бот» (Cyan Eitr)
        };

        public static readonly MonoTileDef[] Tiles = BuildTiles();
        public static readonly MonoDeckCardDef[] ChanceCards = BuildChanceCards();
        public static readonly MonoDeckCardDef[] ChestCards = BuildChestCards();

        private static Texture2D s_boardTexture1024;
        private static Sprite s_boardSprite;
        private static Texture2D s_cleanMaskedBoardTexture;
        private static Sprite s_cleanMaskedBoardSprite;

        public static int ScaleAmount(int baseVal, int matchBuyIn)
        {
            if (baseVal <= 0) return 0;
            int buyIn = Mathf.Max(MinBuyInChips, matchBuyIn);
            if (buyIn == MinBuyInChips) return baseVal;
            double scaled = (double)baseVal * ((double)buyIn / (double)MinBuyInChips);
            int val = (int)Math.Round(scaled);
            return Mathf.Max(1, val);
        }

        public static List<int> GetGroupTileIndices(int colorGroup)
        {
            List<int> list = new List<int>(3);
            for (int i = 0; i < 40; i++)
            {
                if (Tiles[i].Kind == MonoTileKind.Street && Tiles[i].ColorGroup == colorGroup)
                {
                    list.Add(i);
                }
            }
            return list;
        }

        /// <summary>
        /// Normalized 2D UV rectangle [uMin, vMin, uMax, vMax] in [0..1]x[0..1] for each of the 40 Hasbro tiles.
        /// Classic Hasbro layout viewed from Seated Player (-Z looking toward +Z):
        ///   Tile 0 («ВПЕРЁД») = Bottom-Right corner (u: 1-c..1, v: 0..c)
        ///   Tiles 1..9        = Bottom edge right-to-left
        ///   Tile 10 («ТЮРЬМА»)= Bottom-Left corner  (u: 0..c, v: 0..c)
        ///   Tiles 11..19      = Left edge bottom-to-top
        ///   Tile 20 («СТОЯНКА»)= Top-Left corner    (u: 0..c, v: 1-c..1)
        ///   Tiles 21..29      = Top edge left-to-right
        ///   Tile 30 («В ТЮРЬМУ»)= Top-Right corner  (u: 1-c..1, v: 1-c..1)
        ///   Tiles 31..39      = Right edge top-to-bottom
        /// </summary>
        public static Rect GetTileNormalizedUVRect(int tileIdx)
        {
            const float c = 0.130f;                   // Corner width/height (13% of board)
            const float s = (1.0f - 2f * c) / 9.0f;   // 9 edge streets per side (~0.08222f)

            int t = ((tileIdx % 40) + 40) % 40;
            if (t == 0) return new Rect(1f - c, 0f, c, c);
            if (t < 10)
            {
                int k = t - 1; // 0..8 right-to-left
                float xMin = (1f - c) - (k + 1) * s;
                return new Rect(xMin, 0f, s, c);
            }
            if (t == 10) return new Rect(0f, 0f, c, c);
            if (t < 20)
            {
                int k = t - 11; // 0..8 bottom-to-top
                float yMin = c + k * s;
                return new Rect(0f, yMin, c, s);
            }
            if (t == 20) return new Rect(0f, 1f - c, c, c);
            if (t < 30)
            {
                int k = t - 21; // 0..8 left-to-right
                float xMin = c + k * s;
                return new Rect(xMin, 1f - c, s, c);
            }
            if (t == 30) return new Rect(1f - c, 1f - c, c, c);

            int kr = t - 31; // 0..8 top-to-bottom
            float yrMin = (1f - c) - (kr + 1) * s;
            return new Rect(1f - c, yrMin, c, s);
        }

        /// <summary>
        /// Converts a tile index (0..39) to table-local 3D coordinates on the Hasbro board slab.
        /// </summary>
        public static Vector3 GetTileLocalCenter3D(int tileIdx, float yHeight)
        {
            Rect uv = GetTileNormalizedUVRect(tileIdx);
            Vector2 c = uv.center;
            float lx = Mathf.Lerp(-BoardHalfExtent3D, BoardHalfExtent3D, c.x);
            float lz = Mathf.Lerp(-BoardHalfExtent3D, BoardHalfExtent3D, c.y);
            return new Vector3(lx, yHeight, lz);
        }

        /// <summary>
        /// Token slot offset inside a tile so up to 6 players/bots standing on the same tile never overlap!
        /// </summary>
        public static Vector3 GetActorTokenLocalPos3D(int tileIdx, int actorSlot0To5, bool inJail, float yHeight)
        {
            Vector3 basePos = GetTileLocalCenter3D(tileIdx, yHeight);
            if (tileIdx == 10)
            {
                if (inJail)
                {
                    // Inner orange Jail cell (upper-right sub-quadrant of Tile 10)
                    int jx = actorSlot0To5 % 2;
                    int jz = actorSlot0To5 / 2;
                    return basePos + new Vector3(0.012f + (jx - 0.5f) * 0.022f, 0f, 0.014f + (jz - 1f) * 0.018f);
                }
                else
                {
                    // "Just Visiting" L-corridor along outer bottom/left rim of Tile 10
                    float t = actorSlot0To5 / 5f;
                    return basePos + new Vector3(Mathf.Lerp(-0.042f, 0.024f, t), 0f, -0.042f);
                }
            }

            int col = actorSlot0To5 % 3;
            int row = actorSlot0To5 / 3;
            float ox = (col - 1) * 0.021f;
            float oz = (row - 0.5f) * 0.022f;
            if (tileIdx > 10 && tileIdx < 20 || tileIdx > 30 && tileIdx < 40)
            {
                float tmp = ox; ox = oz; oz = tmp;
            }
            return basePos + new Vector3(ox, 0f, oz);
        }

        /// <summary>
        /// Local 3D position and rotation for the colored house/hotel strip along the inner border of a street tile!
        /// </summary>
        public static void GetStreetBuildingStrip3D(int tileIdx, int houseSlot, int totalSlots, float yHeight, out Vector3 localPos, out Quaternion localRot)
        {
            Rect uv = GetTileNormalizedUVRect(tileIdx);
            float span = (totalSlots <= 1) ? 0f : ((houseSlot - (totalSlots - 1) * 0.5f) / Mathf.Max(1f, totalSlots) * 0.72f);

            float u = uv.center.x;
            float v = uv.center.y;
            localRot = Quaternion.identity;

            if (tileIdx > 0 && tileIdx < 10) // Bottom row: inner strip is near uv.yMax
            {
                u = uv.center.x + span * uv.width;
                v = uv.yMax - uv.height * 0.16f;
                localRot = Quaternion.identity;
            }
            else if (tileIdx > 10 && tileIdx < 20) // Left column: inner strip is near uv.xMax
            {
                u = uv.xMax - uv.width * 0.16f;
                v = uv.center.y + span * uv.height;
                localRot = Quaternion.Euler(0f, 90f, 0f);
            }
            else if (tileIdx > 20 && tileIdx < 30) // Top row: inner strip is near uv.yMin
            {
                u = uv.center.x + span * uv.width;
                v = uv.yMin + uv.height * 0.16f;
                localRot = Quaternion.Euler(0f, 180f, 0f);
            }
            else // Right column: inner strip is near uv.xMin
            {
                u = uv.xMin + uv.width * 0.16f;
                v = uv.center.y + span * uv.height;
                localRot = Quaternion.Euler(0f, -90f, 0f);
            }

            localPos = new Vector3(
                Mathf.Lerp(-BoardHalfExtent3D, BoardHalfExtent3D, u),
                yHeight,
                Mathf.Lerp(-BoardHalfExtent3D, BoardHalfExtent3D, v));
        }

        /// <summary>
        /// Hit-tests a table-local XZ point against the 40 squares of the 3D Hasbro board. Returns 0..39 or -1.
        /// </summary>
        public static int HitTestBoardTileFromLocalXZ(Vector2 localXZ)
        {
            if (Mathf.Abs(localXZ.x) > BoardHalfExtent3D || Mathf.Abs(localXZ.y) > BoardHalfExtent3D)
            {
                return -1;
            }
            float u = Mathf.InverseLerp(-BoardHalfExtent3D, BoardHalfExtent3D, localXZ.x);
            float v = Mathf.InverseLerp(-BoardHalfExtent3D, BoardHalfExtent3D, localXZ.y);

            for (int i = 0; i < 40; i++)
            {
                if (GetTileNormalizedUVRect(i).Contains(new Vector2(u, v)))
                {
                    return i;
                }
            }
            return -1;
        }

        public static Texture2D GetHasbroBoardTexture()
        {
            if (s_boardTexture1024 != null) return s_boardTexture1024;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return Texture2D.whiteTexture;

            // Load embedded 2048x2048 full Russian Hasbro Monopoly board artwork with hardware anisotropic mipmaps!
            Texture2D richBoard = CasinoAssetAtlas.GetTexture("Felt_Monopoly.png", false, true);
            if (richBoard != null && richBoard.width >= 512)
            {
                s_boardTexture1024 = richBoard;
                return s_boardTexture1024;
            }

            const int W = 1024;
            Color32[] px = new Color32[W * W];

            // Classic warm mint-cream Hasbro Monopoly board background
            Color32 bgMint = new Color32(212, 232, 214, 255);
            Color32 centerFelt = new Color32(198, 224, 202, 255);
            Color32 inkDark = new Color32(24, 28, 26, 255);
            Color32 goldTrim = new Color32(198, 158, 66, 255);

            for (int i = 0; i < px.Length; i++) px[i] = centerFelt;

            // Paint outer frame & all 40 squares with crisp borders and Hasbro color bands!
            FillRect(px, W, 0, 0, W - 1, W - 1, inkDark);
            FillRect(px, W, 4, 4, W - 5, W - 5, goldTrim);
            FillRect(px, W, 8, 8, W - 9, W - 9, centerFelt);

            for (int t = 0; t < 40; t++)
            {
                Rect uv = GetTileNormalizedUVRect(t);
                int x0 = Mathf.Clamp(Mathf.RoundToInt(uv.xMin * (W - 1)), 0, W - 1);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(uv.yMin * (W - 1)), 0, W - 1);
                int x1 = Mathf.Clamp(Mathf.RoundToInt(uv.xMax * (W - 1)), 0, W - 1);
                int y1 = Mathf.Clamp(Mathf.RoundToInt(uv.yMax * (W - 1)), 0, W - 1);

                FillRect(px, W, x0, y0, x1, y1, inkDark);
                FillRect(px, W, x0 + 2, y0 + 2, x1 - 2, y1 - 2, bgMint);

                MonoTileDef def = Tiles[t];
                if (def.Kind == MonoTileKind.Street && def.ColorGroup >= 0 && def.ColorGroup < 8)
                {
                    Color32 bandCol = GroupColors[def.ColorGroup];
                    int bandThick = 28;
                    if (t > 0 && t < 10) // Bottom row -> color band at top (inner) edge
                    {
                        FillRect(px, W, x0 + 2, y1 - bandThick - 2, x1 - 2, y1 - 2, inkDark);
                        FillRect(px, W, x0 + 2, y1 - bandThick, x1 - 2, y1 - 2, bandCol);
                    }
                    else if (t > 10 && t < 20) // Left col -> color band at right (inner) edge
                    {
                        FillRect(px, W, x1 - bandThick - 2, y0 + 2, x1 - 2, y1 - 2, inkDark);
                        FillRect(px, W, x1 - bandThick, y0 + 2, x1 - 2, y1 - 2, bandCol);
                    }
                    else if (t > 20 && t < 30) // Top row -> color band at bottom (inner) edge
                    {
                        FillRect(px, W, x0 + 2, y0 + 2, x1 - 2, y0 + bandThick + 2, inkDark);
                        FillRect(px, W, x0 + 2, y0 + 2, x1 - 2, y0 + bandThick, bandCol);
                    }
                    else // Right col -> color band at left (inner) edge
                    {
                        FillRect(px, W, x0 + 2, y0 + 2, x0 + bandThick + 2, y1 - 2, inkDark);
                        FillRect(px, W, x0 + 2, y0 + 2, x0 + bandThick, y1 - 2, bandCol);
                    }
                }
                else if (def.Kind == MonoTileKind.Start)
                {
                    // Corner 0: Warm red-gold GO emblem
                    FillRect(px, W, x0 + 10, y0 + 10, x1 - 10, y1 - 10, new Color32(236, 224, 186, 255));
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 34, new Color32(204, 42, 42, 255));
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 24, new Color32(248, 226, 152, 255));
                }
                else if (def.Kind == MonoTileKind.Jail)
                {
                    // Corner 10: Orange Jail sub-box in upper-right with iron bars!
                    int jx0 = x0 + (x1 - x0) * 34 / 100;
                    int jy0 = y0 + (y1 - y0) * 34 / 100;
                    FillRect(px, W, jx0, jy0, x1 - 3, y1 - 3, inkDark);
                    FillRect(px, W, jx0 + 3, jy0 + 3, x1 - 5, y1 - 5, new Color32(238, 134, 42, 255));
                    for (int b = 1; b <= 4; b++)
                    {
                        int bx = jx0 + b * (x1 - 5 - jx0) / 5;
                        FillRect(px, W, bx - 1, jy0 + 10, bx + 1, y1 - 12, inkDark);
                    }
                }
                else if (def.Kind == MonoTileKind.FreeParking)
                {
                    // Corner 20: Free Parking medallion
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 38, new Color32(208, 48, 48, 255));
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 30, new Color32(246, 238, 212, 255));
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 14, new Color32(218, 172, 54, 255));
                }
                else if (def.Kind == MonoTileKind.GoToJail)
                {
                    // Corner 30: Blue Police / Go To Jail medallion
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 38, new Color32(36, 76, 156, 255));
                    DrawCircle(px, W, (x0 + x1) / 2, (y0 + y1) / 2, 28, new Color32(226, 238, 252, 255));
                }
                else if (def.Kind == MonoTileKind.Railroad)
                {
                    int cx = (x0 + x1) / 2;
                    int cy = (y0 + y1) / 2;
                    FillRect(px, W, cx - 16, cy - 12, cx + 16, cy + 12, new Color32(38, 42, 48, 255));
                    DrawCircle(px, W, cx - 9, cy - 14, 5, goldTrim);
                    DrawCircle(px, W, cx + 9, cy - 14, 5, goldTrim);
                }
                else if (def.Kind == MonoTileKind.Chance)
                {
                    int cx = (x0 + x1) / 2;
                    int cy = (y0 + y1) / 2;
                    DrawCircle(px, W, cx, cy, 18, new Color32(236, 118, 36, 255));
                    DrawCircle(px, W, cx, cy, 11, bgMint);
                }
                else if (def.Kind == MonoTileKind.CommunityChest)
                {
                    int cx = (x0 + x1) / 2;
                    int cy = (y0 + y1) / 2;
                    FillRect(px, W, cx - 17, cy - 13, cx + 17, cy + 9, new Color32(46, 128, 206, 255));
                    FillRect(px, W, cx - 17, cy + 2, cx + 17, cy + 5, goldTrim);
                }
                else if (def.Kind == MonoTileKind.Utility)
                {
                    int cx = (x0 + x1) / 2;
                    int cy = (y0 + y1) / 2;
                    Color32 uCol = (t == 12) ? new Color32(242, 198, 44, 255) : new Color32(62, 158, 224, 255);
                    DrawCircle(px, W, cx, cy, 18, uCol);
                }
                else if (def.Kind == MonoTileKind.Tax)
                {
                    int cx = (x0 + x1) / 2;
                    int cy = (y0 + y1) / 2;
                    DrawDiamond(px, W, cx, cy, 16, new Color32(186, 144, 48, 255));
                }
            }

            // Center Board Embellishments: Crimson «МОНОПОЛИЯ» diagonal-style banner + Chance & Community Chest card outlines!
            DrawRotatedBox(px, W, 512, 512, 420, 96, -45f, inkDark);
            DrawRotatedBox(px, W, 512, 512, 410, 86, -45f, new Color32(246, 236, 212, 255));
            DrawRotatedBox(px, W, 512, 512, 398, 74, -45f, new Color32(204, 34, 38, 255));

            // Community Chest deck slot (upper-left of center)
            DrawRotatedBox(px, W, 336, 688, 156, 102, -45f, new Color32(46, 122, 196, 255));
            DrawRotatedBox(px, W, 336, 688, 146, 92, -45f, centerFelt);

            // Chance deck slot (lower-right of center)
            DrawRotatedBox(px, W, 688, 336, 156, 102, -45f, new Color32(228, 112, 34, 255));
            DrawRotatedBox(px, W, 688, 336, 146, 92, -45f, centerFelt);

            s_boardTexture1024 = new Texture2D(W, W, TextureFormat.RGBA32, true);
            s_boardTexture1024.name = "CasTex_HasbroMonopolyBoard";
            s_boardTexture1024.wrapMode = TextureWrapMode.Clamp;
            s_boardTexture1024.filterMode = FilterMode.Trilinear;
            s_boardTexture1024.anisoLevel = 8;
            s_boardTexture1024.SetPixels32(px);
            s_boardTexture1024.Apply(true, false);
            return s_boardTexture1024;
        }

        public static Sprite GetHasbroBoardSprite()
        {
            if (s_boardSprite != null) return s_boardSprite;
            Texture2D tex = GetHasbroBoardTexture();
            s_boardSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return s_boardSprite;
        }

        public static bool IsBoardPriceTile(int tileIdx)
        {
            if (tileIdx < 0 || tileIdx >= 40) return false;
            MonoTileDef def = Tiles[tileIdx];
            return tileIdx == 0 || def.IsBuyable || def.Kind == MonoTileKind.Tax;
        }

        public static string FormatBoardMoneyCompact(int amount)
        {
            if (amount < 0) amount = 0;
            if (amount >= 1000000)
            {
                return (amount / 1000000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " млн";
            }
            if (amount >= 100000)
            {
                return (amount / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "К М";
            }
            return amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ') + " М";
        }

        /// <summary>
        /// Shared UV-space placement for dynamic board price overlays (identical math for 2D UI &amp; 3D WorldSpace Canvas).
        /// </summary>
        public static bool TryGetTilePriceOverlayUV(int tileIdx, out Vector2 uvCenter, out float rotZ, out Vector2 uvSize)
        {
            uvCenter = Vector2.zero;
            rotZ = 0f;
            uvSize = Vector2.zero;
            if (!IsBoardPriceTile(tileIdx)) return false;

            if (tileIdx == 0)
            {
                const float invSqrt2 = 0.70710678f;
                const float nCenter = 0.0315f;
                uvCenter = new Vector2(0.935f - nCenter * invSqrt2, 0.065f + nCenter * invSqrt2);
                rotZ = 45f;
                uvSize = new Vector2(0.088f, 0.0135f);
                return true;
            }

            Rect uv = GetTileNormalizedUVRect(tileIdx);
            const float rimDist = 0.012f;
            const float bandThick = 0.0155f;
            const float sideInset = 0.004f;

            if (tileIdx > 0 && tileIdx < 10)
            {
                uvCenter = new Vector2(uv.center.x, rimDist);
                rotZ = 0f;
                uvSize = new Vector2(uv.width - sideInset, bandThick);
                return true;
            }
            if (tileIdx > 10 && tileIdx < 20)
            {
                uvCenter = new Vector2(rimDist, uv.center.y);
                rotZ = -90f;
                uvSize = new Vector2(uv.height - sideInset, bandThick);
                return true;
            }
            if (tileIdx > 20 && tileIdx < 30)
            {
                uvCenter = new Vector2(uv.center.x, 1f - rimDist);
                rotZ = 180f;
                uvSize = new Vector2(uv.width - sideInset, bandThick);
                return true;
            }
            uvCenter = new Vector2(1f - rimDist, uv.center.y);
            rotZ = 90f;
            uvSize = new Vector2(uv.height - sideInset, bandThick);
            return true;
        }

        private static Color32 SampleCleanTileBackground(Color32[] src, int w, int h, float u, float v)
        {
            Color32 fallback = new Color32(224, 240, 225, 255);
            int cx = Mathf.Clamp(Mathf.RoundToInt(u * (w - 1)), 0, w - 1);
            int cy = Mathf.Clamp(Mathf.RoundToInt(v * (h - 1)), 0, h - 1);
            long sr = 0, sg = 0, sb = 0;
            int cnt = 0;
            for (int dy = -2; dy <= 2; dy++)
            {
                int py = Mathf.Clamp(cy + dy, 0, h - 1);
                int row = py * w;
                for (int dx = -2; dx <= 2; dx++)
                {
                    int pxIdx = Mathf.Clamp(cx + dx, 0, w - 1);
                    Color32 c = src[row + pxIdx];
                    // Skip dark ink or saturated accents; keep bright pastel tile paper pixels
                    int lum = (c.r * 3 + c.g * 6 + c.b) / 10;
                    if (lum >= 180)
                    {
                        sr += c.r; sg += c.g; sb += c.b;
                        cnt++;
                    }
                }
            }
            if (cnt == 0) return fallback;
            return new Color32((byte)(sr / cnt), (byte)(sg / cnt), (byte)(sb / cnt), 255);
        }

        /// <summary>
        /// Returns a cloned copy of the 2048x2048 Hasbro Monopoly board with baked static price strips cleanly erased
        /// on all 28 buyable properties, both Tax tiles, and Corner 0 («ПОЛУЧИТЕ 200 М») so live scaled prices render crisply.
        /// </summary>
        public static Texture2D GetCleanMaskedBoardTexture()
        {
            if (s_cleanMaskedBoardTexture != null) return s_cleanMaskedBoardTexture;
            Texture2D src = GetHasbroBoardTexture();
            if (src == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return src;
            }
            if (!src.isReadable)
            {
                s_cleanMaskedBoardTexture = src;
                return s_cleanMaskedBoardTexture;
            }

            int W = src.width;
            int H = src.height;
            Color32[] px = src.GetPixels32();
            int sideInsetPx = Mathf.Max(2, Mathf.RoundToInt(6f * W / 2048f));

            // 1) Mask baked price band [0.004 .. 0.0195] from outer board rim on all 28 buyable tiles + Tax 4 & 38
            for (int t = 1; t < 40; t++)
            {
                MonoTileDef def = Tiles[t];
                if (!def.IsBuyable && def.Kind != MonoTileKind.Tax) continue;
                Rect uv = GetTileNormalizedUVRect(t);

                if (t < 10)
                {
                    Color32 bg = SampleCleanTileBackground(px, W, H, uv.center.x, 0.030f);
                    int x0 = Mathf.Clamp(Mathf.RoundToInt(uv.xMin * (W - 1)) + sideInsetPx, 0, W - 1);
                    int x1 = Mathf.Clamp(Mathf.RoundToInt(uv.xMax * (W - 1)) - sideInsetPx, 0, W - 1);
                    int y0 = Mathf.Clamp(Mathf.RoundToInt(0.004f * (H - 1)), 0, H - 1);
                    int y1 = Mathf.Clamp(Mathf.RoundToInt(0.0195f * (H - 1)), 0, H - 1);
                    FillRect(px, W, x0, y0, x1, y1, bg);
                }
                else if (t > 10 && t < 20)
                {
                    Color32 bg = SampleCleanTileBackground(px, W, H, 0.030f, uv.center.y);
                    int x0 = Mathf.Clamp(Mathf.RoundToInt(0.004f * (W - 1)), 0, W - 1);
                    int x1 = Mathf.Clamp(Mathf.RoundToInt(0.0195f * (W - 1)), 0, W - 1);
                    int y0 = Mathf.Clamp(Mathf.RoundToInt(uv.yMin * (H - 1)) + sideInsetPx, 0, H - 1);
                    int y1 = Mathf.Clamp(Mathf.RoundToInt(uv.yMax * (H - 1)) - sideInsetPx, 0, H - 1);
                    FillRect(px, W, x0, y0, x1, y1, bg);
                }
                else if (t > 20 && t < 30)
                {
                    Color32 bg = SampleCleanTileBackground(px, W, H, uv.center.x, 1f - 0.030f);
                    int x0 = Mathf.Clamp(Mathf.RoundToInt(uv.xMin * (W - 1)) + sideInsetPx, 0, W - 1);
                    int x1 = Mathf.Clamp(Mathf.RoundToInt(uv.xMax * (W - 1)) - sideInsetPx, 0, W - 1);
                    int y0 = Mathf.Clamp(Mathf.RoundToInt((1f - 0.0195f) * (H - 1)), 0, H - 1);
                    int y1 = Mathf.Clamp(Mathf.RoundToInt((1f - 0.004f) * (H - 1)), 0, H - 1);
                    FillRect(px, W, x0, y0, x1, y1, bg);
                }
                else if (t > 30 && t < 40)
                {
                    Color32 bg = SampleCleanTileBackground(px, W, H, 1f - 0.030f, uv.center.y);
                    int x0 = Mathf.Clamp(Mathf.RoundToInt((1f - 0.0195f) * (W - 1)), 0, W - 1);
                    int x1 = Mathf.Clamp(Mathf.RoundToInt((1f - 0.004f) * (W - 1)), 0, W - 1);
                    int y0 = Mathf.Clamp(Mathf.RoundToInt(uv.yMin * (H - 1)) + sideInsetPx, 0, H - 1);
                    int y1 = Mathf.Clamp(Mathf.RoundToInt(uv.yMax * (H - 1)) - sideInsetPx, 0, H - 1);
                    FillRect(px, W, x0, y0, x1, y1, bg);
                }
            }

            // 2) Mask Corner 0 («ПОЛУЧИТЕ 200 М») diagonal band: n in [0.0265 .. 0.0365], t in [-0.044 .. 0.044]
            const float invSqrt2 = 0.70710678f;
            const float cu = 0.935f;
            const float cv = 0.065f;
            Color32 c0Bg = SampleCleanTileBackground(px, W, H, cu - 0.041f * invSqrt2, cv + 0.041f * invSqrt2);
            int c0x0 = Mathf.Clamp(Mathf.FloorToInt(0.873f * (W - 1)), 0, W - 1);
            int c0x1 = Mathf.Clamp(Mathf.CeilToInt(0.996f * (W - 1)), 0, W - 1);
            int c0y0 = Mathf.Clamp(Mathf.FloorToInt(0.004f * (H - 1)), 0, H - 1);
            int c0y1 = Mathf.Clamp(Mathf.CeilToInt(0.127f * (H - 1)), 0, H - 1);
            for (int y = c0y0; y <= c0y1; y++)
            {
                float v = y / (float)(H - 1);
                float dv = v - cv;
                int row = y * W;
                for (int x = c0x0; x <= c0x1; x++)
                {
                    float u = x / (float)(W - 1);
                    float du = u - cu;
                    float tang = du * invSqrt2 + dv * invSqrt2;
                    float norm = -du * invSqrt2 + dv * invSqrt2;
                    if (norm >= 0.0265f && norm <= 0.0365f && tang >= -0.044f && tang <= 0.044f)
                    {
                        px[row + x] = c0Bg;
                    }
                }
            }

            s_cleanMaskedBoardTexture = new Texture2D(W, H, TextureFormat.RGBA32, true);
            s_cleanMaskedBoardTexture.name = "CasTex_MonopolyBoard_CleanMasked";
            s_cleanMaskedBoardTexture.wrapMode = TextureWrapMode.Clamp;
            s_cleanMaskedBoardTexture.filterMode = FilterMode.Trilinear;
            s_cleanMaskedBoardTexture.anisoLevel = 8;
            s_cleanMaskedBoardTexture.SetPixels32(px);
            s_cleanMaskedBoardTexture.Apply(true, false);
            return s_cleanMaskedBoardTexture;
        }

        public static Sprite GetCleanMaskedBoardSprite()
        {
            if (s_cleanMaskedBoardSprite != null) return s_cleanMaskedBoardSprite;
            Texture2D tex = GetCleanMaskedBoardTexture();
            s_cleanMaskedBoardSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return s_cleanMaskedBoardSprite;
        }

        private static void FillRect(Color32[] px, int w, int x0, int y0, int x1, int y1, Color32 col)
        {
            int ax = Mathf.Clamp(Mathf.Min(x0, x1), 0, w - 1);
            int bx = Mathf.Clamp(Mathf.Max(x0, x1), 0, w - 1);
            int ay = Mathf.Clamp(Mathf.Min(y0, y1), 0, w - 1);
            int by = Mathf.Clamp(Mathf.Max(y0, y1), 0, w - 1);
            for (int y = ay; y <= by; y++)
            {
                int row = y * w;
                for (int x = ax; x <= bx; x++) px[row + x] = col;
            }
        }

        private static void DrawCircle(Color32[] px, int w, int cx, int cy, int r, Color32 col)
        {
            int r2 = r * r;
            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= w) continue;
                int dy = y - cy;
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= w) continue;
                    int dx = x - cx;
                    if (dx * dx + dy * dy <= r2) px[y * w + x] = col;
                }
            }
        }

        private static void DrawDiamond(Color32[] px, int w, int cx, int cy, int r, Color32 col)
        {
            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= w) continue;
                int dy = Mathf.Abs(y - cy);
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= w) continue;
                    if (Mathf.Abs(x - cx) + dy <= r) px[y * w + x] = col;
                }
            }
        }

        private static void DrawRotatedBox(Color32[] px, int w, int cx, int cy, int boxW, int boxH, float angleDeg, Color32 col)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad);
            float sn = Mathf.Sin(rad);
            float hw = boxW * 0.5f;
            float hh = boxH * 0.5f;
            int bound = Mathf.CeilToInt(Mathf.Sqrt(hw * hw + hh * hh)) + 2;

            for (int y = cy - bound; y <= cy + bound; y++)
            {
                if (y < 0 || y >= w) continue;
                float dy = y - cy;
                for (int x = cx - bound; x <= cx + bound; x++)
                {
                    if (x < 0 || x >= w) continue;
                    float dx = x - cx;
                    float lx = dx * cs + dy * sn;
                    float ly = -dx * sn + dy * cs;
                    if (Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hh)
                    {
                        px[y * w + x] = col;
                    }
                }
            }
        }

        private static MonoTileDef[] BuildTiles()
        {
            MonoTileDef[] t = new MonoTileDef[40];
            t[0]  = Special(0,  MonoTileKind.Start,          "ВПЕРЁД (СТАРТ)",        "СТАРТ",  200);
            t[1]  = Street (1,  0, "Житная ул.",             "Житная",       60,  50,   2,  10,  30,   90,  160,  250);
            t[2]  = Special(2,  MonoTileKind.CommunityChest, "Общественная казна",    "Казна",    0);
            t[3]  = Street (3,  0, "Нагатинская ул.",        "Нагатин.",     60,  50,   4,  20,  60,  180,  320,  450);
            t[4]  = Special(4,  MonoTileKind.Tax,            "Подоходный налог",      "Налог",  200);
            t[5]  = Station(5,     "Рижская ж/д",            "Рижская");
            t[6]  = Street (6,  1, "Варшавское шоссе",       "Варшав.",     100,  50,   6,  30,  90,  270,  400,  550);
            t[7]  = Special(7,  MonoTileKind.Chance,         "Шанс ?",                "Шанс ?",   0);
            t[8]  = Street (8,  1, "ул. Огарёва",            "Огарёва",     100,  50,   6,  30,  90,  270,  400,  550);
            t[9]  = Street (9,  1, "Первая Парковая ул.",    "1-я Парк.",   120,  50,   8,  40, 100,  300,  450,  600);

            t[10] = Special(10, MonoTileKind.Jail,           "ТЮРЬМА / В ГОСТЯХ",     "ТЮРЬМА",   0);
            t[11] = Street (11, 2, "ул. Полянка",            "Полянка",     140, 100,  10,  50, 150,  450,  625,  750);
            t[12] = Util   (12,    "Электростанция",         "Электро");
            t[13] = Street (13, 2, "ул. Сретенка",           "Сретенка",    140, 100,  10,  50, 150,  450,  625,  750);
            t[14] = Street (14, 2, "Ростовская наб.",        "Ростовск.",   160, 100,  12,  60, 180,  500,  700,  900);
            t[15] = Station(15,    "Курская ж/д",            "Курская");
            t[16] = Street (16, 3, "Рязанский проспект",     "Рязанск.",    180, 100,  14,  70, 200,  550,  750,  950);
            t[17] = Special(17, MonoTileKind.CommunityChest, "Общественная казна",    "Казна",    0);
            t[18] = Street (18, 3, "ул. Вавилова",           "Вавилова",    180, 100,  14,  70, 200,  550,  750,  950);
            t[19] = Street (19, 3, "Рублёвское шоссе",       "Рублёвка",    200, 100,  16,  80, 220,  600,  800, 1000);

            t[20] = Special(20, MonoTileKind.FreeParking,    "БЕСПЛАТНАЯ СТОЯНКА",    "СТОЯНКА",  0);
            t[21] = Street (21, 4, "Тверская ул.",           "Тверская",    220, 150,  18,  90, 250,  700,  875, 1050);
            t[22] = Special(22, MonoTileKind.Chance,         "Шанс ?",                "Шанс ?",   0);
            t[23] = Street (23, 4, "Пушкинская ул.",         "Пушкин.",     220, 150,  18,  90, 250,  700,  875, 1050);
            t[24] = Street (24, 4, "Площадь Маяковского",    "Маяковск.",   240, 150,  20, 100, 300,  750,  925, 1100);
            t[25] = Station(25,    "Казанская ж/д",          "Казанская");
            t[26] = Street (26, 5, "Грузинский Вал",         "Груз. Вал",   260, 150,  22, 110, 330,  800,  975, 1150);
            t[27] = Street (27, 5, "ул. Чайковского",        "Чайковск.",   260, 150,  22, 110, 330,  800,  975, 1150);
            t[28] = Util   (28,    "Водопровод",             "Вода");
            t[29] = Street (29, 5, "Смоленская площадь",     "Смоленск.",   280, 150,  24, 120, 360,  850, 1025, 1200);

            t[30] = Special(30, MonoTileKind.GoToJail,       "ОТПРАВЛЯЙТЕСЬ В ТЮРЬМУ","В ТЮРЬМУ", 0);
            t[31] = Street (31, 6, "ул. Щусева",             "Щусева",      300, 200,  26, 130, 390,  900, 1100, 1275);
            t[32] = Street (32, 6, "Гоголевский бульвар",    "Гоголев.",    300, 200,  26, 130, 390,  900, 1100, 1275);
            t[33] = Special(33, MonoTileKind.CommunityChest, "Общественная казна",    "Казна",    0);
            t[34] = Street (34, 6, "Кутузовский проспект",   "Кутузов.",    320, 200,  28, 150, 450, 1000, 1200, 1400);
            t[35] = Station(35,    "Ленинградская ж/д",      "Ленингр.");
            t[36] = Special(36, MonoTileKind.Chance,         "Шанс ?",                "Шанс ?",   0);
            t[37] = Street (37, 7, "ул. Малая Бронная",      "М. Бронная",  350, 200,  35, 175, 500, 1100, 1300, 1500);
            t[38] = Special(38, MonoTileKind.Tax,            "Сверхналог",            "Налог",  100);
            t[39] = Street (39, 7, "ул. Арбат",              "Арбат",       400, 200,  50, 200, 600, 1400, 1700, 2000);
            return t;
        }

        private static MonoTileDef Street(int idx, int grp, string name, string sh, int price, int houseCost, int r0, int r1, int r2, int r3, int r4, int r5)
        {
            return new MonoTileDef
            {
                Index = idx,
                Kind = MonoTileKind.Street,
                ColorGroup = grp,
                NameRu = name,
                ShortRu = sh,
                BasePrice = price,
                BaseHouseCost = houseCost,
                BaseRents = new int[6] { r0, r1, r2, r3, r4, r5 }
            };
        }

        private static MonoTileDef Station(int idx, string name, string sh)
        {
            return new MonoTileDef
            {
                Index = idx,
                Kind = MonoTileKind.Railroad,
                ColorGroup = -1,
                NameRu = name,
                ShortRu = sh,
                BasePrice = 200,
                BaseHouseCost = 0,
                BaseRents = new int[4] { 25, 50, 100, 200 }
            };
        }

        private static MonoTileDef Util(int idx, string name, string sh)
        {
            return new MonoTileDef
            {
                Index = idx,
                Kind = MonoTileKind.Utility,
                ColorGroup = -1,
                NameRu = name,
                ShortRu = sh,
                BasePrice = 150,
                BaseHouseCost = 0,
                BaseRents = new int[2] { 4, 10 }
            };
        }

        private static MonoTileDef Special(int idx, MonoTileKind kind, string name, string sh, int baseAmt)
        {
            return new MonoTileDef
            {
                Index = idx,
                Kind = kind,
                ColorGroup = -1,
                NameRu = name,
                ShortRu = sh,
                BasePrice = baseAmt,
                BaseHouseCost = 0,
                BaseRents = new int[1] { baseAmt }
            };
        }

        private static MonoDeckCardDef[] BuildChanceCards()
        {
            return new MonoDeckCardDef[16]
            {
                Card(true, "ШАНС: ВПЕРЁД!", "Отправляйтесь на поле «ВПЕРЁД» и получите зарплату круга.", MonoCardEffectKind.MoveToTile, 0, 0),
                Card(true, "ШАНС: ПРОГУЛКА ПО АРБАТУ", "Отправляйтесь прямо на ул. Арбат!", MonoCardEffectKind.MoveToTile, 39, 0),
                Card(true, "ШАНС: ПЛОЩАДЬ МАЯКОВСКОГО", "Отправляйтесь на Площадь Маяковского. Если пройдёте «ВПЕРЁД», получите бонус круга.", MonoCardEffectKind.MoveToTile, 24, 0),
                Card(true, "ШАНС: УЛИЦА ПОЛЯНКА", "Отправляйтесь на ул. Полянка. Если пройдёте «ВПЕРЁД», получите бонус круга.", MonoCardEffectKind.MoveToTile, 11, 0),
                Card(true, "ШАНС: РИЖСКИЙ ВОКЗАЛ", "Отправляйтесь в поездку с Рижской железной дороги.", MonoCardEffectKind.MoveToTile, 5, 0),
                Card(true, "ШАНС: СКОРЫЙ ПОЕЗД", "Идите на ближайшую ж/д! Если она куплена — заплатите владельцу ДВОЙНУЮ ренту.", MonoCardEffectKind.NearestRailroad2x, 0, 0),
                Card(true, "ШАНС: ЭКСПРЕСС-МАРШРУТ", "Пройдите на ближайшую ж/д! Если у неё есть владелец — заплатите 2x ренту.", MonoCardEffectKind.NearestRailroad2x, 0, 0),
                Card(true, "ШАНС: КОММУНАЛЬНАЯ СЕТЬ", "Пройдите на ближайшее предприятие! Если оно чужое — заплатите 10x суммы кубиков.", MonoCardEffectKind.NearestUtility10x, 0, 0),
                Card(true, "ШАНС: ДИВИДЕНДЫ БАНКА", "Банк выплачивает вам дивиденды!", MonoCardEffectKind.GiveCash, 50, 0),
                Card(true, "ШАНС: ССУДА НА СТРОИТЕЛЬСТВО", "Наступил срок выплаты дохода по вашей строительной ссуде!", MonoCardEffectKind.GiveCash, 150, 0),
                Card(true, "ШАНС: ПОБЕДА В КОНКУРСЕ", "Вы выиграли турнир кроссвордов!", MonoCardEffectKind.GiveCash, 100, 0),
                Card(true, "ШАНС: ШАГ НАЗАД", "Вернитесь на 3 поля назад!", MonoCardEffectKind.MoveBackSteps, 3, 0),
                Card(true, "ШАНС: АРЕСТ!", "Отправляйтесь прямо в Тюрьму! Не проходите поле «ВПЕРЁД».", MonoCardEffectKind.GoToJail, 0, 0),
                Card(true, "ШАНС: АМНИСТИЯ", "Бесплатное освобождение из Тюрьмы! Карта сохраняется у вас до использования.", MonoCardEffectKind.GetOutOfJailCard, 0, 0),
                Card(true, "ШАНС: КАПИТАЛЬНЫЙ РЕМОНТ", "Отремонтируйте свою недвижимость: за каждый дом и за каждый отель!", MonoCardEffectKind.StreetRepairs, 25, 100),
                Card(true, "ШАНС: ШТРАФ ЗА СКОРОСТЬ", "Оплатите дорожный штраф и пошлину председателя правления каждому игроку!", MonoCardEffectKind.PayEachPlayer, 50, 0)
            };
        }

        private static MonoDeckCardDef[] BuildChestCards()
        {
            return new MonoDeckCardDef[16]
            {
                Card(false, "КАЗНА: ВПЕРЁД!", "Идите на поле «ВПЕРЁД» и получите выплату за круг!", MonoCardEffectKind.MoveToTile, 0, 0),
                Card(false, "КАЗНА: ОШИБКА БАНКА", "Банковская ошибка в вашу пользу!", MonoCardEffectKind.GiveCash, 200, 0),
                Card(false, "КАЗНА: НАСЛЕДСТВО", "Вы получили богатое наследство!", MonoCardEffectKind.GiveCash, 100, 0),
                Card(false, "КАЗНА: ПРОДАЖА АКЦИЙ", "Доход от выгодной продажи акций!", MonoCardEffectKind.GiveCash, 50, 0),
                Card(false, "КАЗНА: ОТПУСКНОЙ ФОНД", "Выплата из отпускного фонда!", MonoCardEffectKind.GiveCash, 100, 0),
                Card(false, "КАЗНА: ВОЗВРАТ НАЛОГА", "Возмещение подоходного налога!", MonoCardEffectKind.GiveCash, 20, 0),
                Card(false, "КАЗНА: СТРАХОВАНИЕ ЖИЗНИ", "Наступил срок выплаты по страховому полису!", MonoCardEffectKind.GiveCash, 100, 0),
                Card(false, "КАЗНА: ГОНОРАР КОНСУЛЬТАНТА", "Получите гонорар за консультационные услуги!", MonoCardEffectKind.GiveCash, 25, 0),
                Card(false, "КАЗНА: ПРИЗ КРАСОТЫ", "Вы заняли второе место на конкурсе!", MonoCardEffectKind.GiveCash, 10, 0),
                Card(false, "КАЗНА: ДЕНЬ РОЖДЕНИЯ!", "У вас День рождения — каждый участник дарит вам фишки!", MonoCardEffectKind.CollectFromEach, 10, 0),
                Card(false, "КАЗНА: УСЛУГИ ВРАЧА", "Оплатите счёт за лечение.", MonoCardEffectKind.PayBank, 50, 0),
                Card(false, "КАЗНА: БОЛЬНИЧНЫЙ СЧЁТ", "Оплатите расходы госпиталя.", MonoCardEffectKind.PayBank, 100, 0),
                Card(false, "КАЗНА: ОБУЧЕНИЕ", "Оплатите взнос за обучение.", MonoCardEffectKind.PayBank, 50, 0),
                Card(false, "КАЗНА: БЛАГОУСТРОЙСТВО УЛИЦ", "Городской сбор за ремонт ваших домов и отелей!", MonoCardEffectKind.StreetRepairs, 40, 115),
                Card(false, "КАЗНА: В ТЮРЬМУ!", "Отправляйтесь прямо в Тюрьму без прохождения «ВПЕРЁД».", MonoCardEffectKind.GoToJail, 0, 0),
                Card(false, "КАЗНА: АМНИСТИЯ", "Бесплатное освобождение из Тюрьмы! Сохраняется до использования.", MonoCardEffectKind.GetOutOfJailCard, 0, 0)
            };
        }

        private static MonoDeckCardDef Card(bool chance, string title, string txt, MonoCardEffectKind eff, int a, int b)
        {
            return new MonoDeckCardDef
            {
                IsChance = chance,
                TitleRu = title,
                TextRu = txt,
                Effect = eff,
                ParamA = a,
                ParamB = b
            };
        }
    }
}
