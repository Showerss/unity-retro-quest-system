using Retro.Dialogue;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>True when a quest is in the given state. Written in story scripts as "quest salvage_run done".</summary>
    public sealed class QuestStateCondition : DialogueCondition
    {
        [SerializeField] private string _questId;
        [SerializeField] private QuestStatus _status;

        public override bool IsMet() => StoryQuestLog.Get(_questId) == _status;
    }
}
