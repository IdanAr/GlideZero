using System.Linq;
using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// Puts the board at the right side of a rider who stands, on its tail with the deck to the
    /// front, and bends their arm so that the hand lies on its edge. Boards differ in size, so
    /// the edge is always at the same place and the board reaches as far out as it is wide.
    /// </summary>
    sealed class BoardHold
    {
        /// <summary>A full-size board would be as tall as a door beside somebody standing.</summary>
        const float Size = 0.8f;
        /// <summary>To the right of the rider's middle, and to the front. The board's size gives the height.</summary>
        const float EdgeRight = 0.455f;
        const float EdgeFront = 0.07f;
        /// <summary>It leans a little out and back. In the rider's own directions: right, up, front.</summary>
        static readonly Vector3 NoseWay = new Vector3(0.03f, 1f, -0.09f);
        static readonly Vector3 DeckWay = new Vector3(-0.12f, 0.1f, 1f);

        static readonly Vector3 HandWay = new Vector3(0.92f, -0.38f, -0.04f).normalized;
        static readonly Vector3 FingerWay = new Vector3(0.90f, -0.42f, -0.12f).normalized;
        static readonly Vector3 ElbowWay = new Vector3(0.6f, -0.1f, -1f);
        /// <summary>From the wrist to the middle of the palm: along the hand, and out of it.</summary>
        const float PalmAlong = 0.078f;
        const float PalmOut = 0.018f;
        /// <summary>How far over the edge the palm lies on the deck.</summary>
        const float OverEdge = 0.012f;
        /// <summary>The forearm takes this share of the hand's turn, so that the wrist isn't wrung.</summary>
        const float ForearmShare = 0.5f;

        readonly Transform _root, _board, _arm, _forearm, _hand, _finger;
        readonly Vector3 _ridePlace;
        readonly Quaternion _rideTurn;
        readonly Vector3 _heldPlace;
        readonly Quaternion _heldTurn;
        readonly Vector3 _wrist;
        readonly Quaternion _handTurn;

        /// <summary>Make it while the rider still has the pose of the model's file.</summary>
        /// <param name="hold">Where a hand holds the board: see ArtLibrary.Hold.</param>
        public BoardHold(Transform root, Transform board, Vector3 hold)
        {
            _root = root;
            _board = board;
            _ridePlace = board.localPosition;
            _rideTurn = board.localRotation;
            var bones = root.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.Single(bone => bone.name.EndsWith(":" + name));
            _arm = Bone("RightArm");
            _forearm = Bone("RightForeArm");
            _hand = Bone("RightHand");
            _finger = Bone("RightHandMiddle4");

            _heldTurn = Quaternion.LookRotation(NoseWay, DeckWay);
            var edge = _heldTurn * (hold * Size);
            _heldPlace = new Vector3(EdgeRight - edge.x, -Lowest(board), EdgeFront - edge.z);

            // Hanging down, the palm is towards the body. On the board it is towards the deck.
            var along = root.InverseTransformPoint(_finger.position) - root.InverseTransformPoint(_hand.position);
            var hanging = Quaternion.LookRotation(along, Vector3.right);
            var deck = _heldTurn * Vector3.up;
            var holding = Quaternion.LookRotation(HandWay, deck);
            _handTurn = holding * Quaternion.Inverse(hanging) * (Quaternion.Inverse(root.rotation) * _hand.rotation);

            var inwards = _heldTurn * Vector3.left;
            var palm = _heldPlace + _heldTurn * (new Vector3(hold.x, 0f, hold.z) * Size) + inwards * OverEdge;
            _wrist = palm - HandWay * PalmAlong + holding * Vector3.up * PalmOut;
        }

        /// <summary>How far below its middle the lowest corner is, once it stands on its tail.</summary>
        float Lowest(Transform board)
        {
            var lowest = 0f;
            foreach (var part in board.GetComponentsInChildren<MeshFilter>())
            {
                var box = part.sharedMesh.bounds;
                for (var corner = 0; corner < 8; corner++)
                {
                    var way = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                    var at = board.InverseTransformPoint(part.transform.TransformPoint(box.center + Vector3.Scale(box.extents, way)));
                    lowest = Mathf.Min(lowest, (_heldTurn * (at * Size)).y);
                }
            }
            return lowest;
        }

        /// <summary>Call once the clips have posed the rider.</summary>
        /// <param name="share">0 leaves the board under the feet, 1 has it at the side.</param>
        public void Apply(float share)
        {
            _board.localPosition = _ridePlace;
            _board.localRotation = _rideTurn;
            _board.localScale = Vector3.one * Mathf.Lerp(1f, Size, share);
            if (share <= 0f) return;
            _board.position = Vector3.Lerp(_board.position, _root.TransformPoint(_heldPlace), share);
            _board.rotation = Quaternion.Slerp(_board.rotation, _root.rotation * _heldTurn, share);

            var arm = _arm.localRotation;
            var forearm = _forearm.localRotation;
            var hand = _hand.localRotation;
            var finger = _finger.localRotation;
            Reach();
            _arm.localRotation = Quaternion.Slerp(arm, _arm.localRotation, share);
            _forearm.localRotation = Quaternion.Slerp(forearm, _forearm.localRotation, share);
            _hand.localRotation = Quaternion.Slerp(hand, _hand.localRotation, share);
            _finger.localRotation = Quaternion.Slerp(finger, _finger.localRotation, share);
        }

        void Reach()
        {
            var shoulder = _arm.position;
            var wrist = _root.TransformPoint(_wrist);
            var upper = Vector3.Distance(shoulder, _forearm.position);
            var lower = Vector3.Distance(_forearm.position, _hand.position);
            var way = wrist - shoulder;
            var far = Mathf.Min(way.magnitude, (upper + lower) * 0.998f);
            way.Normalize();
            var along = (upper * upper - lower * lower + far * far) / (2f * far);
            var aside = Vector3.ProjectOnPlane(_root.TransformDirection(ElbowWay), way).normalized;
            var elbow = shoulder + way * along + aside * Mathf.Sqrt(Mathf.Max(upper * upper - along * along, 0f));

            Point(_arm, _forearm.position, elbow);
            Point(_forearm, _hand.position, shoulder + way * far);
            var turn = _root.rotation * _handTurn;
            Twist(_forearm, _hand.position - _forearm.position, turn * Quaternion.Inverse(_hand.rotation));
            _hand.rotation = turn;
            var straight = _finger.up;
            _finger.rotation = Quaternion.FromToRotation(straight, _root.TransformDirection(FingerWay)) * _finger.rotation;
        }

        static void Point(Transform bone, Vector3 from, Vector3 to) =>
            bone.rotation = Quaternion.FromToRotation(from - bone.position, to - bone.position) * bone.rotation;

        /// <summary>Turns a bone about its own length by a share of what another turn does about it.</summary>
        static void Twist(Transform bone, Vector3 length, Quaternion turn)
        {
            length.Normalize();
            var degrees = 2f * Mathf.Rad2Deg * Mathf.Atan2(Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), length), turn.w);
            bone.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, degrees) * ForearmShare, length) * bone.rotation;
        }
    }
}
