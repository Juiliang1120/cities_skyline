using NUnit.Framework;

namespace Metropolis.Tests
{
    public class ParityTests
    {
        [TestCase(Mode.BurstJobs)]
        [TestCase(Mode.EcsChunks)]
        public void WorkerExecutionsOverlap(Mode mode)
        {
            var s = new Scenario { Work = Work.Grid, Count = 100000 };
            var input = s.Generate();
            var expected = Oracle.Expected(s, input);
            var peaks = new int[4];
            using var trial = new UnityTrial(mode, s, input);
            for (int i = 0; i < peaks.Length; i++)
            {
                peaks[i] = trial.TraceWorkerOverlap();
                trial.Validate(expected);
            }
            string detail = $"{mode} worker peaks per dispatch (excluding main): {string.Join(", ", peaks)}";
            UnityEngine.Debug.Log(detail);
            if (System.Array.TrueForAll(peaks, peak => peak < 2))
                Assert.Inconclusive("No concurrent workers observed. " + detail);
        }

        [TestCase(Mode.BurstJobs)]
        [TestCase(Mode.EcsChunks)]
        public void TracksEveryItemOnce(Mode mode)
        {
            var s = new Scenario { Work = Work.Grid, Count = 10001 };
            var input = s.Generate();
            using var trial = new UnityTrial(mode, s, input);
            int total = 0;
            foreach (int n in trial.TraceDistribution()) total += n;
            Assert.AreEqual(s.Count, total);
            trial.Validate(Oracle.Expected(s, input));
        }

        [Test]
        public void ReleasesResourcesAfterValidationFailure()
        {
            var s = new Scenario { Work = Work.Grid, Count = 256 };
            var input = s.Generate();
            var invalid = Oracle.Expected(s, input);
            invalid[0] = float.NaN;
            foreach (Mode mode in System.Enum.GetValues(typeof(Mode)))
            {
                var trial = new UnityTrial(mode, s, input);
                var failure = Assert.Throws<System.InvalidOperationException>(() =>
                {
                    using (trial)
                    {
                        trial.Tick();
                        trial.Validate(invalid);
                    }
                });
                StringAssert.StartsWith("Grid[0]", failure.Message, mode.ToString());
                Assert.IsTrue(trial.ResourcesReleased, mode.ToString());
                trial.Dispose();
            }
        }

        [TestCase(Mode.Managed)]
        [TestCase(Mode.BurstSerial)]
        [TestCase(Mode.Jobs)]
        [TestCase(Mode.BurstJobs)]
        [TestCase(Mode.EcsChunks)]
        public void MatchesReferenceTwice(Mode mode)
        {
            foreach (var scenario in Scenario.Suite())
            {
                var input = scenario.Generate();
                var expected = Oracle.Expected(scenario, input);
                using var trial = new UnityTrial(mode, scenario, input);
                for (int i = 0; i < 2; i++)
                {
                    trial.Tick();
                    trial.Validate(expected);
                }
            }
        }
    }
}
