namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>What a reference outside story files points at, so the project can look for it the right way.</summary>
    public enum StoryRefKind { Flag, Quest, Objective, Section }

    /// <summary>The parts of the Unity project the validator needs to know about, beyond the story files themselves.</summary>
    public interface IStoryWorld
    {
        /// <summary>An ItemDefinition whose id or display name normalises to this.</summary>
        bool ItemExists(string idOrName);

        /// <summary>A SpeechVoice asset called Name or SO_Voice_Name.</summary>
        bool VoiceExists(string name);

        /// <summary>A QuestDefinition asset (not from a story file) with this questId.</summary>
        bool QuestExistsOutsideStories(string questId);

        /// <summary>The questId of the non-story QuestDefinition that has this objective, or null.</summary>
        string QuestOfExternalObjective(string objectiveId);

        /// <summary>
        /// True when something other than a story file uses this: a scene, prefab, asset or script. For example a
        /// QuestTrigger naming an objective, a sequence setting a flag, or a chapter listing a quest.
        /// </summary>
        bool IsReferencedOutsideStories(StoryRefKind kind, string id, string storyFile);
    }
}
