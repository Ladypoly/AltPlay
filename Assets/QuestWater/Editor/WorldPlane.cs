using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// The coconuts of the shy fit into the slingshots. And every few minutes a small plane with a banner comes by, that a coconut can shoot down.
    /// When it comes and where it is follows from the clock that all share; only the moment of the hit is sent. The machine that shot looks for the hit.
    /// The way of the plane is told again in Shaders/World/PlaneSmokeWorld.shader.
    /// </summary>
    public static partial class WorldSetup
    {
        const string PlaneName = "Plane with a banner", PlaneWord = "beachplane"; // under water it is not drawn, see Reef()
        const float PlaneEvery = 450, PlaneTurns = 20, PlaneRounds = 3, PlanePace = 15, PlaneWide = 36, PlaneHigh = 22;
        static readonly Vector2 PlaneRound = new(-30, -52); // it goes round this; before and after that straight along the beach
        const float PlaneSpin = PlanePace / PlaneWide, PlaneLeaves = PlaneTurns + PlaneRounds * 2 * Mathf.PI / PlaneSpin, PlaneStays = PlaneLeaves + PlaneTurns;
        const float PlaneFalls = 3.4f, PlaneDrop = 1.9f; // seconds from the hit to the sea, and half of how it speeds up
        const float PlaneAfter = 32; // seconds it is still seen after a hit
        // Metres a second for each metre the pouch is pulled, and how fast it is when it is helped.
        const float NutOut = 3.7f, NutUp = 2.0f, NutPace = 36, NutHelp = 14, NutHits = 3.6f, NutLies = 0.42f;
        const float NutStays = 2; // metres more a pouch may be ahead of the nut in it, when it is pulled with a jerk

        static void Planes()
        {
            var wood = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            var host = new GameObject(PlaneName);
            var rig = Place("Flight", Vector3.zero, host.transform).transform;
            var plane = Place("Plane", Vector3.up * PlaneHigh, rig).transform;
            var roll = Place("Rolls", Vector3.zero, plane).transform;
            Draw(roll, "Look", Toy("Plane"), wood);
            var prop = Draw(roll, "Propeller", Toy("Planepropeller"), wood);
            prop.localPosition = new Vector3(0, 0, 2.86f);
            var hook = Place("Hook", new Vector3(0, 0.1f, -6.9f), plane).transform;
            // Thin cloth: the sun shines through it, so both sides are lit as if they looked up.
            var cloth = Toy("Planebanner");
            cloth.normals = cloth.normals.Select(n => (0.3f * n + Vector3.up).normalized).ToArray();
            var banner = Draw(rig, "Banner", cloth, wood);
            var puffs = MaterialAt("Plane smoke", "QuestWater/World/PlaneSmoke");
            puffs.mainTexture = Effects();
            EditorUtility.SetDirty(puffs);
            var smoke = Draw(rig, "Smoke", Put(PlaneSmoke(), $"{Folder}/Meshes/Plane smoke.asset"), puffs);
            smoke.gameObject.SetActive(false);
            Sound(plane.gameObject, "Plane", 0.55f, 9, 170, true, true);
            var falls = Place("Falls", Vector3.zero, plane);
            Sound(falls, "Plane falls", 0.9f, 14, 200, false, false);
            var splash = Place("Splash", Vector3.zero, plane);
            Sound(splash, "Sea closes", 0.8f, 12, 160, false, false);

            var kept = Vars(host);
            foreach (string name in new[] { "t", "hit", "flies", "open", "s", "fell", "u", "turned", "a", "on", "ca", "sa", "bank", "high", "vx", "vz", "splashed", "code", "next flight" }) kept.Set(name, 0f);
            foreach (var (name, thing) in new (string, object)[] { ("rig", rig.gameObject), ("plane", plane), ("roll", roll), ("propeller", prop), ("hook", hook), ("banner", banner),
                ("smoke", smoke.gameObject), ("engine", plane.GetComponent<AudioSource>()), ("falls", falls.GetComponent<AudioSource>()), ("splash", splash.GetComponent<AudioSource>()) }) kept.Set(name, thing);
            Run(host, PlaneGraph());
            rig.gameObject.SetActive(false);

            var pouches = Enumerable.Range(0, OtherIslands.Length + 1).Select(i => GameObject.Find("Sling " + i)).ToArray();
            // A nut that lies in it must not push it about.
            foreach (var pouch in pouches) foreach (var part in pouch.GetComponentsInChildren<Collider>()) part.excludeLayers |= 1 << 20;
            var shoots = NutGraph(pouches.Length);
            for (int i = 1; i <= 4; i++)
            {
                var nut = GameObject.Find("Coconut " + i);
                var its = Vars(nut);
                foreach (string name in new[] { "loaded", "in", "loaded at", "shot", "shot until", "back at", "helped", "next pouch" }) its.Set(name, 0f);
                for (int k = 0; k < pouches.Length; k++) its.Set("pouch " + k, pouches[k]);
                its.Set("sling", pouches[0]);
                its.Set("rack turn", nut.transform.rotation);
                its.Set("planes", host);
                its.Set("plane", plane);
                Run(nut, shoots);
            }
        }

        /// <summary>Kinds, see the shader: 0 smoke, 1 the fireball and the flame, 2 halves of the nut, 3 the splash, 4 mist about it, 5 steam.</summary>
        static Mesh PlaneSmoke()
        {
            var made = Quads(new[] { 22, 3, 2, 4, 3, 4 }.SelectMany((n, kind) => Enumerable.Repeat((float)kind, n)), 1);
            made.bounds = new Bounds(new Vector3(PlaneRound.x, 10, PlaneRound.y), new Vector3(420, 60, 120));
            return made;
        }

        /// <summary>The small sheet of pictures for effects, see Art/make_fx.py.</summary>
        static Texture2D Effects()
        {
            const string path = Root + "/Textures/Fx.png";
            var i = (TextureImporter)AssetImporter.GetAtPath(path);
            if (i.wrapMode != TextureWrapMode.Clamp || i.maxTextureSize != 512)
            {
                i.wrapMode = TextureWrapMode.Clamp;
                i.maxTextureSize = 512;
                i.alphaIsTransparency = false; // the colour is spread already
                i.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_5x5 });
                i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- graphs

        static ScriptGraphAsset PlaneGraph()
        {
            var g = new FlowGraph { title = "Plane with a banner", summary = "Comes by every few minutes by the clock that all share, and falls into the sea when a coconut hits it." };
            Type place = typeof(Transform), maths = typeof(Mathf), sound = typeof(AudioSource);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, maths, name, x, y, with);
            ValueOutput Now(float x, float y) => M("Repeat", x, y, Less(g, Global(g, "_QWClock", x - 400, y), Global(g, "_QWPlaneAt", x - 400, y + 100), x - 200, y), PlaneEvery);
            ValueOutput Three(Steps s, float y, ValueOutput a, ValueOutput b, ValueOutput c)
            {
                var v = Triple(g, s.x, y);
                int i = 0;
                foreach (var part in new[] { a, b, c }) { if (part == null) Give(v, i++, 0f); else part.ConnectToValid(v.inputParameters[i++]); }
                s.Next(v.enter, v.exit);
                return v.result;
            }
            void Then(Steps s, InvokeMember call) => s.Next(call.enter, call.exit);

            // ---- is it about? Twice a second
            {
                const float y = -4000;
                var s = new Steps(g, Often(g, "next flight", 0.5f, -1800, y), -900);
                var (yes, no) = Fork(s, Less(g, M("Max", 0, y + 400, Sum(g, K("hit", -500, y + 400), 1, PlaneAfter, -250, y + 400), PlaneStays), Now(0, y + 700), 150, y + 400), true, 0, y);
                var (comes, _) = Fork(yes, K("flies", yes.x, y + 300), false, 0.5f, y);
                foreach (var (name, value) in new[] { ("hit", 0f), ("splashed", 0f), ("open", 1f), ("flies", 1f) }) Holds(comes, name, value, y);
                Says(comes, "_QWPlaneHit", Plain(g, 0, comes.x - 200, y + 300), y);
                Turned(comes, "smoke", false, y);
                Turned(comes, "rig", true, y);
                const float low = y + 1300;
                var (goes, _) = Fork(no, K("flies", no.x, low + 300), true, 0.5f, low);
                foreach (string name in new[] { "flies", "open", "hit" }) Holds(goes, name, 0, low);
                Turned(goes, "rig", false, low);
            }

            // ---- where it is, in every frame
            {
                const float y = 0;
                var about = Ask(g, K("flies", -700, 300), true, 0.5f, -400, y);
                Add(g, new Update(), -900, y).trigger.ConnectToValid(about.enter);
                var s = new Steps(g, about.ifTrue, 0);
                void Hold(Steps on, string name, ValueOutput value) { on.x += 300; Holds(on, name, value, y); }
                Hold(s, "t", Now(s.x, 400));
                var (down, up) = Fork(s, K("hit", s.x, 300), true, 0.01f, y);
                Hold(down, "s", M("Max", down.x, 400, Less(g, K("t", down.x - 400, 400), K("hit", down.x - 400, 500), down.x - 200, 400), 0f));
                Hold(down, "fell", M("Min", down.x, 400, K("s", down.x - 200, 400), PlaneFalls));
                Hold(down, "u", M("Min", down.x, 400, K("t", down.x - 400, 400), Sum(g, K("hit", down.x - 400, 550), 1, PlaneFalls, down.x - 200, 550)));
                foreach (string name in new[] { "s", "fell" }) Holds(up, name, 0, y - 600);
                Holds(up, "u", K("t", up.x - 200, y - 400), y - 600);
                s = Joined(g, y, down, up);
                Hold(s, "turned", M("Clamp", s.x, 400, K("u", s.x - 200, 400), PlaneTurns, PlaneLeaves));
                Hold(s, "a", Sum(g, K("turned", s.x - 200, 400), PlaneSpin, Mathf.PI / 2 - PlaneSpin * PlaneTurns, s.x, 400));
                Hold(s, "on", Times(g, Less(g, K("u", s.x - 400, 400), K("turned", s.x - 400, 500), s.x - 200, 400), null, PlanePace, s.x, 400));
                Hold(s, "ca", M("Cos", s.x, 400, K("a", s.x - 200, 400)));
                Hold(s, "sa", M("Sin", s.x, 400, K("a", s.x - 200, 400)));
                Hold(s, "vx", Times(g, K("sa", s.x - 200, 400), null, -PlanePace, s.x, 400));
                Hold(s, "vz", Times(g, K("ca", s.x - 200, 400), null, PlanePace, s.x, 400));
                Hold(s, "bank", M("Clamp", s.x, 400, Sum(g, M("Abs", s.x - 400, 400, K("on", s.x - 600, 400)), -0.022f, 0.55f, s.x - 200, 400), 0f, 0.55f));
                Hold(s, "high", Less(g, Sum(g, M("Sin", s.x - 500, 400, Times(g, K("u", s.x - 900, 400), null, 0.8f, s.x - 700, 400)), 0.5f, PlaneHigh, s.x - 300, 400),
                    Plus(g, Times(g, K("fell", s.x - 700, 700), K("fell", s.x - 700, 800), PlaneDrop, s.x - 450, 700), Times(g, Less(g, K("s", s.x - 900, 1000), K("fell", s.x - 900, 1100), s.x - 700, 1000), null, 0.45f, s.x - 450, 1000), s.x - 200, 700), s.x, 400));
                s.x += 900;
                var at = Three(s, y,
                    Less(g, Sum(g, K("ca", s.x - 600, 300), PlaneWide, PlaneRound.x, s.x - 400, 300), Times(g, K("on", s.x - 600, 400), K("sa", s.x - 600, 500), 1, s.x - 400, 420), s.x - 150, 300),
                    K("high", s.x - 200, 600),
                    Plus(g, Sum(g, K("sa", s.x - 600, 800), PlaneWide, PlaneRound.y, s.x - 400, 800), Times(g, K("on", s.x - 600, 900), K("ca", s.x - 600, 1000), 1, s.x - 400, 920), s.x - 150, 800));
                s.x += 500;
                var ahead = Three(s, y, Times(g, K("sa", s.x - 400, 300), null, -1, s.x - 200, 300), Times(g, K("fell", s.x - 400, 450), null, -0.28f, s.x - 200, 450), K("ca", s.x - 200, 600));
                s.x += 500;
                var over = Three(s, y, Times(g, K("ca", s.x - 500, 300), K("bank", s.x - 500, 400), -1, s.x - 300, 300), Plain(g, 1, s.x - 200, 500), Times(g, K("sa", s.x - 500, 600), K("bank", s.x - 500, 700), -1, s.x - 300, 600));
                s.x += 300;
                Then(s, Call(g, place, "SetPositionAndRotation", s.x, y, Kept(g, "plane", s.x - 200, 300), at, Do(g, typeof(Quaternion), "LookRotation", s.x - 200, 500, ahead, over)));
                foreach (var (what, value) in new[] { ("roll", Times(g, K("fell", s.x - 400, 400), null, 360 / PlaneFalls, s.x - 200, 400)), ("propeller", M("Repeat", s.x, 700, Times(g, K("u", s.x - 400, 700), null, 2100, s.x - 200, 700), 360f)) })
                {
                    s.x += 300;
                    var turn = Three(s, y, null, null, value);
                    Puts(s, place, "localEulerAngles", turn, y, Kept(g, what, s.x - 200, 300));
                }

                // The banner hangs on behind, until it is hit. Then it comes down by itself.
                var (loose, tied) = Fork(s, K("hit", s.x, 300), true, 0.01f, y);
                Then(tied, Call(g, place, "SetPositionAndRotation", tied.x, y + 1500, Kept(g, "banner", tied.x - 200, 1700), Of(g, place, "position", tied.x - 200, 1800, Kept(g, "hook", tied.x - 400, 1800)), Of(g, place, "rotation", tied.x - 200, 1900, Kept(g, "hook", tied.x - 400, 1900))));
                ValueOutput Frame(float x, float at_) => Of(g, typeof(Time), "deltaTime", x, at_);
                void Drifts(Steps on, string what, float share, ValueOutput sinks)
                {
                    on.x += 700;
                    ValueOutput Goes(string axis, float h) => Times(g, Times(g, K(axis, on.x - 600, h), M("Clamp", on.x - 450, h + 80, Sum(g, K("s", on.x - 750, h + 80), -0.2f, 1, on.x - 600, h + 80), 0.1f, 1f), share, on.x - 300, h), Frame(on.x - 300, h + 80), 1, on.x - 150, h);
                    var by = Three(on, y, Goes("vx", 300), Times(g, sinks, Frame(on.x - 300, 600), -1, on.x - 150, 520), Goes("vz", 750));
                    Then(on, Call(g, place, "Translate", on.x, y, Kept(g, what, on.x - 200, 300), by, Space.World));
                }
                Drifts(loose, "banner", 0.55f, Plain(g, 2.3f, loose.x, 1000));
                loose.x += 300;
                var sways = Three(loose, y, null, null, Times(g, M("Cos", loose.x - 300, 400, Times(g, K("s", loose.x - 600, 400), null, 1.3f, loose.x - 450, 400)), Frame(loose.x - 300, 500), 34, loose.x - 150, 400));
                Then(loose, Call(g, place, "Rotate", loose.x, y, Kept(g, "banner", loose.x - 200, 300), sways, Space.Self));

                var (wet, _) = Fork(loose, K("s", loose.x, 300), true, PlaneFalls, y);
                var (now, _) = Fork(wet, K("splashed", wet.x, 300), false, 0.5f, y);
                Holds(now, "splashed", 1, y);
                Then(now, Call(g, sound, "Play", now.x, y, Kept(g, "splash", now.x - 200, 300)));
            }

            // ---- hit: here, or as another player's machine tells
            {
                const float y = 5000;
                var told = Add(g, new CustomEvent(), -900, y);
                told.name.SetDefaultValue("hit");
                var (s, _) = Fork(new Steps(g, told.trigger, -600), K("open", -500, y + 300), true, 0.5f, y);
                s.x += 300;
                Holds(s, "hit", M("Max", s.x, y + 300, K("t", s.x - 200, y + 300), 0.1f), y);
                var here = Tell(g, "falls", null, s.x, y);
                s.Next(here.enter, here.exit);
                s.x += 700;
                SendCode(g, s, PlaneWord, Times(g, K("hit", s.x - 700, y + 1200), null, 10, s.x - 500, y + 1200));

                const float low = y + 2500;
                var h = HearCode(g, PlaneWord, -900, low);
                var (news, _) = Fork(h, K("hit", h.x, low + 300), false, 0.01f, low);
                Holds(news, "hit", Times(g, K("code", news.x - 400, low + 300), null, 0.1f, news.x - 200, low + 300), low);
                news.last.ConnectToValid(Tell(g, "falls", null, news.x, low).enter);

                const float last = y + 4500;
                var falls = Add(g, new CustomEvent(), -900, last);
                falls.name.SetDefaultValue("falls");
                var f = new Steps(g, falls.trigger, -500);
                Holds(f, "open", 0, last);
                Says(f, "_QWPlaneHit", K("hit", f.x - 200, last + 300), last);
                Turned(f, "smoke", true, last);
                Then(f, Call(g, sound, "Stop", f.x, last, Kept(g, "engine", f.x - 200, last + 300)));
                Then(f, Call(g, sound, "Play", f.x, last, Kept(g, "falls", f.x - 200, last + 300)));
            }
            return SaveGraph("Plane with a banner", g);
        }

        /// <summary>
        /// On a coconut: laid into a pouch it stays there, and flies when the pouch is let go. Whoever pulls takes it over, so that their machine shoots it.
        /// Shot roughly at the plane, it is led there; else it just flies. After a while it is back on its table.
        /// </summary>
        static ScriptGraphAsset NutGraph(int slings)
        {
            var g = new FlowGraph { title = "Coconut in a sling", summary = "Lies in the pouch of a slingshot, flies when that is let go, and may hit the plane." };
            Type body = typeof(Rigidbody), place = typeof(Transform), maths = typeof(Mathf), v3 = typeof(Vector3);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, maths, name, x, y, with);
            ValueOutput Here(float x, float y) => Of(g, place, "position", x, y);
            ValueOutput There(string what, float x, float y) => Of(g, place, "position", x, y, Of(g, typeof(GameObject), "transform", x - 150, y, Kept(g, what, x - 300, y)));
            ValueOutput Plane(float x, float y) => Of(g, place, "position", x, y, Kept(g, "plane", x - 200, y));
            // What another thing knows.
            ValueOutput Its(string whose, string name, float x, float y)
            {
                var get = Add(g, new GetVariable { kind = VariableKind.Object }, x - 150, y);
                get.name.SetDefaultValue(name);
                Kept(g, whose, x - 350, y).ConnectToValid(get.@object);
                return Sum(g, get.value, 1, 0, x, y);
            }
            void Then(Steps s, InvokeMember call) => s.Next(call.enter, call.exit);

            // ---- ten times a second
            {
                var s = new Steps(g, Often(g, "next pouch", 0.1f, -1800, 0), -1000);
                var held = AskWhether(g, Add(g, new HolderId(), s.x - 200, 300).isHeld, s.x, 0);
                s.last.ConnectToValid(held.enter);
                var hand = new Steps(g, held.ifTrue, s.x + 400);
                foreach (string name in new[] { "loaded", "shot", "helped", "back at" }) Holds(hand, name, 0, -900);
                var f = new Steps(g, held.ifFalse, s.x + 400);
                var (shot, still) = Fork(f, K("back at", f.x, 300), true, 0.5f, 0);
                var (home, wait) = Fork(shot, Less(g, Clock(g, shot.x - 100, 300), K("back at", shot.x - 100, 400), shot.x + 100, 300), true, 0, 0);
                {
                    Holds(home, "back at", 0, -1700);
                    Holds(home, "shot", 0, -1700);
                    var mine = AskWhether(g, Of(g, body, "isKinematic", home.x - 200, -1400), home.x, -1700);
                    home.last.ConnectToValid(mine.enter);
                    home = new Steps(g, mine.ifFalse, home.x + 400);
                    foreach (string still_ in new[] { "linearVelocity", "angularVelocity" }) Puts(home, body, still_, Vector3.zero, -1700);
                    Puts(home, body, "position", Do(g, v3, "op_Addition", home.x - 100, -1400, Kept(g, "rack", home.x - 300, -1400), Vector3.zero), -1700);
                    Puts(home, body, "rotation", Do(g, typeof(Quaternion), "Slerp", home.x - 100, -1400, Kept(g, "rack turn", home.x - 300, -1400), Kept(g, "rack turn", home.x - 300, -1300), 1f), -1700);
                }
                f = Joined(g, 0, wait, still);
                // Not on its table, nor just on its way.
                var (away, _) = Fork(f, Less(g, M("Max", f.x, 300, K("thrown", f.x - 200, 300), K("loaded", f.x - 200, 400)), K("shot", f.x, 500), f.x + 150, 300), true, 0.5f, 0);
                Holds(away, "in", 0, 0);
                for (int k = 0; k < slings; k++)
                {
                    var (near, far) = Fork(away, Less(g, Do(g, v3, "Distance", away.x + 100, 300, Here(away.x - 100, 300), There("pouch " + k, away.x - 100, 400)), Sum(g, K("loaded", away.x - 100, 550), NutStays, NutLies, away.x + 50, 550), away.x + 250, 300), false, 0, 0);
                    Holds(near, "in", 1, 0);
                    Holds(near, "sling", Kept(g, "pouch " + k, near.x - 200, 300), 0);
                    away = Joined(g, 0, near, far);
                }
                var (new_, old) = Fork(away, Less(g, K("in", away.x, 300), K("loaded", away.x, 400), away.x + 150, 300), true, 0.5f, 0);
                Holds(new_, "loaded at", Clock(g, new_.x - 200, 300), 0);
                away = Joined(g, 0, new_, old);
                Holds(away, "loaded", K("in", away.x - 200, 300), 0);
                // The one who pulls shoots it.
                var (lies, _) = Fork(away, M("Min", away.x, 300, K("in", away.x - 200, 300), Its("sling", "had", away.x - 200, 450)), true, 0.5f, 0);
                var theirs = AskWhether(g, Of(g, body, "isKinematic", lies.x - 200, 300), lies.x, 0);
                lies.last.ConnectToValid(theirs.enter);
                theirs.ifTrue.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), lies.x + 300, 0).enter);
            }

            // ---- lying in the pouch, and flying
            {
                const float y = 3000;
                var busy = Ask(g, M("Max", -900, y + 300, K("loaded", -1100, y + 300), K("shot", -1100, y + 400)), true, 0.5f, -600, y);
                Add(g, new FixedUpdate(), -1100, y).trigger.ConnectToValid(busy.enter);
                var theirs = AskWhether(g, Of(g, body, "isKinematic", -500, y + 300), -300, y);
                busy.ifTrue.ConnectToValid(theirs.enter);
                var (lies, flies) = Fork(new Steps(g, theirs.ifFalse, -100), K("loaded", 0, y + 300), true, 0.5f, y);
                // Let go since it lies there, just now?
                ValueOutput Went(float x) => Its("sling", "shot at", x, y + 300);
                var (goes, stays) = Fork(lies, M("Min", lies.x + 200, y + 300, Less(g, Went(lies.x), K("loaded at", lies.x - 100, y + 450), lies.x + 50, y + 300), Sum(g, Less(g, Clock(g, lies.x - 300, y + 700), Its("sling", "shot at", lies.x - 300, y + 800), lies.x - 100, y + 700), -1, 0.5f, lies.x + 50, y + 700)), true, 0, y);

                stays.x += 500;
                var spot = Do(g, v3, "op_Addition", stays.x - 200, y + 1300, There("sling", stays.x - 500, y + 1300), Do(g, v3, "op_Multiply", stays.x - 350, y + 1450, Of(g, place, "forward", stays.x - 500, y + 1450, Of(g, typeof(GameObject), "transform", stays.x - 650, y + 1450, Kept(g, "sling", stays.x - 800, y + 1450))), 0.03f));
                Puts(stays, body, "linearVelocity", Do(g, v3, "op_Multiply", stays.x, y + 1300, Do(g, v3, "op_Subtraction", stays.x - 100, y + 1300, spot, Here(stays.x - 300, y + 1600)), 34f), y + 1000);
                Puts(stays, body, "angularVelocity", Vector3.zero, y + 1000);

                goes.x += 500;
                ValueOutput Pull(string name, float x, float at) => Its("sling", name, x, at);
                foreach (var (name, value) in new[] { ("loaded", 0f), ("shot", 1f), ("aimed", 1f), ("helped", 0f) }) Holds(goes, name, value, y);
                Holds(goes, "shot until", Sum(g, Clock(g, goes.x - 400, y + 300), 1, 7, goes.x - 200, y + 300), y);
                Holds(goes, "back at", Sum(g, Clock(g, goes.x - 400, y + 300), 1, 14, goes.x - 200, y + 300), y);
                goes.x += 600;
                var speed = Triple(g, goes.x, y);
                Times(g, Pull("pull x", goes.x - 300, y + 300), null, NutOut, goes.x - 150, y + 300).ConnectToValid(speed.inputParameters[0]);
                Times(g, Pull("pull", goes.x - 300, y + 450), null, NutUp, goes.x - 150, y + 450).ConnectToValid(speed.inputParameters[1]);
                Times(g, Pull("pull z", goes.x - 300, y + 600), null, NutOut, goes.x - 150, y + 600).ConnectToValid(speed.inputParameters[2]);
                Then(goes, speed);
                Puts(goes, body, "linearVelocity", speed.result, y);
                Puts(goes, body, "angularVelocity", new Vector3(9, 4, 0), y);
                // Meant for the plane? Seen from above, where it will be in a moment.
                var (there, _) = Fork(goes, M("Min", goes.x + 100, y + 300, Its("planes", "open", goes.x - 100, y + 300), Sum(g, Pull("pull", goes.x - 300, y + 450), 0.2f, 0, goes.x - 100, y + 450)), true, 0.5f, y);
                there.x += 900;
                ValueOutput Way(string axis, float at) => Less(g, Plus(g, Along(g, Plane(there.x - 700, at), axis, there.x - 550, at), Times(g, Its("planes", "v" + axis, there.x - 700, at + 100), null, 1.7f, there.x - 550, at + 100), there.x - 400, at), Along(g, Here(there.x - 550, at + 200), axis, there.x - 400, at + 200), there.x - 250, at);
                var way = Triple(g, there.x, y);
                Way("x", y + 300).ConnectToValid(way.inputParameters[0]);
                Give(way, 1, 0f);
                Way("z", y + 650).ConnectToValid(way.inputParameters[2]);
                Then(there, way);
                there.x += 700;
                var flat = Triple(g, there.x, y);
                Pull("pull x", there.x - 150, y + 300).ConnectToValid(flat.inputParameters[0]);
                Give(flat, 1, 0f);
                Pull("pull z", there.x - 150, y + 450).ConnectToValid(flat.inputParameters[2]);
                Then(there, flat);
                var (meant, _) = Fork(there, Do(g, v3, "Angle", there.x + 100, y + 300, flat.result, way.result), false, NutHelp, y);
                Holds(meant, "helped", 1, y);

                const float low = y + 3000;
                var (over, on) = Fork(flies, Less(g, Clock(g, flies.x - 100, low + 300), K("shot until", flies.x - 100, low + 400), flies.x + 100, low + 300), true, 0, low);
                Holds(over, "shot", 0, low + 1500);
                var (open, _) = Fork(on, Its("planes", "open", on.x, low + 300), true, 0.5f, low);
                var (led, free) = Fork(open, K("helped", open.x, low + 300), true, 0.5f, low);
                led.x += 1200;
                {
                    ValueOutput Far(float x, float at) => Do(g, v3, "Distance", x, at, Plane(x - 200, at), Here(x - 200, at + 100));
                    Holds(led, "flight", M("Max", led.x - 100, low + 300, Times(g, Far(led.x - 400, low + 300), null, 1 / NutPace, led.x - 250, low + 300), 0.06f), low);
                    led.x += 1200;
                    var per = Add(g, new ScalarDivide(), led.x - 700, low + 1500);
                    Plain(g, 1, led.x - 900, low + 1500).ConnectToValid(per.dividend);
                    K("flight", led.x - 900, low + 1600).ConnectToValid(per.divisor);
                    ValueOutput To(string axis, float at) => Times(g, Less(g, Along(g, Plane(led.x - 700, at), axis, led.x - 550, at), Along(g, Here(led.x - 700, at + 100), axis, led.x - 550, at + 100), led.x - 400, at), per.quotient, 1, led.x - 250, at);
                    var to = Triple(g, led.x, low);
                    Plus(g, To("x", low + 300), Its("planes", "vx", led.x - 250, low + 500), led.x - 100, low + 300).ConnectToValid(to.inputParameters[0]);
                    Plus(g, To("y", low + 700), Times(g, K("flight", led.x - 400, low + 900), null, 4.905f, led.x - 250, low + 900), led.x - 100, low + 700).ConnectToValid(to.inputParameters[1]);
                    Plus(g, To("z", low + 1100), Its("planes", "vz", led.x - 250, low + 1300), led.x - 100, low + 1100).ConnectToValid(to.inputParameters[2]);
                    Then(led, to);
                    Puts(led, body, "linearVelocity", Do(g, v3, "Lerp", led.x - 100, low + 300, Of(g, body, "linearVelocity", led.x - 300, low + 300), to.result, 0.22f), low);
                }
                open = Joined(g, low, led, free);
                var (hits, _) = Fork(open, Do(g, v3, "Distance", open.x + 100, low + 300, Plane(open.x - 100, low + 300), Here(open.x - 100, low + 400)), false, NutHits, low);
                Holds(hits, "shot", 0, low);
                Holds(hits, "helped", 0, low);
                Puts(hits, body, "linearVelocity", Do(g, v3, "op_Multiply", hits.x - 100, low + 300, Of(g, body, "linearVelocity", hits.x - 300, low + 300), 0.15f), low);
                hits.last.ConnectToValid(Tell(g, "hit", Kept(g, "planes", hits.x - 200, low + 300), hits.x, low).enter);
            }
            return SaveGraph("Coconut in a sling", g);
        }
    }
}
