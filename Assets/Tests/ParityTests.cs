using NUnit.Framework;

namespace Metropolis.Tests
{
    public class ParityTests
    {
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
