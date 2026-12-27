namespace MoreCheckmarks.Rules
{
    /// <summary>What to do with the open tooltip.</summary>
    public enum TooltipStep
    {
        Nothing,
        Write,
        Close,

        /// <summary>It belongs to something else by now, so leave it alone.</summary>
        Forget
    }

    /// <summary>What the game wrote in the open tooltip, and what the mod wrote there after it.</summary>
    public sealed class OpenText
    {
        /// <summary>Null when the game had nothing to say.</summary>
        public string GameText { get; private set; }

        /// <summary>What the tooltip says, as far as the mod knows.</summary>
        public string Shown { get; private set; }

        /// <param name="gameText">Null when the game has not opened a tooltip for the checkmark.</param>
        public void MarkHovered(string gameText)
        {
            GameText = gameText;
            Shown = gameText;
        }

        /// <summary>The mod has opened the tooltip itself.</summary>
        public void Opened(string text) => Shown = text;

        /// <summary>The game has opened the tooltip of an item. False when there is nothing new to remember.</summary>
        /// <param name="sameTooltip">The one that the remembered texts are in, and it was still open.</param>
        public bool ItemOpened(string label, bool sameTooltip)
        {
            if (string.IsNullOrEmpty(label)) return false;

            // One kind of item view opens its tooltip through another kind, and both report it.
            if (sameTooltip && label == Shown && Shown != GameText) return false;

            GameText = label;
            Shown = label;
            return true;
        }

        /// <summary>Compares what the tooltip should say with what it says.</summary>
        /// <param name="wanted">Null when there is nothing to say.</param>
        /// <param name="label">What is in the tooltip. The game has one for nearly everything.</param>
        public TooltipStep Next(string wanted, string label)
        {
            if (wanted == Shown) return TooltipStep.Nothing;
            if (label != Shown) return TooltipStep.Forget;
            if (wanted == null) return TooltipStep.Close;

            Shown = wanted;
            return TooltipStep.Write;
        }

        public void Forget() => MarkHovered(null);
    }
}
