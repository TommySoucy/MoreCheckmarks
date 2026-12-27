using System;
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
        /// <summary>In the units of the game's interface. Its own checkmark has the same width.</summary>
        private const float Width = 13f;

        private static readonly Func<string, Owned> OwnedOf = Tracker.OwnedOf;

        private static Sprite _solid;
        private static Sprite _outline;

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
            image.sprite = mark.Solid
                ? _solid ? _solid : _solid = Load("mark-solid.png")
                : _outline ? _outline : _outline = Load("mark-outline.png");
            image.color = Settings.ColorOf(mark.Color);
            image.SetLayoutDirty(); // or it keeps the size of the last sprite
            panel.ShowGameObject();
        }

        private static Sprite Load(string name)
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
                100f * texture.width / Width);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
