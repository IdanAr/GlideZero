using System;
using System.Collections.Generic;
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
        const string TopPiece = "Top";
        /// <summary>Which of a top's materials is on the hands. The first is on the cloth.</summary>
        const int SkinMaterial = 1;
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

        /// <param name="assets">Who owns what other colours need made; null for the rider itself.</param>
        internal static RiderModel Create(Transform pose, ArtLibrary art, RiderLook look, string boardId,
            RidingRules rules = RidingRules.Classic, GeneratedAssets assets = null)
        {
            // All of it is found before anything is made.
            var board = art.Board(boardId);
            var head = art.Outfit(look.Head, rules);
            var top = art.Outfit(look.Top.Outfit, rules);
            var clips = Array.ConvertAll(Moves, clip => art.Clip(clip, head.Rig));
            var made = Instantiate(head.Model, pose, false);
            made.name = "Model";
            if (assets == null) assets = made.AddComponent<GeneratedAssets>();
            Dress(made, art, look, rules, assets);
            var model = made.AddComponent<RiderModel>();
            model.Build(clips, board, art.Hold(boardId), head.Rig);
            model.LightBoard(GlowOf(top.ColourIn(look.Top.Colours)), assets);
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

        /// <summary>
        /// The head is there. The rest of the body is swapped for the clothes, which are cut to fit
        /// each other and hang on bones of the same names. The board isn't there yet.
        /// </summary>
        static void Dress(GameObject made, ArtLibrary art, RiderLook look, RidingRules rules, GeneratedAssets assets)
        {
            var head = art.Outfit(look.Head, rules);
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in made.GetComponentsInChildren<Transform>()) bones[bone.name] = bone;
            var painted = new Dictionary<Worn, Material>();
            foreach (var skin in made.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Worn worn;
                switch (skin.name)
                {
                    case TopPiece: worn = look.Top; break;
                    case "Legs": worn = look.Legs; break;
                    case "Shoes": worn = look.Shoes; break;
                    default: continue;
                }
                var outfit = art.Outfit(worn.Outfit, rules);
                if (outfit != head) Take(skin, outfit, bones);
                if (worn.Colours != 0 && worn.Colours < outfit.Colours.Length)
                {
                    if (!painted.TryGetValue(worn, out var paint))
                        painted[worn] = paint = assets.Own(
                            new Material(skin.sharedMaterial) { mainTexture = outfit.Colours[worn.Colours].Picture });
                    skin.sharedMaterials = Array.ConvertAll(skin.sharedMaterials, _ => paint);
                }
                if (outfit != head && skin.name == TopPiece) TintHands(skin, outfit.SkinColour, head.SkinColour, assets);
            }
        }

        static void Take(SkinnedMeshRenderer skin, OutfitArt outfit, Dictionary<string, Transform> bones)
        {
            var from = outfit.Model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(piece => piece.name == skin.name);
            skin.sharedMesh = from.sharedMesh;
            skin.sharedMaterials = from.sharedMaterials;
            skin.bones = Array.ConvertAll(from.bones, bone => bones[bone.name]);
            skin.rootBone = bones[from.rootBone.name];
            skin.localBounds = from.localBounds;
        }

        /// <summary>The hands belong to whoever has the head. Their own shading stays.</summary>
        static void TintHands(SkinnedMeshRenderer top, Color painted, Color wanted, GeneratedAssets assets)
        {
            var materials = top.sharedMaterials;
            if (materials.Length <= SkinMaterial) return;
            materials[SkinMaterial] = assets.Own(new Material(materials[SkinMaterial])
            {
                color = new Color(wanted.r / painted.r, wanted.g / painted.g, wanted.b / painted.b)
            });
            top.sharedMaterials = materials;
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
            var lit = new Dictionary<Material, Material>();
            Material Lit(Material by)
            {
                if (lit.TryGetValue(by, out var known)) return known;
                var material = assets.Own(ViewMaterials.Glowing(by, strength));
                material.SetColor("_EmissionColor", by.color.linear * strength);
                return lit[by] = material;
            }
            foreach (var part in GetComponentsInChildren<Renderer>())
                if (part.name == GlowPart)
                    part.sharedMaterial = assets.Own(ViewMaterials.Toon("Board glow", part.sharedMaterial.color, GlowByNight));
                else part.sharedMaterials = Array.ConvertAll(part.sharedMaterials, Lit);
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
