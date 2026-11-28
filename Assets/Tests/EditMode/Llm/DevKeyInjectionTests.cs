using NUnit.Framework;

namespace ProjectFrontier.Llm.Tests
{
    /// <summary>#36: build-time key injection for the owner's personal development builds. Uses fake keys only.</summary>
    public class DevKeyInjectionTests
    {
        private const string FakeKey = "FAKE-not-a-real-key-0123456789";

        private static LlmEndpointConfig Groq(string key = FakeKey) => new LlmEndpointConfig
        {
            mode = "DirectDev", baseUrl = "https://api.groq.com/openai/v1", model = "openai/gpt-oss-20b", apiKey = key
        };

        [TearDown]
        public void TearDown() => EmbeddedDevLlmConfig.Clear();

        // ------------------------------------------------------------------ generator

        [Test]
        public void Generator_WritesDevelopmentOnlySource_ThatRegistersTheValues()
        {
            Assert.IsTrue(DevKeySourceGenerator.TryGenerate(Groq(), out string src, out string err), err);
            StringAssert.Contains("#if DEVELOPMENT_BUILD && !UNITY_EDITOR", src);
            StringAssert.Contains("#endif", src);
            StringAssert.Contains("RuntimeInitializeLoadType.SubsystemRegistration", src);
            StringAssert.Contains("EmbeddedDevLlmConfig.Register(", src);
            StringAssert.Contains("\"" + FakeKey + "\"", src);
            StringAssert.Contains("DO NOT COMMIT", src);
            Assert.Less(src.IndexOf("#if DEVELOPMENT_BUILD"), src.IndexOf(FakeKey), "the key sits inside the guard");
        }

        [Test]
        public void Generator_RefusesUnusableConfig_WithoutEchoingTheKey()
        {
            var cases = new[]
            {
                new LlmEndpointConfig { mode = "BuiltIn", baseUrl = "https://x/v1", apiKey = FakeKey },
                new LlmEndpointConfig { mode = "Proxy", baseUrl = "https://x/v1", apiKey = FakeKey },
                new LlmEndpointConfig { mode = "DirectDev", baseUrl = "", apiKey = FakeKey },
                new LlmEndpointConfig { mode = "DirectDev", baseUrl = "http://127.0.0.1:8080/v1", apiKey = FakeKey },
                Groq(""),
                Groq("abc\"; System.Exit(); //"),
                Groq("abc\\u0022"),
                Groq("line\nbreak"),
            };
            foreach (var cfg in cases)
            {
                Assert.IsFalse(DevKeySourceGenerator.TryGenerate(cfg, out string src, out string err), cfg.ToString());
                Assert.IsNull(src);
                Assert.IsNotEmpty(err);
                StringAssert.DoesNotContain("FAKE", err);
                StringAssert.DoesNotContain("abc", err);
            }
        }

        [Test]
        public void GeneratedPath_IsUnderTheGitIgnoredDevLocalFolder()
        {
            Assert.AreEqual("Assets/DevLocal/DevKeyEmbedded.cs", DevKeySourceGenerator.GeneratedPath);
        }

        // ------------------------------------------------------------------ runtime overlay

        [Test]
        public void TryApply_DoesNothingWhenNothingIsEmbedded()
        {
            var cfg = new LlmEndpointConfig();
            Assert.IsFalse(EmbeddedDevLlmConfig.TryApply(cfg));
            Assert.AreEqual(LlmMode.BuiltIn, cfg.Mode);
            Assert.AreEqual("", cfg.apiKey);
        }

        [Test]
        public void TryApply_FillsADeviceWithNoConfig()
        {
            EmbeddedDevLlmConfig.Register("DirectDev", "https://api.groq.com/openai/v1", "openai/gpt-oss-20b", FakeKey, "");
            var cfg = new LlmEndpointConfig();
            Assert.IsTrue(EmbeddedDevLlmConfig.TryApply(cfg));
            Assert.AreEqual(LlmMode.DirectDev, cfg.Mode);
            Assert.AreEqual(FakeKey, cfg.apiKey);
            Assert.AreEqual("openai/gpt-oss-20b", cfg.model);
            Assert.AreEqual("low", cfg.reasoningEffort, "gpt-oss defaults to low reasoning effort");
            StringAssert.DoesNotContain(FakeKey, cfg.ToString(), "logs never show the key");
        }

        [Test]
        public void TryApply_ADeviceConfigWithItsOwnKeyWins()
        {
            EmbeddedDevLlmConfig.Register("DirectDev", "https://api.groq.com/openai/v1", "m", FakeKey, "");
            var cfg = Groq("device_key");
            cfg.baseUrl = "https://other/v1";
            Assert.IsFalse(EmbeddedDevLlmConfig.TryApply(cfg));
            Assert.AreEqual("device_key", cfg.apiKey);
            Assert.AreEqual("https://other/v1", cfg.baseUrl);
        }

        [Test]
        public void Register_WithoutUrlOrKey_IsNotRegistered()
        {
            EmbeddedDevLlmConfig.Register("DirectDev", "", "m", FakeKey, "");
            Assert.IsFalse(EmbeddedDevLlmConfig.IsRegistered);
            EmbeddedDevLlmConfig.Register("DirectDev", "https://x/v1", "m", " ", "");
            Assert.IsFalse(EmbeddedDevLlmConfig.IsRegistered);
        }
    }
}
