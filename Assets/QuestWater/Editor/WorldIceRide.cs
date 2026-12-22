using System;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Riding the ice that somebody else laid. Whoever steps on it is stood on a sled of their own, and the surfboard and the swim rings take to
    /// it as soon as they touch it. All of them run along the middle of the track as on rails: a point runs ahead on a smooth line through the
    /// solid pieces, and what one rides is drawn after it. So no edge stops it, no curve throws it out, and it goes uphill as well. The stick leans
    /// to a side, pushes and brakes; downhill there is no end to the speed. Where the ice ends one flies on.
    /// </summary>
    public static partial class WorldSetup
    {
        const int Followers = 8; // sleds for those who follow
        const float FollowCruise = 24;  // metres a second on the level: they catch up with the crystal, and then stay behind it
        const float FollowTight = 0.2f; // seconds in which what one rides comes back to the point that it follows

        /// <summary>1 while something else than the water carries it: the great wave, or ice.</summary>
        static ValueOutput Borne(FlowGraph g, float x, float y) => Plus(g, KeptAs(g, "borne", x - 200, y), KeptAs(g, "iced", x - 200, y + 100), x, y);

        /// <summary>A number that another object keeps.</summary>
        static ValueOutput Its(FlowGraph g, string whose, string what, float x, float y)
        {
            var get = Add(g, new GetVariable { kind = VariableKind.Object }, x - 150, y);
            get.name.SetDefaultValue(what);
            Kept(g, whose, x - 350, y).ConnectToValid(get.@object);
            return Sum(g, get.value, 1, 0, x, y);
        }

        /// <summary>Unseen: a place to stand on that moves.</summary>
        static (Transform sled, BSSeat seat) Sled(string name, Vector3 at)
        {
            var sled = new GameObject(name).transform;
            sled.position = at;
            var moves = sled.gameObject.AddComponent<Rigidbody>();
            moves.useGravity = false;
            moves.mass = 1500;
            moves.angularDamping = 0;
            moves.automaticInertiaTensor = false;
            moves.inertiaTensor = Vector3.one * 1500; // it has no shape of its own to take it from, and whoever stands on it would tip it over
            moves.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            moves.interpolation = RigidbodyInterpolation.Interpolate;
            sled.gameObject.AddComponent<BSWorldObject>();
            var sync = sled.gameObject.AddComponent<BSSyncedObject>();
            Set(sync, "kinematicIfNotOwned", p => p.boolValue = true);
            foreach (string never in new[] { "takeOwnershipOnProximity", "takeOwnershipOnCollision" }) Set(sync, never, p => p.boolValue = false);
            Set(sync, "resetAfterSeconds", p => p.floatValue = 0);
            var seat = Seat(sled, "Slides", Vector3.zero, 0, Vector3.one * 0.01f);
            UnityEngine.Object.DestroyImmediate(seat.GetComponent<BoxCollider>()); // nobody clicks on it, the ice puts them there
            Set(seat, "useExitPosition", p => p.boolValue = false);
            Set(seat, "unseatOnMove", p => p.boolValue = false);
            seat.ShowRuntimeVisual = false;
            seat.PersonalPoseMode = SeatPersonalPoseMode.UseSeatPose;
            seat.Pose = Surfer;
            return (sled, seat);
        }

        static AotList IceSleds(Transform ice)
        {
            var all = new AotList();
            for (int i = 0; i < Followers; i++)
            {
                var at = new Vector3(3 * (i - Followers), -60, 6);
                var (sled, seat) = Sled("Ice sled for a follower " + (i + 1), at);
                var kept = Vars(sled.gameObject);
                foreach (string name in new[] { "state", "since" }) kept.Set(name, 0f);
                kept.Set("seat", seat);
                kept.Set("home", at);
                KnowsIce(sled.gameObject, ice, 0.16f, 0.45f * i);
                sled.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.None; // they lean in the curves
                Run(sled.gameObject, FollowGraph());
                all.Add(sled.gameObject);
            }
            return all;
        }

        /// <summary>high: metres that it is held above the middle of the solid pieces. gap: pieces of ice that it stays behind others.</summary>
        static void KnowsIce(GameObject what, Transform ice, float high, float gap)
        {
            var kept = Vars(what);
            foreach (string name in new[] { "iced", "ice at", "ice part", "ice way", "ice speed", "ice goes", "ice aside", "ice steep", "ice left", "ice on", "ice grows", "ice lead", "ice then", "ice tick", "ice off", "ice hit" }) kept.Set(name, 0f);
            foreach (string name in new[] { "ice a", "ice b", "ice c", "ice p", "ice ahead", "ice side" }) kept.Set(name, Vector3.zero);
            foreach (string name in new[] { "ice up", "ice up a", "ice up b" }) kept.Set(name, Vector3.up);
            kept.Set("ice long", IceLong);
            kept.Set("ice high", high);
            kept.Set("ice gap", gap);
            kept.Set("ice pool", ice.GetChild(0));
            kept.Set("all ice", ice.gameObject);
            kept.Set("leads", GameObject.Find("Ice sled 1"));
        }

        static void RidesTheIce(GameObject what, bool board)
        {
            KnowsIce(what, GameObject.Find("All ice").transform, board ? 0.21f : 0.29f, board ? 0.3f : 0.9f);
            Run(what, IceRideGraph());
        }

        // ---------------------------------------------------------------- graphs

        /// <summary>One look at the way ahead: moves what one rides on along the ice. Goes on as "off" where there is no more of it.</summary>
        static (Steps on, Steps off) AlongTheIce(FlowGraph g, Steps s, bool stands, float y)
        {
            Type body = typeof(Rigidbody);
            ValueOutput K(string name, float x_, float y_) => KeptAs(g, name, x_, y_);
            ValueOutput M(string name, float x_, float y_, params object[] with) => Do(g, typeof(Mathf), name, x_, y_, with);
            ValueOutput V(string name, float x_, float y_, params object[] with) => Do(g, typeof(Vector3), name, x_, y_, with);
            ValueOutput P(string name, float x_, float y_) => Kept(g, name, x_, y_);

            Holds(s, "ice tick", M("Clamp", s.x - 100, y + 200, Less(g, Clock(g, s.x - 400, y + 200), K("ice then", s.x - 400, y + 300), s.x - 250, y + 200), 0.005f, 0.08f), y);
            Holds(s, "ice then", Clock(g, s.x - 200, y + 200), y);

            // ---- how fast
            s.x += 1200;
            var less = Sum(g, K("ice speed", s.x - 1000, y + 200), -1, FollowCruise, s.x - 850, y + 200);
            var hill = Plus(g, Times(g, M("Max", s.x - 700, y + 500, K("ice steep", s.x - 850, y + 500), 0f), null, -2, s.x - 550, y + 500), Times(g, M("Min", s.x - 700, y + 650, K("ice steep", s.x - 850, y + 650), 0f), null, -17, s.x - 550, y + 650), s.x - 400, y + 500);
            var foot = Plus(g, Times(g, M("Max", s.x - 700, y + 800, Steered(g, "Y", s.x - 850, y + 800), 0f), null, 7, s.x - 550, y + 800), Times(g, M("Min", s.x - 700, y + 950, Steered(g, "Y", s.x - 850, y + 950), 0f), null, 26, s.x - 550, y + 950), s.x - 400, y + 800);
            var gains = Plus(g, Plus(g, Times(g, M("Max", s.x - 700, y + 200, less, 0f), null, 1.8f, s.x - 550, y + 200), Times(g, M("Min", s.x - 700, y + 350, less, 0f), null, 0.1f, s.x - 550, y + 350), s.x - 400, y + 200), Plus(g, hill, foot, s.x - 300, y + 600), s.x - 250, y + 300);
            Holds(s, "ice speed", M("Max", s.x - 20, y + 200, Plus(g, K("ice speed", s.x - 300, y + 150), Times(g, gains, K("ice tick", s.x - 250, y + 450), 1, s.x - 150, y + 300), s.x - 80, y + 200), 3f), y);
            // Behind whoever lays it, not through them, and those who follow one behind the other.
            s.x += 900;
            Holds(s, "ice lead", M("Lerp", s.x - 50, y + 200, K("ice lead", s.x - 200, y + 200), Its(g, "leads", "pace", s.x - 200, y + 300), 0.2f), y);
            Holds(s, "ice grows", M("Min", s.x - 50, y + 200, Its(g, "leads", "lays", s.x - 200, y + 200), M("InverseLerp", s.x - 200, y + 350, 0f, 0.1f, K("ice way", s.x - 350, y + 350))), y);
            Holds(s, "ice left", Less(g, M("Repeat", s.x - 100, y + 200, Less(g, Its(g, "leads", "piece", s.x - 500, y + 200), Sum(g, K("ice at", s.x - 500, y + 350), 1, 1, s.x - 350, y + 350), s.x - 250, y + 200), (float)IcePieces), K("ice part", s.x - 200, y + 450), s.x - 20, y + 200), y);
            s.x += 900;
            var behind = M("Max", s.x - 350, y + 300, Plus(g, K("ice lead", s.x - 700, y + 300), Times(g, Less(g, K("ice left", s.x - 900, y + 400), Sum(g, K("ice gap", s.x - 1050, y + 500), 1, 2.5f, s.x - 900, y + 500), s.x - 750, y + 400), null, 1.2f * IceLong, s.x - 600, y + 400), s.x - 480, y + 300), 0f);
            var goes = M("Min", s.x - 100, y + 200, K("ice speed", s.x - 300, y + 200), M("Lerp", s.x - 200, y + 300, 999f, behind, K("ice grows", s.x - 350, y + 500)));
            // The ice grows piece by piece: evened out, that nobody feels each of them.
            goes = M("Lerp", s.x - 80, y + 200, K("ice goes", s.x - 250, y + 100), goes, 0.15f);
            if (stands)
            {
                // Low down it ends in a floe: there one comes to rest.
                var stops = Sum(g, M("Sqrt", s.x - 350, y + 700, Times(g, M("Max", s.x - 650, y + 700, K("ice left", s.x - 800, y + 700), 0f), null, 2 * 18 * IceLong, s.x - 500, y + 700)), 1, 1.5f, s.x - 250, y + 700);
                var its = Add(g, new GetVariable { kind = VariableKind.Object }, s.x - 1000, y + 950);
                its.name.SetDefaultValue("last");
                Kept(g, "leads", s.x - 1200, y + 950).ConnectToValid(its.@object);
                var low = M("Min", s.x - 300, y + 900, M("InverseLerp", s.x - 500, y + 950, 1.8f, 1.7f, Along(g, its.value, "y", s.x - 800, y + 950)), M("Min", s.x - 400, y + 1100, Sum(g, Its(g, "leads", "lays", s.x - 700, y + 1100), -1, 1, s.x - 550, y + 1100), M("InverseLerp", s.x - 550, y + 1250, 0f, 0.1f, K("ice way", s.x - 700, y + 1250))));
                goes = M("Min", s.x - 50, y + 250, goes, M("Lerp", s.x - 150, y + 700, 999f, stops, low));
            }
            Holds(s, "ice goes", goes, y);
            Holds(s, "ice speed", M("Min", s.x - 50, y + 200, K("ice speed", s.x - 250, y + 200), Sum(g, K("ice goes", s.x - 300, y + 300), 1, 6, s.x - 150, y + 300)), y);

            // ---- where: from the middle of one piece to that of the next
            var on = Add(g, new ScalarDivide(), s.x - 200, y + 200);
            Times(g, K("ice goes", s.x - 600, y + 200), K("ice tick", s.x - 600, y + 300), 1, s.x - 400, y + 200).ConnectToValid(on.dividend);
            M("Max", s.x - 350, y + 400, K("ice long", s.x - 550, y + 400), 0.8f).ConnectToValid(on.divisor);
            Holds(s, "ice part", Plus(g, K("ice part", s.x - 300, y + 100), on.quotient, s.x - 60, y + 150), y);
            ValueOutput Next(float x_, float y_) => M("Repeat", x_, y_, Plus(g, K("ice at", x_ - 300, y_), K("ice way", x_ - 300, y_ + 100), x_ - 150, y_), (float)IcePieces);
            var (over, within) = Fork(s, K("ice part", s.x, y + 200), true, 1, y);
            Holds(over, "ice at", Next(over.x - 100, y + 200), y);
            Holds(over, "ice part", M("Clamp01", over.x - 50, y + 200, Sum(g, K("ice part", over.x - 250, y + 200), 1, -1, over.x - 150, y + 200)), y);
            s = Joined(g, y, over, within);
            ValueOutput Half(ValueOutput piece, float x_, float y_) => Times(g, Sum(g, Along(g, Of(g, typeof(Transform), "localScale", x_ - 450, y_, piece), "z", x_ - 300, y_), 0.5f, -0.15f, x_ - 150, y_), K("ice way", x_ - 200, y_ + 100), 1, x_, y_);
            ValueOutput Forth(ValueOutput piece, ValueOutput far, float x_, float y_) => V("op_Multiply", x_, y_, Of(g, typeof(Transform), "forward", x_ - 200, y_, piece), far);
            var here = Call(g, typeof(Transform), "GetChild", s.x, y, P("ice pool", s.x - 200, y + 200), M("RoundToInt", s.x - 200, y + 300, K("ice at", s.x - 350, y + 300)));
            s.Next(here.enter, here.exit);
            s.x += 600;
            Holds(s, "ice a", Of(g, typeof(Transform), "position", s.x - 200, y + 200, here.result), y);
            Holds(s, "ice up a", Of(g, typeof(Transform), "up", s.x - 200, y + 200, here.result), y);
            var (lies, gone) = Fork(s, Along(g, P("ice a", s.x - 200, y + 200), "y", s.x, y + 200), true, -50, y);
            s = lies;
            s.x += 600;
            Holds(s, "ice c", V("op_Addition", s.x - 50, y + 200, P("ice a", s.x - 250, y + 200), Forth(here.result, Half(here.result, s.x - 400, y + 400), s.x - 200, y + 300)), y);
            var then = Call(g, typeof(Transform), "GetChild", s.x, y, P("ice pool", s.x - 200, y + 200), M("RoundToInt", s.x - 200, y + 300, Next(s.x - 350, y + 300)));
            s.Next(then.enter, then.exit);
            s.x += 800;
            // The next one is another track, or none yet, unless it begins where this one ends.
            var begins = V("op_Subtraction", s.x - 200, y + 200, Of(g, typeof(Transform), "position", s.x - 400, y + 200, then.result), Forth(then.result, Half(then.result, s.x - 600, y + 400), s.x - 400, y + 300));
            Holds(s, "ice on", M("InverseLerp", s.x - 50, y + 200, 1f, 0.95f, V("Distance", s.x - 120, y + 200, begins, P("ice c", s.x - 300, y + 600))), y);
            var (more, none) = Fork(s, K("ice on", s.x, y + 200), true, 0.5f, y);
            Holds(more, "ice b", Of(g, typeof(Transform), "position", more.x - 200, y + 200, then.result), y);
            Holds(more, "ice up b", Of(g, typeof(Transform), "up", more.x - 200, y + 200, then.result), y);
            none.x += 400;
            Holds(none, "ice b", V("op_Addition", none.x - 50, y + 700, P("ice a", none.x - 250, y + 700), Forth(here.result, Times(g, K("ice way", none.x - 500, y + 800), null, IceLong, none.x - 350, y + 800), none.x - 200, y + 800)), y + 500);
            Holds(none, "ice up b", P("ice up a", none.x - 200, y + 700), y + 500);
            var (ends, waits) = Fork(none, M("Min", none.x + 100, y + 700, M("InverseLerp", none.x - 50, y + 700, 0.45f, 0.5f, K("ice part", none.x - 200, y + 700)), Sum(g, K("ice grows", none.x - 200, y + 850), -1, 1, none.x - 50, y + 850)), true, 0.5f, y + 500);
            s = Joined(g, y, more, waits);
            Holds(s, "ice long", V("Distance", s.x - 100, y + 200, P("ice a", s.x - 300, y + 200), P("ice b", s.x - 300, y + 300)), y);
            // A bow from middle to middle that bends at the corner between them.
            s.x += 600;
            ValueOutput Bow(string from, string to, float x_, float y_) => V("Lerp", x_, y_, P(from, x_ - 200, y_), P(to, x_ - 200, y_ + 80), K("ice part", x_ - 200, y_ + 160));
            Holds(s, "ice p", V("Lerp", s.x - 50, y + 200, Bow("ice a", "ice c", s.x - 250, y + 200), Bow("ice c", "ice b", s.x - 250, y + 450), K("ice part", s.x - 250, y + 700)), y);
            s.x += 400;
            Holds(s, "ice ahead", V("Normalize", s.x - 50, y + 200, V("op_Subtraction", s.x - 150, y + 200, Bow("ice c", "ice b", s.x - 350, y + 200), Bow("ice a", "ice c", s.x - 350, y + 450))), y);
            Holds(s, "ice up", V("Normalize", s.x - 50, y + 200, V("Lerp", s.x - 150, y + 200, P("ice up", s.x - 350, y + 200), V("Lerp", s.x - 250, y + 300, P("ice up a", s.x - 450, y + 300), P("ice up b", s.x - 450, y + 400), K("ice part", s.x - 450, y + 500)), 0.35f)), y);
            Holds(s, "ice side", V("Normalize", s.x - 50, y + 200, V("Cross", s.x - 120, y + 200, P("ice up", s.x - 300, y + 200), P("ice ahead", s.x - 300, y + 300))), y);
            Holds(s, "ice steep", Along(g, P("ice ahead", s.x - 200, y + 200), "y", s.x - 50, y + 200), y);
            Holds(s, "ice aside", M("Lerp", s.x - 50, y + 200, K("ice aside", s.x - 200, y + 200), Times(g, Steered(g, "X", s.x - 300, y + 300), null, 0.6f, s.x - 150, y + 300), 0.12f), y);

            // ---- after it
            s.x += 900;
            var to = V("op_Addition", s.x - 250, y + 200, V("op_Addition", s.x - 400, y + 200, P("ice p", s.x - 600, y + 200), V("op_Multiply", s.x - 500, y + 300, P("ice side", s.x - 700, y + 300), K("ice aside", s.x - 700, y + 400))),
                V("op_Addition", s.x - 330, y + 550, V("op_Multiply", s.x - 400, y + 550, P("ice up", s.x - 600, y + 650), Sum(g, K("ice high", s.x - 600, y + 550), 1, -0.16f, s.x - 480, y + 600)), Vector3.up * 0.16f));
            // From where it is seen, not from where the physics has it: that goes in steps, and one would feel each of them.
            Puts(s, body, "linearVelocity", V("op_Addition", s.x - 20, y + 200, V("op_Multiply", s.x - 120, y + 900, P("ice ahead", s.x - 300, y + 900), K("ice goes", s.x - 300, y + 1000)),
                V("op_Multiply", s.x - 100, y + 200, V("op_Subtraction", s.x - 200, y + 200, to, Of(g, typeof(Transform), "position", s.x - 350, y + 700)), 1 / FollowTight)), y);
            s.x += 700;
            ValueOutput Turns(string way, ValueOutput towards, float y_) => V("op_Multiply", s.x - 150, y_, V("Cross", s.x - 300, y_, Of(g, typeof(Transform), way, s.x - 500, y_), towards), 9f);
            // Who stands leans in the curves, but not forward and back.
            ValueOutput Looks(float y_) => stands ? V("Normalize", s.x - 550, y_, V("ProjectOnPlane", s.x - 650, y_, P("ice ahead", s.x - 850, y_), Vector3.up)) : P("ice ahead", s.x - 600, y_);
            Puts(s, body, "angularVelocity", V("op_Addition", s.x - 50, y + 200, Turns("forward", Looks(y + 300), y + 200), Turns("up", V("Cross", s.x - 450, y + 600, Looks(y + 600), P("ice side", s.x - 700, y + 700)), y + 500)), y);
            return (s, Joined(g, y + 1500, gone, ends));
        }

        /// <summary>From "ice at" and "ice way" on: where on that piece it begins, and as fast as it was.</summary>
        static void OntoTheIce(FlowGraph g, Steps s, ValueOutput speed, float y)
        {
            foreach (string name in new[] { "ice aside", "ice steep", "ice part" }) Holds(s, name, 0, y);
            Holds(s, "ice long", IceLong, y);
            Holds(s, "ice up", Of(g, typeof(Transform), "up", s.x - 200, y + 200), y);
            Holds(s, "ice speed", speed, y);
            Holds(s, "ice goes", KeptAs(g, "ice speed", s.x - 200, y + 200), y);
            Holds(s, "ice lead", Its(g, "leads", "pace", s.x - 200, y + 200), y);
            Holds(s, "ice then", Clock(g, s.x - 200, y + 200), y);
        }

        /// <summary>The surfboard and the rings, where this player rides them.</summary>
        static ScriptGraphAsset IceRideGraph()
        {
            var g = new FlowGraph { title = "Rides the ice", summary = "Takes a float with its rider along ice that it touches." };
            Type body = typeof(Rigidbody);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput There(float x, float y) => M("InverseLerp", x, y, 0f, 0.1f, Less(g, Global(g, "_QWIce", x - 400, y), Clock(g, x - 400, y + 100), x - 200, y));
            ValueOutput Mine(float x, float y) => Sum(g, K("loose", x - 200, y), -1, 1, x, y);

            var s = new Steps(g, Often(g, "next ice ride", SurfTick, -2500, 0, slower: M("Lerp", -2600, 200, 0.25f, SurfTick, M("Max", -2700, 200, K("iced", -2900, 200), Times(g, There(-3000, 400), Mine(-3000, 700), 1, -2850, 400)))), -1500);
            var (rides, waits) = Fork(s, K("iced", s.x, 300), true, 0.5f, 0);
            {
                var kin = AskWhether(g, Of(g, body, "isKinematic", rides.x - 200, 200), rides.x, 0);
                rides.last.ConnectToValid(kin.enter);
                var (still, off) = Fork(new Steps(g, kin.ifFalse, rides.x + 300), Mine(rides.x + 400, 300), true, 0.5f, 0);
                var (_, over) = AlongTheIce(g, still, false, 0);
                var e = Joined(g, 2500, off, over, new Steps(g, kin.ifTrue, rides.x + 300));
                Holds(e, "iced", 0, 2500);
                Holds(e, "ice hit", 1, 2500);
                Holds(e, "ice off", Clock(g, e.x - 200, 2700), 2500);
                Puts(e, body, "useGravity", true, 2500);
                Turned(e, "all ice", true, 2500);
            }
            // Half a second after it left the ice it touches things again.
            const float y = 5000;
            ValueOutput Since(float x, float y_) => Less(g, Clock(g, x - 200, y_), K("ice off", x - 200, y_ + 100), x, y_);
            waits.x += 300;
            var (heals, whole) = Fork(waits, M("Min", waits.x + 100, y + 200, K("ice hit", waits.x - 100, y + 200), M("InverseLerp", waits.x, y + 350, 0.5f, 0.51f, Since(waits.x - 200, y + 350))), true, 0.5f, y);
            Puts(heals, body, "detectCollisions", true, y);
            Holds(heals, "ice hit", 0, y);
            s = Joined(g, y, heals, whole);
            // Any ice within a metre? Looked for from above, so that what floats beside a low track is lifted onto it.
            (s, _) = Fork(s, M("Min", s.x + 200, y + 200, M("Min", s.x, y + 200, There(s.x - 200, y + 200), Mine(s.x - 200, y + 500)), M("Min", s.x, y + 700, Sum(g, K("borne", s.x - 300, y + 700), -1, 1, s.x - 150, y + 700), M("InverseLerp", s.x - 150, y + 850, 1f, 1.01f, Since(s.x - 350, y + 850)))), true, 0.5f, y);
            var from = Do(g, typeof(Vector3), "op_Addition", s.x, y + 200, Of(g, body, "position", s.x - 200, y + 200), Vector3.up * 1.6f);
            var ball = Add(g, new InvokeMember(new Member(typeof(Physics), "SphereCast", new[] { typeof(Vector3), typeof(float), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(float), typeof(int) })), s.x += 300, y);
            from.ConnectToValid(ball.inputParameters[0]);
            Give(ball, 1, 0.9f);
            Give(ball, 2, Vector3.down);
            Give(ball, 4, 2.4f);
            Give(ball, 5, 1);
            s.Next(ball.enter, ball.exit);
            var hits = AskWhether(g, ball.result, s.x, y);
            s.Next(hits.enter, hits.ifTrue);
            s.x += 600;
            ValueOutput Piece(float x, float y_) => Of(g, typeof(RaycastHit), "transform", x, y_, ball.outputParameters[3]);
            var named = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), s.x, y);
            Of(g, typeof(Transform), "name", s.x - 200, y + 200, Piece(s.x - 350, y + 200)).ConnectToValid(named.target);
            Give(named, 0, "Ice");
            s.Next(named.enter, named.exit);
            var ice = AskWhether(g, named.result, s.x, y);
            s.Next(ice.enter, ice.ifTrue);
            var free = AskWhether(g, Of(g, body, "isKinematic", s.x - 200, y + 200), s.x, y);
            s.Next(free.enter, free.ifFalse);
            var which = Call(g, typeof(Transform), "GetSiblingIndex", s.x, y, Piece(s.x - 200, y + 200));
            s.Next(which.enter, which.exit);
            Holds(s, "ice at", Sum(g, which.result, 1, 0, s.x - 100, y + 200), y);
            // With the one who lays it, unless it clearly comes the other way: ice that grows into a float knocks it back.
            s.x += 500;
            var pace = Of(g, body, "linearVelocity", s.x - 500, y + 200);
            var goes = Do(g, typeof(Vector3), "op_Addition", s.x - 300, y + 200, pace, Do(g, typeof(Vector3), "op_Multiply", s.x - 400, y + 300, Of(g, typeof(Transform), "forward", s.x - 600, y + 300), 5f));
            Holds(s, "ice way", M("Sign", s.x - 50, y + 200, Sum(g, Do(g, typeof(Vector3), "Dot", s.x - 150, y + 200, goes, Of(g, typeof(Transform), "forward", s.x - 350, y + 450, Piece(s.x - 500, y + 450))), 1, 8, s.x - 100, y + 350)), y);
            OntoTheIce(g, s, M("Max", s.x - 50, y + 200, Do(g, typeof(Vector3), "Magnitude", s.x - 200, y + 200, Of(g, body, "linearVelocity", s.x - 400, y + 200)), 10f), y);
            Puts(s, body, "useGravity", false, y);
            Puts(s, body, "detectCollisions", false, y); // else it would catch on the very ice it slides on
            Turned(s, "all ice", false, y); // and its rider as well
            Holds(s, "iced", 1, y);
            return SaveGraph("Rides the ice", g);
        }

        /// <summary>A sled that comes for whoever it belongs to when they step on ice, see CarryGraph. Until then it hangs far below.</summary>
        static ScriptGraphAsset FollowGraph()
        {
            var g = new FlowGraph { title = "Follows the ice", summary = "Stands this player on the sled and takes them along the ice." };
            Type body = typeof(Rigidbody);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Since(float x, float y) => Less(g, Clock(g, x - 200, y), K("since", x - 200, y + 100), x, y);

            var called = Add(g, new CustomEvent(), -2500, -3000);
            called.name.SetDefaultValue("ride");
            var (calm, _) = Fork(new Steps(g, called.trigger, -2000), K("state", -2000, -2800), false, 0.5f, -3000);
            var taken = AskWhether(g, Of(g, typeof(BSSeat), "IsOccupiedByOther", calm.x - 200, -2800, Kept(g, "seat", calm.x - 400, -2800)), calm.x, -3000);
            calm.Next(taken.enter, taken.ifFalse);
            var takes = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), calm.x, -3000);
            calm.Next(takes.enter, takes.exit);
            Holds(calm, "since", Clock(g, calm.x - 200, -2800), -3000);
            Holds(calm, "state", 1, -3000);

            var s = new Steps(g, Often(g, "next follow", SurfTick, -2500, 0, slower: M("Lerp", -2600, 200, 0.25f, SurfTick, K("state", -2800, 200))), -1500);
            s = Fork(s, K("state", s.x, 200), true, 0.5f, 0).yes;
            var (claims, later) = Fork(s, K("state", s.x, 200), false, 1.5f, 0);
            {
                const float y = -1500;
                var kin = AskWhether(g, Of(g, body, "isKinematic", claims.x - 200, y + 200), claims.x, y);
                claims.last.ConnectToValid(kin.enter);
                var (gives, _) = Fork(new Steps(g, kin.ifTrue, claims.x + 300), Since(claims.x + 500, y - 500), true, 1.2f, y - 700);
                Holds(gives, "state", 0, y - 700);
                // Under their feet, where the ice is by now.
                var c = new Steps(g, kin.ifFalse, claims.x + 300);
                Holds(c, "ice at", Global(g, "_QWIceAt", c.x - 200, y + 200), y);
                Holds(c, "ice way", Global(g, "_QWIceWay", c.x - 200, y + 200), y);
                var feet = Triple(g, c.x, y);
                PlayerAxis(g, "x", c.x - 200, y + 200).ConnectToValid(feet.inputParameters[0]);
                Sum(g, PlayerAxis(g, "y", c.x - 350, y + 350), 1, -1.5f, c.x - 200, y + 350).ConnectToValid(feet.inputParameters[1]);
                PlayerAxis(g, "z", c.x - 200, y + 500).ConnectToValid(feet.inputParameters[2]);
                c.Next(feet.enter, feet.exit);
                Puts(c, body, "useGravity", false, y);
                Puts(c, body, "position", feet.result, y);
                c.x += 500;
                var at = Call(g, typeof(Transform), "GetChild", c.x, y, Kept(g, "ice pool", c.x - 200, y + 200), M("RoundToInt", c.x - 200, y + 300, K("ice at", c.x - 400, y + 300)));
                c.Next(at.enter, at.exit);
                c.x += 500;
                Puts(c, body, "rotation", Do(g, typeof(Quaternion), "LookRotation", c.x - 100, y + 200, Do(g, typeof(Vector3), "op_Multiply", c.x - 200, y + 200, Do(g, typeof(Vector3), "ProjectOnPlane", c.x - 350, y + 200, Of(g, typeof(Transform), "forward", c.x - 500, y + 200, at.result), Vector3.up), K("ice way", c.x - 400, y + 400)), Vector3.up), y);
                Puts(c, body, "linearVelocity", Vector3.zero, y);
                OntoTheIce(g, c, M("Max", c.x - 100, y + 200, Global(g, "_QWIceSlide", c.x - 300, y + 200), 10f), y);
                Holds(c, "since", Clock(g, c.x - 200, y + 200), y);
                Holds(c, "state", 2, y);
            }
            var (sits, under) = Fork(later, K("state", later.x, 200), false, 2.5f, 0);
            {
                const float y = -700;
                Turned(sits, "all ice", false, y); // they would catch on it
                var sit = Call(g, typeof(BSSeat), "_Sit", sits.x, y, Kept(g, "seat", sits.x - 200, y + 200));
                sits.Next(sit.enter, sit.exit);
                Holds(sits, "ice then", Clock(g, sits.x - 200, y + 200), y);
                Holds(sits, "iced", 1, y);
                Holds(sits, "state", 3, y);
            }
            var (way, home) = Fork(under, K("state", under.x, 200), false, 4.5f, 0);
            {
                const float y = 9000;
                var (goes, _) = Fork(home, Since(home.x, y + 200), true, 1.3f, y);
                Puts(goes, body, "useGravity", false, y);
                Puts(goes, body, "linearVelocity", Vector3.zero, y);
                Puts(goes, body, "position", Kept(g, "home", goes.x - 200, y + 200), y);
                Holds(goes, "state", 0, y);
            }
            // Jumped off, or the crystal has them.
            var seated = AskWhether(g, Of(g, typeof(BSSeat), "IsOccupiedByLocalPlayer", way.x - 200, 200, Kept(g, "seat", way.x - 400, 200)), way.x, 0);
            way.last.ConnectToValid(seated.enter);
            var (left, early) = Fork(new Steps(g, seated.ifFalse, way.x + 300), Since(way.x + 400, 1700), true, 0.7f, 1500);
            var (leads, on) = Fork(Joined(g, 0, new Steps(g, seated.ifTrue, way.x + 300), early), M("InverseLerp", way.x + 2000, 300, 0.2f, 0.1f, Afloat(g, way.x + 1800, 300, "_QWIceLead")), true, 0.5f, 0);
            // Tentacle and shark leave them alone, and the waves push nobody who slides.
            foreach (string word in new[] { "_QWAfloat", "_QWUnderWay", "_QWRides" }) Says(on, word, Clock(g, on.x - 200, 200), 0);
            var (slides, flies) = Fork(on, K("state", on.x, 200), false, 3.5f, 0);
            var (_, over) = AlongTheIce(g, slides, true, 0);
            // The ice is at its end: high up they fly on.
            Holds(over, "iced", 0, 1500);
            Puts(over, body, "useGravity", true, 1500);
            Holds(over, "state", 4, 1500);
            Steps lands;
            {
                const float y = 5000;
                flies.x += 400;
                Puts(flies, body, "angularVelocity", Do(g, typeof(Vector3), "op_Multiply", flies.x - 50, y + 200, Do(g, typeof(Vector3), "Cross", flies.x - 150, y + 200, Of(g, typeof(Transform), "up", flies.x - 300, y + 200), Vector3.up), 5f), y);
                var ray = Below(g, Do(g, typeof(Vector3), "op_Addition", flies.x - 100, y + 200, Of(g, body, "position", flies.x - 300, y + 200), Vector3.up), 1.3f, flies.x, y);
                flies.Next(ray.enter, ray.exit);
                var hit = AskWhether(g, ray.result, flies.x, y);
                flies.last.ConnectToValid(hit.enter);
                var (wet, _) = Fork(new Steps(g, hit.ifFalse, flies.x + 300), Less(g, Lies(g, "y", flies.x + 400, y + 700), Sum(g, Global(g, "_QWSetTide", flies.x + 200, y + 850), 0.1f, 0, flies.x + 350, y + 850), flies.x + 550, y + 700), false, 0.1f, y + 500);
                lands = Joined(g, y, new Steps(g, hit.ifTrue, flies.x + 300), wet);
            }
            var e = Joined(g, 7000, left, leads, lands);
            Holds(e, "iced", 0, 7000);
            Holds(e, "state", 5, 7000);
            Holds(e, "since", Clock(g, e.x - 200, 7200), 7000);
            Says(e, "_QWIceOff", Clock(g, e.x - 200, 7200), 7000);
            Turned(e, "all ice", true, 7000);
            var rises = Call(g, typeof(BSSeat), "_Stand", e.x, 7000, Kept(g, "seat", e.x - 200, 7200));
            e.Next(rises.enter, rises.exit);
            return SaveGraph("Follows the ice", g);
        }
    }
}
