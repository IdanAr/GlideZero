using System;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// A rider's outfit and board, moved by the clips of the art library. Its place is the
    /// deck of the board. Moves fade into each other, except a crash or a fall, which start at once.
    /// </summary>
    [ExecuteAlways]
    public sealed class RiderModel : MonoBehaviour
    {
        internal const string Rig = ArtLibrary.ClassicRig;
        const string BoardBone = "Board";
        /// <summary>The part of a board that lights up, by the name it has in its model.</summary>
        internal const string GlowPart = "glow";
        const float GlowByDay = 0.35f;
        /// <summary>Just over what blooms: any brighter, blue turns white and orange turns yellow.</summary>
        const float GlowByNight = 1.05f;
        const float PlainBelow = 0.25f;
        /// <summary>For a rider in white or black, whose own colour wouldn't look like light.</summary>
        static readonly Color PlainGlow = new Color(0.45f, 0.8f, 1f);
        static readonly RiderClip[] Moves = (RiderClip[])Enum.GetValues(typeof(RiderClip));

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        LooseParts _loose;
        BoardHold _hold;
        float _held;
        readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[Moves.Length];
        readonly float[] _lengths = new float[Moves.Length];
        readonly float[] _weights = new float[Moves.Length];
        float _clock;
        bool _shown;

        /// <summary>The board's model, its deck at the transform. Tricks move it apart from the rider.</summary>
        public Transform Board { get; private set; }

        /// <param name="colours">Which of the outfit's sets of colours, 0 for the model's own.</param>
        /// <param name="assets">Who owns what other colours need made; null for the rider itself.</param>
        internal static RiderModel Create(Transform pose, ArtLibrary art, int outfit, string boardId,
            RidingRules rules = RidingRules.Classic, int colours = 0, GeneratedAssets assets = null)
        {
            // All of it is found before anything is made.
            var board = art.Board(boardId);
            var worn = art.Outfit(outfit, rules);
            var clips = Array.ConvertAll(Moves, clip => art.Clip(clip, worn.Rig));
            var made = Instantiate(worn.Model, pose, false);
            made.name = "Model";
            if (assets == null) assets = made.AddComponent<GeneratedAssets>();
            if (colours != 0 && colours < worn.Colours.Length) Recolour(made, worn.Colours[colours].Picture, assets);
            var model = made.AddComponent<RiderModel>();
            model.Build(clips, board, art.Hold(boardId), worn.Rig);
            model.LightBoard(GlowOf(colours < worn.Colours.Length ? worn.Colours[colours].MainColor : worn.MainColor), assets);
            return model;
        }

        /// <summary>What a board lights up in under a rider in this colour.</summary>
        internal static Color GlowOf(Color worn)
        {
            Color.RGBToHSV(worn, out _, out var strong, out _);
            return strong < PlainBelow ? PlainGlow : worn;
        }

        void LightBoard(Color colour, GeneratedAssets assets)
        {
            var material = assets.Own(ViewMaterials.Toon("Board glow", colour, GlowByDay));
            foreach (var part in Board.GetComponentsInChildren<Renderer>())
                if (part.name == GlowPart) part.sharedMaterial = material;
        }

        /// <summary>The same material with another picture on it. The board isn't there yet, and keeps its own.</summary>
        static void Recolour(GameObject made, Texture2D picture, GeneratedAssets assets)
        {
            foreach (var part in made.GetComponentsInChildren<Renderer>())
                part.sharedMaterial = assets.Own(new Material(part.sharedMaterial) { mainTexture = picture });
        }

        void Build(AnimationClip[] clips, GameObject board, Vector3 hold, string rig)
        {
            // Hung on the bone from where the model has it, whichever way the bone itself points.
            Board = Instantiate(board, transform, false).transform;
            Board.name = BoardBone + "Model";
            Board.SetParent(GetComponentsInChildren<Transform>().Single(bone => bone.name == BoardBone), true);

            if (rig == ArtLibrary.StreetRig) _hold = new BoardHold(transform, Board, hold);

            // A clip's file holds only the skeleton, so that is what its paths start from.
            ViewMaterials.Destroy(GetComponent<Animator>());
            var animator = transform.Find(rig).gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _loose = new LooseParts(transform);

            _graph = PlayableGraph.Create("Rider");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, Moves.Length);
            for (var i = 0; i < Moves.Length; i++)
            {
                _lengths[i] = clips[i].length;
                _clips[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _clips[i].SetApplyFootIK(false);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }
            AnimationPlayableOutput.Create(_graph, "Rider", animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        /// <summary>
        /// For the night: lights the rider and the board by their own pictures, and turns up what
        /// glows on the board. The caller owns the materials.
        /// </summary>
        internal void Glow(float strength, GeneratedAssets assets)
        {
            foreach (var part in GetComponentsInChildren<Renderer>())
                part.sharedMaterial = assets.Own(part.name == GlowPart
                    ? ViewMaterials.Toon("Board glow", part.sharedMaterial.color, GlowByNight)
                    : ViewMaterials.Glowing(part.sharedMaterial, strength));
        }

        /// <summary>How long one move takes to become the next.</summary>
        internal float FadeSeconds { get; set; } = 0.12f;

        /// <summary>Wind on the hair and clothes of somebody who isn't riding, in metres a second.</summary>
        internal Vector3 Breeze { set => _loose.Breeze = value; }

        /// <summary>The old riders never stand beside their board.</summary>
        internal bool CanHold => _hold != null;

        /// <summary>0 has the board under the feet, 1 at the side in the rider's hand. From the next Show on.</summary>
        internal void Hold(float share) => _held = share;

        public void Show(in RiderPose pose, float deltaTime)
        {
            // Every loop runs on one clock, so a lean and the ride it is blended with keep in step.
            _clock += deltaTime;
            var current = (int)pose.Clip;
            var leaning = pose.Clip == RiderClip.LeanLeft || pose.Clip == RiderClip.LeanRight;
            var step = !_shown || pose.Clip == RiderClip.Crash || pose.Clip == RiderClip.Fall ? 1f : deltaTime / FadeSeconds;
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
            _hold?.Apply(_held);
            _loose.Step(deltaTime);
        }

        /// <summary>A move that isn't one is left where it was while it fades out.</summary>
        static bool IsLoop(RiderClip clip) =>
            clip == RiderClip.Stand || clip != RiderClip.Crouch
            && (clip < RiderClip.Grab || clip > RiderClip.DoubleBack) && clip < RiderClip.StumbleLeft;

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
