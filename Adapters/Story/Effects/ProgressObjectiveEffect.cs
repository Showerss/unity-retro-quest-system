using Retro.Dialogue;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>"[progress collect_parts x1]".</summary>
    public sealed class ProgressObjectiveEffect : DialogueEffect
    {
        [SerializeField] private string _objectiveId;
        [SerializeField] private int _amount = 1;

        public override void Apply()
        {
            if (QuestManager.Instance != null) QuestManager.Instance.AddProgress(_objectiveId, Mathf.Max(1, _amount));
        }
    }
}
