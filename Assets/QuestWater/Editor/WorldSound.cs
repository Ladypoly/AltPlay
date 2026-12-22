using System;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// What the beach sounds like. The clips come from Art/make_sounds.py. Surf, gulls and palms just loop; the rest follows how tools,
    /// hands and the player move. Tools are shared by Altspace, so everybody hears them dig and pour.
    /// </summary>
    public static partial class WorldSetup
    {
        static AudioClip Clip(string name, bool stream = false)
        {
            string path = $"{Root}/Sounds/{name}.wav";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path) ?? throw new InvalidOperationException(path + " is missing: run Art/make_sounds.py");
            var want = new AudioImporterSampleSettings
            {
                // Loops stay packed in memory; short ones are unpacked, so that they start at once.
                loadType = stream ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis, quality = stream ? 0.35f : 0.5f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate, preloadAudioData = true,
            };
            var has = importer.defaultSampleSettings;
            if (has.loadType != want.loadType || has.compressionFormat != want.compressionFormat || !Mathf.Approximately(has.quality, want.quality))
            {
                importer.defaultSampleSettings = want;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        const float Loud = 0.4f; // of all sounds in this world

        /// <summary>Full up to near, silent from far on. far 0: the same everywhere.</summary>
        static AudioSource Sound(GameObject o, string clip, float volume, float near, float far, bool loop, bool awake, bool stream = false)
        {
            var s = o.AddComponent<AudioSource>();
            s.clip = Clip(clip, stream);
            s.volume = volume * Loud;
            s.loop = loop;
            s.playOnAwake = awake;
            s.dopplerLevel = 0;
            s.spatialBlend = far > 0 ? 1 : 0;
            if (far <= 0) return s;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = near;
            s.maxDistance = far;
            return s;
        }

        static GameObject Place(string name, Vector3 at, Transform on = null)
        {
            var o = new GameObject(name);
            o.transform.SetParent(on, false);
            o.transform.localPosition = at;
            return o;
        }

        static void Sounds()
        {
            var sand = ColliderBake.ReadSand();
            var all = new GameObject("Sounds").transform;

            // Surf from where the water meets the sand, all round the island.
            var middle = new Vector2(-1, 6);
            var surf = SurfGraph();
            int n = 0;
            foreach (float way in new[] { 215f, 145f, 60f, 300f })
            {
                var d = new Vector2(Mathf.Sin(way * Mathf.Deg2Rad), Mathf.Cos(way * Mathf.Deg2Rad));
                float r = 2;
                while (r < 30 && ColliderBake.Height(sand, middle.x + d.x * r, middle.y + d.y * r) > 0) r += 0.25f;
                var o = Place("Surf " + n, new Vector3(middle.x + d.x * r, 0.3f, middle.y + d.y * r), all);
                var s = Sound(o, n % 2 == 0 ? "Surf A" : "Surf B", 0.5f, 5, 38, true, true, true);
                s.pitch = n < 2 ? 1 : 0.93f; // the same clip, yet never in step
                s.spread = 90;
                Run(o, surf);
                n++;
            }
            // Now and then one gull calls, each from its own place.
            var calls = CallGraph();
            n = 0;
            foreach (var (name, at) in new[] { ("Gull 1", new Vector3(14, 14, -20)), ("Gull 2", new Vector3(-18, 16, -8)), ("Gull 3", new Vector3(4, 18, 24)) })
            {
                var o = Place(name, at, all);
                Sound(o, name, 0.5f, 12, 80, false, false);
                Run(o, calls);
                o.GetComponent<Variables>().declarations.Set("next call", 12f + 25 * n++);
            }
            foreach (string palm in new[] { "Palm", "Leaning palm" })
                Sound(Place("Leaves of " + palm, GameObject.Find(palm).transform.position + Vector3.up * 5, all), "Palm", 0.4f, 2, 14, true, true, true).pitch = palm == "Palm" ? 1 : 0.9f;

            // Tools in the sand, and what falls out of them.
            void Follows(GameObject o, ScriptGraphAsset graph)
            {
                Run(o, graph);
                var kept = (o.GetComponent<Variables>() ?? o.AddComponent<Variables>()).declarations;
                kept.Set("was", o.transform.position);
            }
            Transform Tip(string tool) => GameObject.Find(tool).transform.Find("Tip");
            var scrape = MovesGraph("Scrape", false, 0.85f);
            foreach (var (tool, pitch) in new[] { ("Shovel", 0.85f), ("Stick", 1.25f), ("Wall trowel", 1f), ("Rake", 1.1f) })
            {
                var o = Place("Scrape", Vector3.zero, Tip(tool));
                Sound(o, "Scrape", 0, 1, 12, true, true).pitch = pitch;
                Follows(o, scrape);
            }
            var pour = PourGraph();
            foreach (var (tool, clip) in new[] { ("Sand pail", "Sand falls"), ("Water pail", "Water pours") })
            {
                var o = Place("Pour", Vector3.zero, Tip(tool));
                Sound(o, clip, 0, 1, 14, true, true);
                Run(o, pour);
            }
            {
                var o = Place("Slides off", Vector3.zero, Tip("Shovel"));
                Sound(o, "Sand falls", 0, 1, 12, true, true).pitch = 0.9f;
                Run(o, ShovelGraph());
                var kept = (o.GetComponent<Variables>() ?? o.AddComponent<Variables>()).declarations;
                kept.Set("load", 0f);
                kept.Set("side", 0f);
            }

            // This player: hands in the water, feet in sand or water.
            var stir = MovesGraph("Stir", true, 0.6f);
            foreach (string hand in new[] { "Left hand", "Right hand" })
            {
                var o = Place("Stir", Vector3.zero, GameObject.Find(hand).transform);
                Sound(o, "Water stirs", 0, 0.7f, 10, true, true);
                Follows(o, stir);
            }
            var feet = Place("Steps of this player", Vector3.zero, all);
            Sound(feet, "Step sand", 0.35f, 0, 0, false, false);
            Run(feet, StepsGraph());
            var walk = feet.GetComponent<Variables>().declarations;
            walk.Set("was", Vector3.zero);
            walk.Set("walked", 0f);

            // Buttons click; a tentacle sounds whenever its rig is switched on.
            var click = ClickGraph();
            foreach (var b in GameObject.Find("Sea board").GetComponentsInChildren<BoxCollider>().Where(b => b.gameObject.layer == 5))
            {
                Sound(b.gameObject, "Click", 0.6f, 0.7f, 10, false, false);
                Run(b.gameObject, click);
            }
            foreach (string arm in Enumerable.Range(1, OtherArms).Select(i => "Tentacle for others " + i).Prepend("Tentacle"))
                Sound(GameObject.Find(arm).transform.GetChild(0).gameObject, "Arm", 1, 8, 50, false, true);
            Sound(GameObject.Find("Jetty").transform.Find("Springs").gameObject, "Step water", 1, 3, 25, false, false);
        }

        // ---------------------------------------------------------------- graphs

        /// <summary>A static function; what comes from other nodes is wired, what is a plain value is written in.</summary>
        /// <summary>The types of what is handed over. What comes from a variable has none of its own: it takes that of the method's parameter.</summary>
        static Type[] Fitting(Type type, string name, object[] with)
        {
            var types = with.Select(w => w is ValueOutput o ? o.type : w.GetType()).ToArray();
            if (!types.Contains(typeof(object))) return types;
            return type.GetMethods().Where(m => m.Name == name).Select(m => m.GetParameters().Select(p => p.ParameterType).ToArray())
                .First(p => p.Length == types.Length && p.Zip(types, (a, b) => b == typeof(object) || a == b).All(fits => fits));
        }

        static ValueOutput Do(FlowGraph g, Type type, string name, float x, float y, params object[] with)
        {
            var call = Add(g, new InvokeMember(new Member(type, name, Fitting(type, name, with))), x, y);
            for (int i = 0; i < with.Length; i++)
                if (with[i] is ValueOutput o) o.ConnectToValid(call.inputParameters[i]);
                else Give(call, i, with[i]);
            return call.result;
        }

        static ValueOutput Of(FlowGraph g, Type type, string name, float x, float y, ValueOutput from = null)
        {
            var get = Add(g, new GetMember(new Member(type, name)), x, y);
            from?.ConnectToValid(get.target);
            return get.value;
        }

        static ValueOutput Number(FlowGraph g, string name, float x, float y) => Do(g, typeof(Mathf), "Max", x + 160, y, KeptAs(g, name, x, y), -1e6f);

        // Variables carry no type of their own: this gives them one.
        static ValueOutput KeptAs(FlowGraph g, string name, float x, float y)
        {
            var plus = Add(g, new ScalarSum(), x + 80, y);
            Kept(g, name, x, y).ConnectToValid(plus.multiInputs[0]);
            plus.multiInputs[1].SetDefaultValue(0f);
            return plus.sum;
        }

        static ValueOutput Times(FlowGraph g, ValueOutput a, ValueOutput b, float by, float x, float y)
        {
            var product = Add(g, new ScalarMultiply(), x, y);
            a.ConnectToValid(product.a);
            if (b != null) b.ConnectToValid(product.b); else product.b.SetDefaultValue(by);
            return b == null || by == 1 ? product.product : Times(g, product.product, null, by, x + 60, y);
        }

        static If Ask(FlowGraph g, ValueOutput a, bool above, object than, float x, float y)
        {
            var ask = Add(g, new If(), x, y);
            if (above)
            {
                var more = Add(g, new Greater { numeric = true }, x - 120, y + 160);
                a.ConnectToValid(more.a);
                if (than is ValueOutput o) o.ConnectToValid(more.b); else more.b.SetDefaultValue((float)than);
                more.comparison.ConnectToValid(ask.condition);
            }
            else
            {
                var less = Add(g, new Less { numeric = true }, x - 120, y + 160);
                a.ConnectToValid(less.a);
                if (than is ValueOutput o) o.ConnectToValid(less.b); else less.b.SetDefaultValue((float)than);
                less.comparison.ConnectToValid(ask.condition);
            }
            return ask;
        }

        static If AskWhether(FlowGraph g, ValueOutput yes, float x, float y)
        {
            var ask = Add(g, new If(), x, y);
            yes.ConnectToValid(ask.condition);
            return ask;
        }

        /// <summary>Solid ground between above a place and deep below it (both in metres)?</summary>
        static ValueOutput Ground(FlowGraph g, ValueOutput place, float above, float below, float x, float y)
        {
            var up = Triple(g, x + 200, y);
            for (int i = 0; i < 3; i++)
            {
                var axis = Of(g, typeof(Vector3), i == 0 ? "x" : i == 1 ? "y" : "z", x, y + 100 * i, place);
                (i == 1 ? Sum(g, axis, 1, above, x + 60, y + 100) : axis).ConnectToValid(up.inputParameters[i]);
            }
            return Do(g, typeof(Physics), "Raycast", x + 400, y, up.result, Vector3.down, above + below, 1);
        }

        const float Tick = 0.067f; // ears do not need every frame, and graphs are slow

        /// <summary>Over and over, about every so many seconds; never quite the same, so that the graphs do not all run in one frame.</summary>
        static ControlOutput Every(FlowGraph g, float seconds, float x, float y)
        {
            var loop = Add(g, new While(), x + 180, y);
            Add(g, new Literal(typeof(bool), true), x, y + 120).output.ConnectToValid(loop.condition);
            Add(g, new Start { coroutine = true }, x, y).trigger.ConnectToValid(loop.enter);
            var wait = Add(g, new WaitForSecondsUnit(), x + 360, y);
            Do(g, typeof(UnityEngine.Random), "Range", x + 180, y + 220, 0.92f * seconds, 1.08f * seconds).ConnectToValid(wait.seconds);
            loop.body.ConnectToValid(wait.enter);
            return wait.exit;
        }

        /// <summary>Lets this object's sound glide to a loudness, in so many units a second.</summary>
        static SetMember Glide(FlowGraph g, object to, float speed, float x, float y, float tick = Tick)
        {
            var set = Add(g, new SetMember(new Member(typeof(AudioSource), "volume")), x, y);
            Do(g, typeof(Mathf), "MoveTowards", x - 160, y + 160, Of(g, typeof(AudioSource), "volume", x - 420, y + 160), to is ValueOutput o ? Times(g, o, null, Loud, x - 300, y + 300) : (object)((float)to * Loud), speed * Loud * tick).ConnectToValid(set.input);
            return set;
        }

        /// <summary>The calm level of the sea, with a little on top for the waves.</summary>
        static ValueOutput Sea(FlowGraph g, float x, float y) => Sum(g, Do(g, typeof(Shader), "GetGlobalFloat", x, y, "_QWSetTide"), 0.1f, 0.12f, x + 160, y);

        /// <summary>Higher waves are louder.</summary>
        static ScriptGraphAsset SurfGraph()
        {
            var g = new FlowGraph { title = "Surf", summary = "The higher the waves are set, the louder." };
            var loud = Do(g, typeof(Mathf), "Clamp01", -100, 200, Sum(g, Do(g, typeof(Shader), "GetGlobalFloat", -600, 200, "_QWSetWaves"), 0.09f, 0.5f, -400, 200));
            Every(g, 0.5f, -1200, 0).ConnectToValid(Glide(g, loud, 0.5f, 400, 0, 0.5f).assign);
            return SaveGraph("Sound surf", g);
        }

        /// <summary>The faster it moves while in the sand, or in the water, the louder. At rest only one comparison runs.</summary>
        static ScriptGraphAsset MovesGraph(string name, bool water, float most)
        {
            var g = new FlowGraph { title = name, summary = water ? "A hand moving through water." : "A tool moving through sand." };
            ValueOutput here() => Of(g, typeof(Transform), "position", -900, 300);
            var at = here();
            var was = Add(g, new GetVariable { kind = VariableKind.Object }, -900, 420);
            was.name.SetDefaultValue("was");
            var moved = Add(g, new InvokeMember(new Member(typeof(Vector3), "Distance", new[] { typeof(Vector3), typeof(Vector3) })), -700, 300);
            at.ConnectToValid(moved.inputParameters[0]);
            was.value.ConnectToValid(moved.inputParameters[1]);
            var volume = Of(g, typeof(AudioSource), "volume", -700, 480);
            var busy = Ask(g, Do(g, typeof(Mathf), "Max", -520, 300, moved.result, volume), true, 0.005f, -300, 0);
            Every(g, Tick, -1500, 0).ConnectToValid(busy.enter);

            // 0.15 m/s cannot be heard, 1.8 m/s is as loud as it gets.
            var speed = Times(g, moved.result, null, 1 / Tick, -300, 420);
            var keepSpeed = Keep(g, "speed", Do(g, typeof(Mathf), "InverseLerp", -120, 420, 0.15f, 1.8f, speed), 0, 0);
            busy.ifTrue.ConnectToValid(keepSpeed.assign);
            var keepPlace = Keep(g, "was", at, 220, 0);
            keepSpeed.assigned.ConnectToValid(keepPlace.assign);

            If within = water
                ? Ask(g, Of(g, typeof(Vector3), "y", 300, 300, at), false, Sea(g, 100, 500), 480, 0)
                : AskWhether(g, Ground(g, at, 1, 0.05f, 60, 600), 480, 0);
            keepPlace.assigned.ConnectToValid(within.enter);
            within.ifTrue.ConnectToValid(Glide(g, Times(g, Number(g, "speed", 500, 300), null, most, 700, 300), 6, 1200, -100).assign);
            within.ifFalse.ConnectToValid(Glide(g, 0f, 3, 1200, 500).assign);
            return SaveGraph("Sound " + name.ToLower(), g);
        }

        /// <summary>A pail pours while it is tipped over with room below, as in WaterWorld.shader.</summary>
        static ScriptGraphAsset PourGraph()
        {
            var g = new FlowGraph { title = "Pour", summary = "A pail that is tipped over in the air." };
            var tipped = Ask(g, Of(g, typeof(Vector3), "y", -700, 200, Of(g, typeof(Transform), "up", -900, 200)), false, 0.2f, -400, 0);
            Every(g, Tick, -1500, 0).ConnectToValid(tipped.enter);
            var low = AskWhether(g, Ground(g, Of(g, typeof(Transform), "position", -600, 500), 0, 0.2f, -400, 500), 100, 0);
            tipped.ifTrue.ConnectToValid(low.enter);
            low.ifFalse.ConnectToValid(Glide(g, 0.7f, 4, 800, -100).assign);
            var still = Glide(g, 0f, 3, 800, 500);
            tipped.ifFalse.ConnectToValid(still.assign);
            low.ifTrue.ConnectToValid(still.assign);
            return SaveGraph("Sound pour", g);
        }

        /// <summary>
        /// The shovel takes sand when it is in the ground, carries it once lifted level and loses it when turned over or pointed down, the same
        /// rules as in Touch.hlsl. What really lies on it only the graphics card knows; this keeps its own count for the ear.
        /// </summary>
        static ScriptGraphAsset ShovelGraph()
        {
            var g = new FlowGraph { title = "Sand slides off", summary = "The shovel, turned over with sand on it." };
            var inGround = AskWhether(g, Ground(g, Of(g, typeof(Transform), "position", -1300, 300), 1, 0.05f, -1100, 300), -700, 0);
            Every(g, Tick, -1900, 0).ConnectToValid(inGround.enter);
            var fill = Keep(g, "load", Add(g, new Literal(typeof(float), 1f), -500, -300).output, -300, -300);
            var none = Keep(g, "side", Add(g, new Literal(typeof(float), 0f), -100, -300).output, 100, -300);
            var quiet = Glide(g, 0f, 3, 2300, 500);
            inGround.ifTrue.ConnectToValid(fill.assign);
            fill.assigned.ConnectToValid(none.assign);
            none.assigned.ConnectToValid(quiet.assign);

            var laden = Ask(g, Number(g, "load", -700, 400), true, 0.01f, -300, 0);
            inGround.ifFalse.ConnectToValid(laden.enter);
            laden.ifFalse.ConnectToValid(quiet.assign);
            ValueOutput Face() => Of(g, typeof(Vector3), "y", -200, 700, Of(g, typeof(Transform), "forward", -400, 700));
            var lifted = Ask(g, Do(g, typeof(Mathf), "Abs", 0, 400, Number(g, "side", -200, 400)), true, 0.5f, 100, 0);
            laden.ifTrue.ConnectToValid(lifted.enter);
            var level = Ask(g, Do(g, typeof(Mathf), "Abs", 100, 700, Face()), true, 0.7f, 400, 300);
            lifted.ifFalse.ConnectToValid(level.enter);
            var side = Keep(g, "side", Do(g, typeof(Mathf), "Sign", 500, 800, Face()), 700, 300);
            level.ifTrue.ConnectToValid(side.assign);

            var over = Ask(g, Times(g, Number(g, "side", 300, 1000), Face(), 1, 600, 1000), false, -0.2f, 500, 0);
            lifted.ifTrue.ConnectToValid(over.enter);
            var down = Ask(g, Of(g, typeof(Vector3), "y", 600, 1200, Of(g, typeof(Transform), "up", 400, 1200)), true, 0.85f, 900, 200);
            over.ifFalse.ConnectToValid(down.enter);
            down.ifFalse.ConnectToValid(quiet.assign);
            var less = Keep(g, "load", Do(g, typeof(Mathf), "MoveTowards", 1200, 300, Number(g, "load", 1000, 300), 0f, Tick), 1400, 0);
            over.ifTrue.ConnectToValid(less.assign);
            down.ifTrue.ConnectToValid(less.assign);
            var says = SetGlobal(g, "SetGlobalFloat", typeof(float), 1800, 0); // a mould below it fills
            Give(says, 0, "_QWShovelSlid");
            Of(g, typeof(Time), "time", 1600, 200).ConnectToValid(says.inputParameters[1]);
            less.assigned.ConnectToValid(says.enter);
            says.exit.ConnectToValid(Glide(g, 0.6f, 5, 2300, 0).assign);
            return SaveGraph("Sound shovel", g);
        }

        /// <summary>A step every 80 cm walked: sand on land, water where the feet are below the sea. Standing or leaning about does not count.</summary>
        /// <summary>Plays this object's sound at odd times, one to three minutes apart.</summary>
        static ScriptGraphAsset CallGraph()
        {
            var g = new FlowGraph { title = "Gull calls", summary = "Calls now and then." };
            Often(g, "next call", 1, -1200, 0, (60f, 170f), true).ConnectToValid(Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), 0, 0).enter);
            return SaveGraph("Sound of a gull", g);
        }

        static ScriptGraphAsset StepsGraph()
        {
            var g = new FlowGraph { title = "Steps", summary = "This player's own steps." };
            var at = Add(g, new GetLocalUserState(), -1300, 300).userPosition;
            var flat = Triple(g, -1200, 150); // a nodding head is not a step
            Of(g, typeof(Vector3), "x", -1300, 100, at).ConnectToValid(flat.inputParameters[0]);
            Give(flat, 1, 0f);
            Of(g, typeof(Vector3), "z", -1300, 200, at).ConnectToValid(flat.inputParameters[2]);
            var was = Add(g, new GetVariable { kind = VariableKind.Object }, -1300, 420);
            was.name.SetDefaultValue("was");
            var moved = Add(g, new InvokeMember(new Member(typeof(Vector3), "Distance", new[] { typeof(Vector3), typeof(Vector3) })), -1100, 300);
            flat.result.ConnectToValid(moved.inputParameters[0]);
            was.value.ConnectToValid(moved.inputParameters[1]);
            // Minus half a metre a second; a teleport counts as 40 cm.
            var add = Add(g, new ScalarSum(), -700, 300);
            Do(g, typeof(Mathf), "Min", -900, 300, moved.result, 0.4f).ConnectToValid(add.multiInputs[0]);
            add.multiInputs[1].SetDefaultValue(-0.5f * Tick);
            var sum = Add(g, new ScalarSum(), -500, 300);
            Do(g, typeof(Mathf), "Max", -600, 300, add.sum, 0f).ConnectToValid(sum.multiInputs[0]);
            Number(g, "walked", -700, 600).ConnectToValid(sum.multiInputs[1]);
            var walked = Keep(g, "walked", sum.sum, -300, 0);
            Every(g, Tick, -1900, 0).ConnectToValid(walked.assign);
            var place = Keep(g, "was", flat.result, -100, 0);
            walked.assigned.ConnectToValid(place.assign);
            var due = Ask(g, Number(g, "walked", -100, 300), true, 0.55f, 200, 0);
            place.assigned.ConnectToValid(due.enter);
            var again = Keep(g, "walked", Add(g, new Literal(typeof(float), 0f), 300, 200).output, 440, 0);
            due.ifTrue.ConnectToValid(again.assign);
            var pitch = Add(g, new SetMember(new Member(typeof(AudioSource), "pitch")), 680, 0);
            Do(g, typeof(UnityEngine.Random), "Range", 500, 200, 0.85f, 1.15f).ConnectToValid(pitch.input);
            again.assigned.ConnectToValid(pitch.assign);

            // The place is that of the head.
            var wades = Ask(g, Sum(g, Of(g, typeof(Vector3), "y", 600, 400, at), 1, -1.55f, 700, 400), false, Sea(g, 600, 600), 920, 0);
            pitch.assigned.ConnectToValid(wades.enter);
            InvokeMember Step(string clip, float loud, float x, float y)
            {
                var play = Add(g, new InvokeMember(new Member(typeof(AudioSource), "PlayOneShot", new[] { typeof(AudioClip), typeof(float) })), x, y);
                Add(g, new Literal(typeof(AudioClip), Clip(clip)), x - 200, y + 120).output.ConnectToValid(play.inputParameters[0]);
                Give(play, 1, loud);
                return play;
            }
            wades.ifTrue.ConnectToValid(Step("Step water", 1f, 1500, -200).enter);
            var stands = AskWhether(g, Ground(g, at, 0, 2.1f, 900, 800), 1300, 200); // not in the air
            wades.ifFalse.ConnectToValid(stands.enter);
            stands.ifTrue.ConnectToValid(Step("Step sand", 0.7f, 1700, 200).enter);
            return SaveGraph("Sound steps", g);
        }

        static ScriptGraphAsset ClickGraph()
        {
            var g = new FlowGraph { title = "Button: clicks", summary = "In a graph of its own, so that the button never depends on it." };
            Add(g, new OnClick(), -300, 0).trigger.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), 0, 0).enter);
            return SaveGraph("Button click", g);
        }
    }
}
