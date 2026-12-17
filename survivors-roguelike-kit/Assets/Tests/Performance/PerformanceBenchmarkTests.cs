using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using RGame.Framework;
using RGame.RoguelikeKit;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameTests.Performance
{
    public class PerformanceBenchmarkTests
    {
        private enum BenchmarkMode
        {
            V0_NoPool,
            V1_Original,
            V2_PoolAndGrid
        }

        private sealed class BenchmarkEnemy : BaseEnemy
        {
            public Vector2 Velocity;

            protected override void Start() { }
            protected override void FixedUpdate() { }
            protected override void Move() { }
        }

        private sealed class BenchmarkPooledObject : MonoBehaviour, IPoolR
        {
            public string Key { get; set; }
            public int ActivationCount { get; private set; }

            public void Request()
            {
                ActivationCount++;
            }

            public void Return()
            {
            }
        }

        private sealed class ArenaContext : IDisposable
        {
            public readonly GameObject Root;
            public readonly Camera Camera;
            public readonly EnemySystem EnemySystem;
            public readonly PoolRuntimeSO PoolRuntime;
            public readonly List<BenchmarkEnemy> Enemies = new List<BenchmarkEnemy>(2048);
            public readonly List<GameObject> Prefabs = new List<GameObject>(4);
            public readonly Sprite SharedSprite;
            public readonly GameObject[][] RingBuffer;

            public ArenaContext(int ringFrames, int poolBurstPerFrame)
            {
                Root = new GameObject("BenchmarkArenaRoot");

                GameObject camGo = new GameObject("BenchmarkCamera");
                camGo.transform.SetParent(Root.transform, false);
                camGo.transform.position = new Vector3(0f, 0f, -10f);
                Camera = camGo.AddComponent<Camera>();
                Camera.orthographic = true;
                Camera.orthographicSize = 12f;
                Camera.clearFlags = CameraClearFlags.SolidColor;
                Camera.backgroundColor = Color.black;

                EnemySystem = ScriptableObject.CreateInstance<EnemySystem>();
                PoolRuntime = ScriptableObject.CreateInstance<PoolRuntimeSO>();

                SharedSprite = Sprite.Create(
                    Texture2D.whiteTexture,
                    new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);

                RingBuffer = new GameObject[ringFrames][];
                for (int r = 0; r < ringFrames; r++)
                {
                    RingBuffer[r] = new GameObject[poolBurstPerFrame];
                }
            }

            public void Dispose()
            {
                if (PoolRuntime != null)
                {
                    PoolRuntime.Unregister(KeyProjectile);
                    PoolRuntime.Unregister(KeyDamagePopup);
                    PoolRuntime.Unregister(KeyExpOrb);
                    Object.DestroyImmediate(PoolRuntime);
                }

                if (EnemySystem != null)
                {
                    EnemySystem.ClearEnemies();
                    Object.DestroyImmediate(EnemySystem);
                }

                for (int i = 0; i < Prefabs.Count; i++)
                {
                    if (Prefabs[i] != null)
                    {
                        Object.DestroyImmediate(Prefabs[i]);
                    }
                }

                Prefabs.Clear();

                if (SharedSprite != null)
                {
                    Object.DestroyImmediate(SharedSprite);
                }

                if (Root != null)
                {
                    Object.DestroyImmediate(Root);
                }

                GameObject poolObjects = GameObject.Find("PoolObjects");
                if (poolObjects != null)
                {
                    Object.DestroyImmediate(poolObjects);
                }
            }
        }

        private const string KeyProjectile = "Projectile";
        private const string KeyDamagePopup = "DamagePopup";
        private const string KeyExpOrb = "ExpOrb";

        private static readonly int[] EnemyCounts = { 300, 1000, 2000 };
        private static readonly int[] Seeds = { 42, 101, 202 };
        private static readonly BenchmarkMode[] AllModes =
        {
            BenchmarkMode.V0_NoPool,
            BenchmarkMode.V1_Original,
            BenchmarkMode.V2_PoolAndGrid
        };

        private const float WarmupSeconds = 2.0f;
        private const float MeasureSeconds = 10.0f;
        private const int QueriesPerFrame = 12;
        private const int PoolBurstPerFrame = 40;
        private const int RingFrames = 3;
        private const float SpatialGridCellSize = 3f;
        private const float QueryHalfWidth = 12f;
        private const float QueryHalfHeight = 7f;
        private const int MicroQueryWarmupFrames = 2;
        private const int MicroQueryBatchSize = 10;
        private const int MicroQueryCycles = 20;
        private const int MicroPoolBatchSize = 25;
        private const int MicroPoolCycles = 20;
        private const float ArenaHalfX = 28f;
        private const float ArenaHalfY = 18f;
        private const double RegressionBudgetP99Ms = 16.67;
        private const double RegressionBudgetMeanGcKb = 20.0;
        private const float RegressionGateWarmupSeconds = 1.5f;
        private const float RegressionGateMeasureSeconds = 4.0f;

        private int _savedVSyncCount;
        private int _savedTargetFrameRate;
        private readonly List<Object> _cleanupObjects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _savedVSyncCount = QualitySettings.vSyncCount;
            _savedTargetFrameRate = Application.targetFrameRate;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (_cleanupObjects[i] != null)
                {
                    Object.DestroyImmediate(_cleanupObjects[i]);
                }
            }

            _cleanupObjects.Clear();

            QualitySettings.vSyncCount = _savedVSyncCount;
            Application.targetFrameRate = _savedTargetFrameRate;
        }

        [UnityTest, Category("BenchmarkSmoke")]
        public IEnumerator Smoke_TelemetryAndArena_ProducesValidCsv()
        {
            string tempCsv = Path.Combine(Path.GetTempPath(), $"blm7037_perf_smoke_{Guid.NewGuid():N}.csv");
            var sampleBuffer = new List<FrameSample>(512);
            var queryBuffer = new List<BaseEnemy>(16);

            try
            {
                BenchmarkTelemetry.WriteFrameCsvHeader(tempCsv);

                yield return RunMacroScenario(
                    BenchmarkMode.V2_PoolAndGrid,
                    enemyCount: 100,
                    seed: 42,
                    warmupSeconds: 0.3f,
                    measureSeconds: 0.5f,
                    sampleBuffer: sampleBuffer,
                    queryBuffer: queryBuffer);

                Assert.Greater(sampleBuffer.Count, 5, "Smoke run should record more than 5 frames.");
                BenchmarkTelemetry.AppendFrameSamples(tempCsv, BenchmarkMode.V2_PoolAndGrid.ToString(), 100, 42, sampleBuffer);

                Assert.IsTrue(File.Exists(tempCsv), "Smoke CSV file should exist.");
                string[] lines = File.ReadAllLines(tempCsv);
                Assert.AreEqual(sampleBuffer.Count + 1, lines.Length, "CSV line count should equal header + recorded frames.");
                Assert.AreEqual(BenchmarkTelemetry.FrameCsvHeader, lines[0]);

                for (int i = 1; i < lines.Length; i++)
                {
                    string[] cols = lines[i].Split(',');
                    Assert.AreEqual(10, cols.Length, $"Line {i} should have 10 columns.");
                    Assert.IsTrue(double.TryParse(cols[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double frameMs));
                    Assert.IsTrue(double.TryParse(cols[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double fps));
                    Assert.Greater(frameMs, 0.0);
                    Assert.Greater(fps, 0.0);
                }
            }
            finally
            {
                if (File.Exists(tempCsv))
                {
                    File.Delete(tempCsv);
                }
            }
        }

        [UnityTest, Category("RegressionGate")]
        public IEnumerator RegressionGate_V2_1000Enemies_Passes60FpsAndGcBudget()
        {
            var sampleBuffer = new List<FrameSample>(4096);
            var queryBuffer = new List<BaseEnemy>(16);

            yield return RunMacroScenario(
                BenchmarkMode.V2_PoolAndGrid,
                enemyCount: 1000,
                seed: 42,
                warmupSeconds: RegressionGateWarmupSeconds,
                measureSeconds: RegressionGateMeasureSeconds,
                sampleBuffer: sampleBuffer,
                queryBuffer: queryBuffer);

            Assert.Greater(sampleBuffer.Count, 30, "Regression gate run should capture more than 30 frames.");
            ComputeP99AndMeanGcKb(sampleBuffer, out double p99Ms, out double meanGcKb);

            UnityEngine.Debug.Log(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "[RegressionGate][V2] frames={0} p99={1:F3}ms (budget<={2:F2}ms) meanGC={3:F2}KB (budget<={4:F1}KB)",
                    sampleBuffer.Count,
                    p99Ms,
                    RegressionBudgetP99Ms,
                    meanGcKb,
                    RegressionBudgetMeanGcKb));

            Assert.LessOrEqual(
                p99Ms,
                RegressionBudgetP99Ms,
                $"V2 must stay within 60 FPS p99 frame-time budget ({RegressionBudgetP99Ms:F2} ms), measured {p99Ms:F3} ms.");
            Assert.LessOrEqual(
                meanGcKb,
                RegressionBudgetMeanGcKb,
                $"V2 must stay within {RegressionBudgetMeanGcKb:F1} KB/frame GC budget, measured {meanGcKb:F2} KB/frame.");
        }

        [UnityTest, Category("RegressionGate")]
        public IEnumerator RegressionGate_V0_1000Enemies_DetectsBudgetBreach()
        {
            var sampleBuffer = new List<FrameSample>(4096);
            var queryBuffer = new List<BaseEnemy>(16);

            yield return RunMacroScenario(
                BenchmarkMode.V0_NoPool,
                enemyCount: 1000,
                seed: 42,
                warmupSeconds: RegressionGateWarmupSeconds,
                measureSeconds: RegressionGateMeasureSeconds,
                sampleBuffer: sampleBuffer,
                queryBuffer: queryBuffer);

            Assert.Greater(sampleBuffer.Count, 30, "Regression gate baseline run should capture more than 30 frames.");
            ComputeP99AndMeanGcKb(sampleBuffer, out double p99Ms, out double meanGcKb);

            UnityEngine.Debug.Log(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "[RegressionGate][V0] frames={0} p99={1:F3}ms (budget<={2:F2}ms) meanGC={3:F2}KB (budget<={4:F1}KB)",
                    sampleBuffer.Count,
                    p99Ms,
                    RegressionBudgetP99Ms,
                    meanGcKb,
                    RegressionBudgetMeanGcKb));

            bool breachedBudget = p99Ms > RegressionBudgetP99Ms || meanGcKb > RegressionBudgetMeanGcKb;
            Assert.IsTrue(
                breachedBudget,
                $"Regression gate must detect a budget breach on unoptimized V0_NoPool at 1000 enemies (p99={p99Ms:F3} ms, GC={meanGcKb:F2} KB/frame).");
            Assert.Greater(
                meanGcKb,
                RegressionBudgetMeanGcKb,
                $"V0_NoPool at 1000 enemies must exceed the {RegressionBudgetMeanGcKb:F1} KB/frame GC budget, measured {meanGcKb:F2} KB/frame.");
        }

        private static void ComputeP99AndMeanGcKb(List<FrameSample> samples, out double p99Ms, out double meanGcKb)
        {
            int count = samples.Count;
            var frameTimes = new double[count];
            double totalGcBytes = 0.0;

            for (int i = 0; i < count; i++)
            {
                frameTimes[i] = samples[i].FrameTimeMs;
                totalGcBytes += samples[i].GcAllocBytes;
            }

            Array.Sort(frameTimes);
            double rank = 0.99 * (count - 1);
            int lower = (int)Math.Floor(rank);
            int upper = (int)Math.Ceiling(rank);
            double weight = rank - lower;
            p99Ms = frameTimes[lower] + (frameTimes[upper] - frameTimes[lower]) * weight;
            meanGcKb = (totalGcBytes / count) / 1024.0;
        }

        [UnityTest, Category("BenchmarkMicro")]
        public IEnumerator Micro_EnemyQuery_V1_vs_V2()
        {
            string resultsDir = BenchmarkTelemetry.ResolveResultsDirectory();
            BenchmarkTelemetry.WriteHardwareInfoJson(resultsDir);

            int totalRows = 2 * EnemyCounts.Length * Seeds.Length * MicroQueryCycles;
            var samples = new List<MicroQuerySample>(totalRows);
            var resultBuffer = new List<BaseEnemy>(16);
            var queryPositions = new Vector3[(MicroQueryWarmupFrames + MicroQueryCycles) * MicroQueryBatchSize];
            var stopwatch = new Stopwatch();

            foreach (int enemyCount in EnemyCounts)
            {
                foreach (int seed in Seeds)
                {
                    UnityEngine.Random.InitState(seed);
                    var rng = new System.Random(seed);

                    for (int q = 0; q < queryPositions.Length; q++)
                    {
                        float qx = (float)(rng.NextDouble() * 32.0 - 16.0);
                        float qy = (float)(rng.NextDouble() * 20.0 - 10.0);
                        queryPositions[q] = new Vector3(qx, qy, 0f);
                    }

                    EnemySystem enemySystem = ScriptableObject.CreateInstance<EnemySystem>();
                    _cleanupObjects.Add(enemySystem);
                    enemySystem.SpatialGridCellSize = SpatialGridCellSize;

                    var root = new GameObject($"MicroEnemyRoot_{enemyCount}_{seed}");
                    _cleanupObjects.Add(root);

                    for (int i = 0; i < enemyCount; i++)
                    {
                        float px = (float)(rng.NextDouble() * 60.0 - 30.0);
                        float py = (float)(rng.NextDouble() * 40.0 - 20.0);
                        var enemyGo = new GameObject($"E_{i}");
                        enemyGo.transform.SetParent(root.transform, false);
                        enemyGo.transform.position = new Vector3(px, py, 0f);
                        var enemy = enemyGo.AddComponent<BenchmarkEnemy>();
                        enemySystem.AddEnemy(enemy);
                    }

                    // Measure V1 (Original linear scan + distance + list alloc + sort)
                    enemySystem.UseSpatialGrid = false;
                    using (var profilerScope = new FrameProfilerScope())
                    {
                        for (int w = 0; w < MicroQueryWarmupFrames; w++)
                        {
                            int baseIdx = w * MicroQueryBatchSize;
                            for (int b = 0; b < MicroQueryBatchSize; b++)
                            {
                                enemySystem.GetNearestEnemies(queryPositions[baseIdx + b], QueryHalfWidth, QueryHalfHeight);
                            }

                            yield return null;
                        }

                        for (int cycle = 0; cycle < MicroQueryCycles; cycle++)
                        {
                            int baseIdx = (MicroQueryWarmupFrames + cycle) * MicroQueryBatchSize;
                            int lastCount = 0;

                            stopwatch.Restart();
                            for (int b = 0; b < MicroQueryBatchSize; b++)
                            {
                                List<BaseEnemy> found = enemySystem.GetNearestEnemies(queryPositions[baseIdx + b], QueryHalfWidth, QueryHalfHeight);
                                lastCount = found.Count;
                            }
                            stopwatch.Stop();

                            double perQueryMs = stopwatch.Elapsed.TotalMilliseconds / MicroQueryBatchSize;

                            yield return null;
                            long frameGcBytes = profilerScope.GetGcAllocBytes();

                            samples.Add(new MicroQuerySample
                            {
                                Mode = BenchmarkMode.V1_Original.ToString(),
                                EnemyCount = enemyCount,
                                Seed = seed,
                                Cycle = cycle,
                                QueriesInBatch = MicroQueryBatchSize,
                                QueryTimeMs = perQueryMs,
                                SyncTimeMs = 0.0,
                                GcAllocBytes = Math.Max(0L, frameGcBytes),
                                ResultCount = lastCount
                            });
                        }
                    }

                    // Measure V2 (SpatialHashGrid + zero-alloc query + per-frame SyncSpatialGrid)
                    enemySystem.UseSpatialGrid = true;
                    enemySystem.SyncSpatialGrid();

                    using (var profilerScope = new FrameProfilerScope())
                    {
                        for (int w = 0; w < MicroQueryWarmupFrames; w++)
                        {
                            enemySystem.SyncSpatialGrid();
                            int baseIdx = w * MicroQueryBatchSize;
                            for (int b = 0; b < MicroQueryBatchSize; b++)
                            {
                                enemySystem.GetNearestEnemiesNonAlloc(queryPositions[baseIdx + b], QueryHalfWidth, QueryHalfHeight, resultBuffer);
                            }

                            yield return null;
                        }

                        for (int cycle = 0; cycle < MicroQueryCycles; cycle++)
                        {
                            int baseIdx = (MicroQueryWarmupFrames + cycle) * MicroQueryBatchSize;
                            int lastCount = 0;

                            stopwatch.Restart();
                            enemySystem.SyncSpatialGrid();
                            stopwatch.Stop();
                            double syncMs = stopwatch.Elapsed.TotalMilliseconds;

                            stopwatch.Restart();
                            for (int b = 0; b < MicroQueryBatchSize; b++)
                            {
                                lastCount = enemySystem.GetNearestEnemiesNonAlloc(queryPositions[baseIdx + b], QueryHalfWidth, QueryHalfHeight, resultBuffer);
                            }
                            stopwatch.Stop();

                            double perQueryMs = stopwatch.Elapsed.TotalMilliseconds / MicroQueryBatchSize;

                            yield return null;
                            long frameGcBytes = profilerScope.GetGcAllocBytes();

                            samples.Add(new MicroQuerySample
                            {
                                Mode = BenchmarkMode.V2_PoolAndGrid.ToString(),
                                EnemyCount = enemyCount,
                                Seed = seed,
                                Cycle = cycle,
                                QueriesInBatch = MicroQueryBatchSize,
                                QueryTimeMs = perQueryMs,
                                SyncTimeMs = syncMs,
                                GcAllocBytes = Math.Max(0L, frameGcBytes),
                                ResultCount = lastCount
                            });
                        }
                    }

                    enemySystem.ClearEnemies();
                    Object.DestroyImmediate(root);
                    Object.DestroyImmediate(enemySystem);
                    yield return null;
                }
            }

            string csvPath = Path.Combine(resultsDir, "perf_micro_query.csv");
            BenchmarkTelemetry.WriteMicroQueryCsv(csvPath, samples);

            Assert.IsTrue(File.Exists(csvPath), "perf_micro_query.csv should be written.");
            Assert.AreEqual(totalRows, samples.Count);
        }

        [UnityTest, Category("BenchmarkMicro")]
        public IEnumerator Micro_PoolLifecycle_V0_V1_V2()
        {
            string resultsDir = BenchmarkTelemetry.ResolveResultsDirectory();
            BenchmarkTelemetry.WriteHardwareInfoJson(resultsDir);

            int totalRows = AllModes.Length * Seeds.Length * MicroPoolCycles;
            var samples = new List<MicroPoolSample>(totalRows);
            var batch = new GameObject[MicroPoolBatchSize];
            var stopwatch = new Stopwatch();

            Sprite sharedSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);
            _cleanupObjects.Add(sharedSprite);

            GameObject prefab = CreatePooledPrefab("MicroPoolPrefab", sharedSprite);
            _cleanupObjects.Add(prefab);

            foreach (BenchmarkMode mode in AllModes)
            {
                foreach (int seed in Seeds)
                {
                    UnityEngine.Random.InitState(seed);

                    GameObject root = new GameObject($"MicroPoolRoot_{mode}_{seed}");
                    PoolRuntimeSO pool = ScriptableObject.CreateInstance<PoolRuntimeSO>();
                    ConfigurePoolForMode(pool, mode);
                    pool.Initialize(root.transform);
                    pool.Register(new PoolDefinition(KeyProjectile, new SolePool(prefab, MicroPoolBatchSize + 5)));

                    using (var profilerScope = new FrameProfilerScope())
                    {
                        // Warmup frames
                        for (int w = 0; w < 2; w++)
                        {
                            for (int i = 0; i < MicroPoolBatchSize; i++)
                            {
                                batch[i] = pool.Request(KeyProjectile);
                            }

                            for (int i = 0; i < MicroPoolBatchSize; i++)
                            {
                                pool.Return(batch[i]);
                                batch[i] = null;
                            }

                            yield return null;
                        }

                        // Measured cycles
                        for (int cycle = 0; cycle < MicroPoolCycles; cycle++)
                        {
                            stopwatch.Restart();

                            for (int i = 0; i < MicroPoolBatchSize; i++)
                            {
                                batch[i] = pool.Request(KeyProjectile);
                            }

                            for (int i = 0; i < MicroPoolBatchSize; i++)
                            {
                                pool.Return(batch[i]);
                                batch[i] = null;
                            }

                            stopwatch.Stop();
                            double burstMs = stopwatch.Elapsed.TotalMilliseconds;

                            yield return null;
                            long frameGcBytes = profilerScope.GetGcAllocBytes();

                            samples.Add(new MicroPoolSample
                            {
                                Mode = mode.ToString(),
                                BatchSize = MicroPoolBatchSize,
                                Seed = seed,
                                Cycle = cycle,
                                CycleTimeMs = burstMs,
                                GcAllocBytes = Math.Max(0L, frameGcBytes)
                            });
                        }
                    }

                    pool.Unregister(KeyProjectile);
                    Object.DestroyImmediate(pool);
                    Object.DestroyImmediate(root);

                    yield return null;
                    yield return null;
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    yield return null;
                }
            }

            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(sharedSprite);

            string csvPath = Path.Combine(resultsDir, "perf_micro_pool.csv");
            BenchmarkTelemetry.WriteMicroPoolCsv(csvPath, samples);

            Assert.IsTrue(File.Exists(csvPath), "perf_micro_pool.csv should be written.");
            Assert.AreEqual(totalRows, samples.Count);
        }

        [UnityTest, Category("BenchmarkMacro"), Timeout(900000)]
        public IEnumerator Macro_FullGameLoop_V0_V1_V2()
        {
            string resultsDir = BenchmarkTelemetry.ResolveResultsDirectory();
            BenchmarkTelemetry.WriteHardwareInfoJson(resultsDir);
            BenchmarkTelemetry.WriteExperimentConfigJson(resultsDir, new ExperimentConfigData
            {
                modes = new[] { BenchmarkMode.V0_NoPool.ToString(), BenchmarkMode.V1_Original.ToString(), BenchmarkMode.V2_PoolAndGrid.ToString() },
                enemyCounts = EnemyCounts,
                seeds = Seeds,
                warmupSeconds = WarmupSeconds,
                measureSeconds = MeasureSeconds,
                queriesPerFrame = QueriesPerFrame,
                poolBurstPerFrame = PoolBurstPerFrame,
                spatialGridCellSize = SpatialGridCellSize,
                queryHalfWidth = QueryHalfWidth,
                queryHalfHeight = QueryHalfHeight,
                microQueryIterations = MicroQueryBatchSize * MicroQueryCycles,
                microPoolBatchSize = MicroPoolBatchSize,
                microPoolCycles = MicroPoolCycles
            });

            string rawCsvPath = Path.Combine(resultsDir, "perf_raw_frames.csv");
            BenchmarkTelemetry.WriteFrameCsvHeader(rawCsvPath);

            var sampleBuffer = new List<FrameSample>(16384);
            var queryBuffer = new List<BaseEnemy>(16);

            foreach (int enemyCount in EnemyCounts)
            {
                foreach (int seed in Seeds)
                {
                    foreach (BenchmarkMode mode in AllModes)
                    {
                        yield return RunMacroScenario(
                            mode,
                            enemyCount,
                            seed,
                            WarmupSeconds,
                            MeasureSeconds,
                            sampleBuffer,
                            queryBuffer);

                        BenchmarkTelemetry.AppendFrameSamples(rawCsvPath, mode.ToString(), enemyCount, seed, sampleBuffer);

                        yield return null;
                        yield return null;
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                        yield return null;
                    }
                }
            }

            Assert.IsTrue(File.Exists(rawCsvPath), "perf_raw_frames.csv should exist after all 27 runs.");
            Assert.Greater(new FileInfo(rawCsvPath).Length, 1024L, "perf_raw_frames.csv should contain benchmark data.");
        }

        private IEnumerator RunMacroScenario(
            BenchmarkMode mode,
            int enemyCount,
            int seed,
            float warmupSeconds,
            float measureSeconds,
            List<FrameSample> sampleBuffer,
            List<BaseEnemy> queryBuffer)
        {
            sampleBuffer.Clear();
            UnityEngine.Random.InitState(seed);

            using var arena = CreateMacroArena(mode, enemyCount, seed);
            using var profilerScope = new FrameProfilerScope();

            var phaseStopwatch = Stopwatch.StartNew();
            var frameStopwatch = new Stopwatch();
            var queryStopwatch = new Stopwatch();

            int frameCursor = 0;
            int ringCursor = 0;
            int measuredFrameIndex = 0;
            const float fixedStep = 1f / 60f;

            // Warmup phase (not recorded)
            while (phaseStopwatch.Elapsed.TotalSeconds < warmupSeconds)
            {
                StepSimulationFrame(arena, mode, frameCursor, ringCursor, fixedStep, queryBuffer, queryStopwatch);
                frameCursor++;
                ringCursor = (ringCursor + 1) % RingFrames;
                yield return null;
            }

            // Measurement phase
            phaseStopwatch.Restart();
            while (phaseStopwatch.Elapsed.TotalSeconds < measureSeconds)
            {
                frameStopwatch.Restart();

                double queryMs = StepSimulationFrame(arena, mode, frameCursor, ringCursor, fixedStep, queryBuffer, queryStopwatch);

                yield return null;
                frameStopwatch.Stop();

                double frameMs = Math.Max(0.0001, frameStopwatch.Elapsed.TotalMilliseconds);
                double fps = 1000.0 / frameMs;

                sampleBuffer.Add(new FrameSample
                {
                    FrameIndex = measuredFrameIndex,
                    FrameTimeMs = frameMs,
                    Fps = fps,
                    MainThreadMs = profilerScope.GetMainThreadMs(frameMs),
                    GcAllocBytes = profilerScope.GetGcAllocBytes(),
                    UsedMemoryMb = profilerScope.GetUsedMemoryMb(),
                    QueryTimeMs = queryMs
                });

                measuredFrameIndex++;
                frameCursor++;
                ringCursor = (ringCursor + 1) % RingFrames;
            }

            // Return any objects still held in the 3-frame ring buffer before arena disposal
            for (int r = 0; r < arena.RingBuffer.Length; r++)
            {
                GameObject[] slot = arena.RingBuffer[r];
                for (int i = 0; i < slot.Length; i++)
                {
                    if (slot[i] != null)
                    {
                        arena.PoolRuntime.Return(slot[i]);
                        slot[i] = null;
                    }
                }
            }

            yield return null;
        }

        private static double StepSimulationFrame(
            ArenaContext arena,
            BenchmarkMode mode,
            int frameCursor,
            int ringCursor,
            float dt,
            List<BaseEnemy> queryBuffer,
            Stopwatch queryStopwatch)
        {
            // Move simulated player in an orbit around origin
            float angle = frameCursor * 0.035f;
            Vector3 playerPos = new Vector3(Mathf.Cos(angle) * 6f, Mathf.Sin(angle) * 4f, 0f);

            // Deterministic enemy movement with bounce inside arena bounds
            List<BenchmarkEnemy> enemies = arena.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                BenchmarkEnemy enemy = enemies[i];
                Vector3 pos = enemy.transform.position;
                Vector2 vel = enemy.Velocity;

                pos.x += vel.x * dt;
                pos.y += vel.y * dt;

                if (pos.x < -ArenaHalfX || pos.x > ArenaHalfX)
                {
                    vel.x = -vel.x;
                    pos.x = Mathf.Clamp(pos.x, -ArenaHalfX, ArenaHalfX);
                }

                if (pos.y < -ArenaHalfY || pos.y > ArenaHalfY)
                {
                    vel.y = -vel.y;
                    pos.y = Mathf.Clamp(pos.y, -ArenaHalfY, ArenaHalfY);
                }

                enemy.Velocity = vel;
                enemy.transform.position = pos;
            }

            // Measure targeting / spatial query phase
            queryStopwatch.Restart();
            if (mode == BenchmarkMode.V2_PoolAndGrid)
            {
                arena.EnemySystem.SyncSpatialGrid();
                for (int q = 0; q < QueriesPerFrame; q++)
                {
                    float offset = (q - (QueriesPerFrame * 0.5f)) * 0.75f;
                    Vector3 qPos = new Vector3(playerPos.x + offset, playerPos.y - offset * 0.5f, 0f);
                    arena.EnemySystem.GetNearestEnemiesNonAlloc(qPos, QueryHalfWidth, QueryHalfHeight, queryBuffer);
                }
            }
            else
            {
                for (int q = 0; q < QueriesPerFrame; q++)
                {
                    float offset = (q - (QueriesPerFrame * 0.5f)) * 0.75f;
                    Vector3 qPos = new Vector3(playerPos.x + offset, playerPos.y - offset * 0.5f, 0f);
                    arena.EnemySystem.GetNearestEnemies(qPos, QueryHalfWidth, QueryHalfHeight);
                }
            }

            queryStopwatch.Stop();
            double queryMs = queryStopwatch.Elapsed.TotalMilliseconds;

            // Return 3-frames-old objects, then spawn 40 new ones (15 Projectile, 15 DamagePopup, 10 ExpOrb)
            GameObject[] slot = arena.RingBuffer[ringCursor];
            for (int i = 0; i < slot.Length; i++)
            {
                if (slot[i] != null)
                {
                    arena.PoolRuntime.Return(slot[i]);
                    slot[i] = null;
                }
            }

            for (int i = 0; i < PoolBurstPerFrame; i++)
            {
                string key = i < 15 ? KeyProjectile : (i < 30 ? KeyDamagePopup : KeyExpOrb);
                GameObject spawned = arena.PoolRuntime.Request(key);
                if (spawned != null)
                {
                    spawned.transform.position = new Vector3(
                        playerPos.x + ((i % 7) - 3) * 0.6f,
                        playerPos.y + ((i / 7) - 2) * 0.6f,
                        0f);
                }

                slot[i] = spawned;
            }

            return queryMs;
        }

        private static ArenaContext CreateMacroArena(BenchmarkMode mode, int enemyCount, int seed)
        {
            var arena = new ArenaContext(RingFrames, PoolBurstPerFrame);
            var rng = new System.Random(seed);

            arena.EnemySystem.SpatialGridCellSize = SpatialGridCellSize;
            arena.EnemySystem.UseSpatialGrid = mode == BenchmarkMode.V2_PoolAndGrid;

            ConfigurePoolForMode(arena.PoolRuntime, mode);
            arena.PoolRuntime.Initialize(arena.Root.transform);

            GameObject projectilePrefab = CreatePooledPrefab("BenchProjectilePrefab", arena.SharedSprite);
            GameObject popupPrefab = CreatePooledPrefab("BenchDamagePopupPrefab", arena.SharedSprite);
            GameObject expPrefab = CreatePooledPrefab("BenchExpOrbPrefab", arena.SharedSprite);
            arena.Prefabs.Add(projectilePrefab);
            arena.Prefabs.Add(popupPrefab);
            arena.Prefabs.Add(expPrefab);

            arena.PoolRuntime.Register(new PoolDefinition(KeyProjectile, new SolePool(projectilePrefab, 80)));
            arena.PoolRuntime.Register(new PoolDefinition(KeyDamagePopup, new SolePool(popupPrefab, 80)));
            arena.PoolRuntime.Register(new PoolDefinition(KeyExpOrb, new SolePool(expPrefab, 60)));

            for (int i = 0; i < enemyCount; i++)
            {
                float px = (float)(rng.NextDouble() * (ArenaHalfX * 2.0) - ArenaHalfX);
                float py = (float)(rng.NextDouble() * (ArenaHalfY * 2.0) - ArenaHalfY);
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float speed = 1.5f + (float)(rng.NextDouble() * 2.5);

                GameObject enemyGo = new GameObject($"BenchEnemy_{i}");
                enemyGo.transform.SetParent(arena.Root.transform, false);
                enemyGo.transform.position = new Vector3(px, py, 0f);

                SpriteRenderer sr = enemyGo.AddComponent<SpriteRenderer>();
                sr.sprite = arena.SharedSprite;
                sr.color = Color.red;

                CircleCollider2D col = enemyGo.AddComponent<CircleCollider2D>();
                col.radius = 0.4f;
                col.isTrigger = true;

                Rigidbody2D rb = enemyGo.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;

                BenchmarkEnemy enemy = enemyGo.AddComponent<BenchmarkEnemy>();
                enemy.Velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);

                arena.Enemies.Add(enemy);
                arena.EnemySystem.AddEnemy(enemy);
            }

            if (mode == BenchmarkMode.V2_PoolAndGrid)
            {
                arena.EnemySystem.SyncSpatialGrid();
            }

            return arena;
        }

        private static GameObject CreatePooledPrefab(string name, Sprite sprite)
        {
            GameObject prefab = new GameObject(name);
            prefab.SetActive(false);

            SpriteRenderer sr = prefab.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;

            CircleCollider2D col = prefab.AddComponent<CircleCollider2D>();
            col.radius = 0.25f;
            col.isTrigger = true;

            prefab.AddComponent<BenchmarkPooledObject>();
            return prefab;
        }

        private static void ConfigurePoolForMode(PoolRuntimeSO pool, BenchmarkMode mode)
        {
            switch (mode)
            {
                case BenchmarkMode.V0_NoPool:
                    pool.UsePooling = false;
                    pool.UseCachedPoolInterface = false;
                    break;
                case BenchmarkMode.V1_Original:
                    pool.UsePooling = true;
                    pool.UseCachedPoolInterface = false;
                    break;
                case BenchmarkMode.V2_PoolAndGrid:
                    pool.UsePooling = true;
                    pool.UseCachedPoolInterface = true;
                    break;
            }
        }
    }
}
