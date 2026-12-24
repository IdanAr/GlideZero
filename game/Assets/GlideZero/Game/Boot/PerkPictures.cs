using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Cameras;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Boot
{
    /// <summary>
    /// The -perks pictures of the showcase: each perk used by riders at speed, by the street rules,
    /// as the race's own cameras A and B see it, and once from near by.
    /// </summary>
    static class PerkPictures
    {
        const float Speed = 20f;
        const int UsedAt = 45;
        const float NearBack = 9f;
        const float NearUp = 4.5f;

        sealed class Scene
        {
            public string Name;
            /// <summary>Metres past the first row of boxes at which the picture is taken.</summary>
            public float At = 45f;
            public ItemType Held;
            /// <summary>Who uses it: 0 is the rider the camera follows.</summary>
            public int[] Users = { 0 };
            /// <summary>How many times further ahead the others are: the ball needs room to fly.</summary>
            public float Apart = 1f;
            /// <summary>Ticks after it is used.</summary>
            public int After;
        }

        static readonly Scene[] Scenes =
        {
            new Scene { Name = "1-box", At = -15f },
            new Scene { Name = "2-shockwave-coming", Held = ItemType.Shockwave, After = 20 },
            new Scene { Name = "3-shockwave", Held = ItemType.Shockwave, After = 38 },
            new Scene { Name = "4-slick", Held = ItemType.Slick, Users = new[] { 1, 2 }, After = 34 },
            new Scene { Name = "5-shield", Held = ItemType.Shield, Users = new[] { 0, 1 }, After = 45 },
            new Scene { Name = "6-boost", Held = ItemType.Boost, Users = new[] { 0, 1 }, After = 40 },
            new Scene { Name = "7-lightning", Held = ItemType.Lightning, Apart = 3f, After = 16 },
            new Scene { Name = "8-lightning-hit", Held = ItemType.Lightning, After = 34 },
        };

        /// <summary>Metres ahead of the first and across: near, beside, and far enough for the ball.</summary>
        static readonly (float ahead, float across)[] Places = { (0f, -1f), (9f, 2.5f), (7f, -3.5f), (30f, 1f) };

        public static IEnumerator Take(GameBootstrap boot, TrackDefinition track, string name, Func<string, IEnumerator> shoot)
        {
            var riders = Showcase.Config(track, 6).Riders;
            boot.Spectate(Showcase.Config(track, 6));
            boot.Chase.SetMode(CameraMode.QuarterView);
            // Until the camera has caught up with a rider at speed.
            while (boot.Runner.Sim.RaceSeconds < 4f) yield return null;
            var cam = Camera.main.transform;
            var high = cam.position - boot.Runner.View(boot.Chase.Target).RoadPoint;
            var highTurn = cam.rotation;
            var highView = Camera.main.fieldOfView;
            boot.Chase.enabled = false;
            boot.Runner.enabled = false;
            for (var i = 0; i < boot.Runner.Sim.RiderCount; i++) boot.Runner.View(i).gameObject.SetActive(false);
            var boxes = track.ItemBoxes.Select(box => box.S).Min();
            // One tick a frame, however long a picture takes to write.
            Time.captureFramerate = SimConstants.TickRate;

            foreach (var scene in Scenes)
                for (var eye = 0; eye < 3; eye++)
                {
                    var stage = new GameObject("Stage").transform;
                    var states = new RiderState[Places.Length];
                    var before = new RiderState[Places.Length];
                    var views = new RiderView[Places.Length];
                    var ticks = UsedAt + scene.After;
                    for (var i = 0; i < Places.Length; i++)
                    {
                        states[i] = RiderState.AtGrid(track, 0);
                        states[i].S = states[i].Progress = boxes + scene.At - ticks * Speed * SimConstants.Dt + Places[i].ahead * scene.Apart;
                        states[i].Lateral = Places[i].across;
                        states[i].Speed = Speed;
                        if (scene.Users.Contains(i)) states[i].HeldItem = scene.Held;
                        var rider = new GameObject("Rider " + i);
                        rider.transform.SetParent(stage, false);
                        views[i] = rider.AddComponent<RiderView>();
                        views[i].Init(track, riders[i], i, track.IsNight);
                    }
                    var rules = TuningSet.For(track.Rules);
                    rules.LightningHitChance = 1f;
                    var holder = new GameObject("RaceEffects");
                    holder.transform.SetParent(stage, false);
                    var effects = holder.AddComponent<RaceEffects>();
                    effects.Init(track, views, track.IsNight, 0, rules);
                    var items = new ItemSystem(track, rules, true);
                    var random = new SimRandom(1);
                    var inputs = new RiderInput[Places.Length];
                    var hits = new List<(ItemHit hit, int rider, int other, ItemType item)>();
                    var order = Enumerable.Range(0, Places.Length).OrderByDescending(i => Places[i].ahead).ToArray();

                    for (var tick = 0; tick <= ticks; tick++)
                    {
                        for (var i = 0; i < states.Length; i++)
                        {
                            before[i] = states[i];
                            inputs[i] = RiderInput.Neutral;
                            inputs[i].UseItem = tick == UsedAt && scene.Users.Contains(i);
                            states[i].S += states[i].Speed * SimConstants.Dt;
                            states[i].Progress = states[i].S;
                            states[i].Lateral += states[i].LateralVelocity * SimConstants.Dt;
                            states[i].Height = track.GroundHeight(0, states[i].S);
                            states[i].StumbleTimer = Mathf.Max(0f, states[i].StumbleTimer - SimConstants.Dt);
                        }
                        hits.Clear();
                        if (scene.Held != ItemType.None) items.Step(states, inputs, order, ref random, SimConstants.Dt, hits);
                        var events = hits.Select(hit => new SimEvent(RaceSimulation.EventFor(hit.hit), hit.rider, hit.other, (int)hit.item)).ToList();
                        effects.OnEvents(events);
                        for (var i = 0; i < views.Length; i++) views[i].Render(in before[i], in states[i], 1f, SimConstants.Dt);
                        effects.Render(items, SimConstants.Dt);

                        var at = views[0].RoadPoint;
                        var forward = views[0].TrackForward;
                        if (eye == 0)
                        {
                            cam.SetPositionAndRotation(at + high, highTurn);
                            Camera.main.fieldOfView = highView;
                        }
                        else
                        {
                            var raised = CameraModes.RaisedChase;
                            cam.position = eye == 1 ? at - forward * raised.Back + Vector3.up * raised.Up : at - forward * NearBack + Vector3.up * NearUp;
                            cam.LookAt(at + forward * (eye == 1 ? raised.LookAhead : 5f));
                            Camera.main.fieldOfView = raised.FovDeg;
                        }
                        yield return null;
                    }
                    yield return shoot($"{name}-{scene.Name}-{(eye == 0 ? "A" : eye == 1 ? "B" : "near")}.png");
                    ViewMaterials.Destroy(stage.gameObject);
                }
            Time.captureFramerate = 0;
        }
    }
}
