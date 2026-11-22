using Retro.Dialogue;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>"[give brass key]".</summary>
    public sealed class GiveItemEffect : DialogueEffect
    {
        [SerializeField] private ItemDefinition _item;
        [SerializeField] private int _count = 1;

        public override void Apply()
        {
            if (_item == null) return;
            int count = Mathf.Max(1, _count);
            foreach (InventorySystem inventory in PlayerInventories.Find())
            {
                if (inventory.Accepts(_item) && inventory.CanAddItem(_item, count))
                {
                    inventory.AddItem(_item, count);
                    return;
                }
            }
            Debug.LogWarning($"[Story] No room to give {count} x {_item.DisplayName}.");
        }
    }
}
