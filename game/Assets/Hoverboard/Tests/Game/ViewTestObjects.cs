using System.Collections.Generic;
using Hoverboard.Game.Views;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    /// <summary>What a view test creates, so TearDown can destroy all of it.</summary>
    sealed class ViewTestObjects
    {
        readonly List<Object> _objects = new List<Object>();
        readonly List<WorldLook> _looks = new List<WorldLook>();

        public T Add<T>(T created) where T : Object
        {
            _objects.Add(created);
            return created;
        }

        public WorldLook Add(WorldLook look)
        {
            _looks.Add(look);
            return look;
        }

        public void DestroyAll()
        {
            foreach (var o in _objects)
                if (o != null) Object.DestroyImmediate(o);
            foreach (var look in _looks) look.DestroyMaterials();
            _objects.Clear();
            _looks.Clear();
        }

        public static float MaxChannel(Color c) => Mathf.Max(c.r, c.g, c.b);
    }
}
