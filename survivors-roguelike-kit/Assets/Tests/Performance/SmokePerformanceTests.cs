using System.Collections;
using NUnit.Framework;
using Unity.PerformanceTesting;
using UnityEngine.TestTools;

namespace GameTests.Performance
{
    [Category("Smoke")]
    public class SmokePerformanceTests
    {
        [UnityTest, Performance]
        public IEnumerator PerformancePackage_FrameMeasurement_RunsSuccessfully()
        {
            yield return Measure.Frames()
                .WarmupCount(2)
                .MeasurementCount(5)
                .Run();
        }
    }
}
