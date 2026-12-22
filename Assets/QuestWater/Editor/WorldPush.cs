using System;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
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
        // Turns of the main wave for each metre on the open sea, as a polynomial of the same step; where it begins and which way it goes: SwellConst.hlsl.
        static readonly float[] TurnsAMetre = { 0.0286703f, -0.0054552f, 0.0020421f, -0.0001309f, -0.0001896f };
        static readonly Vector2 SwellWay = new(0.159318f, 0.987227f);
        // High waves and a high tide run up the beach faster. Seconds the wave comes later, for the first and second power of the way from
        // z = -18 to -4: always, for each e-fold of the height, for each metre of tide. Fitted to the solver at twelve settings.
        static readonly float[] LateOne = { 0.032f, -0.789f, -6.363f }, LateTwo = { 0.379f, -0.636f, 4.591f };
        const float WaveHigh = 0.172f; // metres above and below the calm sea, with the waves as they were made

        // The push: metres a second at its strongest, at the usual height of the waves.
        const float PushFast = 2f, BeltHigh = 0.1f, BeltOver = 0.02f;
        // Where in its turn the wave is as its front arrives, measured in the solver: at the usual height, and later for each step higher.
        const float FrontTurn = -0.2f, FrontLater = 0.0125f;
        // The solver takes at most so long a step in each frame (Begin() in WaterWorld.shader). Below 72 frames a second its waves are slower
        // than the clock, and on their way from the rim they fall behind. Measured at 36, 50 and 80: by a little more than the time lost.
        const float SolverStep = 0.013956f, LagMore = 1.27f;
        // Walking, as the app has it on land, and up to the chest in water.
        const float LandSpeed = 3.25f, LandGain = 4.6f, WadeSpeed = 1.75f, WadeGain = 2.4f;

        static readonly Vector3 BeltAway = new(0, -20, -14);

        static void Pushes()
        {
            var moment = new GameObject("Force of the waves");
            Run(moment, MomentGraph());
            Vars(moment).Set("rate", 1f);
            Vars(moment).Set("turns", WavesInHour[0]);

            var player = new GameObject("Waves push this player");
            Run(player, BeltGraph());
            player.GetComponent<Variables>().declarations.Set("next push", 0f);
            foreach (string name in new[] { "wish", "speed", "away", "deep" }) player.GetComponent<Variables>().declarations.Set(name, 0f);
            player.GetComponent<Variables>().declarations.Set("walk", LandSpeed);
            player.AddComponent<BS.BSPlayerPhysics>();
            string rough = Folder + "/Belt.physicMaterial";
            var skin = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(rough);
            if (!skin) AssetDatabase.CreateAsset(skin = new PhysicsMaterial("Belt"), rough);
            skin.dynamicFriction = skin.staticFriction = 1;
            EditorUtility.SetDirty(skin);
            foreach (string old in new[] { "Sea floor", "Smooth" }) AssetDatabase.DeleteAsset($"{Folder}/{old}.physicMaterial");
            var belt = new GameObject("Wave belt") { layer = 21 };
            belt.transform.position = BeltAway;
            var shape = belt.AddComponent<BoxCollider>();
            shape.size = new Vector3(0.9f, BeltHigh, 0.9f);
            shape.sharedMaterial = skin;
            var mover = belt.AddComponent<Rigidbody>();
            mover.isKinematic = true;
            mover.useGravity = false;
            mover.interpolation = RigidbodyInterpolation.None;
            player.GetComponent<Variables>().declarations.Set("belt", mover);

            var drift = DriftGraph();
            foreach (var loose in UnityEngine.Object.FindObjectsByType<BS.BSSyncedObject>(FindObjectsSortMode.None))
            {
                if (!loose.GetComponent<Rigidbody>() || loose.name.StartsWith("Sling") || loose.name.StartsWith("Ice sled")) continue;
                Run(loose.gameObject, drift);
                var kept = loose.GetComponent<Variables>().declarations;
                kept.Set("lift", Lift.TryGetValue(loose.name, out float lift) ? lift : 0f);
                kept.Set("rest", Tick);
                foreach (string name in new[] { "rises", "level", "level at" }) kept.Set(name, 0f);
                kept.Set("loose", 1f); // 0: someone surfs on it, and the water no longer carries it along
                // What can be ridden goes out on the open sea, see SwellGraph.
                foreach (string name in new[] { "_QWSwellOpen", "_QWSwellUnder", "_QWSwellSlope", "_QWWaveSlope", "next swell" }) kept.Set(name, 0f);
                foreach (string name in new[] { "borne", "iced", "own", "own surge" }) kept.Set(name, 0f);
                if (loose.GetComponentInChildren<BS.BSSeat>())
                {
                    Run(loose.gameObject, SwellGraph(loose.name.StartsWith("Surfboard")));
                    RidesTheWave(loose.gameObject, loose.name.StartsWith("Surfboard"));
                    RidesTheIce(loose.gameObject, loose.name.StartsWith("Surfboard"));
                }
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

        /// <summary>
        /// About every so many seconds. It goes on after the app has put its object away and back. The clock is a node of its own, as it runs in every
        /// frame. kept: the time comes from the variable instead, which others may set as well. slower: seconds until the next time, read each time.
        /// </summary>
        static ControlOutput Often(FlowGraph g, string next, float seconds, float x, float y, (float, float)? between = null, bool kept = false, ValueOutput slower = null)
        {
            var (least, most) = between ?? (0.92f * seconds, 1.08f * seconds);
            ValueOutput Any(float at) => Do(g, typeof(UnityEngine.Random), "Range", at, y + 360, least, most);
            var update = Add(g, new Update(), x, y).trigger;
            if (!kept)
            {
                var clock = Add(g, new Cooldown(), x + 200, y);
                (slower ?? Any(x)).ConnectToValid(clock.duration);
                update.ConnectToValid(clock.enter);
                return clock.exitReady;
            }
            ValueOutput Now(float at) => Of(g, typeof(Time), "time", at, y + 260);
            var due = Ask(g, Now(x - 100), true, KeptAs(g, next, x - 100, y + 360), x + 200, y);
            update.ConnectToValid(due.enter);
            var keep = Keep(g, next, Plus(g, Now(x + 300), Any(x + 300), x + 450, y + 260), x + 600, y);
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
            // What only the sea board and the weather change, ten times a second.
            var s = new Steps(g, Often(g, "next moment", 0.1f, -1500, 600), 0);
            ValueOutput Step(float y) => Do(g, typeof(Mathf), "Clamp", -700, y, Do(g, typeof(Mathf), "Round", -850, y, Global(g, "_QWSetPeriod", -1000, y)), -2f, 2f);
            void Tell(string name, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, name);
                value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
            }
            var turns = Do(g, typeof(Mathf), "Round", 900, 1000, Curve(g, Step(1000), WavesInHour, -500, 1000));
            Tell("_QWHigh", HighNow(g, s.x - 1500, 500));
            var turned = Keep(g, "turns", turns, s.x, 600);
            s.Next(turned.assign, turned.assigned);
            Tell("_QWWaveA", Curve(g, Step(1400), RoundA, -500, 1400));
            Tell("_QWWaveB", Curve(g, Step(1700), RoundB, -500, 1700));
            Tell("_QWWaveC", Curve(g, Step(2000), RoundC, -500, 2000));
            Tell("_QWSwellK", Curve(g, Step(2200), TurnsAMetre, -500, 2200));
            ValueOutput Late(float[] by, float y) => Times(g, Times(g, Plus(g, Sum(g, Do(g, typeof(Mathf), "Log", 600, y, Do(g, typeof(Mathf), "Max", 500, y, High(g, -300, y), 0.25f)), by[1], by[0], 700, y),
                Times(g, Global(g, "_QWSetTide", 500, y + 300), null, 0.1f * by[2], 700, y + 300), 900, y), turns, 1, 1100, y), null, 1 / (float)Hour, 1200, y);
            Tell("_QWWaveD", Late(LateOne, 2400));
            Tell("_QWWaveE", Late(LateTwo, 3000));
            TellTube(g, Tell, 600, 3900);
            // Its turn at the rim, and how much longer than by the clock it is under way from there, over the last few seconds.
            var bends = Plus(g, Global(g, "_QWWaveB", 2600, 3400), Times(g, Global(g, "_QWWaveC", 2600, 3500), null, -1.5f, 2750, 3500), 2900, 3400);
            Tell("_QWWaveRim", Plus(g, Global(g, "_QWWaveA", 2900, 3300), Times(g, bends, null, -1.5f, 3050, 3400), 3200, 3300));
            // And in every frame.
            s = new Steps(g, Add(g, new Update(), 3300, -600).trigger, 3600);
            Tell("_QWWaveNow", Do(g, typeof(Mathf), "Repeat", 3500, -400, Times(g, Times(g, Global(g, "_QWClock", 3100, -300), KeptAs(g, "turns", 3100, -200), 1, 3250, -400), null, 1 / (float)Hour, 3400, -400), 1f));
            s.x += 600;
            ValueOutput Frame(float x, float y) => Do(g, typeof(Mathf), "Max", x + 150, y, Of(g, typeof(Time), "deltaTime", x, y), 0.001f);
            ValueOutput Ratio(object over, ValueOutput under, float x, float y)
            {
                var part = Add(g, new ScalarDivide(), x, y);
                if (over is ValueOutput o) o.ConnectToValid(part.dividend); else part.dividend.SetDefaultValue(over);
                under.ConnectToValid(part.divisor);
                return part.quotient;
            }
            var keeps = Keep(g, "rate", Do(g, typeof(Mathf), "Lerp", s.x - 100, 3700, KeptAs(g, "rate", s.x - 400, 3700),
                Do(g, typeof(Mathf), "Min", s.x - 250, 3800, Ratio(SolverStep, Frame(s.x - 700, 3800), s.x - 450, 3800), 1f), Times(g, Frame(s.x - 700, 4000), null, 0.2f, s.x - 300, 4000)), s.x, 600);
            s.Next(keeps.assign, keeps.assigned);
            s.x += 400;
            Tell("_QWWaveLag", Sum(g, Ratio(1f, Do(g, typeof(Mathf), "Max", s.x - 400, 3700, KeptAs(g, "rate", s.x - 600, 3700), 0.2f), s.x - 250, 3700), LagMore, -LagMore, s.x - 100, 3700));
            return SaveGraph("Wave moment", g);
        }

        /// <summary>-1 to 1: where in its turn the wave is at this z. 1 is its crest, where the water also runs fastest up the beach.</summary>
        static ValueOutput Wave(FlowGraph g, ValueOutput z, float x, float y) => Do(g, typeof(Mathf), "Cos", x + 1050, y, Times(g, Turn(g, z, x, y), null, 2 * Mathf.PI, x + 950, y));

        /// <summary>
        /// The same for how high the water stands: its front comes up steeply within a quarter of the turn, a little ahead of the crest above, and
        /// its back runs out over the rest. Measured in the solver.
        /// </summary>
        static ValueOutput Rolls(FlowGraph g, ValueOutput z, float x, float y)
        {
            var part = Do(g, typeof(Mathf), "Repeat", x + 950, y, Sum(g, Turn(g, z, x, y), 1, 0.37f, x + 850, y), 1f);
            var way = Plus(g, Do(g, typeof(Mathf), "Min", x + 1100, y, Times(g, part, null, 1 / 0.23f, x + 1050, y), 1f), Do(g, typeof(Mathf), "Max", x + 1100, y + 100, Sum(g, part, 1 / 0.77f, -0.23f / 0.77f, x + 1050, y + 100), 0f), x + 1150, y);
            return Do(g, typeof(Mathf), "Cos", x + 1200, y, Sum(g, way, Mathf.PI, Mathf.PI, x + 1180, y));
        }

        /// <summary>The same in turns, a whole number at the crest.</summary>
        static ValueOutput Turn(FlowGraph g, ValueOutput z, float x, float y)
        {
            ValueOutput U(float at) => Sum(g, Do(g, typeof(Mathf), "Clamp", x, at, z, -30f, 0f), 1 / 12f, 1, x + 150, at);
            var bend = Plus(g, Global(g, "_QWWaveB", x, y + 200), Times(g, U(y + 300), Global(g, "_QWWaveC", x, y + 400), 1, x + 350, y + 300), x + 500, y + 200);
            var turn = Plus(g, Global(g, "_QWWaveA", x, y + 100), Times(g, U(y + 500), bend, 1, x + 650, y + 200), x + 800, y);
            var way = Do(g, typeof(Mathf), "InverseLerp", x, y + 700, -18f, -4f, z);
            var late = Times(g, way, Plus(g, Global(g, "_QWWaveD", x + 300, y + 700), Times(g, way, Global(g, "_QWWaveE", x + 300, y + 800), 1, x + 500, y + 800), x + 650, y + 700), 1, x + 800, y + 700);
            // now + way up the beach + what the solver fell behind on that way
            var up = Less(g, turn, late, x + 900, y);
            return Plus(g, Global(g, "_QWWaveNow", x, y), Plus(g, up, Times(g, Less(g, up, Global(g, "_QWWaveRim", x + 800, y + 300), x + 1000, y + 300), Global(g, "_QWWaveLag", x + 800, y + 400), 1, x + 1100, y + 300), x + 1200, y), x + 1300, y);
        }

        /// <summary>How high the waves are set: 1 is the sea as it was made. The same as SEA_WAVES in SeaSet.hlsl; worked out in Wave moment for all.</summary>
        static ValueOutput High(FlowGraph g, float x, float y) => Global(g, "_QWHigh", x, y);
        static ValueOutput HighNow(FlowGraph g, float x, float y)
        {
            var more = Do(g, typeof(Mathf), "Max", x + 150, y + 80, Global(g, "_QWSetWaves", x, y + 80), 0f);
            var set = Plus(g, Sum(g, Global(g, "_QWSetWaves", x, y), 0.25f, 1, x + 200, y), Times(g, more, null, 0.25f, x + 250, y + 80), x + 380, y);
            return Do(g, typeof(Mathf), "Min", x + 650, y, Times(g, Do(g, typeof(Mathf), "Max", x + 450, y, set, 0f), Sum(g, Storm(g, x, y - 100), 0.5f, 1, x + 400, y - 100), 1, x + 550, y), 4f);
        }

        /// <summary>Level of the water above the world's zero, at a place whose wave is known. Towards dry land the wave runs out.</summary>
        static ValueOutput Level(FlowGraph g, ValueOutput wave, ValueOutput z, float x, float y) => Plus(g,
            Times(g, Times(g, Times(g, wave, Do(g, typeof(Mathf), "InverseLerp", x, y, 1f, -8f, z), 1, x + 200, y), Do(g, typeof(Mathf), "Sqrt", x + 150, y + 200, High(g, x, y + 200)), 1, x + 700, y), null, WaveHigh, x + 800, y),
            Times(g, Global(g, "_QWSetTide", x, y + 400), null, 0.1f, x + 200, y + 400), x + 900, y);

        /// <summary>How fast the water runs up the beach, m/s: faster the shallower it is.</summary>
        static ValueOutput Rush(FlowGraph g, ValueOutput wave, ValueOutput z, float x, float y) =>
            Times(g, Times(g, wave, Sum(g, Do(g, typeof(Mathf), "InverseLerp", x, y + 100, -18f, -6f, z), 0.38f, 0.34f, x + 200, y + 100), 1, x + 400, y), High(g, x, y + 300), 1, x + 750, y);

        /// <summary>1 out where the waves shove, 0 from a line along the beach on, about a metre behind the boulders; a high tide moves it up the beach.</summary>
        static ValueOutput Offshore(FlowGraph g, float x, float y)
        {
            var side = Sum(g, PlayerAxis(g, "x", x - 900, y), 1, -2, x - 750, y);
            var line = Plus(g, Sum(g, Do(g, typeof(Mathf), "Min", x - 450, y, Times(g, side, side, 1, x - 600, y), 150f), 0.01f, -4.8f, x - 300, y),
                Do(g, typeof(Mathf), "Max", x - 300, y + 200, Global(g, "_QWSetTide", x - 500, y + 200), 0f), x - 150, y);
            return Do(g, typeof(Mathf), "Clamp01", x + 200, y, Less(g, line, PlayerAxis(g, "z", x - 150, y + 300), x, y));
        }

        /// <summary>
        /// 1 where the waves break, 0 on the open sea: about 14 m off the beach, less far at its sides, and further out the higher the waves
        /// are. Measured in the solver, at the usual height and at the highest. further: metres added to that.
        /// </summary>
        static ValueOutput InSurf(FlowGraph g, ValueOutput px, ValueOutput pz, float further, float x, float y)
        {
            var side = Sum(g, px, 1, 1, x, y);
            var line = Plus(g, Sum(g, Times(g, side, side, 1, x + 150, y), 0.009f, -14 - further, x + 300, y),
                Times(g, Do(g, typeof(Mathf), "Min", x + 800, y + 200, High(g, x, y + 200), 3f), null, -1, x + 950, y + 200), x + 1100, y);
            return Do(g, typeof(Mathf), "Clamp01", x + 1400, y, Times(g, Less(g, pz, line, x + 1200, y), null, 0.4f, x + 1300, y));
        }

        /// <summary>
        /// The waves push whoever stands in them towards the island: softly as the front of one comes near, most just behind it, less and less
        /// until it has passed, and a little back out with the undertow. How far the front is from the player is worked out, see Turn. No force
        /// does it, as feet hold against any push along the ground. So an unseen belt lies under them, a finger above the sand, and carries them
        /// as a moving walkway does. Whoever jumps is off it. The bands of the slings pull at it too. Each device has its own, for its own player.
        /// Water also makes walking slower, the deeper the more.
        /// </summary>
        static ScriptGraphAsset BeltGraph()
        {
            var g = new FlowGraph { title = "Waves push this player", summary = "Moves a belt under the player's feet with each wave, and slows their steps in water." };
            Type body = typeof(Rigidbody);
            void Hold(Steps s, string name, ValueOutput value, float y = 600) { var keep = Keep(g, name, value, s.x, y); s.Next(keep.assign, keep.assigned); s.x += 500; }
            // What they stand on, looked for from about the hips down, below whatever they hold.
            InvokeMember Floor(Steps s, float y)
            {
                var from = Triple(g, s.x, y);
                PlayerAxis(g, "x", s.x - 200, y + 200).ConnectToValid(from.inputParameters[0]);
                Sum(g, PlayerAxis(g, "y", s.x - 300, y + 300), 1, -0.7f, s.x - 150, y + 300).ConnectToValid(from.inputParameters[1]);
                PlayerAxis(g, "z", s.x - 200, y + 400).ConnectToValid(from.inputParameters[2]);
                s.Next(from.enter, from.exit);
                var ray = Add(g, new InvokeMember(new Member(typeof(Physics), "Raycast", new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(float), typeof(int) })), s.x, y);
                from.result.ConnectToValid(ray.inputParameters[0]);
                Give(ray, 1, Vector3.down);
                Give(ray, 3, 4f);
                Give(ray, 4, 1);
                s.Next(ray.enter, ray.exit);
                return ray;
            }

            // ---- how strong now?
            var s = new Steps(g, Often(g, "next push", 0.05f, -1200, 4600), 0);
            var sole = Floor(s, 4600);
            s.x += 400;
            // Metres of water at the feet: the calm sea and some of a wave.
            var wet = AskWhether(g, sole.result, s.x, 4600);
            s.Next(wet.enter, wet.ifTrue);
            var deep = Keep(g, "deep", Less(g, Sum(g, Global(g, "_QWSetTide", s.x - 500, 4900), 0.1f, 0.25f, s.x - 350, 4900),
                Of(g, typeof(Vector3), "y", s.x - 350, 5100, Of(g, typeof(RaycastHit), "point", s.x - 500, 5100, sole.outputParameters[2])), s.x - 200, 4900), s.x, 4600);
            s.Next(deep.assign, deep.assigned);
            var dry = Keep(g, "deep", Plain(g, -1, s.x - 300, 5500), s.x, 5300);
            wet.ifFalse.ConnectToValid(dry.assign);
            s.x += 3000;
            // Turns since the front was here, from a little before it.
            var later = Times(g, Do(g, typeof(Mathf), "Max", 1800, 6400, Sum(g, Global(g, "_QWSetWaves", 1500, 6400), 1, -4, 1650, 6400), 0f), null, FrontLater, 1950, 6400);
            var since = Keep(g, "since", Sum(g, Do(g, typeof(Mathf), "Repeat", 2300, 5800, Sum(g, Less(g, Turn(g, PlayerAxis(g, "z", 600, 5800), 800, 5800), later, 2100, 5800), 1, 0.1f - FrontTurn, 2200, 5800), 1f), 1, -0.1f, 2450, 5800), s.x, 4600);
            s.last = since.assigned;
            // On dry land, with the last push over and the steps as they should be, there is nothing to do.
            var idle = Ask(g, Most(g, 600, 3900, Beyond(g, KeptAs(g, "deep", 300, 3900), 0.079f, 500, 3900), Beyond(g, Do(g, typeof(Mathf), "Abs", 400, 4000, KeptAs(g, "wish", 200, 4000)), 0.001f, 500, 4000),
                Beyond(g, KeptAs(g, "walk", 300, 4100), LandSpeed - 0.11f, 500, 4100, -1000)), true, 0.5f, 1000, 4300);
            deep.assigned.ConnectToValid(idle.enter);
            dry.assigned.ConnectToValid(idle.enter);
            idle.ifTrue.ConnectToValid(since.assign);
            s.x += 1500;
            ValueOutput Ramp(float from, float to, float x, float y) => Do(g, typeof(Mathf), "SmoothStep", x + 200, y, 0f, 1f, Do(g, typeof(Mathf), "InverseLerp", x, y, from, to, KeptAs(g, "since", x - 200, y)));
            var shape = Plus(g, Times(g, Ramp(-0.07f, 0.04f, s.x - 1400, 4900), Ramp(0.38f, 0.04f, s.x - 1400, 5100), 1, s.x - 1000, 4900),
                Times(g, Ramp(0.42f, 0.6f, s.x - 1400, 5300), Ramp(0.93f, 0.8f, s.x - 1400, 5500), -0.28f, s.x - 1000, 5300), s.x - 800, 4900);
            var strong = Times(g, Do(g, typeof(Mathf), "Min", s.x - 900, 5800, Times(g, High(g, s.x - 1700, 5800), null, 0.65f, s.x - 1000, 5800), 2f), Offshore(g, s.x - 1300, 6300), PushFast, s.x - 700, 5800);
            // Less where it is shallow, none outside the surf, for whoever rides something or walks between the walls of the parted sea.
            var here = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 900, 6900, 0.08f, 0.5f, KeptAs(g, "deep", s.x - 1100, 6900)), InSurf(g, PlayerAxis(g, "x", s.x - 3000, 7600), PlayerAxis(g, "z", s.x - 3000, 7900), 0, s.x - 2700, 7600), 1, s.x - 700, 6900);
            var free = Do(g, typeof(Mathf), "InverseLerp", s.x - 700, 7300, 0.4f, 0.6f, Do(g, typeof(Mathf), "Abs", s.x - 850, 7300, Less(g, Of(g, typeof(Time), "time", s.x - 1200, 7300), Global(g, "_QWRides", s.x - 1200, 7400), s.x - 1000, 7300)));
            Hold(s, "wish", Times(g, Times(g, shape, strong, 1, s.x - 500, 4900), Times(g, here, free, 1, s.x - 500, 6900), 1, s.x - 250, 4900), 4600);

            // ---- steps, in quarters of a metre a second
            s.x += 300;
            ValueOutput Wades(float land, float wade, float x, float y) => Sum(g, Do(g, typeof(Mathf), "InverseLerp", x, y, 0.15f, 1.15f, KeptAs(g, "deep", x - 200, y)), wade - land, land, x + 200, y);
            var walk = Keep(g, "walks", Times(g, Do(g, typeof(Mathf), "Round", s.x - 200, 4900, Times(g, Wades(LandSpeed, WadeSpeed, s.x - 800, 4900), null, 4, s.x - 400, 4900)), null, 0.25f, s.x - 100, 4900), s.x, 4600);
            s.Next(walk.assign, walk.assigned);
            s.x += 500;
            var other = Ask(g, Do(g, typeof(Mathf), "Abs", s.x - 250, 4900, Less(g, KeptAs(g, "walks", s.x - 600, 4900), KeptAs(g, "walk", s.x - 600, 5000), s.x - 400, 4900)), true, 0.1f, s.x, 4600);
            s.Next(other.enter, other.ifTrue);
            s.x += 400;
            Hold(s, "walk", KeptAs(g, "walks", s.x - 200, 4900), 4600);
            foreach (var (key, value) in new[] { ("physics_move_speed", KeptAs(g, "walk", s.x, 5000)), ("physics_move_acceleration", Wades(LandGain, WadeGain, s.x + 200, 5300)) })
            {
                var set = Add(g, new SetPlayerPhysics(), s.x, 4600);
                set.key.SetDefaultValue(key);
                value.ConnectToValid(set.value);
                s.Next(set.inputTrigger, set.outputTrigger);
                s.x += 500;
            }

            // ---- the belt
            s = new Steps(g, Add(g, new FixedUpdate(), -1800, 600).trigger, -1300);
            var runs = Ask(g, Most(g, -1500, 900, Beyond(g, Plus(g, Do(g, typeof(Mathf), "Abs", -1900, 900, KeptAs(g, "speed", -2100, 900)), Do(g, typeof(Mathf), "Abs", -1900, 1000, KeptAs(g, "wish", -2100, 1000)), -1750, 900), 0.001f, -1600, 900),
                Sum(g, KeptAs(g, "away", -1900, 1100), -1, 1, -1700, 1100),
                Beyond(g, Plus(g, Do(g, typeof(Mathf), "Abs", -1900, 1200, Global(g, "_QWLeanX", -2100, 1200)), Do(g, typeof(Mathf), "Abs", -1900, 1300, Global(g, "_QWLeanZ", -2100, 1300)), -1750, 1200), 0.001f, -1600, 1200)), true, 0.5f, s.x, 600);
            s.Next(runs.enter, runs.ifTrue);
            s.x = 0;
            Hold(s, "speed", Do(g, typeof(Mathf), "MoveTowards", -100, 900, KeptAs(g, "speed", -400, 900), KeptAs(g, "wish", -400, 1000), Times(g, Of(g, typeof(Time), "fixedDeltaTime", -500, 1100), null, 8, -300, 1100)));
            var towards = Triple(g, s.x, 600); // the middle of the island
            Sum(g, PlayerAxis(g, "x", s.x - 400, 900), -1, 0, s.x - 200, 900).ConnectToValid(towards.inputParameters[0]);
            Give(towards, 1, 0f);
            Sum(g, PlayerAxis(g, "z", s.x - 400, 1100), -1, 12, s.x - 200, 1100).ConnectToValid(towards.inputParameters[2]);
            s.Next(towards.enter, towards.exit);
            var wave = Do(g, typeof(Vector3), "ClampMagnitude", s.x, 1300, towards.result, 1f);
            s.x += 600;
            var all = Triple(g, s.x, 600);
            ValueOutput Pulls(string axis, float y) => Plus(g, Times(g, Of(g, typeof(Vector3), axis, s.x - 400, y, wave), KeptAs(g, "speed", s.x - 400, y + 100), 1, s.x - 250, y), Global(g, "_QWLean" + axis.ToUpper(), s.x - 250, y + 150), s.x - 100, y);
            Pulls("x", 900).ConnectToValid(all.inputParameters[0]);
            Give(all, 1, 0f);
            Pulls("z", 1300).ConnectToValid(all.inputParameters[2]);
            s.Next(all.enter, all.exit);
            s.x += 400;
            var moves = Ask(g, Of(g, typeof(Vector3), "magnitude", s.x - 200, 900, all.result), true, 0.04f, s.x, 600);
            s.Next(moves.enter, moves.ifTrue);
            s.x += 500;
            var ground = Floor(s, 600);
            s.x += 300;
            var stands = AskWhether(g, ground.result, s.x, 600);
            s.Next(stands.enter, stands.ifTrue);
            s.x += 800;
            ValueOutput Hit(string what, float x, float y) => Of(g, typeof(RaycastHit), what, x, y, ground.outputParameters[2]);
            var at = Add(g, new InvokeMember(new Member(typeof(Vector3), "op_Addition", new[] { typeof(Vector3), typeof(Vector3) })), s.x, 600);
            Hit("point", s.x - 300, 900).ConnectToValid(at.inputParameters[0]);
            Do(g, typeof(Vector3), "op_Multiply", s.x - 150, 1100, Hit("normal", s.x - 300, 1100), BeltOver - BeltHigh / 2).ConnectToValid(at.inputParameters[1]);
            s.Next(at.enter, at.exit);
            s.x += 600;
            // It starts as far back as it goes in this step, so it always lies under the feet.
            var along = Do(g, typeof(Vector3), "ProjectOnPlane", s.x - 400, 900, all.result, Hit("normal", s.x - 600, 1000));
            var back = Add(g, new SetMember(new Member(body, "position")), s.x, 600);
            Kept(g, "belt", s.x - 200, 800).ConnectToValid(back.target);
            Do(g, typeof(Vector3), "op_Subtraction", s.x - 100, 1000, at.result, Do(g, typeof(Vector3), "op_Multiply", s.x - 250, 1000, along, Of(g, typeof(Time), "fixedDeltaTime", s.x - 400, 1100))).ConnectToValid(back.input);
            s.Next(back.assign, back.assigned);
            var lies = Add(g, new SetMember(new Member(body, "rotation")), s.x + 200, 600);
            Kept(g, "belt", s.x, 800).ConnectToValid(lies.target);
            Do(g, typeof(Quaternion), "FromToRotation", s.x, 1300, Vector3.up, Hit("normal", s.x - 200, 1300)).ConnectToValid(lies.input);
            s.Next(lies.assign, lies.assigned);
            s.x += 400;
            var go = Call(g, body, "MovePosition", s.x, 600, Kept(g, "belt", s.x - 200, 800), at.result);
            s.Next(go.enter, go.exit);
            Hold(s, "away", Plain(g, 0, s.x - 200, 900));

            var lying = Ask(g, KeptAs(g, "away", 3000, -700), false, 0.5f, 3300, -900);
            moves.ifFalse.ConnectToValid(lying.enter);
            stands.ifFalse.ConnectToValid(lying.enter);
            var off = Add(g, new SetMember(new Member(body, "position")), 3700, -900);
            Kept(g, "belt", 3500, -700).ConnectToValid(off.target);
            Add(g, new Literal(typeof(Vector3), BeltAway), 3500, -600).output.ConnectToValid(off.input);
            lying.ifTrue.ConnectToValid(off.assign);
            off.assigned.ConnectToValid(Keep(g, "away", Plain(g, 1, 3800, -600), 4000, -900).assign);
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
            // What lies on land, or is moved by others, looks only now and then whether that is still so: most things do, most of the time.
            Often(g, "next drift", Tick, -1200, 600, slower: KeptAs(g, "rest", -1300, 800)).ConnectToValid(still.enter);
            // Under a rider it looks as often as the rider steers, in the air as well.
            var rests = Keep(g, "rest", Do(g, typeof(Mathf), "Lerp", 600, 100, SurfTick, Do(g, typeof(UnityEngine.Random), "Range", 500, 100, 0.24f, 0.34f), KeptAs(g, "loose", 450, 250)), 700, 0);
            still.ifTrue.ConnectToValid(rests.assign);
            var low = Ask(g, Less(g, Place("y", -650, 950), Times(g, KeptAs(g, "own surge", -650, 1150), KeptAs(g, "own", -650, 1250), 1, -450, 1150), -250, 950), false, 2f, 0, 600); // on the high water behind the great wave as well
            var borne = Ask(g, Borne(g, -350, 1100), false, 0.5f, -150, 700); // on the great wave or on ice, see WaveRideGraph and IceRideGraph
            still.ifFalse.ConnectToValid(borne.enter);
            borne.ifTrue.ConnectToValid(low.enter);
            var s = new Steps(g, low.ifTrue, 600);
            var heavy = Weight(true, 300, 300);
            low.ifFalse.ConnectToValid(heavy.assign);
            heavy.assigned.ConnectToValid(rests.assign);
            var wave = Wave(g, Place("z", 0, 1000), 300, 1000);
            // How far it is under water. The ground holds it up by itself, so nothing has to be known about that.
            var level = Do(g, typeof(Mathf), "Lerp", 2400, 1000, Level(g, Rolls(g, Place("z", 0, 2600), 300, 2600), Place("z", 1300, 1200), 1500, 1000), KeptAs(g, "_QWSwellUnder", 2100, 1700), KeptAs(g, "_QWSwellOpen", 2100, 1800));
            level = Plus(g, level, Do(g, typeof(Mathf), "Lerp", 2450, 1900, Global(g, "_QWSurge", 2300, 1900), KeptAs(g, "own surge", 2300, 2000), KeptAs(g, "own", 2300, 2100)), 2550, 1100); // the great wave's
            // How fast the water rises under it: who rides up the face of a wave goes up with it, not through it.
            var over = Add(g, new ScalarDivide(), 2700, 1300);
            Less(g, level, KeptAs(g, "level", 2300, 1500), 2550, 1300).ConnectToValid(over.dividend);
            Do(g, typeof(Mathf), "Max", 2550, 1500, Less(g, Of(g, typeof(Time), "time", 2200, 1600), KeptAs(g, "level at", 2200, 1700), 2400, 1600), 0.015f).ConnectToValid(over.divisor);
            foreach (var (name, value) in new[] { ("rises", Do(g, typeof(Mathf), "Clamp", 2800, 1300, over.quotient, 0f, 6f)), ("level", level), ("level at", Of(g, typeof(Time), "time", 2700, 1700)),
                ("under", Less(g, Plus(g, KeptAs(g, "level", 2300, 1200), KeptAs(g, "lift", 2300, 1300), 2500, 1000), Place("y", 2400, 1450), 2750, 1000)) })
            {
                var keep = Keep(g, name, value, s.x, 600);
                s.Next(keep.assign, keep.assigned);
            }
            s.x = 3200;
            var wet = Ask(g, KeptAs(g, "under", s.x - 300, 900), true, -0.06f, s.x, 600);
            s.Next(wet.enter, wet.ifTrue);
            wet.ifFalse.ConnectToValid(heavy.assign);
            var light = Weight(false, s.x, 600);
            s.Next(light.assign, light.assigned);
            var swims = Keep(g, "rest", Do(g, typeof(Mathf), "Lerp", s.x - 200, 800, SurfTick, Tick, KeptAs(g, "loose", s.x - 400, 800)), s.x, 600);
            s.Next(swims.assign, swims.assigned);
            s.x += 1300;
            ValueOutput Towards(ValueOutput wish, string axis, float part, float y) => Times(g, wish == null ? Speed(axis, s.x - 600, y + 150) : Less(g, wish, Speed(axis, s.x - 600, y + 150), s.x - 200, y), null, wish == null ? -part : part, s.x - 50, y);
            var push = Triple(g, s.x + 200, 600);
            Times(g, Towards(null, "x", 0.12f, 1000), KeptAs(g, "loose", s.x - 50, 1150), 1, s.x + 80, 1000).ConnectToValid(push.inputParameters[0]);
            // Its middle stays a little under the surface.
            // The deeper a rider plunges, the harder it comes up again.
            // Under a rider it is pulled down no harder than it would fall: over the top of a wave a fast one takes off.
            Do(g, typeof(Mathf), "Max", s.x + 100, 1400, Towards(Plus(g, Do(g, typeof(Mathf), "Clamp", s.x - 300, 1400, Sum(g, KeptAs(g, "under", s.x - 600, 1400), 4, -0.12f, s.x - 450, 1400), -1.5f, Sum(g, KeptAs(g, "loose", s.x - 600, 1300), -4, 5.5f, s.x - 450, 1300)),
                Times(g, KeptAs(g, "rises", s.x - 600, 1550), Sum(g, KeptAs(g, "loose", s.x - 600, 1650), -1, 1, s.x - 450, 1650), 1, s.x - 350, 1550), s.x - 250, 1450), "y", 0.35f, 1400),
                Sum(g, KeptAs(g, "loose", s.x - 100, 1700), -50, -9.8f * SurfTick, s.x + 50, 1700)).ConnectToValid(push.inputParameters[1]);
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
            // A jet of water hits it: it goes to whoever squirts, if nobody holds it, and flies.
            var hit = Add(g, new CustomEvent { argumentCount = 1 }, -500, 3000);
            hit.name.SetDefaultValue("squirted");
            var held = AskWhether(g, Add(g, new HolderId(), -400, 3200).isHeld, -200, 3000);
            hit.trigger.ConnectToValid(held.enter);
            var theirs = AskWhether(g, Of(g, body, "isKinematic", -100, 3200), 100, 3000);
            held.ifFalse.ConnectToValid(theirs.enter);
            theirs.ifTrue.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(BS.BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), 400, 2900).enter);
            theirs.ifFalse.ConnectToValid(Call(g, body, "AddForce", 400, 3200, null, hit.argumentPorts[0], ForceMode.Impulse).enter);
            // The great wave takes along what is not held, and whoever has it brings it home afterwards, if it lies far away.
            foreach (var (what, y) in new[] { ("flung", 4200f), ("home", 5200f) })
            {
                var told = Add(g, new CustomEvent { argumentCount = 1 }, -500, y);
                told.name.SetDefaultValue(what);
                var kept_ = AskWhether(g, Add(g, new HolderId(), -400, y + 200).isHeld, -200, y);
                told.trigger.ConnectToValid(kept_.enter);
                var others = AskWhether(g, Of(g, body, "isKinematic", -100, y + 200), 100, y);
                var ridden = Ask(g, KeptAs(g, "loose", -100, y + 400), true, 0.5f, 0, y - 150); // nor what this player rides
                kept_.ifFalse.ConnectToValid(ridden.enter);
                ridden.ifTrue.ConnectToValid(others.enter);
                if (what == "flung")
                {
                    // Heavy things less, and none like the other.
                    var fling = Do(g, typeof(Vector3), "op_Multiply", 300, y + 300, Do(g, typeof(Vector3), "op_Addition", 150, y + 300, told.argumentPorts[0], Of(g, typeof(UnityEngine.Random), "insideUnitSphere", 0, y + 500)), Do(g, typeof(UnityEngine.Random), "Range", 150, y + 500, 0.5f, 1.2f));
                    others.ifFalse.ConnectToValid(Call(g, body, "AddForce", 500, y, null, fling, ForceMode.VelocityChange).enter);
                    continue;
                }
                var far = Ask(g, Do(g, typeof(Vector3), "Distance", 250, y + 300, Of(g, typeof(Transform), "position", 100, y + 300), Kept(g, "home", 100, y + 400)), true, 14f, 400, y);
                others.ifFalse.ConnectToValid(far.enter);
                var r = new Steps(g, far.ifTrue, 700);
                foreach (var (member, value) in new[] { ("linearVelocity", (object)Vector3.zero), ("angularVelocity", Vector3.zero), ("position", Kept(g, "home", 900, y + 400)), ("rotation", Kept(g, "home turn", 900, y + 500)) })
                {
                    var set = Add(g, new SetMember(new Member(body, member)), r.x, y);
                    if (value is ValueOutput o) o.ConnectToValid(set.input); else set.valueInputs[set.input.key].SetDefaultValue(value);
                    r.Next(set.assign, set.assigned);
                }
            }
            return SaveGraph("Drifts in the waves", g);
        }
    }
}
