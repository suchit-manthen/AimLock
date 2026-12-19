using AimLock.Core;
using NUnit.Framework;

namespace AimLock.Tests.EditMode
{
    public class FovMathTests
    {
        [Test]
        public void ValorantFov_At16x9_Matches103HorizontalAnd7053Vertical()
        {
            double vFov = FovMath.HorizontalToVertical(103.0, FovMath.Aspect16x9);
            Assert.AreEqual(70.5328, vFov, 0.01);

            double hFov = FovMath.VerticalToHorizontal(70.5328, FovMath.Aspect16x9);
            Assert.AreEqual(103.0, hFov, 0.01);
        }

        [Test]
        public void Cs2Fov_HorPlusFrom4x3_Matches10626HorizontalAt16x9()
        {
            var cs2Config = new FovConfig { Mode = "hor_plus_from_4x3", BaseHFovDeg = 90.0 };
            double vFov = FovMath.ComputeVerticalFov(cs2Config, FovMath.Aspect16x9);
            double hFov16x9 = FovMath.VerticalToHorizontal(vFov, FovMath.Aspect16x9);
            double hFov4x3 = FovMath.VerticalToHorizontal(vFov, FovMath.Aspect4x3);

            Assert.AreEqual(73.7398, vFov, 0.01);
            Assert.AreEqual(106.2602, hFov16x9, 0.01);
            Assert.AreEqual(90.0, hFov4x3, 0.01);
        }

        [Test]
        public void DeadlockFov_UserHorizontalSlider_ClampsAndConverts()
        {
            var dlConfig = new FovConfig
            {
                Mode = "user_horizontal",
                HFovDeg = 90.0,
                MinHFovDeg = 70.0,
                MaxHFovDeg = 110.0
            };

            double vFov90 = FovMath.ComputeVerticalFov(dlConfig, FovMath.Aspect16x9, 90.0);
            Assert.AreEqual(90.0, FovMath.VerticalToHorizontal(vFov90, FovMath.Aspect16x9), 0.01);

            // Clamped at upper bound 110
            double vFovClamped = FovMath.ComputeVerticalFov(dlConfig, FovMath.Aspect16x9, 140.0);
            Assert.AreEqual(110.0, FovMath.VerticalToHorizontal(vFovClamped, FovMath.Aspect16x9), 0.01);
        }
    }
}
