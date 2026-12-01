using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class PlayerProfileRulesTests
    {
        [TestCase("Mira", NameCheck.Ok), TestCase("  Mira  ", NameCheck.Ok), TestCase("Jo-Ann", NameCheck.Ok), TestCase("O'Neil 2", NameCheck.Ok),
         TestCase("", NameCheck.Empty), TestCase("   ", NameCheck.Empty), TestCase(null, NameCheck.Empty),
         TestCase("A", NameCheck.TooShort), TestCase("ABCDEFGHIJKLM", NameCheck.TooLong), TestCase("ABCDEFGHIJKL", NameCheck.Ok),
         TestCase("Bad<name>", NameCheck.BadCharacter), TestCase("a\nb", NameCheck.BadCharacter), TestCase("--", NameCheck.BadCharacter),
         TestCase("x_y", NameCheck.BadCharacter)]
        public void Check(string name, NameCheck expected) => Assert.AreEqual(expected, PlayerProfileRules.Check(name));

        [Test] public void LengthIsMeasuredAfterTrim() => Assert.AreEqual(NameCheck.Ok, PlayerProfileRules.Check("  ABCDEFGHIJKL  "));

        [Test] public void Messages_ExistForEveryFailure()
        {
            Assert.IsEmpty(PlayerProfileRules.Message(NameCheck.Ok));
            foreach (NameCheck c in new[] { NameCheck.Empty, NameCheck.TooShort, NameCheck.TooLong, NameCheck.BadCharacter })
                Assert.IsNotEmpty(PlayerProfileRules.Message(c));
        }

        [Test] public void NameOrDefault_OldSavesGetTheDefault()
        {
            Assert.AreEqual("Farmer", PlayerProfileRules.NameOrDefault(null));
            Assert.AreEqual("Farmer", PlayerProfileRules.NameOrDefault(""));
            Assert.AreEqual("Mira", PlayerProfileRules.NameOrDefault(" Mira "));
            Assert.AreEqual("Farmer", PlayerProfileRules.NameOrDefault("<b>"));
        }

        [Test] public void HasProfile_OnlyWhenANameIsSaved()
        {
            Assert.IsFalse(PlayerProfileRules.HasProfile(null));
            Assert.IsFalse(PlayerProfileRules.HasProfile(""));
            Assert.IsTrue(PlayerProfileRules.HasProfile("Mira"));
        }

        [Test] public void CloudRestore_AdoptsNameAndLook()
        {
            // Mirrors AdoptCloud: cloud copy wins when it carries a name, with the same sanitising as the local load.
            string cloudName = "Mira"; int cloudLook = 2;
            string name = "Farmer"; int look = 0;
            if (PlayerProfileRules.HasProfile(cloudName)) { name = PlayerProfileRules.NameOrDefault(cloudName); look = PlayerProfileRules.ClampLook(cloudLook); }
            Assert.AreEqual("Mira", name);
            Assert.AreEqual(2, look);
        }

        [Test] public void SaveBlock_ClearsForNewGameOnDeletedSlot()
        {
            SaveSlots.SaveBlockedSlot = 1;
            Assert.IsTrue(SaveSlots.IsSaveBlocked(1));
            SaveSlots.SaveBlockedSlot = 0;
            Assert.IsFalse(SaveSlots.IsSaveBlocked(1));
        }

        [TestCase(-1, 0), TestCase(0, 0), TestCase(3, 3), TestCase(4, 0), TestCase(99, 0)]
        public void ClampLook(int input, int expected) => Assert.AreEqual(expected, PlayerProfileRules.ClampLook(input));
    }
}
