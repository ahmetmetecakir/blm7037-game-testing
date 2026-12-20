using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RGame.Framework;
using RGame.RoguelikeKit;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameTests.Performance
{
    [Category("Equivalence")]
    public class SpatialGridEquivalenceTests
    {
        private sealed class TestDummyEnemy : BaseEnemy
        {
            protected override void Start() { }
            protected override void FixedUpdate() { }
            protected override void Move() { }
        }

        private sealed class TestPoolableItem : MonoBehaviour, IPoolR
        {
            public string Key { get; set; }
            public int RequestCount { get; private set; }
            public int ReturnCount { get; private set; }

            public void Request()
            {
                RequestCount++;
            }

            public void Return()
            {
                ReturnCount++;
            }
        }

        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                Object obj = _createdObjects[i];
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            _createdObjects.Clear();
        }

        [TestCase(300, 42)]
        [TestCase(1000, 101)]
        [TestCase(2000, 202)]
        public void SpatialGrid_ReturnsExactSameTop10Enemies_AsLinearScan(int enemyCount, int seed)
        {
            EnemySystem enemySystem = CreateEnemySystem();
            var rng = new System.Random(seed);

            for (int i = 0; i < enemyCount; i++)
            {
                float px = (float)(rng.NextDouble() * 60.0 - 30.0);
                float py = (float)(rng.NextDouble() * 40.0 - 20.0);
                TestDummyEnemy enemy = CreateEnemy($"Enemy_{i}", new Vector3(px, py, 0f));
                enemySystem.AddEnemy(enemy);
            }

            Vector3[] origins =
            {
                Vector3.zero,
                new Vector3(10f, -8f, 0f),
                new Vector3(-15f, 12f, 0f),
                new Vector3(100f, 100f, 0f)
            };
            Vector2[] windows =
            {
                new Vector2(12f, 7f),
                new Vector2(12f, 8f)
            };

            List<BaseEnemy> buffer = new List<BaseEnemy>(16);

            foreach (Vector3 origin in origins)
            {
                foreach (Vector2 window in windows)
                {
                    enemySystem.UseSpatialGrid = false;
                    List<BaseEnemy> v1List = enemySystem.GetNearestEnemies(origin, window.x, window.y);

                    enemySystem.UseSpatialGrid = true;
                    enemySystem.SyncSpatialGrid();
                    List<BaseEnemy> v2List = enemySystem.GetNearestEnemies(origin, window.x, window.y);

                    CollectionAssert.AreEqual(
                        v1List,
                        v2List,
                        $"Mismatch in GetNearestEnemies for count={enemyCount}, seed={seed}, origin={origin}, window={window}");

                    int found = enemySystem.GetNearestEnemiesNonAlloc(origin, window.x, window.y, buffer);
                    Assert.AreEqual(v1List.Count, found);
                    CollectionAssert.AreEqual(
                        v1List,
                        buffer,
                        $"Mismatch in GetNearestEnemiesNonAlloc for count={enemyCount}, seed={seed}, origin={origin}, window={window}");
                }
            }
        }

        [Test]
        public void SpatialGrid_AfterEnemiesMoveAndSync_MatchesLinearScan()
        {
            EnemySystem enemySystem = CreateEnemySystem();
            var enemies = new List<TestDummyEnemy>(300);
            var rng = new System.Random(777);

            for (int i = 0; i < 300; i++)
            {
                float px = (float)(rng.NextDouble() * 50.0 - 25.0);
                float py = (float)(rng.NextDouble() * 50.0 - 25.0);
                TestDummyEnemy enemy = CreateEnemy($"MovingEnemy_{i}", new Vector3(px, py, 0f));
                enemies.Add(enemy);
                enemySystem.AddEnemy(enemy);
            }

            enemySystem.UseSpatialGrid = true;
            enemySystem.SyncSpatialGrid();

            for (int i = 0; i < enemies.Count; i++)
            {
                float nx = (float)(rng.NextDouble() * 50.0 - 25.0);
                float ny = (float)(rng.NextDouble() * 50.0 - 25.0);
                enemies[i].transform.position = new Vector3(nx, ny, 0f);
            }

            enemySystem.SyncSpatialGrid();

            Vector3 origin = new Vector3(2f, -3f, 0f);
            List<BaseEnemy> v2List = enemySystem.GetNearestEnemies(origin, 12f, 7f);

            enemySystem.UseSpatialGrid = false;
            List<BaseEnemy> v1List = enemySystem.GetNearestEnemies(origin, 12f, 7f);

            CollectionAssert.AreEqual(v1List, v2List);
        }

        [Test]
        public void SpatialGrid_AfterEnemyRemoval_MatchesLinearScan()
        {
            EnemySystem enemySystem = CreateEnemySystem();
            var enemies = new List<TestDummyEnemy>(200);
            var rng = new System.Random(999);

            enemySystem.UseSpatialGrid = true;

            for (int i = 0; i < 200; i++)
            {
                float px = (float)(rng.NextDouble() * 40.0 - 20.0);
                float py = (float)(rng.NextDouble() * 40.0 - 20.0);
                TestDummyEnemy enemy = CreateEnemy($"RemovableEnemy_{i}", new Vector3(px, py, 0f));
                enemies.Add(enemy);
                enemySystem.AddEnemy(enemy);
            }

            for (int i = 0; i < 50; i++)
            {
                enemySystem.RemoveEnemy(enemies[i]);
            }

            Vector3 origin = Vector3.zero;
            List<BaseEnemy> v2List = enemySystem.GetNearestEnemies(origin, 12f, 7f);

            enemySystem.UseSpatialGrid = false;
            List<BaseEnemy> v1List = enemySystem.GetNearestEnemies(origin, 12f, 7f);

            Assert.AreEqual(150, enemySystem.ActiveEnemyCount);
            CollectionAssert.AreEqual(v1List, v2List);
        }

        [UnityTest]
        public IEnumerator PoolRuntimeSO_V0_V1_V2_Modes_AndNullReturn_BehaveCorrectly()
        {
            GameObject prefab = new GameObject("TestPoolPrefab");
            prefab.AddComponent<TestPoolableItem>();
            _createdObjects.Add(prefab);

            // V0: No pooling (Request instantiates fresh, Return destroys)
            PoolRuntimeSO v0Pool = CreatePoolRuntime(prefab, "TestKey", preloadAmount: 2, usePooling: false, useCachedInterface: false);
            GameObject v0First = v0Pool.Request("TestKey");
            Assert.IsNotNull(v0First);
            Assert.AreEqual(1, v0First.GetComponent<TestPoolableItem>().RequestCount);
            v0Pool.Return(v0First);
            Assert.IsFalse(v0First.activeSelf, "V0 Return should deactivate the object immediately.");

            GameObject v0Second = v0Pool.Request("TestKey");
            Assert.IsNotNull(v0Second);
            Assert.AreNotSame(v0First, v0Second);
            v0Pool.RecycleAll("TestKey");

            yield return null;

            Assert.IsTrue(v0First == null, "V0 Return should destroy the returned object when UsePooling is false.");
            Assert.IsTrue(v0Second == null, "V0 RecycleAll should destroy active objects when UsePooling is false.");

            // V1: Original pooling (reuses exact same GameObject)
            PoolRuntimeSO v1Pool = CreatePoolRuntime(prefab, "TestKey", preloadAmount: 1, usePooling: true, useCachedInterface: false);
            GameObject v1First = v1Pool.Request("TestKey");
            Assert.IsNotNull(v1First);
            TestPoolableItem v1Item = v1First.GetComponent<TestPoolableItem>();
            Assert.AreEqual(1, v1Item.RequestCount);
            v1Pool.Return(v1First);
            Assert.AreEqual(1, v1Item.ReturnCount);
            Assert.IsFalse(v1First.activeSelf);

            GameObject v1Reused = v1Pool.Request("TestKey");
            Assert.AreSame(v1First, v1Reused);
            Assert.AreEqual(2, v1Item.RequestCount);

            // V2: Pooling + cached IPoolR interface + safe Return(null)
            PoolRuntimeSO v2Pool = CreatePoolRuntime(prefab, "TestKey", preloadAmount: 1, usePooling: true, useCachedInterface: true);
            GameObject v2First = v2Pool.Request("TestKey");
            Assert.IsNotNull(v2First);
            TestPoolableItem v2Item = v2First.GetComponent<TestPoolableItem>();
            Assert.AreEqual(1, v2Item.RequestCount);
            v2Pool.Return(v2First);
            Assert.AreEqual(1, v2Item.ReturnCount);

            GameObject v2Reused = v2Pool.Request("TestKey");
            Assert.AreSame(v2First, v2Reused);
            Assert.AreEqual(2, v2Item.RequestCount);

            LogAssert.Expect(LogType.Error, $"[{nameof(PoolRuntimeSO)}] Cannot return null object to pool");
            Assert.DoesNotThrow(() => v2Pool.Return(null));
        }

        private EnemySystem CreateEnemySystem()
        {
            EnemySystem system = ScriptableObject.CreateInstance<EnemySystem>();
            _createdObjects.Add(system);
            return system;
        }

        private TestDummyEnemy CreateEnemy(string name, Vector3 position)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            _createdObjects.Add(go);
            return go.AddComponent<TestDummyEnemy>();
        }

        private PoolRuntimeSO CreatePoolRuntime(GameObject prefab, string key, int preloadAmount, bool usePooling, bool useCachedInterface)
        {
            GameObject root = new GameObject($"PoolRoot_{key}_{(usePooling ? (useCachedInterface ? "V2" : "V1") : "V0")}");
            _createdObjects.Add(root);

            PoolRuntimeSO pool = ScriptableObject.CreateInstance<PoolRuntimeSO>();
            _createdObjects.Add(pool);

            pool.UsePooling = usePooling;
            pool.UseCachedPoolInterface = useCachedInterface;
            pool.Initialize(root.transform);
            pool.Register(new PoolDefinition(key, new SolePool(prefab, preloadAmount)));
            return pool;
        }
    }
}
