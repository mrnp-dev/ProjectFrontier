using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    [TestFixture]
    public class LocalSaveStampTests
    {
        [Test]
        public void FailedWrite_LeavesStampUnchanged()
        {
            const long previous = 1_000;
            long stamp = LocalSaveStamp.Next(previous, writeOk: false, now: 2_000);
            Assert.AreEqual(previous, stamp);
        }

        [Test]
        public void SuccessfulWrite_AdvancesStamp()
        {
            const long previous = 1_000;
            const long now = 2_000;
            long stamp = LocalSaveStamp.Next(previous, writeOk: true, now: now);
            Assert.AreEqual(now, stamp);
        }

        [Test]
        public void FailedWriteThenSuccess_StampMovesOnlyOnSuccess()
        {
            long stamp = 1_000;
            stamp = LocalSaveStamp.Next(stamp, writeOk: false, now: 2_000);
            Assert.AreEqual(1_000, stamp);
            stamp = LocalSaveStamp.Next(stamp, writeOk: true, now: 3_000);
            Assert.AreEqual(3_000, stamp);
        }
    }
}
