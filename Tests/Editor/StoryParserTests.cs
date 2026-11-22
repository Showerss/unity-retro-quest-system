using System.Linq;
using System.Text;
using NUnit.Framework;
using Retro.QuestSystem.Story.Editor;

namespace Retro.QuestSystem.Story.Tests
{
    public sealed class StoryParserTests
    {
        private const string Clean =
@"# Notes are ignored.
CAST
KIT = Quartermaster Kit, voice Kit
YOU = You

QUEST salvage_run = Salvage Run
About: Kit needs three parts.
- collect_parts = Collect salvage parts x3
- ask_rumor = Ask about the rumor (optional)

NPC KIT
when quest salvage_run not started -> kit_offer
when has salvage part x3 -> kit_turn_in (prompt: Hand over parts)
otherwise -> kit_reminder

=== kit_offer
KIT: Got a minute? ""Hands"" needed.
KIT (embarrassed): Three parts.
> Sure. [start quest salvage_run] -> kit_accepted
> Not now. -> END
> [if heard_rumor] Is this about the rumor? -> kit_rumor
";

        private static StoryDocument Parse(string text) => StoryParser.Parse(text, "test.story");

        private static string[] Errors(StoryDocument doc)
            => doc.Diagnostics.Where(d => d.Severity == StorySeverity.Error).Select(d => d.ToString()).ToArray();

        /// <summary>Everything the parser understood, as one comparable string.</summary>
        private static string Describe(StoryDocument doc)
        {
            var sb = new StringBuilder();
            foreach (CastEntry c in doc.Cast) sb.AppendLine($"cast {c.Key}={c.DisplayName}/{c.Voice}@{c.Line}");
            foreach (QuestBlock q in doc.Quests)
            {
                sb.AppendLine($"quest {q.Id}={q.Title} about={q.About}@{q.Line}");
                foreach (ObjectiveEntry o in q.Objectives) sb.AppendLine($" obj {o.Id}={o.Description} x{o.Count} opt={o.Optional}@{o.Line}");
            }
            foreach (NpcBlock n in doc.Npcs)
            {
                sb.AppendLine($"npc {n.Speaker}@{n.Line}");
                foreach (NpcRule r in n.Rules) sb.AppendLine($" rule {Conds(r.Conditions)} other={r.IsOtherwise} -> {r.Target} prompt={r.Prompt}@{r.Line}");
            }
            foreach (Section s in doc.Sections)
            {
                sb.AppendLine($"section {s.Name} scene={s.SceneEntry} goto={s.Goto}@{s.Line}");
                foreach (ActionRef a in s.StartActions) sb.AppendLine($" start {a.Kind}:{a.Subject}x{a.Count}@{a.Line}");
                foreach (Beat b in s.Beats) sb.AppendLine($" beat {b.Speaker}({b.Mood}) {string.Join("|", b.Lines.Select(l => l.Text + "@" + l.Line))}");
                foreach (ChoiceRef c in s.Choices)
                    sb.AppendLine($" choice {c.Label} if={Conds(c.Conditions)} do={string.Join(",", c.Actions.Select(a => $"{a.Kind}:{a.Subject}x{a.Count}"))} -> {c.Target}@{c.Line}");
            }
            foreach (StoryDiagnostic d in doc.Diagnostics) sb.AppendLine(d.ToString());
            return sb.ToString();
        }

        private static string Conds(System.Collections.Generic.IEnumerable<Cond> conds)
            => string.Join("&", conds.Select(c => $"{c.Kind}:{c.Subject}:{(c.Negated ? "not" : "")}:{c.QuestState}:x{c.Count}"));

        [Test]
        public void Normalize_CurlyQuotesArrowsBulletsNbsp()
        {
            string[] lines = StoryText.Normalize("﻿KIT: “Hi” it’s me → x\r\n● Go —> a\r\n* Two => b\r\n\t- Three –> c\r\n-> END");
            Assert.AreEqual("KIT: \"Hi\" it's me -> x", lines[0]);
            Assert.AreEqual("> Go -> a", lines[1]);
            Assert.AreEqual("> Two -> b", lines[2]);
            Assert.AreEqual("> Three -> c", lines[3]);
            Assert.AreEqual("-> END", lines[4]);
        }

        [Test]
        public void GoogleDocsExport_ParsesLikeCleanText()
        {
            string clean = Clean.Replace("\r\n", "\n");
            string mangled = "﻿" + clean
                .Replace("\n", "\r\n")
                .Replace("->", "→")
                .Replace("> ", "● ")
                .Replace("\"Hands\"", "“Hands”")
                .Replace("Got a minute?", "Got a minute?")
                .Replace("when ", "When ")
                .Replace("otherwise", "Otherwise");

            Assert.AreEqual(Describe(Parse(clean)), Describe(Parse(mangled)));
            Assert.IsEmpty(Errors(Parse(mangled)));
        }

        [Test]
        public void Cast_ParsesNameAndVoice()
        {
            StoryDocument doc = Parse(Clean);
            Assert.AreEqual(2, doc.Cast.Count);
            Assert.AreEqual("kit", doc.Cast[0].Key);
            Assert.AreEqual("Quartermaster Kit", doc.Cast[0].DisplayName);
            Assert.AreEqual("Kit", doc.Cast[0].Voice);
            Assert.AreEqual(3, doc.Cast[0].Line);
            Assert.IsNull(doc.Cast[1].Voice);
        }

        [Test]
        public void Quest_ParsesObjectivesCountsOptional()
        {
            QuestBlock quest = Parse(Clean).Quests.Single();
            Assert.AreEqual("salvage_run", quest.Id);
            Assert.AreEqual("Salvage Run", quest.Title);
            Assert.AreEqual("Kit needs three parts.", quest.About);
            Assert.AreEqual("collect_parts", quest.Objectives[0].Id);
            Assert.AreEqual("Collect salvage parts", quest.Objectives[0].Description);
            Assert.AreEqual(3, quest.Objectives[0].Count);
            Assert.IsFalse(quest.Objectives[0].Optional);
            Assert.AreEqual("Ask about the rumor", quest.Objectives[1].Description);
            Assert.IsTrue(quest.Objectives[1].Optional);
            Assert.AreEqual(1, quest.Objectives[1].Count);
        }

        [Test]
        public void Npc_ParsesRulesPromptOtherwise()
        {
            NpcBlock npc = Parse(Clean).Npcs.Single();
            Assert.AreEqual("kit", npc.Speaker);
            Assert.AreEqual(3, npc.Rules.Count);
            Assert.AreEqual(CondKind.Quest, npc.Rules[0].Conditions[0].Kind);
            Assert.AreEqual(QuestStatus.NotStarted, npc.Rules[0].Conditions[0].QuestState);
            Assert.AreEqual("kit_offer", npc.Rules[0].Target);
            Assert.AreEqual("Hand over parts", npc.Rules[1].Prompt);
            Assert.AreEqual("kit_turn_in", npc.Rules[1].Target);
            Assert.IsTrue(npc.Rules[2].IsOtherwise);
            Assert.IsEmpty(npc.Rules[2].Conditions);
            Assert.AreEqual(14, npc.Rules[2].Line);
        }

        [Test]
        public void Section_GroupsBeatsBySpeakerAndMood()
        {
            Section section = Parse("CAST\nA = A\nB = B\n=== s\nA: one\nA: two\nA (angry): three\nB: four\nA: five\n-> END").Sections.Single();
            Assert.AreEqual(4, section.Beats.Count);
            Assert.AreEqual(2, section.Beats[0].Lines.Count);
            Assert.AreEqual("angry", section.Beats[1].Mood);
            Assert.AreEqual("b", section.Beats[2].Speaker);
            Assert.AreEqual(9, section.Beats[3].Lines[0].Line);
            Assert.AreEqual("END", section.Goto);
        }

        [Test]
        public void SpeakerSplitsOnFirstColon()
        {
            Beat beat = Parse("=== s\nKIT: Time: 3pm").Sections[0].Beats[0];
            Assert.AreEqual("kit", beat.Speaker);
            Assert.AreEqual("Time: 3pm", beat.Lines[0].Text);
        }

        [Test]
        public void Choice_ParsesConditionLabelActionsTarget()
        {
            ChoiceRef choice = Parse("=== s\nK: hi\n> [if heard_rumor and not angry] Tell me. [set told] [give brass key x2] -> next").Sections[0].Choices.Single();
            Assert.AreEqual("Tell me.", choice.Label);
            Assert.AreEqual(2, choice.Conditions.Count);
            Assert.AreEqual("heard_rumor", choice.Conditions[0].Subject);
            Assert.IsTrue(choice.Conditions[1].Negated);
            Assert.AreEqual(ActionKind.SetFlag, choice.Actions[0].Kind);
            Assert.AreEqual(ActionKind.Give, choice.Actions[1].Kind);
            Assert.AreEqual("brass_key", choice.Actions[1].Subject);
            Assert.AreEqual(2, choice.Actions[1].Count);
            Assert.AreEqual("next", choice.Target);
            Assert.AreEqual(3, choice.Line);
        }

        [Test]
        public void Choice_WithoutArrow_TargetNull()
        {
            Assert.IsNull(Parse("=== s\nK: hi\n> Bye.").Sections[0].Choices[0].Target);
        }

        [Test]
        public void StartActions_OnOwnLine()
        {
            Section section = Parse("=== s\n[take salvage part x3] [complete return_parts]\nK: thanks").Sections[0];
            Assert.AreEqual(2, section.StartActions.Count);
            Assert.AreEqual(ActionKind.Take, section.StartActions[0].Kind);
            Assert.AreEqual(3, section.StartActions[0].Count);
            Assert.AreEqual(ActionKind.Complete, section.StartActions[1].Kind);
            Assert.AreEqual("return_parts", section.StartActions[1].Subject);
        }

        [Test]
        public void SceneMarker_SetsSceneEntry()
        {
            Section section = Parse("=== Lobby Intro (scene)\nK: hi").Sections[0];
            Assert.AreEqual("lobby_intro", section.Name);
            Assert.IsTrue(section.SceneEntry);
        }

        [Test]
        public void Conditions_AllForms()
        {
            NpcBlock npc = Parse(
                "NPC K\nwhen met_kit -> a\nwhen not met_kit -> a\nwhen quest q not started -> a\nwhen quest q active -> a\nwhen quest q done -> a\n" +
                "when objective o done -> a\nwhen objective o not done -> a\nwhen has brass key x2 and met_kit -> a").Npcs[0];
            Assert.AreEqual((CondKind.Flag, "met_kit", false), (npc.Rules[0].Conditions[0].Kind, npc.Rules[0].Conditions[0].Subject, npc.Rules[0].Conditions[0].Negated));
            Assert.IsTrue(npc.Rules[1].Conditions[0].Negated);
            Assert.AreEqual(QuestStatus.NotStarted, npc.Rules[2].Conditions[0].QuestState);
            Assert.AreEqual(QuestStatus.Active, npc.Rules[3].Conditions[0].QuestState);
            Assert.AreEqual(QuestStatus.Done, npc.Rules[4].Conditions[0].QuestState);
            Assert.AreEqual((CondKind.Objective, "o", false), (npc.Rules[5].Conditions[0].Kind, npc.Rules[5].Conditions[0].Subject, npc.Rules[5].Conditions[0].Negated));
            Assert.IsTrue(npc.Rules[6].Conditions[0].Negated);
            Assert.AreEqual((CondKind.HasItem, "brass_key", 2), (npc.Rules[7].Conditions[0].Kind, npc.Rules[7].Conditions[0].Subject, npc.Rules[7].Conditions[0].Count));
            Assert.AreEqual(CondKind.Flag, npc.Rules[7].Conditions[1].Kind);
        }

        [Test]
        public void Actions_AllForms()
        {
            Section s = Parse("=== s\n[set a] [clear b] [start quest q] [complete o] [progress o x2] [give key] [take key x3]\nK: hi").Sections[0];
            CollectionAssert.AreEqual(
                new[] { ActionKind.SetFlag, ActionKind.ClearFlag, ActionKind.StartQuest, ActionKind.Complete, ActionKind.Progress, ActionKind.Give, ActionKind.Take },
                s.StartActions.Select(a => a.Kind).ToArray());
            CollectionAssert.AreEqual(new[] { "a", "b", "q", "o", "o", "key", "key" }, s.StartActions.Select(a => a.Subject).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 2, 1, 3 }, s.StartActions.Select(a => a.Count).ToArray());
        }

        [Test]
        public void UnknownHeaderOrMalformed_ReportsErrorWithLine()
        {
            StoryDocument doc = Parse("CAST\nKIT = Kit\nstray text before anything\n=== s\nno colon here\nK (furious): hi\n> [dance wildly] Go -> a\nNPC K\nsometimes -> a");
            int[] lines = doc.Diagnostics.Where(d => d.Severity == StorySeverity.Error).Select(d => d.Line).ToArray();
            CollectionAssert.AreEquivalent(new[] { 3, 5, 6, 7, 9 }, lines);
            Assert.IsTrue(doc.Diagnostics.All(d => d.File == "test.story"));
        }

        [Test]
        public void LineAfterChoices_IsError()
        {
            StoryDocument doc = Parse("=== s\nK: hi\n> Go -> END\nK: wait");
            Assert.AreEqual(4, doc.Diagnostics.Single(d => d.Severity == StorySeverity.Error).Line);
        }

        [Test]
        public void Names_NormalizeSpacesAndCase()
        {
            Assert.AreEqual("kit_offer", StoryNames.Normalize("Kit Offer"));
            Assert.AreEqual("kit_offer", StoryNames.Normalize("  kit-offer! "));
            Assert.AreEqual("kit_offer", StoryNames.Normalize("KIT_OFFER"));
        }
    }
}
