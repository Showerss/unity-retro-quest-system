# Story Scripts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Writers author `.story` text files that Unity imports into dialogue/quest assets, with NPC openings chosen by the script and a validator that reports story bugs by file and line.

**Architecture:** A pure-C# parser turns text into a `StoryDocument` model; a validator checks documents against an `IStoryWorld` (items, voices, flags, quests, external references); a `ScriptedImporter` builds sub-assets with name-based identifiers. Runtime additions are two optional `DialogueDefinition` fields, one static event on `QuestManager`, and a new gated adapter assembly `Adapters/Story` with conditions, effects, `StoryCharacter` and `StoryNpc`.

**Tech Stack:** Unity 6000.6.7f1, C#, UnityEditor.AssetImporters.ScriptedImporter, NUnit (com.unity.test-framework 1.8.0).

**Spec:** `Documentation~/superpowers/specs/2026-11-21-story-scripts-design.md`

## Global Constraints

- Repos: `unity-retro-dialogue` and `unity-retro-quest-system`, branch `feat/story-scripts` in each. Commit per task. Never push.
- Do not edit anything outside these two packages (not the game project, not `Packages/manifest.json`, not `unity-retro-inventory` / `unity-first-person-controller`).
- Runtime changes are additive: existing assets and call sites behave exactly as before.
- File extension `.story`. Menu item `Retro/Story/Validate All Stories`.
- Arrows accepted: `->`, `→`, `–>`, `—>`, `=>`. Choice markers: `>`, `*`, `-`, `•`, `●`. `-> END` ends.
- Flags are yes/no only. Section targets must be in the same file.
- Quest memory lives in `GameFlags` under key `quest:<questId>`: 1 = started, 2 = done.
- Tests run in the scratch harness: `…/scratchpad/StoryTestHarness/run-tests.sh` (EditMode, both packages testable). Passing = `results.xml` has `result="Passed"` and zero failures.

## Review Focus

1. Google Docs output (UTF-8 BOM, CRLF, curly quotes, NBSP, `●` bullets, `→`, auto-capitalised first letters) must parse exactly like clean text → `StoryParserTests.GoogleDocsExport_ParsesLikeCleanText` (Task 3).
2. Inserting or reordering sections must not change identifiers of untouched sections (scenes keep their references) → `StoryImporterTests.InsertingSectionAbove_KeepsExistingLocalIds` (Task 5).
3. `KIT: Time: 3pm` splits on the first colon only; `NOTE: …` where NOTE isn't cast reports "NOTE isn't in CAST" at that line → `StoryParserTests.SpeakerSplitsOnFirstColon`, `StoryValidatorTests.UncastSpeaker_ReportsLine` (Tasks 3, 4).
4. A section with no spoken lines would never open (`DialogueBoxUI.Open` ignores `LineCount == 0`) → error "section has no lines" → `StoryValidatorTests.SectionWithoutLines_IsError` (Task 4).
5. Duplicate section names, quest ids or objective ids (across all files for quests/objectives) → error on each duplicate → `StoryValidatorTests.Duplicates_AreErrors` (Task 4).

---

### Task 1: Dialogue runtime — Continue To and On Start effects

Repo: `unity-retro-dialogue`.

**Files:**
- Modify: `Runtime/DialogueDefinition.cs` (add fields/properties)
- Create: `Runtime/DialogueFlow.cs`
- Modify: `Runtime/DialogueBoxUI.cs` (`Open`, `SelectChoice`, `HandleLineFinished`, the advance handler)
- Create: `Tests/Editor/Retro.Dialogue.Tests.asmdef`, `Tests/Editor/DialogueFlowTests.cs`
- Modify: `package.json` (0.4.0 → 0.5.0), `CHANGELOG.md`

**Interfaces:**
- Produces (serialized field names are a contract — the importer writes them via `SerializedObject`): `DialogueDefinition._continueTo` (`DialogueDefinition`), `DialogueDefinition._onStart` (`DialogueEffect[]`), existing `_speakerName,_voice,_mood,_lines,_choices`; `DialogueChoice._label,_next,_conditions,_effects`.
- Produces: `public DialogueDefinition ContinueTo { get; }`, `public int OnStartEffectCount`, `public DialogueEffect GetOnStartEffect(int)`.
- Produces: `public static class DialogueFlow { public static void Enter(DialogueDefinition d); public static DialogueDefinition FollowAfterLastLine(DialogueDefinition d, DialogueChoiceMenu menu); }` — `Enter` applies non-null On Start effects in order; `FollowAfterLastLine` returns `d.ContinueTo` when `menu == null || menu.Count == 0`, else null.

- [ ] **Step 1: Write failing tests** in `DialogueFlowTests` (create definitions with `ScriptableObject.CreateInstance` and set fields via `SerializedObject`; a `CountingEffect : DialogueEffect` test helper counts `Apply`):
  - `Enter_AppliesOnStartEffectsOnce` → count == 1 per effect, null entries skipped.
  - `FollowAfterLastLine_NoChoices_ReturnsContinueTo`
  - `FollowAfterLastLine_WithAvailableChoice_ReturnsNull`
  - `FollowAfterLastLine_OnlyUnavailableChoices_ReturnsContinueTo` (condition returns false)
  - `DefaultAsset_HasNoContinueAndNoEffects` (back-compat).
  asmdef: name `Retro.Dialogue.Tests`, references `Retro.Dialogue`, Editor only, `optionalUnityReferences: ["TestAssemblies"]` (copy the pause-menu pattern).
- [ ] **Step 2: Run harness; expect compile failure** (`DialogueFlow` missing).
- [ ] **Step 3: Implement** fields (tooltips: "Opened after the last line when no choice is available. Empty closes the box." / "Applied when this dialogue is shown."), properties, `DialogueFlow`.
- [ ] **Step 4: Wire `DialogueBoxUI`:** call `DialogueFlow.Enter` in `Open` after `_dialogue` is set and in `SelectChoice` after switching to `selection.Next`. In `HandleLineFinished`, when the last line has no available choices and `FollowAfterLastLine` is non-null, show the `_moreLabel` prompt; in the advance handler, on that state switch to the follow-up the same way `SelectChoice` does (reset `_lineIndex`, `SetDialoguePresentation`, `Enter`, `ShowLine`) instead of closing. Read the advance handler first; keep the frame guards.
- [ ] **Step 5: Run harness; all pass.**
- [ ] **Step 6: Commit** `feat(dialogue): continue-to links and on-start effects`.

### Task 2: Story runtime adapter (conditions, effects, character, NPC)

Repo: `unity-retro-quest-system`.

**Files:**
- Modify: `Runtime/Core/QuestManager.cs` — add `public static event Action<QuestDefinition> AnyQuestCompleted;` raised next to `OnQuestCompleted` in `HandleQuestCompletionRoutine`; cleared in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset.
- Create `Adapters/Story/Retro.QuestSystem.Adapters.Story.asmdef`: references `Retro.QuestSystem`, `Retro.Dialogue`, `Retro.Dialogue.Adapters.QuestSystem`, `Retro.Inventory`, `FirstPersonController`; versionDefines `com.retro.dialogue→RETRO_STORY_DIALOGUE`, `com.retro.inventory→RETRO_STORY_INVENTORY`, `com.firstperson.controller→RETRO_STORY_FPC`; all three in `defineConstraints`.
- Create in `Adapters/Story/` (namespace `Retro.QuestSystem.Story`): `StoryQuestLog.cs`, `PlayerInventories.cs`, `Conditions/QuestStateCondition.cs`, `Conditions/ObjectiveCondition.cs`, `Conditions/HasItemCondition.cs`, `Effects/StartQuestEffect.cs`, `Effects/CompleteObjectiveEffect.cs`, `Effects/ProgressObjectiveEffect.cs`, `Effects/GiveItemEffect.cs`, `Effects/TakeItemEffect.cs`, `StoryCharacter.cs`, `StoryNpc.cs`.
- Test: `Tests/Editor/Retro.QuestSystem.Story.Tests.asmdef`, `Tests/Editor/StoryRuntimeTests.cs`.

**Interfaces:**
- Produces: `public enum QuestStatus { NotStarted, Active, Done }`; `public static class StoryQuestLog { public const string KeyPrefix = "quest:"; QuestStatus Get(string questId); void MarkStarted(string questId); void MarkDone(string questId); }`. `Get` = Done if flag == 2, or if `QuestManager.Instance?.ActiveQuest` has that `questId` and `IsQuestComplete()`; Active if that quest is the active one; else NotStarted (a flag of 1 without an active quest counts as Active — the quest was started and not finished). Subscribes to `QuestManager.AnyQuestCompleted` at `RuntimeInitializeLoadType.SubsystemRegistration` → `MarkDone`.
- Produces: `PlayerInventories.Find() -> IReadOnlyList<InventorySystem>` (Player-tagged object's children), `Count(string itemId) -> int`.
- Produces serialized contracts: `QuestStateCondition{_questId:string,_status:QuestStatus}`; `ObjectiveCondition{_questId,_objectiveId:string,_mustBeDone:bool}` (done = quest Done, or the active quest's objective `IsFulfilled`); `HasItemCondition{_itemId:string,_count:int}`; `StartQuestEffect{_quest:QuestDefinition}` (Instantiate + `ResetAllObjectives` + `StartQuest`; on success `MarkStarted`); `CompleteObjectiveEffect{_objectiveId}`; `ProgressObjectiveEffect{_objectiveId,_amount:int}`; `GiveItemEffect{_item:ItemDefinition,_count}` (first inventory where `Accepts && CanAddItem`, warn if none); `TakeItemEffect{_itemId,_count}` (remove across inventories until satisfied).
- Produces: `[Serializable] public sealed class StoryOpening { DialogueCondition[] _conditions; DialogueDefinition _dialogue; string _prompt; }` with getters; `StoryCharacter : ScriptableObject { string _displayName; StoryOpening[] _openings; public string DisplayName; public StoryOpening Pick(); }` — first opening whose conditions all pass (non-null `IsMet()`), else null.
- Produces: `StoryNpc : MonoBehaviour, IInteractable { StoryCharacter _character; DialogueBoxUI _dialogueBox; }` — prompts cached per opening (`_prompt` or `Talk to {DisplayName}`), `InteractionPrompt.None` when box open or no pick; `Interact` opens the picked dialogue with the interactor's `IDialogueHost` (copy `Talkable`'s guards). Auto-find the dialogue box in `Start` if empty.

- [ ] **Step 1: Write failing tests** (`GameFlags.Restore(null)` in SetUp):
  - `StoryQuestLog_DoneFlagReadsDone`, `StoryQuestLog_StartedFlagWithoutManagerReadsActive`, `StoryQuestLog_UnknownReadsNotStarted`
  - `QuestStateCondition_MatchesStatus` (each of the three)
  - `ObjectiveCondition_QuestDone_CountsAsDone`
  - `StoryCharacter_Pick_FirstMatchingOpeningWins`, `StoryCharacter_Pick_FallsBackToUnconditioned`, `StoryCharacter_Pick_NoneMatch_ReturnsNull`
  - `AnyQuestCompleted_MarksDone` (invoke the event via reflection-free test hook: an `internal static void RaiseAnyQuestCompleted(QuestDefinition)` on QuestManager plus `[assembly: InternalsVisibleTo("Retro.QuestSystem.Story.Tests")]`).
  Item/quest-manager effects need a scene Player and running `Awake`; cover them with `PlayerInventories.Count` on a temp tagged GameObject with an `InventorySystem` if it initialises in EditMode — otherwise note it as play-tested only in the summary.
- [ ] **Step 2: Run harness; expect compile failure.**
- [ ] **Step 3: Implement** the files above.
- [ ] **Step 4: Run harness; all pass.**
- [ ] **Step 5: Commit** `feat(story): runtime conditions, effects and script-driven NPCs`.

### Task 3: Parser

**Files:** Create in `Adapters/Story/Editor/` (asmdef `Retro.QuestSystem.Adapters.Story.Editor`, Editor-only, references the Story runtime asm plus its references, same defineConstraints): `Parsing/StoryText.cs`, `Parsing/StoryNames.cs`, `Parsing/StoryModel.cs`, `Parsing/StoryParser.cs`, `StoryDiagnostic.cs`. Test: `Tests/Editor/StoryParserTests.cs` (test asmdef also references the Editor asm).

**Interfaces (produces):**
- `public enum StorySeverity { Error, Warning, Info }`; `public readonly struct StoryDiagnostic { StorySeverity Severity; string File; int Line; string Message; override string ToString() => $"{File}:{Line}: {Message}"; }`
- `StoryText.Normalize(string raw) -> string[]` lines: strip BOM, CRLF/CR→LF, curly quotes→straight, NBSP/tabs→space, all arrows→`->`, choice bullets at line start→`>`, trim.
- `StoryNames.Normalize(string) -> string`: lowercase, runs of non-alphanumerics → `_`, trimmed of `_`.
- Model classes (plain C#, all with `int Line`): `StoryDocument { string File; List<CastEntry> Cast; List<QuestBlock> Quests; List<NpcBlock> Npcs; List<Section> Sections; List<StoryDiagnostic> Diagnostics; }`; `CastEntry { Key; DisplayName; Voice /*nullable*/ }`; `QuestBlock { Id; Title; About; List<ObjectiveEntry> Objectives }`; `ObjectiveEntry { Id; Description; int Count=1; bool Optional }`; `NpcBlock { Speaker; List<NpcRule> Rules }`; `NpcRule { List<Cond> Conditions; string Target; string Prompt; bool IsOtherwise }`; `Section { Name; bool SceneEntry; List<ActionRef> StartActions; List<Beat> Beats; List<ChoiceRef> Choices; string Goto /*null = none written, "END" = end*/; int GotoLine }`; `Beat { Speaker; string Mood /*nullable*/; List<(string Text,int Line)> Lines }` (consecutive lines with the same speaker+mood form one beat); `ChoiceRef { Label; List<Cond> Conditions; List<ActionRef> Actions; string Target /*null when missing*/ }`; `enum CondKind { Flag, Quest, Objective, HasItem }`; `Cond { Kind; Subject; bool Negated; QuestStatus QuestState; int Count=1 }`; `enum ActionKind { SetFlag, ClearFlag, StartQuest, Complete, Progress, Give, Take }`; `ActionRef { Kind; Subject; int Count=1 }`.
- `StoryParser.Parse(string text, string file) -> StoryDocument` — never throws; syntax problems become Error diagnostics with the line number. Speaker split on first `:`; `KEY (mood)` mood must be a `DialogueMood` name (case-insensitive) else error. `xN` counts. Quest objectives `- id = description [xN] [(optional)]` and `About:` lines belong to the open QUEST block. `(prompt: …)` on NPC rules. `(scene)` after a section name sets `SceneEntry`.

- [ ] **Step 1: Write failing tests:**
  - `Normalize_CurlyQuotesArrowsBulletsNbsp`
  - `GoogleDocsExport_ParsesLikeCleanText` — same story with BOM/CRLF/`→`/`●`/curly quotes/NBSP yields a model equal (by a small `Describe(doc)` string helper in the test) to the clean version.
  - `Cast_ParsesNameAndVoice`, `Quest_ParsesObjectivesCountsOptional`, `Npc_ParsesRulesPromptOtherwise`
  - `Section_GroupsBeatsBySpeakerAndMood`, `SpeakerSplitsOnFirstColon`, `Choice_ParsesConditionLabelActionsTarget`, `Choice_WithoutArrow_TargetNull`, `StartActions_OnOwnLine`, `SceneMarker_SetsSceneEntry`
  - `Conditions_AllForms` (flag, not flag, quest X not started/active/done, objective Y done/not done, has item xN, joined by `and`)
  - `Actions_AllForms`
  - `UnknownHeaderOrMalformed_ReportsErrorWithLine` (assert `Line` == the offending line, 1-based)
  - `Names_NormalizeSpacesAndCase` (`Kit Offer` → `kit_offer`).
- [ ] **Step 2: Run harness; expect failures.**
- [ ] **Step 3: Implement** — line-by-line state machine (current block); bracket groups `[...]` extracted before label/target parsing.
- [ ] **Step 4: Run harness; all pass.**
- [ ] **Step 5: Commit** `feat(story): .story parser`.

### Task 4: Validator

**Files:** Create `Adapters/Story/Editor/Validation/IStoryWorld.cs`, `Validation/StoryValidator.cs`. Test: `Tests/Editor/StoryValidatorTests.cs`, `Tests/Editor/FakeStoryWorld.cs`.

**Interfaces:**
- Consumes: Task 3 model and `StoryDiagnostic`.
- Produces: `public interface IStoryWorld { bool ItemExists(string idOrName); bool VoiceExists(string name); bool QuestExistsOutsideStories(string questId); IEnumerable<string> ObjectiveIdsOfExternalQuest(string questId); bool IsReferencedOutsideStories(string token); }`
- Produces: `StoryValidator.Validate(IReadOnlyList<StoryDocument> docs, IStoryWorld world) -> List<StoryDiagnostic>` (includes each doc's parse diagnostics).

Rules (severity and wording base; every diagnostic carries the line of the offending reference):
| Rule | Severity |
|---|---|
| speaker not in CAST: `"{KEY} isn't in CAST"` | Error |
| CAST voice missing | Warning |
| unknown item / quest / objective | Error |
| `->` target or NPC rule target names no section in this file | Error |
| choice with no target; section with no choices and no `->` | Warning "write -> END if intended" |
| section with no spoken lines | Error |
| duplicate section (per file), quest id, objective id (across all docs + external quests) | Error |
| flag checked, never set in any doc, not referenced outside | Error |
| flag set, never checked in any doc, not referenced outside | Warning |
| either of the above suppressed by an outside reference | Info "used outside story files" |
| section unreachable from NPC rules / choices / `->` / `(scene)` (fixed point over the graph) | Warning |
| choice or NPC rule needing a flag that is never set (and not external), or `has item xN` where N > every `give` of that item in all docs and item not referenced outside | Warning |
| required objective that no `complete`/`progress` action and no outside reference completes | Error |
| quest never started by any `start quest` and not referenced outside | Warning |
| NPC with no `otherwise` | Warning |

- [ ] **Step 1: Write failing tests** — one fires/does-not-fire pair per row, named `<Rule>_Fires` / `<Rule>_Silent`, plus `UncastSpeaker_ReportsLine`, `SectionWithoutLines_IsError`, `Duplicates_AreErrors`, `ExternalReference_DowngradesToInfo`, `CrossFile_FlagSetInOtherFile_IsSilent`. `FakeStoryWorld` holds sets for items/voices/quests/tokens.
- [ ] **Step 2: Run harness; expect failures.**
- [ ] **Step 3: Implement** — one private method per rule; build cross-doc indexes (flag sets/checks, quest starts, objective completions, gives) once.
- [ ] **Step 4: Run harness; all pass.**
- [ ] **Step 5: Commit** `feat(story): validator`.

### Task 5: Importer, asset builder and project world

**Files:** Create `Adapters/Story/Editor/Import/StoryImporter.cs`, `Import/StoryAssetBuilder.cs`, `Import/AssetDatabaseStoryWorld.cs`, `Import/ExternalReferenceIndex.cs`. Test: `Tests/Editor/StoryImporterTests.cs`.

**Interfaces:**
- Consumes: Tasks 1–4 (serialized field names from Tasks 1–2; `FlagCondition{_flag,_mustBeSet}`, `SetFlagEffect{_flag,_value}`, `FlagDefinition{_id,_notes}`, `QuestDefinition` public fields).
- Produces: `[ScriptedImporter(1, "story")] public sealed class StoryImporter : ScriptedImporter` — main object a `TextAsset` of the source (identifier `source`). Sub-asset identifiers: `dialogue:{section}#{beatIndex}`, `choice-cond:{section}/{choiceIndex}/{n}`, `choice-fx:{section}/{choiceIndex}/{n}`, `start-fx:{section}/{n}`, `npc:{speaker}`, `npc-cond:{speaker}/{ruleIndex}/{n}`, `quest:{id}`, `flag:{id}`. Object names: `SO_Dialogue_{section}_{beatIndex}`, `SO_Story_{Speaker}`, `SO_Quest_{id}`, `SO_Flag_{id}`.
- Produces: `StoryAssetBuilder.Build(StoryDocument doc, IStoryWorld world, IStoryAssetResolver resolver, Action<string id, UnityEngine.Object obj> add)`; `IStoryAssetResolver { ItemDefinition FindItem(string idOrName); SpeechVoice FindVoice(string name); FlagDefinition FindStandaloneFlag(string id); QuestDefinition FindQuest(string questId); }`. A section's beats chain via `_continueTo`; the last beat gets the choices, or `_continueTo` = the `->` section's first beat. Start actions go on the first beat's `_onStart`. Existing standalone flags/quests are referenced (call `ctx.DependsOnSourceAsset` on their path); otherwise flags/quests are sub-assets. `QuestDefinition.objectives` from objectives (`targetAmount` = Count, `isOptional`); `autoAdvanceToNextQuest = false`.
- Produces: `AssetDatabaseStoryWorld : IStoryWorld, IStoryAssetResolver` (finds `ItemDefinition`, `SpeechVoice`, `FlagDefinition`, `QuestDefinition` via `AssetDatabase.FindAssets`, excluding `.story` sub-assets for "outside" questions) and `ExternalReferenceIndex.Build(IEnumerable<string> paths) -> HashSet<string>` of identifier tokens (`[A-Za-z0-9_]+`) from `.unity/.prefab/.asset/.cs` under `Assets/`, cached per editor session and invalidated by an `AssetPostprocessor` when such files change.
- Import reporting: run `StoryValidator` on this doc plus every other `.story` file's text under `Assets/` (parsed, not imported; no dependency declared). Errors → `ctx.LogImportError(diag.ToString())`, warnings → `ctx.LogImportWarning`; only diagnostics whose `File` is this asset.

- [ ] **Step 1: Write failing tests** (write files to `Assets/StoryTests_Temp/`, `AssetDatabase.ImportAsset(path, ForceSynchronousImport)`, delete the folder in TearDown):
  - `Import_CreatesExpectedSubAssets` (counts by type for a two-speaker section with a choice and a quest)
  - `Import_ChainsSpeakerChangesWithContinueTo`
  - `Import_ChoiceHasConditionAndEffectSubAssets`
  - `Reimport_Unchanged_KeepsLocalIds` (`AssetDatabase.TryGetGUIDAndLocalFileIdentifier`)
  - `Reimport_EditedLine_UpdatesInPlace` (same local id, new text)
  - `InsertingSectionAbove_KeepsExistingLocalIds`
  - `Reimport_RemovedSection_RemovesItsAssets` (no duplicates: count by type after re-import)
  - `Import_ExistingStandaloneFlag_IsReferencedNotDuplicated`
  - `Import_ErrorsAreLoggedWithFileAndLine` (`LogAssert.Expect(LogType.Error, new Regex(@"\.story:\d+: "))`)
- [ ] **Step 2: Run harness; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run harness; all pass.**
- [ ] **Step 5: Commit** `feat(story): .story importer`.

### Task 6: Validate-all menu and window

**Files:** Create `Adapters/Story/Editor/Validation/StoryValidationWindow.cs`, `Validation/StoryProjectValidator.cs`. Test: add to `StoryImporterTests.cs`.

**Interfaces:** `StoryProjectValidator.ValidateAll() -> List<StoryDiagnostic>` (all `.story` under `Assets/` + `AssetDatabaseStoryWorld`); menu `Retro/Story/Validate All Stories` opens `StoryValidationWindow` (title "Story Check"), lists rows sorted Error→Warning→Info then file/line, summary counts, a filter toggle per severity, and a row click calls `AssetDatabase.OpenAsset(asset, line)`. Also logs each diagnostic to the Console with the asset as context.

- [ ] **Step 1: Failing test** `ValidateAll_FindsCrossFileProblem` (two temp files: one checks a flag the other never sets → one Error naming file A).
- [ ] **Step 2: Run; fails.** **Step 3: Implement.** **Step 4: Run; passes.**
- [ ] **Step 5: Commit** `feat(story): validate-all window`.

### Task 7: Writing guide, example, docs

**Files:** Create `WRITING_GUIDE.md` (quest package root), `Documentation~/Examples/salvage_run.story`; modify `README.md` (developer section), `CHANGELOG.md`, `package.json` (1.2.0 → 1.3.0). Test: `Tests/Editor/StoryExampleTests.cs`.

- [ ] **Step 1: Failing test** `SalvageRunExample_HasNoErrorsOrWarnings` — reads the example via `Path.GetFullPath("Packages/com.retro.questsystem/Documentation~/Examples/salvage_run.story")`, parses and validates against a `FakeStoryWorld` containing item `salvage part` and voice `Kit`, with token `collect_parts` external (pickups complete it); expects zero Errors and zero Warnings.
- [ ] **Step 2: Write the example** — Salvage Run: CAST (Kit, You), QUEST with collect/return objectives, NPC Kit with offer/turn-in/thanks/reminder openings, a flag-gated rumor choice and a mood change. **Step 3: Run; passes.**
- [ ] **Step 4: Write `WRITING_GUIDE.md`** for the writer (plain language, no programming terms): what a story file is; CAST; sections and lines; moods; choices and arrows; conditions and actions (table of every form); NPC openings; quests; the full Salvage Run example; "Google Docs tips" (bullets and arrows are fine, don't worry about indentation); "When the checker complains" table mapping each message to a fix. README developer section: bringing text in (paste into `Assets/…/name.story` or Download → Plain text and rename), attaching `StoryNpc`, the menu item, adding `"testables": ["com.retro.dialogue","com.retro.questsystem"]` to see tests.
- [ ] **Step 5: Commit** `docs(story): writing guide and Salvage Run example`.
