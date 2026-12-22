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
            var bad = new Regex(@"\bUnityEngine\b|\bDateTime\b|\bStopwatch\b|Environment\.TickCount|\bRandom\b");
            var files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
            Assert.That(files, Is.Not.Empty);
            Assert.That(files.Where(f => bad.IsMatch(File.ReadAllText(f))), Is.Empty);
        }
    }
}
