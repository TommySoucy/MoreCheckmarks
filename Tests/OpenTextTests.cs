using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class OpenTextTests
    {
        private static OpenText OnItem(string name = "Bolts")
        {
            var text = new OpenText();
            Assert.True(text.ItemOpened(name, true));
            return text;
        }

        [Fact]
        public void WritesTheUsesAndPutsTheNameBack()
        {
            var text = OnItem();

            Assert.Equal(TooltipStep.Write, text.Next("Bolts\nNow 2", "Bolts"));
            Assert.Equal("Bolts\nNow 2", text.Shown);
            Assert.Equal("Bolts", text.GameText);
            Assert.Equal(TooltipStep.Write, text.Next("Bolts", "Bolts\nNow 2"));
            Assert.Equal("Bolts", text.Shown);
        }

        [Fact]
        public void LeavesATextThatIsRightAlone()
        {
            var text = OnItem();

            Assert.Equal(TooltipStep.Nothing, text.Next("Bolts", "Bolts"));
        }

        [Fact]
        public void LetsGoOfATooltipThatSaysSomethingElseByNow()
        {
            var text = OnItem();

            Assert.Equal(TooltipStep.Forget, text.Next("Bolts\nNow 2", "Sort the stash"));
        }

        [Fact]
        public void ClosesATooltipWithNothingLeftToSay()
        {
            var text = new OpenText();
            text.MarkHovered(null);
            text.Opened("Now 2");

            Assert.Equal(TooltipStep.Close, text.Next(null, "Now 2"));
        }

        [Fact]
        public void DoesNotTakeItsOwnTextForTheGames()
        {
            // One kind of item view opens its tooltip through another kind, so the same one comes twice.
            var text = OnItem();
            text.Next("Bolts\nNow 2", "Bolts");

            Assert.False(text.ItemOpened("Bolts\nNow 2", true));
            Assert.Equal("Bolts", text.GameText);
        }

        [Fact]
        public void TakesTheSameWordsInAnotherTooltipForTheGames()
        {
            var text = OnItem();
            text.Next("Bolts\nNow 2", "Bolts");

            Assert.True(text.ItemOpened("Bolts\nNow 2", false));
            Assert.Equal("Bolts\nNow 2", text.GameText);
        }

        [Fact]
        public void TakesTheNextItem()
        {
            var text = OnItem();
            text.Next("Bolts\nNow 2", "Bolts");

            Assert.True(text.ItemOpened("Nuts", true));
            Assert.Equal("Nuts", text.GameText);
            Assert.Equal("Nuts", text.Shown);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void DoesNotAddToATooltipWithoutAName(string label)
        {
            Assert.False(new OpenText().ItemOpened(label, true));
        }

        [Fact]
        public void KeepsTheGamesTextOfACheckmark()
        {
            var text = new OpenText();
            text.MarkHovered("Item found in raid");

            Assert.Equal(TooltipStep.Write, text.Next("Now 2", "Item found in raid"));
            Assert.Equal(TooltipStep.Write, text.Next("Item found in raid", "Now 2"));
        }

        [Fact]
        public void ForgetsBothTexts()
        {
            var text = OnItem();
            text.Forget();

            Assert.Null(text.GameText);
            Assert.Null(text.Shown);
        }
    }
}
