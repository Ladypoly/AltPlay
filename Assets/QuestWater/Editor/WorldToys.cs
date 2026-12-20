using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>Rake, castle mould and squirter; drinks that can be drunk; help with aiming at pegs and cans.</summary>
    public static partial class WorldSetup
    {
        const string JetWord = "beachjet", CupWord = "beachcup";
        const int JetDrops = 160;

        static VariableDeclarations Vars(GameObject o) => (o.GetComponent<Variables>() ?? o.AddComponent<Variables>()).declarations;

        // ---------------------------------------------------------------- tools

        static void MoreTools(Transform rack, Action<Transform, string> look)
        {
            var sand = ColliderBake.ReadSand();
            Vector3 Beside(float x, float z) { var p = rack.TransformPoint(new Vector3(x, 0, z)); return rack.InverseTransformPoint(OnSand(sand, p.x, p.z)); }

            // Both lie on the sand in front of the board: too large for it.
            var rake = Tool(rack, "Rake", Beside(1.75f, -0.75f) + Vector3.up * 0.05f, Quaternion.Euler(0, 20, 90), 0.8f);
            look(rake, "Rake");
            Grip(rake, new Vector3(0, 0.06f, 0), Quaternion.identity, 0.84f, 0.0165f);
            Box(rake, new Vector3(0, -0.54f, -0.015f), new Vector3(0.46f, 0.11f, 0.05f));
            Pointer(rake, new Vector3(0, -0.6f, -0.035f), PointGraph("Rake", "_QWRake", "right", "up", false));

            // The castle kit: turned over and pressed on the sand, each leaves its piece. Handles at both ends. The number is the one in Moulded()
            // of TouchWorld.shader. None may lie with its opening down, or it would make its piece right there; the round one lies on its side.
            foreach (var (name, number, x, z, deep, size, middle, end, hold) in new[]
            {
                ("Castle mould", 0, -0.7f, -1.9f, 0.3f, new Vector3(0.5f, 0.386f, 0.5f), 0.107f, 0.325f, 0.19f),
                ("Round mould", 1, -0.1f, -2.55f, 0.4f, new Vector3(0.5f, 0.6f, 0.5f), 0.1f, 0.34f, 0.22f),
                ("Wall mould", 2, 0.45f, -1.9f, 0.28f, new Vector3(0.94f, 0.366f, 0.34f), 0.097f, 0.55f, 0.17f),
                ("Gate mould", 3, 1.15f, -2.6f, 0.42f, new Vector3(0.94f, 0.506f, 0.34f), 0.167f, 0.55f, 0.25f),
            })
            {
                bool round = number == 1;
                var mould = Tool(rack, name, Beside(x, z) + Vector3.up * (round ? 0.28f : 0.1f), round ? Quaternion.Euler(90, 35, 0) : Quaternion.Euler(0, 12 - 25 * number, 0), 0.8f);
                look(mould, name.Replace(" ", ""));
                Box(mould, new Vector3(0, middle, 0), size);
                foreach (float side in new[] { -1f, 1f }) Grip(mould, new Vector3(end * side, hold, 0), Quaternion.Euler(90, 0, 0), 0.15f, 0.016f);
                Pointer(mould, new Vector3(0, deep, 0), PointGraph(name, "_QWMould" + number, "right", "up", false));
            }
        }

        // ---------------------------------------------------------------- water guns

        const string WetName = "_QWSoaked"; // how wet the view of this player is, 0 to 1

        /// <summary>Six for a water fight, on a rack of their own. Each has its own place among the jets of Touch.hlsl.</summary>
        static Transform WaterGuns(Color[] sand, Material look)
        {
            // The back of the tool board.
            var board = GameObject.Find("Tool board").transform;
            var rack = Made("GunRack", "Gun rack", board.TransformPoint(0, 0, 0.07f), board.eulerAngles.y + 180);
            Block(rack, "Boards", new Vector3(0, 1.36f, 0), new Vector3(2.44f, 1.06f, 0.036f));
            Label(rack, "<b>WATER FIGHT</b>", new Vector3(0, 1.798f, -0.0195f), new Vector2(1.6f, 0.2f), 1.1f, Ink, TextAlignmentOptions.Center);

            // Sounds and wet glasses of whoever is hit.
            var wet = new GameObject("Soaked");
            Sound(wet, "Step water", 0.8f, 1, 0, false, false);
            Run(wet, DryGraph());
            var glass = MaterialAt("Wet view", "QuestWater/World/Soaked");
            const int drops = 34;
            var corners = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) };
            Draw(null, "Drops before the eyes", Put(new Mesh
            {
                vertices = Enumerable.Range(0, drops).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                triangles = Enumerable.Range(0, drops).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                bounds = new Bounds(Vector3.zero, Vector3.one * 2000),
            }, $"{Folder}/Meshes/Wet view.asset"), glass);

            int number = 0;
            foreach (string kind in new[] { "Soaker", "Pistol" })
                foreach (string colour in new[] { "orange", "green", "pink" })
                {
                    bool big = kind == "Soaker";
                    int column = number % 3 - 1;
                    var gun = Tool(rack, $"{kind} {colour}", new Vector3(0.82f * column - 0.08f, big ? 1.272f : 0.972f, -0.075f), Quaternion.LookRotation(Vector3.right, Vector3.up), big ? 0.9f : 0.5f);
                    Draw(gun, "Look", Toy(kind + colour), look);
                    var hand = new Vector3(0, -0.02f, -0.075f);
                    Grip(gun, hand, Quaternion.identity, 0.13f, 0.032f, BSGrabType.Point);
                    if (big) Grip(gun, new Vector3(0, 0.034f, 0.272f), Quaternion.Euler(90, 0, 0), 0.13f, 0.028f);
                    var (low, high, back, front, wide) = big ? (0.012f, 0.24f, -0.31f, 0.46f, 0.1f) : (0.025f, 0.165f, -0.155f, 0.24f, 0.074f);
                    HeldBox(gun, hand, new Vector3(0, (low + high) / 2, (back + front) / 2), new Vector3(wide, high - low, front - back));
                    foreach (float peg in big ? new[] { -0.16f, 0.125f } : new[] { -0.122f, 0.052f })
                        Block(rack, "Peg", new Vector3(0.82f * column - 0.08f + peg, (big ? 1.297f : 0.992f) - 0.012f, -0.0725f), new Vector3(0.024f, 0.024f, 0.145f));
                    var tip = Pointer(gun, big ? new Vector3(0, 0.078f, 0.475f) : new Vector3(0, 0.06f, 0.252f), PointGraph("Water gun " + number, "_QWJet" + number, "forward", "forward", false));
                    Sound(tip, "Jet", 0, 1, 14, true, true).pitch = big ? 0.86f : 1.12f;
                    Run(gun.gameObject, TriggerGraph(Triggers(gun, gun.gameObject)));
                    Vars(gun.gameObject).Set("holds", 0f);
                    Run(tip, JetGraph(number, big ? 1.45f : 1));
                    var kept = Vars(tip);
                    kept.Set("gun", gun.gameObject);
                    foreach (string name in new[] { "press", "theirs", "next word", "when", "next hit" }) kept.Set(name, 0f);
                    kept.Set("splash", wet.GetComponent<AudioSource>());
                    number++;
                }

            var stream = MaterialAt("Jet", "QuestWater/World/Jet");
            stream.SetTexture("_Touch", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Touch.asset"));
            EditorUtility.SetDirty(stream);
            int all = JetDrops * number;
            corners = new[] { new Vector3(0, -1), new Vector3(-1, 0), new Vector3(0, 1), new Vector3(1, 0) };
            Draw(null, "Jets of water", Put(new Mesh
            {
                vertices = Enumerable.Range(0, all).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                triangles = Enumerable.Range(0, all).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                bounds = new Bounds(Vector3.zero, new Vector3(WaterSim.Domain, 24, WaterSim.Domain)),
            }, $"{Folder}/Meshes/Jet.asset"), stream);
            return rack;
        }

        /// <summary>The view dries by itself.</summary>
        static ScriptGraphAsset DryGraph()
        {
            var g = new FlowGraph { title = "Soaked", summary = "The drops before this player's eyes dry." };
            var set = SetGlobal(g, "SetGlobalFloat", typeof(float), 0, 0);
            Add(g, new Update(), -300, 0).trigger.ConnectToValid(set.enter);
            Give(set, 0, WetName);
            Do(g, typeof(Mathf), "MoveTowards", -200, 300, Global(g, WetName, -500, 300), 0f, Times(g, Of(g, typeof(Time), "deltaTime", -600, 400), null, 0.3f, -450, 400)).ConnectToValid(set.inputParameters[1]);
            return SaveGraph("Soaked", g);
        }

        static GameObject Pointer(Transform tool, Vector3 at, ScriptGraphAsset graph)
        {
            var tip = new GameObject("Tip");
            tip.transform.SetParent(tool, false);
            tip.transform.localPosition = at;
            Run(tip, graph);
            return tip;
        }

        /// <summary>Every frame, as plain numbers: X, Y, Z of a place, A and B, x and z of one of its directions, U, the height of one.</summary>
        static ScriptGraphAsset PointGraph(string title, string name, string side, string lift, bool held)
        {
            var g = new FlowGraph { title = title, summary = "Tells the beach where this is and which way it points." };
            var last = Add(g, new Update(), -300, 0).trigger;
            float x = 0;
            void Say(string letter, object value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), x, 0);
                Give(set, 0, name + letter);
                if (value is ValueOutput o) o.ConnectToValid(set.inputParameters[1]); else Give(set, 1, value);
                last.ConnectToValid(set.enter);
                last = set.exit;
                x += 300;
            }
            foreach (var (letter, member, axis) in new[] { ("X", "position", "x"), ("Y", "position", "y"), ("Z", "position", "z"), ("A", side, "x"), ("U", lift, "y"), ("B", side, "z") })
                Say(letter, Of(g, typeof(Vector3), axis, x, 220, Of(g, typeof(Transform), member, x - 200, 420)));
            if (!held) return SaveGraph(title, g);
            var ask = AskWhether(g, Add(g, new HolderId(), x - 200, 220).isHeld, x, 0);
            last.ConnectToValid(ask.enter);
            x += 300;
            last = ask.ifTrue;
            Say("H", 1f);
            last = ask.ifFalse;
            Say("H", 0f);
            return SaveGraph(title, g);
        }

        static ValueOutput Plain(FlowGraph g, float value, float x, float y) => Add(g, new Literal(typeof(float), value), x, y).output;

        /// <summary>Goes on when a word sent by another player starts like this, and this player does not hold the thing themself.</summary>
        static ControlOutput Told(FlowGraph g, string word, float x, float y, out ValueOutput said)
        {
            var heard = Add(g, new OnOneShot(), x, y);
            said = heard.result;
            var ours = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), x + 200, y);
            heard.result.ConnectToValid(ours.target);
            Give(ours, 0, word);
            heard.trigger.ConnectToValid(ours.enter);
            var yes = AskWhether(g, ours.result, x + 400, y);
            ours.exit.ConnectToValid(yes.enter);
            var own = AskWhether(g, Add(g, new IsHeldByMe(), x + 500, y + 200).held, x + 700, y); // a word of one's own may come back
            yes.ifTrue.ConnectToValid(own.enter);
            return own.ifFalse;
        }

        /// <summary>Is this held by the player here, and is the trigger of that hand pulled?</summary>
        static ScriptGraphAsset TriggerGraph(int handles)
        {
            var g = new FlowGraph { title = "Trigger", summary = "Keeps whether this is held here, and whether the trigger of the hand that holds it is pulled." };
            float at = 1200;
            var held = AskWhether(g, Add(g, new IsHeldByMe(), -700, 200).held, -500, 0);
            Add(g, new Update(), -900, 0).trigger.ConnectToValid(held.enter);
            var yes = Keep(g, "holds", Plain(g, 1, -300, 100), -100, -100);
            var no = Keep(g, "holds", Plain(g, 0, -300, 400), -100, 300);
            held.ifTrue.ConnectToValid(yes.assign);
            held.ifFalse.ConnectToValid(no.assign);
            var both = Keep(g, "mine", Plain(g, 0, 100, 200), 300, 0);
            yes.assigned.ConnectToValid(both.assign);
            no.assigned.ConnectToValid(both.assign);
            Pulled(g, handles, both.assigned, ref at);
            return SaveGraph("Trigger " + handles, g);
        }

        /// <summary>
        /// The trigger of the hand that holds it makes it squirt. The others hear of it twice a second while it does; where the water goes
        /// each device works out by itself, and each player also whether it hits them.
        /// </summary>
        static ScriptGraphAsset JetGraph(int number, float power)
        {
            var g = new FlowGraph { title = "Squirt", summary = "The trigger of the hand that holds this makes it squirt." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);

            Told(g, JetWord + number, -900, 1600, out _).ConnectToValid(Keep(g, "theirs", Sum(g, Now(-100, 1800), 1, 0.75f, 50, 1800), 200, 1600).assign);

            const float at = 0;
            // Only the gun itself knows who holds it, not this part of it.
            ValueOutput Gun(string name, float x, float y)
            {
                var get = Add(g, new GetVariable { kind = VariableKind.Object }, x - 100, y);
                get.name.SetDefaultValue(name);
                Kept(g, "gun", x - 300, y).ConnectToValid(get.@object);
                return Sum(g, get.value, 1, 0, x, y);
            }
            // A word of one's own may come back: it does not count while one holds the gun.
            var on = Do(g, typeof(Mathf), "Max", at, 400, Gun("mine", at - 300, 400), Do(g, typeof(Mathf), "Clamp01", at - 100, 600,
                Less(g, Do(g, typeof(Mathf), "Ceil", at - 300, 600, Less(g, KeptAs(g, "theirs", at - 700, 600), Now(at - 700, 750), at - 500, 600)), Gun("holds", at - 400, 900), at - 200, 600)));
            var press = Keep(g, "press", Do(g, typeof(Mathf), "MoveTowards", at + 200, 200, KeptAs(g, "press", at - 100, 200), on,
                Times(g, Of(g, typeof(Time), "deltaTime", at - 100, 800), null, 5, at + 50, 800)), at + 400, 0);
            Add(g, new Update(), -900, 0).trigger.ConnectToValid(press.assign);
            var s = new Steps(g, press.assigned, at + 700);
            var tell = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
            Give(tell, 0, $"_QWJet{number}H");
            Times(g, KeptAs(g, "press", s.x - 300, 200), null, power, s.x - 150, 200).ConnectToValid(tell.inputParameters[1]);
            s.Next(tell.enter, tell.exit);
            var loud = Add(g, new SetMember(new Member(typeof(AudioSource), "volume")), s.x, 0);
            Times(g, KeptAs(g, "press", s.x - 300, 200), null, 0.55f * Loud, s.x - 100, 200).ConnectToValid(loud.input);
            s.Next(loud.assign, loud.assigned);
            var mine = Ask(g, Gun("mine", s.x - 200, 300), true, 0.5f, s.x, 0);
            s.Next(mine.enter, mine.ifTrue);
            Hits(g, mine.ifFalse, power, s.x + 300, 2600);
            s.x += 200;
            var due = Ask(g, Now(s.x - 300, 300), true, KeptAs(g, "next word", s.x - 300, 400), s.x, 0);
            s.Next(due.enter, due.ifTrue);
            var later = Keep(g, "next word", Sum(g, Now(s.x - 300, 500), 1, 0.5f, s.x - 150, 500), s.x, 0);
            s.Next(later.assign, later.assigned);
            var send = Add(g, new SendOneShot(), s.x, 0);
            Add(g, new Literal(typeof(string), JetWord + number), s.x - 200, 200).output.ConnectToValid(send.data);
            s.Next(send.inputTrigger, send.outputTrigger);
            return SaveGraph("Squirt " + number, g);
        }

        /// <summary>Does this gun's water, as JET_SPEED of Touch.hlsl lets it fly, meet this player? Then it splashes, pushes a little, and wets the view.</summary>
        static void Hits(FlowGraph g, ControlOutput after, float power, float x, float y)
        {
            var s = new Steps(g, after, x);
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, s.x, y); s.Next(ask.enter, ask.ifTrue); s.x += 900; }
            ValueOutput Way(string axis, float h) => Of(g, typeof(Vector3), axis, s.x - 600, h, Of(g, typeof(Transform), "forward", s.x - 800, h));
            ValueOutput Muzzle(string axis, float h) => Of(g, typeof(Vector3), axis, s.x - 600, h, Of(g, typeof(Transform), "position", s.x - 800, h));
            ValueOutput Off(string axis, float h) => Less(g, PlayerAxis(g, axis, s.x - 600, h), Muzzle(axis, h + 150), s.x - 400, h);
            ValueOutput Speed(float h) => Sum(g, KeptAs(g, "press", s.x - 800, h), 7 * power, 2, s.x - 600, h);
            ValueOutput When(float h) => KeptAs(g, "when", s.x - 800, h);
            // The same length on the level for both: how far it points there, never nothing.
            ValueOutput Level(float h) => Do(g, typeof(Mathf), "Max", s.x - 250, h, Plus(g, Times(g, Way("x", h), Way("x", h + 100), 1, s.x - 450, h), Times(g, Way("z", h + 200), Way("z", h + 300), 1, s.x - 450, h + 200), s.x - 350, h), 0.01f);
            Must(KeptAs(g, "press", s.x - 200, y + 300), true, 0.6f);
            Must(Of(g, typeof(Time), "time", s.x - 200, y + 300), true, KeptAs(g, "next hit", s.x - 200, y + 400));
            var share = Add(g, new ScalarDivide(), s.x - 100, y + 400);
            Plus(g, Times(g, Off("x", y + 400), Way("x", y + 700), 1, s.x - 300, y + 400), Times(g, Off("z", y + 800), Way("z", y + 1100), 1, s.x - 300, y + 800), s.x - 200, y + 400).ConnectToValid(share.dividend);
            Times(g, Level(y + 1300), Speed(y + 1800), 1, s.x - 150, y + 1300).ConnectToValid(share.divisor);
            var keep = Keep(g, "when", share.quotient, s.x, y);
            s.Next(keep.assign, keep.assigned);
            s.x += 900;
            Must(When(y + 300), true, 0.03f);
            Must(When(y + 300), false, 1.7f);
            // How far to the side it goes by,
            Must(Do(g, typeof(Mathf), "Abs", s.x - 150, y + 400, Less(g, Times(g, Off("x", y + 400), Way("z", y + 700), 1, s.x - 300, y + 400), Times(g, Off("z", y + 800), Way("x", y + 1100), 1, s.x - 300, y + 800), s.x - 200, y + 400)), false,
                Times(g, Do(g, typeof(Mathf), "Sqrt", s.x - 200, y + 1300, Level(y + 1300)), null, 0.32f, s.x - 100, y + 1300));
            // and how high over the head.
            ValueOutput Over(float h) => Less(g, Plus(g, Muzzle("y", h), Times(g, When(h + 100), Plus(g, Sum(g, When(h + 200), -4.9f, 0, s.x - 600, h + 200), Times(g, Way("y", h + 300), Speed(h + 400), 1, s.x - 500, h + 300), s.x - 350, h + 200), 1, s.x - 250, h + 100), s.x - 200, h), PlayerAxis(g, "y", s.x - 600, h + 600), s.x - 100, h);
            Must(Over(y + 400), false, 0.25f);
            Must(Over(y + 400), true, -1.6f);

            var next = Keep(g, "next hit", Sum(g, Of(g, typeof(Time), "time", s.x - 300, y + 300), 1, 0.22f, s.x - 150, y + 300), s.x, y);
            s.Next(next.assign, next.assigned);
            s.x += 300;
            var wet = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, y);
            Give(wet, 0, WetName);
            Do(g, typeof(Mathf), "Min", s.x - 100, y + 300, Sum(g, Global(g, WetName, s.x - 500, y + 300), 1, 0.22f, s.x - 250, y + 300), 1f).ConnectToValid(wet.inputParameters[1]);
            s.Next(wet.enter, wet.exit);
            var splash = Call(g, typeof(AudioSource), "Play", s.x, y, Kept(g, "splash", s.x - 200, y + 200));
            s.Next(splash.enter, splash.exit);
            s.x += 900;
            Shove(g, s, v =>
            {
                Times(g, Way("x", y + 400), null, 0.9f * power, s.x - 300, y + 400).ConnectToValid(v.inputParameters[0]);
                Give(v, 1, 0.35f);
                Times(g, Way("z", y + 700), null, 0.9f * power, s.x - 300, y + 700).ConnectToValid(v.inputParameters[2]);
            });
        }

        // ---------------------------------------------------------------- drinks

        /// <summary>Takes a cocktail apart. Straw and fruit are small parts; of the large ones the glass is painted pale blue, the rest is the drink.</summary>
        static (Mesh glass, Mesh drink, Mesh fruit, Vector3 foot) Poured(Mesh whole, string name)
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes($"{Props}/Cocktail.png"));
            var v = whole.vertices;
            var uv = whole.uv;
            var t = whole.triangles;
            // Parts that hang together; straw, fruit and umbrella are small ones.
            var number = new Dictionary<Vector3Int, int>();
            var root = new List<int>();
            int Find(int a) { while (root[a] != a) a = root[a]; return a; }
            int Id(Vector3 p)
            {
                var key = Vector3Int.RoundToInt(p * 5000);
                if (!number.TryGetValue(key, out int i)) { number[key] = i = root.Count; root.Add(i); }
                return i;
            }
            for (int i = 0; i < t.Length; i += 3)
                for (int k = 1; k < 3; k++) root[Find(Id(v[t[i]]))] = Find(Id(v[t[i + k]]));
            var wide = Enumerable.Range(0, t.Length).GroupBy(i => Find(Id(v[t[i]]))).ToDictionary(p => p.Key, p =>
                Mathf.Min(p.Max(i => v[t[i]].x) - p.Min(i => v[t[i]].x), p.Max(i => v[t[i]].z) - p.Min(i => v[t[i]].z)));
            string Kind(int i)
            {
                if (wide[Find(Id(v[t[i]]))] < 0.1f) return "fruit";
                var c = Color.black;
                foreach (var w in new[] { Vector3.one / 3, new Vector3(0.6f, 0.2f, 0.2f), new Vector3(0.2f, 0.6f, 0.2f), new Vector3(0.2f, 0.2f, 0.6f) })
                {
                    var p = uv[t[i]] * w.x + uv[t[i + 1]] * w.y + uv[t[i + 2]] * w.z;
                    c += picture.GetPixelBilinear(p.x, p.y) / 4;
                }
                return c.b > 0.7f && c.b >= c.g - 0.02f && c.b > c.r + 0.02f ? "glass" : "drink";
            }
            var kinds = Enumerable.Range(0, t.Length / 3).ToLookup(i => Kind(3 * i));
            var normals = whole.normals;
            var colors = whole.colors;
            Mesh Part(string which, Vector3 from)
            {
                var corners = kinds[which].SelectMany(i => new[] { t[3 * i], t[3 * i + 1], t[3 * i + 2] }).ToArray();
                var used = corners.Distinct().ToArray();
                var at = used.Select((p, i) => (p, i)).ToDictionary(p => p.p, p => p.i);
                var m = new Mesh
                {
                    vertices = used.Select(i => v[i] - from).ToArray(), normals = used.Select(i => normals[i]).ToArray(), uv = used.Select(i => uv[i]).ToArray(),
                    colors = used.Select(i => colors[i]).ToArray(), triangles = corners.Select(i => at[i]).ToArray(),
                };
                m.RecalculateBounds();
                return Put(m, $"{Folder}/Meshes/{name} {which}.asset");
            }
            var all = kinds["drink"].SelectMany(i => new[] { v[t[3 * i]], v[t[3 * i + 1]], v[t[3 * i + 2]] }).ToArray();
            var foot = new Vector3((all.Min(p => p.x) + all.Max(p => p.x)) / 2, all.Min(p => p.y), (all.Min(p => p.z) + all.Max(p => p.z)) / 2);
            UnityEngine.Object.DestroyImmediate(picture);
            return (Part("glass", Vector3.zero), Part("drink", foot), Part("fruit", Vector3.zero), foot);
        }

        static void Drinkable(Transform cup, Mesh whole, Material look, float size, int number)
        {
            var (glass, drink, fruit, foot) = Poured(whole, cup.name);
            Draw(cup, "Glass", glass, MaterialAt("Glass", "QuestWater/World/Glass")).localScale = Vector3.one * size;
            Draw(cup, "Straw and fruit", fruit, look).localScale = Vector3.one * size;
            var inside = new GameObject("Drink").transform;
            inside.SetParent(cup, false);
            inside.localPosition = foot * size;
            Draw(inside, "Look", drink, look).localScale = Vector3.one * size;
            var rim = new GameObject("Rim").transform;
            rim.SetParent(cup, false);
            rim.localPosition = Vector3.up * (whole.bounds.max.y * size - 0.02f);
            Sound(cup.gameObject, "Sip", 0.8f, 0.5f, 6, false, false);
            Run(cup.gameObject, DrinkGraph());
            var kept = Vars(cup.gameObject);
            kept.Set("rim", rim);
            kept.Set("drink", inside);
            kept.Set("sip", Clip("Sip"));
            kept.Set("last sip", Clip("Last sip"));
            kept.Set("number", (float)number);
            kept.Set("level", 4f);
            kept.Set("now", 1f);
            foreach (string name in new[] { "next look", "next sip", "refill", "word" }) kept.Set(name, 0f);
        }

        /// <summary>Held to the mouth it is drunk in four sips, for everybody to see. Half a minute later it is full again.</summary>
        static ScriptGraphAsset DrinkGraph()
        {
            var g = new FlowGraph { title = "Drink", summary = "Held to the mouth it is drunk in four sips. Later it is full again." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            void Sips(Steps s, float y)
            {
                foreach (var (name, after) in new[] { ("refill", 30f), ("next sip", 0.9f) })
                {
                    var keep = Keep(g, name, Sum(g, Now(s.x - 300, y + 250), 1, after, s.x - 150, y + 250), s.x, y);
                    s.Next(keep.assign, keep.assigned);
                    s.x += 200;
                }
                var done = Ask(g, KeptAs(g, "level", s.x - 200, y + 300), false, 0.5f, s.x, y);
                s.Next(done.enter, done.ifTrue);
                s.x += 200;
                foreach (var (from, clip, off) in new[] { (done.ifTrue, "last sip", -150f), (done.ifFalse, "sip", 350f) })
                {
                    var play = Add(g, new InvokeMember(new Member(typeof(AudioSource), "PlayOneShot", new[] { typeof(AudioClip), typeof(float) })), s.x, y + off);
                    Kept(g, clip, s.x - 200, y + off + 100).ConnectToValid(play.inputParameters[0]);
                    Give(play, 1, 1f);
                    from.ConnectToValid(play.enter);
                }
            }

            // What is seen glides to what is left.
            var s = new Steps(g, Often(g, "next look", 0.05f, -1500, 0), 0);
            var share = Do(g, typeof(Mathf), "Pow", s.x - 300, 450, Do(g, typeof(Mathf), "Clamp01", s.x - 420, 450, Times(g, KeptAs(g, "level", s.x - 800, 450), null, 0.25f, s.x - 550, 450)), 0.45f);
            var now = Keep(g, "now", Do(g, typeof(Mathf), "MoveTowards", s.x - 150, 300, KeptAs(g, "now", s.x - 400, 300), share, 0.05f), s.x, 0);
            s.Next(now.assign, now.assigned);
            s.x += 200;
            var size = Triple(g, s.x, 0);
            for (int i = 0; i < 3; i++) KeptAs(g, "now", s.x - 300, 200 + 100 * i).ConnectToValid(size.inputParameters[i]);
            s.Next(size.enter, size.exit);
            var scale = Add(g, new SetMember(new Member(typeof(Transform), "localScale")), s.x, 0);
            Kept(g, "drink", s.x - 200, 200).ConnectToValid(scale.target);
            size.result.ConnectToValid(scale.input);
            s.Next(scale.assign, scale.assigned);
            s.x += 200;

            var held = AskWhether(g, Add(g, new IsHeldByMe(), s.x - 200, 200).held, s.x, 0);
            s.Next(held.enter, held.ifTrue);
            // Not in a hand here: full again after a while.
            var late = Ask(g, Now(s.x - 300, 900), true, KeptAs(g, "refill", s.x - 300, 1000), s.x, 700);
            held.ifFalse.ConnectToValid(late.enter);
            late.ifTrue.ConnectToValid(Keep(g, "level", Plain(g, 4, s.x + 150, 900), s.x + 300, 700).assign);

            void Must(ValueOutput a, bool above, object than) { s.x += 200; var ask = Ask(g, a, above, than, s.x, 0); s.Next(ask.enter, ask.ifTrue); s.x += 200; }
            Must(KeptAs(g, "level", s.x - 100, 300), true, 0.5f);
            Must(Now(s.x - 100, 300), true, KeptAs(g, "next sip", s.x - 100, 400));
            Must(Do(g, typeof(Vector3), "Distance", s.x, 300, Of(g, typeof(Transform), "position", s.x - 150, 300, Kept(g, "rim", s.x - 350, 300)), Add(g, new GetLocalUserState(), s.x - 350, 450).userPosition), false, 0.24f);
            var less = Keep(g, "level", Do(g, typeof(Mathf), "Round", s.x - 100, 300, Sum(g, KeptAs(g, "level", s.x - 500, 300), 1, -1, s.x - 300, 300)), s.x, 0);
            s.Next(less.assign, less.assigned);
            var text = Add(g, new InvokeMember(new Member(typeof(int), "ToString", Type.EmptyTypes)), s.x + 100, 0);
            Do(g, typeof(Mathf), "RoundToInt", s.x, 300, Plus(g, Times(g, KeptAs(g, "number", s.x - 500, 300), null, 10, s.x - 300, 300), KeptAs(g, "level", s.x - 500, 450), s.x - 150, 300)).ConnectToValid(text.target);
            s.Next(text.enter, text.exit);
            s.x += 100;
            var send = Add(g, new SendOneShot(), s.x, 0);
            Do(g, typeof(string), "Concat", s.x - 100, 300, Add(g, new Literal(typeof(string), CupWord), s.x - 300, 300).output, text.result).ConnectToValid(send.data);
            s.Next(send.inputTrigger, send.outputTrigger);
            Sips(s, 0);

            // Somebody else drank.
            var told = Told(g, CupWord, -1500, 2000, out var said);
            var bare = Add(g, new InvokeMember(new Member(typeof(string), "Replace", new[] { typeof(string), typeof(string) })), -500, 2000);
            said.ConnectToValid(bare.target);
            Give(bare, 0, CupWord);
            Give(bare, 1, "");
            told.ConnectToValid(bare.enter);
            var read = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), -250, 2000);
            bare.result.ConnectToValid(read.inputParameters[0]);
            bare.exit.ConnectToValid(read.enter);
            var word = Keep(g, "word", Less(g, read.result, Times(g, KeptAs(g, "number", -300, 2300), null, 10, -100, 2300), 50, 2200), 200, 2000);
            read.exit.ConnectToValid(word.assign);
            var t = new Steps(g, word.assigned, 600);
            foreach (var (above, than) in new[] { (true, -0.5f), (false, 4.5f) })
            {
                var ask = Ask(g, KeptAs(g, "word", t.x - 200, 2300), above, than, t.x, 2000);
                t.Next(ask.enter, ask.ifTrue);
                t.x += 300;
            }
            var left = Keep(g, "level", KeptAs(g, "word", t.x - 200, 2300), t.x, 2000);
            t.Next(left.assign, left.assigned);
            t.x += 200;
            Sips(t, 2000);
            return SaveGraph("Drink", g);
        }

        // ---------------------------------------------------------------- aim

        static Transform Aims(Transform on, params Vector3[] at)
        {
            var all = new GameObject("Aims").transform;
            all.SetParent(on, false);
            foreach (var p in at)
            {
                var o = new GameObject("Aim").transform;
                o.SetParent(all, false);
                o.localPosition = p;
            }
            return all;
        }

        /// <param name="slowest">Seconds it flies at least: a ring must come down from above.</param>
        static void Aimed(Transform thing, Transform aims, float slowest, bool flat)
        {
            Run(thing.gameObject, AimGraph());
            var kept = Vars(thing.gameObject);
            kept.Set("aims", aims);
            kept.Set("spot", Vector3.zero);
            foreach (var (name, value) in new[] { ("slowest", slowest), ("flat", flat ? 1f : 0f), ("let go", -9f), ("aimed", 1f), ("best", 0f), ("flight", 1f), ("until", 0f) }) kept.Set(name, value);
        }

        /// <summary>
        /// Thrown roughly at one of the places, its flight is bent towards the one that was meant: nearly all the way up to 14 degrees
        /// beside it, less and less from there, not at all from 30 on. So a bad throw still misses.
        /// </summary>
        static ScriptGraphAsset AimGraph()
        {
            var g = new FlowGraph { title = "Helps to aim", summary = "Bends a throw towards what it was meant for." };
            Type body = typeof(Rigidbody);
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            ValueOutput Part(string axis, ValueOutput of, float x, float y) => Of(g, typeof(Vector3), axis, x, y, of);
            ValueOutput Speed(float x, float y) => Of(g, body, "linearVelocity", x, y);
            ValueOutput Level(ValueOutput a, ValueOutput b, float x, float y)
            {
                var flat = Triple(g, x, y);
                a.ConnectToValid(flat.inputParameters[0]);
                Give(flat, 1, 0f);
                b.ConnectToValid(flat.inputParameters[2]);
                return flat.result;
            }
            // Over the ground: how it flies, and the way to a place.
            ValueOutput Flying(float x, float y) => Level(Part("x", Speed(x - 400, y), x - 200, y), Part("z", Speed(x - 400, y + 100), x - 200, y + 100), x, y);
            ValueOutput Gap(string axis, ValueOutput to, float x, float y) => Less(g, Part(axis, to, x - 150, y), Part(axis, Of(g, typeof(Transform), "position", x - 300, y + 100), x - 150, y + 100), x, y);
            ValueOutput Way(ValueOutput to, float x, float y) => Level(Gap("x", to, x - 200, y), Gap("z", to, x - 200, y + 220), x, y);
            ValueOutput Long(ValueOutput v, float x, float y) => Of(g, typeof(Vector3), "magnitude", x, y, v);
            ValueOutput Over(ValueOutput by, float x, float y)
            {
                var one = Add(g, new ScalarDivide(), x, y);
                Plain(g, 1, x - 150, y - 80).ConnectToValid(one.dividend);
                by.ConnectToValid(one.divisor);
                return one.quotient;
            }

            var held = AskWhether(g, Add(g, new HolderId(), -1000, 200).isHeld, -800, 0);
            Add(g, new Update(), -1000, 0).trigger.ConnectToValid(held.enter);
            var gone = Keep(g, "let go", Now(-600, -400), -400, -500);
            held.ifTrue.ConnectToValid(gone.assign);
            gone.assigned.ConnectToValid(Keep(g, "aimed", Plain(g, 0, -250, -400), -100, -500).assign);

            var theirs = AskWhether(g, Of(g, body, "isKinematic", -700, 250), -500, 0);
            held.ifFalse.ConnectToValid(theirs.enter);
            var free = Ask(g, KeptAs(g, "aimed", -400, 300), false, 0.5f, -100, 0);
            theirs.ifFalse.ConnectToValid(free.enter);

            // On its way: a ring is turned level, whichever face is up.
            {
                var s = new Steps(g, free.ifFalse, 200);
                var flies = Ask(g, Now(s.x - 200, 1200), false, KeptAs(g, "until", s.x - 200, 1300), s.x, 1000);
                s.Next(flies.enter, flies.ifTrue);
                s.x += 200;
                var ring = Ask(g, KeptAs(g, "flat", s.x - 200, 1300), true, 0.5f, s.x, 1000);
                s.Next(ring.enter, ring.ifTrue);
                s.x += 400;
                ValueOutput Up(string axis, float y) => Part(axis, Of(g, typeof(Transform), "up", s.x - 600, y), s.x - 450, y);
                var side = Do(g, typeof(Mathf), "Sign", s.x - 300, 1600, Up("y", 1600));
                var turn = Triple(g, s.x, 1000);
                Times(g, Times(g, Up("z", 1200), side, 1, s.x - 250, 1200), null, -9, s.x - 100, 1200).ConnectToValid(turn.inputParameters[0]);
                Give(turn, 1, 3f);
                Times(g, Times(g, Up("x", 1400), side, 1, s.x - 250, 1400), null, 9, s.x - 100, 1400).ConnectToValid(turn.inputParameters[2]);
                s.Next(turn.enter, turn.exit);
                var set = Add(g, new SetMember(new Member(body, "angularVelocity")), s.x, 1000);
                turn.result.ConnectToValid(set.input);
                s.Next(set.assign, set.assigned);
            }

            // Just let go, and thrown, not dropped.
            var t = new Steps(g, free.ifTrue, 400);
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, t.x, 0); t.Next(ask.enter, ask.ifTrue); t.x += 600; }
            void Keeps(string name, ValueOutput value) { var keep = Keep(g, name, value, t.x, 0); t.Next(keep.assign, keep.assigned); t.x += 500; }
            ValueOutput Since() => Less(g, Now(t.x - 400, 200), KeptAs(g, "let go", t.x - 500, 300), t.x - 250, 200);
            Must(Since(), true, 0.03f);
            Keeps("aimed", Plain(g, 1, t.x - 200, 200));
            Must(Since(), false, 0.2f);
            Must(Long(Flying(t.x - 350, 200), t.x - 250, 200), true, 1.2f);
            Keeps("best", Plain(g, 30, t.x - 200, 200));
            {
                var loop = Add(g, new For(), t.x, 0);
                loop.firstIndex.SetDefaultValue(0);
                loop.step.SetDefaultValue(1);
                Of(g, typeof(Transform), "childCount", t.x - 200, 200, Kept(g, "aims", t.x - 400, 200)).ConnectToValid(loop.lastIndex);
                t.Next(loop.enter, loop.exit);
                float x = t.x, y = 1800;
                var child = Add(g, new InvokeMember(new Member(typeof(Transform), "GetChild", new[] { typeof(int) })), x, y);
                Kept(g, "aims", x - 200, y + 200).ConnectToValid(child.target);
                loop.currentIndex.ConnectToValid(child.inputParameters[0]);
                loop.body.ConnectToValid(child.enter);
                var spot = Of(g, typeof(Transform), "position", x + 200, y + 200, child.result);
                var last = child.exit;
                void Only(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, x, y); last.ConnectToValid(ask.enter); last = ask.ifTrue; x += 1200; }
                ValueOutput Off() => Do(g, typeof(Vector3), "Angle", x - 200, y + 300, Flying(x - 350, y + 300), Way(spot, x - 350, y + 600));
                x += 1000;
                Only(Long(Way(spot, x - 350, y + 300), x - 200, y + 300), true, 0.5f);
                Only(Long(Way(spot, x - 350, y + 300), x - 200, y + 300), false, 9f);
                Only(Off(), false, KeptAs(g, "best", x - 300, y + 1100));
                var better = Keep(g, "best", Off(), x, y);
                last.ConnectToValid(better.assign);
                better.assigned.ConnectToValid(Keep(g, "spot", spot, x + 300, y).assign);
                t.x += 400;
            }
            Must(KeptAs(g, "best", t.x - 300, 200), false, 29.5f);
            t.x += 600;
            var pace = Do(g, typeof(Mathf), "Max", t.x - 450, 800, Long(Flying(t.x - 700, 800), t.x - 600, 800), 1f);
            Keeps("flight", Do(g, typeof(Mathf), "Clamp", t.x - 100, 200, Times(g, Long(Way(Kept(g, "spot", t.x - 1200, 200), t.x - 600, 200), t.x - 450, 200), Over(pace, t.x - 350, 800), 1, t.x - 250, 200), KeptAs(g, "slowest", t.x - 400, 1100), 1.3f));
            Keeps("until", Plus(g, Now(t.x - 400, 200), KeptAs(g, "flight", t.x - 400, 300), t.x - 200, 200));
            t.x += 900;
            {
                ValueOutput Goes(string axis, float y) => Times(g, Gap(axis, Kept(g, "spot", t.x - 1000, y), t.x - 500, y), Over(KeptAs(g, "flight", t.x - 700, y + 250), t.x - 400, y + 250), 1, t.x - 250, y);
                var speed = Triple(g, t.x, 0);
                Goes("x", 300).ConnectToValid(speed.inputParameters[0]);
                Plus(g, Goes("y", 700), Times(g, KeptAs(g, "flight", t.x - 600, 1050), null, 4.905f, t.x - 300, 1050), t.x - 130, 700).ConnectToValid(speed.inputParameters[1]);
                Goes("z", 1300).ConnectToValid(speed.inputParameters[2]);
                t.Next(speed.enter, speed.exit);
                var fly = Add(g, new SetMember(new Member(body, "linearVelocity")), t.x + 300, 0);
                var much = Times(g, Do(g, typeof(Mathf), "InverseLerp", t.x - 150, 500, 30f, 14f, KeptAs(g, "best", t.x - 350, 500)), null, 0.96f, t.x, 500);
                Do(g, typeof(Vector3), "Lerp", t.x + 100, 300, Speed(t.x - 100, 300), speed.result, much).ConnectToValid(fly.input);
                t.Next(fly.assign, fly.assigned);
            }
            return SaveGraph("Helps to aim", g);
        }
    }
}
