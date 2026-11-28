using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ProjectFrontier.Llm.Tests
{
    /// <summary>
    /// #36: the shipped persona assets (original cast + Tobin, Cassian, Greta) fit the prompt token budget, and the
    /// new adventurers' chat turns are counted in usage stats like everyone else's.
    /// </summary>
    public class PersonaBudgetTests
    {
        private const string PersonaDir = "Assets/Data/Personas";
        private static readonly string[] Cast = { "Bram", "Mira", "Aldric", "Lyra", "Pip", "Tobin", "Cassian", "Greta" };
        private static readonly string[] NewAdventurers = { "Tobin", "Cassian", "Greta" };

        private static string[] Strings(SerializedObject so, string name)
        {
            SerializedProperty p = so.FindProperty(name);
            var list = new string[p.arraySize];
            for (int i = 0; i < p.arraySize; i++) list[i] = p.GetArrayElementAtIndex(i).stringValue;
            return list;
        }

        /// <summary>Card text for a shipped persona asset, rendered exactly as NpcPersona.ToPromptCard() does.</summary>
        private static (string id, string card, SerializedObject so) LoadCard(string assetName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{PersonaDir}/{assetName}.asset");
            Assert.IsNotNull(asset, $"{assetName}.asset missing; run ProjectFrontier/Rebuild Milestone 1 Village Scene");
            var so = new SerializedObject(asset);
            string card = PersonaCardFormatter.Build(
                so.FindProperty("displayName").stringValue,
                so.FindProperty("roleTitle").stringValue,
                so.FindProperty("personality").stringValue,
                so.FindProperty("speechStyle").stringValue,
                Strings(so, "knowledge"), Strings(so, "opinions"), Strings(so, "hooks"));
            return (so.FindProperty("npcId").stringValue, card, so);
        }

        private static List<ChatMessage> History(int pairs, int words)
        {
            var list = new List<ChatMessage>();
            for (int i = 0; i < pairs; i++)
            {
                list.Add(new ChatMessage(ChatRole.User, $"question {i} " + string.Join(" ", Enumerable.Repeat("word", words))));
                list.Add(new ChatMessage(ChatRole.Assistant, $"answer {i} " + string.Join(" ", Enumerable.Repeat("word", words))));
            }
            return list;
        }

        [Test]
        public void EveryShippedPersonaCard_IsWithinTheCardBudget()
        {
            var report = new List<string>();
            foreach (string name in Cast)
            {
                var (id, card, _) = LoadCard(name);
                int tokens = TokenEstimator.Estimate(card);
                report.Add($"{id}={tokens}");
                Assert.LessOrEqual(tokens, PersonaCardFormatter.MaxCardTokens, $"{name} card is {tokens} tokens:\n{card}");
            }
            TestContext.WriteLine("Persona card tokens (est): " + string.Join(", ", report));
        }

        [Test]
        public void FullGroundedTurn_ForEachNewAdventurer_StaysWithinInputBudget()
        {
            foreach (string name in NewAdventurers)
            {
                var (id, card, so) = LoadCard(name);
                var ctx = new TurnPromptBuilder.Context
                {
                    NpcId = id,
                    NpcDisplayName = so.FindProperty("displayName").stringValue,
                    PersonaCard = card,
                    NowLine = TurnPromptBuilder.BuildNowLine(3, "Evening", "the Village Square", 2, 5),
                    StandingLine = "Standing: Neutral (trust 4, affection 2, respect -3)",
                    RumorLine = "RUMOR: Mira says the player mocked Tobin for being scared (you mostly believe Mira).",
                    History = History(7, 24),
                    PlayerMessage = "Will you stand with us when the raiders come tonight?"
                };
                LlmRequest req = new TurnPromptBuilder().Build(ctx);
                TestContext.WriteLine($"{id}: input={req.EstimatedInputTokens} (budget {TurnPromptBuilder.DefaultInputBudget})");
                Assert.LessOrEqual(req.EstimatedInputTokens, TurnPromptBuilder.DefaultInputBudget, name);
                Assert.LessOrEqual(req.MaxTokens, TurnPromptBuilder.DefaultMaxOutputTokens, name);
            }
        }

        [Test]
        public void NewAdventurerPersonas_HaveIdsGreetingsAndQuickReplies()
        {
            var expected = new Dictionary<string, string> { { "Tobin", "tobin" }, { "Cassian", "cassian" }, { "Greta", "greta" } };
            foreach (var kv in expected)
            {
                var (id, card, so) = LoadCard(kv.Key);
                Assert.AreEqual(kv.Value, id);
                Assert.GreaterOrEqual(so.FindProperty("greetingLines").arraySize, 1, kv.Key);
                Assert.GreaterOrEqual(so.FindProperty("starterQuickReplies").arraySize, 2, kv.Key);
                StringAssert.StartsWith($"You are {kv.Key}, ", card);
            }
            // The personality shows up in the card the model sees.
            StringAssert.Contains("scares easily", LoadCard("Tobin").card);
            StringAssert.Contains("audience", LoadCard("Cassian").card);
            StringAssert.Contains("Hard to rattle", LoadCard("Greta").card);
        }

        [Test]
        public void ChatTurnWithANewAdventurer_IsCountedInUsageStats()
        {
            SynchronizationContext saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                var builtIn = new MockLlmProvider { SimulatedLatencyMs = 0 };
                var svc = new LlmTurnService(builtIn, builtIn, 5f, () => true);
                var ctx = new TurnPromptBuilder.Context
                {
                    NpcId = "tobin", NpcDisplayName = "Tobin", PersonaCard = LoadCard("Tobin").card,
                    History = new List<ChatMessage>(), PlayerMessage = "You'll be fine. I believe in you."
                };
                LlmTurnResult res = svc.RunTurnAsync(new TurnPromptBuilder().Build(ctx)).GetAwaiter().GetResult();
                Assert.IsFalse(string.IsNullOrWhiteSpace(res.Dialogue));
                Assert.AreEqual(1, svc.Usage.Turns);
                Assert.Greater(svc.Usage.TotalPromptTokens, 0);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(saved);
            }
        }
    }
}
