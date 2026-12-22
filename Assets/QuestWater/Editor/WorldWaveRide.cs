using System;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Riding the great wave. Whoever is on the surfboard or in a swim ring when it comes is picked up by its face, turned to the beach and
    /// carried on it over the whole island, down into the sea behind. Sideways they carve along the face; ahead goes down on it, back up to the lip.
    /// The wave is worked out here as Swell.hlsl draws it, so that the float lies on the water one sees.
    /// </summary>
    public static partial class WorldSetup
    {
        const float RideEnds = 34;   // metres along the way of the wave: there it lets go, past the beach
        const float RideCarves = 7;  // metres a second to the side
        const float RideGains = 6.5f; // metres a second, each second, until it is as fast as the wave

        /// <summary>How far before the crest something is; far more than any wave reaches while there is none.</summary>
        static ValueOutput BeforeCrest(FlowGraph g, ValueOutput along, float x, float y)
        {
            var age = Sum(g, Do(g, typeof(Mathf), "Repeat", x, y, Sum(g, Less(g, Global(g, "_QWClock", x - 600, y), Global(g, "_QWTsunami", x - 600, y + 100), x - 400, y), 1, 60, x - 200, y), (float)Hour), 1, -60, x + 150, y);
            var none = Sum(g, Do(g, typeof(Mathf), "InverseLerp", x, y + 300, 0f, 0.5f, Global(g, "_QWTsunami", x - 200, y + 300)), -100000, 100000, x + 150, y + 300);
            return Plus(g, Plus(g, along, Sum(g, age, -WavePace, WaveFrom, x + 300, y), x + 450, y), none, x + 600, y);
        }

        /// <summary>How far along the way of the wave the thing at this place is.</summary>
        static ValueOutput AlongWave(FlowGraph g, Func<string, float, float, ValueOutput> at, float x, float y) =>
            Plus(g, Times(g, at("x", x, y), null, SwellWay.x, x + 350, y), Times(g, at("z", x, y + 150), null, SwellWay.y, x + 350, y + 150), x + 500, y);

        /// <summary>TsunamiRise() in Swell.hlsl.</summary>
        static ValueOutput WaveRises(FlowGraph g, Func<float, float, ValueOutput> along, Func<float, float, ValueOutput> ahead, float x, float y)
        {
            ValueOutput M(string name, float x_, float y_, params object[] with) => Do(g, typeof(Mathf), name, x_, y_, with);
            ValueOutput Step(float from, float to, ValueOutput a, float x_, float y_) => M("SmoothStep", x_ + 150, y_, 0f, 1f, M("InverseLerp", x_, y_, from, to, a));
            ValueOutput High(float y_) => Times(g, Sum(g, Step(-300, -60, along(x - 200, y_), x, y_), 13 * 0.45f, 13 * 0.55f, x + 350, y_), Sum(g, Step(-14, 22, along(x - 200, y_ + 150), x, y_ + 150), -0.58f, 1, x + 350, y_ + 150), 1, x + 550, y_);
            ValueOutput Before(float y_) => M("InverseLerp", x, y_, -0.001f, 0.001f, ahead(x - 200, y_));
            ValueOutput Crest(float y_)
            {
                var wide = Times(g, Sum(g, M("Max", x + 100, y_, Sum(g, along(x - 200, y_), -1, -36, x, y_), 0f), 0.05f, 11, x + 250, y_), Sum(g, Before(y_ + 200), -0.9f, 1.5f, x + 250, y_ + 200), 1, x + 400, y_);
                var part = Add(g, new ScalarDivide(), x + 550, y_);
                ahead(x + 300, y_ + 400).ConnectToValid(part.dividend);
                wide.ConnectToValid(part.divisor);
                var to = M("Clamp", x + 700, y_, part.quotient, -12f, 12f);
                return Times(g, M("Pow", x + 1200, y_, Plus(g, M("Exp", x + 850, y_, to), M("Exp", x + 1000, y_ + 150, Times(g, to, null, -1, x + 850, y_ + 150)), x + 1050, y_), -2f), null, 4, x + 1350, y_);
            }
            var rest = M("Lerp", x + 900, y + 2400, Times(g, High(y + 2400), M("Exp", x + 550, y + 2800, Times(g, ahead(x, y + 2800), null, 1 / 90f, x + 300, y + 2800)), 0.33f, x + 750, y + 2400),
                Times(g, Step(0, 14, ahead(x, y + 3000), x + 200, y + 3000), null, -1.2f, x + 550, y + 3000), Before(y + 3300));
            return M("LerpUnclamped", x + 1600, y, rest, High(y), Crest(y + 1000));
        }

        static void RidesTheWave(GameObject what, bool board)
        {
            Run(what, WaveRideGraph(board));
            foreach (string name in new[] { "next wave ride", "along", "before", "place", "glide", "pace on it", "falls ahead", "up it", "tube aside", "tube part", "tube open", "tube off", "tube high", "tube before", "tube breaks", "tube steep", "tube pull", "tube takes" }) Vars(what).Set(name, 0f);
        }

        static ScriptGraphAsset WaveRideGraph(bool board)
        {
            string title = board ? "Board rides the great wave" : "Ring rides the great wave";
            var g = new FlowGraph { title = title, summary = "The great wave picks up who rides this, and carries them over the island." };
            Type body = typeof(Rigidbody);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput At(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, body, "position", x, y));
            ValueOutput Goes(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, body, "linearVelocity", x, y));
            ValueOutput Forth(float x, float y) => Plus(g, Times(g, Goes("x", x - 500, y), null, SwellWay.x, x - 200, y), Times(g, Goes("z", x - 500, y + 150), null, SwellWay.y, x - 200, y + 150), x, y);
            ValueOutput Runs(float x, float y) => M("InverseLerp", x, y, 0f, 0.5f, Global(g, "_QWTsunami", x - 200, y));

            // Four times a second it only looks whether there is a wave, or somebody on it.
            var s = new Steps(g, Often(g, "next wave ride", SurfTick, -2400, 0, slower: M("Lerp", -2500, 200, 0.25f, SurfTick, M("Max", -2600, 200, Runs(-2800, 200), Sum(g, K("loose", -2900, 400), -1, 1, -2750, 400)))), -1300);
            s = Fork(s, K("iced", s.x - 200, 300), false, 0.5f, 0).yes; // not while it is on ice, see IceRideGraph
            var (wave, calm) = Fork(s, M("Max", s.x - 200, 300, Runs(s.x - 400, 300), K("borne", s.x - 400, 500)), true, 0.5f, 0);
            calm.x += 200;
            var (idle, sails) = Fork(calm, K("loose", calm.x - 200, 7300), true, 0.5f, 7000);
            Holds(idle, "own", 0, 7000);
            if (board) Holds(idle, "_QWWaveSlope", 0, 7000);
            sails.x += 900;
            RidesTheTube(g, sails, board, 9000);
            s = wave;
            s.x += 900;
            Holds(s, "along", AlongWave(g, At, s.x - 700, 300), 0);
            Holds(s, "before", BeforeCrest(g, K("along", s.x - 700, 300), s.x - 800, 900), 0);
            if (board)
            {
                // How steep the wave is under it, for the board that all see lean.
                s.x += 2600;
                ValueOutput Rise(float off, float y) => WaveRises(g, (x, y_) => Sum(g, K("along", x - 150, y_), 1, off, x, y_), (x, y_) => Sum(g, K("before", x - 150, y_), 1, off, x, y_), s.x - 2200, y);
                Holds(s, "_QWWaveSlope", Times(g, Less(g, Rise(0.6f, 2000), Rise(-0.6f, 7000), s.x - 400, 2000), M("InverseLerp", s.x - 400, 1700, -35f, -20f, K("before", s.x - 600, 1700)), 1 / 1.2f, s.x - 200, 2000), 0);
            }
            // Who rides it here, and not who only sees it.
            s.x += 600;
            var kin = AskWhether(g, Of(g, body, "isKinematic", s.x - 200, 300), s.x, 0);
            s.last.ConnectToValid(kin.enter);
            var (empty, mine) = Fork(new Steps(g, kin.ifFalse, s.x + 200), K("loose", s.x + 100, 400), true, 0.5f, 0);
            var others = Joined(g, 3500, new Steps(g, kin.ifTrue, s.x + 200), empty);
            // Outside the solver's water, and wherever the wave still stands, the sea is as high as it is worked out here.
            mine.x += 2600;
            Holds(mine, "own", M("Max", mine.x - 100, 300, K("_QWSwellOpen", mine.x - 400, 300), M("InverseLerp", mine.x - 300, 500, -35f, -20f, K("before", mine.x - 500, 500))), 0);
            Holds(mine, "own surge", WaveRises(g, (x, y) => K("along", x, y), (x, y) => K("before", x, y), mine.x - 2200, 900), 0);

            // ---- does it take hold, or let go?
            mine.x += 600;
            var (rides, waits) = Fork(mine, K("borne", mine.x - 200, 300), true, 0.5f, 0);
            Steps Must(Steps from, ValueOutput a, bool above, float than, float y) => Fork(from, a, above, than, y).yes;
            var takes = Must(Must(Must(waits, K("before", waits.x - 200, 2300), false, 11, 2000), K("before", waits.x + 400, 2300), true, -4, 2000), K("along", waits.x + 1000, 2300), false, RideEnds - 8, 2000);
            Puts(takes, body, "useGravity", false, 2000);
            Puts(takes, body, "detectCollisions", false, 2000); // over palms and roofs it goes smoothly
            Holds(takes, "glide", 0, 2000);
            Holds(takes, "place", board ? 2.2f : 1.0f, 2000);
            takes.x += 600;
            Holds(takes, "pace on it", Forth(takes.x - 200, 2300), 2000);
            Holds(takes, "borne", 1, 2000);

            var (on, ended) = Fork(rides, K("along", rides.x - 200, 300), false, RideEnds, 0);
            var (near, lost) = Fork(on, K("before", on.x - 200, 300), true, -14, 0);
            var (still, over) = Fork(near, K("before", near.x - 200, 300), false, 60, 0); // else there is no wave any more
            // Got off, or others took it over: from the first question on.
            var was = Fork(others, K("borne", others.x - 200, 4300), true, 0.5f, 4000);
            Holds(was.no, "own", 0, 4600);
            var free = Joined(g, 5200, ended, lost, over, was.yes);
            Holds(free, "borne", 0, 5200);
            Puts(free, body, "detectCollisions", true, 5200);

            // ---- on its face. Where on it: ahead is further down, back is up at the lip.
            s = still;
            s.x += 500;
            float mid = board ? 2.2f : 1.0f, down = board ? 2.4f : 1.2f, up = board ? 1.5f : 0.6f;
            ValueOutput Steers(string way, float x, float y) => board
                ? M("Lerp", x, y, Steered(g, way.ToUpper(), x - 200, y), K("steer " + way, x - 200, y + 80), Global(g, "_QWSurfs", x - 200, y + 160)) : Steered(g, way.ToUpper(), x, y); // who stands leans over as well
            Holds(s, "place", M("Lerp", s.x - 100, 300, K("place", s.x - 300, 200), Plus(g, Times(g, M("Max", s.x - 700, 400, Steers("y", s.x - 1000, 400), 0f), null, down, s.x - 550, 400), Sum(g, M("Min", s.x - 700, 600, Steers("y", s.x - 1000, 600), 0f), up, mid, s.x - 550, 600), s.x - 400, 400), 0.05f), 0);
            s.x += 700;
            Holds(s, "glide", M("Lerp", s.x - 100, 300, K("glide", s.x - 300, 200), Times(g, Steers("x", s.x - 700, 400), null, RideCarves, s.x - 300, 400), 0.09f), 0);
            // It gains on whoever it picks up: they get faster evenly, and are as fast as the wave where their place on it is.
            s.x += 1200;
            var gap = Less(g, K("before", s.x - 1100, 300), K("place", s.x - 1100, 400), s.x - 950, 300);
            var late = M("Max", s.x - 800, 300, gap, 0f);
            var slower = M("Min", s.x - 450, 300, M("Sqrt", s.x - 600, 300, Times(g, late, null, 2 * RideGains, s.x - 700, 300)), Times(g, late, null, 3, s.x - 600, 450));
            var wish = Plus(g, Sum(g, slower, -1, WavePace, s.x - 300, 300), M("Clamp", s.x - 500, 600, Times(g, gap, null, -2, s.x - 650, 600), 0f, 6f), s.x - 150, 300);
            // Past the beach it runs away under them, and they come down its back.
            var most = M("Lerp", s.x - 200, 1200, WavePace + 6, 4f, M("InverseLerp", s.x - 350, 1200, RideEnds - 20, RideEnds - 6, K("along", s.x - 550, 1200)));
            Holds(s, "pace on it", M("MoveTowards", s.x - 50, 300, K("pace on it", s.x - 300, 900), M("Min", s.x - 80, 600, most, M("Max", s.x - 100, 600, wish, M("Min", s.x - 300, 800, Forth(s.x - 500, 800), WavePace - 1))), 0.6f), 0);
            // As high as the water will stand there in a tenth of a second.
            const float soon = 0.1f;
            s.x += 2800;
            ValueOutput Then(float x, float y) => Plus(g, K("along", x - 400, y), Times(g, K("pace on it", x - 600, y + 100), null, soon, x - 400, y + 100), x - 200, y);
            ValueOutput Before(float x, float y) => Plus(g, K("before", x - 400, y), Sum(g, K("pace on it", x - 600, y + 100), soon, -WavePace * soon, x - 400, y + 100), x - 200, y);
            var sea = M("Lerp", s.x - 600, 4600, Times(g, Global(g, "_QWSetTide", s.x - 1000, 4600), null, 0.1f, s.x - 800, 4600), K("_QWSwellUnder", s.x - 800, 4750), K("_QWSwellOpen", s.x - 800, 4850));
            var top = Plus(g, Plus(g, WaveRises(g, Then, Before, s.x - 2400, 600), sea, s.x - 500, 600), Sum(g, K("lift", s.x - 700, 5000), 1, board ? 0 : -0.1f, s.x - 550, 5000), s.x - 350, 600);
            Holds(s, "up it", M("Clamp", s.x - 50, 300, Times(g, Less(g, top, At("y", s.x - 500, 400), s.x - 250, 300), null, 1 / soon, s.x - 150, 300), -14f, 18f), 0);
            s.x += 600;
            var flow = Triple(g, s.x, 0);
            Plus(g, Times(g, K("pace on it", s.x - 500, 300), null, SwellWay.x, s.x - 300, 300), Times(g, K("glide", s.x - 500, 400), null, SwellWay.y, s.x - 300, 400), s.x - 150, 300).ConnectToValid(flow.inputParameters[0]);
            K("up it", s.x - 300, 500).ConnectToValid(flow.inputParameters[1]);
            Plus(g, Times(g, K("pace on it", s.x - 500, 600), null, SwellWay.y, s.x - 300, 600), Times(g, K("glide", s.x - 500, 700), null, -SwellWay.x, s.x - 300, 700), s.x - 150, 600).ConnectToValid(flow.inputParameters[2]);
            s.Next(flow.enter, flow.exit);
            s.x += 300;
            Puts(s, body, "linearVelocity", flow.result, 0);
            // It looks where it goes on the face: to the beach, and aside as it carves.
            s.x += 800;
            var turn = Triple(g, s.x, 0);
            Upright(g, "x", s.x - 200, 300).ConnectToValid(turn.inputParameters[0]);
            float ahead = Mathf.Atan2(SwellWay.x, SwellWay.y) * Mathf.Rad2Deg;
            var yaw = Of(g, typeof(Vector3), "y", s.x - 700, 500, Of(g, typeof(Transform), "eulerAngles", s.x - 850, 500));
            M("Clamp", s.x - 150, 500, Times(g, M("DeltaAngle", s.x - 450, 500, yaw, Sum(g, K("glide", s.x - 800, 700), 52 / RideCarves, ahead, s.x - 600, 700)), null, 3 * Mathf.Deg2Rad, s.x - 300, 500), -2.4f, 2.4f).ConnectToValid(turn.inputParameters[1]);
            Upright(g, "z", s.x - 200, 900).ConnectToValid(turn.inputParameters[2]);
            s.Next(turn.enter, turn.exit);
            s.x += 300;
            Puts(s, body, "angularVelocity", turn.result, 0);
            return SaveGraph(title, g);
        }
    }
}
