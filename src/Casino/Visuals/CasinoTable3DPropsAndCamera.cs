using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace DvergrCasino
{
    /// <summary>
    /// Renders live 3D dealt cards (with sequential one-by-one shoe dealing & hole-card flip animation!),
    /// 3D chip stacks, 3D European Roulette wheel & ivory ball (stationary at rest, zero z-fighting),
    /// 3D tumbling 6-face ivory die, and 3D spinning Eitr Slot Machine drums/lever/cogwheels.
    /// </summary>
    public class CasinoTableLiveVisuals : MonoBehaviour
    {
        private CasinoMultiplayerTable m_table;
        private Transform m_dynamicRoot;
        private Light m_tableGlowLight;
        private float m_tableGlowBaseIntensity = 0.75f;

        // Roulette 3D wheel references & spin state
        private Transform m_wheelRotorPivot;
        private Transform m_wheelBall;
        private int m_lastRoulSpinId = -1;
        private float m_roulSpinElapsed = 99f;
        private float m_roulStartRotorYaw;
        private float m_roulEndRotorYaw;
        private float m_roulCurrentYaw;
        private int m_roulTargetNumber = 0;

        // Monopoly 3D dual-dice, 6 tokens, houses/hotels & tile hover highlight
        private Transform m_liveDie;
        private Transform m_liveDie2;
        private Vector3 m_dieBaseLocalPos;
        private Vector3 m_die2BaseLocalPos;
        private int m_lastDiceSpinId = -1;
        private float m_diceRollElapsed = 99f;
        private int m_diceTargetFace = 6;
        private int m_dice2TargetFace = 6;
        private Quaternion m_diceTargetRot = Quaternion.identity;
        private Quaternion m_dice2TargetRot = Quaternion.identity;

        private readonly GameObject[] m_monoTokens3D = new GameObject[CasinoMonopolyEngine.TotalActors];
        private readonly int[] m_monoTokenLastTile = new int[CasinoMonopolyEngine.TotalActors] { -1, -1, -1, -1, -1, -1 };
        private readonly bool[] m_monoTokenLastInJail = new bool[CasinoMonopolyEngine.TotalActors];
        private readonly Vector3[] m_monoTokenHopFrom = new Vector3[CasinoMonopolyEngine.TotalActors];
        private readonly Vector3[] m_monoTokenHopTo = new Vector3[CasinoMonopolyEngine.TotalActors];
        private readonly float[] m_monoTokenHopT = new float[CasinoMonopolyEngine.TotalActors] { 1f, 1f, 1f, 1f, 1f, 1f };
        private readonly GameObject[] m_monoOwnerPips3D = new GameObject[40];
        private readonly Material[] m_monoOwnerPipMats = new Material[CasinoMonopolyEngine.TotalActors];
        private readonly Material[] m_monoOwnerPipMortMats = new Material[CasinoMonopolyEngine.TotalActors];
        private bool m_monoPropsInitialized;
        private readonly List<GameObject> m_monoHousePool = new List<GameObject>();
        private readonly List<GameObject> m_monoHotelPool = new List<GameObject>();
        private string m_lastMonoBuildingsSig = "";
        private GameObject m_monoSelectedQuad3D;
        private Material m_monoSelectedMat3D;
        private GameObject m_monoPricesCanvas3D;
        private readonly TMP_Text[] m_monoPriceLabels3D = new TMP_Text[40];
        private readonly UnityEngine.UI.Text[] m_monoPriceUiLabels3D = new UnityEngine.UI.Text[40];
        private int m_lastMonoBoardScaledBuyIn = -1;
        private static Mesh s_monoHouseMesh;
        private static Mesh s_monoHotelMesh;
        private static Mesh s_monoOwnerPipMesh;
        private static Mesh s_monoTileFrameMesh;
        private static Material s_monoGreenHouseMat;
        private static Material s_monoRedHotelMat;

        // Slot Machine 3D reels, lever & gears
        private readonly Transform[] m_slotReels = new Transform[3];
        private readonly Transform[] m_slotGears = new Transform[3];
        private Transform m_slotLeverPivot;
        private bool m_slotAnimActive;
        private float m_slotAnimElapsed;
        private readonly int[] m_slotTargets = new int[3] { 5, 5, 5 };
        private readonly float[] m_slotCurAngles = new float[3] { 300f, 300f, 300f };

        // Pooled 3D Cards with sequential deal & flip animations
        private class CardProp3D
        {
            public string SlotKey = "";
            public GameObject Go;
            public MeshRenderer Renderer;
            public int DisplayedCardId = -999;
            public int TargetCardId = -999;
            public Vector3 TargetPos;
            public Quaternion TargetRot;
            public float DelayTimer;
            public bool DealSfxPlayed;
            public float SpawnAnimT = 1f;
            public float FlipAnimT = 1f;
            public bool FlipMidSwapped = true;
        }

        private readonly Dictionary<string, CardProp3D> m_activeCardsByKey = new Dictionary<string, CardProp3D>(StringComparer.Ordinal);
        private readonly List<CardProp3D> m_cardPool = new List<CardProp3D>();
        private readonly List<GameObject> m_chipPool = new List<GameObject>();
        private readonly Dictionary<int, Material> m_cardMatCache = new Dictionary<int, Material>();
        private readonly Dictionary<int, Material> m_foldedCardMatCache = new Dictionary<int, Material>();
        private readonly Dictionary<int, Material> m_chipMatCache = new Dictionary<int, Material>();
        private readonly Dictionary<int, Material> m_foldedChipMatCache = new Dictionary<int, Material>();
        private static Mesh s_sharedCardMesh;
        private static Mesh s_sharedChipDiscMesh;
        private static Mesh s_bjMainHighlightRingMesh;
        private static Mesh s_bjMainHighlightDiscMesh;
        private static Mesh s_bjSideHighlightRingMesh;
        private static Mesh s_bjSideHighlightDiscMesh;
        private static Mesh s_pkHighlightRingMesh;
        private static Mesh s_pkHighlightDiscMesh;

        private class FeltCircleHighlight3D
        {
            public GameObject RingGo;
            public Material RingMat;
            public GameObject DiscGo;
            public Material DiscMat;
        }

        // Flat 1D array [seatIdx * 3 + circleKind (0=Main/Poker, 1=LeftPair, 2=Right21+3)]
        // IMPORTANT: Must remain a 1D array (never 2D [,]) so Jotunn's reflection never throws InvalidCastException!
        private readonly FeltCircleHighlight3D[] m_feltCircles3D = new FeltCircleHighlight3D[CasinoMultiplayerTable.MaxSeats * 3];
        private bool m_feltCirclesBuilt;
        private CasinoGameKind m_feltCirclesBuiltForKind = (CasinoGameKind)(-1);

        private string m_lastChipsSignature = "";
        private string m_lastCardsSignature = "";

        private void Awake()
        {
            m_table = GetComponent<CasinoMultiplayerTable>();
            EnsureReferencesCached();
        }

        private void EnsureReferencesCached()
        {
            if (m_dynamicRoot == null)
            {
                Transform existing = transform.Find("LiveGameplayProps3D");
                if (existing != null)
                {
                    m_dynamicRoot = existing;
                }
                else
                {
                    m_dynamicRoot = new GameObject("LiveGameplayProps3D").transform;
                    m_dynamicRoot.SetParent(transform, false);
                }
            }

            Transform wheelAsm = transform.Find("RouletteWheelAssembly");
            if (wheelAsm != null)
            {
                if (m_wheelRotorPivot == null) m_wheelRotorPivot = wheelAsm.Find("WheelRotorPivot");
                if (m_wheelBall == null) m_wheelBall = wheelAsm.Find("WheelBall");
            }

            if (m_liveDie == null)
            {
                m_liveDie = transform.Find("Live3DDie");
                if (m_liveDie != null) m_dieBaseLocalPos = m_liveDie.localPosition;
            }
            if (m_liveDie2 == null)
            {
                m_liveDie2 = transform.Find("Live3DDie2");
                if (m_liveDie2 != null) m_die2BaseLocalPos = m_liveDie2.localPosition;
            }

            for (int i = 0; i < 3; i++)
            {
                if (m_slotReels[i] == null) m_slotReels[i] = transform.Find("LiveSlotReel_" + i);
                if (m_slotGears[i] == null) m_slotGears[i] = transform.Find("LiveSlotGear_" + i);
            }
            if (m_slotLeverPivot == null) m_slotLeverPivot = transform.Find("LiveSlotLeverPivot");
            if (m_tableGlowLight == null)
            {
                Transform tg = transform.Find("TableGlow");
                if (tg != null)
                {
                    m_tableGlowLight = tg.GetComponent<Light>();
                    if (m_tableGlowLight != null) m_tableGlowBaseIntensity = m_tableGlowLight.intensity;
                }
            }
        }

        public void TriggerSlotSpin3D(int sym0, int sym1, int sym2)
        {
            EnsureReferencesCached();
            m_slotTargets[0] = Mathf.Clamp(sym0, 0, 5);
            m_slotTargets[1] = Mathf.Clamp(sym1, 0, 5);
            m_slotTargets[2] = Mathf.Clamp(sym2, 0, 5);
            m_slotAnimActive = true;
            m_slotAnimElapsed = 0f;
        }

        private void Update()
        {
            if (m_table == null) m_table = GetComponent<CasinoMultiplayerTable>();
            if (m_table == null) return;

            Player local = Player.m_localPlayer;
            if (local != null && (local.transform.position - transform.position).sqrMagnitude > 30f * 30f)
            {
                return;
            }

            EnsureReferencesCached();
            float dt = Time.deltaTime;

            switch (m_table.GameKind)
            {
                case CasinoGameKind.Roulette:
                    UpdateRoulette3D(dt);
                    break;
                case CasinoGameKind.Dice:
                    UpdateDice3D(dt);
                    break;
                case CasinoGameKind.Blackjack:
                case CasinoGameKind.Poker:
                    UpdateCardTable3D(dt);
                    break;
                case CasinoGameKind.Slots:
                    UpdateSlotMachine3D(dt);
                    break;
            }
        }

        // ====================================================================
        // 1) LIVE 3D EUROPEAN ROULETTE WHEEL (STOPS CLEANLY AT REST!)
        // ====================================================================
        private void UpdateRoulette3D(float dt)
        {
            const float SpinDuration = CasinoMultiplayerTable.RouletteSpinDuration;

            if (m_lastRoulSpinId < 0)
            {
                m_lastRoulSpinId = m_table.SpinSequenceId;
                if (m_table.LastOutcomeNumber >= 0) m_roulTargetNumber = m_table.LastOutcomeNumber;
                m_roulSpinElapsed = SpinDuration + 1f;
            }
            else if (m_table.SpinSequenceId != m_lastRoulSpinId)
            {
                m_lastRoulSpinId = m_table.SpinSequenceId;
                m_roulTargetNumber = Mathf.Clamp(m_table.LastOutcomeNumber, 0, 36);
                m_roulSpinElapsed = 0f;
                m_roulStartRotorYaw = m_roulCurrentYaw;
                m_roulEndRotorYaw = m_roulStartRotorYaw + 1980f + UnityEngine.Random.Range(90f, 270f);
            }

            float pocketLocalDeg = CasinoCardEngine.GetEuropeanWheelSectorIndex(m_roulTargetNumber) * (360f / 37f);

            if (m_roulSpinElapsed < SpinDuration)
            {
                m_roulSpinElapsed = Mathf.Min(SpinDuration, m_roulSpinElapsed + dt);
                float t = Mathf.Clamp01(m_roulSpinElapsed / SpinDuration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3.2f);

                m_roulCurrentYaw = Mathf.Lerp(m_roulStartRotorYaw, m_roulEndRotorYaw, easeOut);
                if (m_wheelRotorPivot != null)
                {
                    m_wheelRotorPivot.localRotation = Quaternion.Euler(0f, m_roulCurrentYaw, 0f);
                }

                if (m_wheelBall != null)
                {
                    float finalPocketWorldDeg = m_roulEndRotorYaw + pocketLocalDeg;
                    float startBallDeg = finalPocketWorldDeg - 3240f; // Realistic 8.5s counter-rotating ivory ball!
                    float ballEase = 1f - Mathf.Pow(1f - t, 3.45f);
                    float curBallDeg = (t < 0.88f)
                        ? Mathf.Lerp(startBallDeg, m_roulCurrentYaw + pocketLocalDeg + 14f, ballEase / 0.985f)
                        : Mathf.Lerp(m_roulCurrentYaw + pocketLocalDeg + 14f, m_roulCurrentYaw + pocketLocalDeg, (t - 0.88f) / 0.12f);

                    float radius = (t < 0.68f)
                        ? Mathf.Lerp(0.386f, 0.338f, t / 0.68f)
                        : Mathf.Lerp(0.338f, 0.246f, (t - 0.68f) / 0.32f);

                    float hop = (t > 0.66f && t < 0.93f)
                        ? Mathf.Abs(Mathf.Sin((t - 0.66f) * 44f)) * 0.022f * (1f - t)
                        : 0f;

                    float rad = curBallDeg * Mathf.Deg2Rad;
                    m_wheelBall.localPosition = new Vector3(Mathf.Sin(rad) * radius, 0.058f + hop, Mathf.Cos(rad) * radius);
                }
            }
            else
            {
                // Completely still at rest until next spin!
                m_roulCurrentYaw = Mathf.Repeat(m_roulCurrentYaw, 360f);
                if (m_wheelRotorPivot != null)
                {
                    m_wheelRotorPivot.localRotation = Quaternion.Euler(0f, m_roulCurrentYaw, 0f);
                }
                if (m_wheelBall != null)
                {
                    float rad = (m_roulCurrentYaw + pocketLocalDeg) * Mathf.Deg2Rad;
                    m_wheelBall.localPosition = new Vector3(Mathf.Sin(rad) * 0.246f, 0.058f, Mathf.Cos(rad) * 0.246f);
                }
            }

            SyncRouletteOrDice3DChips(true);
        }

        // ====================================================================
        // 2) LIVE 3D HASBRO MONOPOLY: TWIN DICE, 6 TOKENS, HOUSES/HOTELS & TILE GLOW
        // ====================================================================
        private void UpdateDice3D(float dt)
        {
            CasinoMonopolyEngine mono = m_table.GetComponent<CasinoMonopolyEngine>();
            if (mono == null) return;

            EnsureMonopoly3DPropsBuilt();

            // Smoothly eliminate overhead point-light glare when inspecting the Monopoly board from Top-Down view!
            if (m_tableGlowLight != null)
            {
                bool killGlare = (CasinoGamesUI.ActiveTable == m_table) && CasinoSeatedCamera.IsTopDownBoardView;
                float targetInt = killGlare ? 0f : m_tableGlowBaseIntensity;
                m_tableGlowLight.intensity = Mathf.MoveTowards(m_tableGlowLight.intensity, targetInt, dt * 3.5f);
            }

            // 1) Twin 3D Tumbling Ivory Dice (always land 100% flat and straight on their top face!)
            if (m_lastDiceSpinId < 0)
            {
                m_lastDiceSpinId = mono.RollSeqId;
                m_diceTargetFace = Mathf.Clamp(mono.Die1, 1, 6);
                m_dice2TargetFace = Mathf.Clamp(mono.Die2, 1, 6);
                m_diceTargetRot = GetExactUpRotationForDieFace(m_diceTargetFace);
                m_dice2TargetRot = GetExactUpRotationForDieFace(m_dice2TargetFace);
            }
            else if (mono.RollSeqId != m_lastDiceSpinId)
            {
                m_lastDiceSpinId = mono.RollSeqId;
                m_diceTargetFace = Mathf.Clamp(mono.Die1, 1, 6);
                m_dice2TargetFace = Mathf.Clamp(mono.Die2, 1, 6);
                m_diceTargetRot = GetExactUpRotationForDieFace(m_diceTargetFace);
                m_dice2TargetRot = GetExactUpRotationForDieFace(m_dice2TargetFace);
                m_diceRollElapsed = 0f;
            }

            const float RollDur = 1.25f;
            if (m_diceRollElapsed < RollDur)
            {
                m_diceRollElapsed += dt;
                float t = Mathf.Clamp01(m_diceRollElapsed / RollDur);

                float bounceH = 0f;
                if (t < 0.56f)
                {
                    float u = t / 0.56f;
                    bounceH = 4f * u * (1f - u) * 0.22f;
                }
                else if (t < 0.86f)
                {
                    float u = (t - 0.56f) / 0.30f;
                    bounceH = 4f * u * (1f - u) * 0.07f;
                }

                if (m_liveDie != null)
                {
                    float wx = Mathf.Sin(t * 14f) * 0.06f * (1f - t);
                    float wz = Mathf.Cos(t * 11f) * 0.05f * (1f - t);
                    m_liveDie.localPosition = m_dieBaseLocalPos + new Vector3(wx, bounceH, wz);
                    Quaternion tumble1 = Quaternion.Euler(t * 1080f, t * 720f, t * 900f);
                    m_liveDie.localRotation = (t < 0.68f) ? tumble1 : Quaternion.Slerp(tumble1, m_diceTargetRot, (t - 0.68f) / 0.32f);
                }
                if (m_liveDie2 != null)
                {
                    float wx2 = -Mathf.Cos(t * 13f) * 0.06f * (1f - t);
                    float wz2 = Mathf.Sin(t * 15f) * 0.05f * (1f - t);
                    m_liveDie2.localPosition = m_die2BaseLocalPos + new Vector3(wx2, bounceH * 0.92f, wz2);
                    Quaternion tumble2 = Quaternion.Euler(-t * 960f, t * 840f, -t * 1020f);
                    m_liveDie2.localRotation = (t < 0.68f) ? tumble2 : Quaternion.Slerp(tumble2, m_dice2TargetRot, (t - 0.68f) / 0.32f);
                }
            }
            else
            {
                if (m_liveDie != null) { m_liveDie.localPosition = m_dieBaseLocalPos; m_liveDie.localRotation = m_diceTargetRot; }
                if (m_liveDie2 != null) { m_liveDie2.localPosition = m_die2BaseLocalPos; m_liveDie2.localRotation = m_dice2TargetRot; }
            }

            // 2) 6 Parabolic Tile-by-Tile Hopping 3D Monopoly Player / Dealer / Bot Pawns around the 40 squares!
            float boardSurfY = Casino3DFurnitureBuilder.TableTopY + 0.0054f;
            for (int a = 0; a < CasinoMonopolyEngine.TotalActors; a++)
            {
                GameObject tok = m_monoTokens3D[a];
                if (tok == null) continue;

                MonoActorState act = mono.Actors[a];
                bool showTok = (mono.Stage == MonoMatchStage.Lobby)
                    ? (act.IsBot ? mono.IsBotSlotEnabledInLobby(a) : (act.PlayerId != 0L))
                    : (act.InMatch && !act.Bankrupt && !act.LeftMatch);

                if (tok.activeSelf != showTok)
                {
                    tok.SetActive(showTok);
                    if (!showTok) m_monoTokenLastTile[a] = -1;
                }
                if (!showTok) continue;

                int tileIdx = (mono.Stage == MonoMatchStage.Lobby) ? 0 : Mathf.Clamp(act.Tile, 0, 39);
                bool inJailNow = (mono.Stage != MonoMatchStage.Lobby) && act.InJail;
                Vector3 targetPos = CasinoMonopolyData.GetActorTokenLocalPos3D(tileIdx, a, inJailNow, boardSurfY);

                if (m_monoTokenLastTile[a] < 0)
                {
                    m_monoTokenLastTile[a] = tileIdx;
                    m_monoTokenLastInJail[a] = inJailNow;
                    m_monoTokenHopFrom[a] = targetPos;
                    m_monoTokenHopTo[a] = targetPos;
                    m_monoTokenHopT[a] = 1f;
                    tok.transform.localPosition = targetPos;
                }
                else if (m_monoTokenLastTile[a] != tileIdx || m_monoTokenLastInJail[a] != inJailNow)
                {
                    m_monoTokenLastTile[a] = tileIdx;
                    m_monoTokenLastInJail[a] = inJailNow;
                    m_monoTokenHopFrom[a] = tok.transform.localPosition;
                    m_monoTokenHopFrom[a].y = boardSurfY;
                    m_monoTokenHopTo[a] = targetPos;
                    m_monoTokenHopT[a] = 0f;

                    if (mono.Stage == MonoMatchStage.Playing)
                    {
                        CasinoMusicAndSfx.PlayWheelOrReelTick(1.18f);
                    }
                }

                if (m_monoTokenHopT[a] < 1f)
                {
                    // Crisp ~0.27s parabolic leap onto each square!
                    m_monoTokenHopT[a] = Mathf.Min(1f, m_monoTokenHopT[a] + dt / 0.27f);
                    float tHop = m_monoTokenHopT[a];
                    float smooth = tHop * tHop * (3f - 2f * tHop);
                    Vector3 pos = Vector3.Lerp(m_monoTokenHopFrom[a], m_monoTokenHopTo[a], smooth);
                    pos.y = boardSurfY + Mathf.Sin(tHop * Mathf.PI) * 0.048f;
                    tok.transform.localPosition = pos;
                }
                else
                {
                    tok.transform.localPosition = targetPos;
                }
            }

            // 3) 3D Pitched-Roof Green Houses (1..4), Grand Red Hotels & Owner Color Seals along owned tiles
            System.Text.StringBuilder bSig = new System.Text.StringBuilder(128);
            for (int t = 0; t < 40; t++)
            {
                if (mono.Board[t].Owner >= 0)
                {
                    bSig.Append(t).Append(':').Append(mono.Board[t].Owner)
                        .Append('.').Append(mono.Board[t].Houses)
                        .Append('.').Append(mono.Board[t].Mortgaged ? 1 : 0).Append(';');
                }
            }
            string curBSig = bSig.ToString();
            if (curBSig != m_lastMonoBuildingsSig)
            {
                m_lastMonoBuildingsSig = curBSig;
                RebuildMonopoly3DBuildings(mono, boardSurfY);
            }

            // 3b) Live dynamic scaled prices printed cleanly onto the masked 3D Monopoly board
            int dispBuyIn = CasinoMonopolyUI.GetEffectiveDisplayBuyIn(mono);
            if (dispBuyIn != m_lastMonoBoardScaledBuyIn)
            {
                m_lastMonoBoardScaledBuyIn = dispBuyIn;
                RefreshMonopoly3DPriceLabels(dispBuyIn);
            }

            // 4) Zero-Flicker Single-Mesh 3D Golden Tile Frame cleanly elevated at TableTopY + 0.0076f (zero Z-fighting!)
            if (m_monoSelectedQuad3D != null)
            {
                bool isMyTable = (CasinoGamesUI.ActiveTable == m_table);
                int hlTile = isMyTable
                    ? (CasinoMonopolyUI.Hovered3DTileIndex >= 0 ? CasinoMonopolyUI.Hovered3DTileIndex : CasinoMonopolyUI.SelectedTileIndex)
                    : -1;

                if (hlTile >= 0 && hlTile < 40)
                {
                    Rect uv = CasinoMonopolyData.GetTileNormalizedUVRect(hlTile);
                    float span = CasinoMonopolyData.BoardHalfExtent3D * 2f;
                    Vector3 cPos = CasinoMonopolyData.GetTileLocalCenter3D(hlTile, Casino3DFurnitureBuilder.TableTopY + 0.0076f);
                    m_monoSelectedQuad3D.SetActive(true);
                    m_monoSelectedQuad3D.transform.localPosition = cPos;
                    m_monoSelectedQuad3D.transform.localScale = new Vector3(uv.width * span * 0.96f, 1f, uv.height * span * 0.96f);

                    bool isHov = (CasinoMonopolyUI.Hovered3DTileIndex == hlTile);
                    float gentleBreath = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 2.0f);
                    ApplyFeltMatGlow(m_monoSelectedMat3D,
                        isHov ? new Color(1.0f, 0.94f, 0.48f, 1f) : new Color(0.96f, 0.80f, 0.28f, 1f),
                        new Color(0.92f, 0.72f, 0.18f, 1f) * (isHov ? 0.78f : 0.42f * gentleBreath));
                }
                else if (m_monoSelectedQuad3D.activeSelf)
                {
                    m_monoSelectedQuad3D.SetActive(false);
                }
            }
        }

        private void EnsureMonopoly3DPropsBuilt()
        {
            if (m_monoPropsInitialized || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            m_monoPropsInitialized = true;

            if (s_monoHouseMesh == null)
            {
                s_monoHouseMesh = Casino3DFurnitureBuilder.BuildPitchedRoofHouseMesh(0.015f, 0.009f, 0.017f, 0.014f);
                s_monoHotelMesh = Casino3DFurnitureBuilder.BuildPitchedRoofHouseMesh(0.025f, 0.014f, 0.026f, 0.018f);
                s_monoOwnerPipMesh = Casino3DFurnitureBuilder.BuildTexturedTopDiscMesh(0.0068f, 16);
                s_monoTileFrameMesh = Casino3DFurnitureBuilder.BuildHollowFlatFrameMesh(0.068f);
                s_monoGreenHouseMat = CasinoAssetAtlas.CreateValheimMaterial(
                    Texture2D.whiteTexture, 0.14f, 0.52f, new Color(0.14f, 0.78f, 0.30f, 1f), new Color(0.03f, 0.16f, 0.06f, 1f));
                s_monoRedHotelMat = CasinoAssetAtlas.CreateValheimMaterial(
                    Texture2D.whiteTexture, 0.18f, 0.56f, new Color(0.88f, 0.16f, 0.16f, 1f), new Color(0.22f, 0.04f, 0.04f, 1f));
            }

            Material brassMat = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_HammeredBrass.png", true), 0.82f, 0.72f, Color.white, Color.black);
            Mesh baseDisc = Casino3DFurnitureBuilder.BuildCylinderDiscMesh(0.0135f, 0.006f, 14);
            Mesh collarDisc = Casino3DFurnitureBuilder.BuildCylinderDiscMesh(0.0098f, 0.004f, 12);
            Mesh bodyStem = Casino3DFurnitureBuilder.BuildCylinderDiscMesh(0.0072f, 0.022f, 12);
            Mesh headSphere = Casino3DFurnitureBuilder.BuildUVSphereMesh(0.0105f, 12, 10);

            for (int a = 0; a < CasinoMonopolyEngine.TotalActors; a++)
            {
                Color c = CasinoMonopolyData.ActorTokenColors[a];
                Material tokMat = CasinoAssetAtlas.CreateValheimMaterial(Texture2D.whiteTexture, 0.45f, 0.75f, c, c * 0.24f);
                m_monoOwnerPipMats[a] = CasinoAssetAtlas.CreateValheimMaterial(Texture2D.whiteTexture, 0.30f, 0.60f, c, c * 0.38f);
                m_monoOwnerPipMortMats[a] = CasinoAssetAtlas.CreateValheimMaterial(
                    Texture2D.whiteTexture, 0.10f, 0.25f, new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 1f), Color.black);

                GameObject root = new GameObject("MonoToken3D_" + a);
                root.transform.SetParent(m_dynamicRoot, false);
                root.transform.localPosition = CasinoMonopolyData.GetActorTokenLocalPos3D(0, a, false, Casino3DFurnitureBuilder.TableTopY + 0.0054f);

                Casino3DFurnitureBuilder.CreateMeshChild("Pedestal", root.transform, new Vector3(0f, 0.003f, 0f), Quaternion.identity, baseDisc, brassMat);
                Casino3DFurnitureBuilder.CreateMeshChild("Collar", root.transform, new Vector3(0f, 0.007f, 0f), Quaternion.identity, collarDisc, tokMat);
                Casino3DFurnitureBuilder.CreateMeshChild("Stem", root.transform, new Vector3(0f, 0.017f, 0f), Quaternion.identity, bodyStem, tokMat);
                Casino3DFurnitureBuilder.CreateMeshChild("NeckRing", root.transform, new Vector3(0f, 0.026f, 0f), Quaternion.identity, collarDisc, brassMat);
                Casino3DFurnitureBuilder.CreateMeshChild("Crown", root.transform, new Vector3(0f, 0.034f, 0f), Quaternion.identity, headSphere, tokMat);

                root.SetActive(false);
                m_monoTokens3D[a] = root;
            }

            // Single-piece 8-vertex flat hollow highlight frame (zero overlapping corners, zero Z-fighting!)
            m_monoSelectedMat3D = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.30f, 0.58f, new Color(1f, 0.88f, 0.34f, 1f), new Color(0.6f, 0.45f, 0.1f, 1f));
            m_monoSelectedQuad3D = Casino3DFurnitureBuilder.CreateMeshChild(
                "MonoSelectedTileFrame3D", m_dynamicRoot, Vector3.zero, Quaternion.identity, s_monoTileFrameMesh, m_monoSelectedMat3D);
            m_monoSelectedQuad3D.SetActive(false);

            // Ensure static 3D board mesh uses the clean masked texture (for tables built prior to texture swap or cloned)
            Transform boardTop = transform.Find("MonopolyBoardTop40");
            if (boardTop != null)
            {
                MeshRenderer bmr = boardTop.GetComponent<MeshRenderer>();
                if (bmr != null && bmr.material != null)
                {
                    bmr.material.mainTexture = CasinoMonopolyData.GetCleanMaskedBoardTexture();
                }
            }

            BuildMonopoly3DPriceOverlayCanvas();
            m_lastMonoBoardScaledBuyIn = -1;
        }

        private void BuildMonopoly3DPriceOverlayCanvas()
        {
            if (m_monoPricesCanvas3D != null) return;
            float boardSpan = CasinoMonopolyData.BoardHalfExtent3D * 2f; // 1.08m
            const float CanvasPx = 1080f;

            m_monoPricesCanvas3D = new GameObject("MonopolyBoardPricesCanvas3D");
            m_monoPricesCanvas3D.transform.SetParent(m_dynamicRoot, false);
            m_monoPricesCanvas3D.transform.localPosition = new Vector3(0f, Casino3DFurnitureBuilder.TableTopY + 0.0049f, 0f);
            m_monoPricesCanvas3D.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            m_monoPricesCanvas3D.transform.localScale = Vector3.one * (boardSpan / CanvasPx);

            RectTransform canvasRt = m_monoPricesCanvas3D.AddComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(CanvasPx, CanvasPx);

            Canvas canvas = m_monoPricesCanvas3D.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 0;

            TMP_Text donorTmp = CasinoNoticeBoardInteractable.ResolveDonorSdfTmpText();
            Material sdfMat = CasinoNoticeBoardInteractable.GetOrCreateDepthTestedSdfMaterial(donorTmp);
            Font fallbackFont = CasinoUiBuilder.GetValheimFont();
            Color inkCol = new Color(0.08f, 0.11f, 0.09f, 1f);

            for (int t = 0; t < 40; t++)
            {
                Vector2 uvCenter, uvSize;
                float rotZ;
                if (!CasinoMonopolyData.TryGetTilePriceOverlayUV(t, out uvCenter, out rotZ, out uvSize)) continue;

                Vector2 posPx = new Vector2((uvCenter.x - 0.5f) * CanvasPx, (uvCenter.y - 0.5f) * CanvasPx);
                Vector2 sizePx = new Vector2(uvSize.x * CanvasPx, uvSize.y * CanvasPx);

                if (donorTmp != null && sdfMat != null)
                {
                    GameObject lblGo = Instantiate(donorTmp.gameObject, m_monoPricesCanvas3D.transform);
                    lblGo.name = "MonoPrice3D_" + t;
                    lblGo.SetActive(true);
                    MonoBehaviour[] mbs = lblGo.GetComponents<MonoBehaviour>();
                    for (int m = 0; m < mbs.Length; m++)
                    {
                        if (mbs[m] != null && !(mbs[m] is TMP_Text)) DestroyImmediate(mbs[m]);
                    }

                    RectTransform rt = lblGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = posPx;
                    rt.sizeDelta = sizePx;
                    rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                    rt.localScale = Vector3.one;

                    TMP_Text tmp = lblGo.GetComponent<TMP_Text>();
                    tmp.fontSharedMaterial = sdfMat;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = inkCol;
                    tmp.richText = false;
                    tmp.raycastTarget = false;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 6.0f;
                    tmp.fontSizeMax = (t == 0) ? 9.5f : 12.0f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.text = "";
                    m_monoPriceLabels3D[t] = tmp;
                }
                else
                {
                    GameObject lblGo = new GameObject("MonoPrice3D_" + t, typeof(RectTransform), typeof(UnityEngine.UI.Text));
                    lblGo.transform.SetParent(m_monoPricesCanvas3D.transform, false);
                    RectTransform rt = lblGo.GetComponent<RectTransform>();
                    rt.anchoredPosition = posPx;
                    rt.sizeDelta = sizePx * 2f;
                    rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                    rt.localScale = new Vector3(0.5f, 0.5f, 1f);

                    UnityEngine.UI.Text txt = lblGo.GetComponent<UnityEngine.UI.Text>();
                    txt.font = fallbackFont;
                    txt.fontSize = (t == 0) ? 16 : 20;
                    txt.fontStyle = FontStyle.Bold;
                    txt.alignment = TextAnchor.MiddleCenter;
                    txt.color = inkCol;
                    txt.supportRichText = false;
                    txt.raycastTarget = false;
                    txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    txt.verticalOverflow = VerticalWrapMode.Overflow;
                    txt.text = "";
                    m_monoPriceUiLabels3D[t] = txt;
                }
            }
        }

        private void RefreshMonopoly3DPriceLabels(int displayBuyIn)
        {
            for (int t = 0; t < 40; t++)
            {
                if (!CasinoMonopolyData.IsBoardPriceTile(t)) continue;
                int baseAmt = (t == 0) ? 200 : CasinoMonopolyData.Tiles[t].BasePrice;
                int scaled = CasinoMonopolyData.ScaleAmount(baseAmt, displayBuyIn);
                string label = (t == 0)
                    ? ("ПОЛУЧИТЕ " + CasinoMonopolyData.FormatBoardMoneyCompact(scaled))
                    : CasinoMonopolyData.FormatBoardMoneyCompact(scaled);
                if (m_monoPriceLabels3D[t] != null) m_monoPriceLabels3D[t].text = label;
                if (m_monoPriceUiLabels3D[t] != null) m_monoPriceUiLabels3D[t].text = label;
            }
        }

        private void RebuildMonopoly3DBuildings(CasinoMonopolyEngine mono, float boardSurfY)
        {
            int usedHouses = 0;
            int usedHotels = 0;

            for (int t = 0; t < 40; t++)
            {
                int owner = mono.Board[t].Owner;
                if (owner >= 0 && owner < CasinoMonopolyEngine.TotalActors)
                {
                    if (m_monoOwnerPips3D[t] == null)
                    {
                        Rect uv = CasinoMonopolyData.GetTileNormalizedUVRect(t);
                        float pu = uv.center.x, pv = uv.center.y;
                        if (t > 0 && t < 10) { pu = uv.xMax - 0.012f; pv = uv.yMin + 0.014f; }
                        else if (t > 10 && t < 20) { pu = uv.xMin + 0.014f; pv = uv.yMax - 0.012f; }
                        else if (t > 20 && t < 30) { pu = uv.xMin + 0.012f; pv = uv.yMax - 0.014f; }
                        else if (t > 30 && t < 40) { pu = uv.xMax - 0.014f; pv = uv.yMin + 0.012f; }
                        Vector3 pipPos = new Vector3(
                            Mathf.Lerp(-CasinoMonopolyData.BoardHalfExtent3D, CasinoMonopolyData.BoardHalfExtent3D, pu),
                            Casino3DFurnitureBuilder.TableTopY + 0.0064f,
                            Mathf.Lerp(-CasinoMonopolyData.BoardHalfExtent3D, CasinoMonopolyData.BoardHalfExtent3D, pv));
                        m_monoOwnerPips3D[t] = Casino3DFurnitureBuilder.CreateMeshChild(
                            "MonoOwnerPip_" + t, m_dynamicRoot, pipPos, Quaternion.identity, s_monoOwnerPipMesh, m_monoOwnerPipMats[owner]);
                    }
                    m_monoOwnerPips3D[t].SetActive(true);
                    MeshRenderer pmr = m_monoOwnerPips3D[t].GetComponent<MeshRenderer>();
                    if (pmr != null)
                    {
                        pmr.sharedMaterial = mono.Board[t].Mortgaged ? m_monoOwnerPipMortMats[owner] : m_monoOwnerPipMats[owner];
                    }
                }
                else if (m_monoOwnerPips3D[t] != null && m_monoOwnerPips3D[t].activeSelf)
                {
                    m_monoOwnerPips3D[t].SetActive(false);
                }

                int h = mono.Board[t].Houses;
                if (h <= 0 || owner < 0) continue;

                if (h == 5)
                {
                    Vector3 pos;
                    Quaternion rot;
                    CasinoMonopolyData.GetStreetBuildingStrip3D(t, 0, 1, boardSurfY, out pos, out rot);
                    GameObject hGo = AcquirePooledBuilding(m_monoHotelPool, ref usedHotels, "MonoHotel3D_", s_monoHotelMesh, s_monoRedHotelMat);
                    hGo.transform.localPosition = pos;
                    hGo.transform.localRotation = rot;
                }
                else
                {
                    int cnt = Mathf.Clamp(h, 1, 4);
                    for (int k = 0; k < cnt; k++)
                    {
                        Vector3 pos;
                        Quaternion rot;
                        CasinoMonopolyData.GetStreetBuildingStrip3D(t, k, cnt, boardSurfY, out pos, out rot);
                        GameObject hGo = AcquirePooledBuilding(m_monoHousePool, ref usedHouses, "MonoHouse3D_", s_monoHouseMesh, s_monoGreenHouseMat);
                        hGo.transform.localPosition = pos;
                        hGo.transform.localRotation = rot;
                    }
                }
            }

            for (int i = usedHouses; i < m_monoHousePool.Count; i++) if (m_monoHousePool[i] != null) m_monoHousePool[i].SetActive(false);
            for (int i = usedHotels; i < m_monoHotelPool.Count; i++) if (m_monoHotelPool[i] != null) m_monoHotelPool[i].SetActive(false);
        }

        private GameObject AcquirePooledBuilding(List<GameObject> pool, ref int used, string prefix, Mesh mesh, Material mat)
        {
            GameObject go;
            if (used >= pool.Count)
            {
                go = Casino3DFurnitureBuilder.CreateMeshChild(prefix + used, m_dynamicRoot, Vector3.zero, Quaternion.identity, mesh, mat);
                pool.Add(go);
            }
            else
            {
                go = pool[used];
                go.SetActive(true);
            }
            used++;
            return go;
        }

        private static Quaternion GetExactUpRotationForDieFace(int face1To6)
        {
            // Explicit axis-aligned Euler angles so every rolled face (1..6) lands 100% flat on the board and square to the edges!
            // Build3DDieCubeMesh faces: +Y=1, -Y=6, -Z=2, +Z=5, +X=3, -X=4
            switch (Mathf.Clamp(face1To6, 1, 6))
            {
                case 1: return Quaternion.identity;
                case 6: return Quaternion.Euler(180f, 0f, 0f);
                case 2: return Quaternion.Euler(90f, 0f, 0f);
                case 5: return Quaternion.Euler(-90f, 0f, 0f);
                case 3: return Quaternion.Euler(0f, 0f, 90f);
                default: return Quaternion.Euler(0f, 0f, -90f);
            }
        }

        // ====================================================================
        // 3) SEQUENTIAL ONE-BY-ONE 3D CARD DEALING, FLIP & CHIP STACKS
        // ====================================================================
        private void UpdateCardTable3D(float dt)
        {
            bool isPoker = (m_table.GameKind == CasinoGameKind.Poker);
            TablePhase phase = m_table.Phase;
            long localId = Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;

            System.Text.StringBuilder sig = new System.Text.StringBuilder(128);
            sig.Append((int)phase).Append('|').Append(m_table.DealerRevealHole ? '1' : '0').Append('|').Append(m_table.SharedPot).Append('|');
            for (int i = 0; i < m_table.DealerCards.Count; i++) sig.Append(m_table.DealerCards[i]).Append(',');
            sig.Append('|');
            for (int i = 0; i < m_table.CommunityCards.Count; i++) sig.Append(m_table.CommunityCards[i]).Append(',');
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot st = m_table.Seats[s];
                sig.Append('|').Append(st.PlayerId).Append(':').Append(st.TotalBet)
                   .Append(':').Append(st.Folded ? '1' : '0')
                   .Append(':').Append(st.HasSplit ? '1' : '0')
                   .Append(':').Append(st.SplitBet)
                   .Append(':').Append(st.BjPairBet).Append('.').Append(st.BjPairSettled ? '1' : '0').Append('.').Append(st.BjPairWinReturn)
                   .Append(':').Append(st.Bj21Plus3Bet).Append('.').Append(st.Bj21Plus3Settled ? '1' : '0').Append('.').Append(st.Bj21Plus3WinReturn)
                   .Append(':').Append(st.InsuranceBet)
                   .Append(':');
                for (int c = 0; c < st.Cards.Count; c++) sig.Append(st.Cards[c]).Append(',');
                if (st.HasSplit)
                {
                    sig.Append('/');
                    for (int c = 0; c < st.SplitCards.Count; c++) sig.Append(st.SplitCards[c]).Append(',');
                }
            }

            string curSig = sig.ToString();
            if (curSig != m_lastCardsSignature)
            {
                m_lastCardsSignature = curSig;
                RebuildCardAndChipTargetsOnCardTable(isPoker, phase, localId);
            }

            Vector3 shoeOrigin = isPoker
                ? new Vector3(0.58f, Casino3DFurnitureBuilder.TableTopY + 0.045f, 0.42f)
                : new Vector3(0.68f, Casino3DFurnitureBuilder.TableTopY + 0.045f, 0.28f);

            for (int i = 0; i < m_cardPool.Count; i++)
            {
                CardProp3D cp = m_cardPool[i];
                if (cp.Go == null || string.IsNullOrEmpty(cp.SlotKey)) continue;

                // Staggered sequential deal delay
                if (cp.DelayTimer > 0f)
                {
                    cp.DelayTimer -= dt;
                    if (cp.DelayTimer > 0f)
                    {
                        if (cp.Go.activeSelf) cp.Go.SetActive(false);
                        continue;
                    }
                }

                if (!cp.Go.activeSelf) cp.Go.SetActive(true);
                if (!cp.DealSfxPlayed)
                {
                    cp.DealSfxPlayed = true;
                    CasinoMusicAndSfx.PlayCardDeal();
                }

                // 1) Slide-from-shoe animation
                if (cp.SpawnAnimT < 1f)
                {
                    float dealSpeed = isPoker ? 2.8f : 2.25f;
                    cp.SpawnAnimT = Mathf.Min(1f, cp.SpawnAnimT + dt * dealSpeed);
                    float e = 1f - Mathf.Pow(1f - cp.SpawnAnimT, 3f);
                    Vector3 pos = Vector3.Lerp(shoeOrigin, cp.TargetPos, e);
                    pos.y += Mathf.Sin(e * Mathf.PI) * 0.06f;
                    cp.Go.transform.localPosition = pos;
                    cp.Go.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, -26f, 0f), cp.TargetRot, e);
                }
                else
                {
                    // 2) Hole-card reveal flip animation (face-down -> face-up)
                    if (cp.FlipAnimT < 1f)
                    {
                        cp.FlipAnimT = Mathf.Min(1f, cp.FlipAnimT + dt * 2.4f);
                        if (cp.FlipAnimT >= 0.5f && !cp.FlipMidSwapped)
                        {
                            cp.FlipMidSwapped = true;
                            cp.DisplayedCardId = cp.TargetCardId;
                            cp.Renderer.sharedMaterial = GetOrCreateCardMaterial(cp.DisplayedCardId);
                            CasinoMusicAndSfx.PlayCardDeal();
                        }

                        float lift = Mathf.Sin(cp.FlipAnimT * Mathf.PI) * 0.045f;
                        float roll = (cp.FlipAnimT < 0.5f)
                            ? Mathf.Lerp(0f, 90f, cp.FlipAnimT * 2f)
                            : Mathf.Lerp(-90f, 0f, (cp.FlipAnimT - 0.5f) * 2f);

                        cp.Go.transform.localPosition = cp.TargetPos + Vector3.up * lift;
                        cp.Go.transform.localRotation = cp.TargetRot * Quaternion.Euler(0f, 0f, roll);
                    }
                    else
                    {
                        cp.Go.transform.localPosition = cp.TargetPos;
                        cp.Go.transform.localRotation = cp.TargetRot;
                    }
                }
            }

            UpdateFeltCircleHighlights3D(isPoker, phase, localId);
        }

        private void EnsureFeltCircleHighlights3DBuilt(bool isPoker)
        {
            if (m_feltCirclesBuilt && m_feltCirclesBuiltForKind == m_table.GameKind) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            // Clean up previous highlight meshes if table kind changed
            for (int idx = 0; idx < m_feltCircles3D.Length; idx++)
            {
                FeltCircleHighlight3D old = m_feltCircles3D[idx];
                if (old != null)
                {
                    if (old.RingGo != null) Destroy(old.RingGo);
                    if (old.DiscGo != null) Destroy(old.DiscGo);
                    m_feltCircles3D[idx] = null;
                }
            }

            if (s_bjMainHighlightRingMesh == null)
            {
                s_bjMainHighlightRingMesh = Casino3DFurnitureBuilder.BuildTexturedAnnulusMesh(0.0980f, 0.1322f, 40);
                s_bjMainHighlightDiscMesh = Casino3DFurnitureBuilder.BuildTexturedTopDiscMesh(0.0980f, 36);
                s_bjSideHighlightRingMesh = Casino3DFurnitureBuilder.BuildTexturedAnnulusMesh(
                    Casino3DFurnitureBuilder.BjSideCircleRadius - 0.008f, Casino3DFurnitureBuilder.BjSideCircleRadius + 0.002f, 28);
                s_bjSideHighlightDiscMesh = Casino3DFurnitureBuilder.BuildTexturedTopDiscMesh(
                    Casino3DFurnitureBuilder.BjSideCircleRadius - 0.008f, 24);
                s_pkHighlightRingMesh = Casino3DFurnitureBuilder.BuildTexturedAnnulusMesh(0.0710f, 0.0895f, 36);
                s_pkHighlightDiscMesh = Casino3DFurnitureBuilder.BuildTexturedTopDiscMesh(0.0710f, 32);
            }

            // Match the exact UV aspect ratio of the 16:9 felt textures mapped onto the 3D table slabs:
            // Poker: (1.40 / 2.40) / (576 / 1024) = 1.03704f; Blackjack: (1.34 / 2.36) / (432 / 768) = 1.00942f
            Vector3 pkUvAspectScale = new Vector3(1.0f, 1.0f, 1.03704f);
            Vector3 bjMainUvAspectScale = new Vector3(1.0f, 1.0f, 1.00942f);

            int circleCount = isPoker ? 1 : 3;
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                Vector3 c0, c1 = Vector3.zero, c2 = Vector3.zero;
                if (isPoker)
                {
                    c0 = Casino3DFurnitureBuilder.GetPokerSeatCircleLocalPosition(s);
                }
                else
                {
                    Quaternion rot;
                    Casino3DFurnitureBuilder.GetBlackjackSeatCircleLocalPositions(s, out c0, out c1, out c2, out rot);
                }

                for (int k = 0; k < circleCount; k++)
                {
                    Vector3 pos = (k == 0) ? c0 : ((k == 1) ? c1 : c2);
                    Mesh ringMesh = isPoker ? s_pkHighlightRingMesh : ((k == 0) ? s_bjMainHighlightRingMesh : s_bjSideHighlightRingMesh);
                    Mesh discMesh = isPoker ? s_pkHighlightDiscMesh : ((k == 0) ? s_bjMainHighlightDiscMesh : s_bjSideHighlightDiscMesh);

                    Material ringMat = CasinoAssetAtlas.CreateValheimMaterial(
                        Texture2D.whiteTexture, 0.0f, 0.08f, new Color(0.76f, 0.62f, 0.26f, 1f), new Color(0.16f, 0.12f, 0.03f, 1f));
                    Material discMat = CasinoAssetAtlas.CreateValheimMaterial(
                        Texture2D.whiteTexture, 0.0f, 0.06f, new Color(0.06f, 0.20f, 0.12f, 1f), new Color(0.02f, 0.05f, 0.03f, 1f));

                    float discY = (!isPoker && k == 0)
                        ? (Casino3DFurnitureBuilder.TableTopY + 0.0010f)
                        : (Casino3DFurnitureBuilder.TableTopY + 0.0016f);
                    float ringY = Casino3DFurnitureBuilder.TableTopY + 0.0021f;

                    GameObject discGo = Casino3DFurnitureBuilder.CreateMeshChild(
                        "FeltGlowDisc_" + s + "_" + k, m_dynamicRoot, new Vector3(pos.x, discY, pos.z), Quaternion.identity, discMesh, discMat);
                    GameObject ringGo = Casino3DFurnitureBuilder.CreateMeshChild(
                        "FeltGlowRing_" + s + "_" + k, m_dynamicRoot, new Vector3(pos.x, ringY, pos.z), Quaternion.identity, ringMesh, ringMat);

                    Vector3 uvScale = isPoker ? pkUvAspectScale : ((k == 0) ? bjMainUvAspectScale : Vector3.one);
                    discGo.transform.localScale = uvScale;
                    ringGo.transform.localScale = uvScale;

                    discGo.SetActive(false);
                    ringGo.SetActive(false);

                    m_feltCircles3D[s * 3 + k] = new FeltCircleHighlight3D
                    {
                        RingGo = ringGo,
                        RingMat = ringMat,
                        DiscGo = discGo,
                        DiscMat = discMat
                    };
                }
            }

            m_feltCirclesBuilt = true;
            m_feltCirclesBuiltForKind = m_table.GameKind;
        }

        private static void ApplyFeltMatGlow(Material mat, Color tint, Color emission)
        {
            if (mat == null) return;
            mat.color = tint;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
        }

        private void UpdateFeltCircleHighlights3D(bool isPoker, TablePhase phase, long localId)
        {
            EnsureFeltCircleHighlights3DBuilt(isPoker);
            if (!m_feltCirclesBuilt) return;

            bool isMyActiveTable = (CasinoGamesUI.ActiveTable == m_table);
            int mySeatIdx = (localId != 0L) ? m_table.FindSeatForPlayer(localId) : -1;
            if (isMyActiveTable && mySeatIdx < 0 && m_table.PreferredLocalSeatHint >= 0 && m_table.PreferredLocalSeatHint < CasinoMultiplayerTable.MaxSeats)
            {
                mySeatIdx = m_table.PreferredLocalSeatHint;
            }

            int hoveredKind = (isMyActiveTable && phase == TablePhase.WaitingForBets) ? CasinoGamesUI.HoveredFeltCircleKind : -1;
            float warnTimer = isMyActiveTable ? CasinoGamesUI.BjMainCircleWarnFlashTimer : 0f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.8f);
            int circleCount = isPoker ? 1 : 3;

            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot seat = m_table.Seats[s];
                bool isMySeat = isMyActiveTable && (s == mySeatIdx);
                bool seatOccupied = (seat.PlayerId != 0) || isMySeat;

                for (int k = 0; k < circleCount; k++)
                {
                    FeltCircleHighlight3D hl = m_feltCircles3D[s * 3 + k];
                    if (hl == null || hl.RingGo == null || hl.DiscGo == null) continue;

                    if (!seatOccupied)
                    {
                        if (hl.RingGo.activeSelf) hl.RingGo.SetActive(false);
                        if (hl.DiscGo.activeSelf) hl.DiscGo.SetActive(false);
                        continue;
                    }

                    int betAmt = 0;
                    if (isPoker)
                    {
                        betAmt = seat.TotalBet;
                    }
                    else if (k == 0)
                    {
                        betAmt = seat.TotalBet;
                    }
                    else if (k == 1)
                    {
                        betAmt = (!seat.BjPairSettled || seat.BjPairWinReturn > 0) ? seat.BjPairBet : 0;
                    }
                    else
                    {
                        betAmt = (!seat.Bj21Plus3Settled || seat.Bj21Plus3WinReturn > 0) ? seat.Bj21Plus3Bet : 0;
                    }

                    bool isHovered = isMySeat && (phase == TablePhase.WaitingForBets) && (hoveredKind == k);
                    bool isFoldedPoker = isPoker && seat.Folded && betAmt > 0 && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult);

                    if (isFoldedPoker)
                    {
                        // Dimmed translucent-feeling pale cyan-blue shimmer on folded Poker bet circles!
                        float fp = 0.72f + 0.28f * pulse;
                        hl.RingGo.SetActive(true);
                        hl.DiscGo.SetActive(true);
                        ApplyFeltMatGlow(hl.RingMat, new Color(0.46f, 0.62f, 0.76f, 1f), new Color(0.14f, 0.25f, 0.38f, 1f) * fp);
                        ApplyFeltMatGlow(hl.DiscMat, new Color(0.06f, 0.14f, 0.17f, 1f), new Color(0.03f, 0.07f, 0.11f, 1f) * fp);
                    }
                    else if (betAmt > 0)
                    {
                        // Soft, non-blinding illuminated 3D felt circle around placed chips (kept well below HDR bloom threshold!)
                        float boost = isHovered ? 1.25f : (0.86f + 0.14f * pulse);
                        hl.RingGo.SetActive(true);
                        hl.DiscGo.SetActive(true);

                        if (k == 0)
                        {
                            ApplyFeltMatGlow(hl.RingMat,
                                isHovered ? new Color(0.32f, 0.74f, 0.48f, 1f) : new Color(0.22f, 0.58f, 0.38f, 1f),
                                new Color(0.08f, 0.21f, 0.12f, 1f) * boost);
                            ApplyFeltMatGlow(hl.DiscMat,
                                new Color(0.06f, 0.20f, 0.12f, 1f),
                                new Color(0.02f, 0.05f, 0.03f, 1f) * (isHovered ? 1.25f : 0.85f));
                        }
                        else
                        {
                            ApplyFeltMatGlow(hl.RingMat,
                                isHovered ? new Color(0.82f, 0.66f, 0.28f, 1f) : new Color(0.70f, 0.54f, 0.22f, 1f),
                                new Color(0.18f, 0.13f, 0.03f, 1f) * boost);
                            ApplyFeltMatGlow(hl.DiscMat,
                                new Color(0.10f, 0.19f, 0.11f, 1f),
                                new Color(0.03f, 0.03f, 0.01f, 1f) * (isHovered ? 1.25f : 0.85f));
                        }
                    }
                    else if (isHovered)
                    {
                        // Calm warm-gold 3D tabletop hover highlight (no blinding HDR bloom!)
                        hl.RingGo.SetActive(true);
                        hl.DiscGo.SetActive(true);
                        ApplyFeltMatGlow(hl.RingMat, new Color(0.80f, 0.65f, 0.28f, 1f), new Color(0.22f, 0.16f, 0.04f, 1f));
                        ApplyFeltMatGlow(hl.DiscMat, new Color(0.08f, 0.21f, 0.13f, 1f), new Color(0.03f, 0.05f, 0.02f, 1f));
                    }
                    else if (isMySeat && phase == TablePhase.WaitingForBets)
                    {
                        if (!isPoker && k == 0 && warnTimer > 0f)
                        {
                            float fl = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f));
                            hl.RingGo.SetActive(true);
                            hl.DiscGo.SetActive(true);
                            ApplyFeltMatGlow(hl.RingMat, new Color(0.80f, 0.30f, 0.24f, 1f), new Color(0.30f, 0.07f, 0.05f, 1f) * fl);
                            ApplyFeltMatGlow(hl.DiscMat, new Color(0.16f, 0.08f, 0.07f, 1f), new Color(0.06f, 0.02f, 0.01f, 1f) * fl);
                        }
                        else
                        {
                            // Subtle breathing antique-gold sheen on the local player's felt rings during betting
                            float idleEm = (k == 0 ? 0.12f : 0.08f) * (0.60f + 0.40f * pulse);
                            hl.RingGo.SetActive(true);
                            if (hl.DiscGo.activeSelf) hl.DiscGo.SetActive(false);
                            ApplyFeltMatGlow(hl.RingMat, new Color(0.62f, 0.50f, 0.22f, 1f), new Color(0.85f, 0.64f, 0.18f, 1f) * idleEm);
                        }
                    }
                    else
                    {
                        if (hl.RingGo.activeSelf) hl.RingGo.SetActive(false);
                        if (hl.DiscGo.activeSelf) hl.DiscGo.SetActive(false);
                    }
                }
            }
        }

        private void RebuildCardAndChipTargetsOnCardTable(bool isPoker, TablePhase phase, long localPlayerId)
        {
            float ySurf = Casino3DFurnitureBuilder.TableTopY + 0.003f;
            HashSet<string> liveKeys = new HashSet<string>(StringComparer.Ordinal);
            int newlyDealtOrder = 0;

            // Authentic casino deal order: Player 1..4 card 1 -> Dealer card 1 -> Player 1..4 card 2 -> Dealer card 2 -> hits/community!
            int maxPlayerCards = 0;
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                if (m_table.Seats[s].PlayerId != 0 && m_table.Seats[s].Cards.Count > maxPlayerCards)
                    maxPlayerCards = m_table.Seats[s].Cards.Count;
            }

            // Round-robin pass for first 2 hole cards + Dealer cards
            for (int pass = 0; pass < 2; pass++)
            {
                for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
                {
                    CasinoSeatSnapshot seat = m_table.Seats[s];
                    if (seat.PlayerId == 0 || pass >= seat.Cards.Count) continue;
                    StagePlayer3DCard(isPoker, phase, localPlayerId, s, pass, ySurf, liveKeys, ref newlyDealtOrder);
                }

                if (pass < m_table.DealerCards.Count)
                {
                    StageDealer3DCard(isPoker, phase, pass, ySurf, liveKeys, ref newlyDealtOrder);
                }
            }

            // Additional player hit cards (index >= 2) & Blackjack Split Hand cards
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot seat = m_table.Seats[s];
                if (seat.PlayerId == 0) continue;
                for (int c = 2; c < seat.Cards.Count; c++)
                {
                    StagePlayer3DCard(isPoker, phase, localPlayerId, s, c, ySurf, liveKeys, ref newlyDealtOrder);
                }
                if (!isPoker && seat.HasSplit)
                {
                    for (int c = 0; c < seat.SplitCards.Count; c++)
                    {
                        StagePlayerSplit3DCard(s, c, ySurf, liveKeys, ref newlyDealtOrder);
                    }
                }
            }

            // Poker 5 Community Cards (Flop 0..2 -> Turn 3 -> River 4)
            if (isPoker)
            {
                for (int c = 0; c < m_table.CommunityCards.Count && c < 5; c++)
                {
                    string key = "B_" + c;
                    liveKeys.Add(key);
                    float cx = -0.46f + c * 0.23f;
                    Stage3DCardByKey(key, m_table.CommunityCards[c], new Vector3(cx, ySurf + 0.001f, 0.05f), Quaternion.identity, ref newlyDealtOrder);
                }
            }

            // Additional Dealer draw cards (index >= 2 in Blackjack)
            for (int i = 2; i < m_table.DealerCards.Count; i++)
            {
                StageDealer3DCard(isPoker, phase, i, ySurf, liveKeys, ref newlyDealtOrder);
            }

            // Release cards no longer on table
            List<string> stale = null;
            foreach (var kv in m_activeCardsByKey)
            {
                if (!liveKeys.Contains(kv.Key))
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(kv.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    CardProp3D cp = m_activeCardsByKey[stale[i]];
                    cp.SlotKey = "";
                    cp.DisplayedCardId = -999;
                    cp.TargetCardId = -999;
                    if (cp.Go != null) cp.Go.SetActive(false);
                    m_activeCardsByKey.Remove(stale[i]);
                }
            }

            // 3D Chip Stacks
            int usedChips = 0;
            if (isPoker && m_table.SharedPot > 0)
            {
                SpawnChipStackAt(ref usedChips, new Vector3(-0.34f, ySurf, 0.30f), m_table.SharedPot, false);
            }
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot seat = m_table.Seats[s];
                if (seat.PlayerId == 0) continue;
                Vector3 betCirclePos;
                Quaternion seatRot;
                GetCardTableSeatFeltSpot(isPoker, s, out betCirclePos, out seatRot);
                Vector3 right = seatRot * Vector3.right;
                Vector3 inward = seatRot * Vector3.forward;
                bool dimFolded = isPoker && seat.Folded && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult);

                if (!isPoker)
                {
                    Vector3 mainCirclePos, leftPairPos, right213Pos;
                    Casino3DFurnitureBuilder.GetBlackjackSeatCircleLocalPositions(
                        s, out mainCirclePos, out leftPairPos, out right213Pos, out seatRot);
                    right = seatRot * Vector3.right;
                    inward = seatRot * Vector3.forward;

                    // 1) Center Main Circle (and Split second stack)
                    if (seat.TotalBet > 0)
                    {
                        Vector3 mainChipPos = new Vector3(mainCirclePos.x, ySurf, mainCirclePos.z) +
                                              (seat.HasSplit ? (-right * 0.048f) : Vector3.zero);
                        SpawnChipStackAt(ref usedChips, mainChipPos, seat.TotalBet, false);
                    }
                    if (seat.HasSplit && seat.SplitBet > 0)
                    {
                        Vector3 splitChipPos = new Vector3(mainCirclePos.x, ySurf, mainCirclePos.z) + right * 0.048f;
                        SpawnChipStackAt(ref usedChips, splitChipPos, seat.SplitBet, false);
                    }

                    // 2) Left Side Circle — separate «ПАРА» stack (swept immediately if settled as a loss!)
                    if (seat.BjPairBet > 0 && (!seat.BjPairSettled || seat.BjPairWinReturn > 0))
                    {
                        SpawnChipStackAt(ref usedChips, new Vector3(leftPairPos.x, ySurf, leftPairPos.z), seat.BjPairBet, false);
                    }

                    // 3) Right Side Circle — separate «21+3» stack (swept immediately if settled as a loss!)
                    if (seat.Bj21Plus3Bet > 0 && (!seat.Bj21Plus3Settled || seat.Bj21Plus3WinReturn > 0))
                    {
                        SpawnChipStackAt(ref usedChips, new Vector3(right213Pos.x, ySurf, right213Pos.z), seat.Bj21Plus3Bet, false);
                    }

                    // 4) Insurance Spot — separate stack forward of main circle
                    if (seat.InsuranceBet > 0)
                    {
                        Vector3 insChipPos = new Vector3(mainCirclePos.x, ySurf, mainCirclePos.z) + inward * 0.112f;
                        SpawnChipStackAt(ref usedChips, insChipPos, seat.InsuranceBet, false);
                    }
                }
                else
                {
                    if (seat.TotalBet > 0)
                    {
                        SpawnChipStackAt(ref usedChips, new Vector3(betCirclePos.x, ySurf, betCirclePos.z), seat.TotalBet, dimFolded);
                    }
                }
            }
            for (int i = usedChips; i < m_chipPool.Count; i++)
            {
                if (m_chipPool[i] != null) m_chipPool[i].SetActive(false);
            }
        }

        private void StageDealer3DCard(bool isPoker, TablePhase phase, int cardIdx, float ySurf, HashSet<string> liveKeys, ref int newlyDealtOrder)
        {
            string key = "D_" + cardIdx;
            liveKeys.Add(key);

            float dealerZ = isPoker ? 0.30f : 0.17f;
            int dCount = m_table.DealerCards.Count;
            bool hideHole = (phase == TablePhase.InProgress && !m_table.DealerRevealHole && (isPoker || cardIdx >= 1));
            int shownCard = hideHole ? -1 : m_table.DealerCards[cardIdx];
            float dx = (cardIdx - (dCount - 1) * 0.5f) * 0.125f;
            Stage3DCardByKey(key, shownCard, new Vector3(dx, ySurf + cardIdx * 0.0008f, dealerZ), Quaternion.identity, ref newlyDealtOrder);
        }

        private void StagePlayer3DCard(
            bool isPoker, TablePhase phase, long localPlayerId, int seatIdx, int cardIdx, float ySurf, HashSet<string> liveKeys, ref int newlyDealtOrder)
        {
            CasinoSeatSnapshot seat = m_table.Seats[seatIdx];
            string key = "S_" + seatIdx + "_" + cardIdx;
            liveKeys.Add(key);

            Vector3 betCirclePos;
            Quaternion seatRot;
            GetCardTableSeatFeltSpot(isPoker, seatIdx, out betCirclePos, out seatRot);

            bool isMe = (seat.PlayerId == localPlayerId);
            bool hideOtherHole = isPoker && !isMe && phase == TablePhase.InProgress && !seat.AllIn;
            int shown = hideOtherHole ? -1 : seat.Cards[cardIdx];

            Vector3 inward = seatRot * Vector3.forward;
            Vector3 right = seatRot * Vector3.right;
            Vector3 splitShift = (!isPoker && seat.HasSplit) ? (-right * 0.115f) : Vector3.zero;
            Vector3 cardsCenter = new Vector3(betCirclePos.x, ySurf, betCirclePos.z) + inward * 0.165f + splitShift;

            int pCount = seat.Cards.Count;
            float spacing = (!isPoker && seat.HasSplit) ? 0.062f : 0.088f;
            float fanOffset = (cardIdx - (pCount - 1) * 0.5f);
            Vector3 cPos = cardsCenter + right * (fanOffset * spacing) + inward * (cardIdx * 0.014f) + Vector3.up * (cardIdx * 0.0012f);
            Quaternion cRot = seatRot * Quaternion.Euler(0f, fanOffset * 5f, 0f);

            bool dimFolded = isPoker && seat.Folded && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult);
            Stage3DCardByKey(key, shown, cPos, cRot, ref newlyDealtOrder, dimFolded);
        }

        private void StagePlayerSplit3DCard(
            int seatIdx, int cardIdx, float ySurf, HashSet<string> liveKeys, ref int newlyDealtOrder)
        {
            CasinoSeatSnapshot seat = m_table.Seats[seatIdx];
            string key = "SP_" + seatIdx + "_" + cardIdx;
            liveKeys.Add(key);

            Vector3 betCirclePos;
            Quaternion seatRot;
            GetCardTableSeatFeltSpot(false, seatIdx, out betCirclePos, out seatRot);

            Vector3 inward = seatRot * Vector3.forward;
            Vector3 right = seatRot * Vector3.right;
            Vector3 cardsCenter = new Vector3(betCirclePos.x, ySurf, betCirclePos.z) + inward * 0.165f + right * 0.115f;

            int pCount = seat.SplitCards.Count;
            float fanOffset = (cardIdx - (pCount - 1) * 0.5f);
            Vector3 cPos = cardsCenter + right * (fanOffset * 0.062f) + inward * (cardIdx * 0.014f) + Vector3.up * (cardIdx * 0.0012f);
            Quaternion cRot = seatRot * Quaternion.Euler(0f, fanOffset * 5f, 0f);

            Stage3DCardByKey(key, seat.SplitCards[cardIdx], cPos, cRot, ref newlyDealtOrder, false);
        }

        private void Stage3DCardByKey(string key, int cardId, Vector3 targetPos, Quaternion targetRot, ref int newlyDealtOrder, bool dimFolded = false)
        {
            if (s_sharedCardMesh == null)
            {
                s_sharedCardMesh = Casino3DFurnitureBuilder.BuildFlatCardQuadMesh(0.106f, 0.158f);
            }

            CardProp3D cp;
            if (m_activeCardsByKey.TryGetValue(key, out cp))
            {
                cp.TargetPos = targetPos;
                cp.TargetRot = targetRot;
                if (cp.TargetCardId != cardId)
                {
                    int prev = cp.TargetCardId;
                    cp.TargetCardId = cardId;
                    if (prev == -1 && cardId >= 0 && cp.SpawnAnimT >= 0.99f)
                    {
                        // Smooth 3D flip from CardBack to CardFace!
                        cp.FlipAnimT = 0f;
                        cp.FlipMidSwapped = false;
                    }
                    else
                    {
                        cp.DisplayedCardId = cardId;
                        cp.FlipAnimT = 1f;
                        cp.FlipMidSwapped = true;
                        cp.Renderer.sharedMaterial = GetOrCreateCardMaterial(cardId, dimFolded);
                    }
                }
                else
                {
                    cp.Renderer.sharedMaterial = GetOrCreateCardMaterial(cp.DisplayedCardId, dimFolded);
                }
                return;
            }

            // Acquire free pooled card
            cp = null;
            for (int i = 0; i < m_cardPool.Count; i++)
            {
                if (string.IsNullOrEmpty(m_cardPool[i].SlotKey))
                {
                    cp = m_cardPool[i];
                    break;
                }
            }
            if (cp == null)
            {
                GameObject go = new GameObject("Card3D_" + m_cardPool.Count);
                go.transform.SetParent(m_dynamicRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = s_sharedCardMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                cp = new CardProp3D { Go = go, Renderer = mr };
                m_cardPool.Add(cp);
            }

            cp.SlotKey = key;
            cp.TargetPos = targetPos;
            cp.TargetRot = targetRot;
            cp.TargetCardId = cardId;
            cp.DisplayedCardId = cardId;
            cp.Renderer.sharedMaterial = GetOrCreateCardMaterial(cardId, dimFolded);

            // Stagger deal timing by 0.70s per card in Blackjack (real croupier rhythm) and 0.42s in Poker!
            float cardStepSec = (m_table != null && m_table.GameKind == CasinoGameKind.Blackjack)
                ? CasinoMultiplayerTable.BlackjackCardDealInterval
                : 0.42f;
            cp.DelayTimer = newlyDealtOrder * cardStepSec;
            cp.DealSfxPlayed = false;
            cp.SpawnAnimT = 0f;
            cp.FlipAnimT = 1f;
            cp.FlipMidSwapped = true;
            cp.Go.SetActive(false);

            newlyDealtOrder++;
            m_activeCardsByKey[key] = cp;
        }

        private void GetCardTableSeatFeltSpot(bool isPoker, int seatIdx, out Vector3 feltSpot, out Quaternion facingCenterRot)
        {
            if (!isPoker)
            {
                Vector3 leftPairDummy, right213Dummy;
                Casino3DFurnitureBuilder.GetBlackjackSeatCircleLocalPositions(
                    seatIdx, out feltSpot, out leftPairDummy, out right213Dummy, out facingCenterRot);
                return;
            }

            feltSpot = Casino3DFurnitureBuilder.GetPokerSeatCircleLocalPosition(seatIdx);
            Transform seatAnchor = transform.Find("SeatAnchor_" + seatIdx);
            if (seatAnchor != null)
            {
                facingCenterRot = seatAnchor.localRotation;
            }
            else
            {
                Vector3 dir = new Vector3(0f, Casino3DFurnitureBuilder.TableTopY, 0.05f) - feltSpot;
                dir.y = 0f;
                facingCenterRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
            }
        }

        private void SyncRouletteOrDice3DChips(bool isRoulette)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(64);
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot seat = m_table.Seats[s];
                if (seat.PlayerId == 0 || seat.BetMap.Count == 0) continue;
                sb.Append(s).Append(':');
                foreach (var kv in seat.BetMap) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            }
            string sig = sb.ToString();
            if (sig == m_lastChipsSignature) return;
            m_lastChipsSignature = sig;

            Dictionary<int, int> merged = new Dictionary<int, int>();
            for (int s = 0; s < CasinoMultiplayerTable.MaxSeats; s++)
            {
                CasinoSeatSnapshot seat = m_table.Seats[s];
                if (seat.PlayerId == 0) continue;
                foreach (var kv in seat.BetMap)
                {
                    if (kv.Value <= 0) continue;
                    int cur;
                    merged.TryGetValue(kv.Key, out cur);
                    merged[kv.Key] = cur + kv.Value;
                }
            }

            int usedChips = 0;
            float ySurf = Casino3DFurnitureBuilder.TableTopY + 0.003f;
            foreach (var kv in merged)
            {
                Vector2 xz = isRoulette ? GetRouletteCellLocalXZ(kv.Key) : GetDiceCellLocalXZ(kv.Key);
                SpawnChipStackAt(ref usedChips, new Vector3(xz.x, ySurf, xz.y), kv.Value, false);
            }

            for (int i = usedChips; i < m_chipPool.Count; i++)
            {
                if (m_chipPool[i] != null) m_chipPool[i].SetActive(false);
            }
        }

        private static Vector2 GetRouletteCellLocalXZ(int betCode)
        {
            float px = 412f, py = 190f;
            const float gx0 = 436f, gy0 = 64f, cw = 40f, ch = 84f;

            if (betCode == 0)
            {
                px = gx0 - 24f; py = gy0 + ch * 1.5f;
            }
            else if (betCode >= 1 && betCode <= 36)
            {
                int col = (betCode - 1) / 3;
                int rem = (betCode - 1) % 3;
                int row = 2 - rem;
                px = gx0 + (col + 0.5f) * cw;
                py = gy0 + (row + 0.5f) * ch;
            }
            else if (betCode >= 109 && betCode <= 111)
            {
                int row = 111 - betCode;
                px = gx0 + 12f * cw + 23f;
                py = gy0 + (row + 0.5f) * ch;
            }
            else if (betCode >= 106 && betCode <= 108)
            {
                int d = betCode - 106;
                px = gx0 + (d * 4f + 2f) * cw;
                py = gy0 + 3f * ch + 24f;
            }
            else
            {
                int o = 0;
                switch (betCode)
                {
                    case 104: o = 0; break;
                    case 102: o = 1; break;
                    case 100: o = 2; break;
                    case 101: o = 3; break;
                    case 103: o = 4; break;
                    case 105: o = 5; break;
                }
                px = gx0 + (o * 2f + 1f) * cw;
                py = gy0 + 3f * ch + 72f;
            }

            float u = px / 1024f;
            float v = 1f - (py / 512f);
            return new Vector2(Mathf.Lerp(-1.28f, 1.28f, u), Mathf.Lerp(-0.64f, 0.64f, v));
        }

        private static Vector2 GetDiceCellLocalXZ(int betCode)
        {
            float px = 512f, py = 288f;
            if (betCode >= 1 && betCode <= 6)
            {
                px = 68f + (betCode - 1) * 150f + 68f;
                py = 230f + 58f;
            }
            else
            {
                int o = (betCode == 10) ? 0 : (betCode == 12) ? 1 : (betCode == 13) ? 2 : 3;
                px = 68f + o * 228f + 106f;
                py = 372f + 37f;
            }
            float u = px / 1024f;
            float v = 1f - (py / 512f);
            return new Vector2(Mathf.Lerp(-1.10f, 1.10f, u), Mathf.Lerp(-0.64f, 0.64f, v));
        }

        private void SpawnChipStackAt(ref int usedChips, Vector3 baseLocalPos, int totalAmount, bool dimFolded = false)
        {
            if (totalAmount <= 0) return;
            if (s_sharedChipDiscMesh == null)
            {
                s_sharedChipDiscMesh = Casino3DFurnitureBuilder.BuildCasinoChipDiscMesh(0.025f, 0.0078f, 28);
            }

            int rem = totalAmount;
            int[] denoms = new int[] { 1000000, 100000, 50000, 30000, 15000, 10000, 5000, 2500, 1000, 500, 250, 100, 50, 10, 5, 1 };
            int stackedCount = 0;

            for (int d = 0; d < denoms.Length && stackedCount < 14; d++)
            {
                int val = denoms[d];
                while (rem >= val && stackedCount < 14)
                {
                    rem -= val;
                    GameObject chipGo;
                    if (usedChips >= m_chipPool.Count)
                    {
                        chipGo = new GameObject("Chip3D_" + usedChips);
                        chipGo.transform.SetParent(m_dynamicRoot, false);
                        chipGo.AddComponent<MeshFilter>().sharedMesh = s_sharedChipDiscMesh;
                        chipGo.AddComponent<MeshRenderer>();
                        m_chipPool.Add(chipGo);
                    }
                    else
                    {
                        chipGo = m_chipPool[usedChips];
                    }

                    chipGo.SetActive(true);
                    float jitterX = ((stackedCount * 37) % 5 - 2) * 0.0009f;
                    float jitterZ = ((stackedCount * 53) % 5 - 2) * 0.0009f;
                    chipGo.transform.localPosition = baseLocalPos + new Vector3(jitterX, 0.004f + stackedCount * 0.0076f, jitterZ);
                    chipGo.transform.localRotation = Quaternion.Euler(0f, (stackedCount * 29f) % 360f, 0f);
                    chipGo.GetComponent<MeshRenderer>().sharedMaterial = GetOrCreateChipMaterial(val, dimFolded);

                    stackedCount++;
                    usedChips++;
                }
            }
        }

        private Material GetOrCreateCardMaterial(int cardId, bool dimFolded = false)
        {
            int key = cardId < 0 ? -1 : Mathf.Clamp(cardId, 0, 51);
            Dictionary<int, Material> cache = dimFolded ? m_foldedCardMatCache : m_cardMatCache;
            Material mat;
            if (cache.TryGetValue(key, out mat) && mat != null) return mat;

            Color tint = dimFolded ? new Color(0.54f, 0.58f, 0.66f, 0.62f) : Color.white;
            Color emis = dimFolded ? new Color(0.08f, 0.13f, 0.20f, 1f) : Color.black;
            mat = CasinoAssetAtlas.CreateValheimMaterial(CasinoAssetAtlas.GetCardTexture(key), 0.06f, 0.36f, tint, emis);
            cache[key] = mat;
            return mat;
        }

        private Material GetOrCreateChipMaterial(int denom, bool dimFolded = false)
        {
            Dictionary<int, Material> cache = dimFolded ? m_foldedChipMatCache : m_chipMatCache;
            Material mat;
            if (cache.TryGetValue(denom, out mat) && mat != null) return mat;

            Color tint = dimFolded ? new Color(0.54f, 0.58f, 0.66f, 0.62f) : Color.white;
            Color emis = dimFolded ? new Color(0.10f, 0.16f, 0.24f, 1f) : Color.black;
            mat = CasinoAssetAtlas.CreateValheimMaterial(CasinoAssetAtlas.GetChipTexture(denom, true), 0.34f, 0.60f, tint, emis);
            cache[denom] = mat;
            return mat;
        }

        // ====================================================================
        // 4) LIVE 3D EITR SLOT MACHINE REELS, LEVER & BRONZE COGWHEELS
        // ====================================================================
        private void UpdateSlotMachine3D(float dt)
        {
            if (!m_slotAnimActive) return;

            m_slotAnimElapsed += dt;

            if (m_slotLeverPivot != null)
            {
                float leverDeg = 0f;
                if (m_slotAnimElapsed < 0.16f)
                    leverDeg = Mathf.Lerp(0f, -44f, m_slotAnimElapsed / 0.16f);
                else if (m_slotAnimElapsed < 0.44f)
                    leverDeg = Mathf.Lerp(-44f, 0f, (m_slotAnimElapsed - 0.16f) / 0.28f);
                m_slotLeverPivot.localRotation = Quaternion.Euler(leverDeg, 0f, 0f);
            }

            for (int g = 0; g < 3; g++)
            {
                if (m_slotGears[g] != null)
                {
                    float dir = (g == 1) ? -340f : 220f;
                    m_slotGears[g].Rotate(0f, dir * dt, 0f, Space.Self);
                }
            }

            bool anyStillSpinning = false;
            for (int r = 0; r < 3; r++)
            {
                float stopAt = 0.55f + r * 0.48f;
                if (m_slotAnimElapsed < stopAt)
                {
                    anyStillSpinning = true;
                    m_slotCurAngles[r] = Mathf.Repeat(m_slotCurAngles[r] + dt * 1320f, 360f);
                }
                else
                {
                    float targetDeg = m_slotTargets[r] * 60f;
                    float settleT = Mathf.Clamp01((m_slotAnimElapsed - stopAt) / 0.14f);
                    float overshoot = Mathf.Sin(settleT * Mathf.PI) * 7f * (1f - settleT);
                    m_slotCurAngles[r] = targetDeg + overshoot;
                    if (settleT < 1f) anyStillSpinning = true;
                }

                if (m_slotReels[r] != null)
                {
                    m_slotReels[r].localRotation = Quaternion.Euler(m_slotCurAngles[r], 0f, 0f);
                }
            }

            if (!anyStillSpinning && m_slotAnimElapsed > 1.70f)
            {
                m_slotAnimActive = false;
                if (m_slotLeverPivot != null) m_slotLeverPivot.localRotation = Quaternion.identity;
            }
        }
    }

    // ========================================================================
    // RDR2 / GTA-STYLE PHYSICAL STOOL SITTING & 1ST-PERSON SEATED CAMERA
    // ========================================================================
    public static class CasinoSeatedCamera
    {
        private static CasinoMultiplayerTable s_table;
        private static Transform s_activeSeatAnchor;
        private static int s_attachedSeatIndex = -1;
        private static float s_blendIn;
        private static Vector3 s_enterCamPos;
        private static Quaternion s_enterCamRot;

        private static float s_headYawOffset;
        private static float s_headPitchOffset;
        private static bool s_isHoldingFreelook;
        private static bool s_topDownBoardView;
        private static float s_topDownBlend;

        private static readonly Dictionary<Renderer, ShadowCastingMode> s_hiddenLocalHeadRenderers =
            new Dictionary<Renderer, ShadowCastingMode>();
        private static readonly FieldInfo s_gameCamMainCamField =
            AccessTools.Field(typeof(GameCamera), "m_camera");
        private static Camera s_modifiedCamera;
        private static float s_savedNearClip = -1f;

        private static Camera ResolveUnityCamera(GameCamera gc)
        {
            if (gc == null) return null;
            Camera c = s_gameCamMainCamField != null ? (s_gameCamMainCamField.GetValue(gc) as Camera) : null;
            if (c == null) c = gc.GetComponent<Camera>();
            return c;
        }

        private static void RestoreCameraNearClip()
        {
            if (s_modifiedCamera != null && s_savedNearClip > 0f)
            {
                s_modifiedCamera.nearClipPlane = s_savedNearClip;
            }
            s_modifiedCamera = null;
            s_savedNearClip = -1f;
        }

        public static bool IsActive
        {
            get { return s_table != null && CasinoGamesUI.IsOpen && Player.m_localPlayer != null; }
        }

        public static bool IsTopDownBoardView
        {
            get { return IsActive && s_topDownBoardView; }
        }

        public static void ToggleTopDownBoardView()
        {
            s_topDownBoardView = !s_topDownBoardView;
            if (s_topDownBoardView)
            {
                s_headYawOffset = 0f;
                s_headPitchOffset = 0f;
            }
        }

        public static bool IsFreelooking
        {
            get { return IsActive && s_isHoldingFreelook; }
        }

        public static bool HasHeadOffset
        {
            get { return Mathf.Abs(s_headYawOffset) > 1.5f || Mathf.Abs(s_headPitchOffset) > 1.5f; }
        }

        public static void RecenterHeadView()
        {
            s_headYawOffset = 0f;
            s_headPitchOffset = 0f;
        }

        public static void EnterForTable(CasinoMultiplayerTable table)
        {
            Player local = Player.m_localPlayer;
            if (table == null || local == null) return;

            Exit();

            s_table = table;
            s_blendIn = 0f;
            s_headYawOffset = 0f;
            s_headPitchOffset = 0f;
            s_isHoldingFreelook = false;
            s_topDownBoardView = false;
            s_topDownBlend = 0f;

            if (GameCamera.instance != null)
            {
                s_enterCamPos = GameCamera.instance.transform.position;
                s_enterCamRot = GameCamera.instance.transform.rotation;
            }

            int desiredSeat = ResolveSeatIndexForLocalPlayer(table, local);
            AttachPlayerToSeatStool(table, local, desiredSeat);
            HideLocalPlayerHeadRenderers(local);
        }

        public static void Exit()
        {
            RestoreCameraNearClip();
            RestoreLocalPlayerHeadRenderers();
            s_isHoldingFreelook = false;

            Player local = Player.m_localPlayer;
            if (local != null && s_activeSeatAnchor != null)
            {
                try
                {
                    if (local.IsAttached())
                    {
                        local.AttachStop();
                    }
                }
                catch { }
            }

            s_table = null;
            s_activeSeatAnchor = null;
            s_attachedSeatIndex = -1;
            s_topDownBoardView = false;
            s_topDownBlend = 0f;
        }

        public static void UpdateSeatedTick(float dt)
        {
            if (!IsActive) return;

            Player local = Player.m_localPlayer;
            if (s_table.GameKind != CasinoGameKind.Slots)
            {
                int authoritativeSeat = s_table.FindSeatForPlayer(local.GetPlayerID());
                if (authoritativeSeat >= 0 && authoritativeSeat != s_attachedSeatIndex)
                {
                    if (GameCamera.instance != null)
                    {
                        s_enterCamPos = GameCamera.instance.transform.position;
                        s_enterCamRot = GameCamera.instance.transform.rotation;
                        s_blendIn = 0.25f;
                    }
                    AttachPlayerToSeatStool(s_table, local, authoritativeSeat);
                }
            }

            if (s_hiddenLocalHeadRenderers.Count == 0)
            {
                HideLocalPlayerHeadRenderers(local);
            }

            s_blendIn = Mathf.Min(1f, s_blendIn + dt * 3.4f);
            float topTarget = (s_topDownBoardView && s_table.GameKind == CasinoGameKind.Dice) ? 1f : 0f;
            s_topDownBlend = Mathf.MoveTowards(s_topDownBlend, topTarget, dt * 3.6f);

            if (s_table.GameKind == CasinoGameKind.Dice && Input.GetKeyDown(KeyCode.V))
            {
                ToggleTopDownBoardView();
                CasinoMusicAndSfx.PlayChipClink();
            }

            if (Input.GetMouseButton(1) && !s_topDownBoardView)
            {
                s_isHoldingFreelook = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;

                float mx = Input.GetAxisRaw("Mouse X");
                float my = Input.GetAxisRaw("Mouse Y");
                s_headYawOffset = Mathf.Clamp(s_headYawOffset + mx * 3.0f, -95f, 95f);
                s_headPitchOffset = Mathf.Clamp(s_headPitchOffset - my * 2.5f, -34f, 24f);
            }
            else
            {
                s_isHoldingFreelook = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                if (Input.GetMouseButtonDown(2) || Input.GetKeyDown(KeyCode.R))
                {
                    RecenterHeadView();
                }
            }
        }

        internal static void ApplyFirstPersonCameraPose(GameCamera cam)
        {
            if (!IsActive || cam == null || s_activeSeatAnchor == null) return;

            Camera uCam = ResolveUnityCamera(cam);
            if (uCam != null)
            {
                if (s_modifiedCamera != uCam)
                {
                    RestoreCameraNearClip();
                    s_modifiedCamera = uCam;
                    s_savedNearClip = uCam.nearClipPlane;
                }
                uCam.nearClipPlane = 0.04f;
            }

            bool isSlots = (s_table.GameKind == CasinoGameKind.Slots);
            Vector3 eyePos = isSlots
                ? (s_activeSeatAnchor.position + Vector3.up * 0.80f + s_activeSeatAnchor.forward * 0.04f)
                : (s_activeSeatAnchor.position + Vector3.up * 0.92f + s_activeSeatAnchor.forward * 0.10f);

            if (!isSlots)
            {
                Vector3 localEye = s_table.transform.InverseTransformPoint(eyePos);
                float minLocalEyeY = Casino3DFurnitureBuilder.TableTopY + 0.52f;
                if (localEye.y < minLocalEyeY)
                {
                    localEye.y = minLocalEyeY;
                    eyePos = s_table.transform.TransformPoint(localEye);
                }
            }

            Vector3 focalWorld = GetDefaultTableLookPointWorld(s_table);
            Vector3 baseLookDir = (focalWorld - eyePos);
            if (baseLookDir.sqrMagnitude < 0.001f) baseLookDir = s_activeSeatAnchor.forward;
            Quaternion baseRot = Quaternion.LookRotation(baseLookDir.normalized, Vector3.up);

            Vector3 baseEuler = baseRot.eulerAngles;
            float basePitch = baseEuler.x > 180f ? baseEuler.x - 360f : baseEuler.x;
            float finalPitch = Mathf.Clamp(basePitch + s_headPitchOffset, -28f, 46f);
            float finalYaw = baseEuler.y + s_headYawOffset;
            Quaternion targetRot = Quaternion.Euler(finalPitch, finalYaw, 0f);

            float smooth = 1f - Mathf.Pow(1f - s_blendIn, 3f);
            Vector3 seatedPos = Vector3.Lerp(s_enterCamPos, eyePos, smooth);
            Quaternion seatedRot = Quaternion.Slerp(s_enterCamRot, targetRot, smooth);

            if (s_topDownBlend > 0.001f && s_table.GameKind == CasinoGameKind.Dice)
            {
                // Clean overhead tabletop camera centered over the 1.08m x 1.08m Monopoly board
                // (shifted slightly left in screen space so the right-side Title Deed Card never overlaps the board!)
                Vector3 topWorldPos = s_table.transform.TransformPoint(
                    new Vector3(0.11f, Casino3DFurnitureBuilder.TableTopY + 1.18f, -0.02f));
                Vector3 boardLookWorld = s_table.transform.TransformPoint(
                    new Vector3(0.11f, Casino3DFurnitureBuilder.TableTopY, 0.00f));
                Quaternion topWorldRot = Quaternion.LookRotation((boardLookWorld - topWorldPos).normalized, s_table.transform.forward);

                float tdSmooth = s_topDownBlend * s_topDownBlend * (3f - 2f * s_topDownBlend);
                cam.transform.position = Vector3.Lerp(seatedPos, topWorldPos, tdSmooth);
                cam.transform.rotation = Quaternion.Slerp(seatedRot, topWorldRot, tdSmooth);
            }
            else
            {
                cam.transform.position = seatedPos;
                cam.transform.rotation = seatedRot;
            }
        }

        private static Vector3 GetDefaultTableLookPointWorld(CasinoMultiplayerTable table)
        {
            Vector3 localFocus;
            switch (table.GameKind)
            {
                case CasinoGameKind.Slots:
                    localFocus = new Vector3(0f, 1.24f, -0.17f);
                    break;
                case CasinoGameKind.Roulette:
                    localFocus = new Vector3(-0.18f, Casino3DFurnitureBuilder.TableTopY, -0.02f);
                    break;
                case CasinoGameKind.Dice:
                    localFocus = new Vector3(0f, Casino3DFurnitureBuilder.TableTopY, 0.00f);
                    break;
                case CasinoGameKind.Poker:
                    localFocus = new Vector3(0f, Casino3DFurnitureBuilder.TableTopY, 0.02f);
                    break;
                default:
                    localFocus = new Vector3(0f, Casino3DFurnitureBuilder.TableTopY, -0.06f);
                    break;
            }
            return table.transform.TransformPoint(localFocus);
        }

        private static int ResolveSeatIndexForLocalPlayer(CasinoMultiplayerTable table, Player local)
        {
            if (table.GameKind == CasinoGameKind.Slots) return 0;
            int idx = table.FindSeatForPlayer(local.GetPlayerID());
            if (idx >= 0) return idx;

            if (table.PreferredLocalSeatHint >= 0 &&
                table.PreferredLocalSeatHint < CasinoMultiplayerTable.MaxSeats &&
                table.Seats[table.PreferredLocalSeatHint].PlayerId == 0)
            {
                return table.PreferredLocalSeatHint;
            }

            for (int i = 0; i < CasinoMultiplayerTable.MaxSeats; i++)
            {
                if (table.Seats[i].PlayerId == 0) return i;
            }
            return 0;
        }

        private static void AttachPlayerToSeatStool(CasinoMultiplayerTable table, Player local, int seatIdx)
        {
            int clampedIdx = Mathf.Clamp(seatIdx, 0, 3);
            Transform anchor = table.transform.Find("SeatAnchor_" + clampedIdx);
            if (anchor == null) anchor = table.transform;

            Transform sitPoint = table.transform.Find("SeatSitPoint_" + clampedIdx);
            if (sitPoint == null) sitPoint = anchor;

            s_activeSeatAnchor = anchor;
            s_attachedSeatIndex = seatIdx;
            Vector3 detachBackOffset = new Vector3(0f, 0.05f, -0.48f);

            try
            {
                if (local.IsAttached()) local.AttachStop();
                // Pass table.gameObject as colliderRoot so Player.AttachStart disables physics collision with stool & table colliders while seated!
                local.AttachStart(sitPoint, table.gameObject, false, false, false, "attach_chair", detachBackOffset, null);
            }
            catch
            {
                try
                {
                    var m = AccessTools.Method(typeof(Player), "AttachStart");
                    if (m != null)
                    {
                        var pars = m.GetParameters();
                        object[] args = new object[pars.Length];
                        args[0] = sitPoint;
                        for (int i = 1; i < pars.Length; i++)
                        {
                            if (i == 1 && pars[i].ParameterType == typeof(GameObject)) args[i] = table.gameObject;
                            else if (pars[i].ParameterType == typeof(bool)) args[i] = false;
                            else if (pars[i].ParameterType == typeof(string)) args[i] = "attach_chair";
                            else if (pars[i].ParameterType == typeof(Vector3)) args[i] = detachBackOffset;
                            else args[i] = null;
                        }
                        m.Invoke(local, args);
                    }
                }
                catch { }
            }
        }

        private static void HideLocalPlayerHeadRenderers(Player local)
        {
            if (local == null) return;
            Transform[] allTr = local.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTr.Length; i++)
            {
                Transform t = allTr[i];
                if (t == null) continue;
                string n = t.name;
                if (string.Equals(n, "Head", StringComparison.OrdinalIgnoreCase) ||
                    n.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Beard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < rends.Length; r++)
                    {
                        Renderer rd = rends[r];
                        if (rd != null && !s_hiddenLocalHeadRenderers.ContainsKey(rd))
                        {
                            s_hiddenLocalHeadRenderers[rd] = rd.shadowCastingMode;
                            rd.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        }
                    }
                }
            }
        }

        private static void RestoreLocalPlayerHeadRenderers()
        {
            foreach (var kv in s_hiddenLocalHeadRenderers)
            {
                if (kv.Key != null)
                {
                    kv.Key.shadowCastingMode = kv.Value;
                }
            }
            s_hiddenLocalHeadRenderers.Clear();
        }
    }

    // ========================================================================
    // HARMONY PATCHES: 1ST-PERSON SEATED CAMERA + COMPLETE VANILLA HUD HIDING
    // ========================================================================
    [HarmonyPatch(typeof(GameCamera), "UpdateCamera")]
    public static class Patch_GameCamera_UpdateCamera_CasinoSeated
    {
        public static void Postfix(GameCamera __instance)
        {
            if (CasinoModule.IsActive && CasinoSeatedCamera.IsActive)
            {
                CasinoSeatedCamera.ApplyFirstPersonCameraPose(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(GameCamera), "LateUpdate")]
    public static class Patch_GameCamera_LateUpdate_CasinoSeated
    {
        public static void Postfix(GameCamera __instance)
        {
            if (CasinoModule.IsActive && CasinoSeatedCamera.IsActive)
            {
                CasinoSeatedCamera.ApplyFirstPersonCameraPose(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(Hud), "LateUpdate")]
    public static class Patch_Hud_LateUpdate_CasinoFullHide
    {
        private static bool s_hidHudRoot;
        private static readonly FieldInfo s_userHiddenField = AccessTools.Field(typeof(Hud), "m_userHidden");

        public static void Postfix(Hud __instance)
        {
            if (__instance == null) return;
            bool shouldHide = CasinoModule.IsActive &&
                              (CasinoGamesUI.IsOpen || VegasirCashierUI.IsOpen || HazardorIdolShopUI.IsOpen);

            if (shouldHide)
            {
                if (__instance.m_rootObject != null && __instance.m_rootObject.activeSelf)
                {
                    __instance.m_rootObject.SetActive(false);
                    s_hidHudRoot = true;
                }
                if (__instance.m_hoverName != null) __instance.m_hoverName.text = "";
                if (__instance.m_crosshair != null) __instance.m_crosshair.enabled = false;
            }
            else if (s_hidHudRoot)
            {
                s_hidHudRoot = false;
                bool userHidden = false;
                if (s_userHiddenField != null)
                {
                    try { userHidden = (bool)s_userHiddenField.GetValue(__instance); } catch { }
                }
                if (!userHidden && __instance.m_rootObject != null)
                {
                    __instance.m_rootObject.SetActive(true);
                }
                if (__instance.m_crosshair != null) __instance.m_crosshair.enabled = true;
            }
        }
    }

    [HarmonyPatch(typeof(Minimap), "Update")]
    public static class Patch_Minimap_Update_CasinoHideSmall
    {
        private static bool s_hidSmallMinimap;
        private static readonly FieldInfo s_smallRootField = AccessTools.Field(typeof(Minimap), "m_smallRoot");

        public static void Postfix(Minimap __instance)
        {
            if (__instance == null || s_smallRootField == null) return;
            GameObject smallRoot = s_smallRootField.GetValue(__instance) as GameObject;
            if (smallRoot == null) return;

            bool shouldHide = CasinoModule.IsActive &&
                              (CasinoGamesUI.IsOpen || VegasirCashierUI.IsOpen || HazardorIdolShopUI.IsOpen);

            if (shouldHide)
            {
                if (smallRoot.activeSelf)
                {
                    smallRoot.SetActive(false);
                    s_hidSmallMinimap = true;
                }
            }
            else if (s_hidSmallMinimap)
            {
                s_hidSmallMinimap = false;
                if (__instance.m_mode == Minimap.MapMode.Small)
                {
                    smallRoot.SetActive(true);
                }
            }
        }
    }
}
