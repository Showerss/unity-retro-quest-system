using Retro.Dialogue;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>"[complete return_parts]".</summary>
    public sealed class CompleteObjectiveEffect : DialogueEffect
    {
        [SerializeField] private string _objectiveId;

        public override void Apply()
        {
            if (QuestManager.Instance != null) QuestManager.Instance.CompleteObjective(_objectiveId);
        }
    }
}
