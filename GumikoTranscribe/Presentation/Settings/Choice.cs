namespace GumikoTranscribe.Presentation.Settings;

/// <summary>A named choice in a drop-down that sets an on/off setting.</summary>
public sealed record Choice(bool Value, string Name);

/// <summary>A named choice in a drop-down that sets a number of seconds.</summary>
public sealed record SecondsChoice(int Value, string Name);
