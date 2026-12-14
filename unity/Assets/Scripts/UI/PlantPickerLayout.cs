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

        // Content area inside board
        public const float ContentAnchorMinX = 0.04f;
        public const float ContentAnchorMaxX = 0.96f;
        public const float ContentAnchorMinY = 0.15f;
        public const float ContentAnchorMaxY = 0.92f;

        // Bottom action buttons band inside board
        public const float BottomButtonsY = 32f;
        public const float BottomButtonsHeight = 90f;

        public const float SelectedCardScale = 1.0f;

        // Keep the 1-6 card proportions in both two-row layouts.
        private const float BaseWidth = 310f;
        private const float BaseHeight = 390f;

        // Pair mode (3-5, 3-6): 2 labeled rows
        public const float PairHeaderHeight = 42f;
        public const float PairHeaderToRowSpacing = 8f;
        public const float PairCardWidth = BaseWidth * .64f;
        public const float PairCardHeight = BaseHeight * .64f;
        public const float PairRowHeight = PairCardHeight + 6f;
        public const float PairCardSpacingX = GridSpacingX;
        public const float PairInterGroupGap = 22f;

        // Single-pick grid mode (1-6, 5-5, 5-6)
        public const float GridCardWidth = BaseWidth * .76f;
        public const float GridCardHeight = BaseHeight * .76f;
        public const float GridSpacingX = 40f;
        public const float GridSpacingY = 22f;

        public static Vector2 GridCardSize(int count) => count <= 3
            ? new Vector2(BaseWidth, BaseHeight)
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

        public static Rect GetContentRect(Rect boardRect)
        {
            float x = boardRect.x + boardRect.width * ContentAnchorMinX;
            float w = boardRect.width * (ContentAnchorMaxX - ContentAnchorMinX);
            float y = boardRect.y + boardRect.height * ContentAnchorMinY;
            float h = boardRect.height * (ContentAnchorMaxY - ContentAnchorMinY);
            return new Rect(x, y, w, h);
        }

        public static Rect GetBottomButtonsBandRect(Rect boardRect)
        {
            float x = boardRect.x + boardRect.width * ContentAnchorMinX;
            float w = boardRect.width * (ContentAnchorMaxX - ContentAnchorMinX);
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
            int selectedIndex = -1)
        {
            var result = new List<NamedRect>();
            Rect board = GetBoardRect(canvasWidth, canvasHeight);
            Rect content = GetContentRect(board);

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
