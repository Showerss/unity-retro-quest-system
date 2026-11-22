using Retro.Dialogue;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>True when the player carries at least Count of an item. Written as "has salvage part x3".</summary>
    public sealed class HasItemCondition : DialogueCondition
    {
        [SerializeField] private string _itemId;
        [SerializeField] private int _count = 1;

        public override bool IsMet() => PlayerInventories.Count(_itemId) >= Mathf.Max(1, _count);
    }
}
