using System;
using System.IO;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// The ukulele by the campfire. Each strum is the next beat of "Aloha 'Oe", so whoever strums evenly plays it right: with the free hand over
    /// the strings, or with the trigger (the mouse button), which plays on by itself while it is held. The beats come from Art/make_sounds.py.
    /// </summary>
    public static partial class WorldSetup
    {
        const string UkeWord = "beachuke";
        const float UkeBeat = 0.52f, UkeRests = 6; // seconds a beat; after such a pause the song begins again
        const int UkeNotes = 6; // as in NotesWorld.shader

        static void Ukulele(Color[] sand)
        {
            var fire = GameObject.Find("Campfire").transform;
            // It leans on the end of the log, beside the seats, its strings to the outside.
            const float lean = 22 * Mathf.Deg2Rad;
            var up = new Vector3(-Mathf.Sin(lean), Mathf.Cos(lean), 0);
            var ahead = new Vector3(Mathf.Cos(lean), Mathf.Sin(lean), 0);
            var foot = new Vector3(0.835f, 0, 1.55f);
            var ground = fire.TransformPoint(foot);
            foot.y += ColliderBake.Height(sand, ground.x, ground.z) - ground.y + 0.016f;
            var uke = Tool(fire, "Ukulele", foot, Quaternion.LookRotation(ahead, up), 0.6f);

            var wood = Prop("Ukulele", "Ukulele.png", Color.white);
            var model = Model("Ukulele");
            var parts = new[] { "near", "far" }.Select(p =>
            {
                var mesh = Copied(model, "Ukulele " + p, "Ukulele " + p, _ => 0.3f);
                var part = Draw(uke, "Look " + p, mesh, wood);
                // The strings are what stands out furthest: to the front with them.
                if (Mathf.Abs(mesh.bounds.min.z) > mesh.bounds.max.z) part.localRotation = Quaternion.Euler(0, 180, 0);
                return part;
            }).ToArray();
            Lods(uke.gameObject, (0.12f, new[] { parts[0] }), (0.008f, new[] { parts[1] }));

            Grip(uke, new Vector3(0, 0.40f, 0.018f), Quaternion.identity, 0.26f, 0.022f);
            HeldBox(uke, new Vector3(0, 0.135f, 0), new Vector3(0, 0.135f, 0), new Vector3(0.2f, 0.27f, 0.058f));
            HeldBox(uke, new Vector3(0, 0.555f, -0.004f), new Vector3(0, 0.555f, -0.004f), new Vector3(0.08f, 0.09f, 0.036f));

            Sound(uke.gameObject, "Uke 00", 1.5f, 2, 26, false, false);
            Run(uke.gameObject, TriggerGraph(Triggers(uke, uke.gameObject)));
            var song = File.ReadAllText($"{Root}/Sounds/Ukulele.txt").Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Run(uke.gameObject, UkuleleGraph(song.Length));
            var kept = Vars(uke.gameObject);
            for (int i = 0; i < song.Length; i++) kept.Set("beat " + i, Clip($"Uke {int.Parse(song[i]):00}"));
            foreach (string name in new[] { "holds", "strum", "beats", "next", "until", "step", "played", "word" }) kept.Set(name, 0f);
            kept.Set("last", -99f);
            foreach (string hand in new[] { "Left hand", "Right hand" })
            {
                kept.Set(hand, GameObject.Find(hand).transform);
                foreach (var (name, value) in new[] { (" way", 0f), (" low", 9f), (" high", -9f), (" at", 0f) }) kept.Set(hand + name, value);
            }

            var corners = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) };
            Draw(uke, "Notes", Put(new Mesh
            {
                vertices = Enumerable.Range(0, UkeNotes).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                triangles = Enumerable.Range(0, UkeNotes).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                bounds = new Bounds(Vector3.zero, Vector3.one * 4),
            }, $"{Folder}/Meshes/Notes.asset"), MaterialAt("Notes", "QuestWater/World/Notes"));
        }

        static ScriptGraphAsset UkuleleGraph(int song)
        {
            var g = new FlowGraph { title = "Ukulele", summary = "Each strum is the next beat of the song. The others hear every single strum; what plays on by itself, each device plays in time by itself." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Since(string name, float x, float y) => Less(g, Clock(g, x - 200, y), K(name, x - 200, y + 100), x, y);
            // The next beat is due one beat after this one was, not after it was played: so it keeps time.
            void NextBeat(Steps s, float y) => Holds(s, "next", Sum(g, M("Max", s.x - 250, y + 250, K("next", s.x - 450, y + 250), Sum(g, Clock(g, s.x - 650, y + 350), 1, -UkeBeat, s.x - 450, y + 350)), 1, UkeBeat, s.x - 150, y + 250), y);
            ValueOutput Text(Steps s, string before, ValueOutput number, float y)
            {
                var text = Add(g, new InvokeMember(new Member(typeof(int), "ToString", Type.EmptyTypes)), s.x, y);
                M("RoundToInt", s.x - 100, y + 200, number).ConnectToValid(text.target);
                s.Next(text.enter, text.exit);
                return Do(g, typeof(string), "Concat", s.x, y + 200, Add(g, new Literal(typeof(string), before), s.x - 150, y + 350).output, text.result);
            }
            void Send(Steps s, ValueOutput number, float y)
            {
                var text = Text(s, UkeWord, number, y);
                var send = Add(g, new SendOneShot(), s.x + 200, y);
                text.ConnectToValid(send.data);
                s.Next(send.inputTrigger, send.outputTrigger);
                s.x += 200;
            }

            var start = new Steps(g, Add(g, new Update(), -900, 0).trigger, -600);
            var (mine, others) = Fork(start, M("Max", -500, 300, K("holds", -700, 300), K("beats", -700, 400)), true, 0.5f, 0);

            // Somebody else lets it play on: here it keeps time by itself.
            var (heard, _) = Fork(others, Since("until", others.x, 3300), false, 0, 3000);
            var (due, _) = Fork(heard, Since("next", heard.x, 3300), true, 0, 3000);
            NextBeat(due, 3000);

            // The trigger: a beat at once, and one after the other while it is held.
            Holds(mine, "strum", 0, 0);
            var (pulled, loose) = Fork(mine, K("mine", mine.x, 300), true, 0.5f, 0);
            var (first, more) = Fork(pulled, K("beats", pulled.x, 100), false, 0.5f, -200);
            Holds(first, "next", Sum(g, Clock(g, first.x - 300, -300), 1, UkeBeat, first.x - 150, -300), -500);
            Holds(first, "beats", 1, -500);
            Holds(first, "strum", 1, -500);
            var (again, wait) = Fork(more, Since("next", more.x, 200), true, 0, 0);
            NextBeat(again, 0);
            Holds(again, "beats", Sum(g, K("beats", again.x - 300, 300), 1, 1, again.x - 150, 300), 0);
            Holds(again, "strum", 1, 0);
            var (ends, quiet) = Fork(loose, K("beats", loose.x, 1100), true, 1.5f, 900);
            Send(ends, Plain(g, 5000, ends.x - 200, 1300), 900);
            var rests = Joined(g, 900, ends, quiet);
            Holds(rests, "beats", 0, 900);
            var s = Joined(g, 300, first, wait, again, rests);

            // The free hand: every stroke of five centimetres across the strings, down or up. How the wrist lies to them does not matter.
            foreach (string hand in new[] { "Left hand", "Right hand" })
            {
                string way = hand + " way", low = hand + " low", high = hand + " high", at = hand + " at";
                var local = Call(g, typeof(Transform), "InverseTransformPoint", s.x, 300, null, Of(g, typeof(Transform), "position", s.x - 200, 500, Kept(g, hand, s.x - 400, 500)));
                s.Next(local.enter, local.exit);
                ValueOutput Off(string axis, float middle, float wide, float y) => M("Abs", s.x + 300, y, Sum(g, Along(g, local.result, axis, s.x, y), 1 / wide, -middle / wide, s.x + 100, y));
                var off = Most(g, s.x + 450, 500, Off("x", 0, 0.22f, 500), Off("y", 0.11f, 0.19f, 650), Off("z", 0.07f, 0.16f, 800));
                Holds(s, at, Along(g, local.result, "x", s.x, 950), 300);
                s.x += 500;
                var (away, near) = Fork(s, off, true, 1, 300);
                Holds(away, way, 0, 900);
                Holds(away, low, 9, 900);
                Holds(away, high, -9, 900);
                Holds(near, low, M("Min", near.x - 100, 100, K(low, near.x - 300, 100), K(at, near.x - 300, 200)), -100);
                Holds(near, high, M("Max", near.x - 100, 100, K(high, near.x - 300, 100), K(at, near.x - 300, 200)), -100);
                // Counts to one side only if it went to the other side before, or has only just come.
                ValueOutput Went(string from, float side, float x, float y) => Sum(g, M("Min", x + 200, y,
                    Sum(g, side > 0 ? Less(g, K(at, x - 200, y), K(from, x - 200, y + 100), x, y) : Less(g, K(from, x - 200, y), K(at, x - 200, y + 100), x, y), 1, -0.05f, x + 100, y),
                    Sum(g, K(way, x - 200, y + 250), -side, 0.5f, x, y + 250)), 1, 0, x + 300, y);
                var (down, not) = Fork(near, Went(high, -1, near.x, 200), true, 0, -100);
                var (rise, still) = Fork(not, Went(low, 1, not.x, 500), true, 0, 200);
                foreach (var (stroke, side, y) in new[] { (down, -1f, -400f), (rise, 1f, 0f) })
                {
                    Holds(stroke, way, side, y);
                    Holds(stroke, low, K(at, stroke.x - 200, y + 200), y);
                    Holds(stroke, high, K(at, stroke.x - 200, y + 200), y);
                    Holds(stroke, "strum", 1, y);
                }
                s = Joined(g, 300, away, down, rise, still);
            }
            var (strums, _) = Fork(s, K("strum", s.x, 500), true, 0.5f, 300);

            // ---- somebody else's word: a beat below 1000, "plays on from this beat" above, 5000: no more.
            var told = Told(g, UkeWord, -900, 5000, out var said);
            var bare = Add(g, new InvokeMember(new Member(typeof(string), "Replace", new[] { typeof(string), typeof(string) })), 200, 5000);
            said.ConnectToValid(bare.target);
            Give(bare, 0, UkeWord);
            Give(bare, 1, "");
            told.ConnectToValid(bare.enter);
            var read = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), 450, 5000);
            bare.result.ConnectToValid(read.inputParameters[0]);
            bare.exit.ConnectToValid(read.enter);
            var w = new Steps(g, read.exit, 700);
            Holds(w, "word", read.result, 5000);
            var (goes, one) = Fork(w, K("word", w.x, 5300), true, 999, 5000);
            Holds(one, "until", 0, 5600);
            Holds(one, "step", M("Repeat", one.x - 100, 5900, K("word", one.x - 300, 5900), (float)song), 5600);
            Holds(one, "last", Clock(g, one.x - 200, 5900), 5600);
            var (stop, on) = Fork(goes, K("word", goes.x, 5300), true, 4500, 5000);
            Holds(stop, "until", 0, 4700);
            var (begins, runs) = Fork(on, Since("until", on.x, 5300), true, 0, 5000);
            Holds(begins, "step", M("Repeat", begins.x - 100, 5300, Sum(g, K("word", begins.x - 500, 5300), 1, -1000, begins.x - 300, 5300), (float)song), 5000);
            Holds(begins, "next", Clock(g, begins.x - 200, 5300), 5000);
            Holds(begins, "last", Clock(g, begins.x - 200, 5300), 5000);
            var lasts = Joined(g, 5100, begins, runs);
            Holds(lasts, "until", Sum(g, Clock(g, lasts.x - 300, 5400), 1, 6 * UkeBeat, lasts.x - 150, 5400), 5100); // it is said again every four beats

            // ---- the beat itself
            var p = Joined(g, 1500, due, strums, one);
            var (late, soon) = Fork(p, Since("last", p.x, 1800), true, UkeRests, 1500);
            Holds(late, "step", 0, 1300);
            p = Joined(g, 1500, late, soon);
            Holds(p, "last", Clock(g, p.x - 200, 1800), 1500);
            Holds(p, "played", K("step", p.x - 200, 1800), 1500);
            var clip = Add(g, new GetVariable { kind = VariableKind.Object }, p.x + 200, 1800);
            Text(p, "beat ", K("played", p.x - 300, 1800), 1500).ConnectToValid(clip.name);
            p.x += 300;
            var play = Add(g, new InvokeMember(new Member(typeof(AudioSource), "PlayOneShot", new[] { typeof(AudioClip), typeof(float) })), p.x, 1500);
            clip.value.ConnectToValid(play.inputParameters[0]);
            Give(play, 1, 1f);
            p.Next(play.enter, play.exit);
            // A note rises from the strings.
            var name = Text(p, "_QWNote", M("Repeat", p.x - 200, 1800, K("played", p.x - 400, 1800), (float)UkeNotes), 1500);
            p.x += 200;
            var place = Call(g, typeof(Transform), "TransformPoint", p.x, 1500, null, new Vector3(0, 0.2f, 0.08f));
            p.Next(place.enter, place.exit);
            var four = Add(g, new InvokeMember(new Member(typeof(Vector4), ".ctor", new[] { typeof(float), typeof(float), typeof(float), typeof(float) })), p.x, 1500);
            for (int i = 0; i < 3; i++) Along(g, place.result, "xyz"[i].ToString(), p.x - 200, 1700 + 120 * i).ConnectToValid(four.inputParameters[i]);
            Global(g, "_QWClock", p.x - 200, 2100).ConnectToValid(four.inputParameters[3]);
            p.Next(four.enter, four.exit);
            var rise2 = SetGlobal(g, "SetGlobalVector", typeof(Vector4), p.x, 1500);
            name.ConnectToValid(rise2.inputParameters[0]);
            four.result.ConnectToValid(rise2.inputParameters[1]);
            p.Next(rise2.enter, rise2.exit);
            Holds(p, "step", M("Repeat", p.x - 100, 1800, Sum(g, K("played", p.x - 500, 1800), 1, 1, p.x - 300, 1800), (float)song), 1500);

            // ---- the others hear of it
            var (tells, _) = Fork(p, K("holds", p.x, 1800), true, 0.5f, 1500);
            var (by, single) = Fork(tells, K("beats", tells.x, 1800), true, 1.5f, 1500);
            Send(single, K("played", single.x - 200, 2200), 2000);
            var (fourth, _) = Fork(by, M("Abs", by.x + 100, 1800, Sum(g, M("Repeat", by.x - 100, 1800, K("beats", by.x - 300, 1800), 4f), 1, -2, by.x, 1800)), false, 0.5f, 1500);
            Send(fourth, Sum(g, K("played", fourth.x - 400, 1800), 1, 1000, fourth.x - 250, 1800), 1500);
            return SaveGraph("Ukulele", g);
        }
    }
}
