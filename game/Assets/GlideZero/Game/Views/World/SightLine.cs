using System.Runtime.CompilerServices;
using GlideZero.Game.Cameras;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>Whether something would stand between a race camera and a rider, wherever that rider is.</summary>
    static class SightLine
    {
        // Camera B: this far back and this far up.
        const float Back = 18f;
        const float Up = 22f;
        // For the camera's own smoothing: nothing at the rider, this much at the camera.
        const float MarginAtCamera = 3f;
        const float Spacing = 2f;
        const float RunMetres = 32f;

        static readonly ConditionalWeakTable<TrackPath, Rider[][]> Known = new ConditionalWeakTable<TrackPath, Rider[][]>();

        readonly struct Rider
        {
            public readonly Vector3 Foot;
            /// <summary>Toward the camera, level, one metre long.</summary>
            public readonly Vector2 Away;

            public Rider(Vector3 foot, Vector2 away)
            {
                Foot = foot;
                Away = away;
            }
        }

        public static bool Blocks(TrackDefinition track, Vector3 position, float radius, float height)
        {
            if (!Known.TryGetValue(track.Main, out var runs)) Known.Add(track.Main, runs = Riders(track));
            var top = position.y + height;
            var reach = Back + MarginAtCamera + radius;
            foreach (var run in runs)
            {
                var from = run[run.Length / 2].Foot;
                var far = reach + RunMetres;
                if (new Vector2(position.x - from.x, position.z - from.z).sqrMagnitude > far * far) continue;
                foreach (var rider in run)
                    if (Blocks(rider, position, radius, top)) return true;
            }
            return false;
        }

        static bool Blocks(Rider rider, Vector3 position, float radius, float top)
        {
            var offset = new Vector2(position.x - rider.Foot.x, position.z - rider.Foot.z);
            var along = Vector2.Dot(offset, rider.Away);
            var margin = MarginAtCamera * Mathf.Clamp01(along / Back);
            var aside = (offset - rider.Away * along).magnitude;
            var room = radius + margin;
            if (aside >= room) return false;

            // Where the line first meets the prop, seen from the rider: it is lowest there.
            var half = Mathf.Sqrt(room * room - aside * aside);
            if (along + half <= 0f || along - half >= Back) return false;
            var first = Mathf.Max(0f, along - half) / Back;
            return top > rider.Foot.y + Up * first;
        }

        /// <summary>
        /// The ground that one metre of height hides from camera A, which looks the same way all race
        /// long: whatever it can't see is hidden on every lap.
        /// </summary>
        public static Vector3 HiddenFromQuarterPerMetreUp(TrackDefinition track)
        {
            var start = SimToUnity.ToUnity(track.Main.Sample(0f).Forward);
            var quarter = CameraModes.QuarterView;
            return new Vector3(start.x, 0f, start.z).normalized * (quarter.Back / quarter.Up);
        }

        /// <summary>Whether something thin, this high, hides any road from camera A.</summary>
        public static bool HidesRoadFromQuarter(RoadMap map, Vector3 hiddenPerMetreUp, Vector3 foot, float height)
        {
            for (var up = 0f; up < height; up += 0.5f)
            {
                var hidden = foot + hiddenPerMetreUp * up;
                if (map.Beyond(hidden.x, hidden.z) < 0f) return true;
            }
            var last = foot + hiddenPerMetreUp * height;
            return map.Beyond(last.x, last.z) < 0f;
        }

        // How much of the road ahead has to be seen, and how finely that is looked at.
        const float AheadMetres = 48f;
        const float AheadSpacing = 8f;
        const float EyeSpacing = 3f;
        const float AheadMargin = 1f;

        /// <summary>From one place of the race camera to some places on the road ahead of it.</summary>
        sealed class Look
        {
            public Vector3 Eye;
            public Vector3[] Seen;
        }

        static readonly ConditionalWeakTable<TrackPath, Look[]> KnownLooks = new ConditionalWeakTable<TrackPath, Look[]>();

        /// <summary>The height in the world up to which something this wide hides none of the road ahead.</summary>
        public static float HighestTop(TrackDefinition track, Vector3 position, float radius)
        {
            if (!KnownLooks.TryGetValue(track.Main, out var looks)) KnownLooks.Add(track.Main, looks = Looks(track));
            var highest = float.MaxValue;
            var room = radius + AheadMargin;
            var reach = Back + AheadMetres + room;
            foreach (var look in looks)
            {
                var awayX = position.x - look.Eye.x;
                var awayZ = position.z - look.Eye.z;
                if (awayX * awayX + awayZ * awayZ > reach * reach) continue;
                foreach (var seen in look.Seen)
                {
                    var wayX = seen.x - look.Eye.x;
                    var wayZ = seen.z - look.Eye.z;
                    var length = Mathf.Sqrt(wayX * wayX + wayZ * wayZ);
                    var along = (awayX * wayX + awayZ * wayZ) / length;
                    var aside = (awayX * wayZ - awayZ * wayX) / length;
                    if (Mathf.Abs(aside) >= room) continue;
                    var half = Mathf.Sqrt(room * room - aside * aside);
                    if (along + half <= 0f || along - half >= length) continue;
                    // The line falls all the way, so it is lowest where it leaves.
                    var last = Mathf.Min(length, along + half) / length;
                    highest = Mathf.Min(highest, Mathf.Lerp(look.Eye.y, seen.y, last));
                }
            }
            return highest;
        }

        static Look[] Looks(TrackDefinition track)
        {
            var path = track.Main;
            var looks = new Look[Mathf.CeilToInt(track.LapLength / EyeSpacing)];
            for (var i = 0; i < looks.Length; i++)
            {
                var from = path.Sample(i * EyeSpacing);
                var seen = new System.Collections.Generic.List<Vector3>();
                for (var ahead = AheadSpacing; ahead <= AheadMetres; ahead += AheadSpacing)
                {
                    var frame = path.Sample(Mathf.Repeat(i * EyeSpacing + ahead, track.LapLength));
                    for (var across = -1; across <= 1; across++)
                        seen.Add(SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * (across * frame.HalfWidth));
                }
                looks[i] = new Look
                {
                    Eye = SimToUnity.ToUnity(from.Position) - SimToUnity.ToUnity(from.Forward) * Back + Vector3.up * Up,
                    Seen = seen.ToArray()
                };
            }
            return looks;
        }

        /// <summary>Riders at the edges and the middle of every road, each looked at from behind and from ahead.</summary>
        static Rider[][] Riders(TrackDefinition track)
        {
            var runs = new System.Collections.Generic.List<Rider[]>();
            var run = new System.Collections.Generic.List<Rider>();
            void Add(TrackPath path)
            {
                var from = 0f;
                for (var s = 0f; s <= path.Length; s += Spacing)
                {
                    if (s - from > RunMetres)
                    {
                        runs.Add(run.ToArray());
                        run.Clear();
                        from = s;
                    }
                    var frame = path.Sample(s);
                    var forward = SimToUnity.ToUnity(frame.Forward);
                    var level = new Vector2(forward.x, forward.z).normalized;
                    for (var across = -1; across <= 1; across++)
                    {
                        var foot = SimToUnity.ToUnity(frame.Position)
                            + SimToUnity.ToUnity(frame.Right) * (across * frame.HalfWidth);
                        run.Add(new Rider(foot, -level));
                        run.Add(new Rider(foot, level));
                    }
                }
                runs.Add(run.ToArray());
                run.Clear();
            }

            Add(track.Main);
            foreach (var shortcut in track.Shortcuts) Add(shortcut.Path);
            return runs.ToArray();
        }
    }
}
