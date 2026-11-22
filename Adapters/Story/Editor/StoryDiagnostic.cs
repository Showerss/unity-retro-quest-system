namespace Retro.QuestSystem.Story.Editor
{
    public enum StorySeverity { Error, Warning, Info }

    /// <summary>One problem found in a story file, pointing at the line to fix.</summary>
    public readonly struct StoryDiagnostic
    {
        public StorySeverity Severity { get; }
        public string File { get; }
        public int Line { get; }
        public string Message { get; }

        public StoryDiagnostic(StorySeverity severity, string file, int line, string message)
        {
            Severity = severity;
            File = file;
            Line = line;
            Message = message;
        }

        public override string ToString() => $"{File}:{Line}: {Message}";
    }
}
