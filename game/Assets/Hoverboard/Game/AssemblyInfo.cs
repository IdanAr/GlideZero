using System.Runtime.CompilerServices;

// Edit mode sends no MonoBehaviour messages, so the tests call what they would.
[assembly: InternalsVisibleTo("Hoverboard.Game.Tests")]

// ProjectSetup gives its kept materials the same settings as the views' own.
[assembly: InternalsVisibleTo("Hoverboard.Editor")]

[assembly: InternalsVisibleTo("Hoverboard.Game.PlayTests")]
