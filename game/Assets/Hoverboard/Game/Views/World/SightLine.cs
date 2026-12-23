using System.Runtime.CompilerServices;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>Whether something would stand between the race camera and a rider, wherever that rider is.</summary>
    static class SightLine
    {
        // Camera B, which the art is judged in: this far back and this far up.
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
