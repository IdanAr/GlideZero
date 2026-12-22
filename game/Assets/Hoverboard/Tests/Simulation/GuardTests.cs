using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Simulation.Tests
{
    public class GuardTests
    {
        [Test]
        public void SimulationAssembly_HasNoEngineReference() =>
            Assert.That(typeof(SimConstants).Assembly.GetReferencedAssemblies().Select(a => a.Name),
                Has.None.StartsWith("UnityEngine"));

        [Test]
        public void SimulationSource_UsesNoClockOrUnseededRandom()
        {
            var dir = Path.Combine(Application.dataPath, "Hoverboard/Simulation");
            var bad = new Regex(@"\bUnityEngine\b|\bDateTime\b|\bStopwatch\b|Environment\.TickCount|new\s+(System\.)?Random\s*\(");
            var hits = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
                .Where(f => bad.IsMatch(File.ReadAllText(f)));
            Assert.That(hits, Is.Empty);
        }
    }
}
