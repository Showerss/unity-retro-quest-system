using Retro.QuestSystem.Events;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    public enum QuestStatus { NotStarted, Active, Done }

    /// <summary>
    /// Remembers which quests were started and finished, so story scripts can ask "is salvage_run done?" even after
    /// another quest became active. Stored in <see cref="GameFlags"/> under "quest:&lt;id&gt;" (1 = started, 2 = done),
    /// so the existing story-flag save covers it.
    /// </summary>
    public static class StoryQuestLog
    {
        public const string KeyPrefix = "quest:";
        private const int Started = 1;
        private const int Finished = 2;

        public static QuestStatus Get(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return QuestStatus.NotStarted;
            int stored = GameFlags.Get(KeyPrefix + questId);
            if (stored >= Finished) return QuestStatus.Done;

            QuestDefinition active = QuestManager.Instance != null ? QuestManager.Instance.ActiveQuest : null;
            if (active != null && active.questId == questId)
                return active.IsQuestComplete() ? QuestStatus.Done : QuestStatus.Active;

            // Started earlier and not finished, e.g. replaced by a chapter jump or restored from a save.
            return stored == Started ? QuestStatus.Active : QuestStatus.NotStarted;
        }

        public static void MarkStarted(string questId)
        {
            if (string.IsNullOrEmpty(questId) || GameFlags.Get(KeyPrefix + questId) >= Finished) return;
            GameFlags.Set(KeyPrefix + questId, Started);
        }

        public static void MarkDone(string questId)
        {
            if (!string.IsNullOrEmpty(questId)) GameFlags.Set(KeyPrefix + questId, Finished);
        }

        // Covers quests finished by world pickups and triggers, not only by dialogue.
        // AfterAssembliesLoaded runs after QuestManager clears its static event at SubsystemRegistration.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Subscribe()
        {
            QuestManager.AnyQuestCompleted -= HandleCompleted;
            QuestManager.AnyQuestCompleted += HandleCompleted;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void SubscribeInEditor() => Subscribe();
#endif

        private static void HandleCompleted(QuestDefinition quest)
        {
            if (quest != null) MarkDone(quest.questId);
        }
    }
}
