using System.Collections.Generic;
using System.Linq;

namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>
    /// Finds story bugs before playtesting: broken links, flags nobody sets or checks, quests that can't finish,
    /// sections nobody can reach, and names that don't exist. Every finding points at a file and line.
    /// </summary>
    public static class StoryValidator
    {
        private readonly struct Use
        {
            public readonly StoryDocument Doc;
            public readonly int Line;
            public Use(StoryDocument doc, int line) { Doc = doc; Line = line; }
        }

        private sealed class Index
        {
            public readonly Dictionary<string, (StoryDocument Doc, QuestBlock Quest)> Quests = new Dictionary<string, (StoryDocument, QuestBlock)>();
            public readonly Dictionary<string, (StoryDocument Doc, QuestBlock Quest, ObjectiveEntry Objective)> Objectives = new Dictionary<string, (StoryDocument, QuestBlock, ObjectiveEntry)>();
            public readonly Dictionary<string, List<Use>> FlagSets = new Dictionary<string, List<Use>>();
            public readonly Dictionary<string, List<Use>> FlagChecks = new Dictionary<string, List<Use>>();
            public readonly HashSet<string> QuestStarts = new HashSet<string>();
            public readonly HashSet<string> ObjectiveCompletions = new HashSet<string>();
            public readonly Dictionary<string, HashSet<string>> SectionsByFile = new Dictionary<string, HashSet<string>>();
        }

        public static List<StoryDiagnostic> Validate(IReadOnlyList<StoryDocument> docs, IStoryWorld world)
        {
            var results = new List<StoryDiagnostic>();
            foreach (StoryDocument doc in docs) results.AddRange(doc.Diagnostics);

            Index index = BuildIndex(docs, world, results);
            foreach (StoryDocument doc in docs)
            {
                CheckCast(doc, world, results);
                CheckSections(doc, index, results);
                CheckReferences(doc, index, world, results);
                CheckReachability(doc, world, results);
                CheckNpcs(doc, index, results);
            }
            CheckFlags(index, world, results);
            CheckQuests(index, world, results);
            return results;
        }

        private static void Add(List<StoryDiagnostic> results, StorySeverity severity, StoryDocument doc, int line, string message)
            => results.Add(new StoryDiagnostic(severity, doc.File, line, message));

        private static IEnumerable<(Cond Cond, StoryDocument Doc)> AllConditions(StoryDocument doc)
        {
            foreach (NpcBlock npc in doc.Npcs)
                foreach (NpcRule rule in npc.Rules)
                    foreach (Cond c in rule.Conditions) yield return (c, doc);
            foreach (Section section in doc.Sections)
                foreach (ChoiceRef choice in section.Choices)
                    foreach (Cond c in choice.Conditions) yield return (c, doc);
        }

        private static IEnumerable<ActionRef> AllActions(StoryDocument doc)
        {
            foreach (Section section in doc.Sections)
            {
                foreach (ActionRef a in section.StartActions) yield return a;
                foreach (ChoiceRef choice in section.Choices)
                    foreach (ActionRef a in choice.Actions) yield return a;
            }
        }

        private static Index BuildIndex(IReadOnlyList<StoryDocument> docs, IStoryWorld world, List<StoryDiagnostic> results)
        {
            var index = new Index();
            foreach (StoryDocument doc in docs)
            {
                foreach (QuestBlock quest in doc.Quests)
                {
                    if (index.Quests.TryGetValue(quest.Id, out var first))
                        Add(results, StorySeverity.Error, doc, quest.Line, $"There's already a quest called '{quest.Id}' ({first.Doc.File}:{first.Quest.Line}). Give this one another name.");
                    else if (world.QuestExistsOutsideStories(quest.Id))
                        Add(results, StorySeverity.Error, doc, quest.Line, $"A quest called '{quest.Id}' already exists in the project. Give this one another name.");
                    else index.Quests[quest.Id] = (doc, quest);

                    foreach (ObjectiveEntry objective in quest.Objectives)
                    {
                        if (index.Objectives.TryGetValue(objective.Id, out var other))
                            Add(results, StorySeverity.Error, doc, objective.Line, $"Objective '{objective.Id}' is already used by quest '{other.Quest.Id}' ({other.Doc.File}:{other.Objective.Line}). Objective names must be unique.");
                        else if (world.QuestOfExternalObjective(objective.Id) is string owner)
                            Add(results, StorySeverity.Error, doc, objective.Line, $"Objective '{objective.Id}' is already used by quest '{owner}' in the project. Objective names must be unique.");
                        else index.Objectives[objective.Id] = (doc, quest, objective);
                    }
                }

                var sections = new HashSet<string>();
                foreach (Section section in doc.Sections) sections.Add(section.Name);
                index.SectionsByFile[doc.File] = sections;

                foreach (ActionRef action in AllActions(doc))
                {
                    switch (action.Kind)
                    {
                        case ActionKind.SetFlag:
                        case ActionKind.ClearFlag: Uses(index.FlagSets, action.Subject).Add(new Use(doc, action.Line)); break;
                        case ActionKind.StartQuest: index.QuestStarts.Add(action.Subject); break;
                        case ActionKind.Complete:
                        case ActionKind.Progress: index.ObjectiveCompletions.Add(action.Subject); break;
                    }
                }
                foreach (var (cond, _) in AllConditions(doc))
                    if (cond.Kind == CondKind.Flag) Uses(index.FlagChecks, cond.Subject).Add(new Use(doc, cond.Line));
            }
            return index;
        }

        private static List<Use> Uses(Dictionary<string, List<Use>> map, string key)
        {
            if (!map.TryGetValue(key, out List<Use> list)) map[key] = list = new List<Use>();
            return list;
        }

        private static string Upper(string key) => key.ToUpperInvariant();

        private static void CheckCast(StoryDocument doc, IStoryWorld world, List<StoryDiagnostic> results)
        {
            var cast = new HashSet<string>();
            foreach (CastEntry entry in doc.Cast)
            {
                if (!cast.Add(entry.Key))
                    Add(results, StorySeverity.Error, doc, entry.Line, $"{Upper(entry.Key)} is in the CAST twice.");
                if (entry.Voice != null && !world.VoiceExists(entry.Voice))
                    Add(results, StorySeverity.Warning, doc, entry.Line, $"There's no voice called '{entry.Voice}'. {Upper(entry.Key)} will use the default voice.");
            }

            foreach (Section section in doc.Sections)
                foreach (Beat beat in section.Beats)
                    if (!cast.Contains(beat.Speaker))
                        Add(results, StorySeverity.Error, doc, beat.Line, $"{Upper(beat.Speaker)} isn't in CAST. Add a line like {Upper(beat.Speaker)} = Their Name under CAST.");

            foreach (NpcBlock npc in doc.Npcs)
                if (!cast.Contains(npc.Speaker))
                    Add(results, StorySeverity.Error, doc, npc.Line, $"{Upper(npc.Speaker)} isn't in CAST. Add a line like {Upper(npc.Speaker)} = Their Name under CAST.");
        }

        private static void CheckSections(StoryDocument doc, Index index, List<StoryDiagnostic> results)
        {
            var seen = new HashSet<string>();
            foreach (Section section in doc.Sections)
            {
                if (section.Name.Length > 0 && !seen.Add(section.Name))
                    Add(results, StorySeverity.Error, doc, section.Line, $"There are two sections called '{section.Name}' in this file. Rename one.");

                if (section.Beats.Count == 0)
                    Add(results, StorySeverity.Error, doc, section.Line, $"Section '{section.Name}' has no lines, so it can't be shown. Add at least one NAME: line.");

                foreach (ChoiceRef choice in section.Choices)
                {
                    if (choice.Target == null)
                        Add(results, StorySeverity.Warning, doc, choice.Line, "This choice doesn't say where it goes, so the conversation ends. Write -> END if that's intended.");
                    else CheckTarget(doc, index, choice.Target, choice.Line, results);
                }

                if (section.Choices.Count == 0)
                {
                    if (section.Goto == null)
                        Add(results, StorySeverity.Warning, doc, section.Line, $"Section '{section.Name}' has no choices and no -> at the end, so the conversation ends. Write -> END if that's intended.");
                    else CheckTarget(doc, index, section.Goto, section.GotoLine, results);
                }
                else if (section.Goto != null)
                    Add(results, StorySeverity.Warning, doc, section.GotoLine, "This -> is ignored because the section ends with choices.");
            }
        }

        private static void CheckTarget(StoryDocument doc, Index index, string target, int line, List<StoryDiagnostic> results)
        {
            if (target == Section.End || index.SectionsByFile[doc.File].Contains(target)) return;

            string elsewhere = index.SectionsByFile.Where(p => p.Key != doc.File && p.Value.Contains(target)).Select(p => p.Key).FirstOrDefault();
            if (elsewhere != null)
                Add(results, StorySeverity.Error, doc, line, $"Section '{target}' is in {elsewhere}. A -> can only go to a section in the same file.");
            else
                Add(results, StorySeverity.Error, doc, line, $"There's no section called '{target}' in this file. Check the spelling, or add === {target}.");
        }

        private static void CheckReferences(StoryDocument doc, Index index, IStoryWorld world, List<StoryDiagnostic> results)
        {
            foreach (var (cond, _) in AllConditions(doc))
            {
                switch (cond.Kind)
                {
                    case CondKind.Quest: CheckQuestKnown(doc, index, world, cond.Subject, cond.Line, results); break;
                    case CondKind.Objective: CheckObjectiveKnown(doc, index, world, cond.Subject, cond.Line, results); break;
                    case CondKind.HasItem: CheckItemKnown(doc, world, cond.Subject, cond.Line, results); break;
                }

                if (cond.Kind == CondKind.Quest && cond.QuestState != QuestStatus.NotStarted && IsQuestKnown(index, world, cond.Subject) &&
                    !index.QuestStarts.Contains(cond.Subject) && !world.IsReferencedOutsideStories(StoryRefKind.Quest, cond.Subject, doc.File))
                    Add(results, StorySeverity.Warning, doc, cond.Line, $"This can never be true: nothing ever starts quest '{cond.Subject}'.");
            }

            foreach (ActionRef action in AllActions(doc))
            {
                switch (action.Kind)
                {
                    case ActionKind.StartQuest: CheckQuestKnown(doc, index, world, action.Subject, action.Line, results); break;
                    case ActionKind.Complete:
                    case ActionKind.Progress: CheckObjectiveKnown(doc, index, world, action.Subject, action.Line, results); break;
                    case ActionKind.Give:
                    case ActionKind.Take: CheckItemKnown(doc, world, action.Subject, action.Line, results); break;
                }
            }
        }

        private static bool IsQuestKnown(Index index, IStoryWorld world, string id)
            => index.Quests.ContainsKey(id) || world.QuestExistsOutsideStories(id);

        private static void CheckQuestKnown(StoryDocument doc, Index index, IStoryWorld world, string id, int line, List<StoryDiagnostic> results)
        {
            if (!IsQuestKnown(index, world, id))
                Add(results, StorySeverity.Error, doc, line, $"There's no quest called '{id}'. Add a QUEST {id} = Title block, or check the spelling.");
        }

        private static void CheckObjectiveKnown(StoryDocument doc, Index index, IStoryWorld world, string id, int line, List<StoryDiagnostic> results)
        {
            if (!index.Objectives.ContainsKey(id) && world.QuestOfExternalObjective(id) == null)
                Add(results, StorySeverity.Error, doc, line, $"There's no objective called '{id}' in any quest. Check the spelling.");
        }

        private static void CheckItemKnown(StoryDocument doc, IStoryWorld world, string item, int line, List<StoryDiagnostic> results)
        {
            if (!world.ItemExists(item))
                Add(results, StorySeverity.Error, doc, line, $"There's no item called '{item}' in the game. Check its name, or ask for it to be made.");
        }

        private static void CheckReachability(StoryDocument doc, IStoryWorld world, List<StoryDiagnostic> results)
        {
            Dictionary<string, Section> byName = new Dictionary<string, Section>();
            foreach (Section section in doc.Sections) if (!byName.ContainsKey(section.Name)) byName[section.Name] = section;

            var reached = new HashSet<string>();
            var queue = new Queue<string>();
            void Visit(string name)
            {
                if (name != null && byName.ContainsKey(name) && reached.Add(name)) queue.Enqueue(name);
            }

            foreach (NpcBlock npc in doc.Npcs)
                foreach (NpcRule rule in npc.Rules) Visit(rule.Target);
            foreach (Section section in doc.Sections)
                if (section.SceneEntry || world.IsReferencedOutsideStories(StoryRefKind.Section, section.Name, doc.File)) Visit(section.Name);

            while (queue.Count > 0)
            {
                Section section = byName[queue.Dequeue()];
                foreach (ChoiceRef choice in section.Choices) Visit(choice.Target);
                if (section.Choices.Count == 0) Visit(section.Goto);
            }

            foreach (Section section in byName.Values)
                if (!reached.Contains(section.Name))
                    Add(results, StorySeverity.Warning, doc, section.Line,
                        $"The player can't reach section '{section.Name}': no NPC opening, choice or -> leads here. If a scene opens it directly, write === {section.Name} (scene).");
        }

        private static void CheckNpcs(StoryDocument doc, Index index, List<StoryDiagnostic> results)
        {
            foreach (NpcBlock npc in doc.Npcs)
            {
                foreach (NpcRule rule in npc.Rules)
                {
                    if (rule.Target == Section.End)
                        Add(results, StorySeverity.Error, doc, rule.Line, "An NPC line must name the section to play, not END.");
                    else CheckTarget(doc, index, rule.Target, rule.Line, results);
                }

                if (!npc.Rules.Any(r => r.IsOtherwise))
                    Add(results, StorySeverity.Warning, doc, npc.Line, $"{Upper(npc.Speaker)} has no 'otherwise ->' line, so they'll have nothing to say when no 'when' matches.");
            }
        }

        private static void CheckFlags(Index index, IStoryWorld world, List<StoryDiagnostic> results)
        {
            foreach (KeyValuePair<string, List<Use>> check in index.FlagChecks)
            {
                if (index.FlagSets.ContainsKey(check.Key)) continue;
                Use first = check.Value[0];
                if (world.IsReferencedOutsideStories(StoryRefKind.Flag, check.Key, first.Doc.File))
                {
                    Add(results, StorySeverity.Info, first.Doc, first.Line, $"Flag '{check.Key}' is never set in a story file, but it's used outside story files, so it's assumed to be set there.");
                    continue;
                }
                foreach (Use use in check.Value)
                    Add(results, StorySeverity.Error, use.Doc, use.Line, $"Nothing ever sets flag '{check.Key}', so this check can never pass. Add [set {check.Key}] somewhere, or check the spelling.");
            }

            foreach (KeyValuePair<string, List<Use>> set in index.FlagSets)
            {
                if (index.FlagChecks.ContainsKey(set.Key)) continue;
                Use first = set.Value[0];
                if (world.IsReferencedOutsideStories(StoryRefKind.Flag, set.Key, first.Doc.File))
                {
                    Add(results, StorySeverity.Info, first.Doc, first.Line, $"Flag '{set.Key}' is never checked in a story file, but it's used outside story files.");
                    continue;
                }
                foreach (Use use in set.Value)
                    Add(results, StorySeverity.Warning, use.Doc, use.Line, $"Flag '{set.Key}' is set but nothing ever checks it. Did you mean another flag's name?");
            }
        }

        private static void CheckQuests(Index index, IStoryWorld world, List<StoryDiagnostic> results)
        {
            foreach (var (doc, quest) in index.Quests.Values)
            {
                if (!index.QuestStarts.Contains(quest.Id) && !world.IsReferencedOutsideStories(StoryRefKind.Quest, quest.Id, doc.File))
                    Add(results, StorySeverity.Warning, doc, quest.Line, $"Nothing starts quest '{quest.Id}'. Add [start quest {quest.Id}] to a choice or section.");

                foreach (ObjectiveEntry objective in quest.Objectives)
                {
                    if (objective.Optional || index.ObjectiveCompletions.Contains(objective.Id)) continue;
                    if (!index.Objectives.TryGetValue(objective.Id, out var owner) || owner.Objective != objective) continue;
                    if (world.IsReferencedOutsideStories(StoryRefKind.Objective, objective.Id, doc.File)) continue;
                    Add(results, StorySeverity.Error, doc, objective.Line,
                        $"Quest '{quest.Id}' can't be finished: nothing completes objective '{objective.Id}'. Add [complete {objective.Id}] somewhere, or mark it (optional).");
                }
            }
        }
    }
}
