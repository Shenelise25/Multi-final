using System.Runtime.CompilerServices;

// Lets the editor-only gameplay checks (Assets/Editor/LighthouseChecks.cs) drive the internal match simulation.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
