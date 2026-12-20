using System;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Surfing. A click on the middle or back of the board stands the player on it, held by an attachment, not a seat. The board slides down
    /// the face of the wave, keeps its way through the fin, and turns to where the surfer looks or leans. A jump gets off.
    /// </summary>
    public static partial class WorldSetup
    {
        static readonly Vector3 Stance = new(0, 0.045f, -0.3f); // on the board
        const float SurfTick = 0.033f;
        const float SurfPull = 4; // times steeper than the water is: else only the highest waves would carry anyone

        static void Surfed(Transform board)
        {
            var stand = new GameObject("Stand") { layer = 5 }; // the pointer looks at this layer only
            stand.transform.SetParent(board, false);
            stand.transform.localPosition = Stance;
            var box = stand.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.55f, 0.3f, 1.05f);
            box.center = new Vector3(0, 0.08f, -0.1f);
            var hold = stand.AddComponent<BSAttachedObject>();
            Set(hold, "attachmentType", p => p.intValue = (int)AttachmentType.Physics);
            Set(hold, "avatarAttachmentType", p => p.intValue = (int)AvatarAttachmentType.AvatarAttachTo);
            Set(hold, "jointAvatar", p => p.boolValue = true);
            Set(hold, "isSeat", p => p.boolValue = false);
            Set(hold, "unseatOnMove", p => p.boolValue = false);
            Set(hold, "unseatOnJump", p => p.boolValue = true);
            Run(stand, StandGraph());

            Run(board.gameObject, SurfingGraph());
            var kept = board.GetComponent<Variables>().declarations;
            kept.Set("stand", stand);
            kept.Set("next surf", 0f);
            foreach (string name in new[] { "ahead", "aside", "pull", "turn" }) kept.Set(name, 0f);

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
            var g = new FlowGraph { title = "Stand on the board", summary = "A click stands this player on the surfboard." };
            var s = new Steps(g, Add(g, new OnClick(), -600, 0).trigger, -300);
            var free = Ask(g, Global(g, "_QWSurfs", -600, 200), false, 0.5f, s.x, 0);
            s.Next(free.enter, free.ifTrue);
            var hold = Add(g, new AttachToPlayer(), s.x, 0);
            s.Next(hold.inputTrigger, hold.outputTrigger);
            void Tell(string name, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(set, 0, name);
                if (value == null) Give(set, 1, 1f); else value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
            }
            Tell("_QWSurfAt", Of(g, typeof(Time), "time", s.x, 200));
            Tell("_QWSurfs", null);
            return SaveGraph("Stand on the surfboard", g);
        }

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

            var surfs = Ask(g, Global(g, "_QWSurfs", -300, 200), true, 0.5f, 0, 0);
            s.Next(surfs.enter, surfs.ifTrue);

            // Whoever jumped is above the board or beside it. Nobody says so: this attachment holds on for the other players until it is told.
            ValueOutput Head(string axis, float x, float y) =>
                Of(g, typeof(Vector3), axis, x + 250, y, Call(g, typeof(Transform), "InverseTransformPoint", x, y, null, Add(g, new GetLocalUserState(), x - 250, y).userPosition).result);
            ValueOutput Part(string axis, float plus, float by, float x, float y) =>
                Times(g, Do(g, typeof(Mathf), "Abs", x + 600, y, Sum(g, Head(axis, x, y), 1, plus, x + 400, y)), null, by, x + 700, y);
            s.x += 300;
            var off = Do(g, typeof(Mathf), "Max", s.x + 1300, 300, Do(g, typeof(Mathf), "Max", s.x + 1100, 300, Part("x", 0, 1 / 1.1f, s.x, 300), Part("z", -Stance.z, 1 / 1.2f, s.x, 600)), Part("y", 0, 1 / 2.25f, s.x, 900));
            var sure = Do(g, typeof(Mathf), "InverseLerp", s.x + 1100, 1200, 1f, 1.01f, Less(g, Of(g, typeof(Time), "time", s.x + 800, 1200), Global(g, "_QWSurfAt", s.x + 800, 1300), s.x + 950, 1200));
            s.x += 1700;
            var gone = Ask(g, Times(g, off, sure, 1, s.x - 200, 300), true, 1f, s.x, 0);
            s.Next(gone.enter, gone.ifFalse);
            {
                var release = Add(g, new DetachFromPlayer(), s.x, -900);
                Kept(g, "stand", s.x - 200, -750).ConnectToValid(release.target);
                gone.ifTrue.ConnectToValid(release.inputTrigger);
                var ends = Tell("_QWSurfs", 0f, s.x + 300, -900);
                release.outputTrigger.ConnectToValid(ends.enter);
                var light = Heavy(4, s.x + 600, -900);
                ends.exit.ConnectToValid(light.assign);
                light.assigned.ConnectToValid(Loose(1, s.x + 900, -900).assign);
            }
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

            // It turns level and to where the surfer looks, or leans to a side; the faster, the quicker.
            s.x += 1000;
            ValueOutput Yaw(ValueOutput of, float x, float y) => Of(g, typeof(Vector3), "y", x, y, of);
            var looks = Do(g, typeof(Mathf), "DeltaAngle", s.x - 700, 300, Yaw(Of(g, typeof(Transform), "eulerAngles", s.x - 1100, 300), s.x - 900, 300),
                Yaw(Of(g, typeof(Quaternion), "eulerAngles", s.x - 1100, 450, Add(g, new GetLocalUserState(), s.x - 1300, 450).userRotation), s.x - 900, 450));
            var leans = Do(g, typeof(Mathf), "Clamp", s.x - 500, 700, Times(g, Head("x", s.x - 1200, 700), null, 4, s.x - 700, 700), -1f, 1f);
            var turns = Plus(g, Do(g, typeof(Mathf), "Clamp", s.x - 500, 300, Times(g, looks, null, 1 / 45f, s.x - 600, 300), -1f, 1f), leans, s.x - 350, 300);
            Hold("turn", Times(g, turns, Do(g, typeof(Mathf), "Clamp", s.x - 350, 900, Sum(g, KeptAs(g, "ahead", s.x - 700, 900), 0.2f, 0.5f, s.x - 500, 900), 0.4f, 1.5f), 1, s.x - 200, 300));
            s.x += 600;
            var spin = Triple(g, s.x, 0);
            Upright(g, "x", s.x - 200, 300).ConnectToValid(spin.inputParameters[0]);
            KeptAs(g, "turn", s.x - 200, 500).ConnectToValid(spin.inputParameters[1]);
            Upright(g, "z", s.x - 200, 700).ConnectToValid(spin.inputParameters[2]);
            s.Next(spin.enter, spin.exit);
            var round = Add(g, new SetMember(new Member(body, "angularVelocity")), s.x, 0);
            spin.result.ConnectToValid(round.input);
            s.Next(round.assign, round.assigned);

            // On the sand it only slides to a stop.
            var dry = AskWhether(g, Of(g, body, "useGravity", s.x - 200, 200), s.x, 0);
            s.Next(dry.enter, dry.ifFalse);

            // Down the face of the wave. Far out it is led back, before the tentacle wakes.
            s.x += 3400;
            var falls = Do(g, typeof(Mathf), "Clamp", s.x - 300, 300, Times(g, Slope(g, Place("z", s.x - 3500, 300), s.x - 3200, 300), null, -9.8f * SurfPull, s.x - 400, 300), -4f, 7f);
            var back = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 400, 1500, -15.5f, -18f, Place("z", s.x - 700, 1500)), null, 4, s.x - 250, 1500);
            Hold("pull", Plus(g, falls, back, s.x - 150, 300));
            // It paddles by itself up to a walk, so there is a way out to the waves; the fin holds it against going sideways.
            s.x += 900;
            var paddles = Do(g, typeof(Mathf), "Max", s.x - 500, 600, Sum(g, KeptAs(g, "ahead", s.x - 800, 600), -1.2f, 1.2f * 1.8f, s.x - 650, 600), 0f);
            var down = Times(g, KeptAs(g, "pull", s.x - 800, 300), Way("forward", "z", s.x - 900, 400), 1, s.x - 600, 300);
            var gains = Times(g, Plus(g, Plus(g, down, paddles, s.x - 400, 300), Times(g, KeptAs(g, "ahead", s.x - 800, 800), null, -0.3f, s.x - 600, 800), s.x - 250, 300), null, SurfTick, s.x - 100, 300);
            var slips = Times(g, KeptAs(g, "aside", s.x - 800, 1000), null, -4.5f * SurfTick, s.x - 600, 1000);
            s.x += 800;
            var push = Triple(g, s.x, 0);
            ValueOutput Both(string axis, float y) => Plus(g, Times(g, gains, Way("forward", axis, s.x - 600, y), 1, s.x - 300, y), Times(g, slips, Way("right", axis, s.x - 600, y + 120), 1, s.x - 300, y + 120), s.x - 150, y);
            Both("x", 300).ConnectToValid(push.inputParameters[0]);
            Give(push, 1, 0f);
            Both("z", 700).ConnectToValid(push.inputParameters[2]);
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
