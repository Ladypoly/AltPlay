using System;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Surfing. A click on the middle or back of the board, or a jump onto it, stands the player on it: a seat whose pose stands.
    /// From then on it is a vehicle: the left stick or WASD paddles, brakes and steers, and the waves carry it as well. A jump gets off.
    /// </summary>
    public static partial class WorldSetup
    {
        static readonly Vector3 Stance = new(0, 0.045f, -0.3f); // on the board
        const float SurfTick = 0.033f;
        const float SurfPull = 4; // times steeper than the water is: else only the highest waves would carry anyone

        // Sideways on the painted feet, knees bent, arms out; the view is ahead.
        static readonly SeatPose Surfer = new()
        {
            pelvisPosition = new Vector3(-0.06f, 0.74f, -0.02f), pelvisRotation = Quaternion.Euler(0, 48, 0),
            leftFootPosition = new Vector3(0, 0.01f, 0.27f), leftFootRotation = Quaternion.Euler(0, 62, 0),
            rightFootPosition = new Vector3(0, 0.01f, -0.28f), rightFootRotation = Quaternion.Euler(0, 82, 0),
            leftKneeHint = new Vector3(0.22f, 0.45f, 0.36f), rightKneeHint = new Vector3(0.28f, 0.45f, -0.22f),
            chestHint = new Vector3(0.02f, 1.2f, 0.04f),
            leftHandPosition = new Vector3(0.05f, 1.0f, 0.55f), rightHandPosition = new Vector3(0.2f, 1.0f, -0.5f),
        };

        static void Surfed(Transform board)
        {
            // A plain attachment always draws its player sitting. A seat's own pose can stand, also for those who sit in a pose of their own.
            var seat = Seat(board, "Stand", Stance, 0, new Vector3(0.6f, 0.3f, 1.1f));
            var stand = seat.gameObject;
            stand.GetComponent<BoxCollider>().center = new Vector3(0, 0.08f, -0.12f);
            stand.GetComponent<BSPointerRange>().Distance = 4; // nobody is pulled onto it from afar
            Set(seat, "useExitPosition", p => p.boolValue = false);
            Set(seat, "unseatOnMove", p => p.boolValue = false); // the stick steers; a jump gets off
            seat.ShowRuntimeVisual = false;
            seat.PersonalPoseMode = SeatPersonalPoseMode.UseSeatPose;
            seat.Pose = Surfer;

            // Two painted feet show where. They light up under the pointer; the hover graph wants that light as the first child.
            Draw(stand.transform, "Glow", Put(Feet("Board glow", new Color(0.25f, 1.5f, 1.7f, 0)), $"{Folder}/Meshes/Board glow.asset"), Prop("Glow", null, Color.white, true)).localPosition = new Vector3(0, 0.051f, 0) - Stance;
            stand.transform.GetChild(0).gameObject.SetActive(false);
            Run(stand, HoverGraph());
            var deck = board.Find("Look");
            Draw(deck, "Feet", Put(Feet("Board feet", new Color(1, 1, 1, 0)), $"{Folder}/Meshes/Board feet.asset"), Prop("Board paint", null, new Color(0.02f, 0.10f, 0.13f))).localPosition = Vector3.up * 0.048f;
            foreach (var (word, z) in new[] { ("STAND", -0.3f), ("SIT", 0.45f) })
            {
                Label(deck, $"<b>{word}</b>", new Vector3(0, z > 0 ? 0.06f : 0.053f, z), new Vector2(0.4f, 0.14f), 0.9f, new Color(0.02f, 0.10f, 0.13f), TMPro.TextAlignmentOptions.Center);
                deck.GetChild(deck.childCount - 1).localRotation = Quaternion.Euler(90, 0, 0);
            }
            Run(stand, StandGraph());
            var steps = Vars(stand);
            steps.Set("next hop", 0f);
            steps.Set("stood", 0f);
            foreach (string name in new[] { "moved", "high", "drops" }) steps.Set(name, 0f);
            steps.Set("was", Vector3.zero);
            steps.Set("body", board.GetComponent<Rigidbody>());
            steps.Set("seat", seat);

            Run(board.gameObject, SurfingGraph());
            var kept = board.GetComponent<Variables>().declarations;
            kept.Set("bite", 1f);
            kept.Set("stand", seat); // "seat" is the one in front
            kept.Set("next surf", 0f);
            foreach (string name in new[] { "ahead", "aside", "pull", "turn", "steer x", "steer y" }) kept.Set(name, 0f);

            // Only what is seen leans: the board a surfer is held by stays level, for the stomach's sake.
            var look = board.Find("Look").gameObject;
            Run(look, LeanGraph());
            var leans = look.GetComponent<Variables>().declarations;
            leans.Set("next lean", 0f);
            leans.Set("nose", 0f);
            leans.Set("side", 0f);
            leans.Set("board", board);
            leans.Set("body", board.GetComponent<Rigidbody>());
        }

        /// <summary>Two soles across the board, flat, as a surfer stands. The paint's alpha says how much it shines.</summary>
        static Mesh Feet(string name, Color paint)
        {
            // Half widths of a sole from heel to toe, in centimetres: outer side, inner side.
            (float along, float outer, float inner)[] sole = { (-13, 0.6f, 0.6f), (-12.2f, 2.4f, 2.4f), (-10, 3.4f, 3.4f), (-6, 3.4f, 3.1f), (0, 3.5f, 2.3f), (5, 4.4f, 3.3f), (9, 4.6f, 4.3f), (11.5f, 3.2f, 4.2f), (13, 0.8f, 2.4f) };
            var points = new System.Collections.Generic.List<Vector3>();
            var faces = new System.Collections.Generic.List<int>();
            foreach (var (at, yaw, side) in new[] { (new Vector3(0, 0, -0.58f), 82f, 1f), (new Vector3(0, 0, -0.03f), 62f, -1f) })
            {
                int first = points.Count;
                foreach (var (along, outer, inner) in sole)
                    foreach (float x in new[] { -(side > 0 ? inner : outer), side > 0 ? outer : inner })
                        points.Add(at + Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, along) * 0.01f);
                for (int i = 0; i < sole.Length - 1; i++)
                {
                    int a = first + 2 * i;
                    faces.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(points);
            m.SetUVs(0, points.ConvertAll(_ => Vector2.zero));
            m.SetColors(points.ConvertAll(_ => paint));
            m.SetTriangles(faces, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One part of the turn that brings an object's top up again.</summary>
        static ValueOutput Upright(FlowGraph g, string axis, float x, float y) =>
            Of(g, typeof(Vector3), axis, x, y, Do(g, typeof(Vector3), "Cross", x - 150, y, Of(g, typeof(Transform), "up", x - 300, y), new Vector3(0, 4, 0)));

        /// <summary>How steep the water is at this z: metres up for each metre towards the beach.</summary>
        static ValueOutput Slope(FlowGraph g, ValueOutput z, float x, float y)
        {
            ValueOutput At(float off, float by)
            {
                var there = Sum(g, z, 1, off, x, by);
                return Level(g, Wave(g, there, x + 200, by), there, x + 1400, by);
            }
            return Times(g, Less(g, At(0.8f, y), At(-0.8f, y + 900), x + 2500, y), null, 1 / 1.6f, x + 2650, y);
        }

        static ScriptGraphAsset StandGraph()
        {
            var g = new FlowGraph { title = "Stand on the board", summary = "A jump onto it, or a moment with both feet on it, stands this player on the surfboard, as a click does." };
            var free = Ask(g, Global(g, "_QWSurfs", -600, 200), false, 0.5f, -300, 0);
            {
                // Head over the deck, and as high as someone who stands on it: eight times in a row, or once on the way down from a jump, before the board slips away.
                ValueOutput Head(string axis, float x, float y) =>
                    Of(g, typeof(Vector3), axis, x + 250, y, Call(g, typeof(Transform), "InverseTransformPoint", x, y, null, Add(g, new GetLocalUserState(), x - 250, y).userPosition).result);
                var t = new Steps(g, Often(g, "next hop", 0.05f, -7000, 2000), -5500);
                var none = Keep(g, "stood", Plain(g, 0, -3200, 3600), -3000, 3400);
                void Must(ValueOutput value, bool above, float than)
                {
                    var ask = Ask(g, value, above, than, t.x, 2000);
                    ask.ifFalse.ConnectToValid(none.assign);
                    t.Next(ask.enter, ask.ifTrue);
                    t.x += 700;
                }
                var moved = Keep(g, "moved", Do(g, typeof(Vector3), "Distance", t.x - 150, 2300, Kept(g, "was", t.x - 350, 2300), Of(g, typeof(Transform), "position", t.x - 350, 2400)), t.x, 2000);
                t.Next(moved.assign, moved.assigned);
                var here = Keep(g, "was", Of(g, typeof(Transform), "position", t.x - 200, 2300), t.x, 2000);
                t.Next(here.assign, here.assigned);
                ValueOutput High(float x, float y) => Of(g, typeof(Vector3), "y", x, y, Add(g, new GetLocalUserState(), x - 200, y).userPosition);
                var drops = Keep(g, "drops", Less(g, KeptAs(g, "high", t.x - 500, 2300), High(t.x - 400, 2500), t.x - 200, 2300), t.x, 2000);
                t.Next(drops.assign, drops.assigned);
                var high = Keep(g, "high", High(t.x - 200, 2300), t.x, 2000);
                t.Next(high.assign, high.assigned);
                t.x += 600;
                Must(Global(g, "_QWSurfs", t.x - 300, 2300), false, 0.5f);
                Must(Do(g, typeof(Mathf), "Abs", t.x - 150, 2300, Head("x", t.x - 700, 2300)), false, 0.4f);
                Must(Head("y", t.x - 700, 2300), true, 1.1f);
                Must(Head("y", t.x - 700, 2300), false, 2.1f);
                Must(Do(g, typeof(Mathf), "Abs", t.x - 150, 2300, Sum(g, Head("z", t.x - 700, 2300), 1, -0.25f, t.x - 300, 2300)), false, 0.9f);
                // Not at once after getting off, and not onto a board someone else is under way on.
                Must(Do(g, typeof(Mathf), "Abs", t.x - 150, 2300, Less(g, Of(g, typeof(Time), "time", t.x - 500, 2300), Global(g, "_QWSurfOff", t.x - 500, 2400), t.x - 300, 2300)), true, 2.5f);
                var theirs = AskWhether(g, Of(g, typeof(Rigidbody), "isKinematic", t.x - 200, 2300, Kept(g, "body", t.x - 400, 2300)), t.x, 2000);
                var still = Ask(g, KeptAs(g, "moved", t.x + 100, 1700), false, 0.03f, t.x + 400, 1500);
                theirs.ifTrue.ConnectToValid(still.enter);
                still.ifFalse.ConnectToValid(none.assign);
                var more = Keep(g, "stood", Plus(g, KeptAs(g, "stood", t.x + 400, 2300), Sum(g, Do(g, typeof(Mathf), "InverseLerp", t.x + 450, 2600, 0.04f, 0.041f, KeptAs(g, "drops", t.x + 200, 2600)), 8, 1, t.x + 600, 2600), t.x + 750, 2300), t.x + 900, 2000);
                still.ifTrue.ConnectToValid(more.assign);
                t.Next(theirs.enter, theirs.ifFalse);
                t.Next(more.assign, more.assigned);
                t.x += 900;
                var sure = Ask(g, KeptAs(g, "stood", t.x - 300, 2300), true, 7.5f, t.x, 2000);
                t.Next(sure.enter, sure.ifTrue);
                sure.ifTrue.ConnectToValid(free.enter);
            }
            var s = new Steps(g, free.ifTrue, 100);
            var start = Keep(g, "stood", Plain(g, 0, s.x - 200, 200), s.x, 0);
            s.Next(start.assign, start.assigned);
            var sit = Call(g, typeof(BSSeat), "_Sit", s.x, 0, Kept(g, "seat", s.x - 200, 200));
            s.Next(sit.enter, sit.exit);
            return SaveGraph("Stand on the surfboard", g);
        }

        const string KeyWord = "qwkeys";
        // One number from 0 to 8: three times left, none or right, plus back, none or ahead.
        const string TellsKeys = "(()=>{if(typeof BS==='undefined')return;const s=BS.Scene.GetInstance(),k=BS.KeyCode;if(!window.qwKeys){const d=(...a)=>a.some(c=>s.IsKeyDown(c))?1:0;"
            + "window.qwKeys=()=>setTimeout(()=>s.SendToVisualScripting('" + KeyWord + "',(d(k.D,k.RightArrow)-d(k.A,k.LeftArrow)+1)*3+d(k.W,k.UpArrow)-d(k.S,k.DownArrow)+1),0);"
            + "s.On('key-press',window.qwKeys);s.On('key-release',window.qwKeys);}window.qwKeys();})()";

        /// <summary>
        /// What this player steers floats with, for all of them: the left stick, also a gamepad's or the one on a phone's screen, and the keys.
        /// No graph can read the keyboard, only the world's page: it is asked to tell which of WASD are down, whenever that changes.
        /// </summary>
        static void Steering()
        {
            var o = new GameObject("Steers floats");
            var kept = Vars(o);
            kept.Set("told", 0f);
            kept.Set("next ask", 5f); // the page loads a little after the world
            Run(o, SteerGraph());
        }

        static ScriptGraphAsset SteerGraph()
        {
            var g = new FlowGraph { title = "Steers floats", summary = "Left stick and WASD, kept for whatever this player rides." };
            InvokeMember Tell(string name, ValueOutput value, float x, float y)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), x, y);
                Give(set, 0, name);
                if (value == null) Give(set, 1, 0f); else value.ConnectToValid(set.inputParameters[1]);
                return set;
            }
            var s = new Steps(g, Add(g, new Start(), -900, -900).trigger, -500);
            foreach (string name in new[] { "_QWStickX", "_QWStickY", "_QWKeysX", "_QWKeysY" }) { var none = Tell(name, null, s.x, -900); s.Next(none.enter, none.exit); }

            var stick = Add(g, new OnControllerAxisUpdate(), -900, 0);
            var left = Ask(g, Sum(g, stick.handSide, 1, 0, -600, 200), false, 0.5f, -300, 0);
            stick.trigger.ConnectToValid(left.enter);
            s = new Steps(g, left.ifTrue, 0);
            foreach (var (name, value) in new[] { ("_QWStickX", stick.xAxis), ("_QWStickY", stick.yAxis) }) { var set = Tell(name, value, s.x, 0); s.Next(set.enter, set.exit); }

            var told = Add(g, new OnJsReturnValue(), -900, 800);
            told.id.SetDefaultValue(KeyWord);
            var number = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), -500, 800);
            told.result.ConnectToValid(number.inputParameters[0]);
            told.trigger.ConnectToValid(number.enter);
            s = new Steps(g, number.exit, -200);
            var heard = Keep(g, "keys", number.result, s.x, 800);
            s.Next(heard.assign, heard.assigned);
            var yes = Keep(g, "told", Plain(g, 1, s.x - 200, 1000), s.x, 800);
            s.Next(yes.assign, yes.assigned);
            s.x += 600;
            foreach (var (name, value) in new[]
            {
                ("_QWKeysX", Sum(g, Do(g, typeof(Mathf), "Floor", s.x - 300, 1100, Sum(g, KeptAs(g, "keys", s.x - 700, 1100), 1 / 3f, 0.01f, s.x - 500, 1100)), 1, -1, s.x - 150, 1100)),
                ("_QWKeysY", Sum(g, Do(g, typeof(Mathf), "Repeat", s.x - 300, 1400, KeptAs(g, "keys", s.x - 700, 1400), 3f), 1, -1, s.x - 150, 1400)),
            })
            {
                var set = Tell(name, value, s.x, 800);
                s.Next(set.enter, set.exit);
            }

            var asks = Ask(g, KeptAs(g, "told", -300, 2000), false, 0.5f, 0, 1800);
            Often(g, "next ask", 3, -1200, 1800).ConnectToValid(asks.enter);
            var page = Add(g, new InjectJS(), 300, 1800);
            page.jsCode.SetDefaultValue(TellsKeys);
            asks.ifTrue.ConnectToValid(page.inputTrigger);
            return SaveGraph("Steers floats", g);
        }

        /// <summary>From -1 to 1: "X" to the right, "Y" ahead.</summary>
        static ValueOutput Steered(FlowGraph g, string way, float x, float y) =>
            Do(g, typeof(Mathf), "Clamp", x, y, Plus(g, Global(g, "_QWStick" + way, x - 400, y), Global(g, "_QWKeys" + way, x - 400, y + 120), x - 150, y), -1f, 1f);

        static ScriptGraphAsset SurfingGraph()
        {
            var g = new FlowGraph { title = "Surfing", summary = "The board under a standing surfer." };
            Type body = typeof(Rigidbody);
            var s = new Steps(g, Often(g, "next surf", SurfTick, -1500, 0), 0);
            void Hold(string name, ValueOutput value) { var keep = Keep(g, name, value, s.x, 0); s.Next(keep.assign, keep.assigned); s.x += 500; }
            InvokeMember Tell(string name, object value, float x, float y)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), x, y);
                Give(set, 0, name);
                if (value is ValueOutput o) o.ConnectToValid(set.inputParameters[1]); else Give(set, 1, value);
                return set;
            }
            SetMember Heavy(float mass, float x, float y)
            {
                var set = Add(g, new SetMember(new Member(body, "mass")), x, y);
                set.valueInputs[set.input.key].SetDefaultValue(mass);
                return set;
            }
            SetVariable Loose(float value, float x, float y) => Keep(g, "loose", Add(g, new Literal(typeof(float), value), x - 200, y + 200).output, x, y);

            var surfs = AskWhether(g, Of(g, typeof(BSSeat), "IsOccupiedByLocalPlayer", -300, 200, Kept(g, "stand", -500, 200)), 0, 0);
            s.Next(surfs.enter, surfs.ifTrue);
            {
                var gone = Ask(g, Global(g, "_QWSurfs", 0, -700), true, 0.5f, 300, -900);
                surfs.ifFalse.ConnectToValid(gone.enter);
                var ends = Tell("_QWSurfs", 0f, 600, -900);
                gone.ifTrue.ConnectToValid(ends.enter);
                var left = Tell("_QWSurfOff", Of(g, typeof(Time), "time", 700, -700), 900, -900);
                ends.exit.ConnectToValid(left.enter);
                var light = Heavy(4, 1200, -900);
                left.exit.ConnectToValid(light.assign);
                light.assigned.ConnectToValid(Loose(1, 1500, -900).assign);
            }
            s.x += 1700;
            var on = Tell("_QWSurfs", 1f, s.x, 0);
            s.Next(on.enter, on.exit);

            var says = Tell("_QWRides", Of(g, typeof(Time), "time", s.x - 200, 250), s.x, 0); // the waves push the board, not the surfer as well
            s.Next(says.enter, says.exit);
            // A guest who sat down took the board over: the surfer takes it back.
            var theirs = AskWhether(g, Of(g, body, "isKinematic", s.x - 200, 200), s.x, 0);
            theirs.ifTrue.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), s.x + 300, -300).enter);
            s.Next(theirs.enter, theirs.ifFalse);
            var ridden = Heavy(1500, s.x, 0); // see Rides the waves
            s.Next(ridden.assign, ridden.assigned);
            var carried = Loose(0, s.x, 0);
            s.Next(carried.assign, carried.assigned);
            s.x += 400;

            ValueOutput Place(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), "position", x, y));
            ValueOutput Way(string side, string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), side, x, y));
            ValueOutput Along(string side, float x, float y) => Do(g, typeof(Vector3), "Dot", x + 150, y, Of(g, body, "linearVelocity", x, y), Of(g, typeof(Transform), side, x, y + 100));
            Hold("ahead", Along("forward", s.x - 300, 250));
            Hold("aside", Along("right", s.x - 300, 250));

            // It stays level and turns as it is steered; the faster, the quicker.
            s.x += 1000;
            Hold("steer x", Steered(g, "X", s.x - 200, 300));
            Hold("steer y", Steered(g, "Y", s.x - 200, 300));
            Hold("turn", Times(g, KeptAs(g, "steer x", s.x - 500, 300), Do(g, typeof(Mathf), "Clamp", s.x - 350, 900, Sum(g, KeptAs(g, "ahead", s.x - 700, 900), 0.2f, 0.8f, s.x - 500, 900), 0.8f, 1.6f), 1, s.x - 200, 300));
            s.x += 600;
            var spin = Triple(g, s.x, 0);
            Upright(g, "x", s.x - 200, 300).ConnectToValid(spin.inputParameters[0]);
            KeptAs(g, "turn", s.x - 200, 500).ConnectToValid(spin.inputParameters[1]);
            Upright(g, "z", s.x - 200, 700).ConnectToValid(spin.inputParameters[2]);
            s.Next(spin.enter, spin.exit);
            var round = Add(g, new SetMember(new Member(body, "angularVelocity")), s.x, 0);
            spin.result.ConnectToValid(round.input);
            s.Next(round.assign, round.assigned);

            // On the sand it is only paddled, down to the water.
            var dry = AskWhether(g, Of(g, body, "useGravity", s.x - 200, 200), s.x, 0);
            s.Next(dry.enter, dry.ifFalse);

            var flat = Keep(g, "pull", Plain(g, 0, s.x + 300, -500), s.x + 500, -700);
            dry.ifTrue.ConnectToValid(flat.assign);
            var bites = Keep(g, "bite", Plain(g, 3, s.x + 700, -500), s.x + 900, -700); // against the friction
            flat.assigned.ConnectToValid(bites.assign);
            var glides = Keep(g, "bite", Plain(g, 1, s.x - 200, 200), s.x, 0);
            s.Next(glides.assign, glides.assigned);

            // Down the face of the wave. Far out it is led back, before the tentacle wakes.
            s.x += 3400;
            var falls = Do(g, typeof(Mathf), "Clamp", s.x - 300, 300, Times(g, Slope(g, Place("z", s.x - 3500, 300), s.x - 3200, 300), null, -9.8f * SurfPull, s.x - 400, 300), -4f, 7f);
            var back = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 1500, -15.5f, -18f, Place("z", s.x - 700, 1500)), null, 4, s.x - 250, 1500);
            Hold("pull", Plus(g, falls, back, s.x - 150, 300));
            // Paddled ahead, or braked and backwards; a wave may be faster than that. The fin holds it against going sideways.
            s.x += 900;
            ValueOutput Drive(float way, string bound, float most, float y) => Times(g, Do(g, typeof(Mathf), "Max", s.x - 900, y, Times(g, KeptAs(g, "steer y", s.x - 1300, y), null, way, s.x - 1050, y), 0f),
                Do(g, typeof(Mathf), bound, s.x - 900, y + 150, Sum(g, KeptAs(g, "ahead", s.x - 1300, y + 150), -1.2f, 1.2f * most, s.x - 1050, y + 150), 0f), 1, s.x - 700, y);
            var paddles = Times(g, Plus(g, Drive(1, "Max", 4.5f, 600), Drive(-1, "Min", -2, 900), s.x - 550, 600), KeptAs(g, "bite", s.x - 700, 1100), 1, s.x - 450, 600);
            var down = Times(g, KeptAs(g, "pull", s.x - 800, 300), Way("forward", "z", s.x - 900, 400), 1, s.x - 600, 300);
            var gains = Times(g, Plus(g, Plus(g, down, paddles, s.x - 400, 300), Times(g, KeptAs(g, "ahead", s.x - 800, 800), null, -0.3f, s.x - 600, 800), s.x - 250, 300), null, SurfTick, s.x - 100, 300);
            var slips = Times(g, KeptAs(g, "aside", s.x - 800, 1000), null, -4.5f * SurfTick, s.x - 600, 1000);
            s.x += 800;
            var push = Triple(g, s.x, 0);
            ValueOutput Both(string axis, float y) => Plus(g, Times(g, gains, Way("forward", axis, s.x - 600, y), 1, s.x - 300, y), Times(g, slips, Way("right", axis, s.x - 600, y + 120), 1, s.x - 300, y + 120), s.x - 150, y);
            Both("x", 300).ConnectToValid(push.inputParameters[0]);
            Give(push, 1, 0f);
            Both("z", 700).ConnectToValid(push.inputParameters[2]);
            bites.assigned.ConnectToValid(push.enter);
            s.Next(push.enter, push.exit);
            var go = Call(g, body, "AddForce", s.x, 0, null, push.result, ForceMode.VelocityChange);
            s.Next(go.enter, go.exit);
            return SaveGraph("Surfing", g);
        }

        /// <summary>The board one sees lies on the slope of the water, and leans into its turns.</summary>
        static ScriptGraphAsset LeanGraph()
        {
            var g = new FlowGraph { title = "Board leans", summary = "Lies on the slope of the water and leans into turns." };
            var s = new Steps(g, Often(g, "next lean", SurfTick, -1500, 0), 3000);
            void Hold(string name, ValueOutput to)
            {
                var keep = Keep(g, name, Do(g, typeof(Mathf), "Lerp", s.x - 100, 300, KeptAs(g, name, s.x - 300, 250), to, 0.15f), s.x, 0);
                s.Next(keep.assign, keep.assigned);
                s.x += 900;
            }
            ValueOutput Way(string side, string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), side, x, y, Kept(g, "board", x - 200, y)));
            var steep = Slope(g, Way("position", "z", -900, 300), -600, 300);
            Hold("nose", Times(g, Times(g, steep, Way("forward", "z", s.x - 700, 500), 1, s.x - 400, 400), null, -85, s.x - 250, 400));
            var rolls = Of(g, typeof(Vector3), "y", s.x - 500, 800, Of(g, typeof(Rigidbody), "angularVelocity", s.x - 650, 800, Kept(g, "body", s.x - 850, 800)));
            Hold("side", Plus(g, Times(g, Times(g, steep, Way("right", "z", s.x - 700, 500), 1, s.x - 400, 400), null, 85, s.x - 300, 400), Times(g, rolls, null, -14, s.x - 300, 800), s.x - 200, 400));
            var tilt = Triple(g, s.x, 0);
            KeptAs(g, "nose", s.x - 200, 300).ConnectToValid(tilt.inputParameters[0]);
            Give(tilt, 1, 0f);
            KeptAs(g, "side", s.x - 200, 400).ConnectToValid(tilt.inputParameters[2]);
            s.Next(tilt.enter, tilt.exit);
            var set = Add(g, new SetMember(new Member(typeof(Transform), "localEulerAngles")), s.x, 0);
            tilt.result.ConnectToValid(set.input);
            s.Next(set.assign, set.assigned);
            return SaveGraph("Board leans", g);
        }
    }
}
