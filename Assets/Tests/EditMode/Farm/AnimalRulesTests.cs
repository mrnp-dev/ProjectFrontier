using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class AnimalRulesTests
    {
        [Test] public void Feed_ReturnsTrue_AndAddsFeedDuration()
        {
            var state = new AnimalState();
            bool fed = AnimalRules.Feed(state, AnimalTable.Chicken);
            Assert.IsTrue(fed);
            Assert.AreEqual(AnimalTable.Chicken.FeedDurationSec, state.FedRemainingSec);
        }

        [Test] public void Feed_StacksAndCapsAtMaxFedStack()
        {
            var state = new AnimalState();
            for (int i = 0; i < 10; i++)
                Assert.IsTrue(AnimalRules.Feed(state, AnimalTable.Chicken));
            Assert.AreEqual(AnimalTable.MaxFedStackSec, state.FedRemainingSec);
        }

        [Test] public void Feed_NullStateOrDef_ReturnsFalse()
        {
            Assert.IsFalse(AnimalRules.Feed(null, AnimalTable.Chicken));
            Assert.IsFalse(AnimalRules.Feed(new AnimalState(), null));
        }

        [Test] public void Feed_RemovedAnimal_ReturnsFalse()
        {
            var state = new AnimalState { Removed = true };
            Assert.IsFalse(AnimalRules.Feed(state, AnimalTable.Chicken));
            Assert.AreEqual(0f, state.FedRemainingSec);
        }

        [Test] public void Advance_TwoEggIntervalsFed_StoresTwoEggs()
        {
            var state = new AnimalState();
            AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, AnimalTable.Chicken.EggIntervalSec * 2f);
            Assert.AreEqual(2, state.EggsStored);
        }

        [Test] public void Advance_HungryForADay_NoEggsAndNoProgress()
        {
            var state = new AnimalState();
            AnimalRules.Advance(state, AnimalTable.Chicken, 86400f);
            Assert.AreEqual(0, state.EggsStored);
            Assert.AreEqual(0f, state.EggProgressSec);
        }

        [Test] public void Advance_PartialFed_OnlyFedTimeAccruesEggs()
        {
            var state = new AnimalState();
            AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, 3600f);
            Assert.AreEqual(3, state.EggsStored);
            Assert.AreEqual(0f, state.FedRemainingSec);
        }

        [Test] public void Advance_AtEggCap_ResetsProgressAndNoBacklog()
        {
            var state = new AnimalState();
            for (int i = 0; i < 10; i++) AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, AnimalTable.MaxElapsedSec);
            Assert.AreEqual(AnimalTable.Chicken.MaxEggsStored, state.EggsStored);
            Assert.AreEqual(0f, state.EggProgressSec);
        }

        [Test] public void Advance_SevenDayCatchUp_SingleCallReachesCap()
        {
            var state = new AnimalState();
            for (int i = 0; i < 10; i++) AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, 7f * 86400f);
            Assert.AreEqual(AnimalTable.Chicken.MaxEggsStored, state.EggsStored);
        }

        [Test] public void Advance_NegativeAndNaNNElapsed_ChangesNothing()
        {
            var state = new AnimalState();
            AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, AnimalTable.Chicken.EggIntervalSec);

            float fed = state.FedRemainingSec;
            float progress = state.EggProgressSec;
            int eggs = state.EggsStored;

            AnimalRules.Advance(state, AnimalTable.Chicken, -100f);
            Assert.AreEqual(fed, state.FedRemainingSec);
            Assert.AreEqual(progress, state.EggProgressSec);
            Assert.AreEqual(eggs, state.EggsStored);

            AnimalRules.Advance(state, AnimalTable.Chicken, float.NaN);
            Assert.AreEqual(fed, state.FedRemainingSec);
            Assert.AreEqual(progress, state.EggProgressSec);
            Assert.AreEqual(eggs, state.EggsStored);
        }

        [Test] public void Advance_HugeElapsed_DoesNotThrowAndReachesCap()
        {
            var state = new AnimalState();
            for (int i = 0; i < 10; i++) AnimalRules.Feed(state, AnimalTable.Chicken);
            Assert.DoesNotThrow(() => AnimalRules.Advance(state, AnimalTable.Chicken, float.MaxValue));
            Assert.AreEqual(AnimalTable.Chicken.MaxEggsStored, state.EggsStored);
        }

        [Test] public void Advance_ProgressCarriesAcrossCalls()
        {
            var state = new AnimalState();
            AnimalRules.Feed(state, AnimalTable.Chicken);
            float half = AnimalTable.Chicken.EggIntervalSec / 2f;

            AnimalRules.Advance(state, AnimalTable.Chicken, half);
            Assert.AreEqual(0, state.EggsStored);
            Assert.AreEqual(half, state.EggProgressSec);

            AnimalRules.Advance(state, AnimalTable.Chicken, half);
            Assert.AreEqual(1, state.EggsStored);
            Assert.AreEqual(0f, state.EggProgressSec);
        }

        [Test] public void CollectEggs_ReturnsStoredAndClears()
        {
            var state = new AnimalState { EggsStored = 3 };
            Assert.AreEqual(3, AnimalRules.CollectEggs(state));
            Assert.AreEqual(0, state.EggsStored);
            Assert.AreEqual(0, AnimalRules.CollectEggs(state));
            Assert.AreEqual(0, AnimalRules.CollectEggs(null));
        }

        [Test] public void Butcher_ReturnsMeatAndRemovesAnimal()
        {
            var state = new AnimalState { EggsStored = 2, FedRemainingSec = 100f, EggProgressSec = 50f };

            Assert.AreEqual(AnimalTable.Chicken.MeatYield, AnimalRules.Butcher(state, AnimalTable.Chicken));
            Assert.IsTrue(state.Removed);
            Assert.AreEqual(0, state.EggsStored);
            Assert.AreEqual(0f, state.FedRemainingSec);
            Assert.AreEqual(0f, state.EggProgressSec);

            Assert.AreEqual(0, AnimalRules.Butcher(state, AnimalTable.Chicken));
            Assert.IsFalse(AnimalRules.Feed(state, AnimalTable.Chicken));

            AnimalRules.Advance(state, AnimalTable.Chicken, 100000f);
            Assert.AreEqual(0, state.EggsStored);
            Assert.AreEqual(0f, state.FedRemainingSec);
            Assert.AreEqual(0f, state.EggProgressSec);
        }

        [Test] public void CanAddToCoop_BoundsByCapacity()
        {
            for (int i = 0; i < CoopDef.Standard.Capacity; i++)
                Assert.IsTrue(AnimalRules.CanAddToCoop(i, CoopDef.Standard));

            Assert.IsFalse(AnimalRules.CanAddToCoop(CoopDef.Standard.Capacity, CoopDef.Standard));
            Assert.IsFalse(AnimalRules.CanAddToCoop(-1, CoopDef.Standard));
            Assert.IsFalse(AnimalRules.CanAddToCoop(0, null));
        }

        [Test] public void AnimalTable_GetChicken_ReturnsChickenDefinition()
        {
            Assert.AreSame(AnimalTable.Chicken, AnimalTable.Get(AnimalKind.Chicken));
            Assert.IsFalse(string.IsNullOrEmpty(AnimalTable.Chicken.Id));
            Assert.IsNull(AnimalTable.Get((AnimalKind)99));
        }

        [Test] public void Advance_DoesNotAllocate()
        {
            var state = new AnimalState();
            for (int i = 0; i < 10; i++) AnimalRules.Feed(state, AnimalTable.Chicken);
            AnimalRules.Advance(state, AnimalTable.Chicken, 1f); // warm up JIT before measuring

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                AnimalRules.Advance(state, AnimalTable.Chicken, 1f);
            long after = System.GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0L, after - before);
        }
    }
}
