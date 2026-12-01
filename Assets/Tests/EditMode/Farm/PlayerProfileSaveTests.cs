using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class PlayerProfileSaveTests
    {
        [Test] public void FarmSave_OldJsonLoadsWithDefaults()
        {
            var d = UnityEngine.JsonUtility.FromJson<FarmSaveData>("{\"lastDay\":4}");
            Assert.IsTrue(string.IsNullOrEmpty(d.playerName));
            Assert.AreEqual(0, d.look);
        }

        [Test] public void FarmSave_RoundTripsNameAndLook()
        {
            var d = new FarmSaveData { playerName = "Mira", look = 2 };
            var back = UnityEngine.JsonUtility.FromJson<FarmSaveData>(UnityEngine.JsonUtility.ToJson(d));
            Assert.AreEqual("Mira", back.playerName);
            Assert.AreEqual(2, back.look);
        }

        [Test] public void FarmSave_LastArea_OldJsonEmptyAndRoundTrips()
        {
            Assert.IsTrue(string.IsNullOrEmpty(UnityEngine.JsonUtility.FromJson<FarmSaveData>("{\"lastDay\":4}").lastArea));
            var back = UnityEngine.JsonUtility.FromJson<FarmSaveData>(UnityEngine.JsonUtility.ToJson(new FarmSaveData { lastArea = "farm" }));
            Assert.AreEqual("farm", back.lastArea);
        }
    }
}
