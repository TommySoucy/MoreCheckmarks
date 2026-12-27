using System;
using System.Collections.Generic;
using EFT.UI;
using MoreCheckmarks.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// The building blocks of the item page. Places are measured from the top left corner of the parent, in the
    /// units of the game's interface, which is made for 1920x1080.
    /// </summary>
    internal static class PageParts
    {
        public static readonly Color Back = Rgb(0x0B0D0E);
        public static readonly Color HeadBack = Rgb(0x151B1C);
        public static readonly Color Panel = Rgb(0x121617);
        public static readonly Color CellBack = Rgb(0x17201F);
        public static readonly Color Line = Rgb(0x2A3134);
        public static readonly Color StrongLine = Rgb(0x4B5559);
        public static readonly Color Text = Rgb(0xC9C8BB);
        public static readonly Color Dim = Rgb(0x8B9294);
        public static readonly Color Bright = Rgb(0xECEADE);
        public static readonly Color TooFew = Rgb(0xFF8A78);

        /// <summary>The thinnest line that never falls between two pixels of the screen.</summary>
        public static float Hair { get; private set; } = 1;

        private const int InterfaceLayer = 5;

        private static TMP_FontAsset _font;
        private static Material _fontMaterial;

        /// <summary>The game holds these only on its side, where the garbage collector of the mod does not see them.</summary>
        private static readonly List<UnityAction> Actions = new List<UnityAction>();

        public static Color Rgb(int rgb) =>
            new Color((rgb >> 16) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        /// <summary>Takes the font from a label that is always there, and the size of a pixel.</summary>
        public static void Prepare(float scale)
        {
            Hair = Mathf.Max(1, 1 / scale);
            var sample = ItemUiContext.Instance.Tooltip._label;
            _font = sample.font;
            _fontMaterial = sample.fontSharedMaterial;
        }

        /// <summary>Call when nothing made here is left.</summary>
        public static void Forget() => Actions.Clear();

        public static RectTransform Box(Transform parent, float x, float y, float width, float height, Color? color = null)
        {
            var box = new GameObject("MoreCheckmarks") { layer = InterfaceLayer };
            var place = box.AddComponent<RectTransform>();
            place.SetParent(parent, false);
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0, 1);
            Place(place, x, y, width, height);
            if (color != null) box.AddComponent<Image>().color = color.Value;
            return place;
        }

        public static void Place(RectTransform box, float x, float y, float width, float height)
        {
            box.anchoredPosition = new Vector2(x, -y);
            box.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Makes it as large as its parent, less a margin.</summary>
        public static RectTransform Stretch(RectTransform box, float margin = 0)
        {
            box.pivot = new Vector2(.5f, .5f); // pictures that are not square lie towards it
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = new Vector2(margin, margin);
            box.offsetMax = new Vector2(-margin, -margin);
            return box;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float width, float height,
            float size, Color color, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var label = Box(parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.fontSharedMaterial = _fontMaterial;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = align;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false; // or it lies in the way of what is below it
            label.text = text;
            return label;
        }

        /// <summary>The width the label needs for its text.</summary>
        public static float WidthOf(TextMeshProUGUI label) => Mathf.Ceil(label.GetPreferredValues(label.text).x) + 2;

        public static Image Picture(Transform parent, float x, float y, float width, float height)
        {
            var picture = Box(parent, x, y, width, height).gameObject.AddComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.rectTransform.pivot = new Vector2(.5f, .5f);
            picture.rectTransform.anchoredPosition = new Vector2(x + width / 2, -y - height / 2);
            return picture;
        }

        /// <summary>A thin frame, filled inside.</summary>
        public static RectTransform Frame(Transform parent, float x, float y, float width, float height, Color line,
            Color fill)
        {
            var frame = Box(parent, x, y, width, height, line);
            Stretch(Box(frame, 0, 0, 0, 0, fill), Hair).GetComponent<Image>().raycastTarget = false;
            return frame;
        }

        /// <summary>
        /// Dims what is below it. Making that itself see-through would let its parts shine through each other.
        /// </summary>
        public static GameObject Veil(Transform parent, Color back, float strength)
        {
            var veil = Box(parent, 0, 0, 0, 0, new Color(back.r, back.g, back.b, strength));
            veil.GetComponent<Image>().raycastTarget = false;
            return veil.gameObject;
        }

        /// <summary>Makes something with a picture or a text clickable. It lights up under the mouse.</summary>
        public static Button Click(Graphic graphic, Color normal, Color hover, Action action)
        {
            graphic.raycastTarget = true;
            graphic.color = Color.white; // the colours below are multiplied with it
            var button = graphic.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Paint(button, normal, hover);
            UnityAction clicked = (Action)(() =>
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Tracker.LogOnce("Could not follow a click on the item page", e);
                }
            });
            Actions.Add(clicked);
            button.onClick.AddListener(clicked);
            return button;
        }

        public static void Paint(Button button, Color normal, Color hover)
        {
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = colors.disabledColor = normal;
            colors.highlightedColor = colors.pressedColor = hover;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .05f;
            button.colors = colors;
        }

        /// <summary>From one colour on the left to another on the right.</summary>
        public static Sprite Gradient(Color left, Color right)
        {
            var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixel(0, 0, left);
            texture.SetPixel(1, 0, right);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(.5f, 0, 1, 1), new Vector2(.5f, .5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }

    /// <summary>An item in its square, with a number in the corner.</summary>
    internal sealed class PageCell
    {
        private readonly RectTransform _box;
        private readonly Button _button;
        private readonly Image _icon;
        private readonly Image _labelBack;
        private readonly TextMeshProUGUI _label;
        private readonly bool _large;
        private bool _waiting;

        public PageItem Item { get; private set; }

        /// <summary>What the mouse hits.</summary>
        public GameObject Target => _box.gameObject;

        public PageCell(Transform parent, bool large, Action<string> open)
        {
            _large = large;
            _box = PageParts.Frame(parent, 0, 0, 10, 10, Color.white, PageParts.CellBack);
            _button = PageParts.Click(_box.GetComponent<Image>(), PageParts.StrongLine, PageParts.Bright,
                () => open(Item.ItemId));
            _icon = PageParts.Picture(_box, 0, 0, 0, 0);
            PageParts.Stretch(_icon.rectTransform, 3);
            _labelBack = PageParts.Box(_box, 0, 0, 0, 20, new Color(0, 0, 0, .6f)).GetComponent<Image>();
            _labelBack.raycastTarget = false;
            _label = PageParts.Label(_box, "", 0, 0, 0, 20, 16, PageParts.Bright, true, TextAlignmentOptions.Center);
        }

        /// <param name="current">It is the item of this page, so it leads nowhere.</param>
        public void Show(PageItem item, float x, float y, float size, bool current)
        {
            Item = item;
            _box.gameObject.SetActive(true);
            PageParts.Place(_box, x, y, size, size);

            var amber = Settings.ColorOf(MarkColor.Now);
            _button.interactable = item.Link && !current;
            PageParts.Paint(_button, current && !_large ? amber : PageParts.StrongLine, PageParts.Bright);

            var hasLabel = item.Label != null;
            _label.gameObject.SetActive(hasLabel);
            _labelBack.gameObject.SetActive(hasLabel);
            if (hasLabel)
            {
                _label.fontSize = size < 60 ? 14 : 16;
                _label.text = item.Label;
                _label.color = item.Short ? PageParts.TooFew : PageParts.Bright;
                var width = Mathf.Min(PageParts.WidthOf(_label) + 4, size - 2);
                PageParts.Place(_labelBack.rectTransform, size - 1 - width, size - 21, width, 20);
                PageParts.Place(_label.rectTransform, size - 1 - width, size - 21, width, 20);
            }

            _icon.enabled = false;
            _waiting = true;
            Update();
        }

        public void Hide()
        {
            _box.gameObject.SetActive(false);
            _waiting = false;
        }

        /// <summary>Puts the icon in as soon as the game has it.</summary>
        public void Update()
        {
            if (!_waiting) return;

            var sprite = PagePictures.Item(Item.ItemId, _large);
            if (sprite == null) return;

            _icon.sprite = sprite;
            _icon.enabled = true;
            _waiting = false;
        }
    }

    /// <summary>A craft or a barter. Used again for another one when it is out of sight.</summary>
    internal sealed class PageCardView
    {
        private const float Edge = 16;
        private const float Gap = 7;
        private const float Arrow = 30;

        public readonly RectTransform Box;
        public readonly List<PageCell> Cells = new List<PageCell>();

        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _right;
        private readonly TextMeshProUGUI _foot;
        private readonly RectTransform _row;
        private readonly GameObject _veil;
        private readonly TextMeshProUGUI _arrow;
        private readonly Action<string> _open;

        public PageCard Card { get; private set; }

        /// <summary>What did not fit on the card, in full. Null when everything did.</summary>
        public string Cut => _title.isTextTruncated ? _foot.isTextTruncated ? Card.Title + "\n" + Card.Foot : Card.Title :
            _foot.isTextTruncated ? Card.Foot : null;

        /// <summary>How large the squares of a card can be.</summary>
        public static float SizeFor(PageCard card, float width, float cell)
        {
            var count = card.Parts.Count + 1;
            return Mathf.Floor(Mathf.Min(cell, (width - 2 * Edge - Arrow - count * Gap) / count));
        }

        public static float HeightFor(float cell) => 13 + 26 + 9 + cell + 8 + 22 + 12;

        public PageCardView(Transform parent, Action<string> open)
        {
            _open = open;
            Box = PageParts.Frame(parent, 0, 0, 10, 10, PageParts.Line, PageParts.Panel);
            _title = PageParts.Label(Box, "", Edge, 13, 0, 26, 20, PageParts.Bright);
            _right = PageParts.Label(Box, "", 0, 13, 0, 26, 17, PageParts.Dim, false, TextAlignmentOptions.Right);
            _row = PageParts.Box(Box, Edge, 48, 0, 0);
            _arrow = PageParts.Label(_row, "\u203A", 0, 0, Arrow, 0, 28, PageParts.Dim, false, TextAlignmentOptions.Center);
            _veil = PageParts.Veil(Box, PageParts.Panel, .5f);
            _foot = PageParts.Label(Box, "", Edge, 0, 0, 22, 17, PageParts.Dim);
        }

        public void Show(PageCard card, float x, float y, float width, float cell, string currentId)
        {
            Card = card;
            Box.gameObject.SetActive(true);
            PageParts.Place(Box, x, y, width, HeightFor(cell));

            var inner = width - 2 * Edge;
            _right.text = card.Right ?? "";
            var right = card.Right == null ? 0 : PageParts.WidthOf(_right);
            PageParts.Place(_right.rectTransform, Edge + inner - right, 13, right, 26);
            _title.text = card.Title;
            PageParts.Place(_title.rectTransform, Edge, 13, inner - (right > 0 ? right + 12 : 0), 26);

            // Recipes with many parts get smaller squares, so that every card has one row.
            var count = card.Parts.Count + 1;
            var size = SizeFor(card, width, cell);
            var top = (cell - size) / 2;
            PageParts.Place(_row, Edge, 48, inner, cell);
            _veil.SetActive(!card.Open);
            PageParts.Place(_veil.GetComponent<RectTransform>(), Edge - 2, 46, inner + 4, cell + 4);
            while (Cells.Count < count) Cells.Add(new PageCell(_row, false, _open));

            var at = 0f;
            for (var i = 0; i < Cells.Count; i++)
            {
                if (i >= count)
                {
                    Cells[i].Hide();
                    continue;
                }

                var item = i < count - 1 ? card.Parts[i] : card.Product;
                if (i == count - 1)
                {
                    PageParts.Place(_arrow.rectTransform, at, 0, Arrow - Gap, cell - 4);
                    at += Arrow;
                }

                Cells[i].Show(item, at, top, size, item.ItemId == currentId);
                at += size + Gap;
            }

            _foot.text = card.Foot;
            PageParts.Place(_foot.rectTransform, Edge, 48 + cell + 8, inner, 22);
        }

        public void Hide()
        {
            Box.gameObject.SetActive(false);
            foreach (var cell in Cells) cell.Hide();
        }
    }
}
