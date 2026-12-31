using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace MultiplyFarmArtisanPrices.UI
{
    /// <summary>A Stardew-styled GMCM checkbox that supports live programmatic updates and disabled states.</summary>
    internal sealed class ConditionalCheckbox
    {
        private const int CheckboxSize = 36;
        private const float DisabledOpacity = 0.45f;

        private readonly Func<bool> GetDraftValue;
        private readonly Action<bool> SetDraftValue;
        private readonly Action SyncDraftFromSaved;
        private readonly Action CommitDraftToSaved;
        private readonly Func<bool> IsEnabled;

        private bool WasLeftPressed;

        public ConditionalCheckbox(
            Func<bool> getDraftValue,
            Action<bool> setDraftValue,
            Action syncDraftFromSaved,
            Action commitDraftToSaved,
            Func<bool> isEnabled
        )
        {
            this.GetDraftValue = getDraftValue;
            this.SetDraftValue = setDraftValue;
            this.SyncDraftFromSaved = syncDraftFromSaved;
            this.CommitDraftToSaved = commitDraftToSaved;
            this.IsEnabled = isEnabled;
        }

        public void OnMenuOpened()
        {
            this.SyncDraftFromSaved();
            this.WasLeftPressed = true;
        }

        public void OnBeforeSave()
        {
            this.CommitDraftToSaved();
        }

        public void OnAfterReset()
        {
            this.SyncDraftFromSaved();
        }

        public void Draw(SpriteBatch spriteBatch, Vector2 pos)
        {
            bool enabled = this.IsEnabled();
            bool leftPressed =
                Game1.input.GetMouseState().LeftButton == ButtonState.Pressed ||
                Game1.input.GetGamePadState().Buttons.A == ButtonState.Pressed;

            if (enabled && leftPressed && !this.WasLeftPressed)
            {
                var hitBox = new Rectangle((int)pos.X - 2, (int)pos.Y - 2, CheckboxSize + 4, CheckboxSize + 4);
                if (hitBox.Contains(Game1.getMouseX(), Game1.getMouseY()))
                {
                    bool nextValue = !this.GetDraftValue();
                    this.SetDraftValue(nextValue);
                    Game1.playSound("drumkit6");
                }
            }

            this.WasLeftPressed = leftPressed;

            bool isChecked = this.GetDraftValue();
            Rectangle sourceRect = isChecked
                ? OptionsCheckbox.sourceRectChecked
                : OptionsCheckbox.sourceRectUnchecked;
            Color tint = enabled ? Color.White : Color.Gray * DisabledOpacity;

            spriteBatch.Draw(
                Game1.mouseCursors,
                pos,
                sourceRect,
                tint,
                rotation: 0f,
                origin: Vector2.Zero,
                scale: 4f,
                effects: SpriteEffects.None,
                layerDepth: 0.9f
            );
        }
    }
}
