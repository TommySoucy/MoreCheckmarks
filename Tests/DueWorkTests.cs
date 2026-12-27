using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class DueWorkTests
    {
        [Fact]
        public void IsDueOnceMarkedUntilItBegins()
        {
            var work = new DueWork();
            Assert.False(work.IsDue(0));
            work.Mark("first");
            work.Mark("second");
            Assert.True(work.IsDue(0));
            Assert.Equal("first", work.Why);

            work.Begin();
            Assert.False(work.IsDue(0));
            Assert.Equal("first", work.Why);
        }

        [Fact]
        public void MarkWhileWorkingIsKept()
        {
            var work = new DueWork();
            work.Mark("first");
            work.Begin();
            work.Mark("second");
            Assert.True(work.IsDue(0));
            Assert.Equal("second", work.Why);
        }

        [Fact]
        public void FailedWorkIsTriedAgainOnceASecondHoweverOftenItIsMarked()
        {
            var work = new DueWork();
            work.Mark("first");
            for (long now = 5000; now < 8000; now += 1000)
            {
                Assert.True(work.IsDue(now));
                work.Begin();
                work.Failed(now);
                work.Mark("hover");
                Assert.True(work.IsMarked);
                Assert.False(work.IsDue(now + 999));
            }

            Assert.True(work.IsDue(8000));
            work.Begin();
            Assert.False(work.IsDue(9000));
        }

        [Fact]
        public void HurryEndsTheWait()
        {
            var work = new DueWork();
            work.Mark("first");
            work.Begin();
            work.Failed(5000);
            work.Hurry();
            Assert.True(work.IsDue(5001));
        }

        [Fact]
        public void SuccessEndsTheWait()
        {
            var work = new DueWork();
            work.Mark("first");
            work.Begin();
            work.Failed(5000);
            work.Begin();
            work.Mark("second");
            Assert.True(work.IsDue(6001));
        }
    }
}
