using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class FetchPlanTests
    {
        [Fact]
        public void TriesFourTimesAndGivesUpOnce()
        {
            var plan = new FetchPlan();
            long now = 1000;
            var request = plan.Start(now);
            for (var retry = 1; retry <= 3; retry++)
            {
                Assert.False(plan.Failed(request, now));
                Assert.False(plan.RetryDue(now + 4999));
                now += 5000;
                Assert.True(plan.RetryDue(now));
                request = plan.Next();
                Assert.False(plan.RetryDue(now));
            }

            Assert.True(plan.Failed(request, now));
            Assert.False(plan.RetryDue(now + 60000));
            Assert.False(plan.Failed(request, now));
        }

        [Fact]
        public void AnswerOfAnOlderRequestIsDropped()
        {
            var plan = new FetchPlan();
            var old = plan.Start(0);
            var current = plan.Start(10);

            Assert.False(plan.Succeeded(old));
            Assert.False(plan.Failed(old, 20));
            Assert.False(plan.RetryDue(60000));
            Assert.True(plan.Succeeded(current));
            Assert.False(plan.Succeeded(current));
        }

        [Fact]
        public void AnswerThatCannotBeReadCountsAsAFailedTry()
        {
            var plan = new FetchPlan();
            var old = plan.Start(0);
            var request = plan.Start(0);
            Assert.False(plan.IsCurrent(old));
            Assert.True(plan.IsCurrent(request));

            // Looking at the answer does not take it, so it can still fail.
            Assert.False(plan.Failed(request, 100));
            Assert.False(plan.IsCurrent(request));
            Assert.True(plan.RetryDue(5100));
        }

        [Fact]
        public void BuildingWaitsForTheFirstAnswerButNotForLong()
        {
            var plan = new FetchPlan();
            Assert.False(plan.Holds(0));

            var request = plan.Start(1000);
            Assert.True(plan.Holds(1000));
            Assert.True(plan.Holds(2999));
            Assert.False(plan.Holds(3000));

            plan.Succeeded(request);
            Assert.False(plan.Holds(1001));

            plan.Failed(plan.Start(5000), 5001);
            Assert.False(plan.Holds(5001));
            plan.Next();
            Assert.False(plan.Holds(10001));
        }
    }
}
