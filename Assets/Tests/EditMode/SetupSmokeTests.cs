using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AimLock.Tests.EditMode
{
    public class SetupSmokeTests
    {
        [TestCase("cs2.json", 0.022)]
        [TestCase("valorant.json", 0.07)]
        [TestCase("deadlock.json", 0.044)]
        public void StreamingAssetsProfiles_ExistAndContainExpectedYaw(string fileName, double expectedYaw)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "profiles", fileName);
            Assert.IsTrue(File.Exists(path), $"Profile missing at {path}");

            JObject json = JObject.Parse(File.ReadAllText(path));
            double yaw = json.Value<double>("yawDegPerCount");
            Assert.AreEqual(expectedYaw, yaw, 1e-9);
        }
    }
}
