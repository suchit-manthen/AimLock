using AimLock.Core;
using NUnit.Framework;

namespace AimLock.Tests.EditMode
{
    public class CrosshairPresetTests
    {
        [Test]
        public void PresetsCatalog_LoadsAllThreeGames()
        {
            var presets = CrosshairRepository.LoadAll();
            Assert.GreaterOrEqual(presets.Count, 9);

            Assert.IsTrue(presets.Exists(p => p.Game == "valorant"), "Missing Valorant crosshair presets");
            Assert.IsTrue(presets.Exists(p => p.Game == "cs2"), "Missing CS2 crosshair presets");
            Assert.IsTrue(presets.Exists(p => p.Game == "deadlock"), "Missing Deadlock crosshair presets");
        }

        [Test]
        public void ProfilesRepository_LoadsAllThreeGamesWithCorrectCameraModes()
        {
            var profiles = GameProfileRepository.LoadAll();
            var val = GameProfileRepository.FindById(profiles, "valorant");
            var cs2 = GameProfileRepository.FindById(profiles, "cs2");
            var dl = GameProfileRepository.FindById(profiles, "deadlock");

            Assert.IsFalse(val.IsThirdPerson);
            Assert.IsFalse(cs2.IsThirdPerson);
            Assert.IsTrue(dl.IsThirdPerson);
        }
    }
}
