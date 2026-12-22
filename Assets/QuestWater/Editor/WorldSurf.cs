using System;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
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
        const float NoseLifts = 3.2f; // degrees for each metre a second
        const float SurfPull = 7; // times steeper than the water is: else only the highest waves would carry anyone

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
            foreach (string name in new[] { "ahead", "aside", "pull", "turn", "steer x", "steer y", "since", "middle", "tall", "tuck", "air", "flown", "kick", "head x", "head y" }) kept.Set(name, 0f);

            // At speed: a ribbon of foam behind it, spray off its rails, and the rush of the water.
            var foam = MaterialAt("Board wake", "QuestWater/World/Wake");
            var spray = MaterialAt("Board spray", "QuestWater/World/Spray");
            foreach (var m in new[] { foam, spray }) { m.SetTexture("_QWSurf", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Surface.asset")); EditorUtility.SetDirty(m); }
            const int drops = 176;
            var corners = new[] { new Vector3(0, -1), new Vector3(-1, 0), new Vector3(0, 1), new Vector3(1, 0) };
            Draw(board, "Spray", Put(new Mesh
            {
                vertices = Enumerable.Range(0, drops).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                triangles = Enumerable.Range(0, drops).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                bounds = new Bounds(new Vector3(0, 1, -3), new Vector3(8, 4, 10)),
            }, $"{Folder}/Meshes/Board spray.asset"), spray);
            var behind = new GameObject("Wake").AddComponent<TrailRenderer>();
            behind.transform.SetParent(board, false);
            behind.transform.SetLocalPositionAndRotation(new Vector3(0, 0, -0.7f), Quaternion.Euler(90, 0, 0));
            behind.sharedMaterial = foam;
            behind.alignment = LineAlignment.TransformZ;
            behind.time = 3;
            behind.minVertexDistance = 0.5f;
            behind.widthCurve = new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.3f, 1.1f), new Keyframe(1, 2.2f));
            behind.colorGradient = new Gradient { alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0, 1) }, colorKeys = new[] { new GradientColorKey(Color.white, 0) } };
            behind.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            behind.receiveShadows = false;
            behind.emitting = false;
            var rush = Sound(behind.gameObject, "Jet", 0, 2, 22, true, true, true);
            rush.pitch = 0.62f;

            // Only what is seen leans: the board a surfer is held by stays level, for the stomach's sake. Who sits in front leans along, as the
            // nose would come up through them; the seat keeps their view level.
            var look = board.Find("Look").gameObject;
            board.Find("Ride").SetParent(look.transform, true);
            Run(look, LeanGraph());
            var leans = look.GetComponent<Variables>().declarations;
            leans.Set("next lean", 0f);
            leans.Set("nose", 0f);
            leans.Set("side", 0f);
            leans.Set("pace", 0f);
            foreach (string name in new[] { "climbs", "fell", "splash" }) leans.Set(name, 0f);
            var crash = Sound(Place("Lands", Vector3.zero, board), "Water stirs", 1.6f, 3, 30, false, false);
            crash.pitch = 0.8f;
            leans.Set("crash", crash);
            leans.Set("then", 0f);
            leans.Set("was", look.transform.position);
            leans.Set("board", board);
            leans.Set("body", board.GetComponent<Rigidbody>());
            leans.Set("wake", behind);
            leans.Set("rush", rush);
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
            Often(g, "next ask", 3, -1200, 1800, kept: true).ConnectToValid(asks.enter);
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
            var began = Keep(g, "since", Do(g, typeof(Mathf), "Lerp", s.x - 200, 300, Of(g, typeof(Time), "time", s.x - 400, 300), KeptAs(g, "since", s.x - 400, 400), Global(g, "_QWSurfs", s.x - 400, 500)), s.x, 0);
            s.Next(began.assign, began.assigned);
            var on = Tell("_QWSurfs", 1f, s.x, 0);
            s.Next(on.enter, on.exit);

            var says = Tell("_QWRides", Of(g, typeof(Time), "time", s.x - 200, 250), s.x, 0); // the waves push the board, not the surfer as well
            s.Next(says.enter, says.exit);
            var sails = SaysAfloat(g, s.x, 0);
            s.Next(sails.enter, sails.exit);
            s.x += 1200;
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

            // The surfer's own body: leaning over to a side steers as well, and who crouches goes faster. Both against how they stood at first.
            s.x += 1000;
            foreach (var (name, axis) in new[] { ("head x", "x"), ("head y", "y") })
                Hold(name, Of(g, typeof(Vector3), axis, s.x - 100, 300, Call(g, typeof(Transform), "InverseTransformPoint", s.x - 300, 300, null, Add(g, new GetLocalUserState(), s.x - 550, 300).userPosition).result));
            ValueOutput Settles(float then, float y) => Do(g, typeof(Mathf), "Lerp", s.x - 250, y, 1f, then, Do(g, typeof(Mathf), "InverseLerp", s.x - 400, y, 1f, 1.1f, Less(g, Of(g, typeof(Time), "time", s.x - 700, y), KeptAs(g, "since", s.x - 700, y + 100), s.x - 550, y)));
            Hold("middle", Do(g, typeof(Mathf), "Lerp", s.x - 100, 300, KeptAs(g, "middle", s.x - 300, 300), KeptAs(g, "head x", s.x - 300, 400), Settles(0.003f, 500)));
            Hold("tall", Do(g, typeof(Mathf), "Max", s.x - 50, 300, KeptAs(g, "head y", s.x - 300, 200), Do(g, typeof(Mathf), "Lerp", s.x - 100, 300, KeptAs(g, "tall", s.x - 300, 300), KeptAs(g, "head y", s.x - 300, 400), Settles(0.001f, 500))));
            Hold("tuck", Do(g, typeof(Mathf), "InverseLerp", s.x - 100, 300, 0.15f, 0.45f, Less(g, KeptAs(g, "tall", s.x - 400, 300), KeptAs(g, "head y", s.x - 400, 400), s.x - 250, 300)));
            var off = Less(g, KeptAs(g, "head x", s.x - 1000, 1200), KeptAs(g, "middle", s.x - 1000, 1300), s.x - 850, 1200);
            var leans = Times(g, Less(g, off, Do(g, typeof(Mathf), "Clamp", s.x - 700, 1300, off, -0.05f, 0.05f), s.x - 550, 1200), null, 5, s.x - 400, 1200); // the first 5 cm are only balance
            Hold("steer x", Do(g, typeof(Mathf), "Clamp", s.x - 100, 300, Plus(g, Steered(g, "X", s.x - 400, 300), leans, s.x - 250, 300), -1f, 1f));
            Hold("steer y", Steered(g, "Y", s.x - 200, 300));
            // In the air nothing holds it, but it spins easily. How long it flew pays when it lands.
            Hold("air", Do(g, typeof(Mathf), "InverseLerp", s.x - 100, 300, -0.08f, -0.2f, KeptAs(g, "under", s.x - 300, 300)));
            var lands = Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 700, 0.5f, 0.4f, KeptAs(g, "air", s.x - 600, 700));
            Hold("kick", Times(g, lands, Do(g, typeof(Mathf), "Min", s.x - 300, 500, Times(g, Do(g, typeof(Mathf), "Max", s.x - 500, 500, Sum(g, KeptAs(g, "flown", s.x - 800, 500), 1, -0.25f, s.x - 650, 500), 0f), null, 5, s.x - 400, 500), 4f), 1, s.x - 150, 300));
            Hold("flown", Times(g, Sum(g, KeptAs(g, "flown", s.x - 600, 300), 1, SurfTick, s.x - 450, 300), Sum(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 500, 800, 0.5f, 0.4f, KeptAs(g, "air", s.x - 700, 800)), -1, 1, s.x - 350, 800), 1, s.x - 200, 300));
            // It stays level and turns as it is steered; the faster, the quicker.
            Hold("turn", Do(g, typeof(Mathf), "Lerp", s.x - 50, 300, KeptAs(g, "turn", s.x - 300, 200), Times(g, Times(g, KeptAs(g, "steer x", s.x - 700, 300), Sum(g, KeptAs(g, "air", s.x - 900, 500), 1.2f, 1, s.x - 700, 500), 1, s.x - 500, 300),
                Do(g, typeof(Mathf), "Clamp", s.x - 350, 900, Sum(g, KeptAs(g, "ahead", s.x - 700, 900), 0.2f, 0.8f, s.x - 500, 900), 0.8f, 1.9f), 1, s.x - 200, 300), 0.3f));
            s = Fork(s, KeptAs(g, "borne", s.x, 300), false, 0.5f, 0).yes; // on the great wave, see WaveRideGraph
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

            // Down the face of the wave, where waves break. Further out nothing pulls at it: there it goes where it is steered.
            s.x += 3400;
            var falls = Do(g, typeof(Mathf), "Clamp", s.x - 300, 300, Times(g, Slope(g, Place("z", s.x - 3500, 300), s.x - 3200, 300), null, -9.8f * SurfPull, s.x - 400, 300), -3f, 12f);
            Hold("pull", Plus(g, Times(g, falls, InSurf(g, Place("x", s.x - 2300, 1500), Place("z", s.x - 2300, 1800), 2, s.x - 2000, 1500), 1, s.x - 250, 300), KeptAs(g, "tube pull", s.x - 250, 500), s.x - 100, 300));
            // On sand, where it bites three times as hard, only half as fast.
            // Paddled ahead, or braked and backwards; a wave may be faster than that. The fin holds it against going sideways.
            s.x += 900;
            ValueOutput Down(float y) => Sum(g, KeptAs(g, "air", s.x - 900, y), -1, 1, s.x - 750, y); // 1 on the water
            ValueOutput Drive(float way, string bound, float most, float slower, float y) => Times(g, Do(g, typeof(Mathf), "Max", s.x - 900, y, Times(g, KeptAs(g, "steer y", s.x - 1300, y), null, way, s.x - 1050, y), 0f),
                Do(g, typeof(Mathf), bound, s.x - 900, y + 150, Less(g, Sum(g, KeptAs(g, "ahead", s.x - 1300, y + 150), -1.2f, 1.2f * (most + slower), s.x - 1150, y + 150), Times(g, KeptAs(g, "bite", s.x - 1300, y + 220), null, 1.2f * slower, s.x - 1150, y + 220), s.x - 1050, y + 150), 0f), 1, s.x - 700, y);
            var paddles = Times(g, Plus(g, Times(g, Drive(1, "Max", 9, 2, 600), Sum(g, KeptAs(g, "tuck", s.x - 1200, 1300), 0.5f, 1, s.x - 1050, 1300), 1, s.x - 650, 650), Drive(-1, "Min", -2, 0, 900), s.x - 550, 600), KeptAs(g, "bite", s.x - 700, 1100), 1, s.x - 450, 600);
            var down = Times(g, KeptAs(g, "pull", s.x - 800, 300), Way("forward", "z", s.x - 900, 400), 1, s.x - 600, 300);
            var gains = Times(g, Plus(g, Plus(g, down, paddles, s.x - 400, 300), Times(g, KeptAs(g, "ahead", s.x - 800, 800), Sum(g, KeptAs(g, "tuck", s.x - 1000, 900), 0.1f, -0.2f, s.x - 800, 900), 1, s.x - 600, 800), s.x - 250, 300), Down(1500), SurfTick, s.x - 100, 300);
            // The fin holds it, and turns what would slip away into way ahead, as much as keeps the speed: carving costs next to none.
            var slips = Times(g, Times(g, KeptAs(g, "aside", s.x - 900, 1000), Sum(g, KeptAs(g, "tube takes", s.x - 1000, 1150), -0.9f, 1, s.x - 850, 1150), 1, s.x - 700, 1000), Down(1700), -5.5f * SurfTick, s.x - 600, 1000);
            var held = Add(g, new ScalarDivide(), s.x - 450, 2100);
            KeptAs(g, "aside", s.x - 700, 2100).ConnectToValid(held.dividend);
            Do(g, typeof(Mathf), "Max", s.x - 600, 2200, KeptAs(g, "ahead", s.x - 800, 2200), 3f).ConnectToValid(held.divisor);
            // Crouched it goes on where paddling ends.
            gains = Plus(g, gains, Times(g, Times(g, KeptAs(g, "tuck", s.x - 500, 2300), Do(g, typeof(Mathf), "Max", s.x - 500, 2400, KeptAs(g, "steer y", s.x - 700, 2400), 0f), 1, s.x - 350, 2300), Down(2500), 3.5f * SurfTick, s.x - 200, 2300), s.x - 300, 1800);
            gains = Plus(g, Plus(g, gains, KeptAs(g, "kick", s.x - 400, 1900), s.x - 250, 1900), Times(g, slips, held.quotient, -0.9f, s.x - 250, 2000), s.x - 50, 1900);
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

        /// <summary>Says that this player rides this now, and whether it is under way: the tentacle leaves them alone, and the shark while they move.</summary>
        static (ControlInput enter, ControlOutput exit) SaysAfloat(FlowGraph g, float x, float y)
        {
            InvokeMember Says(string name, float at)
            {
                var says = SetGlobal(g, "SetGlobalFloat", typeof(float), at, y);
                Give(says, 0, name);
                Of(g, typeof(Time), "time", at - 200, y + 200).ConnectToValid(says.inputParameters[1]);
                return says;
            }
            var rides = Says("_QWAfloat", x);
            var moves = Says("_QWUnderWay", x + 800);
            var fast = Ask(g, Do(g, typeof(Vector3), "Magnitude", x + 300, y + 300, Do(g, typeof(Vector3), "ProjectOnPlane", x + 200, y + 300, Of(g, typeof(Rigidbody), "linearVelocity", x, y + 300), Vector3.up)), true, 1.5f, x + 500, y);
            rides.exit.ConnectToValid(fast.enter);
            fast.ifTrue.ConnectToValid(moves.enter);
            var join = Add(g, new Sequence { outputCount = 1 }, x + 1100, y);
            moves.exit.ConnectToValid(join.enter);
            fast.ifFalse.ConnectToValid(join.enter);
            return (rides.enter, join.multiOutputs[0]);
        }

        /// <summary>Seconds since this player last rode the board or a ring; or, by "_QWUnderWay", since it last moved faster than it drifts.</summary>
        static ValueOutput Afloat(FlowGraph g, float x, float y, string what = "_QWAfloat") =>
            Do(g, typeof(Mathf), "Abs", x, y, Less(g, Of(g, typeof(Time), "time", x - 400, y), Global(g, what, x - 400, y + 100), x - 200, y));

        /// <summary>1 while this player rides something, else 0.</summary>
        static ValueOutput Riding(FlowGraph g, float x, float y) => Do(g, typeof(Mathf), "InverseLerp", x, y, 0.6f, 0.5f, Afloat(g, x - 200, y));

        /// <summary>
        /// The open sea under the board, where the solver's water ends: how much of that there is here (0 to 1), how high the water stands
        /// and how steep it is along the way of the swell. The main wave and its first overtone, as SeaAt() in Swell.hlsl draws them.
        /// </summary>
        static ScriptGraphAsset SwellGraph(bool board)
        {
            string title = board ? "Open sea under the board" : "Open sea under a float";
            var g = new FlowGraph { title = title, summary = "How high and how steep the swell is under what one rides." };
            ValueOutput At(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), "position", x, y));
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Part(ValueOutput a, float over, ValueOutput b, float x, float y) { var d = Add(g, new ScalarDivide(), x, y); a.ConnectToValid(d.dividend); b.ConnectToValid(d.divisor); return d.quotient; }
            void Tell(Steps s, string name, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(set, 0, name);
                value.ConnectToValid(set.inputParameters[1]);
                if (board) s.Next(set.enter, set.exit);
                var keep = Keep(g, name, value, s.x += 300, 0);
                s.Next(keep.assign, keep.assigned);
                s.x += 400;
            }
            var s = new Steps(g, Often(g, "next swell", SurfTick, -1500, 0, slower: Do(g, typeof(Mathf), "Lerp", -1600, 200, 0.2f, SurfTick, Sum(g, KeptAs(g, "_QWSwellOpen", -1900, 200), 1000, 0, -1750, 200))), 0);
            ValueOutput Out(float y) => M("Max", -300, y, M("Abs", -450, y, At("x", -800, y)), M("Abs", -450, y + 100, At("z", -800, y + 100)));
            Tell(s, "_QWSwellOpen", M("InverseLerp", 0, 300, 28f, 34f, Out(300)));
            var far = Ask(g, KeptAs(g, "_QWSwellOpen", s.x - 200, 200), true, 0.001f, s.x, 0);
            s.Next(far.enter, far.ifTrue);
            s.x += 3500;
            // In the lee of the island there is less of it, and none is drawn where the far sea's points lie too far apart for waves.
            var along = Plus(g, Times(g, At("x", 0, 900), null, SwellWay.x, 300, 900), Sum(g, At("z", 0, 1050), SwellWay.y, -SwellWay.x - 9.5f * SwellWay.y, 300, 1050), 450, 900);
            var across = M("Abs", 600, 1200, Plus(g, Times(g, At("x", 0, 1200), null, -SwellWay.y, 300, 1200), Sum(g, At("z", 0, 1350), SwellWay.x, SwellWay.y - 9.5f * SwellWay.x, 300, 1350), 450, 1200));
            var wide = Sum(g, M("Max", 600, 1500, along, 0f), 0.12f, 19, 750, 1500);
            var shade = Times(g, Times(g, M("SmoothStep", 900, 900, 0f, 1f, M("InverseLerp", 750, 900, 2f, 16f, along)), Sum(g, M("SmoothStep", 1100, 1200, 0f, 1f, M("InverseLerp", 950, 1200, 0.55f, 1.25f, Part(across, 1, wide, 850, 1350))), -1, 1, 1250, 1200), 1, 1400, 900),
                M("Exp", 1250, 1500, Times(g, M("Max", 1000, 1500, along, 0f), null, -1 / 120f, 1100, 1500)), 1, 1550, 900);
            var away = M("Max", 500, 1800, Sum(g, Out(1800), 1, -36, 300, 1800), 0f);
            var keeps = Times(g, M("Exp", 800, 1800, Times(g, away, null, -1 / 220f, 650, 1800)), Sum(g, M("SmoothStep", 900, 1950, 0f, 1f, M("InverseLerp", 750, 1950, 40f, 160f, away)), -1, 1, 1050, 1950), 1, 1200, 1800);
            var high = Times(g, Times(g, High(g, 900, 2200), Sum(g, shade, -0.8f, 1, 1700, 900), 0.141f, 1850, 1800), keeps, 1, 2000, 1800);
            var turn = Less(g, Global(g, "_QWWaveNow", 1500, 2500), Sum(g, Times(g, Plus(g, Times(g, At("x", 1000, 2600), null, SwellWay.x, 1300, 2600), Times(g, At("z", 1000, 2750), null, SwellWay.y, 1300, 2750), 1450, 2600), Global(g, "_QWSwellK", 1450, 2800), 1, 1600, 2600), 1, 0.17f, 1750, 2600), 1900, 2500);
            ValueOutput Round(string what, float y) => M(what, 2200, y, Times(g, turn, null, 2 * Mathf.PI, 2050, y));
            var top = Round("Cos", 2500);
            Tell(s, "_QWSwellUnder", Plus(g, Times(g, high, Sum(g, Times(g, top, Sum(g, top, 0.48f, 1, 2350, 2600), 1, 2500, 2500), 1, -0.24f, 2650, 2500), 1, 2800, 2300), Times(g, Global(g, "_QWSetTide", 2600, 2800), null, 0.1f, 2750, 2800), 3000, 2300));
            Tell(s, "_QWSwellSlope", Times(g, Times(g, high, Global(g, "_QWSwellK", 2600, 3000), 2 * Mathf.PI, 2800, 3000), Times(g, Round("Sin", 3100), Sum(g, top, 0.96f, 1, 2350, 3200), 1, 2600, 3100), 1, 3000, 3000));
            return SaveGraph(title, g);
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
            // How steep it is along one of the board's sides, in the solver's waves or in those of the open sea.
            ValueOutput Rises(string side, float x, float y) => Do(g, typeof(Mathf), "Lerp", x, y, Times(g, steep, Way(side, "z", x - 400, y + 100), 1, x - 150, y),
                Times(g, Global(g, "_QWSwellSlope", x - 500, y + 250), Plus(g, Times(g, Way(side, "x", x - 800, y + 350), null, SwellWay.x, x - 500, y + 350), Times(g, Way(side, "z", x - 800, y + 450), null, SwellWay.y, x - 500, y + 450), x - 350, y + 350), 1, x - 150, y + 250),
                Global(g, "_QWSwellOpen", x - 200, y + 400));
            // The way made since the last look, as others see the board move and not its speed.
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            ValueOutput There(float x, float y) => Of(g, typeof(Transform), "position", x, y, Kept(g, "board", x - 200, y));
            var pace = Add(g, new ScalarDivide(), s.x - 300, 700);
            Do(g, typeof(Vector3), "Dot", s.x - 450, 700, Of(g, typeof(Transform), "forward", s.x - 700, 700, Kept(g, "board", s.x - 900, 700)), Do(g, typeof(Vector3), "op_Subtraction", s.x - 600, 850, There(s.x - 800, 850), Kept(g, "was", s.x - 800, 1000))).ConnectToValid(pace.dividend);
            Do(g, typeof(Mathf), "Max", s.x - 450, 1100, Less(g, Now(s.x - 800, 1100), KeptAs(g, "then", s.x - 800, 1200), s.x - 600, 1100), 0.01f).ConnectToValid(pace.divisor);
            Hold("pace", Do(g, typeof(Mathf), "Clamp", s.x - 200, 700, pace.quotient, -3f, 15f));
            // How fast it goes up or down, the same way. When a fall ends it splashes.
            var climb = Add(g, new ScalarDivide(), s.x - 300, 700);
            Less(g, Of(g, typeof(Vector3), "y", s.x - 600, 700, There(s.x - 800, 700)), Of(g, typeof(Vector3), "y", s.x - 600, 850, Kept(g, "was", s.x - 800, 850)), s.x - 450, 700).ConnectToValid(climb.dividend);
            Do(g, typeof(Mathf), "Max", s.x - 450, 1100, Less(g, Now(s.x - 800, 1100), KeptAs(g, "then", s.x - 800, 1200), s.x - 600, 1100), 0.01f).ConnectToValid(climb.divisor);
            var before = Keep(g, "fell", KeptAs(g, "climbs", s.x - 200, 300), s.x, 0);
            s.Next(before.assign, before.assigned);
            Hold("climbs", Do(g, typeof(Mathf), "Clamp", s.x - 200, 700, Sum(g, climb.quotient, 2.5f, 0, s.x - 250, 700), -30f, 30f)); // smoothed: nearer to what it is than to what it was
            {
                var hard = Ask(g, Times(g, Sum(g, KeptAs(g, "fell", s.x - 500, -500), -1, -1.6f, s.x - 350, -500), Do(g, typeof(Mathf), "InverseLerp", s.x - 350, -350, 0f, 0.1f, Less(g, KeptAs(g, "climbs", s.x - 650, -350), Sum(g, KeptAs(g, "fell", s.x - 800, -250), 1, 0.5f, s.x - 650, -250), s.x - 500, -350)), 1, s.x - 200, -500), true, 0.01f, s.x, 0);
                s.Next(hard.enter, hard.ifTrue);
                var ready = Ask(g, KeptAs(g, "splash", s.x - 200, -700), false, 0.35f, s.x, -500);
                hard.ifTrue.ConnectToValid(ready.enter);
                var up = Keep(g, "splash", Plain(g, 1, s.x + 200, -300), s.x + 300, -500);
                ready.ifTrue.ConnectToValid(up.assign);
                var sound = Call(g, typeof(AudioSource), "Play", s.x + 600, -500, Kept(g, "crash", s.x + 400, -300));
                up.assigned.ConnectToValid(sound.enter);
                var join = Add(g, new Sequence { outputCount = 1 }, s.x + 900, 0);
                sound.exit.ConnectToValid(join.enter);
                ready.ifFalse.ConnectToValid(join.enter);
                hard.ifFalse.ConnectToValid(join.enter);
                s.last = join.multiOutputs[0];
                s.x += 1200;
                var fades = Keep(g, "splash", Times(g, KeptAs(g, "splash", s.x - 400, 300), null, 0.92f, s.x - 200, 300), s.x, 0);
                s.Next(fades.assign, fades.assigned);
            }
            foreach (var (name, value) in new[] { ("was", There(s.x - 200, 300)), ("then", Now(s.x - 200, 500)) }) { var keep = Keep(g, name, value, s.x, 0); s.Next(keep.assign, keep.assigned); }
            s.x += 900;
            // On the great wave it lies down its face.
            ValueOutput Steep(string side, float by, float x, float y) => Times(g, Do(g, typeof(Mathf), "Atan", x, y, Times(g, Global(g, "_QWWaveSlope", x - 500, y), Plus(g, Times(g, Way(side, "x", x - 900, y + 150), null, SwellWay.x, x - 600, y + 150), Times(g, Way(side, "z", x - 900, y + 250), null, SwellWay.y, x - 600, y + 250), x - 450, y + 150), 1, x - 200, y)), null, by * Mathf.Rad2Deg, x + 150, y);
            // Its nose rises with its speed, and dips little even on the steep face of a wave.
            var lies = Times(g, Rises("forward", s.x - 400, 1400), null, -85, s.x - 250, 400);
            Hold("nose", Less(g, Plus(g, Steep("forward", -0.85f, s.x - 400, 2200), Do(g, typeof(Mathf), "Min", s.x - 150, 400, lies, Times(g, lies, null, 0.25f, s.x - 200, 600)), s.x - 120, 450),
                Do(g, typeof(Mathf), "Clamp", s.x - 150, 900, Sum(g, KeptAs(g, "pace", s.x - 500, 900), NoseLifts, -NoseLifts, s.x - 300, 900), 0f, 18f), s.x - 100, 500));
            var rolls = Of(g, typeof(Vector3), "y", s.x - 500, 800, Of(g, typeof(Rigidbody), "angularVelocity", s.x - 650, 800, Kept(g, "body", s.x - 850, 800)));
            Hold("side", Plus(g, Plus(g, Steep("right", 0.6f, s.x - 400, 2200), Times(g, Rises("right", s.x - 400, 1400), null, 85, s.x - 300, 400), s.x - 250, 350), Times(g, rolls, null, -14, s.x - 300, 800), s.x - 200, 400));
            var tilt = Triple(g, s.x, 0);
            KeptAs(g, "nose", s.x - 200, 300).ConnectToValid(tilt.inputParameters[0]);
            Give(tilt, 1, 0f);
            KeptAs(g, "side", s.x - 200, 400).ConnectToValid(tilt.inputParameters[2]);
            s.Next(tilt.enter, tilt.exit);
            var set = Add(g, new SetMember(new Member(typeof(Transform), "localEulerAngles")), s.x, 0);
            tilt.result.ConnectToValid(set.input);
            s.Next(set.assign, set.assigned);
            // Round the surfer's feet, not round its middle.
            var rise = Triple(g, s.x, 0);
            Give(rise, 0, 0f);
            Times(g, KeptAs(g, "nose", s.x - 300, 300), null, Stance.z * Mathf.Deg2Rad, s.x - 150, 300).ConnectToValid(rise.inputParameters[1]);
            Give(rise, 2, 0f);
            s.Next(rise.enter, rise.exit);
            var moves = Add(g, new SetMember(new Member(typeof(Transform), "localPosition")), s.x, 0);
            rise.result.ConnectToValid(moves.input);
            s.Next(moves.assign, moves.assigned);
            // What it leaves behind at speed, see SprayWorld.shader.
            s.x += 400;
            foreach (var (name, value) in new[] { ("_QWBoardPace", KeptAs(g, "pace", s.x - 200, 300)), ("_QWBoardLands", KeptAs(g, "splash", s.x - 200, 400)), ("_QWBoardTurn", Times(g, KeptAs(g, "side", s.x - 300, 500), null, -1 / 14f, s.x - 100, 500)) })
            {
                var tell = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(tell, 0, name);
                value.ConnectToValid(tell.inputParameters[1]);
                s.Next(tell.enter, tell.exit);
            }
            var loud = Add(g, new SetMember(new Member(typeof(AudioSource), "volume")), s.x, 0);
            Kept(g, "rush", s.x - 200, 200).ConnectToValid(loud.target);
            Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 250, 400, 2.5f, 9f, KeptAs(g, "pace", s.x - 400, 400)), null, 0.55f * Loud, s.x - 100, 400).ConnectToValid(loud.input);
            s.Next(loud.assign, loud.assigned);
            s.x += 300;
            var fast = Ask(g, KeptAs(g, "pace", s.x - 200, 200), true, 2.2f, s.x, 0);
            s.Next(fast.enter, fast.ifTrue);
            foreach (bool on in new[] { true, false })
            {
                var lays = Add(g, new SetMember(new Member(typeof(TrailRenderer), "emitting")), s.x + 400, on ? 0 : 400);
                Kept(g, "wake", s.x + 200, on ? 200 : 600).ConnectToValid(lays.target);
                lays.valueInputs[lays.input.key].SetDefaultValue(on);
                (on ? fast.ifTrue : fast.ifFalse).ConnectToValid(lays.assign);
            }
            return SaveGraph("Board leans", g);
        }
    }
}
