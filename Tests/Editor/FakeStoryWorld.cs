using System.Collections.Generic;
using Retro.QuestSystem.Story.Editor;

namespace Retro.QuestSystem.Story.Tests
{
    /// <summary>A hand-filled project for validator tests.</summary>
    public sealed class FakeStoryWorld : IStoryWorld
    {
        public readonly HashSet<string> Items = new HashSet<string>();
        public readonly HashSet<string> Voices = new HashSet<string>();
        public readonly Dictionary<string, string[]> ExternalQuests = new Dictionary<string, string[]>();
        public readonly HashSet<(StoryRefKind, string)> External = new HashSet<(StoryRefKind, string)>();

        public bool ItemExists(string idOrName) => Items.Contains(idOrName);
        public bool VoiceExists(string name) => Voices.Contains(name);
        public bool QuestExistsOutsideStories(string questId) => ExternalQuests.ContainsKey(questId);

        public string QuestOfExternalObjective(string objectiveId)
        {
            foreach (KeyValuePair<string, string[]> quest in ExternalQuests)
                if (System.Array.IndexOf(quest.Value, objectiveId) >= 0) return quest.Key;
            return null;
        }

        public bool IsReferencedOutsideStories(StoryRefKind kind, string id, string storyFile) => External.Contains((kind, id));
    }
}
