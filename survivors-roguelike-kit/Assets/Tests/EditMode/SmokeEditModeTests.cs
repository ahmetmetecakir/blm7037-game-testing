using NUnit.Framework;
using RGame.RoguelikeKit;
using UnityEngine;

namespace GameTests.EditMode
{
    [Category("Smoke")]
    public class SmokeEditModeTests
    {
        [Test]
        public void GlobalConfigSO_OnGameStart_ResetsScoreCounters()
        {
            var config = ScriptableObject.CreateInstance<GlobalConfigSO>();
            try
            {
                config.CurrentGetKill = 42;
                config.CurrentGetGold = 250;

                config.OnGameStart();

                Assert.AreEqual(0, config.CurrentGetKill);
                Assert.AreEqual(0, config.CurrentGetGold);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
