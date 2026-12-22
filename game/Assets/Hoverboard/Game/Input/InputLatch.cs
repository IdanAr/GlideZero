using Hoverboard.Simulation;

namespace Hoverboard.Game.Inputs
{
    /// <summary>
    /// Holds the player's controls between simulation ticks. The axes are whatever was last
    /// set; a press is kept until the next tick takes it, so none is lost or counted twice
    /// however frames and ticks line up.
    /// </summary>
    public sealed class InputLatch
    {
        const sbyte NoTrick = -1;
        const int TrickSlots = 4;

        float _steer;
        float _throttle;
        float _brake;
        sbyte _trickSlot = NoTrick;
        byte _trickTaps;
        bool _boost;
        bool _item;

        public void SetAxes(float steer, float throttle, float brake)
        {
            _steer = steer;
            _throttle = throttle;
            _brake = brake;
        }

        /// <summary>Only the first slot pressed since the last Consume counts, with all its presses.</summary>
        public void PressTrick(int slot)
        {
            if (slot < 0 || slot >= TrickSlots) return;
            if (_trickSlot == NoTrick) _trickSlot = (sbyte)slot;
            if (_trickSlot == slot && _trickTaps < byte.MaxValue) _trickTaps++;
        }

        public void PressBoost() => _boost = true;

        public void PressItem() => _item = true;

        /// <summary>The axes and the presses since the last call. The presses are then cleared.</summary>
        public RiderInput Consume()
        {
            var input = new RiderInput
            {
                Steer = _steer,
                Throttle = _throttle,
                Brake = _brake,
                TrickSlot = _trickSlot,
                TrickTaps = _trickTaps,
                Boost = _boost,
                UseItem = _item,
            };
            _trickSlot = NoTrick;
            _trickTaps = 0;
            _boost = false;
            _item = false;
            return input;
        }
    }
}
