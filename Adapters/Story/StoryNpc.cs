using System.Collections.Generic;
using FirstPerson.Interaction;
using Retro.Dialogue;
using UnityEngine;

namespace Retro.QuestSystem.Story
{
    /// <summary>
    /// A character the player talks to with Interact. Which conversation opens is decided by the story script
    /// (the NPC block's "when ... -> section" rules), not in the inspector.
    /// </summary>
    [DisallowMultipleComponent]
    [SelectionBase]
    public sealed class StoryNpc : MonoBehaviour, IInteractable
    {
        [Tooltip("The NPC from a .story file (expand the file in the Project window).")]
        [SerializeField] private StoryCharacter _character;

        [Tooltip("The scene's dialogue box. Empty = found automatically.")]
        [SerializeField] private DialogueBoxUI _dialogueBox;

        private readonly Dictionary<StoryOpening, InteractionPrompt> _prompts = new Dictionary<StoryOpening, InteractionPrompt>();

        public StoryCharacter Character => _character;

        private void Awake()
        {
            if (_character == null)
            {
                Debug.LogError($"[StoryNpc] '{name}' needs a Story Character.", this);
                return;
            }

            // Cached so GetPrompt doesn't allocate every frame.
            for (int i = 0; i < _character.OpeningCount; i++)
            {
                StoryOpening opening = _character.GetOpening(i);
                if (opening == null) continue;
                string text = !string.IsNullOrEmpty(opening.Prompt) ? opening.Prompt : $"Talk to {_character.DisplayName}";
                _prompts[opening] = new InteractionPrompt(text);
            }
        }

        private void Start()
        {
            if (_dialogueBox == null) _dialogueBox = FindAnyObjectByType<DialogueBoxUI>();
            if (_dialogueBox == null) Debug.LogError($"[StoryNpc] '{name}' found no DialogueBoxUI in the scene.", this);
        }

        public InteractionPrompt GetPrompt(PlayerInteraction interactor)
        {
            if (_character == null || _dialogueBox == null || _dialogueBox.IsOpen) return InteractionPrompt.None;
            StoryOpening opening = _character.Pick();
            return opening != null && _prompts.TryGetValue(opening, out InteractionPrompt prompt) ? prompt : InteractionPrompt.None;
        }

        public void Interact(PlayerInteraction interactor)
        {
            if (_character == null || _dialogueBox == null || _dialogueBox.IsOpen || interactor == null) return;

            IDialogueHost host = interactor.GetComponent<IDialogueHost>();
            if (host == null)
            {
                Debug.LogError($"[StoryNpc] '{interactor.name}' has no IDialogueHost (e.g. FpcDialogueHost).", this);
                return;
            }

            StoryOpening opening = _character.Pick();
            if (opening != null) _dialogueBox.Open(opening.Dialogue, host);
        }
    }
}
