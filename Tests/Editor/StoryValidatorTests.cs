using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Retro.QuestSystem.Story.Editor;

namespace Retro.QuestSystem.Story.Tests
{
    public sealed class StoryValidatorTests
    {
        // A complete story with nothing to complain about. Each test breaks one thing.
        private const string Valid =
@"CAST
KIT = Kit, voice Kit
QUEST q = Q
- obj = Do it
NPC KIT
when quest q not started -> offer
when helped_kit -> thanks
otherwise -> hello
=== offer
KIT: Want a job?
> Yes. [start quest q] [set helped_kit] -> END
> No. -> END
=== hello
KIT: Hi.
> Done it. [complete obj] [give brass key] -> END
> [if has brass key] Here's your key. [take brass key] -> END
=== thanks
KIT: Thanks.
-> END
";

        private FakeStoryWorld _world;

        [SetUp]
        public void SetUp()
        {
            _world = new FakeStoryWorld();
            _world.Items.Add("brass_key");
            _world.Voices.Add("Kit");
        }

        private List<StoryDiagnostic> Run(params string[] files)
        {
            var docs = files.Select((text, i) => StoryParser.Parse(text.Replace("\r\n", "\n"), $"f{i}.story")).ToList();
            return StoryValidator.Validate(docs, _world);
        }

        private static int LineOf(string text, string fragment)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) if (lines[i].Contains(fragment)) return i + 1;
            throw new System.ArgumentException(fragment);
        }

        private static void AssertHas(List<StoryDiagnostic> diags, StorySeverity severity, int line, string contains)
        {
            Assert.IsTrue(diags.Any(d => d.Severity == severity && d.Line == line && d.Message.Contains(contains)),
                $"Expected {severity} at line {line} containing '{contains}'. Got:\n{string.Join("\n", diags.Select(d => d.Severity + " " + d))}");
        }

        private static void AssertNone(List<StoryDiagnostic> diags, string contains)
        {
            Assert.IsFalse(diags.Any(d => d.Message.Contains(contains)), string.Join("\n", diags.Select(d => d.Severity + " " + d)));
        }

        [Test]
        public void ValidStory_HasNoDiagnostics()
        {
            List<StoryDiagnostic> diags = Run(Valid);
            Assert.IsEmpty(diags, string.Join("\n", diags.Select(d => d.Severity + " " + d)));
        }

        [Test]
        public void ParseErrors_AreIncluded()
        {
            string text = Valid + "=== extra (scene)\nnonsense line\n";
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "nonsense line"), "no speaker");
        }

        [Test]
        public void UncastSpeaker_ReportsLine()
        {
            string text = Valid.Replace("KIT: Hi.", "NOTE: Hi.");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "NOTE: Hi."), "NOTE isn't in CAST");
        }

        [Test] public void UncastSpeaker_Silent() => AssertNone(Run(Valid), "isn't in CAST");

        [Test]
        public void NpcSpeakerNotCast_Fires()
        {
            string text = Valid.Replace("NPC KIT", "NPC BOB");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "NPC BOB"), "BOB isn't in CAST");
        }

        [Test]
        public void MissingVoice_Fires()
        {
            _world.Voices.Clear();
            AssertHas(Run(Valid), StorySeverity.Warning, 2, "voice");
        }

        [Test] public void MissingVoice_Silent() => AssertNone(Run(Valid), "voice");

        [Test]
        public void UnknownItem_Fires()
        {
            string text = Valid.Replace("[give brass key]", "[give golden key]");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "golden key"), "golden_key");
        }

        [Test]
        public void UnknownQuest_Fires()
        {
            string text = Valid.Replace("when quest q not started", "when quest nope not started");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "quest nope"), "nope");
        }

        [Test]
        public void ExternalQuest_IsKnown()
        {
            _world.ExternalQuests["outside_q"] = new[] { "outside_obj" };
            _world.External.Add((StoryRefKind.Quest, "outside_q")); // e.g. listed in a chapter asset
            string text = Valid.Replace("when helped_kit ->", "when quest outside_q done and objective outside_obj done and helped_kit ->");
            AssertNone(Run(text), "outside_");
        }

        [Test]
        public void UnknownObjective_Fires()
        {
            string text = Valid.Replace("[complete obj]", "[complete obj] [complete ghost]");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "ghost"), "ghost");
        }

        [Test]
        public void MissingTarget_Fires()
        {
            string text = Valid.Replace("> No. -> END", "> No. -> nowhere");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "nowhere"), "nowhere");
        }

        [Test]
        public void NpcRuleMissingTarget_Fires()
        {
            string text = Valid.Replace("otherwise -> hello", "otherwise -> helo");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "-> helo"), "helo");
        }

        [Test]
        public void TargetInOtherFile_IsError()
        {
            string text = Valid.Replace("> No. -> END", "> No. -> elsewhere");
            List<StoryDiagnostic> diags = Run(text, "CAST\nKIT = Kit, voice Kit\n=== elsewhere (scene)\nKIT: hi\n-> END");
            AssertHas(diags, StorySeverity.Error, LineOf(text, "elsewhere"), "same file");
        }

        [Test]
        public void ChoiceWithoutArrow_Fires()
        {
            string text = Valid.Replace("> No. -> END", "> No.");
            AssertHas(Run(text), StorySeverity.Warning, LineOf(text, "> No."), "-> END");
        }

        [Test]
        public void SectionWithoutEnding_Fires()
        {
            string text = Valid.Replace("KIT: Thanks.\n-> END", "KIT: Thanks.");
            AssertHas(Run(text), StorySeverity.Warning, LineOf(text, "=== thanks"), "-> END");
        }

        [Test] public void ChoiceWithoutArrow_Silent() => AssertNone(Run(Valid), "-> END");

        [Test]
        public void SectionWithoutLines_IsError()
        {
            string text = Valid.Replace("KIT: Thanks.\n", "");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "=== thanks"), "no lines");
        }

        [Test]
        public void Duplicates_AreErrors()
        {
            string text = Valid + "=== hello\nKIT: again\n-> END\n";
            List<StoryDiagnostic> diags = Run(text, "QUEST q = Again\n- obj = Same id\n");
            AssertHas(diags, StorySeverity.Error, LineOf(text, "KIT: again") - 1, "hello");
            Assert.IsTrue(diags.Any(d => d.File == "f1.story" && d.Line == 1 && d.Severity == StorySeverity.Error && d.Message.Contains("q")), "duplicate quest");
            Assert.IsTrue(diags.Any(d => d.File == "f1.story" && d.Line == 2 && d.Severity == StorySeverity.Error && d.Message.Contains("obj")), "duplicate objective");
        }

        [Test]
        public void DuplicateOfExternalQuest_IsError()
        {
            _world.ExternalQuests["q"] = new string[0];
            AssertHas(Run(Valid), StorySeverity.Error, 3, "already");
        }

        [Test]
        public void FlagCheckedNeverSet_Fires()
        {
            string text = Valid.Replace("[set helped_kit]", "");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "when helped_kit"), "helped_kit");
        }

        [Test]
        public void FlagSetNeverChecked_Fires()
        {
            string text = Valid.Replace("when helped_kit -> thanks\n", "").Replace("=== thanks\n", "=== thanks (scene)\n");
            AssertHas(Run(text), StorySeverity.Warning, LineOf(text, "[set helped_kit]"), "helped_kit");
        }

        [Test]
        public void CrossFile_FlagSetInOtherFile_IsSilent()
        {
            string text = Valid.Replace("[set helped_kit]", "");
            List<StoryDiagnostic> diags = Run(text, "CAST\nK = K\n=== other (scene)\n[set helped_kit]\nK: hi\n-> END");
            AssertNone(diags, "helped_kit");
        }

        [Test]
        public void ExternalReference_DowngradesToInfo()
        {
            string text = Valid.Replace("[set helped_kit]", "");
            _world.External.Add((StoryRefKind.Flag, "helped_kit"));
            List<StoryDiagnostic> diags = Run(text);
            Assert.IsFalse(diags.Any(d => d.Severity != StorySeverity.Info && d.Message.Contains("helped_kit")));
            AssertHas(diags, StorySeverity.Info, LineOf(text, "when helped_kit"), "outside");
        }

        [Test]
        public void UnreachableSection_Fires()
        {
            string text = Valid + "=== lonely\nKIT: Nobody visits.\n-> END\n";
            AssertHas(Run(text), StorySeverity.Warning, LineOf(text, "=== lonely"), "lonely");
        }

        [Test]
        public void SceneMarkedOrExternal_IsReachable()
        {
            AssertNone(Run(Valid + "=== lonely (scene)\nKIT: Hi.\n-> END\n"), "lonely");
            _world.External.Add((StoryRefKind.Section, "lonely2"));
            AssertNone(Run(Valid + "=== lonely2\nKIT: Hi.\n-> END\n"), "lonely2");
        }

        [Test]
        public void ReachableThroughChoicesAndGoto_Silent()
        {
            string text = Valid.Replace("> No. -> END", "> No. -> a") + "=== a\nKIT: a\n-> b\n=== b\nKIT: b\n-> END\n";
            AssertNone(Run(text), "can't reach");
        }

        [Test]
        public void ConditionOnNeverStartedQuest_Fires()
        {
            _world.ExternalQuests["side"] = new string[0];
            string text = Valid.Replace("> [if has brass key]", "> [if quest side active]");
            AssertHas(Run(text.Replace("[take brass key]", "")), StorySeverity.Warning, LineOf(text, "quest side active"), "never");
        }

        [Test]
        public void ObjectiveNothingCompletes_Fires()
        {
            string text = Valid.Replace("[complete obj]", "");
            AssertHas(Run(text), StorySeverity.Error, LineOf(text, "- obj ="), "obj");
        }

        [Test]
        public void OptionalObjectiveNothingCompletes_Silent()
        {
            string text = Valid.Replace("- obj = Do it", "- obj = Do it\n- extra = Bonus (optional)");
            AssertNone(Run(text), "extra");
        }

        [Test]
        public void ObjectiveCompletedOutside_Silent()
        {
            string text = Valid.Replace("[complete obj]", "");
            _world.External.Add((StoryRefKind.Objective, "obj"));
            Assert.IsFalse(Run(text).Any(d => d.Severity == StorySeverity.Error));
        }

        [Test]
        public void QuestNeverStarted_Fires()
        {
            string text = Valid.Replace("[start quest q]", "");
            AssertHas(Run(text), StorySeverity.Warning, 3, "starts");
        }

        [Test]
        public void NpcWithoutOtherwise_Fires()
        {
            string text = Valid.Replace("otherwise -> hello\n", "when quest q active -> hello\n");
            AssertHas(Run(text), StorySeverity.Warning, LineOf(text, "NPC KIT"), "otherwise");
        }
    }
}
