using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace MultiplyFarmArtisanPrices.UI
{
    /// <summary>A Stardew-styled GMCM slider that visually dims and ignores input while disabled.</summary>
    internal sealed class ConditionalMultiplierSlider
    {
        private const int TrackHeight = 24;
        private const int ThumbWidth = 40;
        private const int TrackYOffset = 4;
        private const int LabelSpacing = 15;
        private const float DisabledOpacity = 0.45f;

        private readonly Func<float> GetSavedValue;
        private readonly Action<float> SetSavedValue;
        private readonly Func<bool> IsEnabled;
        private readonly Func<float, string> FormatValue;
        private readonly float Min;
        private readonly float Max;
        private readonly float Step;

        private float DraftValue;
        private bool IsDragging;
        private bool WasLeftPressed;

        public ConditionalMultiplierSlider(
            Func<float> getSavedValue,
            Action<float> setSavedValue,
            Func<bool> isEnabled,
            Func<float, string> formatValue,
            float min,
            float max,
            float step
        )
        {
            this.GetSavedValue = getSavedValue;
            this.SetSavedValue = setSavedValue;
            this.IsEnabled = isEnabled;
            this.FormatValue = formatValue;
            this.Min = min;
            this.Max = max;
            this.Step = step;
            this.DraftValue = this.SnapAndClamp(getSavedValue());
        }

        public void OnMenuOpened()
        {
            this.DraftValue = this.SnapAndClamp(this.GetSavedValue());
            this.IsDragging = false;
            this.WasLeftPressed = true;
        }

        public void OnBeforeSave()
        {
            this.SetSavedValue(this.SnapAndClamp(this.DraftValue));
        }

        public void OnAfterReset()
        {
            this.DraftValue = this.SnapAndClamp(this.GetSavedValue());
            this.IsDragging = false;
        }

        public void OnMenuClosed()
        {
            this.IsDragging = false;
        }

        public void Draw(SpriteBatch spriteBatch, Vector2 pos)
        {
            int tableWidth = Math.Min(1200, Game1.uiViewport.Width - 200);
            int trackWidth = Math.Clamp(tableWidth / 3, 160, 400);
            int trackX = (int)pos.X;
            int trackY = (int)pos.Y + TrackYOffset;

            bool enabled = this.IsEnabled();
            this.UpdateInput(enabled, trackX, trackY, trackWidth);

            float ratio = (this.DraftValue - this.Min) / (this.Max - this.Min);
            ratio = Math.Clamp(ratio, 0f, 1f);

            int thumbX = trackX + (int)Math.Round(ratio * (trackWidth - ThumbWidth));
            Color spriteTint = enabled ? Color.White : Color.Gray * DisabledOpacity;
            Color textColor = enabled ? Game1.textColor : Game1.textColor * DisabledOpacity;

            IClickableMenu.drawTextureBox(
                spriteBatch,
                Game1.mouseCursors,
                OptionsSlider.sliderBGSource,
                trackX,
                trackY,
                trackWidth,
                TrackHeight,
                spriteTint,
                scale: 4f,
                drawShadow: false
            );

            spriteBatch.Draw(
                Game1.mouseCursors,
                new Vector2(thumbX, trackY),
                OptionsSlider.sliderButtonRect,
                spriteTint,
                rotation: 0f,
                origin: Vector2.Zero,
                scale: 4f,
                effects: SpriteEffects.None,
                layerDepth: 0.9f
            );

            string valueText = this.FormatValue(this.DraftValue);
            spriteBatch.DrawString(
                Game1.smallFont,
                valueText,
                new Vector2(trackX + trackWidth + LabelSpacing, pos.Y + 2f),
                textColor
            );
        }

        private void UpdateInput(bool enabled, int trackX, int trackY, int trackWidth)
        {
            bool leftPressed =
                Game1.input.GetMouseState().LeftButton == ButtonState.Pressed ||
                Game1.input.GetGamePadState().Buttons.A == ButtonState.Pressed;

            if (!enabled)
            {
                this.IsDragging = false;
                this.WasLeftPressed = leftPressed;
                return;
            }

            int mouseX = Game1.getMouseX();
            int mouseY = Game1.getMouseY();

            if (leftPressed && !this.WasLeftPressed)
            {
                var hitBox = new Rectangle(trackX - 4, trackY - 6, trackWidth + 8, TrackHeight + 12);
                if (hitBox.Contains(mouseX, mouseY))
                    this.IsDragging = true;
            }
            else if (!leftPressed)
            {
                this.IsDragging = false;
            }

            if (this.IsDragging && leftPressed)
            {
                float usableWidth = Math.Max(1f, trackWidth - ThumbWidth);
                float normalized = (mouseX - (trackX + ThumbWidth / 2f)) / usableWidth;
                normalized = Math.Clamp(normalized, 0f, 1f);
                float rawValue = this.Min + normalized * (this.Max - this.Min);
                this.DraftValue = this.SnapAndClamp(rawValue);
            }

            this.WasLeftPressed = leftPressed;
        }

        private float SnapAndClamp(float value)
        {
            float clamped = Math.Clamp(value, this.Min, this.Max);
            float steps = (float)Math.Round((clamped - this.Min) / this.Step, MidpointRounding.AwayFromZero);
            return Math.Clamp(this.Min + steps * this.Step, this.Min, this.Max);
        }
    }
}
