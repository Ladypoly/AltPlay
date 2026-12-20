using System;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// The force of the waves. A world cannot read the water back from the graphics chip without making the headset wait. But most of the
    /// swell is one wave on the clock all players share, and that can be worked out: how it runs up the beach was measured in the solver for
    /// each period the board offers, and is written here as a few numbers. Right to about 6 cm. Graphs use plain arithmetic only: an earlier
    /// version looked the water up in a picture, which worked in Unity and not in the app.
    /// </summary>
    public static partial class WorldSetup
    {
        static readonly float[] Periods = { 5, 6.2f, 7.7f, 8.8f, 10 }; // seconds, one for each step of the board

        // Each as a polynomial of the period's step on the board, -2 to 2. Waves in an hour; and how far round the wave is at a place,
        // a + b u + c u^2, with u the distance from z = -12 in steps of 12 m.
        static readonly float[] WavesInHour = { 468, -84.66667f, 30, -1.333333f, -3 },
            RoundA = { -0.940681f, -0.0522174f, 0.0244465f, -0.00334372f, -0.00251459f },
            RoundB = { -0.537791f, 0.10415f, -0.0458971f, 0.00117841f, 0.00544f },
            RoundC = { -0.115591f, 0.0315361f, -0.00919764f, 0.0018759f, 0.00102621f };
        // High waves and a high tide run up the beach faster. Seconds the wave comes later, for the first and second power of the way from
        // z = -18 to -4: always, for each e-fold of the height, for each metre of tide. Fitted to the solver at twelve settings.
        static readonly float[] LateOne = { 0.032f, -0.789f, -6.363f }, LateTwo = { 0.379f, -0.636f, 4.591f };
        const float WaveHigh = 0.15f; // metres above and below the calm sea, with the waves as they were made

        const float CarryIn = 2.8f, CarryOut = 2.2f; // speed of a carried body to that of the water

        static void Pushes()
        {
            Run(new GameObject("Force of the waves"), MomentGraph());

            var player = new GameObject("Waves push this player");
            Run(player, ShoveGraph());
            player.GetComponent<Variables>().declarations.Set("next push", 0f);
            foreach (string name in new[] { "was", "then", "speed", "deep", "flow", "grip", "up", "along" }) player.GetComponent<Variables>().declarations.Set(name, 0f);

            var drift = DriftGraph();
            foreach (var loose in UnityEngine.Object.FindObjectsByType<BS.BSSyncedObject>(FindObjectsSortMode.None))
            {
                if (!loose.GetComponent<Rigidbody>() || loose.name.StartsWith("Sling")) continue;
                Run(loose.gameObject, drift);
                var kept = loose.GetComponent<Variables>().declarations;
                kept.Set("lift", Lift.TryGetValue(loose.name, out float lift) ? lift : 0f);
                kept.Set("next drift", 0f);
                kept.Set("loose", 1f); // 0: someone surfs on it, and the water no longer carries it along
                kept.Set("rights", Lift.ContainsKey(loose.name) && loose.name != "Beach ball" ? 0.5f : 0f);
            }
        }

        // ---------------------------------------------------------------- graphs

        static InvokeMember Call(FlowGraph g, Type type, string name, float x, float y, ValueOutput on, params object[] with)
        {
            var call = Add(g, new InvokeMember(new Member(type, name, Fitting(type, name, with))), x, y);
            on?.ConnectToValid(call.target);
            for (int i = 0; i < with.Length; i++)
                if (with[i] is ValueOutput o) o.ConnectToValid(call.inputParameters[i]);
                else Give(call, i, with[i]);
            return call;
        }

        static ValueOutput Plus(FlowGraph g, ValueOutput a, ValueOutput b, float x, float y)
        {
            var sum = Add(g, new ScalarSum(), x, y);
            a.ConnectToValid(sum.multiInputs[0]);
            b.ConnectToValid(sum.multiInputs[1]);
            return sum.sum;
        }

        static ValueOutput Less(FlowGraph g, ValueOutput a, ValueOutput b, float x, float y)
        {
            var rest = Add(g, new ScalarSubtract(), x, y);
            a.ConnectToValid(rest.minuend);
            b.ConnectToValid(rest.subtrahend);
            return rest.difference;
        }

        static ValueOutput Global(FlowGraph g, string name, float x, float y) => Do(g, typeof(Shader), "GetGlobalFloat", x, y, name);
        static ValueOutput Picture(FlowGraph g, Texture2D flow, float x, float y) => Add(g, new Literal(typeof(Texture2D), flow), x, y).output;

        /// <summary>About every so many seconds. It asks in each frame, as the tools do, so it goes on after the app has put its object away and back.</summary>
        static ControlOutput Often(FlowGraph g, string next, float seconds, float x, float y, (float, float)? between = null)
        {
            var (least, most) = between ?? (0.92f * seconds, 1.08f * seconds);
            ValueOutput Now(float at) => Of(g, typeof(Time), "time", at, y + 260);
            var due = Ask(g, Now(x - 100), true, KeptAs(g, next, x - 100, y + 360), x + 200, y);
            Add(g, new Update(), x, y).trigger.ConnectToValid(due.enter);
            var keep = Keep(g, next, Plus(g, Now(x + 300), Do(g, typeof(UnityEngine.Random), "Range", x + 300, y + 360, least, most), x + 450, y + 260), x + 600, y);
            due.ifTrue.ConnectToValid(keep.assign);
            return keep.assigned;
        }

        static ValueOutput Curve(FlowGraph g, ValueOutput at, float[] by, float x, float y)
        {
            var sum = Sum(g, at, by[^1], by[^2], x, y);
            for (int i = by.Length - 3; i >= 0; i--) sum = Sum(g, Times(g, sum, at, 1, x += 300, y), 1, by[i], x + 120, y);
            return sum;
        }

        /// <summary>For all others: how far on the wave is, and how it bends on its way up the beach.</summary>
        static ScriptGraphAsset MomentGraph()
        {
            var g = new FlowGraph { title = "Force of the waves", summary = "Where in its turn the wave is now." };
            var s = new Steps(g, Add(g, new Update(), -900, 600).trigger, 0);
            ValueOutput Step(float y) => Do(g, typeof(Mathf), "Clamp", -700, y, Do(g, typeof(Mathf), "Round", -850, y, Global(g, "_QWSetPeriod", -1000, y)), -2f, 2f);
            void Tell(string name, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, name);
                value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
            }
            var turns = Do(g, typeof(Mathf), "Round", 900, 1000, Curve(g, Step(1000), WavesInHour, -500, 1000));
            Tell("_QWWaveNow", Do(g, typeof(Mathf), "Repeat", 1300, 1000, Times(g, Times(g, Global(g, "_QWClock", 900, 1150), turns, 1, 1050, 1000), null, 1 / (float)Hour, 1200, 1000), 1f));
            Tell("_QWWaveA", Curve(g, Step(1400), RoundA, -500, 1400));
            Tell("_QWWaveB", Curve(g, Step(1700), RoundB, -500, 1700));
            Tell("_QWWaveC", Curve(g, Step(2000), RoundC, -500, 2000));
            ValueOutput Late(float[] by, float y) => Times(g, Times(g, Plus(g, Sum(g, Do(g, typeof(Mathf), "Log", 600, y, Do(g, typeof(Mathf), "Max", 500, y, High(g, -300, y), 0.25f)), by[1], by[0], 700, y),
                Times(g, Global(g, "_QWSetTide", 500, y + 300), null, 0.1f * by[2], 700, y + 300), 900, y), turns, 1, 1100, y), null, 1 / (float)Hour, 1200, y);
            Tell("_QWWaveD", Late(LateOne, 2400));
            Tell("_QWWaveE", Late(LateTwo, 3000));
            return SaveGraph("Wave moment", g);
        }

        /// <summary>-1 to 1: where in its turn the wave is at this z. 1 is its crest, where the water also runs fastest up the beach.</summary>
        static ValueOutput Wave(FlowGraph g, ValueOutput z, float x, float y)
        {
            ValueOutput U(float at) => Sum(g, Do(g, typeof(Mathf), "Clamp", x, at, z, -30f, 0f), 1 / 12f, 1, x + 150, at);
            var bend = Plus(g, Global(g, "_QWWaveB", x, y + 200), Times(g, U(y + 300), Global(g, "_QWWaveC", x, y + 400), 1, x + 350, y + 300), x + 500, y + 200);
            var turn = Plus(g, Plus(g, Global(g, "_QWWaveNow", x, y), Global(g, "_QWWaveA", x, y + 100), x + 300, y), Times(g, U(y + 500), bend, 1, x + 650, y + 200), x + 800, y);
            var way = Do(g, typeof(Mathf), "InverseLerp", x, y + 700, -18f, -4f, z);
            var late = Times(g, way, Plus(g, Global(g, "_QWWaveD", x + 300, y + 700), Times(g, way, Global(g, "_QWWaveE", x + 300, y + 800), 1, x + 500, y + 800), x + 650, y + 700), 1, x + 800, y + 700);
            return Do(g, typeof(Mathf), "Cos", x + 1050, y, Times(g, Less(g, turn, late, x + 900, y), null, 2 * Mathf.PI, x + 950, y));
        }

        /// <summary>How high the waves are set: 1 is the sea as it was made. The same as SEA_WAVES in SeaSet.hlsl.</summary>
        static ValueOutput High(FlowGraph g, float x, float y)
        {
            var more = Do(g, typeof(Mathf), "Max", x + 150, y + 80, Global(g, "_QWSetWaves", x, y + 80), 0f);
            var set = Plus(g, Sum(g, Global(g, "_QWSetWaves", x, y), 0.25f, 1, x + 200, y), Times(g, more, null, 0.25f, x + 250, y + 80), x + 380, y);
            return Do(g, typeof(Mathf), "Min", x + 650, y, Times(g, Do(g, typeof(Mathf), "Max", x + 450, y, set, 0f), Sum(g, Storm(g, x, y - 100), 0.5f, 1, x + 400, y - 100), 1, x + 550, y), 4f);
        }

        /// <summary>Level of the water above the world's zero, at a place whose wave is known. Towards dry land the wave runs out.</summary>
        static ValueOutput Level(FlowGraph g, ValueOutput wave, ValueOutput z, float x, float y) => Plus(g,
            Times(g, Times(g, Times(g, wave, Do(g, typeof(Mathf), "InverseLerp", x, y, 1f, -8f, z), 1, x + 200, y), High(g, x, y + 200), 1, x + 700, y), null, WaveHigh, x + 800, y),
            Times(g, Global(g, "_QWSetTide", x, y + 400), null, 0.1f, x + 200, y + 400), x + 900, y);

        /// <summary>How fast the water runs up the beach, m/s: faster the shallower it is.</summary>
        static ValueOutput Rush(FlowGraph g, ValueOutput wave, ValueOutput z, float x, float y) =>
            Times(g, Times(g, wave, Sum(g, Do(g, typeof(Mathf), "InverseLerp", x, y + 100, -18f, -6f, z), 0.38f, 0.34f, x + 200, y + 100), 1, x + 400, y), High(g, x, y + 300), 1, x + 750, y);

        /// <summary>
        /// The sea carries whoever stands in it, smoothly, all the while it runs: in with a crest, less strongly out again. A body that
        /// stands holds its place against any push along the ground, so the water takes nearly all its weight first, as real water does.
        /// How hard is worked out twenty times a second; the push itself goes on in each step of the physics, or it would jerk.
        /// </summary>
        static ScriptGraphAsset ShoveGraph()
        {
            var g = new FlowGraph { title = "Waves push this player", summary = "Carries this player along as the waves run in and out." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            var s = new Steps(g, Often(g, "next push", 0.05f, -1500, 600), 0);
            void Hold(string name, ValueOutput value) { var keep = Keep(g, name, value, s.x, 600); s.Next(keep.assign, keep.assigned); s.x += 500; }

            // Their own speed along the beach.
            var gone = Do(g, typeof(Mathf), "Max", -200, 1000, Less(g, Now(-500, 1000), KeptAs(g, "then", -500, 1100), -350, 1000), 0.02f);
            var pace = Add(g, new ScalarDivide(), 0, 900);
            Less(g, PlayerAxis(g, "z", -300, 850), KeptAs(g, "was", -500, 900), -150, 850).ConnectToValid(pace.dividend);
            gone.ConnectToValid(pace.divisor);
            Hold("speed", Do(g, typeof(Mathf), "Lerp", 150, 900, KeptAs(g, "speed", -100, 1200), Do(g, typeof(Mathf), "Clamp", 80, 1000, pace.quotient, -6f, 6f), 0.5f));
            Hold("was", PlayerAxis(g, "z", s.x - 100, 850));
            Hold("then", Now(s.x - 100, 850));

            // Feet are 1.6 m below the head. From the knees on the water takes hold; never on a float: it is the float that is pushed.
            s.x += 1200;
            var wave = Wave(g, PlayerAxis(g, "z", s.x - 2600, 1100), s.x - 2400, 1000);
            Hold("deep", Less(g, Level(g, wave, PlayerAxis(g, "z", s.x - 1300, 1500), s.x - 1200, 1000), Sum(g, PlayerAxis(g, "y", s.x - 500, 1800), 1, -1.6f, s.x - 300, 1800), s.x - 100, 1000));
            s.x += 1200;
            Hold("flow", Do(g, typeof(Mathf), "Clamp", s.x - 150, 1200, Rush(g, wave, PlayerAxis(g, "z", s.x - 1300, 1500), s.x - 1100, 1200), -1.6f, 1.6f));
            s.x += 600;
            var holds = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 900, 0.25f, 0.5f, KeptAs(g, "deep", s.x - 600, 900)),
                Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 1100, 0.05f, 0.15f, Do(g, typeof(Mathf), "Abs", s.x - 500, 1100, KeptAs(g, "flow", s.x - 700, 1100))), 1, s.x - 250, 900);
            Hold("grip", Times(g, holds, Do(g, typeof(Mathf), "Clamp01", s.x - 300, 1400, Times(g, Do(g, typeof(Mathf), "Abs", s.x - 520, 1400, Less(g, Now(s.x - 800, 1400), Global(g, "_QWRides", s.x - 800, 1500), s.x - 600, 1400)), null, 2, s.x - 450, 1400)), 1, s.x - 120, 900));
            // Up to a little less than their weight; more only while the water stands over their head.
            // Feet on the ground hold against any push: whoever the water shoves but does not move is lifted a little, until they go along.
            var stuck = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 700, 1600, 0.5f, 0.1f, Do(g, typeof(Mathf), "Abs", s.x - 850, 1600, KeptAs(g, "speed", s.x - 1000, 1600))),
                Do(g, typeof(Mathf), "InverseLerp", s.x - 700, 1800, 0.5f, 2.5f, Do(g, typeof(Mathf), "Abs", s.x - 850, 1800, KeptAs(g, "along", s.x - 1000, 1800))), 1.4f, s.x - 550, 1600);
            Hold("up", Times(g, Plus(g, Sum(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 900, 1.5f, 1.9f, KeptAs(g, "deep", s.x - 600, 900)), 1.6f, 9.6f, s.x - 250, 900), stuck, s.x - 170, 900),
                Do(g, typeof(Mathf), "Clamp01", s.x - 250, 1200, Times(g, KeptAs(g, "grip", s.x - 600, 1200), null, 4, s.x - 400, 1200)), 1, s.x - 100, 900));
            // Towards the speed of the water, out again at less of it.
            var wish = Less(g, Do(g, typeof(Mathf), "Max", s.x - 500, 900, Times(g, KeptAs(g, "flow", s.x - 900, 900), null, CarryIn, s.x - 700, 900), Times(g, KeptAs(g, "flow", s.x - 900, 1100), null, CarryOut, s.x - 700, 1100)), KeptAs(g, "speed", s.x - 600, 1300), s.x - 350, 900);
            Hold("along", Times(g, Do(g, typeof(Mathf), "Clamp", s.x - 200, 900, Times(g, wish, null, 3, s.x - 280, 900), -5f, 7f), KeptAs(g, "grip", s.x - 300, 1300), 1, s.x - 100, 900));

            var held = Ask(g, KeptAs(g, "grip", -300, 2400), true, 0.02f, 0, 2200);
            Add(g, new FixedUpdate(), -600, 2200).trigger.ConnectToValid(held.enter);
            var push = Triple(g, 300, 2200);
            Give(push, 0, 0f);
            KeptAs(g, "up", 100, 2400).ConnectToValid(push.inputParameters[1]);
            KeptAs(g, "along", 100, 2500).ConnectToValid(push.inputParameters[2]);
            held.ifTrue.ConnectToValid(push.enter);
            var go = Add(g, new AddPlayerForce(), 600, 2200);
            push.result.ConnectToValid(go.force);
            go.forceMode.SetDefaultValue(ForceMode.Acceleration);
            push.exit.ConnectToValid(go.inputTrigger);
            return SaveGraph("Waves push players", g);
        }

        /// <summary>
        /// A loose thing in the sea swims and goes with the water. Only where this player moves it: for all others it is kinematic and follows.
        /// In a hand it pulls a little, as much as water would.
        /// </summary>
        static ScriptGraphAsset DriftGraph()
        {
            var g = new FlowGraph { title = "Drifts in the waves", summary = "Lets a loose thing swim and drift." };
            Type body = typeof(Rigidbody);
            ValueOutput Place(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), "position", x, y));
            ValueOutput Speed(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, body, "linearVelocity", x, y));
            SetMember Weight(bool on, float x, float y)
            {
                var set = Add(g, new SetMember(new Member(body, "useGravity")), x, y);
                set.valueInputs[set.input.key].SetDefaultValue(on);
                return set;
            }
            var still = AskWhether(g, Of(g, body, "isKinematic", -500, 800), -300, 600);
            Often(g, "next drift", Tick, -1200, 600).ConnectToValid(still.enter);
            var low = Ask(g, Place("y", -450, 950), false, 2f, 0, 600);
            still.ifFalse.ConnectToValid(low.enter);
            var s = new Steps(g, low.ifTrue, 600);
            var heavy = Weight(true, 300, 300);
            low.ifFalse.ConnectToValid(heavy.assign);
            var wave = Wave(g, Place("z", 0, 1000), 300, 1000);
            // How far it is under water. The ground holds it up by itself, so nothing has to be known about that.
            var under = Keep(g, "under", Less(g, Plus(g, Level(g, wave, Place("z", 1300, 1200), 1500, 1000), KeptAs(g, "lift", 2300, 1300), 2500, 1000), Place("y", 2400, 1450), 2750, 1000), 2900, 600);
            s.Next(under.assign, under.assigned);
            s.x = 3200;
            var wet = Ask(g, KeptAs(g, "under", s.x - 300, 900), true, -0.06f, s.x, 600);
            s.Next(wet.enter, wet.ifTrue);
            wet.ifFalse.ConnectToValid(heavy.assign);
            var light = Weight(false, s.x, 600);
            s.Next(light.assign, light.assigned);
            s.x += 1300;
            ValueOutput Towards(ValueOutput wish, string axis, float part, float y) => Times(g, wish == null ? Speed(axis, s.x - 600, y + 150) : Less(g, wish, Speed(axis, s.x - 600, y + 150), s.x - 200, y), null, wish == null ? -part : part, s.x - 50, y);
            var push = Triple(g, s.x + 200, 600);
            Times(g, Towards(null, "x", 0.12f, 1000), KeptAs(g, "loose", s.x - 50, 1150), 1, s.x + 80, 1000).ConnectToValid(push.inputParameters[0]);
            // Its middle stays a little under the surface.
            Towards(Do(g, typeof(Mathf), "Clamp", s.x - 300, 1400, Sum(g, KeptAs(g, "under", s.x - 600, 1400), 4, -0.12f, s.x - 450, 1400), -1.5f, 1.5f), "y", 0.35f, 1400).ConnectToValid(push.inputParameters[1]);
            Times(g, Towards(Rush(g, wave, Place("z", s.x - 1500, 1900), s.x - 1300, 1800), "z", 0.3f, 1800), KeptAs(g, "loose", s.x - 50, 1950), 1, s.x + 80, 1800).ConnectToValid(push.inputParameters[2]);
            s.Next(push.enter, push.exit);
            s.x += 200;
            var go = Call(g, body, "AddForce", s.x, 600, null, push.result, ForceMode.VelocityChange);
            s.Next(go.enter, go.exit);
            // What floats flat turns its top up again, however it fell in.
            s.x += 600;
            var rights = Triple(g, s.x - 350, 900);
            Give(rights, 0, 0f);
            KeptAs(g, "rights", s.x - 550, 900).ConnectToValid(rights.inputParameters[1]);
            Give(rights, 2, 0f);
            s.Next(rights.enter, rights.exit);
            var turn = Call(g, body, "AddTorque", s.x, 600, null, Do(g, typeof(Vector3), "Cross", s.x - 150, 1100, Of(g, typeof(Transform), "up", s.x - 350, 1100), rights.result), ForceMode.VelocityChange);
            s.Next(turn.enter, turn.exit);
            return SaveGraph("Drifts in the waves", g);
        }
    }
}
