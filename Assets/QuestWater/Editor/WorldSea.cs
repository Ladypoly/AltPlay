using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// The board that sets the sea: waves, their period, tide, wind, clear water. Each row keeps its step in the space's
    /// shared state, so everyone has the same sea, also those who come later. The last row, how finely the water is drawn, is each player's own.
    /// </summary>
    public static partial class WorldSetup
    {
        static readonly (string label, string name, int steps, int start, float rate)[] Rows =
        {
            ("WAVE HEIGHT", "Waves", 10, 4, 8),
            ("WAVE PERIOD", "Period", 4, 2, 4),
            ("TIDE", "Tide", 10, 5, 4),
            ("WIND RIPPLES", "Wind", 6, 2, 8),
            ("CLEAR WATER", "Clear", 5, 2, 8),
            ("WEATHER", "Weather", 4, 0, 0.8f),
            ("QUALITY", "Quality", 2, 1, 100),
        };

        static readonly string[] Skies = { "SUN", "SUNSET", "CLOUDS", "STORM", "NIGHT" };

        static void SeaBoard()
        {
            var board = Made("SeaSign", "Sea board", OnSand(ColliderBake.ReadSand(), -10.3f, 6.1f), -36);
            Block(board, "Board", new Vector3(0, 1.42f, 0.035f), new Vector3(1.75f, 1.35f, 0.06f));
            foreach (float x in new[] { -0.89f, 0.89f }) Block(board, "Post", new Vector3(x, 0.9f, 0.025f), new Vector3(0.13f, 2.8f, 0.13f));
            Label(board, "<b>THE SEA</b>", new Vector3(-0.31f, 1.87f, -0.0135f), new Vector2(0.9f, 0.16f), 1.25f, Ink, TextAlignmentOptions.Left);
            var rows = new GameObject("Rows").transform;
            rows.SetParent(board, false);
            ScriptGraphAsset less = PressGraph("less"), more = PressGraph("more"), hover = HoverGraph();
            for (int i = 0; i < Rows.Length; i++)
            {
                var (label, name, steps, start, rate) = Rows[i];
                float y = 1.665f - 0.131f * i;
                Label(board, $"<b>{label}</b>", new Vector3(-0.48f, y, -0.0135f), new Vector2(0.56f, 0.14f), 0.68f, Ink, TextAlignmentOptions.Left);
                bool each = name == "Weather"; // a button for each, and a lamp on the one that is on
                var meter = MaterialAt("Meter " + name, "QuestWater/World/Meter");
                meter.SetFloat("_Row", i);
                meter.SetFloat("_Steps", steps);
                meter.SetFloat("_Start", start);
                meter.SetFloat("_Wide", 0.62f / 0.08f);
                meter.SetFloat("_Only", each ? 1 : 0);
                EditorUtility.SetDirty(meter);
                if (!each) Part(board, PrimitiveType.Quad, new Vector3(0.27f, y, -0.0135f), new Vector3(0.62f, 0.08f, 1), meter).name = label;

                // The order counts: RESET finds the rows by their number.
                var row = new GameObject("Sets " + name);
                row.transform.SetParent(rows, false);
                Run(row, SeaGraph(name, steps, start, rate));
                if (name != "Quality") Run(row, ShareGraph(name));
                var kept = row.GetComponent<Variables>().declarations;
                kept.Set("target", (float)start);
                kept.Set("now", (float)start);
                kept.Set("heard", false);
                if (each)
                {
                    const float from = -0.135f, apart = 0.2025f;
                    var corners = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) };
                    Draw(board, label, Put(new Mesh
                    {
                        vertices = Enumerable.Range(0, Skies.Length).SelectMany(k => corners.Select(c => new Vector3(from + apart * k + 0.055f * c.x, y - 0.029f + 0.006f * c.y, -0.033f))).ToArray(),
                        uv = Enumerable.Range(0, Skies.Length).SelectMany(k => corners.Select(c => new Vector2((k + 0.5f + 0.2f * c.x) / Skies.Length, 0.5f + 0.2f * c.y))).ToArray(),
                        triangles = Enumerable.Range(0, Skies.Length).SelectMany(k => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * k + c)).ToArray(),
                    }, $"{Folder}/Meshes/Weather lamps.asset"), meter);
                    for (int k = 0; k < Skies.Length; k++)
                    {
                        Button(row.transform, Skies[k], "Buttonreset", new Vector3(from + apart * k, y, 0), 0.3f, PressGraph("set " + k), hover);
                        row.transform.GetChild(k).localScale = new Vector3(0.64f, 0.86f, 1);
                        Label(board, $"<b>{Skies[k]}</b>", new Vector3(from + apart * k, y + 0.009f, -0.032f), new Vector2(0.18f, 0.07f), 0.31f, Ink, TextAlignmentOptions.Center);
                    }
                    kept.Set("was", (float)start);
                    kept.Set("old", 0f);
                    continue;
                }
                Button(row.transform, "-", "Buttonminus", new Vector3(-0.14f, y, 0), 0.13f, less, hover);
                Button(row.transform, "+", "Buttonplus", new Vector3(0.68f, y, 0), 0.13f, more, hover);
                foreach (Transform b in row.transform) b.localScale = new Vector3(0.88f, 0.86f, 1);
                string[] modes = name == "Quality" ? new[] { "FAST", "NORMAL", "FINE" } : null;
                if (modes == null) continue;
                for (int k = 0; k < modes.Length; k++)
                    Label(board, $"<b>{modes[k]}</b>", new Vector3(0.27f + 0.62f * ((k + 0.5f) / modes.Length - 0.5f), y - 0.051f, -0.0135f), new Vector2(0.14f, 0.04f), 0.21f, Ink, TextAlignmentOptions.Center);
            }
            // Comes right after the rows: they find it by its number.
            var self = new GameObject("Sets Auto");
            self.transform.SetParent(rows, false);
            Run(self, AutoGraph());
            Run(self, ShareGraph("Auto"));
            var own = self.GetComponent<Variables>().declarations;
            own.Set("target", 0f);
            own.Set("heard", false);
            Button(self.transform, "AUTO", "Buttonreset", new Vector3(0.22f, 1.86f, 0), 0.3f, PressGraph("toggle"), hover);
            Label(rows, "<b>AUTO</b>", new Vector3(0.22f, 1.86f, -0.032f), new Vector2(0.3f, 0.14f), 0.62f, Ink, TextAlignmentOptions.Center);
            var lamp = MaterialAt("Meter Auto", "QuestWater/World/Meter");
            lamp.SetFloat("_Row", 7);
            lamp.SetFloat("_Steps", 1);
            lamp.SetFloat("_Start", 0);
            lamp.SetFloat("_Wide", 2);
            EditorUtility.SetDirty(lamp);
            Part(board, PrimitiveType.Quad, new Vector3(-0.02f, 1.86f, -0.0135f), new Vector3(0.14f, 0.07f, 1), lamp).name = "AUTO";
            Button(rows, "RESET", "Buttonreset", new Vector3(0.6f, 1.86f, 0), 0.3f, ResetGraph(), hover);
            Label(rows, "<b>RESET</b>", new Vector3(0.6f, 1.86f, -0.032f), new Vector2(0.3f, 0.14f), 0.62f, Ink, TextAlignmentOptions.Center);
        }

        static void Button(Transform parent, string text, string file, Vector3 position, float wide, ScriptGraphAsset press, ScriptGraphAsset hover)
        {
            var o = new GameObject("Button " + text) { layer = 5 }; // the pointer looks at this layer only
            o.transform.SetParent(parent, false);
            o.transform.localPosition = position + Vector3.back * 0.012f;
            o.AddComponent<BoxCollider>().size = new Vector3(wide * 1.1f, 0.15f, 0.045f);
            // The hover graph switches the first child: light round the rim, the same light for all.
            string rim = wide > 0.2f ? "Buttonglowwide" : "Buttonglow";
            var glow = Draw(o.transform, "Glow", Put(Hut(rim)["Hut wood 0"], $"{Folder}/Meshes/{rim}.asset"), Prop("Glow", null, Color.white, true));
            glow.localPosition = Vector3.forward * 0.004f;
            glow.gameObject.SetActive(false);
            Parts(o.transform, file, true);
            Run(o, press);
            Run(o, hover);
        }

        static TriggerCustomEvent Tell(FlowGraph g, string what, ValueOutput whom, float x, float y)
        {
            var tell = Add(g, new TriggerCustomEvent(), x, y);
            tell.name.SetDefaultValue(what);
            whom?.ConnectToValid(tell.target);
            return tell;
        }

        /// <summary>On a button: a click on it tells the row it belongs to. Just the click the SDK describes, on the object itself.</summary>
        static ScriptGraphAsset PressGraph(string what)
        {
            var g = new FlowGraph { title = "Button: " + what, summary = "A click tells the row." };
            var click = Add(g, new OnClick(), -600, 0);
            var row = Add(g, new GetMember(new Member(typeof(Transform), "parent")), -600, 200);
            var its = Add(g, new GetMember(new Member(typeof(Transform), "gameObject")), -340, 200);
            row.value.ConnectToValid(its.target);
            click.trigger.ConnectToValid(Tell(g, what, its.value, 0, 0).enter);
            return SaveGraph("Button " + what, g);
        }

        static ScriptGraphAsset ResetGraph()
        {
            var g = new FlowGraph { title = "Button: reset", summary = "A click tells every row." };
            var last = Add(g, new OnClick(), -600, 0).trigger;
            for (int i = -1; i < Rows.Length - 1; i++) // first the automatic, and not the quality
            {
                var all = Add(g, new GetMember(new Member(typeof(Transform), "parent")), 520 * i - 340, 200);
                var row = Add(g, new InvokeMember(new Member(typeof(Transform), "GetChild", new[] { typeof(int) })), 520 * i - 100, 0);
                all.value.ConnectToValid(row.target);
                Give(row, 0, i < 0 ? Rows.Length : i);
                var its = Add(g, new GetMember(new Member(typeof(Transform), "gameObject")), 520 * i - 100, 200);
                row.result.ConnectToValid(its.target);
                var tell = Tell(g, i < 0 ? "off" : "reset", its.value, 520 * i + 140, 0);
                last.ConnectToValid(row.enter);
                row.exit.ConnectToValid(tell.enter);
                last = tell.exit;
            }
            return SaveGraph("Button reset", g);
        }

        /// <summary>A rim lights up while a pointer is on the button, in a graph of its own so that a click never depends on it.</summary>
        static ScriptGraphAsset HoverGraph()
        {
            var g = new FlowGraph { title = "Button: lights up", summary = "Shows which button the pointer is on." };
            void Show(ControlOutput when, bool on, float y)
            {
                var glow = Add(g, new InvokeMember(new Member(typeof(Transform), "GetChild", new[] { typeof(int) })), -300, y);
                Give(glow, 0, 0);
                var its = Add(g, new GetMember(new Member(typeof(Transform), "gameObject")), -300, y + 140);
                glow.result.ConnectToValid(its.target);
                var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), 0, y);
                its.value.ConnectToValid(show.target);
                Give(show, 0, on);
                when.ConnectToValid(glow.enter);
                glow.exit.ConnectToValid(show.enter);
            }
            Show(Add(g, new OnBSPointerEnter(), -600, 0).trigger, true, 0);
            Show(Add(g, new OnBSPointerExit(), -600, 400).trigger, false, 400);
            return SaveGraph("Button hover", g);
        }

        static ValueOutput Kept(FlowGraph g, string name, float x, float y)
        {
            var get = Add(g, new GetVariable { kind = VariableKind.Object }, x, y);
            get.name.SetDefaultValue(name);
            return get.value;
        }

        static SetVariable Keep(FlowGraph g, string name, ValueOutput value, float x, float y)
        {
            var set = Add(g, new SetVariable { kind = VariableKind.Object }, x, y);
            set.name.SetDefaultValue(name);
            value.ConnectToValid(set.input);
            return set;
        }

        static InvokeMember Towards(FlowGraph g, ValueOutput from, float x, float y)
        {
            var step = Add(g, new InvokeMember(new Member(typeof(Mathf), "MoveTowards", new[] { typeof(float), typeof(float), typeof(float) })), x, y);
            from.ConnectToValid(step.inputParameters[0]);
            return step;
        }

        static void Give(InvokeMember unit, int parameter, object value) => unit.valueInputs[unit.inputParameters[parameter].key].SetDefaultValue(value);

        /// <summary>
        /// Moves "target" when a button says so; every frame "now" glides there and goes to the shaders, as steps from the
        /// start. Nothing of the network is in this graph, so the board also works where sharing does not.
        /// </summary>
        static ScriptGraphAsset SeaGraph(string name, int steps, int start, float rate)
        {
            var g = new FlowGraph { title = "Sea: " + name, summary = "One row of the sea board." };
            bool auto = name is "Waves" or "Tide" or "Weather";
            var says = name == "Weather" ? Skies.Select((_, k) => ("set " + k, (float)k, -1000f - 200 * k)).Append(("reset", (float)start, -600f))
                : new[] { ("less", 0f, -1000f), ("more", (float)steps, -800f), ("reset", (float)start, -600f) };
            foreach (var (what, end, y) in says)
            {
                var told = Add(g, new CustomEvent(), -600, y);
                told.name.SetDefaultValue(what);
                var next = Towards(g, Kept(g, "target", -600, y + 100), -300, y + 60);
                Give(next, 1, end);
                Give(next, 2, what is "less" or "more" ? 1f : 100f);
                var keep = Keep(g, "target", next.result, 0, y);
                told.trigger.ConnectToValid(next.enter);
                next.exit.ConnectToValid(keep.assign);
                var share = Tell(g, "share", null, 1100, y);
                if (!auto) { keep.assigned.ConnectToValid(share.enter); continue; }
                // Whoever sets one of these by hand ends the automatic for all of them.
                var runs = Ask(g, Global(g, "_QWAuto", 100, y + 100), true, 0.5f, 260, y);
                keep.assigned.ConnectToValid(runs.enter);
                runs.ifFalse.ConnectToValid(share.enter);
                RowOf(g, Rows.Length, "off", runs.ifTrue, 500, y).ConnectToValid(share.enter);
            }

            var update = Add(g, new Update(), -900, 0);
            var glide = Towards(g, Kept(g, "now", -900, 160), -400, 160);
            ControlInput begins = null;
            if (!auto) Kept(g, "target", -900, 260).ConnectToValid(glide.inputParameters[1]);
            else
            {
                ValueOutput Wish(float y) => Do(g, typeof(Mathf), "Clamp", -1200, y, Sum(g, Global(g, "_QWAuto" + name, -1500, y), 1, start, -1350, y), 0f, (float)steps);
                var goal = Do(g, typeof(Mathf), "Lerp", -700, 260, KeptAs(g, "target", -900, 260), Wish(600), Global(g, "_QWAuto", -900, 500));
                if (name == "Waves") goal = Do(g, typeof(Mathf), "Max", -550, 260, goal, Times(g, Global(g, "_QWPartyOn", -900, 650), null, PartyWaves, -700, 650)); // see WorldParty.cs
                goal.ConnectToValid(glide.inputParameters[1]);
                // The bead nearest to it, to go on from when the automatic ends.
                var now_ = Wish(1000);
                if (name == "Weather") now_ = Do(g, typeof(Mathf), "Lerp", -1000, 1000, now_, 4f, Do(g, typeof(Mathf), "Round", -1200, 1200, Global(g, "_QWNight", -1400, 1200)));
                var nearest = Keep(g, "target", Do(g, typeof(Mathf), "Round", -800, 1000, now_), -600, -100);
                var runs = Ask(g, Global(g, "_QWAuto", -900, 800), true, 0.5f, -800, 0);
                begins = runs.enter;
                runs.ifTrue.ConnectToValid(nearest.assign);
                nearest.assigned.ConnectToValid(glide.enter);
                runs.ifFalse.ConnectToValid(glide.enter);
            }
            // Where it should be it rests.
            var goes = Beyond(g, Do(g, typeof(Mathf), "Abs", -1900, 1700, Less(g, (ValueOutput)glide.inputParameters[1].connection.source, Kept(g, "now", -2200, 1800), -2050, 1700)), 0.004f, -1750, 1700);
            var frame = Lazy(g, "awake", update.trigger, 0.1f, name == "Weather" ? Most(g, -1650, 1700, goes, Beyond(g, KeptAs(g, "old", -1900, 1900), 0, -1750, 1900)) : goes, -1500, 0);
            var pace = Add(g, new ScalarMultiply(), -640, 360);
            Add(g, new GetMember(new Member(typeof(Time), "deltaTime")), -900, 360).value.ConnectToValid(pace.a);
            pace.b.SetDefaultValue(rate);
            pace.product.ConnectToValid(glide.inputParameters[2]);
            var now = Keep(g, "now", glide.result, -160, 0);
            frame.ConnectToValid(begins ?? glide.enter);
            glide.exit.ConnectToValid(now.assign);
            if (name == "Weather") return Fades(g, glide, now);
            var off = Add(g, new ScalarSubtract(), 60, 200);
            Kept(g, "now", -160, 260).ConnectToValid(off.minuend);
            off.subtrahend.SetDefaultValue((float)start);
            var set = SetGlobal(g, "SetGlobalFloat", typeof(float), 280, 0);
            Give(set, 0, "_QWSet" + name);
            off.difference.ConnectToValid(set.inputParameters[1]);
            now.assigned.ConnectToValid(set.enter);
            return SaveGraph("Sea" + name, g);
        }

        /// <summary>
        /// The rest of the weather's row. A weather far from the one there is comes at once, and the old one fades away: from sun to night
        /// without a storm between. Tells the shaders and graphs which two there are, and how much of each.
        /// </summary>
        static ScriptGraphAsset Fades(FlowGraph g, InvokeMember glide, SetVariable now)
        {
            const float faster = 0.45f; // a second
            // Where it goes, as worked out for the glide.
            var goal = (ValueOutput)glide.inputParameters[1].connection.source;
            var before = glide.enter.connections.Select(c => (ControlOutput)c.source).ToArray();
            glide.enter.Disconnect();
            var far = Ask(g, Times(g, Do(g, typeof(Mathf), "Abs", -500, 1500, Less(g, goal, KeptAs(g, "now", -900, 1600), -700, 1500)), Sum(g, KeptAs(g, "old", -900, 1800), -1000, 1, -600, 1800), 1, -350, 1500), true, 0.5f, -200, 1300);
            foreach (var from in before) from.ConnectToValid(far.enter);
            far.ifFalse.ConnectToValid(glide.enter);
            var was = Keep(g, "was", KeptAs(g, "now", 0, 1500), 200, 1300);
            far.ifTrue.ConnectToValid(was.assign);
            var jump = Keep(g, "now", goal, 450, 1300);
            was.assigned.ConnectToValid(jump.assign);
            var old = Keep(g, "old", Plain(g, 1, 500, 1500), 700, 1300);
            jump.assigned.ConnectToValid(old.assign);

            var s = new Steps(g, now.assigned, 1000);
            var less = Keep(g, "old", Do(g, typeof(Mathf), "MoveTowards", 800, 300, KeptAs(g, "old", 500, 300), 0f, Times(g, Of(g, typeof(Time), "deltaTime", 500, 450), null, faster, 650, 450)), s.x, 0);
            old.assigned.ConnectToValid(less.assign);
            s.Next(less.assign, less.assigned);
            void Out(string what, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(set, 0, what);
                value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
                s.x += 300;
            }
            ValueOutput Near(string which, float mode, float y) => Do(g, typeof(Mathf), "Clamp01", s.x - 100, y, Sum(g, Do(g, typeof(Mathf), "Abs", s.x - 400, y, Sum(g, KeptAs(g, which, s.x - 700, y), 1, -mode, s.x - 550, y)), -1, 1, s.x - 250, y));
            ValueOutput Both(float mode) => Do(g, typeof(Mathf), "Lerp", s.x, 400, Near("now", mode, 400), Near("was", mode, 600), KeptAs(g, "old", s.x - 200, 800));
            Out("_QWSetWeather", KeptAs(g, "now", s.x - 200, 300));
            Out("_QWWeatherWas", KeptAs(g, "was", s.x - 200, 300));
            Out("_QWWeatherOld", KeptAs(g, "old", s.x - 200, 300));
            s.x += 600;
            Out("_QWStorm", Both(3));
            s.x += 600;
            Out("_QWDark", Both(4));
            return SaveGraph("SeaWeather", g);
        }

        /// <summary>
        /// What else the fast picture leaves out, for a Quest 2 or a full beach: half the points of sand and water each way, the simpler
        /// shapes of all that has them, and the plants and gulls. Only for this player.
        /// </summary>
        static void Details()
        {
            var row = GameObject.Find("Sets Quality");
            var beach = GameObject.Find("Beach").transform;
            var kept = Vars(row);
            kept.Set("next detail", 0f);
            kept.Set("plain", 0f);
            AotList Listed(IEnumerable<object> things) { var all = new AotList(); foreach (object o in things) all.Add(o); return all; }
            var every = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            kept.Set("finer", Listed(every.Where(r => r.name == "What grows here" || r.name.StartsWith("Plants ") || r.name == "Gulls that circle").Select(r => r.gameObject)));
            kept.Set("levels", Listed(UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.lodCount > 1)));
            Run(row, DetailGraph());
            kept.Set("next patch", 0f);
            kept.Set("patch", beach.Find("Fine patch").gameObject);
            Run(row, PatchGraph());
        }

        /// <summary>The fine square of sand around this player, for the fine picture alone. Shown and told to the shader at once, or there would be a hole.</summary>
        static ScriptGraphAsset PatchGraph()
        {
            var g = new FlowGraph { title = "Fine sand around me", summary = "Lays finer sand around this player when the picture is set to fine." };
            var fine = Ask(g, Global(g, "_QWSetQuality", -600, 300), true, 0.5f, 0, 0);
            Often(g, "next patch", 0.25f, -1500, 0).ConnectToValid(fine.enter);
            void To(ControlOutput from, bool on, float y)
            {
                var show = Call(g, typeof(GameObject), "SetActive", 500, y, Kept(g, "patch", 300, y + 200), on);
                from.ConnectToValid(show.enter);
                var tell = SetGlobal(g, "SetGlobalFloat", typeof(float), 900, y);
                Give(tell, 0, "_QWFinePatch");
                Give(tell, 1, on ? 1f : 0f);
                show.exit.ConnectToValid(tell.enter);
            }
            To(fine.ifTrue, true, -300);
            To(fine.ifFalse, false, 300);
            return SaveGraph("Fine sand around me", g);
        }

        static ScriptGraphAsset DetailGraph()
        {
            var g = new FlowGraph { title = "Fast or not", summary = "Changes over what the fast picture leaves out." };
            var fast = Ask(g, Global(g, "_QWSetQuality", -600, 300), false, -0.5f, 0, 0);
            Often(g, "next detail", 0.25f, -1500, 0).ConnectToValid(fast.enter);
            void To(ControlOutput from, bool plain, float y)
            {
                var news = Ask(g, KeptAs(g, "plain", 100, y + 200), !plain, 0.5f, 400, y);
                from.ConnectToValid(news.enter);
                var s = new Steps(g, news.ifTrue, 700);
                var keep = Keep(g, "plain", Plain(g, plain ? 1 : 0, 600, y + 200), s.x, y);
                s.Next(keep.assign, keep.assigned);
                ForEach Each(string list)
                {
                    var each = Add(g, new ForEach(), s.x, y);
                    Kept(g, list, s.x - 200, y + 200).ConnectToValid(each.collection);
                    s.Next(each.enter, each.exit);
                    return each;
                }
                foreach (var (list, on) in new[] { ("finer", !plain) })
                {
                    var each = Each(list);
                    var show = Call(g, typeof(GameObject), "SetActive", s.x, y - 300, each.currentItem, on);
                    each.body.ConnectToValid(show.enter);
                }
                var level = Each("levels");
                var force = Call(g, typeof(LODGroup), "ForceLOD", s.x, y - 300, level.currentItem, plain ? 1 : -1);
                level.body.ConnectToValid(force.enter);
            }
            To(fast.ifTrue, true, -600);
            To(fast.ifFalse, false, 600);
            return SaveGraph("Fast or not", g);
        }

        /// <summary>Tells another row of the board something.</summary>
        static ControlOutput RowOf(FlowGraph g, int index, string what, ControlOutput last, float x, float y)
        {
            var all = Add(g, new GetMember(new Member(typeof(Transform), "parent")), x, y + 120);
            var row = Add(g, new InvokeMember(new Member(typeof(Transform), "GetChild", new[] { typeof(int) })), x + 150, y);
            all.value.ConnectToValid(row.target);
            Give(row, 0, index);
            var its = Add(g, new GetMember(new Member(typeof(Transform), "gameObject")), x + 150, y + 120);
            row.result.ConnectToValid(its.target);
            var tell = Tell(g, what, its.value, x + 350, y);
            last.ConnectToValid(row.enter);
            row.exit.ConnectToValid(tell.enter);
            return tell.exit;
        }

        /// <summary>
        /// The automatic: a day of a quarter of an hour, with sunrise, sunset and night. The four days of an hour are fair, stormy, fair and cloudy.
        /// Tide and waves come and go, not so high that a storm would flood the bar. All of it is worked out from the clock everybody shares, so only the switch itself is sent.
        /// </summary>
        static ScriptGraphAsset AutoGraph()
        {
            var g = new FlowGraph { title = "Sea: automatic", summary = "Runs day and night, weather, tide and waves by the clock." };
            ValueOutput Clock(float x, float y) => Global(g, "_QWClock", x, y);
            ValueOutput Turn(int anHour, float x, float y) => Times(g, Clock(x, y), null, 2 * Mathf.PI * anHour / (float)Hour, x + 150, y);
            ValueOutput Sun(float y) => Times(g, Do(g, typeof(Mathf), "Cos", 0, y, Turn(4, -300, y)), null, -1, 150, y); // -1 midnight, 1 noon
            ValueOutput Day(float y) => Do(g, typeof(Mathf), "Floor", 0, y, Times(g, Clock(-300, y), null, 4f / (float)Hour, -150, y));

            var s = new Steps(g, Often(g, "next auto", 0.1f, -900, 600), 600);
            void Out(string name, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, name);
                value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
            }
            Out("_QWAuto", KeptAs(g, "target", 300, 800));
            Out("_QWAutoWaves", Sum(g, Do(g, typeof(Mathf), "Sin", 300, 1000, Turn(5, 0, 1000)), 1.5f, 0, 450, 1000));
            Out("_QWAutoTide", Sum(g, Do(g, typeof(Mathf), "Sin", 300, 1200, Turn(6, 0, 1200)), 2, 0, 450, 1200));
            // Every day begins and ends with the sunset's light, 1. Between, it goes to the sun, 0, or to clouds, 2, and storm, 3.
            var goes = Do(g, typeof(Mathf), "Lerp", 500, 1600, -1f, Sum(g, Day(1600), -0.5f, 2.5f, 200, 1600), Do(g, typeof(Mathf), "Repeat", 300, 1750, Day(1750), 2f));
            Out("_QWAutoWeather", Sum(g, Times(g, goes, Do(g, typeof(Mathf), "InverseLerp", 400, 1400, 0f, 0.45f, Sun(1400)), 1, 700, 1500), 1, 1, 850, 1500));
            var dark = Times(g, Do(g, typeof(Mathf), "InverseLerp", 400, 2000, -0.2f, -0.6f, Sun(2000)), KeptAs(g, "target", 400, 2200), 1, 600, 2000);
            dark = Do(g, typeof(Mathf), "Max", 750, 2000, dark, Global(g, "_QWPartyOn", 600, 2300));
            Out("_QWNight", Do(g, typeof(Mathf), "MoveTowards", 900, 2000, Global(g, "_QWNight", 700, 2150), dark, 0.025f));

            CustomEvent Told(string what, float y) { var told = Add(g, new CustomEvent(), -900, y); told.name.SetDefaultValue(what); return told; }
            var press = Ask(g, KeptAs(g, "target", -800, -900), true, 0.5f, -500, -1000);
            Told("toggle", -1000).trigger.ConnectToValid(press.enter);
            var on = Keep(g, "target", Add(g, new Literal(typeof(float), 1f), -400, -600).output, -200, -700);
            press.ifFalse.ConnectToValid(on.assign);
            on.assigned.ConnectToValid(Tell(g, "share", null, 100, -700).enter);
            var stop = Ask(g, KeptAs(g, "target", -800, -300), true, 0.5f, -500, -400);
            Told("off", -400).trigger.ConnectToValid(stop.enter);
            var off = Keep(g, "target", Add(g, new Literal(typeof(float), 0f), -400, -900).output, -200, -1000);
            press.ifTrue.ConnectToValid(off.assign);
            stop.ifTrue.ConnectToValid(off.assign);
            var at_once = Tells(g, "_QWAuto", 0, 100, -1000);
            off.assigned.ConnectToValid(at_once.enter);
            var share = Tell(g, "share", null, 350, -1000);
            at_once.exit.ConnectToValid(share.enter);
            // The sea stays as it is now, for everybody.
            var last = share.exit;
            float x = 600;
            for (int i = 0; i < Rows.Length; i++)
                if (Rows[i].name is "Waves" or "Tide" or "Weather") last = RowOf(g, i, "share", last, x += 600, -1000);
            return SaveGraph("SeaAuto", g);
        }

        /// <summary>
        /// Gives "target" to everyone in the space and takes theirs. Until something is heard it also asks every few seconds
        /// what the space already holds, for players who come later. It goes as whole thousandths: a point in it would be read as a comma, and the
        /// comma as nothing, where devices speak different languages.
        /// </summary>
        static ScriptGraphAsset ShareGraph(string name)
        {
            string key = "set" + name;
            var g = new FlowGraph { title = "Share: " + name, summary = "Keeps one row of the sea board the same for every player." };
            SetVariable Heard(float x, float y) => Keep(g, "heard", Add(g, new Literal(typeof(bool), true), x, y + 120).output, x, y);

            var asked = Add(g, new CustomEvent(), -600, -700);
            asked.name.SetDefaultValue("share");
            var own = Heard(-340, -700);
            asked.trigger.ConnectToValid(own.assign);
            var text = Add(g, new InvokeMember(new Member(typeof(int), "ToString", System.Type.EmptyTypes)), 0, -700);
            Do(g, typeof(Mathf), "RoundToInt", -100, -480, Times(g, KeptAs(g, "target", -500, -480), null, 1000, -240, -480)).ConnectToValid(text.target);
            own.assigned.ConnectToValid(text.enter);
            var share = Add(g, new SetSpaceStateProp(), 300, -700);
            share.key.SetDefaultValue(key);
            share.isPublic.SetDefaultValue(true);
            text.result.ConnectToValid(share.value);
            text.exit.ConnectToValid(share.inputTrigger);

            void Take(ControlOutput when, ValueOutput value, float y)
            {
                // A value taken away arrives as no text.
                var given = Add(g, new NotEqual(), 0, y + 120);
                value.ConnectToValid(given.a);
                Add(g, new Literal(typeof(string), ""), -200, y + 180).output.ConnectToValid(given.b);
                var only = Add(g, new If(), 200, y);
                given.comparison.ConnectToValid(only.condition);
                when.ConnectToValid(only.enter);
                var number = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), 420, y);
                value.ConnectToValid(number.inputParameters[0]);
                only.ifTrue.ConnectToValid(number.enter);
                var keep = Keep(g, "target", Times(g, number.result, null, 0.001f, 560, y + 150), 660, y);
                number.exit.ConnectToValid(keep.assign);
                keep.assigned.ConnectToValid(Heard(900, y).assign);
            }
            var changed = Add(g, new OnSpaceStatePropsChanged(), -300, -320);
            changed.propName.SetDefaultValue(key);
            Take(changed.trigger, changed.newValue, -320);

            var update = Add(g, new Update(), -900, 200);
            var silent = Add(g, new If(), -660, 200);
            Kept(g, "heard", -900, 340).ConnectToValid(silent.condition);
            update.trigger.ConnectToValid(silent.enter);
            var wait = Add(g, new Cooldown(), -420, 200);
            wait.duration.SetDefaultValue(3f);
            silent.ifFalse.ConnectToValid(wait.enter);
            var held = Add(g, new GetSpaceStateValue(), -300, 560);
            held.path.SetDefaultValue(key);
            Take(wait.exitReady, held.value, 200);
            return SaveGraph("Share" + name, g);
        }
    }
}
