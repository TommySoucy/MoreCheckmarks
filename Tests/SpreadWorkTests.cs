using System;
using System.Collections;
using System.Collections.Generic;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class SpreadWorkTests
    {
        private long _now;
        private int _done;

        private IEnumerable Steps(int count, long each)
        {
            for (var i = 0; i < count; i++)
            {
                _now += each;
                _done++;
                yield return null;
            }
        }

        private SpreadWork Work(IEnumerable steps, long perFrame) => new SpreadWork(steps, perFrame, () => _now);

        [Fact]
        public void DoesNothingBeforeItIsContinued()
        {
            Work(Steps(3, 1), 10);
            Assert.Equal(0, _done);
        }

        [Fact]
        public void StopsForThisFrameWhenItsTimeIsUsedUp()
        {
            var work = Work(Steps(7, 2), 6);
            Assert.False(work.Continue());
            Assert.Equal(3, _done);
            Assert.False(work.Continue());
            Assert.Equal(6, _done);
            Assert.True(work.Continue());
            Assert.Equal(7, _done);
        }

        [Fact]
        public void DoesOneStepAFrameWhenEachTakesTooLong()
        {
            var work = Work(Steps(2, 50), 6);
            Assert.False(work.Continue());
            Assert.Equal(1, _done);
            Assert.False(work.Continue());
            Assert.Equal(2, _done);
            Assert.True(work.Continue());
        }

        [Fact]
        public void StaysFinished()
        {
            var work = Work(Steps(1, 1), 6);
            Assert.True(work.Continue());
            Assert.True(work.Continue());
            Assert.Equal(1, _done);
        }

        [Fact]
        public void IsFinishedAfterAStepThatFails()
        {
            IEnumerable Failing()
            {
                yield return null;
                throw new InvalidOperationException();
            }

            var work = Work(Failing(), 6);
            Assert.Throws<InvalidOperationException>(() => work.Continue());
            Assert.True(work.Continue());
        }

        [Fact]
        public void APartThatFailsDoesNotCostTheNextOnes()
        {
            var failed = new List<Exception>();
            var error = new InvalidOperationException();

            IEnumerable Failing()
            {
                _done++;
                yield return null;
                throw error;
            }

            var work = Work(SpreadWork.InTurn(new[] { Steps(1, 1), Failing(), Steps(2, 1) }, failed.Add), 100);
            Assert.True(work.Continue());
            Assert.Equal(4, _done);
            Assert.Same(error, Assert.Single(failed));
        }

        [Fact]
        public void EachPartIsMadeWhenItIsReached()
        {
            var made = 0;

            IEnumerable<IEnumerable> Parts()
            {
                for (var i = 0; i < 3; i++)
                {
                    made++;
                    yield return Steps(1, 50);
                }
            }

            var work = Work(SpreadWork.InTurn(Parts(), _ => { }), 6);
            Assert.False(work.Continue());
            Assert.Equal(1, made);
        }

        [Fact]
        public void ThereIsAStopBetweenTwoParts()
        {
            // These parts have no stop of their own.
            IEnumerable Slow()
            {
                _now += 50;
                _done++;
                yield break;
            }

            var work = Work(SpreadWork.InTurn(new[] { Slow(), Slow() }, _ => { }), 6);
            Assert.False(work.Continue());
            Assert.Equal(1, _done);
        }

        [Fact]
        public void PartsCanHavePartsOfTheirOwn()
        {
            var failed = new List<Exception>();

            IEnumerable Failing()
            {
                yield return null;
                throw new InvalidOperationException();
            }

            var inner = SpreadWork.InTurn(new[] { Failing(), Steps(1, 1) }, failed.Add);
            Assert.True(Work(SpreadWork.InTurn(new[] { inner, Steps(1, 1) }, failed.Add), 100).Continue());
            Assert.Equal(2, _done);
            Assert.Single(failed);
        }
    }
}
