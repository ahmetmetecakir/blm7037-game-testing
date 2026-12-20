using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace GameTests.Performance
{
    public struct FrameSample
    {
        public int FrameIndex;
        public double FrameTimeMs;
        public double Fps;
        public double MainThreadMs;
        public long GcAllocBytes;
        public double UsedMemoryMb;
        public double QueryTimeMs;
    }

    public struct MicroQuerySample
    {
        public string Mode;
        public int EnemyCount;
        public int Seed;
        public int Cycle;
        public int QueriesInBatch;
        public double QueryTimeMs;
        public double SyncTimeMs;
        public long GcAllocBytes;
        public int ResultCount;
    }

    public struct MicroPoolSample
    {
        public string Mode;
        public int BatchSize;
        public int Seed;
        public int Cycle;
        public double CycleTimeMs;
        public long GcAllocBytes;
    }

    [Serializable]
    public sealed class HardwareInfoData
    {
        public string timestampUtc;
        public string unityVersion;
        public string platform;
        public string operatingSystem;
        public string deviceModel;
        public string processorType;
        public int processorCount;
        public int systemMemorySizeMb;
        public string graphicsDeviceName;
        public string graphicsDeviceType;
        public int graphicsMemorySizeMb;
        public int screenWidth;
        public int screenHeight;
        public int vSyncCount;
        public int targetFrameRate;
        public bool isBatchMode;
        public string scriptingBackend;
    }

    [Serializable]
    public sealed class ExperimentConfigData
    {
        public string[] modes;
        public int[] enemyCounts;
        public int[] seeds;
        public float warmupSeconds;
        public float measureSeconds;
        public int queriesPerFrame;
        public int poolBurstPerFrame;
        public float spatialGridCellSize;
        public float queryHalfWidth;
        public float queryHalfHeight;
        public int microQueryIterations;
        public int microPoolBatchSize;
        public int microPoolCycles;
    }

    public sealed class FrameProfilerScope : IDisposable
    {
        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _gcAlloc;
        private ProfilerRecorder _totalMemory;
        private bool _disposed;

        public FrameProfilerScope()
        {
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15);
            _totalMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 15);
        }

        public double GetMainThreadMs(double fallbackMs)
        {
            if (_mainThread.Valid && _mainThread.Count > 0 && _mainThread.LastValue > 0)
            {
                return _mainThread.LastValue * 1e-6;
            }

            return fallbackMs;
        }

        public long GetGcAllocBytes()
        {
            if (_gcAlloc.Valid && _gcAlloc.Count > 0)
            {
                return _gcAlloc.LastValue;
            }

            return 0L;
        }

        public double GetUsedMemoryMb()
        {
            if (_totalMemory.Valid && _totalMemory.Count > 0 && _totalMemory.LastValue > 0)
            {
                return _totalMemory.LastValue / (1024.0 * 1024.0);
            }

            return GC.GetTotalMemory(false) / (1024.0 * 1024.0);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_mainThread.Valid) _mainThread.Dispose();
            if (_gcAlloc.Valid) _gcAlloc.Dispose();
            if (_totalMemory.Valid) _totalMemory.Dispose();
        }
    }

    public static class BenchmarkTelemetry
    {
        public const string FrameCsvHeader = "mode,enemy_count,seed,frame_index,frame_time_ms,fps,main_thread_ms,gc_alloc_bytes,used_memory_mb,query_time_ms";
        public const string MicroQueryCsvHeader = "mode,enemy_count,seed,cycle,queries_in_batch,query_time_ms,sync_time_ms,gc_alloc_bytes,result_count";
        public const string MicroPoolCsvHeader = "mode,batch_size,seed,cycle,cycle_time_ms,gc_alloc_bytes";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string ResolveResultsDirectory()
        {
            string resultsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "results"));
            Directory.CreateDirectory(resultsDir);
            return resultsDir;
        }

        public static void WriteFrameCsvHeader(string filePath)
        {
            EnsureParentDirectory(filePath);
            using var writer = new StreamWriter(filePath, append: false, Utf8NoBom);
            writer.WriteLine(FrameCsvHeader);
        }

        public static void AppendFrameSamples(string filePath, string mode, int enemyCount, int seed, List<FrameSample> samples)
        {
            EnsureParentDirectory(filePath);
            using var writer = new StreamWriter(filePath, append: true, Utf8NoBom);

            for (int i = 0; i < samples.Count; i++)
            {
                FrameSample s = samples[i];
                writer.Write(mode);
                writer.Write(',');
                writer.Write(enemyCount.ToString(Invariant));
                writer.Write(',');
                writer.Write(seed.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.FrameIndex.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.FrameTimeMs.ToString("F4", Invariant));
                writer.Write(',');
                writer.Write(s.Fps.ToString("F2", Invariant));
                writer.Write(',');
                writer.Write(s.MainThreadMs.ToString("F4", Invariant));
                writer.Write(',');
                writer.Write(s.GcAllocBytes.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.UsedMemoryMb.ToString("F3", Invariant));
                writer.Write(',');
                writer.WriteLine(s.QueryTimeMs.ToString("F5", Invariant));
            }
        }

        public static void WriteMicroQueryCsv(string filePath, List<MicroQuerySample> samples)
        {
            EnsureParentDirectory(filePath);
            using var writer = new StreamWriter(filePath, append: false, Utf8NoBom);
            writer.WriteLine(MicroQueryCsvHeader);

            for (int i = 0; i < samples.Count; i++)
            {
                MicroQuerySample s = samples[i];
                writer.Write(s.Mode);
                writer.Write(',');
                writer.Write(s.EnemyCount.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.Seed.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.Cycle.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.QueriesInBatch.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.QueryTimeMs.ToString("F5", Invariant));
                writer.Write(',');
                writer.Write(s.SyncTimeMs.ToString("F5", Invariant));
                writer.Write(',');
                writer.Write(s.GcAllocBytes.ToString(Invariant));
                writer.Write(',');
                writer.WriteLine(s.ResultCount.ToString(Invariant));
            }
        }

        public static void WriteMicroPoolCsv(string filePath, List<MicroPoolSample> samples)
        {
            EnsureParentDirectory(filePath);
            using var writer = new StreamWriter(filePath, append: false, Utf8NoBom);
            writer.WriteLine(MicroPoolCsvHeader);

            for (int i = 0; i < samples.Count; i++)
            {
                MicroPoolSample s = samples[i];
                writer.Write(s.Mode);
                writer.Write(',');
                writer.Write(s.BatchSize.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.Seed.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.Cycle.ToString(Invariant));
                writer.Write(',');
                writer.Write(s.CycleTimeMs.ToString("F5", Invariant));
                writer.Write(',');
                writer.WriteLine(s.GcAllocBytes.ToString(Invariant));
            }
        }

        public static void WriteHardwareInfoJson(string resultsDir)
        {
            Directory.CreateDirectory(resultsDir);

#if ENABLE_IL2CPP
            const string scriptingBackend = "IL2CPP";
#else
            const string scriptingBackend = "Mono";
#endif

            var info = new HardwareInfoData
            {
                timestampUtc = DateTime.UtcNow.ToString("o", Invariant),
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                operatingSystem = SystemInfo.operatingSystem,
                deviceModel = SystemInfo.deviceModel,
                processorType = SystemInfo.processorType,
                processorCount = SystemInfo.processorCount,
                systemMemorySizeMb = SystemInfo.systemMemorySize,
                graphicsDeviceName = SystemInfo.graphicsDeviceName,
                graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                graphicsMemorySizeMb = SystemInfo.graphicsMemorySize,
                screenWidth = Screen.width,
                screenHeight = Screen.height,
                vSyncCount = QualitySettings.vSyncCount,
                targetFrameRate = Application.targetFrameRate,
                isBatchMode = Application.isBatchMode,
                scriptingBackend = scriptingBackend
            };

            string path = Path.Combine(resultsDir, "hardware_info.json");
            File.WriteAllText(path, JsonUtility.ToJson(info, true), Utf8NoBom);
        }

        public static void WriteExperimentConfigJson(string resultsDir, ExperimentConfigData config)
        {
            Directory.CreateDirectory(resultsDir);
            string path = Path.Combine(resultsDir, "experiment_config.json");
            File.WriteAllText(path, JsonUtility.ToJson(config, true), Utf8NoBom);
        }

        private static void EnsureParentDirectory(string filePath)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
