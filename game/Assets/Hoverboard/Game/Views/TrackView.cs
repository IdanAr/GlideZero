using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>A built track in the scene, and the parts of it that change during a race.</summary>
    public sealed class TrackView : MonoBehaviour
    {
        GameObject[] _boxes;

        internal void Init(GameObject[] boxes) => _boxes = boxes;

        /// <summary>Shows or hides the item box in the given slot of TrackDefinition.ItemBoxes.</summary>
        public void SetBoxActive(int slot, bool active) => _boxes[slot].SetActive(active);
    }
}
