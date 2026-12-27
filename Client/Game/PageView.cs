using System;
using System.Collections.Generic;
using System.Globalization;
using MoreCheckmarks.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoreCheckmarks.Game
{
    /// <summary>Draws the item page. It decides nothing and only says what was clicked.</summary>
    internal sealed class PageView
    {
        private const float Width = 1920;
        private const float Edge = 60;
        private const float Inner = Width - 2 * Edge;

        /// <summary>On a wide screen, lines and the head go on to both sides of the middle.</summary>
        private const float Side = 2000;

        /// <summary>At the end of every page.</summary>
        private const float BottomGap = 40;

        private const float SmallestCell = 50;
        private const float TrailHeight = 62;
        private const float HeadHeight = 202;
        private const float TabsHeight = 62;
        private const float PaneTop = TrailHeight + HeadHeight + TabsHeight + 1;

        /// <summary>For the game's own bar and its version at the bottom of the menu.</summary>
        private const float BottomBar = 62;

        private const float LineHeight = 74;
        private const float StepHeight = 31;
        private const float ColumnGap = 64;
        private const float CardGap = 16;
        private const int TrailItems = 6;

        /// <summary>So many lines fit on the page below each other.</summary>
        private const int OneColumn = 7;

        /// <summary>Under the game's bottom bar and its dialogs, and above everything else.</summary>
        private const int Order = 90;

        /// <summary>What was clicked.</summary>
        public Action<string> ItemClicked;
        public Action<int> TabClicked;
        public Action<string> FilterClicked;
        public Action<string> ChainClicked;
        public Action CloseClicked;

        /// <summary>A part of the lower half. It is only made once it comes into view.</summary>
        private sealed class Block
        {
            public float X, Y, W, H;
            public Action<RectTransform> Fill;
            public PageCard Card;
            public float Cell;
            public RectTransform Made;
            public PageCardView View;
        }

        private readonly GameObject _page;
        private readonly RectTransform _middle;
        private readonly RectTransform _content;
        private readonly RectTransform _viewport;
        private readonly RectTransform _hidden;
        private readonly RectTransform _tip;
        private readonly TextMeshProUGUI _tipLabel;
        private readonly PageCell _large;
        private readonly Sprite _headBack;

        private readonly List<Block> _blocks = new List<Block>();
        private readonly Stack<PageCardView> _free = new Stack<PageCardView>();

        /// <summary>What the mouse can rest on, and what it says then. By the id of the object that is hit.</summary>
        private readonly Dictionary<int, Func<string>> _tips = new Dictionary<int, Func<string>>();

        private readonly Il2CppSystem.Collections.Generic.List<RaycastResult> _hits =
            new Il2CppSystem.Collections.Generic.List<RaycastResult>();

        private RectTransform _top;
        private string _itemId;
        private Vector3 _mouse;
        private float _height;
        private bool _moved = true;

        public PageView()
        {
            PageParts.Prepare(Mathf.Min(Screen.width / Width, Screen.height / 1080f));
            _page = new GameObject("MoreCheckmarks item page") { layer = 5 };
            UnityEngine.Object.DontDestroyOnLoad(_page);
            try
            {
                var canvas = _page.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = Order;
                // The labels need these.
                canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                                  AdditionalCanvasShaderChannels.Normal |
                                                  AdditionalCanvasShaderChannels.Tangent;
                var scaler = _page.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(Width, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                _page.AddComponent<GraphicRaycaster>();

                // Catches every click that hits nothing else.
                var back = PageParts.Stretch(PageParts.Box(_page.transform, 0, 0, 0, 0, PageParts.Back));
                _middle = PageParts.Box(back, 0, 0, 0, 0);
                _middle.anchorMin = new Vector2(.5f, 0);
                _middle.anchorMax = new Vector2(.5f, 1);
                _middle.pivot = new Vector2(.5f, 1);
                _middle.sizeDelta = new Vector2(Width, 0);
                _middle.anchoredPosition = Vector2.zero;
                _headBack = PageParts.Gradient(PageParts.HeadBack, PageParts.Back);

                _viewport = PageParts.Box(_middle, 0, 0, 0, 0, new Color(0, 0, 0, 0));
                _viewport.anchorMin = Vector2.zero;
                _viewport.anchorMax = Vector2.one;
                _viewport.offsetMin = new Vector2(0, BottomBar);
                _viewport.offsetMax = new Vector2(0, -PaneTop);
                _viewport.gameObject.AddComponent<RectMask2D>();
                _content = PageParts.Box(_viewport, 0, 0, Width, 100);
                _hidden = PageParts.Box(_page.transform, 0, 0, 0, 0);
                _hidden.gameObject.SetActive(false);

                var scroll = _viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content = _content;
                scroll.viewport = _viewport;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 110;
                scroll.verticalScrollbar = Scrollbar();
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

                _large = new PageCell(_middle, true, _ => { });

                _tip = PageParts.Frame(_page.transform, 0, 0, 0, 0, PageParts.StrongLine, Color.black);
                _tip.GetComponent<Image>().raycastTarget = false;
                _tipLabel = PageParts.Label(_tip, "", 10, 0, 0, 34, 19, PageParts.Bright);
                _tip.gameObject.SetActive(false);
            }
            catch
            {
                // Half a page would cover the game, and nobody could close it.
                UnityEngine.Object.Destroy(_page);
                throw;
            }
        }

        private Scrollbar Scrollbar()
        {
            var track = PageParts.Box(_middle, 0, 0, 0, 0, PageParts.Panel);
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(-26, BottomBar + 8);
            track.offsetMax = new Vector2(-18, -PaneTop - 8);
            var handle = PageParts.Stretch(PageParts.Box(track, 0, 0, 0, 0, PageParts.StrongLine));
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handle.GetComponent<Image>();
            bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            return bar;
        }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(_page);
            UnityEngine.Object.Destroy(_headBack.texture);
            UnityEngine.Object.Destroy(_headBack);
            PageParts.Forget();
        }

        /// <summary>How far the lower half is scrolled down.</summary>
        public float Scroll
        {
            get => _content.anchoredPosition.y;
            set
            {
                var most = Mathf.Max(0, _height - _viewport.rect.height);
                _content.anchoredPosition = new Vector2(0, Mathf.Clamp(value, 0, most));
                _moved = true;
            }
        }

        // ---- Drawing

        /// <param name="chainOf">The quests before one, for the chains that are open.</param>
        public void Draw(PageContent page, PageTrail trail, int tab, Func<string, List<ChainStep>> chainOf,
            Func<string, string> nameOf)
        {
            _itemId = page.Item.ItemId;
            Clear();

            _top = PageParts.Box(_middle, 0, 0, Width, PaneTop);
            _top.SetAsFirstSibling(); // the large icon lies on it
            DrawTrail(trail, nameOf);
            DrawHead(page);
            DrawTabs(page, tab);

            _height = Arrange(page.Tabs[tab], trail.Current.OpenChains, chainOf);
            _content.sizeDelta = new Vector2(Width, _height);
            _moved = true;
        }

        private void Clear()
        {
            _tips.Clear();
            if (_top)
            {
                _top.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_top.gameObject);
            }

            foreach (var block in _blocks) Remove(block);
            _blocks.Clear();
        }

        private void DrawTrail(PageTrail trail, Func<string, string> nameOf)
        {
            PageParts.Box(_top, -Side, TrailHeight - PageParts.Hair, Width + 2 * Side, PageParts.Hair, PageParts.Line);
            var close = PageParts.Label(_top, Texts.Close, 0, 0, 0, TrailHeight - 1, 20, PageParts.Dim);
            var closeWidth = PageParts.WidthOf(close);
            PageParts.Place(close.rectTransform, Width - Edge - closeWidth, 0, closeWidth, TrailHeight - 1);
            PageParts.Click(close, PageParts.Dim, PageParts.Bright, () => CloseClicked());

            var steps = trail.Steps;
            var first = Mathf.Max(0, steps.Count - TrailItems);
            // Every name gets its share when there is not enough room for all.
            var share = (Inner - closeWidth - 60) / (steps.Count - first) - 34;
            var x = Edge;
            if (first > 0) x = TrailText("\u2026   \u203A", x, 60, PageParts.Dim, null);
            for (var i = first; i < steps.Count; i++)
            {
                var id = steps[i].ItemId;
                var last = i == steps.Count - 1;
                x = TrailText(TooltipText.Safe(nameOf(id) ?? id), x, share, last ? PageParts.Bright : PageParts.Dim,
                    last ? null : () => ItemClicked(id));
                if (!last) x = TrailText("\u203A", x, 20, PageParts.Dim, null);
            }
        }

        private float TrailText(string text, float x, float most, Color color, Action click)
        {
            var label = PageParts.Label(_top, text, 0, 0, 0, TrailHeight - 1, 20, color);
            var width = Mathf.Min(PageParts.WidthOf(label), most);
            PageParts.Place(label.rectTransform, x, 0, width, TrailHeight - 1);
            if (click != null)
            {
                PageParts.Click(label, color, PageParts.Bright, click);
                TipIfCut(label.gameObject, label);
            }

            return x + width + 14;
        }

        private void DrawHead(PageContent page)
        {
            var back = PageParts.Box(_top, 0, TrailHeight, Width * .7f, HeadHeight, Color.white).GetComponent<Image>();
            back.sprite = _headBack;
            PageParts.Box(_top, -Side, TrailHeight, Side, HeadHeight, PageParts.HeadBack);

            const float icon = 150;
            _large.Show(page.Item, Edge, TrailHeight + 26, icon, true);

            const float barWidth = 520;
            const float left = Edge + icon + 34;
            var width = Inner - icon - 34 - (page.Bars.Count > 0 ? barWidth + 50 : 0);
            var name = PageParts.Label(_top, page.Item.Name, left, TrailHeight + 36, width, 52, 42, PageParts.Bright, true);
            // A long name gets smaller before it is cut.
            name.fontSize = Mathf.Clamp(42 * width / Mathf.Max(1, PageParts.WidthOf(name) + 4), 28, 42);
            _tips[back.gameObject.GetInstanceID()] = () => name.isTextTruncated ? page.Item.Name : null;
            PageParts.Label(_top, page.Verdict, left, TrailHeight + 92, width, 34, 26,
                page.VerdictColor == null ? PageParts.Dim : Settings.ColorOf(page.VerdictColor.Value));
            PageParts.Label(_top, page.Owned, left, TrailHeight + 132, width, 28, 20, PageParts.Text);

            const float barHeight = 58;
            var x = Width - Edge - barWidth;
            var y = TrailHeight + (HeadHeight - page.Bars.Count * barHeight + 14) / 2;
            foreach (var bar in page.Bars)
            {
                PageParts.Label(_top, bar.Label, x, y, barWidth, 26, 19, PageParts.Text);
                PageParts.Label(_top, string.Format(CultureInfo.InvariantCulture, Texts.Of, bar.Covered, bar.Needed), x, y, barWidth, 26, 19,
                    PageParts.Bright, true, TextAlignmentOptions.Right);
                PageParts.Frame(_top, x, y + 30, barWidth, 13, PageParts.StrongLine, PageParts.Rgb(0x1D2324));
                PageParts.Box(_top, x + 1, y + 31, (barWidth - 2) * ((float)bar.Covered / bar.Needed), 11,
                    Settings.ColorOf(bar.Color));
                y += barHeight;
            }
        }

        private void DrawTabs(PageContent page, int current)
        {
            const float y = TrailHeight + HeadHeight;
            PageParts.Box(_top, -Side, y + TabsHeight, Width + 2 * Side, PageParts.Hair, PageParts.Line);
            var x = Edge;
            for (var i = 0; i < page.Tabs.Length; i++)
            {
                var tab = page.Tabs[i];
                var number = i;
                var color = i == current ? PageParts.Bright : PageParts.Dim;
                if (tab.Count == 0) color.a = .4f;
                var text = tab.Title + (tab.Count == null ? "" : "  <size=19>" + tab.Count + "</size>");
                var label = PageParts.Label(_top, text, 0, 0, 0, TabsHeight, 23, color, false, TextAlignmentOptions.Center);
                var width = PageParts.WidthOf(label) + 60;
                PageParts.Place(label.rectTransform, x, y, width, TabsHeight);
                if (i == current)
                    PageParts.Box(_top, x, y + TabsHeight - 4, width, 4, Settings.ColorOf(MarkColor.Now));
                else if (tab.Count != 0)
                    PageParts.Click(label, color, PageParts.Bright, () => TabClicked(number));
                x += width;
            }
        }

        // ---- The lower half: first the places of all blocks, then only what is in view

        private float Arrange(PageTab tab, HashSet<string> openChains, Func<string, List<ChainStep>> chainOf)
        {
            var y = 24f;
            if (tab.Note != null)
            {
                Add(Edge, y, Inner, 40, box => PageParts.Label(box, tab.Note, 0, 0, Inner, 40, 22, PageParts.Dim));
                return y + 40;
            }

            if (tab.Filters.Count > 0) y = ArrangeFilters(tab.Filters, y);

            if (tab.CardsPerRow > 0)
            {
                var size = tab.CardsPerRow > 3 ? 66 : 78;
                return ArrangeColumn(tab.Left, Edge, y, Inner, tab.CardsPerRow, size, openChains, chainOf) + BottomGap;
            }

            const float half = (Inner - ColumnGap) / 2;
            if (tab.Right.Count == 0)
            {
                // The other half would be empty, so everything may use all of the width.
                foreach (var section in tab.Left) y = ArrangeSection(section, Edge, y, Inner, half, 4, 66, openChains, chainOf) + 32;
                return y - 32 + BottomGap;
            }

            var left = ArrangeColumn(tab.Left, Edge, y, half, 2, 66, openChains, chainOf);
            var right = ArrangeColumn(tab.Right, Edge + half + ColumnGap, y, half, 2, 66, openChains, chainOf);
            return Mathf.Max(left, right) + BottomGap;
        }

        private void Add(float x, float y, float width, float height, Action<RectTransform> fill) =>
            _blocks.Add(new Block { X = x, Y = y, W = width, H = height, Fill = fill });

        private float ArrangeFilters(List<PageFilter> filters, float y)
        {
            const float height = 38;
            var x = Edge;
            foreach (var filter in filters)
            {
                // Made at once, because the place of the next one depends on its width.
                var frame = PageParts.Frame(_content, 0, 0, 0, 0, PageParts.StrongLine,
                    filter.On ? PageParts.Text : PageParts.Back);
                var label = PageParts.Label(frame, filter.Label, 14, 0, 0, height, 18,
                    filter.On ? PageParts.Back : PageParts.Text);
                var width = PageParts.WidthOf(label) + 28;
                if (x + width > Width - Edge)
                {
                    x = Edge;
                    y += height + 8;
                }

                PageParts.Place(frame, x, y, width, height);
                PageParts.Place(label.rectTransform, 14, 0, width - 28, height);
                var group = filter.Group;
                PageParts.Click(frame.GetComponent<Image>(), PageParts.StrongLine, PageParts.Bright, () => FilterClicked(group));
                _blocks.Add(new Block { X = x, Y = y, W = width, H = height, Made = frame });
                x += width + 8;
            }

            return y + height + 24;
        }

        private float ArrangeColumn(List<PageSection> sections, float x, float y, float width, int perRow, float cell,
            HashSet<string> openChains, Func<string, List<ChainStep>> chainOf)
        {
            for (var i = 0; i < sections.Count; i++)
                y = ArrangeSection(sections[i], x, i > 0 ? y + 32 : y, width, width, perRow, cell, openChains, chainOf);
            return y;
        }

        /// <param name="lineWidth">Long lists use two columns when this leaves room for them.</param>
        private float ArrangeSection(PageSection section, float x, float y, float width, float lineWidth, int perRow,
            float cell, HashSet<string> openChains, Func<string, List<ChainStep>> chainOf)
        {
            Add(x, y, width, 34, box => FillHeading(box, section));
            y += 42;

            var columns = lineWidth < width && section.Lines.Count > OneColumn ? 2 : 1;
            var ends = new[] { y, y };
            for (var i = 0; i < section.Lines.Count; i++)
            {
                // From left to right, so that what is near stays on top.
                var line = section.Lines[i];
                var column = i % columns;
                var left = x + column * (lineWidth + ColumnGap);
                var open = line.ChainQuestId != null && openChains.Contains(line.ChainQuestId);
                Add(left, ends[column], lineWidth, LineHeight, box => FillLine(box, line, lineWidth, open));
                ends[column] += LineHeight;
                if (!open) continue;

                var steps = chainOf(line.ChainQuestId);
                var height = steps.Count * StepHeight + 24;
                Add(left, ends[column], lineWidth, height, box => FillChain(box, steps, lineWidth));
                ends[column] += height;
            }

            y = Mathf.Max(ends[0], ends[1]);
            // Recipes with many parts need wide cards, or nobody could tell the icons.
            while (perRow > 1 && section.Cards.Exists(card =>
                       PageCardView.SizeFor(card, (width - (perRow - 1) * CardGap) / perRow, cell) < SmallestCell)) perRow--;
            var cardWidth = (width - (perRow - 1) * CardGap) / perRow;
            var cardHeight = PageCardView.HeightFor(cell);
            for (var i = 0; i < section.Cards.Count; i++)
            {
                _blocks.Add(new Block
                {
                    X = x + i % perRow * (cardWidth + CardGap), Y = y, W = cardWidth, H = cardHeight,
                    Card = section.Cards[i], Cell = cell
                });
                if (i % perRow == perRow - 1 || i == section.Cards.Count - 1) y += cardHeight + CardGap;
            }

            return y;
        }

        private static void FillHeading(RectTransform box, PageSection section)
        {
            var x = 0f;
            if (section.Mark != null)
            {
                var mark = PageParts.Picture(box, 0, 4, 26, 26);
                mark.sprite = MarkPainter.SpriteOf(section.Solid, 26);
                mark.color = Settings.ColorOf(section.Mark.Value);
                x = 38;
            }

            var title = PageParts.Label(box, section.Title, x, 0, 400, 34, 24, PageParts.Bright, true);
            if (section.Count == null) return;

            PageParts.Label(box, section.Count, x + PageParts.WidthOf(title) + 12, 0, 200, 34, 20, PageParts.Dim);
        }

        private void FillLine(RectTransform box, PageLine line, float width, bool open)
        {
            const float picture = 52;
            const float left = picture + 16;
            PageParts.Box(box, 0, LineHeight - PageParts.Hair, width, PageParts.Hair, PageParts.Line);
            var frame = PageParts.Frame(box, 0, 10, picture, picture, PageParts.StrongLine, PageParts.Rgb(0x1B2122));
            FillPicture(frame, line, picture);

            var right = PageParts.Label(box, line.Right, 0, 0, 0, LineHeight, 26, PageParts.Bright, true,
                TextAlignmentOptions.Right);
            var rightWidth = PageParts.WidthOf(right);
            PageParts.Place(right.rectTransform, width - rightWidth, 0, rightWidth, LineHeight);

            var room = width - left - rightWidth - 16;
            var title = PageParts.Label(box, line.Title, left, 10, room, 28, 20, PageParts.Text);
            var small = PageParts.Label(box, line.Small, left, 38, room, 24, 17, PageParts.Dim);

            if (line.Dim) PageParts.Stretch(PageParts.Veil(box, PageParts.Back, .45f).GetComponent<RectTransform>());

            // Shows what is cut off.
            var hit = box.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            _tips[box.gameObject.GetInstanceID()] = () =>
                title.isTextTruncated ? line.Title : small.isTextTruncated ? line.Small : null;
            if (line.ChainQuestId == null) return;

            var text = open ? Texts.HideBefore :
                line.ChainLength == 1 ? Texts.ShowOneBefore : string.Format(Texts.ShowBefore, line.ChainLength);
            var link = PageParts.Label(box, "<u>" + text + "</u>", 0, 0, 0, 24, 17, PageParts.Dim);
            var linkWidth = PageParts.WidthOf(link);
            var smallWidth = Mathf.Min(PageParts.WidthOf(small), room - linkWidth - 16);
            PageParts.Place(small.rectTransform, left, 38, smallWidth, 24);
            PageParts.Place(link.rectTransform, left + smallWidth + 14, 38, linkWidth, 24);
            PageParts.Click(link, PageParts.Dim, PageParts.Bright, () => ChainClicked(line.ChainQuestId));
        }

        private static void FillPicture(RectTransform frame, PageLine line, float size)
        {
            switch (line.Picture)
            {
                case PictureKind.Trader:
                    PagePictures.Trader(line.PictureId, PageParts.Picture(frame, 1, 1, size - 2, size - 2));
                    break;
                case PictureKind.Area:
                    var symbol = PagePictures.Area(line.PictureId);
                    if (symbol) PageParts.Picture(frame, 7, 7, size - 14, size - 14).sprite = symbol;
                    break;
                case PictureKind.Mark:
                    var mark = PageParts.Picture(frame, 13, 13, size - 26, size - 26);
                    mark.sprite = MarkPainter.SpriteOf(false, 26);
                    mark.color = PageParts.Dim;
                    break;
            }
        }

        private static void FillChain(RectTransform box, List<ChainStep> steps, float width)
        {
            const float dot = 12;
            const float left = 26;
            PageParts.Box(box, 0, steps.Count * StepHeight + 23, width, PageParts.Hair, PageParts.Line);
            if (steps.Count > 1)
                PageParts.Box(box, left + dot / 2 - 1, 12 + StepHeight / 2, 2, (steps.Count - 1) * StepHeight, PageParts.StrongLine);
            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                var y = 12 + i * StepHeight;
                var color = step.State == ChainState.Last ? PageParts.Bright :
                    Settings.ColorOf(step.State == ChainState.Ready ? MarkColor.Now : MarkColor.Later);
                PageParts.Frame(box, left, y + (StepHeight - dot) / 2, dot, dot, color,
                    step.State == ChainState.Blocked ? PageParts.Back : color);
                var note = string.IsNullOrEmpty(step.Note) ? "" : "<color=#8B9294> \u00B7 " + step.Note + "</color>";
                PageParts.Label(box, step.Title + note, left + 28, y, width - left - 28, StepHeight, 18,
                    step.State == ChainState.Last ? PageParts.Bright : PageParts.Text);
            }
        }

        private void Remove(Block block)
        {
            if (block.View != null)
            {
                foreach (var cell in block.View.Cells) _tips.Remove(cell.Target.GetInstanceID());
                _tips.Remove(block.View.Box.gameObject.GetInstanceID());
                block.View.Hide();
                block.View.Box.SetParent(_hidden, false);
                _free.Push(block.View);
                block.View = null;
            }
            else if (block.Made)
            {
                block.Made.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(block.Made.gameObject);
                block.Made = null;
            }
        }

        // ---- Every frame while it is open

        public void Update()
        {
            PagePictures.Update();
            _large.Update();

            // The empty space at the end is no reason to scroll.
            var view = _viewport.rect.height;
            var full = _height > view && _height - BottomGap <= view ? view : _height;
            if (_content.sizeDelta.y != full) _content.sizeDelta = new Vector2(Width, full);

            var top = _content.anchoredPosition.y;
            var bottom = top + _viewport.rect.height;
            foreach (var block in _blocks)
            {
                var inView = block.Y < bottom + 60 && block.Y + block.H > top - 60;
                if (block.Card == null)
                {
                    // Lists are short, so what was made stays.
                    if (!inView || block.Made) continue;

                    block.Made = PageParts.Box(_content, block.X, block.Y, block.W, block.H);
                    block.Fill(block.Made);
                }
                else if (inView)
                {
                    if (block.View == null) Show(block);
                    foreach (var cell in block.View.Cells) cell.Update();
                }
                else if (block.View != null)
                {
                    Remove(block);
                }
            }

            UpdateTip(top);
        }

        private void Show(Block block)
        {
            var view = _free.Count > 0 ? _free.Pop() : new PageCardView(_content, id => ItemClicked(id));
            view.Box.SetParent(_content, false);
            view.Show(block.Card, block.X, block.Y, block.W, block.Cell, _itemId);
            block.View = view;
            _tips[view.Box.gameObject.GetInstanceID()] = () => view.Cut;
            foreach (var cell in view.Cells) _tips[cell.Target.GetInstanceID()] = () => cell.Item.Name;
        }

        private void TipIfCut(GameObject target, TextMeshProUGUI label) =>
            _tips[target.GetInstanceID()] = () => label.isTextTruncated ? label.text : null;

        private float _lastTop;

        /// <summary>Shows a name in full where the mouse rests.</summary>
        private void UpdateTip(float top)
        {
            var mouse = UnityInputPosition();
            if (!_moved && mouse == _mouse && top == _lastTop) return;

            _moved = false;
            _mouse = mouse;
            _lastTop = top;

            string text = null;
            var events = EventSystem.current;
            if (events)
            {
                _hits.Clear();
                events.RaycastAll(new PointerEventData(events) { position = mouse }, _hits);
                if (_hits.Count > 0 && _hits[0].gameObject is GameObject hit && _tips.TryGetValue(hit.GetInstanceID(), out var tip))
                    text = tip();
            }

            _tip.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;

            _tipLabel.text = text;
            var scale = _page.transform.localScale.x;
            var width = PageParts.WidthOf(_tipLabel) + 20;
            var x = Mathf.Min(mouse.x / scale + 18, Screen.width / scale - width - 4);
            var height = text.Contains('\n') ? 58 : 34;
            var y = Mathf.Min((Screen.height - mouse.y) / scale + 22, Screen.height / scale - height - 6);
            PageParts.Place(_tip, x, y, width, height);
            PageParts.Place(_tipLabel.rectTransform, 10, 0, width - 18, height);
        }

        private static Vector3 UnityInputPosition() => BepInEx.UnityInput.Current.mousePosition;
    }
}
