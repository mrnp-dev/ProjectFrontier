namespace ProjectFrontier.Llm
{
    /// <summary>
    /// Slot for LLM settings baked into the owner's personal development builds (#36). Only the generated,
    /// git-ignored <c>Assets/DevLocal/DevKeyEmbedded.cs</c> calls <see cref="Register"/>; that file is written by the
    /// "Android Dev APK (embed local key)" build step from local untracked config and compiles only under
    /// <c>DEVELOPMENT_BUILD &amp;&amp; !UNITY_EDITOR</c>. Release builds refuse to build while that file exists.
    /// Removing embedded keys before any external release is #38 (server proxy).
    /// </summary>
    public static class EmbeddedDevLlmConfig
    {
        public static string Mode { get; private set; }
        public static string BaseUrl { get; private set; }
        public static string Model { get; private set; }
        public static string ApiKey { get; private set; }
        public static string ReasoningEffort { get; private set; }

        public static bool IsRegistered => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(BaseUrl);

        public static void Register(string mode, string baseUrl, string model, string apiKey, string reasoningEffort)
        {
            Mode = mode;
            BaseUrl = baseUrl;
            Model = model;
            ApiKey = apiKey;
            ReasoningEffort = reasoningEffort;
        }

        /// <summary>For tests.</summary>
        public static void Clear() => Register(null, null, null, null, null);

        /// <summary>
        /// Fills <paramref name="cfg"/> from the embedded values when they are registered and the device's own config
        /// has no key (an explicit frontier_llm.json on the device wins). Returns true when applied.
        /// </summary>
        public static bool TryApply(LlmEndpointConfig cfg)
        {
            if (cfg == null || !IsRegistered) return false;
            if (!string.IsNullOrWhiteSpace(cfg.apiKey)) return false;
            cfg.mode = string.IsNullOrWhiteSpace(Mode) ? nameof(LlmMode.DirectDev) : Mode;
            cfg.baseUrl = BaseUrl;
            if (!string.IsNullOrWhiteSpace(Model)) cfg.model = Model;
            cfg.apiKey = ApiKey;
            if (!string.IsNullOrWhiteSpace(ReasoningEffort)) cfg.reasoningEffort = ReasoningEffort;
            else if (!cfg.HasReasoningEffort && LlmEndpointConfig.IsDefaultReasoningModel(cfg.model)) cfg.reasoningEffort = "low";
            return true;
        }
    }
}
