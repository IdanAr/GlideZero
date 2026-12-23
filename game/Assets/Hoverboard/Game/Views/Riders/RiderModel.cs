using System;
using System.Linq;
using Hoverboard.Game.Art;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// A rider's outfit and board, moved by the clips of the art library. Its place is the
    /// deck of the board. Moves fade into each other, except a crash, which starts at once.
    /// </summary>
    [ExecuteAlways]
    public sealed class RiderModel : MonoBehaviour
    {
        const float FadeSeconds = 0.12f;
        internal const string Rig = "hb_rig";
        const string BoardBone = "Board";
        static readonly RiderClip[] Moves = (RiderClip[])Enum.GetValues(typeof(RiderClip));

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[Moves.Length];
        readonly float[] _lengths = new float[Moves.Length];
        readonly float[] _weights = new float[Moves.Length];
        float _clock;
        bool _shown;

        /// <summary>The board's model, its deck at the transform. Tricks move it apart from the rider.</summary>
        public Transform Board { get; private set; }

        /// <summary>Null when the library lacks the outfit, the board or any of the clips.</summary>
        public static RiderModel Create(Transform pose, ArtLibrary art, int outfit, string boardId)
        {
            var worn = art != null ? art.Outfit(outfit) : null;
            var board = art != null ? art.Board(boardId) : null;
            if (worn == null || worn.Model == null || board == null || Moves.Any(move => art.Clip(move) == null))
                return null;

            var made = Instantiate(worn.Model, pose, false);
            made.name = "Model";
            var model = made.AddComponent<RiderModel>();
            model.Build(art, board);
            return model;
        }

        void Build(ArtLibrary art, GameObject board)
        {
            // Hung on the bone from where the model has it, whichever way the bone itself points.
            Board = Instantiate(board, transform, false).transform;
            Board.name = BoardBone + "Model";
            Board.SetParent(GetComponentsInChildren<Transform>().Single(bone => bone.name == BoardBone), true);

            // A clip's file holds only the skeleton, so that is what its paths start from.
            ViewMaterials.Destroy(GetComponent<Animator>());
            var animator = transform.Find(Rig).gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _graph = PlayableGraph.Create("Rider");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, Moves.Length);
            for (var i = 0; i < Moves.Length; i++)
            {
                var clip = art.Clip(Moves[i]);
                _lengths[i] = clip.length;
                _clips[i] = AnimationClipPlayable.Create(_graph, clip);
                _clips[i].SetApplyFootIK(false);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }
            AnimationPlayableOutput.Create(_graph, "Rider", animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        /// <summary>Lights the rider and the board by their own pictures. The caller owns the materials.</summary>
        internal void Glow(float strength, GeneratedAssets assets)
        {
            foreach (var part in GetComponentsInChildren<Renderer>())
                part.sharedMaterial = assets.Own(ViewMaterials.Glowing(part.sharedMaterial, strength));
        }

        public void Show(in RiderPose pose, float deltaTime)
        {
            // Every loop runs on one clock, so a lean and the ride it is blended with keep in step.
            _clock += deltaTime;
            var current = (int)pose.Clip;
            var leaning = pose.Clip == RiderClip.LeanLeft || pose.Clip == RiderClip.LeanRight;
            var step = !_shown || pose.Clip == RiderClip.Crash ? 1f : deltaTime / FadeSeconds;
            _shown = true;

            var sum = 0f;
            for (var i = 0; i < _weights.Length; i++)
            {
                var goal = i == current ? leaning ? pose.Lean : 1f
                    : leaning && i == (int)RiderClip.Ride ? 1f - pose.Lean : 0f;
                _weights[i] = Mathf.MoveTowards(_weights[i], goal, step);
                sum += _weights[i];
            }
            for (var i = 0; i < _weights.Length; i++)
            {
                _mixer.SetInputWeight(i, _weights[i] / sum);
                if (_weights[i] <= 0f) continue;
                if (i == current && !pose.Loops) _clips[i].SetTime(pose.Time01 * _lengths[i]);
                else if (IsLoop((RiderClip)i)) _clips[i].SetTime(_clock % _lengths[i]);
            }
            _graph.Evaluate(0f);
        }

        /// <summary>A move that isn't one is left where it was while it fades out.</summary>
        static bool IsLoop(RiderClip clip) =>
            clip != RiderClip.Crouch && (clip < RiderClip.Grab || clip > RiderClip.DoubleBack);

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
