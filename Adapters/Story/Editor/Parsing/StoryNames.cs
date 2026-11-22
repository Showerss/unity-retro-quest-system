using System.Text.RegularExpressions;

namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>"Kit Offer", "kit-offer" and "KIT_OFFER" all mean kit_offer.</summary>
    public static class StoryNames
    {
        private static readonly Regex NonWord = new Regex(@"[^a-z0-9]+", RegexOptions.Compiled);

        public static string Normalize(string name)
            => name == null ? "" : NonWord.Replace(name.ToLowerInvariant(), "_").Trim('_');
    }
}
