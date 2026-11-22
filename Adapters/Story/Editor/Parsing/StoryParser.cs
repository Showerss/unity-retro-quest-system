using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Retro.Dialogue;

namespace Retro.QuestSystem.Story.Editor
{
    /// <summary>
    /// Reads a .story file into a <see cref="StoryDocument"/>. Never throws: anything it can't read becomes an
    /// error diagnostic on that line, and the rest of the file is still read.
    /// </summary>
    public static class StoryParser
    {
        private enum Block { None, Cast, Quest, Npc, Section }

        private static readonly Regex SectionHeader = new Regex(@"^={2,}\s*(.*?)\s*=*$", RegexOptions.Compiled);
        private static readonly Regex QuestHeader = new Regex(@"^quest\s+(.+?)(?:\s*=\s*(.*))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex NpcHeader = new Regex(@"^npc\s+(.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex CastHeader = new Regex(@"^cast\s*:?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SceneMarker = new Regex(@"\(\s*scene\s*\)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Prompt = new Regex(@"\(\s*prompt\s*:\s*([^)]*)\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Optional = new Regex(@"\(\s*optional\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Count = new Regex(@"\s+[x×]\s*(\d+)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Brackets = new Regex(@"\[([^\]]*)\]", RegexOptions.Compiled);
        private static readonly Regex OnlyBrackets = new Regex(@"^(\s*\[[^\]]*\])+\s*$", RegexOptions.Compiled);
        private static readonly Regex Spoken = new Regex(@"^([A-Za-z0-9 _'.\-]{1,40}?)\s*(?:\(([^)]*)\))?\s*:\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex About = new Regex(@"^about\s*:\s*(.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex And = new Regex(@"\s+and\s+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static StoryDocument Parse(string text, string file)
        {
            var doc = new StoryDocument { File = file };
            string[] lines = StoryText.Normalize(text);
            var state = new State(doc);

            for (int i = 0; i < lines.Length; i++)
            {
                state.LineNumber = i + 1;
                string line = lines[i];
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                ParseLine(state, line);
            }
            return doc;
        }

        private sealed class State
        {
            public readonly StoryDocument Doc;
            public Block Block;
            public QuestBlock Quest;
            public NpcBlock Npc;
            public Section Section;
            public int LineNumber;

            public State(StoryDocument doc) => Doc = doc;

            public void Error(string message)
                => Doc.Diagnostics.Add(new StoryDiagnostic(StorySeverity.Error, Doc.File, LineNumber, message));
        }

        private static void ParseLine(State s, string line)
        {
            if (TryHeader(s, line)) return;

            switch (s.Block)
            {
                case Block.Cast: ParseCast(s, line); break;
                case Block.Quest: ParseQuestLine(s, line); break;
                case Block.Npc: ParseNpcRule(s, line); break;
                case Block.Section: ParseSectionLine(s, line); break;
                default:
                    s.Error("This line isn't inside a CAST, QUEST, NPC or === section. Add a heading above it.");
                    break;
            }
        }

        private static bool TryHeader(State s, string line)
        {
            Match m;
            if (CastHeader.IsMatch(line))
            {
                s.Block = Block.Cast;
                return true;
            }
            if ((m = SectionHeader.Match(line)).Success)
            {
                string name = m.Groups[1].Value;
                var section = new Section { Line = s.LineNumber, SceneEntry = SceneMarker.IsMatch(name) };
                section.Name = StoryNames.Normalize(SceneMarker.Replace(name, ""));
                if (section.Name.Length == 0) s.Error("This === heading needs a name, e.g. === kit_greeting");
                s.Doc.Sections.Add(section);
                s.Section = section;
                s.Block = Block.Section;
                return true;
            }
            if ((m = QuestHeader.Match(line)).Success)
            {
                string id = StoryNames.Normalize(m.Groups[1].Value);
                string title = m.Groups[2].Success && m.Groups[2].Value.Trim().Length > 0 ? m.Groups[2].Value.Trim() : m.Groups[1].Value.Trim();
                s.Quest = new QuestBlock { Id = id, Title = title, Line = s.LineNumber };
                s.Doc.Quests.Add(s.Quest);
                s.Block = Block.Quest;
                return true;
            }
            if ((m = NpcHeader.Match(line)).Success)
            {
                s.Npc = new NpcBlock { Speaker = StoryNames.Normalize(m.Groups[1].Value), Line = s.LineNumber };
                s.Doc.Npcs.Add(s.Npc);
                s.Block = Block.Npc;
                return true;
            }
            return false;
        }

        private static void ParseCast(State s, string line)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                s.Error("Cast lines look like: KIT = Quartermaster Kit, voice Kit");
                return;
            }

            string key = StoryNames.Normalize(line.Substring(0, eq));
            string rest = line.Substring(eq + 1).Trim();
            string voice = null;
            int comma = rest.LastIndexOf(',');
            if (comma >= 0)
            {
                string tail = rest.Substring(comma + 1).Trim();
                if (tail.StartsWith("voice ", StringComparison.OrdinalIgnoreCase))
                {
                    voice = tail.Substring(6).Trim();
                    rest = rest.Substring(0, comma).Trim();
                }
            }
            s.Doc.Cast.Add(new CastEntry { Key = key, DisplayName = rest.Length > 0 ? rest : key, Voice = voice, Line = s.LineNumber });
        }

        private static void ParseQuestLine(State s, string line)
        {
            Match about = About.Match(line);
            if (about.Success)
            {
                s.Quest.About = s.Quest.About.Length == 0 ? about.Groups[1].Value.Trim() : s.Quest.About + " " + about.Groups[1].Value.Trim();
                return;
            }

            if (!line.StartsWith("> "))
            {
                s.Error("In a QUEST, write 'About: ...' or objectives like: - collect_parts = Collect salvage parts x3");
                return;
            }

            string body = line.Substring(2);
            int eq = body.IndexOf('=');
            if (eq <= 0)
            {
                s.Error("Objectives look like: - collect_parts = Collect salvage parts x3");
                return;
            }

            var objective = new ObjectiveEntry { Id = StoryNames.Normalize(body.Substring(0, eq)), Line = s.LineNumber };
            string description = body.Substring(eq + 1).Trim();
            if (Optional.IsMatch(description))
            {
                objective.Optional = true;
                description = Optional.Replace(description, "").Trim();
            }
            objective.Count = TakeCount(ref description);
            objective.Description = description;
            s.Quest.Objectives.Add(objective);
        }

        private static void ParseNpcRule(State s, string line)
        {
            var rule = new NpcRule { Line = s.LineNumber };
            Match prompt = Prompt.Match(line);
            if (prompt.Success)
            {
                rule.Prompt = prompt.Groups[1].Value.Trim();
                line = Prompt.Replace(line, "").Trim();
            }

            int arrow = line.IndexOf("->", StringComparison.Ordinal);
            string head = arrow >= 0 ? line.Substring(0, arrow).Trim() : line;
            rule.Target = arrow >= 0 ? Target(line.Substring(arrow + 2)) : null;

            if (head.Equals("otherwise", StringComparison.OrdinalIgnoreCase)) rule.IsOtherwise = true;
            else if (head.StartsWith("when ", StringComparison.OrdinalIgnoreCase))
            {
                if (!ParseConditions(s, head.Substring(5), rule.Conditions)) return;
            }
            else
            {
                s.Error("NPC lines look like: when quest salvage_run done -> kit_thanks   (or: otherwise -> kit_hello)");
                return;
            }

            if (rule.Target == null)
            {
                s.Error("This NPC line needs '-> section_name' to say which conversation plays.");
                return;
            }
            s.Npc.Rules.Add(rule);
        }

        private static void ParseSectionLine(State s, string line)
        {
            Section section = s.Section;

            if (line.StartsWith("->"))
            {
                section.Goto = Target(line.Substring(2));
                section.GotoLine = s.LineNumber;
                return;
            }

            if (line.StartsWith("> "))
            {
                ParseChoice(s, line.Substring(2));
                return;
            }

            if (OnlyBrackets.IsMatch(line))
            {
                foreach (Match m in Brackets.Matches(line))
                {
                    ActionRef action = ParseAction(s, m.Groups[1].Value);
                    if (action != null) section.StartActions.Add(action);
                }
                return;
            }

            Match spoken = Spoken.Match(line);
            if (!spoken.Success)
            {
                s.Error("This line has no speaker. Write it as NAME: what they say");
                return;
            }

            if (section.Choices.Count > 0 || section.Goto != null)
            {
                s.Error("Spoken lines must come before the choices and the -> at the end of a section.");
                return;
            }

            string speaker = StoryNames.Normalize(spoken.Groups[1].Value);
            string mood = null;
            if (spoken.Groups[2].Success)
            {
                mood = spoken.Groups[2].Value.Trim().ToLowerInvariant();
                if (!Enum.TryParse(mood, true, out DialogueMood _))
                {
                    s.Error($"'{mood}' isn't a mood. Use one of: {string.Join(", ", Enum.GetNames(typeof(DialogueMood))).ToLowerInvariant()}");
                    return;
                }
            }

            Beat last = section.Beats.Count > 0 ? section.Beats[section.Beats.Count - 1] : null;
            if (last == null || last.Speaker != speaker || last.Mood != mood)
            {
                last = new Beat { Speaker = speaker, Mood = mood };
                section.Beats.Add(last);
            }
            last.Lines.Add((spoken.Groups[3].Value.Trim(), s.LineNumber));
        }

        private static void ParseChoice(State s, string body)
        {
            var choice = new ChoiceRef { Line = s.LineNumber };
            foreach (Match m in Brackets.Matches(body))
            {
                string inside = m.Groups[1].Value.Trim();
                if (inside.StartsWith("if ", StringComparison.OrdinalIgnoreCase))
                {
                    if (!ParseConditions(s, inside.Substring(3), choice.Conditions)) return;
                }
                else
                {
                    ActionRef action = ParseAction(s, inside);
                    if (action == null) return;
                    choice.Actions.Add(action);
                }
            }

            string rest = Spaces(Brackets.Replace(body, " "));
            int arrow = rest.IndexOf("->", StringComparison.Ordinal);
            choice.Label = (arrow >= 0 ? rest.Substring(0, arrow) : rest).Trim();
            choice.Target = arrow >= 0 ? Target(rest.Substring(arrow + 2)) : null;

            if (choice.Label.Length == 0)
            {
                s.Error("This choice has no text for the player to pick.");
                return;
            }
            s.Section.Choices.Add(choice);
        }

        private static bool ParseConditions(State s, string text, List<Cond> into)
        {
            foreach (string part in And.Split(text.Trim()))
            {
                Cond cond = ParseCondition(s, part.Trim());
                if (cond == null) return false;
                into.Add(cond);
            }
            return true;
        }

        private static Cond ParseCondition(State s, string text)
        {
            string lower = text.ToLowerInvariant();
            var cond = new Cond { Line = s.LineNumber };

            if (lower.StartsWith("quest "))
            {
                string rest = lower.Substring(6).Trim();
                (string suffix, QuestStatus status)[] states =
                {
                    (" not started", QuestStatus.NotStarted), (" active", QuestStatus.Active), (" started", QuestStatus.Active),
                    (" in progress", QuestStatus.Active), (" done", QuestStatus.Done), (" finished", QuestStatus.Done),
                    (" complete", QuestStatus.Done), (" completed", QuestStatus.Done),
                };
                foreach (var (suffix, status) in states)
                {
                    if (!rest.EndsWith(suffix)) continue;
                    cond.Kind = CondKind.Quest;
                    cond.QuestState = status;
                    cond.Subject = StoryNames.Normalize(rest.Substring(0, rest.Length - suffix.Length));
                    return cond;
                }
                s.Error($"'{text}': say whether the quest is 'not started', 'active' or 'done'.");
                return null;
            }

            if (lower.StartsWith("objective "))
            {
                string rest = lower.Substring(10).Trim();
                foreach (string suffix in new[] { " not done", " not complete", " not completed" })
                {
                    if (!rest.EndsWith(suffix)) continue;
                    return new Cond { Kind = CondKind.Objective, Negated = true, Line = s.LineNumber, Subject = StoryNames.Normalize(rest.Substring(0, rest.Length - suffix.Length)) };
                }
                foreach (string suffix in new[] { " done", " complete", " completed" })
                {
                    if (!rest.EndsWith(suffix)) continue;
                    return new Cond { Kind = CondKind.Objective, Line = s.LineNumber, Subject = StoryNames.Normalize(rest.Substring(0, rest.Length - suffix.Length)) };
                }
                s.Error($"'{text}': say whether the objective is 'done' or 'not done'.");
                return null;
            }

            if (lower.StartsWith("has "))
            {
                string item = text.Substring(4).Trim();
                cond.Kind = CondKind.HasItem;
                cond.Count = TakeCount(ref item);
                cond.Subject = StoryNames.Normalize(item);
                return cond.Subject.Length > 0 ? cond : Fail(s, "'has' needs an item, e.g. has brass key x2");
            }

            if (lower.StartsWith("not "))
            {
                cond.Negated = true;
                lower = lower.Substring(4);
            }
            cond.Kind = CondKind.Flag;
            cond.Subject = StoryNames.Normalize(lower);
            return cond.Subject.Length > 0 ? cond : Fail(s, "This condition is empty.");
        }

        private static Cond Fail(State s, string message)
        {
            s.Error(message);
            return null;
        }

        private static ActionRef ParseAction(State s, string text)
        {
            string trimmed = text.Trim();
            string lower = trimmed.ToLowerInvariant();
            (string prefix, ActionKind kind, bool counted)[] forms =
            {
                ("start quest ", ActionKind.StartQuest, false), ("set ", ActionKind.SetFlag, false), ("clear ", ActionKind.ClearFlag, false),
                ("complete ", ActionKind.Complete, false), ("progress ", ActionKind.Progress, true),
                ("give ", ActionKind.Give, true), ("take ", ActionKind.Take, true),
            };
            foreach (var (prefix, kind, counted) in forms)
            {
                if (!lower.StartsWith(prefix)) continue;
                string subject = trimmed.Substring(prefix.Length).Trim();
                var action = new ActionRef { Kind = kind, Line = s.LineNumber };
                if (counted) action.Count = TakeCount(ref subject);
                action.Subject = StoryNames.Normalize(subject);
                if (action.Subject.Length == 0)
                {
                    s.Error($"[{trimmed}] needs a name after '{prefix.Trim()}'.");
                    return null;
                }
                return action;
            }
            s.Error($"[{trimmed}] isn't an action I know. Use set, clear, start quest, complete, progress, give or take.");
            return null;
        }

        private static int TakeCount(ref string text)
        {
            Match m = Count.Match(text);
            if (!m.Success) return 1;
            text = text.Substring(0, m.Index).Trim();
            return Math.Max(1, int.Parse(m.Groups[1].Value));
        }

        private static string Target(string text)
        {
            string name = StoryNames.Normalize(text);
            return name == "end" ? Section.End : name;
        }

        private static string Spaces(string text) => Regex.Replace(text, @"\s{2,}", " ").Trim();
    }
}
