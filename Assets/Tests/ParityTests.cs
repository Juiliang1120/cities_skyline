using NUnit.Framework;

namespace Metropolis.Tests
{
    public class ParityTests
    {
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
            var invalid = new float[s.Count];
            invalid[0] = float.NaN;
            foreach (Mode mode in System.Enum.GetValues(typeof(Mode)))
            {
                var trial = new UnityTrial(mode, s, input);
                Assert.Throws<System.InvalidOperationException>(() =>
                {
                    using (trial)
                    {
                        trial.Tick();
                        trial.Validate(invalid);
                    }
                });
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
