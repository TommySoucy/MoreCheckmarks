using System;
using System.Collections.Generic;
using System.IO;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MoreCheckmarks.Rules;
using UnityEngine;

namespace MoreCheckmarks.Game
{
    /// <summary>Works out the checkmark of an item and draws it in the place of the game's own.</summary>
    internal static class MarkPainter
    {
        private static readonly Func<string, Owned> OwnedOf = Tracker.OwnedOf;

        /// <summary>By look and width. There are two widths: on an item 13 units, in the item window 36.</summary>
        private static readonly Dictionary<(bool Solid, float Width), Sprite> Sprites =
            new Dictionary<(bool Solid, float Width), Sprite>();

        /// <param name="gameSaysNeeded">The game itself needs this special quest item or this weapon.</param>
        public static Mark For(Item item, bool gameSaysNeeded)
        {
            var id = GameItems.IdOf(item);
            if (id == null) return Mark.None;

            return MarkRules.Resolve(id, Tracker.Index.For(id), Tracker.OwnedOf(id), OwnedOf,
                item.MarkedAsSpawnedInSession, Wishlist.Has(id, item), gameSaysNeeded, Settings.Rules);
        }

        /// <summary>Sets everything every time, because the game uses its panels again for other items.</summary>
        public static void Apply(QuestItemViewPanel panel, Mark mark)
        {
            if (!mark.Visible)
            {
                panel.HideGameObject();
                return;
            }

            var image = panel._questIconImage;
            image.sprite = SpriteOf(mark.Solid, WidthOf(panel._foundInRaidSprite));
            image.color = Settings.ColorOf(mark.Color);
            image.SetLayoutDirty(); // or it keeps the size of the last sprite
            panel.ShowGameObject();
        }

        /// <summary>
        /// In the units of the game's interface. Each panel has the icons that fit its place. The one for found in
        /// raid counts: on an item, the one for quests is narrower.
        /// </summary>
        private static float WidthOf(Sprite gameIcon) => 100f * gameIcon.rect.width / gameIcon.pixelsPerUnit;

        internal static Sprite SpriteOf(bool solid, float width)
        {
            if (Sprites.TryGetValue((solid, width), out var sprite) && sprite) return sprite;

            return Sprites[(solid, width)] = Load(solid ? "mark-solid.png" : "mark-outline.png", width);
        }

        private static Sprite Load(string name, float width)
        {
            using var stream = typeof(MarkPainter).Assembly.GetManifestResourceStream(name) ??
                               throw new FileNotFoundException(name);
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);

            // With smaller versions of itself, or it is ragged at its small size.
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
            if (!ImageConversion.LoadImage(texture, (Il2CppStructArray<byte>)bytes.ToArray()))
                throw new InvalidDataException(name);
            texture.filterMode = FilterMode.Bilinear;

            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
                100f * texture.width / width);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
