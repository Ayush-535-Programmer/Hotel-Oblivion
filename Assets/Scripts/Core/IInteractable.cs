using UnityEngine;

namespace HotelOblivion.Core
{
    /// <summary>
    /// Contract for any world object the player can look at and interact with.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// Short 1-3 word action prompt displayed when the player targets this object.
        /// </summary>
        string InteractionPrompt { get; }

        /// <summary>
        /// Returns whether the given interactor is currently allowed to interact with this object.
        /// </summary>
        /// <param name="interactor">The GameObject attempting the interaction (typically the Player).</param>
        bool CanInteract(GameObject interactor);

        /// <summary>
        /// Executes the interaction logic for the given interactor.
        /// </summary>
        /// <param name="interactor">The GameObject performing the interaction (typically the Player).</param>
        void Interact(GameObject interactor);
    }
}
