using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Tests
{
    public class MenuPagesTests
    {
        [Test] public void Resolve_NothingOpen_IsHome() => Assert.AreEqual(MenuPage.Home, MenuPages.Resolve(false, false, false, false, false));

        [Test] public void Resolve_PicksOnePage_DeepestFirst()
        {
            Assert.AreEqual(MenuPage.Slots, MenuPages.Resolve(false, false, false, false, true));
            Assert.AreEqual(MenuPage.Creation, MenuPages.Resolve(false, false, true, false, true));
            Assert.AreEqual(MenuPage.Map, MenuPages.Resolve(false, false, false, true, true));
            Assert.AreEqual(MenuPage.Settings, MenuPages.Resolve(false, true, false, false, true));
            Assert.AreEqual(MenuPage.Game, MenuPages.Resolve(true, true, true, true, true));
        }

        [Test] public void Back_GoesOneStep()
        {
            Assert.AreEqual(MenuPage.Slots, MenuPages.Back(MenuPage.Creation));
            Assert.AreEqual(MenuPage.Slots, MenuPages.Back(MenuPage.Map));
            Assert.AreEqual(MenuPage.Home, MenuPages.Back(MenuPage.Slots));
            Assert.AreEqual(MenuPage.Home, MenuPages.Back(MenuPage.Settings));
            Assert.AreEqual(MenuPage.Home, MenuPages.Back(MenuPage.Home));
            Assert.IsFalse(MenuPages.HasParent(MenuPage.Home));
            Assert.IsTrue(MenuPages.HasParent(MenuPage.Creation));
        }

        [Test] public void Back_FromCreationTwice_ReachesHome()
        {
            MenuPage p = MenuPage.Creation;
            p = MenuPages.Back(p); Assert.AreEqual(MenuPage.Slots, p);
            p = MenuPages.Back(p); Assert.AreEqual(MenuPage.Home, p);
        }

        [Test] public void OnlyTheShownPageIsVisible_HudOnlyInGame()
        {
            foreach (MenuPage shown in System.Enum.GetValues(typeof(MenuPage)))
            {
                int visible = 0;
                foreach (MenuPage p in System.Enum.GetValues(typeof(MenuPage))) if (MenuPages.IsVisible(shown, p)) visible++;
                Assert.AreEqual(1, visible);
                Assert.AreEqual(shown == MenuPage.Home, MenuPages.HomeContentVisible(shown));
                Assert.AreEqual(shown == MenuPage.Game, MenuPages.HudVisible(shown));
            }
        }
    }
}
