using System.Collections.Generic;

namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>Everything a .story file says, before it becomes assets. Names are normalised (see <see cref="StoryNames"/>).</summary>
    public sealed class StoryDocument
    {
        public string File;
        public readonly List<CastEntry> Cast = new List<CastEntry>();
        public readonly List<QuestBlock> Quests = new List<QuestBlock>();
        public readonly List<NpcBlock> Npcs = new List<NpcBlock>();
        public readonly List<Section> Sections = new List<Section>();
        public readonly List<StoryDiagnostic> Diagnostics = new List<StoryDiagnostic>();
    }

    public sealed class CastEntry
    {
        public string Key;
        public string DisplayName;
        public string Voice;
        public int Line;
    }

    public sealed class QuestBlock
    {
        public string Id;
        public string Title;
        public string About = "";
        public readonly List<ObjectiveEntry> Objectives = new List<ObjectiveEntry>();
        public int Line;
    }

    public sealed class ObjectiveEntry
    {
        public string Id;
        public string Description;
        public int Count = 1;
        public bool Optional;
        public int Line;
    }

    public sealed class NpcBlock
    {
        public string Speaker;
        public readonly List<NpcRule> Rules = new List<NpcRule>();
        public int Line;
    }

    public sealed class NpcRule
    {
        public readonly List<Cond> Conditions = new List<Cond>();
        public string Target;
        public string Prompt;
        public bool IsOtherwise;
        public int Line;
    }

    public sealed class Section
    {
        public const string End = "END";

        public string Name;
        public bool SceneEntry;
        public readonly List<ActionRef> StartActions = new List<ActionRef>();
        public readonly List<Beat> Beats = new List<Beat>();
        public readonly List<ChoiceRef> Choices = new List<ChoiceRef>();
        /// <summary>Null when no "-> ..." was written; <see cref="End"/> for "-> END".</summary>
        public string Goto;
        public int GotoLine;
        public int Line;
    }

    /// <summary>Consecutive lines by one speaker in one mood. Each becomes one DialogueDefinition.</summary>
    public sealed class Beat
    {
        public string Speaker;
        public string Mood;
        public readonly List<(string Text, int Line)> Lines = new List<(string Text, int Line)>();
        public int Line => Lines.Count > 0 ? Lines[0].Line : 0;
    }

    public sealed class ChoiceRef
    {
        public string Label;
        public readonly List<Cond> Conditions = new List<Cond>();
        public readonly List<ActionRef> Actions = new List<ActionRef>();
        /// <summary>Null when no arrow was written; <see cref="Section.End"/> for "-> END".</summary>
        public string Target;
        public int Line;
    }

    public enum CondKind { Flag, Quest, Objective, HasItem }

    public sealed class Cond
    {
        public CondKind Kind;
        public string Subject;
        public bool Negated;
        public QuestStatus QuestState;
        public int Count = 1;
        public int Line;
    }

    public enum ActionKind { SetFlag, ClearFlag, StartQuest, Complete, Progress, Give, Take }

    public sealed class ActionRef
    {
        public ActionKind Kind;
        public string Subject;
        public int Count = 1;
        public int Line;
    }
}
