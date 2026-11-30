using NUnit.Framework;
using ProjectFrontier.Combat;

namespace ProjectFrontier.Combat.Tests
{
    public class AttackContextTests
    {
        private const float N = AttackContext.None;

        [Test] public void NothingNear_Attacks() => Assert.AreEqual(AttackMode.Attack, AttackContext.Resolve(N, N, false));

        [Test] public void PickupInReach_PicksUp() => Assert.AreEqual(AttackMode.PickUp, AttackContext.Resolve(N, 1.0f, false));

        [Test] public void PickupOutOfReach_Attacks() => Assert.AreEqual(AttackMode.Attack, AttackContext.Resolve(N, 1.5f, false));

        [Test] public void PickupBoundary_IsInclusive() => Assert.AreEqual(AttackMode.PickUp, AttackContext.Resolve(N, AttackContext.PickupReach, false));

        [Test] public void HeldTool_UsedWhenNoPickupOrEnemy() => Assert.AreEqual(AttackMode.UseTool, AttackContext.Resolve(N, N, true));

        [Test] public void PickupBeatsTool() => Assert.AreEqual(AttackMode.PickUp, AttackContext.Resolve(N, 0.5f, true));

        [Test] public void EngagedEnemy_BeatsPickupAndTool()
        {
            Assert.AreEqual(AttackMode.Attack, AttackContext.Resolve(1.0f, 0.5f, true));
            Assert.AreEqual(AttackMode.Attack, AttackContext.Resolve(AttackContext.EngagedRange, 0.5f, false));
        }

        [Test] public void DistantEnemy_DoesNotBlockPickup() => Assert.AreEqual(AttackMode.PickUp, AttackContext.Resolve(5f, 0.5f, false));

        [Test] public void Labels_AreStableAndCached()
        {
            Assert.AreEqual("ATTACK", AttackContext.Label(AttackMode.Attack));
            Assert.AreEqual("TAKE", AttackContext.Label(AttackMode.PickUp));
            Assert.AreEqual("USE", AttackContext.Label(AttackMode.UseTool));
            Assert.AreSame(AttackContext.Label(AttackMode.PickUp), AttackContext.Label(AttackMode.PickUp));
        }

        [Test] public void OnlyAttackRepeatsWhileHeld()
        {
            Assert.IsTrue(AttackContext.RepeatsWhileHeld(AttackMode.Attack));
            Assert.IsFalse(AttackContext.RepeatsWhileHeld(AttackMode.PickUp));
            Assert.IsFalse(AttackContext.RepeatsWhileHeld(AttackMode.UseTool));
        }
    }
}
