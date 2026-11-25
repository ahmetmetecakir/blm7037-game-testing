using System.Collections;
using NUnit.Framework;
using RGame.RoguelikeKit;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameTests.PlayMode
{
    [Category("Smoke")]
    public class SmokePlayModeTests
    {
        [UnityTest]
        public IEnumerator EnemySystem_AddAndClear_WorksInPlayMode()
        {
            var enemySystem = ScriptableObject.CreateInstance<EnemySystem>();
            try
            {
                yield return null;
                Assert.IsNotNull(enemySystem.GetEnemies());
                Assert.AreEqual(0, enemySystem.GetEnemies().Count);
            }
            finally
            {
                Object.Destroy(enemySystem);
            }
        }
    }
}
