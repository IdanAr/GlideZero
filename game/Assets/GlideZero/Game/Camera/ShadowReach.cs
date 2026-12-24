using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlideZero.Game.Cameras
{
    /// <summary>How far from the camera shadows are drawn. A camera far away needs more than the game's own setting.</summary>
    static class ShadowReach
    {
        /// <summary>Metres, or 0 with no such pipeline.</summary>
        public static float Metres
        {
            get
            {
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                return pipeline != null ? pipeline.shadowDistance : 0f;
            }
        }

        static UniversalRenderPipelineAsset _changed;
        static float _usual;

        /// <summary>Until Restore: the game's own setting, or this if it is more.</summary>
        public static void AtLeast(float metres)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) return;
            if (_changed != pipeline)
            {
                Restore();
                _changed = pipeline;
                _usual = pipeline.shadowDistance;
            }
            var wanted = metres > _usual ? metres : _usual;
            if (pipeline.shadowDistance != wanted) pipeline.shadowDistance = wanted;
        }

        /// <summary>The setting is the project's own file, so it must always be put back.</summary>
        public static void Restore()
        {
            if (_changed != null) _changed.shadowDistance = _usual;
            _changed = null;
        }
    }
}
