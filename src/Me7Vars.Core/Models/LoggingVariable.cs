namespace Me7Vars.Core;

/// <summary>A variable chosen for logging, by A2L (or .ecu) name, with the comment for the .ecu.</summary>
public sealed record LoggingVariable(string Name, string Comment);

/// <summary>One line of a .ecu file. An empty comment means the A2L description.</summary>
public sealed record EcuEntry(Found Variable, string Comment);
