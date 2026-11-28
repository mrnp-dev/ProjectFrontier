using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ProjectFrontier.Social.Tests
{
    /// <summary>#36: the raid adventurers (Tobin, Cassian, Greta) take part in relationships, gossip and saves.</summary>
    public class RaidAdventurerSocialTests
    {
        private static readonly string[] NewIds = { "tobin", "cassian", "greta" };

        // Evening hubs from NpcScheduleTable after #36.
        private static readonly IReadOnlyList<IReadOnlyList<string>> EveningGroups = new List<IReadOnlyList<string>>
        {
            new List<string> { "bram", "mira", "aldric", "tobin" },      // Tavern
            new List<string> { "lyra", "pip", "cassian", "greta" }        // Square
        };

        [Test]
        public void TrustMatrix_CoversNewAdventurers_WithPersonalityWeights()
        {
            var m = GossipTrustMatrix.CreateDefault();
            foreach (string id in NewIds) Assert.GreaterOrEqual(m.IndexOf(id), 0, id);
            Assert.AreEqual(1f, m.Get("tobin", "tobin"), 1e-4f);
            Assert.Greater(m.Get("tobin", "mira"), m.Get("cassian", "mira"), "the Coward believes rumors more readily");
            Assert.AreEqual(0.8f, m.Get("greta", "aldric"), 1e-4f);
            Assert.Less(m.Get("greta", "cassian"), 0.3f, "the Veteran doesn't trust the braggart");
        }

        [Test]
        public void RumorCatalog_HasPhrasesForNewAdventurers()
        {
            foreach (string id in NewIds)
            {
                string bad = RumorCatalog.TagFor(id, false);
                string good = RumorCatalog.TagFor(id, true);
                Assert.AreNotEqual("was_rude_to_" + id, bad, id + " should have a specific negative tag");
                Assert.AreNotEqual("was_kind_to_" + id, good, id + " should have a specific positive tag");
                Assert.AreNotEqual(bad.Replace('_', ' '), RumorCatalog.Describe(bad, false));
            }
            Assert.AreEqual("mocked Tobin for being scared", RumorCatalog.Describe("mocked_tobin_nerves", false));
        }

        [Test]
        public void ChatWithTobin_SpreadsToTheTavernThatEvening()
        {
            var s = new SocialState();
            Rumor first = GossipEngine.RecordChatOutcome(s, "tobin", new AxisDeltas(-5, -5, -5));
            Assert.IsNotNull(first);
            Assert.AreEqual("mocked_tobin_nerves", first.tag);

            int transfers = GossipEngine.RunExchange(s, GossipTrustMatrix.CreateDefault(), EveningGroups);
            Assert.Greater(transfers, 0);
            Assert.IsNotNull(s.FindRumor("mira", "tobin", "mocked_tobin_nerves"), "Mira hears it at the Tavern");
            Assert.IsNull(s.FindRumor("lyra", "tobin", "mocked_tobin_nerves"), "the Square group wasn't there");
            Assert.Less(s.Get("mira").Trust, 0, "small bias against the player");
        }

        [Test]
        public void RumorAboutLyra_ReachesCassianAndGretaInTheSquare()
        {
            var s = new SocialState();
            var trust = GossipTrustMatrix.CreateDefault();
            GossipEngine.RecordAction(s, "lyra", "belittled_lyra", -0.6f, 0.8f);
            GossipEngine.RunExchange(s, trust, EveningGroups);

            Rumor cassian = s.FindRumor("cassian", "lyra", "belittled_lyra");
            Rumor greta = s.FindRumor("greta", "lyra", "belittled_lyra");
            Assert.IsNotNull(cassian);
            Assert.IsNotNull(greta);
            Assert.Greater(cassian.strength, greta.strength, "Cassian trusts Lyra more than Greta does");
        }

        [Test]
        public void NewAdventurers_RelationshipsRumorsAndMemories_SurviveSaveRoundTrip()
        {
            var s = new SocialState();
            s.ApplyDelta("tobin", new AxisDeltas(20, 10, 5), DeltaSource.Scripted);
            s.ApplyDelta("cassian", new AxisDeltas(-10, 0, 15), DeltaSource.Scripted);
            s.ApplyDelta("greta", new AxisDeltas(5, 5, 25), DeltaSource.Scripted);
            s.MarkMet("greta");
            GossipEngine.RecordAction(s, "cassian", "praised_cassian", 0.6f, 0.7f);
            s.Memory.Retain(new MemoryFact
            {
                holderId = "tobin", fromId = "tobin", text = "The player told Tobin he aims true.", day = 1,
                importance = 2, source = (int)MemorySource.PlayerChat, about = new[] { "player" }
            });

            string json = JsonUtility.ToJson(s.ToSaveData(7));
            var loaded = new SocialState();
            loaded.LoadFrom(JsonUtility.FromJson<SocialSaveData>(json));

            Assert.AreEqual(20, loaded.Get("tobin").Trust);
            Assert.AreEqual(15, loaded.Get("cassian").Respect);
            Assert.AreEqual(-10, loaded.Get("cassian").Trust);
            Assert.AreEqual(25, loaded.Get("greta").Respect);
            Assert.IsTrue(loaded.HasMet("greta"));
            Assert.IsNotNull(loaded.FindRumor("cassian", "cassian", "praised_cassian"));
            Assert.AreEqual("The player told Tobin he aims true.", loaded.Memory.For("tobin").Single().text);
        }
    }
}
