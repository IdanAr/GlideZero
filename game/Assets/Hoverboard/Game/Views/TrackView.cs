using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>A built track in the scene, and the parts of it that change during a race.</summary>
    public sealed class TrackView : MonoBehaviour
    {
        GameObject[] _boxes;

        ObstacleView[] _obstacles = Array.Empty<ObstacleView>();

        /// <summary>In the order of TrackDefinition.Obstacles.</summary>
        internal IReadOnlyList<ObstacleView> Obstacles => _obstacles;

        internal void Init(GameObject[] boxes, ObstacleView[] obstacles)
        {
            _boxes = boxes;
            _obstacles = obstacles;
        }

        /// <summary>Shows or hides the item box in the given slot of TrackDefinition.ItemBoxes.</summary>
        public void SetBoxActive(int slot, bool active) => _boxes[slot].SetActive(active);

        /// <summary>Whether the barrel in the given slot of TrackDefinition.Obstacles is down.</summary>
        public void SetTipped(int obstacle, bool tipped) => _obstacles[obstacle].SetTipped(tipped);

        /// <summary>Moves what is moving: call it every frame.</summary>
        public void Animate(float deltaTime)
        {
            foreach (var obstacle in _obstacles) obstacle.Animate(deltaTime);
        }
    }
}
