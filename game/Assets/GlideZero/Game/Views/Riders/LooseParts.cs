using System.Collections.Generic;
using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// Hair, jacket hem and trouser legs: every bone named Loose_ under a model. Each is a
    /// damped spring that lags behind the bone it hangs on, and is blown back by the speed.
    /// </summary>
    public sealed class LooseParts
    {
        internal const string Prefix = "Loose_";

        /// <summary>Radians a second it swings at, and how soon the swinging dies down.</summary>
        const float Rate = 13f;
        const float Damping = 0.42f;
        /// <summary>Lengths a second it is thrown for each m/s its bone changes speed by.</summary>
        const float Inertia = 1.1f;
        const float MostJerk = 12f;
        /// <summary>Lengths blown back for each m/s, and how much of that comes and goes.</summary>
        const float Wind = 0.017f;
        const float Flutter = 0.35f;
        const float FlutterRate = 21f;
        /// <summary>In lengths: the tangent of 45 degrees.</summary>
        const float MostBend = 1f;
        /// <summary>From the bone to the point that is followed, in the model's own metres.</summary>
        const float Length = 0.15f;

        struct Part
        {
            public Transform Bone;
            public Quaternion Rest;
            /// <summary>Of the tip from where it would hang, in lengths.</summary>
            public Vector3 Offset;
            public Vector3 Speed;
            public Vector3 LastTip;
            public Vector3 LastVelocity;
        }

        readonly Part[] _parts;

        /// <summary>Wind that blows by itself, in metres a second.</summary>
        public Vector3 Breeze { get; set; }

        float _clock;
        bool _started;

        public LooseParts(Transform root)
        {
            var parts = new List<Part>();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                if (bone.name.StartsWith(Prefix)) parts.Add(new Part { Bone = bone, Rest = bone.localRotation });
            _parts = parts.ToArray();
        }

        /// <summary>Call once the body has its pose. With no time passing, everything stays as bent as it was.</summary>
        public void Step(float dt)
        {
            _clock += dt;
            var flutter = 1f + Flutter * Mathf.Sin(_clock * FlutterRate);
            for (var i = 0; i < _parts.Length; i++)
            {
                ref var part = ref _parts[i];
                part.Bone.localRotation = part.Rest;
                var along = part.Bone.up;
                if (dt > 0f) Swing(ref part, along, flutter, dt);
                var bent = along + part.Offset - along * Vector3.Dot(part.Offset, along);
                part.Bone.rotation = Quaternion.FromToRotation(along, bent) * part.Bone.rotation;
            }
            if (dt > 0f) _started = true;
        }

        void Swing(ref Part part, Vector3 along, float flutter, float dt)
        {
            var tip = part.Bone.position + along * (Length * part.Bone.lossyScale.y);
            var velocity = _started ? (tip - part.LastTip) / dt : Vector3.zero;
            // Being put somewhere else, as after a fall, isn't riding there.
            var jerk = Vector3.ClampMagnitude(velocity - part.LastVelocity, MostJerk);
            part.LastTip = tip;
            part.LastVelocity = velocity;

            var speed = part.Speed - jerk * Inertia;
            var goal = Vector3.ClampMagnitude((velocity - Breeze) * (-Wind * flutter), MostBend * 0.6f);
            // Worked out exactly, so a long frame can't make it explode.
            var decay = Rate * Damping;
            var turn = Rate * Mathf.Sqrt(1f - Damping * Damping);
            var fade = Mathf.Exp(-decay * dt);
            var cos = Mathf.Cos(turn * dt);
            var sin = Mathf.Sin(turn * dt) / turn;
            var from = part.Offset - goal;
            var offset = goal + (from * cos + (speed + from * decay) * sin) * fade;
            part.Speed = (speed * cos - (speed * decay + from * (Rate * Rate)) * sin) * fade;
            part.Offset = Vector3.ClampMagnitude(offset - along * Vector3.Dot(offset, along), MostBend);
        }
    }
}
