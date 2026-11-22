using Retro.Dialogue;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>"[take salvage part x3]". Takes from every player inventory until the count is met.</summary>
    public sealed class TakeItemEffect : DialogueEffect
    {
        [SerializeField] private string _itemId;
        [SerializeField] private int _count = 1;

        public override void Apply()
        {
            int remaining = Mathf.Max(1, _count);
            foreach (InventorySystem inventory in PlayerInventories.Find())
            {
                int take = Mathf.Min(remaining, inventory.GetItemCount(_itemId));
                if (take > 0 && inventory.RemoveItemById(_itemId, take)) remaining -= take;
                if (remaining == 0) return;
            }
            Debug.LogWarning($"[Story] Couldn't take {remaining} more of '{_itemId}'. Guard the choice with [if has ...].");
        }
    }
}
