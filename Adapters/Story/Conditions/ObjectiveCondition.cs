using Retro.Dialogue;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>True when an objective is (or isn't) done. Written as "objective return_parts done".</summary>
    public sealed class ObjectiveCondition : DialogueCondition
    {
        [SerializeField] private string _questId;
        [SerializeField] private string _objectiveId;
        [SerializeField] private bool _mustBeDone = true;

        public override bool IsMet() => IsDone() == _mustBeDone;

        private bool IsDone()
        {
            if (StoryQuestLog.Get(_questId) == QuestStatus.Done) return true;
            QuestDefinition active = QuestManager.Instance != null ? QuestManager.Instance.ActiveQuest : null;
            QuestObjective objective = active != null ? active.GetObjective(_objectiveId) : null;
            return objective != null && objective.IsFulfilled;
        }
    }
}
