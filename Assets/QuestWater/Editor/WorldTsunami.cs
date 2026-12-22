using System;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// The great wave. A button behind the sea board lets it loose, which only an admin of this space gets to see. It goes by the clock that all
    /// share, so it is the same wave for everybody; the shaders draw it (Swell.hlsl), here is what it does to players and things.
    /// </summary>
    public static partial class WorldSetup
    {
        const string WaveWord = "beachwave";
        const float WaveFrom = 320, WavePace = 11, WaveLasts = 62; // as in Swell.hlsl

        static void Tsunami(Transform board)
        {
            var o = new GameObject("Great wave");
            Run(o, WaveGraph());
            var kept = Vars(o);
            foreach (string name in new[] { "code", "began", "runs", "next surge", "struck" }) kept.Set(name, 0f);
            kept.Set("struck", 1f);
            // How high it floats things, by its age, over the middle of the beach.
            kept.Set("surge", new AnimationCurve(new Keyframe(0, 0), new Keyframe(12, -0.6f), new Keyframe(26.6f, -0.9f), new Keyframe(28.4f, 8), new Keyframe(30, 6), new Keyframe(33, 3.2f), new Keyframe(40, 1.2f), new Keyframe(48, 0.3f), new Keyframe(56, 0)));
            var roar = Sound(o, "Tsunami", 2.2f, 1, 0, false, false, true);
            var horn = Sound(Place("Horn", new Vector3(0, 4, 8), o.transform), "Horn", 1.6f, 25, 140, false, false, true);
            kept.Set("roar", roar);
            kept.Set("horn", horn);
            var things = new AotList();
            foreach (var loose in UnityEngine.Object.FindObjectsByType<BSSyncedObject>(FindObjectsSortMode.None))
            {
                if (!loose.GetComponent<Rigidbody>() || loose.name.StartsWith("Sling") || loose.transform.position.y < -20) continue;
                things.Add(loose.gameObject);
                Vars(loose.gameObject).Set("home", loose.transform.position);
                Vars(loose.gameObject).Set("home turn", loose.transform.rotation);
            }
            kept.Set("things", things);

            // Seen and felt by admins alone: it is not there for anybody else.
            var hidden = new GameObject("For admins");
            hidden.transform.SetParent(board, false);
            hidden.transform.SetLocalPositionAndRotation(new Vector3(0, 1.2f, 0.075f), Quaternion.Euler(0, 180, 0));
            Run(hidden, AdminGraph());
            var part = new GameObject("Button and word");
            part.transform.SetParent(hidden.transform, false);
            Button(part.transform, "TSUNAMI", "Buttonreset", Vector3.zero, 0.3f, LooseGraph(), HoverGraph());
            Label(part.transform, "<b>TSUNAMI</b>", new Vector3(0, 0, -0.032f), new Vector2(0.3f, 0.14f), 0.42f, Ink, TMPro.TextAlignmentOptions.Center);
            part.SetActive(false);
            Vars(hidden).Set("button", part);
            SceneVariables.Instance(o.scene).variables.declarations.Set("isAdmin", false);
            var press = part.transform.GetChild(0).gameObject;
            Vars(press).Set("wave", o);
        }

        /// <summary>When this player joins: are they an admin here? The scene variable "isAdmin" keeps it, for all graphs, and the button shows.</summary>
        static ScriptGraphAsset AdminGraph()
        {
            var g = new FlowGraph { title = "For admins", summary = "Tells the scene variable isAdmin when this player joins, and shows its button if so." };
            var joins = Add(g, new OnUserJoined(), -900, 0);
            var me = AskWhether(g, Of(g, typeof(BSUser), "isLocal", -500, 300, joins.info), -300, 0);
            joins.trigger.ConnectToValid(me.enter);
            var keep = Add(g, new SetVariable { kind = VariableKind.Scene }, 100, 0);
            keep.name.SetDefaultValue("isAdmin");
            Of(g, typeof(BSUser), "isSpaceAdmin", -200, 300, joins.info).ConnectToValid(keep.input);
            me.ifTrue.ConnectToValid(keep.assign);
            var admin = Add(g, new GetVariable { kind = VariableKind.Scene }, 300, 400);
            admin.name.SetDefaultValue("isAdmin");
            var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), 600, 0);
            Kept(g, "button", 400, 200).ConnectToValid(show.target);
            admin.value.ConnectToValid(show.inputParameters[0]);
            keep.assigned.ConnectToValid(show.enter);
            return SaveGraph("For admins", g);
        }

        static ScriptGraphAsset LooseGraph()
        {
            var g = new FlowGraph { title = "Button: great wave", summary = "A click lets the great wave loose, for everybody." };
            Add(g, new OnClick(), -600, 0).trigger.ConnectToValid(Tell(g, "loose", Kept(g, "wave", -300, 200), 0, 0).enter);
            return SaveGraph("Button wave", g);
        }

        static ScriptGraphAsset WaveGraph()
        {
            var g = new FlowGraph { title = "Great wave", summary = "Lets the great wave loose for everybody, and does what it does to this player and to loose things." };
            ValueOutput Clock(float x, float y) => Global(g, "_QWClock", x, y);
            // Another player's clock may be a little ahead: then it is some seconds before the start, not an hour after it.
            ValueOutput Age(float x, float y) => Sum(g, Do(g, typeof(Mathf), "Repeat", x, y, Sum(g, Less(g, Clock(x - 400, y), KeptAs(g, "code", x - 400, y + 100), x - 200, y), 1, 60, x - 100, y), (float)Hour), 1, -60, x + 100, y);
            // What the shaders were told outlives a visit: who left in the middle of a wave must not come back into it.
            var fresh = new Steps(g, Add(g, new Start(), -1200, -1500).trigger, -900);
            foreach (string name in new[] { "_QWTsunami", "_QWFlood", "_QWSurge" }) Says(fresh, name, Plain(g, 0, fresh.x - 200, -1300), -1500);

            // By hand here, or by the word of another player. One at a time.
            var asked = Add(g, new CustomEvent(), -1200, 0);
            asked.name.SetDefaultValue("loose");
            var free = Ask(g, KeptAs(g, "runs", -1100, 200), false, 0.5f, -900, 0);
            asked.trigger.ConnectToValid(free.enter);
            var s = new Steps(g, free.ifTrue, -600);
            var code = Keep(g, "code", Do(g, typeof(Mathf), "Max", s.x - 150, 800, Do(g, typeof(Mathf), "Floor", s.x - 300, 800, Clock(s.x - 500, 800)), 1f), s.x, 600);
            s.Next(code.assign, code.assigned);
            SendCode(g, s, WaveWord, KeptAs(g, "code", s.x - 200, 800));
            var heard = HearCode(g, WaveWord, -2400, 1800);
            var idle = Ask(g, KeptAs(g, "runs", heard.x - 200, 2000), false, 0.5f, heard.x, 1800);
            heard.Next(idle.enter, idle.ifTrue);
            var go = Tell(g, "wave", null, s.x + 300, 600);
            s.last.ConnectToValid(go.enter);
            heard.last.ConnectToValid(go.enter);

            // ---- its course
            var begins = Add(g, new CustomEvent { coroutine = true }, 0, 4000);
            begins.name.SetDefaultValue("wave");
            var c = new Steps(g, begins.trigger, 300);
            void Say(string name, ValueOutput value) { var set = SetGlobal(g, "SetGlobalFloat", typeof(float), c.x, 4000); Give(set, 0, name); value.ConnectToValid(set.inputParameters[1]); c.Next(set.enter, set.exit); c.x += 200; }
            void Sets(string name, float value) { var keep = Keep(g, name, Plain(g, value, c.x - 200, 4200), c.x, 4000); c.Next(keep.assign, keep.assigned); }
            void Waits(float until)
            {
                var wait = Add(g, new WaitForSecondsUnit(), c.x, 4000);
                Do(g, typeof(Mathf), "Max", c.x - 150, 4300, Sum(g, Age(c.x - 500, 4300), -1, until, c.x - 300, 4300), 0f).ConnectToValid(wait.seconds);
                c.Next(wait.enter, wait.exit);
                c.x += 500;
            }
            void Plays(string sound) { var play = Call(g, typeof(AudioSource), "Play", c.x, 4000, Kept(g, sound, c.x - 200, 4200)); c.Next(play.enter, play.exit); }
            void All(string what, float x, float y, float z)
            {
                var each = Add(g, new ForEach(), c.x, 4000);
                Kept(g, "things", c.x - 200, 4200).ConnectToValid(each.collection);
                c.Next(each.enter, each.exit);
                var tell = Add(g, new TriggerCustomEvent { argumentCount = 1 }, c.x, 3500);
                tell.name.SetDefaultValue(what);
                each.currentItem.ConnectToValid(tell.target);
                Add(g, new Literal(typeof(Vector3), new Vector3(x, y, z)), c.x - 200, 3700).output.ConnectToValid(tell.arguments[0]);
                each.body.ConnectToValid(tell.enter);
                c.x += 400;
            }
            Sets("runs", 1);
            Sets("struck", 0);
            Say("_QWTsunami", KeptAs(g, "code", c.x - 200, 4200));
            Plays("roar");
            Plays("horn");
            const float atRim = (WaveFrom - 36) / WavePace;
            Waits(atRim + 2.2f);
            Say("_QWFlood", Plain(g, 1, c.x - 200, 4200));
            Waits(atRim + 2.7f);
            All("flung", 1, 5, 7);
            Waits(atRim + 20);
            Say("_QWFlood", Plain(g, 0, c.x - 200, 4200));
            Waits(WaveLasts);
            Say("_QWTsunami", Plain(g, 0, c.x - 200, 4200));
            Say("_QWSurge", Plain(g, 0, c.x - 200, 4200));
            Sets("runs", 0);
            Sets("struck", 1);
            c.Wait(5);
            All("home", 0, 0, 0); // what it washed away

            // ---- while it runs
            var on = Ask(g, KeptAs(g, "runs", -1100, 7200), true, 0.5f, -900, 7000);
            Often(g, "next surge", Tick, -1800, 7000).ConnectToValid(on.enter);
            var t = new Steps(g, on.ifTrue, -500);
            void Tells2(string name, ValueOutput value) { var set = SetGlobal(g, "SetGlobalFloat", typeof(float), t.x, 7000); Give(set, 0, name); value.ConnectToValid(set.inputParameters[1]); t.Next(set.enter, set.exit); t.x += 300; }
            var curve = Add(g, new InvokeMember(new Member(typeof(AnimationCurve), "Evaluate", new[] { typeof(float) })), t.x - 200, 7300);
            Kept(g, "surge", t.x - 500, 7200).ConnectToValid(curve.target);
            Age(t.x - 500, 7400).ConnectToValid(curve.inputParameters[0]);
            Tells2("_QWSurge", curve.result);
            // Seconds since its crest was where this player is.
            t.x += 900;
            var along = Plus(g, Times(g, PlayerAxis(g, "x", t.x - 1300, 7300), null, SwellWay.x, t.x - 1100, 7300), Times(g, PlayerAxis(g, "z", t.x - 1300, 7500), null, SwellWay.y, t.x - 1100, 7500), t.x - 900, 7300);
            var there = Times(g, Sum(g, along, 1, WaveFrom, t.x - 600, 7300), null, 1 / WavePace, t.x - 450, 7300);
            var here = Keep(g, "here", Less(g, Age(t.x - 500, 7900), there, t.x - 150, 7300), t.x, 7000);
            t.Next(here.assign, here.assigned);
            // Whoever rides something then is carried by it, see WaveRideGraph.
            void Must(ValueOutput a, bool above, float than) { var ask = Ask(g, a, above, than, t.x, 7000); t.Next(ask.enter, ask.ifTrue); t.x += 600; }
            Must(KeptAs(g, "here", t.x - 200, 7300), true, 0);
            Must(KeptAs(g, "struck", t.x - 200, 7300), false, 2.5f); // three pushes, the later ones in the air already
            Must(KeptAs(g, "here", t.x - 200, 7300), false, 4);
            Must(PlayerAxis(g, "y", t.x - 300, 7300), false, 12);
            Must(Afloat(g, t.x - 200, 7300), true, 0.6f);
            var more = Keep(g, "struck", Sum(g, KeptAs(g, "struck", t.x - 400, 7300), 1, 1, t.x - 200, 7300), t.x, 7000);
            t.Next(more.assign, more.assigned);
            Shove(g, t, v => { Give(v, 0, 0.6f); Give(v, 1, 3.6f); Give(v, 2, 4.6f); });
            return SaveGraph("Great wave", g);
        }
    }
}
