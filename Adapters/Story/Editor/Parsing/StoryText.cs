using System.Text.RegularExpressions;

namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>
    /// Undoes what Google Docs does to pasted or exported text (curly quotes, arrows, bullets, odd spaces) so the
    /// parser only sees one spelling of everything. Keeps one output line per input line, so line numbers still match.
    /// </summary>
    public static class StoryText
    {
        private static readonly Regex Arrow = new Regex(@"\s*(?:-{1,2}>|[–—]>|=>|→|⟶|⇒)\s*", RegexOptions.Compiled);
        private static readonly Regex Bullet = new Regex(@"^(?:[*\-•●◦▪‣⁃]|>)\s+", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@" {2,}", RegexOptions.Compiled);

        public static string[] Normalize(string raw)
        {
            if (raw == null) return new string[0];
            string text = raw.Replace("﻿", "").Replace("​", "").Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = NormalizeLine(lines[i]);
            return lines;
        }

        private static string NormalizeLine(string line)
        {
            line = line
                .Replace('‘', '\'').Replace('’', '\'').Replace('‚', '\'')
                .Replace('“', '"').Replace('”', '"').Replace('„', '"')
                .Replace(' ', ' ').Replace(' ', ' ').Replace(' ', ' ').Replace('\t', ' ');
            line = Spaces.Replace(line.Trim(), " ");
            line = Arrow.Replace(line, " -> ").Trim();
            if (line.StartsWith("->")) return line;
            return Bullet.Replace(line, "> ");
        }
    }
}
