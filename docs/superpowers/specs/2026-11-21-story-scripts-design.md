# Story scripts: writer-friendly dialogue and quests

## Intent

A non-programmer writer drafts dialogue and quests in Google Docs, in a script-like
style. The developer (a first-time Unity developer) has to turn that text into game
content. The goal is to make that step close to automatic and safe: save the text
as a file in Unity, the assets build themselves, and a report lists story bugs by
file and line before anyone playtests.

## Goals

1. A plain-text `.story` format that she can write in Google Docs and that the
   developer can copy-paste or export (File → Download → Plain text) into Unity.
2. Unity imports `.story` files automatically into the existing runtime types
   (`DialogueDefinition`, `DialogueChoice`, flag conditions and effects,
   `QuestDefinition`, `FlagDefinition`). Re-importing after an edit updates those
   assets in place, with no duplicates and no broken references.
3. **The script decides which conversation an NPC opens with**, based on quest
   state, items and flags. This replaces per-NPC wiring in the inspector.
4. A validator that runs on import and from a menu item, reporting `file:line`:
   - flags checked but never set, and flags set but never checked
   - unreachable sections and choices
   - choices that lead nowhere
   - quests that can't be completed
   - references to missing speakers, items or quests
5. EditMode tests for the importer and every validation rule.
6. `WRITING_GUIDE.md` for the writer, with a full example conversation and quest.

## Non-goals

- Syncing directly with Google Docs or using the Docs API. Copy-paste or a .txt
  export is enough.
- Rewriting the dialogue or quest runtime. There are two small, additive extensions
  (see Runtime additions).
- Migrating Salvage Run or the existing demo dialogue. Salvage Run is rewritten as
  the **example** `.story` file in the guide. Migrating the live scene is left for
  the developer to do later.
- Counter flags ("bell rang 3 times"), variables in text, and localization. Flags
  are yes/no in version 1.
- Editing `Packages/manifest.json` in the game project, or any file outside the
  two packages.

## Anti-goals (failure even if it "works")

- The writer has to learn indentation, brackets she can't see, or programmer
  syntax to avoid errors.
- An edit to her text silently breaks an NPC already placed in a scene.
- The validator cries wolf. For example, it flags a flag as "never set" when a
  scene sequence sets it. False alarms teach both of them to ignore it.

## Constraints found in the code

- `DialogueDefinition` holds **one speaker** and a list of lines. Branching happens
  only through `DialogueChoice.Next`, which points to another definition. A
  conversation where the speaker changes therefore becomes several linked
  definitions.
- Choices are only shown after the last line. A choice list with one entry still
  shows a numbered menu, so it can't stand in for "continue to the next speaker".
- Flag checks and flag sets are `ScriptableObject` instances:
  `Retro.Dialogue.Adapters.QuestSystem.FlagCondition` and `SetFlagEffect`, which
  are yes/no only.
- `QuestManager` holds **one active quest**. It doesn't record which quests have
  been finished. Callers start quests from runtime clones (`Instantiate`) so the
  authored assets are never mutated.
- Today, the NPC branching by quest state lives in the game project's C#
  (`QuestTalkable`, `GreyboxPickupQuest`). We can't edit those files.
- Items live in `com.retro.inventory`. `InventorySystem` has `GetItemCount(id)`,
  `HasItem`, `RemoveItemById` and `AddItem`. That package isn't changed here; it is
  only referenced.
- Neither package has a test assembly. The game's `manifest.json` has no
  `testables` entry and must not be edited now. Tests are therefore verified in a
  throwaway Unity project in a scratch folder that references both packages. The
  developer can add `"testables"` later to see the tests in their own project.
- Google Docs changes text when it is copy-pasted or exported. Indentation is
  unreliable, `->` may become `→`, quotes become curly, and `* ` at the start of a
  line becomes a bullet (exported as `*`, `●` or `•`, or lost when pasted).

## Approaches considered

| | Approach | Trade-off |
|---|---|---|
| **A (picked)** | A custom `.story` format plus a `ScriptedImporter` that builds the existing asset types | Keeps the runtime, the manifest and the save system unchanged. The checks know about this game's flags, quests and items. We own the format and there's no ready-made editor tooling. |
| B | Yarn Spinner | A mature format with a VS Code graph view. Brings its own runtime and variable storage alongside the existing ones, needs a `manifest.json` edit, and its nodes don't map onto one-speaker definitions. Its checks know nothing about quests or items. |
| C | Ink | Same problems as Yarn, and the weave syntax is harder for a new writer. |

The developer picked **A**, and picked **"the script decides the NPC opening"**
over "the developer wires each NPC in `QuestTalkable`".

## The format

Example (the full version goes in the guide):

```
# Lines starting with # are notes. The game ignores them.

CAST
KIT = Quartermaster Kit, voice Kit
YOU = You

QUEST salvage_run = Salvage Run
About: Kit needs three salvage parts scattered around the hub.
- collect_parts = Collect salvage parts x3
- return_parts = Return the parts to Quartermaster Kit
- ask_about_rumor = Ask Kit about the rumor (optional)

NPC KIT
when quest salvage_run not started -> kit_offer
when objective return_parts done -> kit_thanks
when has salvage_part x3 -> kit_turn_in (prompt: Hand over parts)
otherwise -> kit_reminder

=== kit_offer
KIT: Got a minute? I need hands.
KIT (embarrassed): Three salvage parts. Orange. Can't miss them.
> Sure thing. [start quest salvage_run] -> kit_accepted
> Not right now. -> END
> [if heard_rumor] Is this about the rumor? -> kit_rumor

=== kit_turn_in
[take salvage_part x3] [complete return_parts] [set kit_trusts_you]
KIT: You actually found them!
YOU: Wasn't easy.
KIT (happy): Drinks are on me.
-> END
```

Rules:

- **Blocks** start with a header word at the start of a line: `CAST`, `QUEST <id> =
  <title>`, `NPC <speaker>`, or `=== <section>`. Header words are case-insensitive.
  Names are normalised: `Kit Offer`, `kit offer` and `kit_offer` are the same name.
- **Lines** are `SPEAKER: text` or `SPEAKER (mood): text`. The moods are the existing
  `DialogueMood` values. Inline markup (`<angry>` and so on) passes through unchanged.
- **Choices** start with `>`. Pasted bullets `*`, `-`, `•` and `●` are accepted too,
  inside sections. A choice is `> [if cond] label [actions] -> target`. Choices go
  at the end of a section.
- **Arrows**: `->`, `→`, `–>`, `—>` and `=>` all work. `-> END` ends the conversation.
  A section with no choices ends with an optional `-> next_section`.
- **Conditions** are joined with `and`: `flag_name`, `not flag_name`,
  `quest X not started|active|done`, `objective Y done|not done`, `has ITEM [xN]`.
- **Actions** are written `[...]`: `set flag`, `clear flag`, `start quest X`,
  `complete Y`, `progress Y [xN]`, `give ITEM [xN]`, `take ITEM [xN]`. Actions on
  their own line run **when the section starts**. Actions on a choice run when that
  choice is picked.
- **Flags** don't need to be declared; the first use creates one. Typos are caught
  by the never-set/never-checked rule.
- **Items** are matched by `ItemDefinition` id or display name (case-insensitive),
  so `salvage part` finds `greybox_salvage_part` / "Salvage Part".
- **Speakers** must be listed in `CAST`. `voice Kit` matches a `SpeechVoice` asset
  named `Kit` or `SO_Voice_Kit`.
- **NPC blocks** are read from top to bottom, and the first `when` that matches
  wins. `otherwise` is the fallback. `(prompt: …)` overrides "Talk to Kit".
- Curly quotes, non-breaking spaces, tabs and blank lines are normalised before
  parsing. Indentation is never required.
- A `=== name (scene)` marker says "a scene or sequence opens this section
  directly", so the unreachable-section check doesn't flag it.

## How it maps to assets

The `.story` file is the source of truth. A `ScriptedImporter` turns each file into
one asset whose sub-assets are:

| Script | Generated |
|---|---|
| Each speaker run inside a section | a `DialogueDefinition` (speaker, voice, mood, lines). A speaker or mood change starts a new linked definition. |
| `> choice` | a `DialogueChoice` on the last definition of the section |
| `[if …]` / `when …` | condition sub-assets |
| `[…]` actions | effect sub-assets |
| `QUEST` | a `QuestDefinition` |
| new flag names | a `FlagDefinition` with `Id` = the flag name, unless a standalone flag asset with that Id already exists, in which case that asset is referenced |
| `NPC` | a `StoryCharacter` asset holding the ordered opening rules |

**Stable identity:** every sub-asset gets a deterministic identifier built from
what it is and its name (`dialogue:kit_offer#0`, `quest:salvage_run`,
`npc:kit`, `flag:heard_rumor`). That keeps references from scenes valid across
re-imports, and re-importing replaces assets instead of adding new ones. Renaming a
section or NPC is a new identity, and the guide says so. Generated assets are
read-only in the inspector, so nobody hand-edits something the next import would
overwrite.

## Runtime additions (additive only)

The **dialogue package** gets two optional fields on `DialogueDefinition`, with
`DialogueBoxUI` honouring them:
- `Continue To`: when the last line finishes and no choice is available, open this
  definition instead of closing. This is how a speaker change happens without a
  menu.
- `On Start` effects: applied when the definition is shown, whether by `Open`, a
  choice, or Continue To.

Existing assets leave both empty and behave exactly as before.

The **quest package** gets a new adapter assembly, `Adapters/Story` (it compiles
only when the dialogue, inventory and first-person-controller packages are
present). It contains:
- Condition types: quest state, objective state, has item. The existing flag
  condition is reused.
- Effect types: start quest (from a runtime clone, the same way `QuestTalkable`
  does it), complete/progress objective, give/take item. The existing set-flag
  effect is reused.
- `StoryCharacter` (the generated asset) and `StoryNpc`, an `IInteractable` scene
  component. You drag one `StoryCharacter` onto it once. It picks the opening by
  the rules and opens the dialogue box. This is the scripted replacement for
  `QuestTalkable` on new NPCs.
- **Quest memory:** "quest X done" has to stay true after another quest becomes
  active, and it has to survive saves. It is stored in `GameFlags` under reserved
  keys, so the existing flag save participant saves it. It must also cover quests
  finished outside dialogue (world pickups, triggers). The builder chooses the
  mechanism.

The importer and validator live in `Adapters/Story/Editor`. Tests are in
`Tests/Editor` in each package.

## Validation

It runs on every import of a `.story` file (for that file) and from
**Retro → Story → Validate All Stories** (for all files together, since flags and
quests cross files). Results appear in a small window: severity, `file:line`,
message. Clicking a row opens the file at that line. Import errors also mark the
asset in the Project window and log to the Console with the asset as context.

| Rule | Severity |
|---|---|
| Syntax errors: unknown header, a line with no speaker, malformed condition or action | error |
| Speaker not in `CAST`; voice asset not found | error; warning |
| Unknown item, quest or objective id | error |
| `-> target` names no section; NPC rule targets a missing section | error |
| Choice or section with no `->` (falls off the end) | warning: "write `-> END` if intended" |
| Flag checked but never set anywhere | error |
| Flag set but never checked anywhere | warning |
| Section not reachable from any NPC rule, choice, Continue or `(scene)` marker | warning |
| Choice or NPC rule whose condition can never be true (needs a flag that is never set, or `x4` of an item the quest never gives) | warning |
| Quest with a required objective that nothing completes | error |
| Quest that nothing starts | warning |
| NPC with no `otherwise` | warning (the NPC can go silent) |

**"Anywhere" includes non-script content**, so that it doesn't cry wolf. A flag,
objective or quest id counts as set, completed or started if it appears outside
`.story` files too: in existing assets (`SetFlagEffect`, chapters listing the
quest), or as text in scenes, prefabs, assets and C# under `Assets/` (for example
`QuestTrigger` objective ids, or `GreyboxPickupQuest`'s constants). Those
"external" uses are reported at info level, so it's clear why an error didn't fire.
A text scan is approximate on purpose. The builder may tighten it.

## Testing

EditMode tests: the parser (every syntax form, Docs-mangled punctuation, error
lines), importer round-trips (asset counts and types, re-import keeps
identifiers, edits update in place, removals remove), and one test per
validation rule, both firing and not firing. The `DialogueBoxUI` Continue/On Start
behaviour is tested through a small extracted, UI-free helper. Tests run in batch
mode in a throwaway project under the session scratchpad.

## Delivery

- Branch `feat/story-scripts` in both repos, cut from `refactor/systems-into-packages`.
  Commit as we go. No pushes.
- `WRITING_GUIDE.md` at the quest package root, written for the writer: the
  format, a full example conversation and quest (Salvage Run in the new format),
  and a "common mistakes and what the error means" table. A copy of the example
  as `Documentation~/Examples/salvage_run.story`.
- A short developer section in the README: how to bring her text in, attach
  `StoryNpc`, and read the validator.

## Left to the builder

- The exact mechanism for "quest done" memory, within the constraints above.
- The parser structure, and how sub-asset identifiers handle more than one speaker
  run per section.
- How far the external-reference scan goes (file types, caching), as long as it
  avoids the false alarms described.
- Window UI details.
