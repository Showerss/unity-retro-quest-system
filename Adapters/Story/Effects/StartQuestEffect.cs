using Retro.Dialogue;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>Starts a quest from a fresh runtime copy, so the authored asset is never changed. "[start quest salvage_run]".</summary>
    public sealed class StartQuestEffect : DialogueEffect
    {
        [SerializeField] private QuestDefinition _quest;

        public override void Apply()
        {
            QuestManager manager = QuestManager.Instance;
            if (_quest == null || manager == null)
            {
                Debug.LogWarning($"[Story] Can't start quest '{(_quest != null ? _quest.questId : "?")}': no QuestManager in the scene.");
                return;
            }

            QuestDefinition runtime = Instantiate(_quest);
            runtime.name = _quest.name + " (Runtime)";
            runtime.ResetAllObjectives();
            if (manager.StartQuest(runtime)) StoryQuestLog.MarkStarted(_quest.questId);
            else
            {
                Debug.LogWarning($"[Story] Quest '{_quest.questId}' wasn't started: another quest is still in progress.");
                Destroy(runtime);
            }
        }
    }
}
