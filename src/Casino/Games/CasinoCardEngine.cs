using System;
using System.Collections.Generic;
using UnityEngine;

namespace DvergrCasino
{
    public enum CasinoGameKind
    {
        Roulette = 0,   // 37-pocket European Roulette (0..36)
        Blackjack = 1,  // 6-deck Blackjack «21» vs Dealer
        Poker = 2,      // Classic Texas Hold'em vs AI Dealer & Friends (Shared Pot)
        Dice = 3,       // Dvergr Single Die (1..6)
        Slots = 4       // Personal Mechanical Eitr 3-Reel Slot Machine
    }

    /// <summary>
    /// Card encoding: 0..51 where Rank = card / 4 (0 = 2 .. 12 = Ace), Suit = card % 4 (0=♠, 1=♥, 2=♦, 3=♣).
    /// -1 represents a hidden face-down card.
    /// </summary>
    public static class CasinoCardEngine
    {
        private static readonly string[] RankLabels = new string[13]
        {
            "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"
        };

        private static readonly string[] SuitSymbols = new string[4]
        {
            "♠", "♥", "♦", "♣"
        };

        // Authentic European Roulette Red numbers (18 Red, 18 Black, 0 Green)
        private static readonly HashSet<int> RouletteRedNumbers = new HashSet<int>
        {
            1, 3, 5, 7, 9, 12, 14, 16, 18,
            19, 21, 23, 25, 27, 30, 32, 34, 36
        };

        // European single-zero wheel physical sequence (for authentic animated wheel display)
        public static readonly int[] EuropeanWheelOrder = new int[37]
        {
            0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10,
            5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
        };

        private static readonly System.Random s_rng = new System.Random();

        public static int NextInt(int minInclusive, int maxExclusive)
        {
            lock (s_rng)
            {
                return s_rng.Next(minInclusive, maxExclusive);
            }
        }

        public static float NextFloat()
        {
            lock (s_rng)
            {
                return (float)s_rng.NextDouble();
            }
        }

        public static List<int> BuildShuffledShoe(int deckCount)
        {
            int total = Mathf.Max(1, deckCount) * 52;
            List<int> shoe = new List<int>(total);
            for (int d = 0; d < deckCount; d++)
            {
                for (int c = 0; c < 52; c++)
                {
                    shoe.Add(c);
                }
            }

            lock (s_rng)
            {
                for (int i = shoe.Count - 1; i > 0; i--)
                {
                    int j = s_rng.Next(i + 1);
                    int tmp = shoe[i];
                    shoe[i] = shoe[j];
                    shoe[j] = tmp;
                }
            }
            return shoe;
        }

        public static int CardRank(int card) { return Mathf.Clamp(card / 4, 0, 12); } // 0='2' .. 12='A'
        public static int CardSuit(int card) { return Mathf.Abs(card) % 4; }
        public static bool IsRedSuit(int card) { int s = CardSuit(card); return s == 1 || s == 2; }
        public static string GetRankShortLabel(int rank) { return RankLabels[Mathf.Clamp(rank, 0, 12)]; }
        public static string GetSuitSymbol(int suit) { return SuitSymbols[Mathf.Abs(suit) % 4]; }

        public static int GetEuropeanWheelSectorIndex(int number)
        {
            for (int i = 0; i < EuropeanWheelOrder.Length; i++)
            {
                if (EuropeanWheelOrder[i] == number) return i;
            }
            return 0;
        }

        /// <summary>
        /// Evaluates 2..7 Texas Hold'em cards (works from Pre-Flop all the way to River!),
        /// returning the hand category (0..9), a human-friendly detail suffix (e.g. " (K, K)" or " (A-K)"),
        /// and filling highlightCards with the exact card IDs forming the active combination!
        /// </summary>
        public static int EvaluateHoldemForHelper(List<int> hole2, List<int> board, out string detailSuffix, HashSet<int> highlightCards)
        {
            detailSuffix = "";
            if (highlightCards != null) highlightCards.Clear();

            List<int> all = new List<int>(7);
            if (hole2 != null)
            {
                for (int i = 0; i < hole2.Count; i++) if (hole2[i] >= 0) all.Add(hole2[i]);
            }
            if (board != null)
            {
                for (int i = 0; i < board.Count; i++) if (board[i] >= 0) all.Add(board[i]);
            }

            if (all.Count == 0) return -1;

            if (all.Count < 5)
            {
                // Pre-Flop (2 hole cards)
                if (all.Count >= 2)
                {
                    int r0 = CardRank(all[0]);
                    int r1 = CardRank(all[1]);
                    if (r0 == r1)
                    {
                        if (highlightCards != null) { highlightCards.Add(all[0]); highlightCards.Add(all[1]); }
                        detailSuffix = " (" + RankLabels[r0] + " + " + RankLabels[r1] + ")";
                        return 1; // Pocket Pair!
                    }
                    int hiIdx = (r0 >= r1) ? 0 : 1;
                    int loIdx = 1 - hiIdx;
                    if (highlightCards != null) highlightCards.Add(all[hiIdx]);
                    bool suited = CardSuit(all[0]) == CardSuit(all[1]);
                    detailSuffix = " (" + RankLabels[CardRank(all[hiIdx])] + "–" + RankLabels[CardRank(all[loIdx])] +
                                   (suited ? CasinoLocalization.Loc("$cas_pk_suited_tag") : "") + ")";
                    return 0;
                }
                if (highlightCards != null) highlightCards.Add(all[0]);
                detailSuffix = " (" + RankLabels[CardRank(all[0])] + ")";
                return 0;
            }

            // 5..7 cards: find exact winning 5-card subset
            int bestScore = -1;
            int[] bestFive = new int[5];
            int[] five = new int[5];
            int n = all.Count;

            for (int a = 0; a < n - 4; a++)
            {
                five[0] = all[a];
                for (int b = a + 1; b < n - 3; b++)
                {
                    five[1] = all[b];
                    for (int c = b + 1; c < n - 2; c++)
                    {
                        five[2] = all[c];
                        for (int d = c + 1; d < n - 1; d++)
                        {
                            five[3] = all[d];
                            for (int e = d + 1; e < n; e++)
                            {
                                five[4] = all[e];
                                int sc = ScoreExact5Cards(five);
                                if (sc > bestScore)
                                {
                                    bestScore = sc;
                                    Array.Copy(five, bestFive, 5);
                                }
                            }
                        }
                    }
                }
            }

            int cat = (bestScore >> 20) & 0xF;
            int primaryRank = (bestScore >> 16) & 0xF;
            int secondaryRank = (bestScore >> 12) & 0xF;
            int thirdRank = (bestScore >> 8) & 0xF;
            int fourthRank = (bestScore >> 4) & 0xF;
            int fifthRank = bestScore & 0xF;

            // Highlight only the active combo cards (e.g. the 2 cards of a Pair, 4 cards of Two Pair/Quads, 3 of Trips, all 5 of Straight/Flush/FullHouse)
            int[] rankFreq = new int[13];
            for (int i = 0; i < 5; i++) rankFreq[CardRank(bestFive[i])]++;

            if (highlightCards != null)
            {
                if (cat >= 4) // Straight, Flush, Full House, Straight Flush, Royal Flush
                {
                    if (cat == 7) // Quads: highlight only the 4 of a kind
                    {
                        for (int i = 0; i < 5; i++) if (rankFreq[CardRank(bestFive[i])] == 4) highlightCards.Add(bestFive[i]);
                    }
                    else
                    {
                        for (int i = 0; i < 5; i++) highlightCards.Add(bestFive[i]);
                    }
                }
                else if (cat >= 1) // Pair, Two Pair, Trips
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if (rankFreq[CardRank(bestFive[i])] >= 2) highlightCards.Add(bestFive[i]);
                    }
                }
                else // High Card: highlight highest card
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if (CardRank(bestFive[i]) == primaryRank) highlightCards.Add(bestFive[i]);
                    }
                }
            }

            switch (cat)
            {
                case 0:
                    detailSuffix = string.Format(" ({0}–{1})",
                        RankLabels[Mathf.Clamp(primaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(secondaryRank, 0, 12)]);
                    break;
                case 1:
                    detailSuffix = string.Format(" ({0}+{0}, кикер {1})",
                        RankLabels[Mathf.Clamp(primaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(secondaryRank, 0, 12)]);
                    break;
                case 2:
                    detailSuffix = string.Format(" ({0} & {1}, кикер {2})",
                        RankLabels[Mathf.Clamp(primaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(secondaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(thirdRank, 0, 12)]);
                    break;
                case 3:
                    detailSuffix = string.Format(" (3x {0}, кикер {1})",
                        RankLabels[Mathf.Clamp(primaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(secondaryRank, 0, 12)]);
                    break;
                case 4:
                    detailSuffix = " (→ " + RankLabels[Mathf.Clamp(primaryRank, 0, 12)] + ")";
                    break;
                case 5:
                {
                    string flushSuit = SuitSymbols[CardSuit(bestFive[0])];
                    detailSuffix = string.Format(" ({0}–{1}–{2}–{3}–{4}{5})",
                        RankLabels[Mathf.Clamp(primaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(secondaryRank, 0, 12)],
                        RankLabels[Mathf.Clamp(thirdRank, 0, 12)],
                        RankLabels[Mathf.Clamp(fourthRank, 0, 12)],
                        RankLabels[Mathf.Clamp(fifthRank, 0, 12)],
                        flushSuit);
                    break;
                }
                case 6:
                    detailSuffix = " (3x " + RankLabels[Mathf.Clamp(primaryRank, 0, 12)] + " + 2x " + RankLabels[Mathf.Clamp(secondaryRank, 0, 12)] + ")";
                    break;
                case 7:
                    detailSuffix = " (4x " + RankLabels[Mathf.Clamp(primaryRank, 0, 12)] + ", кикер " + RankLabels[Mathf.Clamp(secondaryRank, 0, 12)] + ")";
                    break;
                case 8:
                    detailSuffix = " (→ " + RankLabels[Mathf.Clamp(primaryRank, 0, 12)] + SuitSymbols[CardSuit(bestFive[0])] + ")";
                    break;
                case 9:
                    detailSuffix = " (10–J–Q–K–A" + SuitSymbols[CardSuit(bestFive[0])] + ")";
                    break;
            }

            return cat;
        }

        public static string FormatCardRich(int card)
        {
            if (card < 0) return "<color=#B8A67E>[ ? ]</color>";
            string r = RankLabels[CardRank(card)];
            string s = SuitSymbols[CardSuit(card)];
            string hex = IsRedSuit(card) ? "#FF5C5C" : "#E8ECF4";
            return string.Format("<color={0}><b>{1}{2}</b></color>", hex, r, s);
        }

        public static string FormatCardPlain(int card)
        {
            if (card < 0) return "??";
            return RankLabels[CardRank(card)] + SuitSymbols[CardSuit(card)];
        }

        // ====================================================================
        // BLACKJACK «21» EVALUATION
        // ====================================================================
        public static int EvaluateBlackjackTotal(List<int> cards, out bool isSoft)
        {
            isSoft = false;
            if (cards == null || cards.Count == 0) return 0;

            int sum = 0;
            int aces = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                int c = cards[i];
                if (c < 0) continue;
                int r = CardRank(c);
                if (r == 12) // Ace
                {
                    sum += 11;
                    aces++;
                }
                else if (r >= 8) // 10, J, Q, K
                {
                    sum += 10;
                }
                else
                {
                    sum += (r + 2);
                }
            }

            while (sum > 21 && aces > 0)
            {
                sum -= 10;
                aces--;
            }

            isSoft = (aces > 0 && sum <= 21);
            return sum;
        }

        public static bool IsNaturalBlackjack(List<int> cards)
        {
            if (cards == null || cards.Count != 2) return false;
            bool soft;
            return EvaluateBlackjackTotal(cards, out soft) == 21;
        }

        public static int BlackjackCardPointValue(int card)
        {
            if (card < 0) return 0;
            int r = CardRank(card);
            if (r == 12) return 11;
            if (r >= 8) return 10;
            return r + 2;
        }

        public static bool CanSplitBlackjackCards(List<int> cards)
        {
            if (cards == null || cards.Count != 2 || cards[0] < 0 || cards[1] < 0) return false;
            return BlackjackCardPointValue(cards[0]) == BlackjackCardPointValue(cards[1]);
        }

        /// <summary>
        /// Evaluates Blackjack «Perfect Pairs» side bet on initial 2 player cards (6-deck shoe).
        /// Returns total return multiplier (including original stake):
        ///   0 = Loss, 6 = Mixed Pair (5:1), 13 = Colored Pair (12:1), 26 = Perfect Suited Pair (25:1).
        /// </summary>
        public static int EvaluateBlackjackPerfectPairMultiplier(int c0, int c1, out string winToken)
        {
            winToken = "";
            if (c0 < 0 || c1 < 0) return 0;
            if (CardRank(c0) != CardRank(c1)) return 0;

            if (CardSuit(c0) == CardSuit(c1))
            {
                winToken = "$cas_bj_side_pp_25";
                return 26;
            }
            if (IsRedSuit(c0) == IsRedSuit(c1))
            {
                winToken = "$cas_bj_side_pp_12";
                return 13;
            }
            winToken = "$cas_bj_side_pp_5";
            return 6;
        }

        /// <summary>
        /// Evaluates Blackjack «21+3» side bet on Player's initial 2 cards + Dealer's face-up card.
        /// Returns total return multiplier (including original stake):
        ///   0 = Loss, 6 = Flush (5:1), 11 = Straight (10:1), 31 = Three of a Kind (30:1),
        ///   41 = Straight Flush (40:1), 101 = Suited Trips (100:1).
        /// </summary>
        public static int EvaluateBlackjack21Plus3Multiplier(int c0, int c1, int dealerUp, out string winToken)
        {
            winToken = "";
            if (c0 < 0 || c1 < 0 || dealerUp < 0) return 0;

            int[] ranks = new int[3] { CardRank(c0), CardRank(c1), CardRank(dealerUp) };
            Array.Sort(ranks); // ranks[0] <= ranks[1] <= ranks[2]

            int s0 = CardSuit(c0);
            int s1 = CardSuit(c1);
            int s2 = CardSuit(dealerUp);
            bool isFlush = (s0 == s1 && s1 == s2);
            bool isTrips = (ranks[0] == ranks[1] && ranks[1] == ranks[2]);

            // Standard consecutive 3-card straight (including Q-K-A) or Wheel A-2-3 (0, 1, 12)
            bool isStraight = ((ranks[2] - ranks[1] == 1) && (ranks[1] - ranks[0] == 1)) ||
                              (ranks[0] == 0 && ranks[1] == 1 && ranks[2] == 12);

            if (isTrips && isFlush)
            {
                winToken = "$cas_bj_side_213_100";
                return 101;
            }
            if (isStraight && isFlush)
            {
                winToken = "$cas_bj_side_213_40";
                return 41;
            }
            if (isTrips)
            {
                winToken = "$cas_bj_side_213_30";
                return 31;
            }
            if (isStraight)
            {
                winToken = "$cas_bj_side_213_10";
                return 11;
            }
            if (isFlush)
            {
                winToken = "$cas_bj_side_213_5";
                return 6;
            }
            return 0;
        }

        // ====================================================================
        // TEXAS HOLD'EM 7-CARD BEST-5 HAND EVALUATOR
        // Returns packed integer score: (Category 0..9 << 20) | Kicker1..5
        // Categories: 0=HighCard, 1=Pair, 2=TwoPair, 3=Trips, 4=Straight,
        //             5=Flush, 6=FullHouse, 7=Quads, 8=StraightFlush, 9=RoyalFlush
        // ====================================================================
        public static int EvaluateHoldem7Cards(List<int> hole2, List<int> board, out int handCategory)
        {
            List<int> all = new List<int>(7);
            if (hole2 != null)
            {
                for (int i = 0; i < hole2.Count; i++) if (hole2[i] >= 0) all.Add(hole2[i]);
            }
            if (board != null)
            {
                for (int i = 0; i < board.Count; i++) if (board[i] >= 0) all.Add(board[i]);
            }

            handCategory = 0;
            if (all.Count < 5)
            {
                // Pre-flop 2-card strength heuristic if needed
                int r0 = all.Count > 0 ? CardRank(all[0]) : 0;
                int r1 = all.Count > 1 ? CardRank(all[1]) : 0;
                if (all.Count >= 2 && r0 == r1)
                {
                    handCategory = 1;
                    return (1 << 20) | (r0 << 16);
                }
                return (Mathf.Max(r0, r1) << 16) | (Mathf.Min(r0, r1) << 12);
            }

            int bestScore = -1;
            int n = all.Count;
            int[] five = new int[5];

            // Evaluate all C(n, 5) combinations (at most C(7,5) = 21 combinations — instant & 100% exact!)
            for (int a = 0; a < n - 4; a++)
            {
                five[0] = all[a];
                for (int b = a + 1; b < n - 3; b++)
                {
                    five[1] = all[b];
                    for (int c = b + 1; c < n - 2; c++)
                    {
                        five[2] = all[c];
                        for (int d = c + 1; d < n - 1; d++)
                        {
                            five[3] = all[d];
                            for (int e = d + 1; e < n; e++)
                            {
                                five[4] = all[e];
                                int sc = ScoreExact5Cards(five);
                                if (sc > bestScore)
                                {
                                    bestScore = sc;
                                }
                            }
                        }
                    }
                }
            }

            handCategory = (bestScore >> 20) & 0xF;
            return bestScore;
        }

        private static int ScoreExact5Cards(int[] five)
        {
            int[] ranks = new int[5];
            int[] rankCounts = new int[13];
            bool isFlush = true;
            int firstSuit = CardSuit(five[0]);

            for (int i = 0; i < 5; i++)
            {
                int r = CardRank(five[i]);
                ranks[i] = r;
                rankCounts[r]++;
                if (CardSuit(five[i]) != firstSuit) isFlush = false;
            }

            Array.Sort(ranks);
            Array.Reverse(ranks); // Descending: ranks[0] >= ranks[1] >= ... >= ranks[4]

            bool isStraight = false;
            int straightHigh = ranks[0];
            if (ranks[0] - ranks[4] == 4 &&
                ranks[0] != ranks[1] && ranks[1] != ranks[2] && ranks[2] != ranks[3] && ranks[3] != ranks[4])
            {
                isStraight = true;
                straightHigh = ranks[0];
            }
            // Wheel straight: A-5-4-3-2 (ranks: 12, 3, 2, 1, 0)
            else if (ranks[0] == 12 && ranks[1] == 3 && ranks[2] == 2 && ranks[3] == 1 && ranks[4] == 0)
            {
                isStraight = true;
                straightHigh = 3; // 5-high straight
            }

            if (isFlush && isStraight)
            {
                int cat = (straightHigh == 12) ? 9 : 8; // Royal Flush vs Straight Flush
                return (cat << 20) | (straightHigh << 16);
            }

            // Group ranks by frequency (4, 3, 2, 1)
            int quadRank = -1, tripRank = -1, pairHigh = -1, pairLow = -1;
            List<int> singles = new List<int>(5);
            for (int r = 12; r >= 0; r--)
            {
                int cnt = rankCounts[r];
                if (cnt == 4) quadRank = r;
                else if (cnt == 3) tripRank = r;
                else if (cnt == 2)
                {
                    if (pairHigh < 0) pairHigh = r;
                    else pairLow = r;
                }
                else if (cnt == 1)
                {
                    singles.Add(r);
                }
            }

            if (quadRank >= 0)
            {
                int k = singles.Count > 0 ? singles[0] : 0;
                return (7 << 20) | (quadRank << 16) | (k << 12);
            }
            if (tripRank >= 0 && pairHigh >= 0)
            {
                return (6 << 20) | (tripRank << 16) | (pairHigh << 12);
            }
            if (isFlush)
            {
                return (5 << 20) | (ranks[0] << 16) | (ranks[1] << 12) | (ranks[2] << 8) | (ranks[3] << 4) | ranks[4];
            }
            if (isStraight)
            {
                return (4 << 20) | (straightHigh << 16);
            }
            if (tripRank >= 0)
            {
                int k0 = singles.Count > 0 ? singles[0] : 0;
                int k1 = singles.Count > 1 ? singles[1] : 0;
                return (3 << 20) | (tripRank << 16) | (k0 << 12) | (k1 << 8);
            }
            if (pairHigh >= 0 && pairLow >= 0)
            {
                int k0 = singles.Count > 0 ? singles[0] : 0;
                return (2 << 20) | (pairHigh << 16) | (pairLow << 12) | (k0 << 8);
            }
            if (pairHigh >= 0)
            {
                int k0 = singles.Count > 0 ? singles[0] : 0;
                int k1 = singles.Count > 1 ? singles[1] : 0;
                int k2 = singles.Count > 2 ? singles[2] : 0;
                return (1 << 20) | (pairHigh << 16) | (k0 << 12) | (k1 << 8) | (k2 << 4);
            }

            return (0 << 20) | (ranks[0] << 16) | (ranks[1] << 12) | (ranks[2] << 8) | (ranks[3] << 4) | ranks[4];
        }

        private static bool HasFourCardStraightDraw(List<int> hole2, List<int> board)
        {
            if (board == null || board.Count == 0 || board.Count >= 5) return false;
            bool[] rankPresent = new bool[14]; // 0..12 (2..A), plus 13 = Ace low
            if (hole2 != null)
            {
                for (int i = 0; i < hole2.Count; i++)
                {
                    if (hole2[i] < 0) continue;
                    int r = CardRank(hole2[i]);
                    rankPresent[r + 1] = true;
                    if (r == 12) rankPresent[0] = true;
                }
            }
            for (int i = 0; i < board.Count; i++)
            {
                if (board[i] < 0) continue;
                int r = CardRank(board[i]);
                rankPresent[r + 1] = true;
                if (r == 12) rankPresent[0] = true;
            }

            for (int start = 0; start <= 9; start++)
            {
                int cnt = 0;
                for (int k = 0; k < 5; k++)
                {
                    if (rankPresent[start + k]) cnt++;
                }
                if (cnt >= 4) return true;
            }
            return false;
        }

        /// <summary>
        /// Rolls the AI Dealer's hidden strategy for this Poker hand:
        ///   0 = Calm Balanced (~65%): natural check/call play, +10..+50 probes, value-bets strong hands
        ///   1 = Occasional Bluff (~11%): plays weak cards with calm +25..+50 probes and rare bold river bluff
        ///   2 = Patient Trap & Call (~24%): prefers check/call, rarely raises without real strength
        /// </summary>
        public static int RollDealerPokerBluffPlan()
        {
            float r = NextFloat();
            if (r < 0.11f) return 1;
            if (r < 0.35f) return 2;
            return 0;
        }

        /// <summary>
        /// Draws an intentional off-suit disconnected trash hand (e.g. 7-2o, 8-3o, 9-4o, 10-2o) directly from the live shoe
        /// without duplicating any card, so when the Dealer executes a Trash Power-Bluff, showdown reveals genuine garbage!
        /// </summary>
        public static bool TryDrawIntentionalTrashHandFromShoe(List<int> shoe, List<int> dstHole)
        {
            if (shoe == null || shoe.Count < 6 || dstHole == null) return false;

            int idxA = -1;
            int idxB = -1;
            // Search from top of shoe downward for two low/medium disconnected off-suit cards
            for (int i = shoe.Count - 1; i >= 0; i--)
            {
                int cA = shoe[i];
                int rA = CardRank(cA); // 0='2' .. 12='A'
                if (rA > 7) continue;  // Max 9-high (ranks 0..7 = '2'..'9')
                idxA = i;
                for (int j = i - 1; j >= 0; j--)
                {
                    int cB = shoe[j];
                    int rB = CardRank(cB);
                    if (rB > 8) continue; // Max 10-high
                    if (rA == rB) continue;
                    if (CardSuit(cA) == CardSuit(cB)) continue;
                    if (Mathf.Abs(rA - rB) < 3) continue; // Disconnected (no easy straight!)
                    idxB = j;
                    break;
                }
                if (idxB >= 0) break;
            }

            if (idxA < 0 || idxB < 0) return false;

            int card1 = shoe[idxA];
            int card2 = shoe[idxB];
            // Remove higher index first so lower index stays valid
            if (idxA > idxB)
            {
                shoe.RemoveAt(idxA);
                shoe.RemoveAt(idxB);
            }
            else
            {
                shoe.RemoveAt(idxB);
                shoe.RemoveAt(idxA);
            }
            dstHole.Add(card1);
            dstHole.Add(card2);
            return true;
        }

        private static int RoundToCleanCasinoBet(int raw, int minFloor, int maxCap)
        {
            int safeCap = Mathf.Max(minFloor, maxCap);
            int v = Mathf.Clamp(raw, minFloor, safeCap);
            int step = v >= 1000000 ? 100000
                     : v >= 100000  ? 10000
                     : v >= 10000   ? 1000
                     : v >= 1000    ? 100
                     : v >= 200     ? 25
                     : v >= 50      ? 10 : 5;
            long rounded = (((long)v + step / 2) / step) * step;
            return (int)Math.Min(safeCap, Math.Max(minFloor, rounded));
        }

        public static int DecideDealerHoldemAction(List<int> dealerHole, List<int> board, int toCall, int baseUnit, int raisesThisStreet)
        {
            int dummyRaise;
            return DecideDealerHoldemActionWithSizing(dealerHole, board, toCall, Mathf.Max(20, baseUnit * 2), raisesThisStreet, 0, 10000000, out dummyRaise);
        }

        /// <summary>
        /// 100% Zero-Knowledge, Stateless, Mathematically Unexploitable Texas Hold'em AI Dealer:
        /// - STRICT FAIRNESS: Evaluates ONLY dealerHole (2 cards) and board (0..5 public cards). Never sees any opponent's cards or shoe!
        /// - STATELESS: Zero memory of past hands.
        /// - PROPORTIONAL POT SIZING: Normal raises ~25–50% of current pot, confident raises ~60–100% of pot (capped by player's remaining stack).
        /// - GTO MDF + POT-ODDS DEFENSE: Never folds pre-flop or post-flop to cheap steals relative to pot; defends pairs, draws & Ace/King-high bluff-catchers so blind raise spamming is strictly negative-EV.
        /// Returns 0 = Fold, 1 = Check/Call, 2 = Raise (with chosenRaiseDelta > 0).
        /// </summary>
        public static int DecideDealerHoldemActionWithSizing(
            List<int> dealerHole,
            List<int> board,
            int toCall,
            int sharedPot,
            int raisesThisStreet,
            int bluffPlan,
            int maxBetLimit,
            out int chosenRaiseDelta)
        {
            int bCount = (board != null) ? board.Count : 0;
            bool isPreFlop = (bCount == 0);

            int potRef = Mathf.Max(20, sharedPot);
            int potCeiling = isPreFlop
                ? Mathf.Max(50, (int)Math.Min(10000000L, (long)Math.Round(potRef * 0.85)))
                : Mathf.Max(100, potRef);
            int streetCap = Mathf.Clamp(Mathf.Min(potCeiling, Mathf.Max(10, maxBetLimit)), 10, Mathf.Max(10, maxBetLimit));

            int rawLight = (int)Math.Min(streetCap, Math.Max(10L, (long)Math.Round(potRef * (0.25f + NextFloat() * 0.13f))));
            int rawStd   = (int)Math.Min(streetCap, Math.Max(10L, (long)Math.Round(potRef * (0.38f + NextFloat() * 0.15f))));
            int rawHeavy = (int)Math.Min(streetCap, Math.Max(25L, (long)Math.Round(potRef * (0.62f + NextFloat() * 0.36f))));

            int lightRaise = RoundToCleanCasinoBet(rawLight, 10, streetCap);
            int stdRaise   = RoundToCleanCasinoBet(Mathf.Max(lightRaise, rawStd), lightRaise, streetCap);
            int heavyRaise = RoundToCleanCasinoBet(Mathf.Max(stdRaise, rawHeavy), stdRaise, streetCap);
            chosenRaiseDelta = lightRaise;

            if (dealerHole == null || dealerHole.Count < 2) return 1;

            int madeCat;
            bool hasFlushDraw, hasStraightDraw, hasOvercards, scaryBoard;
            float percentile = EvaluateDealerHandPercentileZeroKnowledge(
                dealerHole, board, out madeCat, out hasFlushDraw, out hasStraightDraw, out hasOvercards, out scaryBoard);

            int handSeed = (dealerHole[0] * 41 + dealerHole[1] * 83) % 100;
            float handAggro = (handSeed / 100f) * 0.55f + NextFloat() * 0.45f;
            float roll = NextFloat();
            bool hasSemiBluffEquity = (bCount < 5) && (hasFlushDraw || hasStraightDraw || hasOvercards);

            // CASE 1: Checked to AI Dealer (toCall == 0)
            if (toCall <= 0)
            {
                if (raisesThisStreet >= 2) return 1;

                // Occasional pre-planned light probe bluff when holding weak cards (~11% plan)
                if (bluffPlan == 1 && percentile < 0.45f)
                {
                    float bluffFreq = isPreFlop ? 0.18f : 0.42f;
                    if (raisesThisStreet == 0 && roll < bluffFreq)
                    {
                        bool boldRiverBluff = (!isPreFlop && bCount >= 4 && NextFloat() < 0.18f);
                        chosenRaiseDelta = boldRiverBluff ? heavyRaise : lightRaise;
                        return 2;
                    }
                    return 1;
                }

                // Monster hand (Two Pair, Trips, Straight, Flush+ or QQ..AA/AK pre-flop -> percentile >= 0.86f)
                if (percentile >= 0.86f)
                {
                    if (bCount > 0 && bCount < 5 && (bluffPlan == 2 || roll < 0.24f) && NextFloat() < 0.50f)
                    {
                        return 1; // Slow-play trap check
                    }
                    chosenRaiseDelta = (!isPreFlop && NextFloat() < 0.65f) ? heavyRaise : stdRaise;
                    return 2;
                }

                // Strong Top Pair / Overpair / Strong Broadway (percentile 0.72..0.85)
                if (percentile >= 0.72f)
                {
                    if (bluffPlan == 2 && bCount < 5 && roll < 0.42f) return 1;
                    if (raisesThisStreet == 0 && roll < 0.60f)
                    {
                        chosenRaiseDelta = (NextFloat() < 0.55f) ? lightRaise : stdRaise;
                        return 2;
                    }
                    return 1;
                }

                // Medium pair / solid pocket pair (percentile 0.54..0.71): mostly checks, light ~25% value/protection bet
                if (percentile >= 0.54f)
                {
                    if (raisesThisStreet == 0 && roll < 0.25f)
                    {
                        chosenRaiseDelta = lightRaise;
                        return 2;
                    }
                    return 1;
                }

                // Semi-bluff with flush/straight draw (~18% calm probe)
                if (hasSemiBluffEquity && raisesThisStreet == 0)
                {
                    float semiChance = (hasFlushDraw || hasStraightDraw) ? 0.20f : 0.09f;
                    if (handAggro > 0.48f && roll < semiChance)
                    {
                        chosenRaiseDelta = lightRaise;
                        return 2;
                    }
                }

                // Rare light post-flop probe bluff on air (~9%)
                if (!isPreFlop && raisesThisStreet == 0)
                {
                    float pureBluffChance = scaryBoard ? 0.12f : 0.07f;
                    if (handAggro > 0.60f && roll < pureBluffChance)
                    {
                        chosenRaiseDelta = lightRaise;
                        return 2;
                    }
                }

                return 1; // Check
            }

            // CASE 2: Facing a player Bet or Raise (toCall > 0) — GTO MDF + Pot-Odds Defense!
            long potBeforeBet = Math.Max(20L, (long)sharedPot - toCall);
            double betFracOfPot = (double)toCall / (double)potBeforeBet;
            bool facingLargeBet = (betFracOfPot > 1.15) || (raisesThisStreet >= 2);

            // Monster hands (Two Pair+ post-flop or JJ+/AK pre-flop): value re-raise or trap-call!
            if (percentile >= 0.86f)
            {
                if (!facingLargeBet && raisesThisStreet < 2 && roll < 0.68f)
                {
                    chosenRaiseDelta = (!isPreFlop && NextFloat() < 0.65f) ? heavyRaise : stdRaise;
                    return 2;
                }
                if (raisesThisStreet < 2 && percentile >= 0.93f && roll < 0.55f)
                {
                    chosenRaiseDelta = stdRaise;
                    return 2;
                }
                return 1; // Always at least call!
            }

            // Strong Top Pair / Overpair / Strong Pre-Flop hands (percentile >= 0.73f): always defend, occasional moderate re-raise
            if (percentile >= 0.73f)
            {
                if (!facingLargeBet && raisesThisStreet <= 1 && betFracOfPot <= 0.80 && roll < 0.24f)
                {
                    chosenRaiseDelta = (NextFloat() < 0.60f) ? lightRaise : stdRaise;
                    return 2;
                }
                return 1;
            }

            // Strong Flop/Turn Draws: always defend reasonable bets, occasional semi-bluff check-raise against small bets
            if (!isPreFlop && (hasFlushDraw || hasStraightDraw) && bCount < 5)
            {
                if (!facingLargeBet && raisesThisStreet <= 1 && betFracOfPot <= 0.60 && handAggro > 0.65f && roll < 0.14f)
                {
                    chosenRaiseDelta = lightRaise;
                    return 2;
                }
            }

            // Exact GTO MDF & Pot-Odds Fold Cutoff: makes blind raise spamming mathematically negative-EV at all stakes!
            float foldCutoff = ComputeGtoFoldPercentileCutoff(isPreFlop, bCount, toCall, potBeforeBet, raisesThisStreet, false);
            float jitter = (NextFloat() - 0.5f) * 0.06f;
            return (percentile >= Mathf.Clamp01(foldCutoff + jitter)) ? 1 : 0;
        }

        /// <summary>
        /// Computes the Dealer's honest hand strength percentile (0.01 .. 0.99) using STRICTLY the Dealer's own 2 hole cards
        /// and the public community cards on the board (100% zero knowledge of opponent cards or remaining shoe!).
        /// </summary>
        private static float EvaluateDealerHandPercentileZeroKnowledge(
            List<int> dealerHole,
            List<int> board,
            out int madeCat,
            out bool hasFlushDraw,
            out bool hasStraightDraw,
            out bool hasOvercards,
            out bool scaryBoard)
        {
            madeCat = 0;
            hasFlushDraw = false;
            hasStraightDraw = false;
            hasOvercards = false;
            scaryBoard = false;

            int bCount = (board != null) ? board.Count : 0;
            int r0 = CardRank(dealerHole[0]);
            int r1 = CardRank(dealerHole[1]);
            bool suited = CardSuit(dealerHole[0]) == CardSuit(dealerHole[1]);
            int high = Mathf.Max(r0, r1);
            int low = Mathf.Min(r0, r1);

            if (bCount == 0)
            {
                // Pre-Flop Heads-Up Hold'em Percentile (0.02 .. 0.99)
                if (r0 == r1)
                {
                    madeCat = 1;
                    if (r0 >= 8) return 0.90f + (r0 - 8) * 0.022f; // TT=0.90 .. AA=0.99
                    return 0.72f + r0 * 0.022f;                    // 22=0.72 .. 99=0.87
                }

                int gap = high - low;
                hasOvercards = (high >= 10 && low >= 8);

                // Premium Broadways (AK, AQ, AJ, KQ)
                if (high == 12 && low >= 10) return suited ? (0.90f + (low - 10) * 0.03f) : (0.85f + (low - 10) * 0.03f);
                if (high == 12 && low >= 8)  return suited ? (0.80f + (low - 8) * 0.03f)  : (0.72f + (low - 8) * 0.03f);
                if (high == 11 && low == 10) return suited ? 0.84f : 0.77f;
                if (high >= 10 && low >= 8)  return suited ? (0.72f + (high - 10) * 0.03f) : (0.64f + (high - 10) * 0.03f);

                // All other Aces (A2..A9)
                if (high == 12) return suited ? (0.60f + low * 0.016f) : (0.48f + low * 0.018f);

                // Kings & Queens
                if (high == 11)
                {
                    if (suited) return 0.50f + low * 0.018f;
                    return (low >= 4) ? (0.36f + (low - 4) * 0.038f) : (0.20f + low * 0.035f);
                }
                if (high == 10)
                {
                    if (suited) return 0.44f + low * 0.018f;
                    return (low >= 5) ? (0.33f + (low - 5) * 0.042f) : (0.17f + low * 0.030f);
                }

                // Suited connectors & 1-2 gappers (54s..T9s, 64s..T8s)
                if (suited && gap <= 2 && low >= 2) return 0.46f + high * 0.020f;
                if (suited && gap == 3 && low >= 3) return 0.36f + high * 0.018f;

                // Offsuit connectors & 1-gappers (65o..T9o, 86o..J9o)
                if (gap == 1 && low >= 3) return 0.34f + high * 0.022f;
                if (gap == 2 && low >= 5) return 0.30f + high * 0.020f;

                // Remaining weak suited or disconnected low offsuit trash (72o, 83o, 92o -> 0.02..0.14)
                float raw = 0.03f + high * 0.016f + low * 0.014f + (suited ? 0.14f : 0f) - Mathf.Max(0, gap - 2) * 0.022f;
                return Mathf.Clamp(raw, 0.02f, 0.45f);
            }

            // Post-Flop Evaluation (Flop / Turn / River)
            EvaluateHoldem7Cards(dealerHole, board, out madeCat);

            int maxBoardRank = 0;
            int[] suitCnt = new int[4];
            int[] boardSuitCnt = new int[4];
            int[] boardRankCnt = new int[13];
            suitCnt[CardSuit(dealerHole[0])]++;
            suitCnt[CardSuit(dealerHole[1])]++;

            for (int i = 0; i < bCount; i++)
            {
                int br = CardRank(board[i]);
                int bs = CardSuit(board[i]);
                if (br > maxBoardRank) maxBoardRank = br;
                suitCnt[bs]++;
                boardSuitCnt[bs]++;
                boardRankCnt[br]++;
            }

            for (int s = 0; s < 4; s++)
            {
                if (bCount < 5 && suitCnt[s] >= 4) hasFlushDraw = true;
                if (boardSuitCnt[s] >= 3) scaryBoard = true;
            }
            int boardPairs = 0;
            for (int r = 0; r < 13; r++)
            {
                if (boardRankCnt[r] >= 2) { scaryBoard = true; boardPairs++; }
            }

            hasStraightDraw = (bCount < 5) && HasFourCardStraightDraw(dealerHole, board);
            hasOvercards = (low > maxBoardRank) || (high == 12 && low >= 9);

            if (madeCat >= 3) return 0.95f;
            if (madeCat == 2)
            {
                bool twoBoardPairsOnly = (boardPairs >= 2 && r0 != r1 && boardRankCnt[r0] == 0 && boardRankCnt[r1] == 0);
                if (!twoBoardPairsOnly) return (boardPairs >= 1 && r0 != r1 && (boardRankCnt[r0] == 0 || boardRankCnt[r1] == 0)) ? 0.88f : 0.89f;
            }
            if (madeCat == 1)
            {
                bool holePairsBoard = (boardRankCnt[r0] >= 1) || (boardRankCnt[r1] >= 1) || (r0 == r1);
                if (holePairsBoard)
                {
                    int pairRank = (r0 == r1) ? r0 : (boardRankCnt[r0] >= 1 ? r0 : r1);
                    if (pairRank >= maxBoardRank) return Mathf.Clamp(0.74f + high * 0.010f, 0.74f, 0.86f);
                    if (pairRank >= maxBoardRank - 3) return Mathf.Clamp(0.59f + pairRank * 0.011f, 0.59f, 0.72f);
                    return Mathf.Clamp(0.51f + pairRank * 0.008f, 0.51f, 0.59f);
                }
            }

            // Unpaired hand (or board-only pair): evaluate draws & Ace/King-high MDF bluff-catchers!
            if (bCount < 5)
            {
                if (hasFlushDraw && hasStraightDraw) return 0.72f;
                if (hasFlushDraw) return 0.63f;
                if (hasStraightDraw) return 0.55f;
            }

            float drawBump = (bCount < 5 && hasOvercards) ? 0.05f : 0f;
            if (high == 12) return Mathf.Clamp(0.38f + low * 0.011f + drawBump, 0.38f, 0.52f); // Ace-high bluff-catcher
            if (high == 11) return Mathf.Clamp(0.25f + low * 0.010f + drawBump, 0.25f, 0.39f); // King-high light bluff-catcher
            if (hasOvercards && bCount < 5) return 0.28f;
            if (high >= 9) return 0.14f + (high - 9) * 0.04f;
            return Mathf.Clamp(0.02f + high * 0.013f, 0.02f, 0.13f);
        }

        private static float ComputeGtoFoldPercentileCutoff(
            bool isPreFlop, int boardCount, int toCall, long potBeforeBet, int raisesThisStreet, bool isAllIn)
        {
            if (toCall <= 0) return 0f;
            long safePot = Math.Max(20L, potBeforeBet);
            double betFrac = (double)toCall / (double)safePot;
            double mdfFold = (double)toCall / (double)(safePot + toCall); // 1 - MDF = B / (P + B)

            if (isPreFlop)
            {
                // Getting >= ~2.5:1 pot odds pre-flop (e.g. small raise into big ante, or min-raise): 0% fold!
                if (betFrac <= 0.65 && raisesThisStreet <= 1) return 0.0f;

                if (!isAllIn && betFrac <= 5.0)
                {
                    float pfCut = (float)(mdfFold * 0.22);
                    if (raisesThisStreet >= 2) pfCut += 0.10f; // 4-bet pressure
                    return Mathf.Clamp(pfCut, 0.0f, 0.24f);    // Defends ~84–88% vs normal 1st pre-flop raise!
                }

                // Huge pre-flop overbet or All-In shove: smoothly caps at 0.42 so Dealer still calls top ~58% of hands!
                float overCut = 0.16f + Mathf.Log10((float)Math.Max(1.0, betFrac)) * 0.11f;
                return Mathf.Clamp(overCut, 0.16f, 0.42f);
            }

            // Post-Flop (Flop / Turn / River):
            // Micro-bet relative to pot (<= 12% pot): virtually 0% fold so huge pots can never be stolen cheaply!
            if (betFrac <= 0.12) return 0.02f;

            float maxPostFlopFold = (boardCount <= 3) ? 0.45f : ((boardCount == 4) ? 0.48f : 0.50f);
            float postCut = (float)(mdfFold * 0.78);
            if (raisesThisStreet >= 2) postCut += 0.06f;
            return Mathf.Clamp(postCut, 0.04f, maxPostFlopFold);
        }

        // ====================================================================
        // EUROPEAN ROULETTE (0..36) BET EVALUATION
        // Bet codes:
        //   0..36 = Straight Up number 0..36 (pays 35:1 => 36x return)
        //   100 = Red (1:1 => 2x),    101 = Black (1:1 => 2x)
        //   102 = Even (1:1 => 2x),   103 = Odd (1:1 => 2x)
        //   104 = 1..18 (1:1 => 2x),  105 = 19..36 (1:1 => 2x)
        //   106 = 1st 12 (2:1 => 3x), 107 = 2nd 12 (2:1 => 3x), 108 = 3rd 12 (2:1 => 3x)
        //   109 = Col 1 (2:1 => 3x),  110 = Col 2 (2:1 => 3x),  111 = Col 3 (2:1 => 3x)
        // ====================================================================
        public static bool IsRouletteRed(int number)
        {
            return RouletteRedNumbers.Contains(number);
        }

        /// <summary>
        /// 100% Zero-Knowledge, Pot-Odds & GTO MDF AI Dealer response when facing an All-In shove:
        /// Never sees opponent hole cards; never folds big pots to tiny short-stack All-Ins;
        /// calls wide enough against massive overbet shoves so blind All-In spamming is heavily negative-EV!
        /// </summary>
        public static bool DecideDealerCallAllIn(List<int> dealerHole, List<int> board, int dealerToCall, int potBeforeCall)
        {
            if (dealerToCall <= 0) return true;
            if (dealerHole == null || dealerHole.Count < 2) return false;

            int bCount = (board != null) ? board.Count : 0;
            int madeCat;
            bool hasFlushDraw, hasStraightDraw, hasOvercards, scaryBoard;
            float percentile = EvaluateDealerHandPercentileZeroKnowledge(
                dealerHole, board, out madeCat, out hasFlushDraw, out hasStraightDraw, out hasOvercards, out scaryBoard);

            long safePotBefore = Math.Max(20L, (long)potBeforeCall);
            float foldCutoff = ComputeGtoFoldPercentileCutoff(bCount == 0, bCount, dealerToCall, safePotBefore, 1, true);
            float jitter = (NextFloat() - 0.5f) * 0.06f;
            return percentile >= Mathf.Clamp01(foldCutoff + jitter);
        }

        public static string GetRouletteColorLabel(int number)
        {
            if (number == 0) return CasinoLocalization.Loc("$cas_roul_color_green");
            return CasinoLocalization.Loc(IsRouletteRed(number) ? "$cas_roul_color_red" : "$cas_roul_color_black");
        }

        public static int CalculateRouletteTotalReturn(int winningNumber, int betCode, int betAmount)
        {
            if (betAmount <= 0) return 0;
            if (betCode >= 0 && betCode <= 36)
            {
                return (winningNumber == betCode) ? betAmount * 36 : 0;
            }
            if (winningNumber == 0) return 0; // 0 sweeps outside bets in standard European Roulette (97.3% RTP)

            switch (betCode)
            {
                case 100: return IsRouletteRed(winningNumber) ? betAmount * 2 : 0;
                case 101: return !IsRouletteRed(winningNumber) ? betAmount * 2 : 0;
                case 102: return (winningNumber % 2 == 0) ? betAmount * 2 : 0;
                case 103: return (winningNumber % 2 == 1) ? betAmount * 2 : 0;
                case 104: return (winningNumber >= 1 && winningNumber <= 18) ? betAmount * 2 : 0;
                case 105: return (winningNumber >= 19 && winningNumber <= 36) ? betAmount * 2 : 0;
                case 106: return (winningNumber >= 1 && winningNumber <= 12) ? betAmount * 3 : 0;
                case 107: return (winningNumber >= 13 && winningNumber <= 24) ? betAmount * 3 : 0;
                case 108: return (winningNumber >= 25 && winningNumber <= 36) ? betAmount * 3 : 0;
                case 109: return (winningNumber % 3 == 1) ? betAmount * 3 : 0;
                case 110: return (winningNumber % 3 == 2) ? betAmount * 3 : 0;
                case 111: return (winningNumber % 3 == 0) ? betAmount * 3 : 0;
                default: return 0;
            }
        }

        // ====================================================================
        // DVERGR DICE (1..6) BET EVALUATION
        // Bet codes:
        //   1..6 = Exact face 1..6 (true casino 4.8:1 => total return Floor(bet * 5.8f), min 5x)
        //   10 = Low 1..3 (1:1 with 5% house commission on profit >= 20)
        //   11 = High 4..6
        //   12 = Odd 1,3,5
        //   13 = Even 2,4,6
        // ====================================================================
        public static int CalculateDiceTotalReturn(int rolledFace1To6, int betCode, int betAmount)
        {
            if (betAmount <= 0 || rolledFace1To6 < 1 || rolledFace1To6 > 6) return 0;

            if (betCode >= 1 && betCode <= 6)
            {
                if (rolledFace1To6 != betCode) return 0;
                return Mathf.Max(betAmount * 5, Mathf.FloorToInt(betAmount * 5.8f)); // ~96.67% RTP
            }

            bool won = false;
            switch (betCode)
            {
                case 10: won = (rolledFace1To6 <= 3); break;
                case 11: won = (rolledFace1To6 >= 4); break;
                case 12: won = (rolledFace1To6 % 2 == 1); break;
                case 13: won = (rolledFace1To6 % 2 == 0); break;
            }
            if (!won) return 0;

            int profit = betAmount - (betAmount / 25); // Subtle 4% casino edge on >=25 chip bets (98% RTP)
            return betAmount + profit;
        }

        // ====================================================================
        // EITR MECHANICAL 3-REEL SLOTS (~98.7% RTP — GENEROUS PLAYER-FRIENDLY ODDS)
        // 100 stops per reel (1,000,000 combinations):
        //   0 = Mead Horn      (weight 22, 3x = 3x,   any two 0s = 2x)
        //   1 = Gold Coin      (weight 23, 3x = 6x)
        //   2 = Eitr Crystal   (weight 18, 3x = 15x)
        //   3 = Dvergr Hammer  (weight 15, 3x = 30x)
        //   4 = Forsaken Crown (weight 12, 3x = 60x,  any two 4s = 2x)
        //   5 = 777 ODIN RUNE  (weight 10, 3x = 150x [exact 1 in 1,000!], any two 5s = 5x)
        // ====================================================================
        private static readonly int[] SlotReelStrip = new int[100]
        {
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,
            2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,
            3,3,3,3,3,3,3,3,3,3,3,3,3,3,3,
            4,4,4,4,4,4,4,4,4,4,4,4,
            5,5,5,5,5,5,5,5,5,5
        };

        public static readonly string[] SlotSymbolLabels = new string[6]
        {
            "MEAD", "COIN", "EITR", "HAMMER", "CROWN", "777"
        };

        public static readonly string[] SlotSymbolIconsRich = new string[6]
        {
            "<color=#E0A458><b>[ МЕД ]</b></color>",
            "<color=#FFD740><b>[ МОНЕТА ]</b></color>",
            "<color=#4CE8C0><b>[ ЭЙТР ]</b></color>",
            "<color=#8AB4F8><b>[ МОЛОТ ]</b></color>",
            "<color=#E066FF><b>[ КОРОНА ]</b></color>",
            "<color=#FF3B3B><b>★ 777 ★</b></color>"
        };

        public static int SpinSingleSlotReel()
        {
            return SlotReelStrip[NextInt(0, SlotReelStrip.Length)];
        }

        public static int EvaluateSlotReturn(int r0, int r1, int r2, int betAmount)
        {
            if (betAmount <= 0) return 0;

            if (r0 == r1 && r1 == r2)
            {
                switch (r0)
                {
                    case 0: return betAmount * 3;
                    case 1: return betAmount * 6;
                    case 2: return betAmount * 15;
                    case 3: return betAmount * 30;
                    case 4: return betAmount * 60;
                    case 5: return betAmount * 150;
                }
            }

            int count7 = (r0 == 5 ? 1 : 0) + (r1 == 5 ? 1 : 0) + (r2 == 5 ? 1 : 0);
            if (count7 == 2) return betAmount * 5;

            int countCrown = (r0 == 4 ? 1 : 0) + (r1 == 4 ? 1 : 0) + (r2 == 4 ? 1 : 0);
            if (countCrown == 2) return betAmount * 2;

            int countMead = (r0 == 0 ? 1 : 0) + (r1 == 0 ? 1 : 0) + (r2 == 0 ? 1 : 0);
            if (countMead == 2) return betAmount * 2;

            return 0;
        }
    }
}
