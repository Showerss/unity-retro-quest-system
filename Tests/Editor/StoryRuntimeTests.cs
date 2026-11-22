using NUnit.Framework;
using Retro.Dialogue;
using Retro.QuestSystem.Events;
using UnityEditor;
using UnityEngine;

namespace Retro.QuestSystem.Story.Tests
{
    public sealed class StoryRuntimeTests
    {
        private sealed class FixedCondition : DialogueCondition
        {
            public bool Result;
            public override bool IsMet() => Result;
        }

        [SetUp]
        public void ResetFlags() => GameFlags.Restore(null);

        [TearDown]
        public void ClearFlags() => GameFlags.Restore(null);

        private static T Make<T>(params (string field, object value)[] fields) where T : ScriptableObject
        {
            var instance = ScriptableObject.CreateInstance<T>();
            var so = new SerializedObject(instance);
            foreach (var (field, value) in fields)
            {
                SerializedProperty p = so.FindProperty(field);
                Assert.IsNotNull(p, $"{typeof(T).Name}.{field} missing");
                switch (value)
                {
                    case string s: p.stringValue = s; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case QuestStatus q: p.enumValueIndex = (int)q; break;
                    case Object o: p.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return instance;
        }

        private static StoryCharacter Character(params (DialogueCondition condition, DialogueDefinition dialogue)[] openings)
        {
            var character = ScriptableObject.CreateInstance<StoryCharacter>();
            var so = new SerializedObject(character);
            so.FindProperty("_displayName").stringValue = "Kit";
            SerializedProperty list = so.FindProperty("_openings");
            list.arraySize = openings.Length;
            for (int i = 0; i < openings.Length; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("_dialogue").objectReferenceValue = openings[i].dialogue;
                SerializedProperty conditions = entry.FindPropertyRelative("_conditions");
                conditions.arraySize = openings[i].condition != null ? 1 : 0;
                if (openings[i].condition != null) conditions.GetArrayElementAtIndex(0).objectReferenceValue = openings[i].condition;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return character;
        }

        private static FixedCondition Fixed(bool result)
        {
            var c = ScriptableObject.CreateInstance<FixedCondition>();
            c.Result = result;
            return c;
        }

        [Test]
        public void StoryQuestLog_DoneFlagReadsDone()
        {
            GameFlags.Set(StoryQuestLog.KeyPrefix + "salvage_run", 2);
            Assert.AreEqual(QuestStatus.Done, StoryQuestLog.Get("salvage_run"));
        }

        [Test]
        public void StoryQuestLog_StartedFlagWithoutManagerReadsActive()
        {
            StoryQuestLog.MarkStarted("salvage_run");
            Assert.AreEqual(QuestStatus.Active, StoryQuestLog.Get("salvage_run"));
        }

        [Test]
        public void StoryQuestLog_MarkStartedNeverDowngradesDone()
        {
            StoryQuestLog.MarkDone("salvage_run");
            StoryQuestLog.MarkStarted("salvage_run");
            Assert.AreEqual(QuestStatus.Done, StoryQuestLog.Get("salvage_run"));
        }

        [Test]
        public void StoryQuestLog_UnknownReadsNotStarted()
        {
            Assert.AreEqual(QuestStatus.NotStarted, StoryQuestLog.Get("never_heard_of_it"));
        }

        [Test]
        public void QuestStateCondition_MatchesStatus()
        {
            var notStarted = Make<QuestStateCondition>(("_questId", "q"), ("_status", QuestStatus.NotStarted));
            var active = Make<QuestStateCondition>(("_questId", "q"), ("_status", QuestStatus.Active));
            var done = Make<QuestStateCondition>(("_questId", "q"), ("_status", QuestStatus.Done));

            Assert.IsTrue(notStarted.IsMet()); Assert.IsFalse(active.IsMet()); Assert.IsFalse(done.IsMet());
            StoryQuestLog.MarkStarted("q");
            Assert.IsFalse(notStarted.IsMet()); Assert.IsTrue(active.IsMet()); Assert.IsFalse(done.IsMet());
            StoryQuestLog.MarkDone("q");
            Assert.IsFalse(notStarted.IsMet()); Assert.IsFalse(active.IsMet()); Assert.IsTrue(done.IsMet());
        }

        [Test]
        public void ObjectiveCondition_QuestDone_CountsAsDone()
        {
            var done = Make<ObjectiveCondition>(("_questId", "q"), ("_objectiveId", "return_parts"), ("_mustBeDone", true));
            var notDone = Make<ObjectiveCondition>(("_questId", "q"), ("_objectiveId", "return_parts"), ("_mustBeDone", false));

            Assert.IsFalse(done.IsMet()); Assert.IsTrue(notDone.IsMet());
            StoryQuestLog.MarkDone("q");
            Assert.IsTrue(done.IsMet()); Assert.IsFalse(notDone.IsMet());
        }

        [Test]
        public void StoryCharacter_Pick_FirstMatchingOpeningWins()
        {
            var first = ScriptableObject.CreateInstance<DialogueDefinition>();
            var second = ScriptableObject.CreateInstance<DialogueDefinition>();
            StoryCharacter kit = Character((Fixed(false), first), (Fixed(true), second), (null, first));
            Assert.AreSame(second, kit.Pick().Dialogue);
        }

        [Test]
        public void StoryCharacter_Pick_FallsBackToUnconditioned()
        {
            var fallback = ScriptableObject.CreateInstance<DialogueDefinition>();
            StoryCharacter kit = Character((Fixed(false), ScriptableObject.CreateInstance<DialogueDefinition>()), (null, fallback));
            Assert.AreSame(fallback, kit.Pick().Dialogue);
        }

        [Test]
        public void StoryCharacter_Pick_NoneMatch_ReturnsNull()
        {
            StoryCharacter kit = Character((Fixed(false), ScriptableObject.CreateInstance<DialogueDefinition>()));
            Assert.IsNull(kit.Pick());
        }

        [Test]
        public void AnyQuestCompleted_MarksDone()
        {
            var quest = ScriptableObject.CreateInstance<QuestDefinition>();
            quest.questId = "salvage_run";
            QuestManager.RaiseAnyQuestCompleted(quest);
            Assert.AreEqual(QuestStatus.Done, StoryQuestLog.Get("salvage_run"));
        }
    }
}
