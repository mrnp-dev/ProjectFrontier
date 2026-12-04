namespace ProjectFrontier.Net
{
    /// <summary>One full-screen menu page at a time (#194). Flow: Home -> Slots -> Creation -> Game; Home -> Settings; Slots -> Map -> Game.</summary>
    public enum MenuPage { Home, Slots, Creation, Map, Settings, Game }

    /// <summary>Pure navigation rules: which page is shown given what is open, what BACK does, what is visible. No engine types.</summary>
    public static class MenuPages
    {
        /// <summary>The page that wins when several flags are set; deepest page first so a stale flag can never hide the front page.</summary>
        public static MenuPage Resolve(bool inGameplay, bool settingsOpen, bool creationOpen, bool mapOpen, bool slotsOpen)
        {
            if (inGameplay) return MenuPage.Game;
            if (settingsOpen) return MenuPage.Settings;
            if (creationOpen) return MenuPage.Creation;
            if (mapOpen) return MenuPage.Map;
            if (slotsOpen) return MenuPage.Slots;
            return MenuPage.Home;
        }

        /// <summary>BACK goes exactly one step. Home has no parent (it runs the quit-hint rule); Game has no menu parent.</summary>
        public static MenuPage Back(MenuPage page)
        {
            switch (page)
            {
                case MenuPage.Creation: return MenuPage.Slots;
                case MenuPage.Map: return MenuPage.Slots;
                case MenuPage.Slots: return MenuPage.Home;
                case MenuPage.Settings: return MenuPage.Home;
                default: return page;
            }
        }

        public static bool HasParent(MenuPage page) => Back(page) != page;

        /// <summary>Only the current page is visible; the game HUD shows only in Game.</summary>
        public static bool IsVisible(MenuPage shown, MenuPage page) => shown == page;
        public static bool HomeContentVisible(MenuPage shown) => shown == MenuPage.Home;
        public static bool HudVisible(MenuPage shown) => shown == MenuPage.Game;

        /// <summary>Gameplay HUD (status, energy, toolbar, hints) shows while a run is active or paused, never on the title/menus/end screens.</summary>
        public static bool GameplayHudVisible(bool running, bool paused) => running || paused;
    }
}
