using System;
using System.Collections.Generic;
using Retro.Inventory;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>Finds the player's inventories (the Player-tagged object and its children) for item checks and hand-ins.</summary>
    public static class PlayerInventories
    {
        public static IReadOnlyList<InventorySystem> Find()
        {
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.GetComponentsInChildren<InventorySystem>() : Array.Empty<InventorySystem>();
        }

        public static int Count(string itemId)
        {
            int total = 0;
            foreach (InventorySystem inventory in Find()) total += inventory.GetItemCount(itemId);
            return total;
        }
    }
}
