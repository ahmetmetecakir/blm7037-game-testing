#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using RGame.Framework;
using RGame.RoguelikeKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameTests.Performance
{
    /// <summary>
    /// Interactive live presentation demo for BLM7037 (Role A - Performance & Spatial Grid).
    /// Launches an isolated in-memory arena from the Unity top menu ("BLM7037 -> Canli Performans Demosu Baslat")
    /// without modifying any original game scenes or benchmark CSV results.
    /// </summary>
    [InitializeOnLoad]
    public static class LivePerformanceDemoMenu
    {
        private const string PendingLaunchKey = "BLM7037_PendingLiveDemoLaunch";

        static LivePerformanceDemoMenu()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("BLM7037/Start Live Performance Demo", priority = 10)]
        public static void StartLiveDemo()
        {
            if (EditorApplication.isPlaying)
            {
                LivePerformanceDemoArena existing = Object.FindAnyObjectByType<LivePerformanceDemoArena>();
                if (existing != null)
                {
                    existing.ResetStats();
                    return;
                }

                SessionState.SetBool(PendingLaunchKey, true);
                EditorApplication.isPlaying = false;
                return;
            }

            LaunchFromEditMode();
        }

        [MenuItem("BLM7037/Stop Live Performance Demo", priority = 11)]
        public static void StopLiveDemo()
        {
            SessionState.SetBool(PendingLaunchKey, false);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
        }

        private static void LaunchFromEditMode()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(PendingLaunchKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PendingLaunchKey, false))
            {
                EditorApplication.delayCall += LaunchFromEditMode;
                return;
            }

            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingLaunchKey, false))
            {
                SessionState.SetBool(PendingLaunchKey, false);
                if (Object.FindAnyObjectByType<LivePerformanceDemoArena>() == null)
                {
                    GameObject host = new GameObject("BLM7037_LivePerformanceDemo");
                    host.AddComponent<LivePerformanceDemoArena>();
                }
            }
        }
    }

    public sealed class LivePerformanceDemoArena : MonoBehaviour
    {
        private enum DemoMode
        {
            V0_NoPool = 0,
            V1_Original = 1,
            V2_PoolAndGrid = 2
        }

        private sealed class DemoEnemy : BaseEnemy
        {
            public Vector2 Velocity;
            public SpriteRenderer Renderer;

            protected override void Start() { }
            protected override void FixedUpdate() { }
            protected override void Move() { }
        }

        private sealed class DemoPooledObject : MonoBehaviour, IPoolR
        {
            public string Key { get; set; }
            public void Request() { }
            public void Return() { }
        }

        private const string KeyProjectile = "DemoProjectile";
        private const string KeyDamagePopup = "DemoDamagePopup";
        private const string KeyExpOrb = "DemoExpOrb";

        private const int QueriesPerFrame = 12;
        private const int PoolBurstPerFrame = 40;
        private const int RingFrames = 3;
        private const float SpatialGridCellSize = 3f;
        private const float QueryHalfWidth = 12f;
        private const float QueryHalfHeight = 7f;
        private const float ArenaHalfX = 28f;
        private const float ArenaHalfY = 18f;
        private const double BudgetP99Ms = 16.67;
        private const int RollingWindowSize = 90;

        private static readonly Color BgColor = new Color(0.06f, 0.09f, 0.16f, 1f);
        private static readonly Color EnemyNormalColor = new Color(0.92f, 0.30f, 0.32f, 0.92f);
        private static readonly Color EnemyTargetColor = new Color(0.25f, 1.00f, 0.45f, 1.00f);
        private static readonly Color PlayerColor = new Color(0.22f, 0.78f, 1.00f, 1.00f);
        private static readonly Color GridLineColor = new Color(0.32f, 0.42f, 0.56f, 0.28f);
        private static readonly Color ActiveCellFillColor = new Color(0.16f, 0.80f, 0.44f, 0.11f);
        private static readonly Color ActiveCellBorderColor = new Color(0.20f, 0.92f, 0.52f, 0.55f);
        private static readonly Color FullScanBorderColor = new Color(0.96f, 0.36f, 0.36f, 0.65f);
        private static readonly Color QueryBoxColor = new Color(0.24f, 0.82f, 1.00f, 0.90f);
        private static readonly Color TargetRayColor = new Color(0.98f, 0.92f, 0.28f, 0.85f);

        private static readonly GUIContent TitleContent = new GUIContent("BLM7037 — Live Performance Benchmark");
        private static readonly GUIContent BtnV0 = new GUIContent("V0 (No Pool)");
        private static readonly GUIContent BtnV1 = new GUIContent("V1 (Original)");
        private static readonly GUIContent BtnV2 = new GUIContent("V2 (Pool + Grid)");
        private static readonly GUIContent Btn300 = new GUIContent("300 Enemies");
        private static readonly GUIContent Btn1000 = new GUIContent("1000 Enemies");
        private static readonly GUIContent Btn2000 = new GUIContent("2000 Enemies");
        private static readonly GUIContent BtnGridOn = new GUIContent("Spatial Grid: ON");
        private static readonly GUIContent BtnGridOff = new GUIContent("Spatial Grid: OFF");
        private static readonly GUIContent BtnRaysOn = new GUIContent("Nearest 10 Rays: ON");
        private static readonly GUIContent BtnRaysOff = new GUIContent("Nearest 10 Rays: OFF");
        private static readonly GUIContent BtnReset = new GUIContent("Reset Metrics");
        private static readonly GUIContent BtnStop = new GUIContent("Stop Demo");

        private DemoMode _mode = DemoMode.V1_Original;
        private int _enemyCount = 1000;
        private bool _showSpatialGrid = true;
        private bool _showTargetRays = true;

        private int _savedVSync;
        private int _savedTargetFrameRate;

        private GameObject _arenaRoot;
        private Camera _camera;
        private Transform _playerMarker;
        private EnemySystem _enemySystem;
        private PoolRuntimeSO _poolRuntime;
        private Sprite _sharedSprite;
        private Material _lineMaterial;

        private readonly List<DemoEnemy> _enemies = new List<DemoEnemy>(2048);
        private readonly List<GameObject> _prefabs = new List<GameObject>(4);
        private readonly List<BaseEnemy> _queryBuffer = new List<BaseEnemy>(16);
        private readonly List<BaseEnemy> _highlightedTargets = new List<BaseEnemy>(16);
        private GameObject[][] _ringBuffer;

        private FrameProfilerScope _profilerScope;
        private readonly Stopwatch _frameSw = new Stopwatch();
        private readonly Stopwatch _querySw = new Stopwatch();

        private readonly double[] _frameMsRing = new double[RollingWindowSize];
        private readonly double[] _sortScratch = new double[RollingWindowSize];
        private readonly double[] _cpuMsRing = new double[RollingWindowSize];
        private readonly double[] _queryMsRing = new double[RollingWindowSize];
        private readonly double[] _gcKbRing = new double[RollingWindowSize];

        private int _ringWriteIdx;
        private int _ringSampleCount;
        private int _frameCursor;
        private int _poolRingCursor;
        private Vector3 _playerPos;
        private float _nextHudRefreshTime;

        private string _hudLineMode = string.Empty;
        private string _hudLineFps = string.Empty;
        private string _hudLineFrame = string.Empty;
        private string _hudLineCpu = string.Empty;
        private string _hudLineGc = string.Empty;
        private string _hudGateText = string.Empty;
        private bool _hudPass60Fps;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _metricStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _btnActiveStyle;
        private GUIStyle _badgePassStyle;
        private GUIStyle _badgeFailStyle;
        private Texture2D _panelTex;
        private Texture2D _activeBtnTex;
        private Texture2D _passTex;
        private Texture2D _failTex;

        private void Awake()
        {
            _savedVSync = QualitySettings.vSyncCount;
            _savedTargetFrameRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            CreateLineMaterial();
            _profilerScope = new FrameProfilerScope();
            RebuildArena(_mode, _enemyCount);
            _frameSw.Start();
        }

        private void OnDestroy()
        {
            DisposeArena();

            if (_profilerScope != null)
            {
                _profilerScope.Dispose();
                _profilerScope = null;
            }

            if (_lineMaterial != null)
            {
                DestroyImmediate(_lineMaterial);
                _lineMaterial = null;
            }

            DestroyTex(ref _panelTex);
            DestroyTex(ref _activeBtnTex);
            DestroyTex(ref _passTex);
            DestroyTex(ref _failTex);

            QualitySettings.vSyncCount = _savedVSync;
            Application.targetFrameRate = _savedTargetFrameRate;
        }

        public void ResetStats()
        {
            _ringWriteIdx = 0;
            _ringSampleCount = 0;
            _nextHudRefreshTime = 0f;
            GC.Collect();
            _frameSw.Restart();
        }

        private void Update()
        {
            _frameSw.Stop();
            double frameMs = Math.Max(0.05, _frameSw.Elapsed.TotalMilliseconds);
            _frameSw.Restart();

            double cpuMs = _profilerScope != null ? _profilerScope.GetMainThreadMs(frameMs) : frameMs;
            double ramMb = _profilerScope != null ? _profilerScope.GetUsedMemoryMb() : 0.0;

            long gcBefore = GC.GetAllocatedBytesForCurrentThread();
            double queryMs = StepSimulation(1f / 60f);
            long simGcBytes = Math.Max(0L, GC.GetAllocatedBytesForCurrentThread() - gcBefore);
            double gcKb = simGcBytes / 1024.0;

            _frameMsRing[_ringWriteIdx] = frameMs;
            _cpuMsRing[_ringWriteIdx] = cpuMs;
            _queryMsRing[_ringWriteIdx] = queryMs;
            _gcKbRing[_ringWriteIdx] = gcKb;
            _ringWriteIdx = (_ringWriteIdx + 1) % RollingWindowSize;
            if (_ringSampleCount < RollingWindowSize)
            {
                _ringSampleCount++;
            }

            if (Time.unscaledTime >= _nextHudRefreshTime)
            {
                _nextHudRefreshTime = Time.unscaledTime + 0.25f;
                RefreshHudStrings(ramMb);
            }
        }

        private double StepSimulation(float dt)
        {
            float angle = _frameCursor * 0.035f;
            _playerPos = new Vector3(Mathf.Cos(angle) * 6f, Mathf.Sin(angle) * 4f, 0f);
            if (_playerMarker != null)
            {
                _playerMarker.position = new Vector3(_playerPos.x, _playerPos.y, -0.2f);
            }

            for (int i = 0; i < _enemies.Count; i++)
            {
                DemoEnemy enemy = _enemies[i];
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

            for (int i = 0; i < _highlightedTargets.Count; i++)
            {
                DemoEnemy prev = _highlightedTargets[i] as DemoEnemy;
                if (prev != null && prev.Renderer != null)
                {
                    prev.Renderer.color = EnemyNormalColor;
                }
            }
            _highlightedTargets.Clear();

            _querySw.Restart();
            if (_mode == DemoMode.V2_PoolAndGrid)
            {
                _enemySystem.SyncSpatialGrid();
                for (int q = 0; q < QueriesPerFrame; q++)
                {
                    float offset = (q - (QueriesPerFrame * 0.5f)) * 0.75f;
                    Vector3 qPos = q == 0
                        ? _playerPos
                        : new Vector3(_playerPos.x + offset, _playerPos.y - offset * 0.5f, 0f);
                    _enemySystem.GetNearestEnemiesNonAlloc(qPos, QueryHalfWidth, QueryHalfHeight, _queryBuffer);

                    if (q == 0)
                    {
                        for (int k = 0; k < _queryBuffer.Count; k++)
                        {
                            _highlightedTargets.Add(_queryBuffer[k]);
                        }
                    }
                }
            }
            else
            {
                for (int q = 0; q < QueriesPerFrame; q++)
                {
                    float offset = (q - (QueriesPerFrame * 0.5f)) * 0.75f;
                    Vector3 qPos = q == 0
                        ? _playerPos
                        : new Vector3(_playerPos.x + offset, _playerPos.y - offset * 0.5f, 0f);
                    List<BaseEnemy> found = _enemySystem.GetNearestEnemies(qPos, QueryHalfWidth, QueryHalfHeight);

                    if (q == 0 && found != null)
                    {
                        for (int k = 0; k < found.Count; k++)
                        {
                            _highlightedTargets.Add(found[k]);
                        }
                    }
                }
            }
            _querySw.Stop();

            for (int i = 0; i < _highlightedTargets.Count; i++)
            {
                DemoEnemy target = _highlightedTargets[i] as DemoEnemy;
                if (target != null && target.Renderer != null)
                {
                    target.Renderer.color = EnemyTargetColor;
                }
            }

            GameObject[] slot = _ringBuffer[_poolRingCursor];
            for (int i = 0; i < slot.Length; i++)
            {
                if (slot[i] != null)
                {
                    _poolRuntime.Return(slot[i]);
                    slot[i] = null;
                }
            }

            for (int i = 0; i < PoolBurstPerFrame; i++)
            {
                string key = i < 15 ? KeyProjectile : (i < 30 ? KeyDamagePopup : KeyExpOrb);
                GameObject spawned = _poolRuntime.Request(key);
                if (spawned != null)
                {
                    spawned.transform.position = new Vector3(
                        _playerPos.x + ((i % 7) - 3) * 0.65f,
                        _playerPos.y + ((i / 7) - 2) * 0.65f,
                        -0.1f);
                }
                slot[i] = spawned;
            }

            _frameCursor++;
            _poolRingCursor = (_poolRingCursor + 1) % RingFrames;
            return _querySw.Elapsed.TotalMilliseconds;
        }

        private void RefreshHudStrings(double ramMb)
        {
            if (_ringSampleCount == 0)
            {
                return;
            }

            double sumFrame = 0.0;
            double sumFps = 0.0;
            double sumCpu = 0.0;
            double sumQuery = 0.0;
            double sumGc = 0.0;

            for (int i = 0; i < _ringSampleCount; i++)
            {
                double fm = _frameMsRing[i];
                _sortScratch[i] = fm;
                sumFrame += fm;
                sumFps += 1000.0 / fm;
                sumCpu += _cpuMsRing[i];
                sumQuery += _queryMsRing[i];
                sumGc += _gcKbRing[i];
            }

            Array.Sort(_sortScratch, 0, _ringSampleCount);
            int p99Idx = Mathf.Clamp(Mathf.CeilToInt(_ringSampleCount * 0.99f) - 1, 0, _ringSampleCount - 1);
            int lowCount = Mathf.Max(1, _ringSampleCount / 100);
            double slowestSum = 0.0;
            for (int i = _ringSampleCount - lowCount; i < _ringSampleCount; i++)
            {
                slowestSum += _sortScratch[i];
            }

            double meanFrame = sumFrame / _ringSampleCount;
            double meanFps = sumFps / _ringSampleCount;
            double onePctLowFps = 1000.0 / (slowestSum / lowCount);
            double p99Ms = _sortScratch[p99Idx];
            double meanCpu = sumCpu / _ringSampleCount;
            double meanQuery = sumQuery / _ringSampleCount;
            double meanGc = sumGc / _ringSampleCount;

            string modeLabel = _mode == DemoMode.V0_NoPool
                ? "V0 (No-Pool Baseline + Linear Scan)"
                : (_mode == DemoMode.V1_Original
                    ? "V1 (Original Baseline + Linear Scan)"
                    : "V2 (Optimized: Cached Pool + SpatialGrid)");

            CultureInfo inv = CultureInfo.InvariantCulture;
            _hudLineMode = string.Format(inv, "Mode: {0}   |   Enemies: {1}", modeLabel, _enemyCount);
            _hudLineFps = string.Format(inv, "FPS: {0:F1} avg   |   1% Low: {1:F1} FPS", meanFps, onePctLowFps);
            _hudLineFrame = string.Format(inv, "Frame Time: {0:F2} ms   |   p99: {1:F2} ms  (60 FPS <= 16.67 ms)", meanFrame, p99Ms);
            _hudLineCpu = string.Format(inv, "Main Thread: {0:F2} ms   |   Query (x12): {1:F2} ms", meanCpu, meanQuery);
            _hudLineGc = string.Format(inv, "Sim GC Alloc: {0:F1} KB/frame   |   RAM: {1:F0} MB", meanGc, ramMb);

            _hudPass60Fps = p99Ms <= BudgetP99Ms;
            _hudGateText = _hudPass60Fps
                ? "60 FPS TARGET: PASS  (p99 <= 16.67 ms)"
                : "60 FPS TARGET: FAIL  (p99 > 16.67 ms)";
        }

        private void OnRenderObject()
        {
            if (_lineMaterial == null || (!_showSpatialGrid && !_showTargetRays))
            {
                return;
            }

            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.MultMatrix(Matrix4x4.identity);

            if (_showSpatialGrid)
            {
                int minArenaCx = Mathf.FloorToInt(-ArenaHalfX / SpatialGridCellSize);
                int maxArenaCx = Mathf.CeilToInt(ArenaHalfX / SpatialGridCellSize);
                int minArenaCy = Mathf.FloorToInt(-ArenaHalfY / SpatialGridCellSize);
                int maxArenaCy = Mathf.CeilToInt(ArenaHalfY / SpatialGridCellSize);

                int minSearchCx = Mathf.FloorToInt((_playerPos.x - QueryHalfWidth) / SpatialGridCellSize);
                int maxSearchCx = Mathf.FloorToInt((_playerPos.x + QueryHalfWidth) / SpatialGridCellSize);
                int minSearchCy = Mathf.FloorToInt((_playerPos.y - QueryHalfHeight) / SpatialGridCellSize);
                int maxSearchCy = Mathf.FloorToInt((_playerPos.y + QueryHalfHeight) / SpatialGridCellSize);

                if (_mode == DemoMode.V2_PoolAndGrid)
                {
                    GL.Begin(GL.QUADS);
                    GL.Color(ActiveCellFillColor);
                    for (int cx = minSearchCx; cx <= maxSearchCx; cx++)
                    {
                        for (int cy = minSearchCy; cy <= maxSearchCy; cy++)
                        {
                            float x0 = cx * SpatialGridCellSize;
                            float y0 = cy * SpatialGridCellSize;
                            float x1 = x0 + SpatialGridCellSize;
                            float y1 = y0 + SpatialGridCellSize;
                            GL.Vertex3(x0, y0, 0.1f);
                            GL.Vertex3(x1, y0, 0.1f);
                            GL.Vertex3(x1, y1, 0.1f);
                            GL.Vertex3(x0, y1, 0.1f);
                        }
                    }
                    GL.End();
                }

                GL.Begin(GL.LINES);
                GL.Color(GridLineColor);
                float minX = minArenaCx * SpatialGridCellSize;
                float maxX = maxArenaCx * SpatialGridCellSize;
                float minY = minArenaCy * SpatialGridCellSize;
                float maxY = maxArenaCy * SpatialGridCellSize;

                for (int cx = minArenaCx; cx <= maxArenaCx; cx++)
                {
                    float x = cx * SpatialGridCellSize;
                    GL.Vertex3(x, minY, 0.05f);
                    GL.Vertex3(x, maxY, 0.05f);
                }
                for (int cy = minArenaCy; cy <= maxArenaCy; cy++)
                {
                    float y = cy * SpatialGridCellSize;
                    GL.Vertex3(minX, y, 0.05f);
                    GL.Vertex3(maxX, y, 0.05f);
                }

                if (_mode == DemoMode.V2_PoolAndGrid)
                {
                    GL.Color(ActiveCellBorderColor);
                    DrawRectLines(
                        minSearchCx * SpatialGridCellSize,
                        minSearchCy * SpatialGridCellSize,
                        (maxSearchCx + 1) * SpatialGridCellSize,
                        (maxSearchCy + 1) * SpatialGridCellSize,
                        -0.05f);
                }
                else
                {
                    GL.Color(FullScanBorderColor);
                    DrawRectLines(-ArenaHalfX, -ArenaHalfY, ArenaHalfX, ArenaHalfY, -0.05f);
                }

                GL.Color(QueryBoxColor);
                DrawRectLines(
                    _playerPos.x - QueryHalfWidth,
                    _playerPos.y - QueryHalfHeight,
                    _playerPos.x + QueryHalfWidth,
                    _playerPos.y + QueryHalfHeight,
                    -0.12f);

                GL.End();
            }

            if (_showTargetRays && _highlightedTargets.Count > 0)
            {
                GL.Begin(GL.LINES);
                GL.Color(TargetRayColor);
                for (int i = 0; i < _highlightedTargets.Count; i++)
                {
                    BaseEnemy t = _highlightedTargets[i];
                    if (t == null)
                    {
                        continue;
                    }
                    Vector3 tp = t.transform.position;
                    GL.Vertex3(_playerPos.x, _playerPos.y, -0.15f);
                    GL.Vertex3(tp.x, tp.y, -0.15f);
                }
                GL.End();
            }

            GL.PopMatrix();
        }

        private static void DrawRectLines(float x0, float y0, float x1, float y1, float z)
        {
            GL.Vertex3(x0, y0, z); GL.Vertex3(x1, y0, z);
            GL.Vertex3(x1, y0, z); GL.Vertex3(x1, y1, z);
            GL.Vertex3(x1, y1, z); GL.Vertex3(x0, y1, z);
            GL.Vertex3(x0, y1, z); GL.Vertex3(x0, y0, z);
        }

        private void OnGUI()
        {
            EnsureGuiStyles();

            const float x0 = 12f;
            const float y0 = 12f;
            const float panelW = 490f;
            const float panelH = 316f;
            const float innerX = x0 + 12f;
            const float innerW = panelW - 24f;
            const float gap = 6f;

            GUI.Box(new Rect(x0, y0, panelW, panelH), GUIContent.none, _panelStyle);

            float y = y0 + 10f;
            GUI.Label(new Rect(innerX, y, innerW, 22f), TitleContent, _titleStyle);
            y += 26f;

            float w3 = (innerW - gap * 2f) / 3f;
            if (GUI.Button(new Rect(innerX, y, w3, 28f), BtnV0, _mode == DemoMode.V0_NoPool ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(DemoMode.V0_NoPool, _enemyCount);
            }
            if (GUI.Button(new Rect(innerX + w3 + gap, y, w3, 28f), BtnV1, _mode == DemoMode.V1_Original ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(DemoMode.V1_Original, _enemyCount);
            }
            if (GUI.Button(new Rect(innerX + (w3 + gap) * 2f, y, w3, 28f), BtnV2, _mode == DemoMode.V2_PoolAndGrid ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(DemoMode.V2_PoolAndGrid, _enemyCount);
            }
            y += 32f;

            if (GUI.Button(new Rect(innerX, y, w3, 26f), Btn300, _enemyCount == 300 ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(_mode, 300);
            }
            if (GUI.Button(new Rect(innerX + w3 + gap, y, w3, 26f), Btn1000, _enemyCount == 1000 ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(_mode, 1000);
            }
            if (GUI.Button(new Rect(innerX + (w3 + gap) * 2f, y, w3, 26f), Btn2000, _enemyCount == 2000 ? _btnActiveStyle : _btnStyle))
            {
                SwitchConfig(_mode, 2000);
            }
            y += 30f;

            float w2 = (innerW - gap) / 2f;
            if (GUI.Button(new Rect(innerX, y, w2, 24f), _showSpatialGrid ? BtnGridOn : BtnGridOff, _showSpatialGrid ? _btnActiveStyle : _btnStyle))
            {
                _showSpatialGrid = !_showSpatialGrid;
            }
            if (GUI.Button(new Rect(innerX + w2 + gap, y, w2, 24f), _showTargetRays ? BtnRaysOn : BtnRaysOff, _showTargetRays ? _btnActiveStyle : _btnStyle))
            {
                _showTargetRays = !_showTargetRays;
            }
            y += 30f;

            GUI.Label(new Rect(innerX, y, innerW, 20f), _hudLineMode, _metricStyle); y += 20f;
            GUI.Label(new Rect(innerX, y, innerW, 20f), _hudLineFps, _metricStyle); y += 20f;
            GUI.Label(new Rect(innerX, y, innerW, 20f), _hudLineFrame, _metricStyle); y += 20f;
            GUI.Label(new Rect(innerX, y, innerW, 20f), _hudLineCpu, _metricStyle); y += 20f;
            GUI.Label(new Rect(innerX, y, innerW, 20f), _hudLineGc, _metricStyle); y += 26f;

            GUI.Label(new Rect(innerX, y, innerW, 26f), _hudGateText, _hudPass60Fps ? _badgePassStyle : _badgeFailStyle);
            y += 32f;

            if (GUI.Button(new Rect(innerX, y, w2, 22f), BtnReset, _btnStyle))
            {
                ResetStats();
            }
            if (GUI.Button(new Rect(innerX + w2 + gap, y, w2, 22f), BtnStop, _btnStyle))
            {
                LivePerformanceDemoMenu.StopLiveDemo();
            }
        }

        private void SwitchConfig(DemoMode newMode, int newEnemyCount)
        {
            if (_mode == newMode && _enemyCount == newEnemyCount)
            {
                return;
            }

            _mode = newMode;
            _enemyCount = newEnemyCount;
            RebuildArena(_mode, _enemyCount);
            ResetStats();
        }

        private void RebuildArena(DemoMode mode, int count)
        {
            DisposeArena();

            _arenaRoot = new GameObject("LiveDemoArenaRoot");

            GameObject camGo = new GameObject("LiveDemoCamera");
            camGo.transform.SetParent(_arenaRoot.transform, false);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 19.5f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = BgColor;

            _sharedSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            GameObject playerGo = new GameObject("SimulatedPlayer");
            playerGo.transform.SetParent(_arenaRoot.transform, false);
            playerGo.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            SpriteRenderer playerSr = playerGo.AddComponent<SpriteRenderer>();
            playerSr.sprite = _sharedSprite;
            playerSr.color = PlayerColor;
            playerSr.sortingOrder = 10;
            _playerMarker = playerGo.transform;

            _enemySystem = ScriptableObject.CreateInstance<EnemySystem>();
            _enemySystem.SpatialGridCellSize = SpatialGridCellSize;
            _enemySystem.UseSpatialGrid = mode == DemoMode.V2_PoolAndGrid;

            _poolRuntime = ScriptableObject.CreateInstance<PoolRuntimeSO>();
            _poolRuntime.UsePooling = mode != DemoMode.V0_NoPool;
            _poolRuntime.UseCachedPoolInterface = mode == DemoMode.V2_PoolAndGrid;
            _poolRuntime.Initialize(_arenaRoot.transform);

            GameObject projPrefab = CreatePooledPrefab("DemoProjPrefab", new Color(1f, 0.85f, 0.25f, 0.85f));
            GameObject popupPrefab = CreatePooledPrefab("DemoPopupPrefab", new Color(1f, 0.55f, 0.20f, 0.80f));
            GameObject expPrefab = CreatePooledPrefab("DemoExpPrefab", new Color(0.30f, 0.90f, 1.00f, 0.85f));
            _prefabs.Add(projPrefab);
            _prefabs.Add(popupPrefab);
            _prefabs.Add(expPrefab);

            _poolRuntime.Register(new PoolDefinition(KeyProjectile, new SolePool(projPrefab, 80)));
            _poolRuntime.Register(new PoolDefinition(KeyDamagePopup, new SolePool(popupPrefab, 80)));
            _poolRuntime.Register(new PoolDefinition(KeyExpOrb, new SolePool(expPrefab, 60)));

            _ringBuffer = new GameObject[RingFrames][];
            for (int r = 0; r < RingFrames; r++)
            {
                _ringBuffer[r] = new GameObject[PoolBurstPerFrame];
            }

            System.Random rng = new System.Random(42);
            for (int i = 0; i < count; i++)
            {
                float px = (float)(rng.NextDouble() * (ArenaHalfX * 2.0) - ArenaHalfX);
                float py = (float)(rng.NextDouble() * (ArenaHalfY * 2.0) - ArenaHalfY);
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float spd = 1.5f + (float)(rng.NextDouble() * 2.5);

                GameObject eGo = new GameObject($"DemoEnemy_{i}");
                eGo.transform.SetParent(_arenaRoot.transform, false);
                eGo.transform.position = new Vector3(px, py, 0f);
                eGo.transform.localScale = new Vector3(0.62f, 0.62f, 1f);

                SpriteRenderer sr = eGo.AddComponent<SpriteRenderer>();
                sr.sprite = _sharedSprite;
                sr.color = EnemyNormalColor;

                CircleCollider2D col = eGo.AddComponent<CircleCollider2D>();
                col.radius = 0.4f;
                col.isTrigger = true;

                Rigidbody2D rb = eGo.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;

                DemoEnemy enemy = eGo.AddComponent<DemoEnemy>();
                enemy.Velocity = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd);
                enemy.Renderer = sr;

                _enemies.Add(enemy);
                _enemySystem.AddEnemy(enemy);
            }

            if (mode == DemoMode.V2_PoolAndGrid)
            {
                _enemySystem.SyncSpatialGrid();
            }

            _frameCursor = 0;
            _poolRingCursor = 0;
        }

        private GameObject CreatePooledPrefab(string prefabName, Color color)
        {
            GameObject prefab = new GameObject(prefabName);
            prefab.SetActive(false);
            prefab.transform.localScale = new Vector3(0.35f, 0.35f, 1f);

            SpriteRenderer sr = prefab.AddComponent<SpriteRenderer>();
            sr.sprite = _sharedSprite;
            sr.color = color;
            sr.sortingOrder = 5;

            CircleCollider2D col = prefab.AddComponent<CircleCollider2D>();
            col.radius = 0.25f;
            col.isTrigger = true;

            prefab.AddComponent<DemoPooledObject>();
            return prefab;
        }

        private void DisposeArena()
        {
            _highlightedTargets.Clear();
            _enemies.Clear();

            if (_ringBuffer != null && _poolRuntime != null)
            {
                for (int r = 0; r < _ringBuffer.Length; r++)
                {
                    GameObject[] slot = _ringBuffer[r];
                    if (slot == null) continue;
                    for (int i = 0; i < slot.Length; i++)
                    {
                        if (slot[i] != null)
                        {
                            _poolRuntime.Return(slot[i]);
                            slot[i] = null;
                        }
                    }
                }
            }
            _ringBuffer = null;

            if (_poolRuntime != null)
            {
                _poolRuntime.Unregister(KeyProjectile);
                _poolRuntime.Unregister(KeyDamagePopup);
                _poolRuntime.Unregister(KeyExpOrb);
                DestroyImmediate(_poolRuntime);
                _poolRuntime = null;
            }

            if (_enemySystem != null)
            {
                _enemySystem.ClearEnemies();
                DestroyImmediate(_enemySystem);
                _enemySystem = null;
            }

            for (int i = 0; i < _prefabs.Count; i++)
            {
                if (_prefabs[i] != null)
                {
                    DestroyImmediate(_prefabs[i]);
                }
            }
            _prefabs.Clear();

            if (_sharedSprite != null)
            {
                DestroyImmediate(_sharedSprite);
                _sharedSprite = null;
            }

            if (_arenaRoot != null)
            {
                DestroyImmediate(_arenaRoot);
                _arenaRoot = null;
            }

            GameObject strayPool = GameObject.Find("PoolObjects");
            if (strayPool != null)
            {
                DestroyImmediate(strayPool);
            }
        }

        private void CreateLineMaterial()
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                return;
            }

            _lineMaterial = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _lineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _lineMaterial.SetInt("_ZWrite", 0);
        }

        private void EnsureGuiStyles()
        {
            if (_panelStyle != null)
            {
                return;
            }

            _panelTex = MakeSolidTex(new Color(0.05f, 0.08f, 0.14f, 0.90f));
            _activeBtnTex = MakeSolidTex(new Color(0.14f, 0.46f, 0.88f, 0.98f));
            _passTex = MakeSolidTex(new Color(0.09f, 0.52f, 0.27f, 0.95f));
            _failTex = MakeSolidTex(new Color(0.68f, 0.14f, 0.18f, 0.95f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10),
                normal = { background = _panelTex }
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            _metricStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = new Color(0.91f, 0.95f, 1.0f, 1f) }
            };

            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };

            _btnActiveStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { background = _activeBtnTex, textColor = Color.white },
                hover = { background = _activeBtnTex, textColor = Color.white },
                active = { background = _activeBtnTex, textColor = Color.white }
            };

            _badgePassStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _passTex, textColor = Color.white }
            };

            _badgeFailStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _failTex, textColor = Color.white }
            };
        }

        private static Texture2D MakeSolidTex(Color col)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                DestroyImmediate(tex);
                tex = null;
            }
        }
    }
}
#endif
