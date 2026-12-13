using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Deterministic geometry constants and pure rect solver for the Plant Picker UI.
    /// Shared by MainMenuController and batchmode layout verification (16:9 and 20:9, matchWidthOrHeight = 1).
    /// Selected cards use scale 1.0 (no enlargement) and inner glow so selected rects never exceed normal rects.
    /// </summary>
    public static class PlantPickerLayout
    {
        public const float BoardWidth = 1300f;
        public const float BoardHeight = 920f;

        // Content area inside board (leaves dedicated StatsBar between buttons and cards)
        public const float ContentAnchorMinX = 0.04f;
        public const float ContentAnchorMaxX = 0.96f;
        public const float ContentAnchorMinY = 0.31f;
        public const float ContentAnchorMaxY = 0.92f;

        // Stats detail strip inside board (between bottom action buttons and PickerContent)
        public const float StatsAnchorMinX = 0.04f;
        public const float StatsAnchorMaxX = 0.96f;
        public const float StatsAnchorMinY = 0.15f;
        public const float StatsAnchorMaxY = 0.30f;

        // Bottom action buttons band inside board
        public const float BottomButtonsY = 32f;
        public const float BottomButtonsHeight = 90f;

        public const float SelectedCardScale = 1.0f;

        // Pair mode (3-5, 3-6): 2 labeled rows
        public const float PairHeaderHeight = 36f;
        public const float PairHeaderToRowSpacing = 8f;
        public const float PairCardWidth = 160f;
        public const float PairCardHeight = 198f;
        public const float PairRowHeight = 204f;
        public const float PairCardSpacingX = 24f;
        public const float PairInterGroupGap = 22f;

        // Single-pick grid mode (1-6, 5-5, 5-6)
        public const float GridCardWidth = 204f;
        public const float GridCardHeight = 252f;
        public const float GridSpacingX = 40f;
        public const float GridSpacingY = 22f;

        public static Vector2 GridCardSize(int count) => count <= 3
            ? new Vector2(310f, 390f)
            : new Vector2(GridCardWidth, GridCardHeight);

        public struct NamedRect
        {
            public string Name;
            public Rect Rect;
        }

        public static Rect GetBoardRect(float canvasWidth, float canvasHeight)
        {
            return new Rect(
                (canvasWidth - BoardWidth) * 0.5f,
                (canvasHeight - BoardHeight) * 0.5f,
                BoardWidth,
                BoardHeight);
        }

        public static bool ShowStats(int map, int stage) => map != 1 || stage != 6;
        public static float ContentBottom(bool showStats) => showStats ? ContentAnchorMinY : StatsAnchorMinY;

        public static Rect GetContentRect(Rect boardRect, bool showStats = true)
        {
            float x = boardRect.x + boardRect.width * ContentAnchorMinX;
            float w = boardRect.width * (ContentAnchorMaxX - ContentAnchorMinX);
            float y = boardRect.y + boardRect.height * ContentBottom(showStats);
            float h = boardRect.height * (ContentAnchorMaxY - ContentBottom(showStats));
            return new Rect(x, y, w, h);
        }

        public static Rect GetStatsPanelRect(Rect boardRect)
        {
            float x = boardRect.x + boardRect.width * StatsAnchorMinX;
            float w = boardRect.width * (StatsAnchorMaxX - StatsAnchorMinX);
            float y = boardRect.y + boardRect.height * StatsAnchorMinY;
            float h = boardRect.height * (StatsAnchorMaxY - StatsAnchorMinY);
            return new Rect(x, y, w, h);
        }

        public static Rect GetBottomButtonsBandRect(Rect boardRect)
        {
            float x = boardRect.x + boardRect.width * StatsAnchorMinX;
            float w = boardRect.width * (StatsAnchorMaxX - StatsAnchorMinX);
            return new Rect(x, boardRect.y + BottomButtonsY, w, BottomButtonsHeight);
        }

        /// <summary>
        /// Computes all header and card rects in canvas space (Y-up, origin bottom-left) for Pair stages (e.g. 3-5: 4 + 2).
        /// </summary>
        public static List<NamedRect> ComputePairLayout(
            float canvasWidth,
            float canvasHeight,
            int straightCount,
            int lobCount,
            int selectedStraightIndex = -1,
            int selectedLobIndex = -1)
        {
            var result = new List<NamedRect>();
            Rect board = GetBoardRect(canvasWidth, canvasHeight);
            Rect content = GetContentRect(board);

            // Total vertical stack height inside VerticalLayoutGroup (MiddleCenter)
            // Elements: Header1 (42), spacing (10), Row1 (240), spacing (10), Spacer (18), spacing (10), Header2 (42), spacing (10), Row2 (240)
            // Total gap between Row1 and Header2 = PairInterGroupGap + 2 * PairHeaderToRowSpacing? No:
            // In MainMenuController, VerticalLayoutGroup spacing = PairHeaderToRowSpacing (10),
            // and Spacer has preferredHeight = PairInterGroupGap - PairHeaderToRowSpacing (18), so visual gap Row1->Header2 = 10+18+10 = 38px.
            float spacerH = Mathf.Max(0f, PairInterGroupGap - PairHeaderToRowSpacing);
            float totalH = PairHeaderHeight + PairHeaderToRowSpacing + PairRowHeight
                + PairHeaderToRowSpacing + spacerH + PairHeaderToRowSpacing
                + PairHeaderHeight + PairHeaderToRowSpacing + PairRowHeight;

            float topY = content.center.y + totalH * 0.5f;

            // Row 1 Header
            float h1Bottom = topY - PairHeaderHeight;
            result.Add(new NamedRect
            {
                Name = "Header_Straight",
                Rect = new Rect(content.x, h1Bottom, content.width, PairHeaderHeight)
            });

            // Row 1 Cards
            float r1Top = h1Bottom - PairHeaderToRowSpacing;
            float r1CenterY = r1Top - PairRowHeight * 0.5f;
            AddCenteredCardRow(result, "Straight", straightCount, content.center.x, r1CenterY, PairCardWidth, PairCardHeight, PairCardSpacingX, selectedStraightIndex);

            // Row 2 Header
            float r1Bottom = r1Top - PairRowHeight;
            float h2Top = r1Bottom - PairHeaderToRowSpacing - spacerH - PairHeaderToRowSpacing;
            float h2Bottom = h2Top - PairHeaderHeight;
            result.Add(new NamedRect
            {
                Name = "Header_Lob",
                Rect = new Rect(content.x, h2Bottom, content.width, PairHeaderHeight)
            });

            // Row 2 Cards
            float r2Top = h2Bottom - PairHeaderToRowSpacing;
            float r2CenterY = r2Top - PairRowHeight * 0.5f;
            AddCenteredCardRow(result, "Lob", lobCount, content.center.x, r2CenterY, PairCardWidth, PairCardHeight, PairCardSpacingX, selectedLobIndex);

            return result;
        }

        /// <summary>
        /// Computes all card rects in canvas space (Y-up) for Grid stages (e.g. 5-5: 8 cards in 4x2).
        /// </summary>
        public static List<NamedRect> ComputeGridLayout(
            float canvasWidth,
            float canvasHeight,
            int cardCount,
            int selectedIndex = -1,
            bool showStats = true)
        {
            var result = new List<NamedRect>();
            Rect board = GetBoardRect(canvasWidth, canvasHeight);
            Rect content = GetContentRect(board, showStats);

            int cols = cardCount <= 3 ? Mathf.Max(1, cardCount) : 4;
            int rows = Mathf.CeilToInt((float)cardCount / cols);

            var card = GridCardSize(cardCount);
            float gridW = cols * card.x + (cols - 1) * GridSpacingX;
            float gridH = rows * card.y + (rows - 1) * GridSpacingY;

            float startX = content.center.x - gridW * 0.5f;
            float topY = content.center.y + gridH * 0.5f;

            for (int i = 0; i < cardCount; i++)
            {
                int r = i / cols;
                int c = i % cols;
                float cx = startX + c * (card.x + GridSpacingX) + card.x * 0.5f;
                float cy = topY - r * (card.y + GridSpacingY) - card.y * 0.5f;
                float scale = (i == selectedIndex) ? SelectedCardScale : 1.0f;
                float w = card.x * scale;
                float h = card.y * scale;
                result.Add(new NamedRect
                {
                    Name = $"GridCard_{i}{(i == selectedIndex ? "_SEL" : "")}",
                    Rect = new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h)
                });
            }

            return result;
        }

        private static void AddCenteredCardRow(
            List<NamedRect> target,
            string prefix,
            int count,
            float centerX,
            float centerY,
            float cardW,
            float cardH,
            float spacingX,
            int selectedIndex)
        {
            if (count <= 0) return;
            float rowW = count * cardW + (count - 1) * spacingX;
            float startX = centerX - rowW * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float cx = startX + i * (cardW + spacingX) + cardW * 0.5f;
                float scale = (i == selectedIndex) ? SelectedCardScale : 1.0f;
                float w = cardW * scale;
                float h = cardH * scale;
                target.Add(new NamedRect
                {
                    Name = $"{prefix}_{i}{(i == selectedIndex ? "_SEL" : "")}",
                    Rect = new Rect(cx - w * 0.5f, centerY - h * 0.5f, w, h)
                });
            }
        }
    }
}
