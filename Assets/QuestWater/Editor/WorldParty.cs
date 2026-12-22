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
    /// What pearls are for. Whoever takes one out of a clam at the reef carries it, and lays it into the shell on the bar. With seven in it the whole
    /// island has a party: night falls, the sea glows, higher waves come in, fireworks go up; and a message bottle drifts by for certain, see
    /// WorldTreasure.cs. Then the clams have new pearls.
    /// One number is shared: 1024 for each round (16 of them, then over again), 128 for each pearl in the bowl, and a bit for each empty clam.
    /// All else follows from it. What is carried only the carrier knows: after five minutes it is lost, and the first player here gives it back to the clams.
    /// </summary>
    public static partial class WorldSetup
    {
        const float BowlAngle = 135, PartyLasts = 90, PearlsKeep = 300, ShellEvery = 0.8f; // seconds; ShellEvery as in PartyWorld.shader
        const float PartyWaves = 8, PartyLoud = 0.75f;
        const string AtBowl = "Party at the bowl"; // under water none of it is drawn, see Reef()

        /// <summary>The shell stands on the counter, turned to whoever comes up from the beach. It is baked together with the bar.</summary>
        static void PearlBowl(Transform bar, float high, float away)
        {
            var bowl = new GameObject("Pearl bowl").transform;
            bowl.SetParent(bar, false);
            bowl.SetLocalPositionAndRotation(Quaternion.Euler(0, BowlAngle, 0) * new Vector3(0, high, away), Quaternion.Euler(0, BowlAngle + 180, 0));
            Parts(bowl, "Pearlbowl", true);
            Block(bowl, "Bowl", new Vector3(0, 0.1f, 0), new Vector3(0.36f, 0.2f, 0.36f));
        }

        static void Party()
        {
            var bowl = GameObject.Find("Pearl bowl").transform;
            var root = new GameObject(AtBowl).transform;
            root.SetPositionAndRotation(bowl.position, bowl.rotation);

            // Where its seven rings are: build_toy in Art/props_generator.py.
            const float ring = 0.118f;
            var tilt = Quaternion.Euler(-24, 0, 0);
            var rests = Enumerable.Range(0, PearlCount).Select(k =>
            {
                float a = (k - 1) * Mathf.PI / 3 + Mathf.PI / 6, r = k == 0 ? 0 : ring;
                return new Vector3(0, 0.135f, 0) + tilt * new Vector3(r * Mathf.Cos(a), 0.11f * Mathf.Pow(r / 0.27f, 2.2f) + 0.031f, r * Mathf.Sin(a));
            }).ToArray();
            var look = MaterialAt("Pearls", "QuestWater/World/Pearl");
            Draw(root, "Pearls in the bowl", Put(Pearls(rests, 0, new Bounds(Vector3.up * 0.4f, Vector3.one * 1.4f)), $"{Folder}/Meshes/Pearls in the bowl.asset"), look);
            // On the left wrist of whoever carries them: far from here, so it is never left out for being out of sight.
            Draw(null, "Pearls on the wrist", Put(Pearls(rests, 1, new Bounds(Vector3.zero, Vector3.one * 2000)), $"{Folder}/Meshes/Pearls on the wrist.asset"), look).gameObject.SetActive(false);

            // Kinds, see the shader: 0 sparks, 1 what climbs, 2 the fountain, 3 the beam, 4 glitter.
            var light = MaterialAt("Party", "QuestWater/World/Party");
            var show = Quads(Enumerable.Repeat(0f, 9 * 96).Concat(Enumerable.Repeat(1f, 9 * 6)).Concat(Enumerable.Repeat(2f, 60)), 1);
            show.bounds = new Bounds(Vector3.zero, Vector3.one * 400);
            Draw(root, "Fireworks", Put(show, $"{Folder}/Meshes/Party.asset"), light).gameObject.SetActive(false);
            var shine = Quads(Enumerable.Repeat(4f, 14).Append(3f), 1);
            shine.bounds = new Bounds(Vector3.up * 8, new Vector3(3, 18, 3));
            Draw(root, "Shine", Put(shine, $"{Folder}/Meshes/Bowl shine.asset"), light).gameObject.SetActive(false);

            Sound(Place("Plink", Vector3.up * 0.2f, root), "Plink", 1.3f, 3, 30, false, false);
            Sound(Place("Music", Vector3.up * 1.5f, root), "Party", 0, 9, 70, true, false, true);
            var far = Place("Bangs", Vector3.zero, root);
            far.transform.position = new Vector3(-5, 28, -52);
            Sound(far, "Firework", 1.2f, 45, 190, false, false);

            // A click counts as well, for those without hands in there.
            var press = new GameObject("Lay the pearls in") { layer = 5 };
            press.transform.SetParent(root, false);
            press.transform.localPosition = new Vector3(0, 0.2f, 0);
            press.AddComponent<BoxCollider>().size = new Vector3(0.58f, 0.36f, 0.56f);
            var g = new FlowGraph { title = "Bowl of pearls", summary = "A click on it lays in what this player carries, see Pearls." };
            Says(new Steps(g, Add(g, new OnClick(), -600, 0).trigger, -300), "_QWBowlAsk", Plain(g, 1, -500, 200), 0);
            Run(press, SaveGraph("Bowl of pearls", g));
        }

        /// <summary>What the graph below needs; everything is in place by now.</summary>
        static void KnowsTheBowl(VariableDeclarations kept)
        {
            var root = GameObject.Find(AtBowl).transform;
            foreach (string name in new[] { "round", "rest", "count", "last", "changed at", "my round", "mine", "mine at", "more", "shown", "awake", "lands", "landed", "began", "party", "goal", "glow", "lit", "slot", "flag", "idle" })
                kept.Set(name, 0f);
            kept.Set("bowl", root.position + Vector3.up * 0.2f);
            kept.Set("plink", root.Find("Plink").GetComponent<AudioSource>());
            kept.Set("music", root.Find("Music").GetComponent<AudioSource>());
            kept.Set("bangs", root.Find("Bangs").GetComponent<AudioSource>());
            kept.Set("fireworks", root.Find("Fireworks").gameObject);
            kept.Set("shine", root.Find("Shine").gameObject);
            kept.Set("wrist", root.gameObject.scene.GetRootGameObjects().First(o => o.name == "Pearls on the wrist"));
        }

        /// <summary>Balls told apart by a number; the shader puts them in their places. Their points are only ways out from the middle.</summary>
        static Mesh Pearls(Vector3[] rests, float kind, Bounds bounds)
        {
            const int round = 14, high = 8;
            var ways = new List<Vector3>();
            for (int j = 0; j <= high; j++)
                for (int i = 0; i < round; i++)
                {
                    float a = 2 * Mathf.PI * i / round, b = Mathf.PI * j / high;
                    ways.Add(new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)));
                }
            var sides = new List<int>();
            for (int j = 0; j < high; j++)
                for (int i = 0; i < round; i++)
                {
                    int a = j * round + i, b = j * round + (i + 1) % round;
                    if (j > 0) sides.AddRange(new[] { a, b, a + round });
                    if (j < high - 1) sides.AddRange(new[] { b, b + round, a + round });
                }
            var m = new Mesh();
            m.SetVertices(rests.SelectMany(_ => ways).ToArray());
            m.SetUVs(0, rests.SelectMany((p, k) => Enumerable.Repeat(new Vector2(k, kind), ways.Count)).ToArray());
            m.SetUVs(1, rests.SelectMany(p => Enumerable.Repeat(p, ways.Count)).ToArray());
            m.SetTriangles(rests.SelectMany((_, k) => sides.Select(c => c + k * ways.Count)).ToArray(), 0);
            m.bounds = bounds;
            return m;
        }

        /// <summary>One clam is looked at in each frame, and only at the reef; the bowl only while something is carried.</summary>
        static ScriptGraphAsset PearlGraph()
        {
            var g = new FlowGraph { title = "Pearls", summary = "Which pearls are taken and by whose hand the next one is, how many are in the bowl, and the party when it is full." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Since(string what, float x, float y) => Less(g, Clock(g, x - 300, y), K(what, x - 300, y + 100), x, y);
            ValueOutput Apart(ValueOutput a, ValueOutput b, float x, float y) => M("Abs", x, y, Less(g, a, b, x - 150, y));
            void Shares(Steps s, float y) { var share = Tell(g, "share", null, s.x, y); s.Next(share.enter, share.exit); }
            void Plays(Steps s, string sound, float y) { var play = Call(g, typeof(AudioSource), "Play", s.x, y, Kept(g, sound, s.x - 200, y + 200)); s.Next(play.enter, play.exit); }
            void Shows(Steps s, string what, ValueOutput value, float than, float y)
            {
                s.x += 300;
                var more = Add(g, new Greater { numeric = true }, s.x - 150, y + 200);
                value.ConnectToValid(more.a);
                more.b.SetDefaultValue(than);
                var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), s.x, y);
                Kept(g, what, s.x - 200, y + 350).ConnectToValid(show.target);
                more.comparison.ConnectToValid(show.inputParameters[0]);
                s.Next(show.enter, show.exit);
            }
            // How far this player's nearer hand is from there.
            ValueOutput Nearest(Steps s, ValueOutput place, float y)
            {
                ValueOutput Reach(int hand)
                {
                    var at = Triple(g, s.x, y);
                    foreach (var (axis, k) in new[] { ("X", 0), ("Y", 1), ("Z", 2) }) Global(g, $"_QWHand{hand}{axis}", s.x - 300, y + 900 + 150 * k).ConnectToValid(at.inputParameters[k]);
                    s.Next(at.enter, at.exit);
                    s.x += 200;
                    return Do(g, typeof(Vector3), "Distance", s.x + 200, y + 400 + 200 * hand, at.result, place);
                }
                var nearest = M("Min", s.x + 900, y + 400, Reach(0), Reach(1));
                s.x += 1000;
                return nearest;
            }

            // What the shaders were told outlives a visit.
            var start = new Steps(g, Add(g, new Start(), -1500, -1500).trigger, -1200);
            Says(start, "_QWPearlAt", Plain(g, -100, start.x - 200, -1300), -1500);
            foreach (string name in new[] { "_QWPearlAsk", "_QWPearls", "_QWPearlsMine", "_QWBowlAsk", "_QWBowlShown", "_QWParty", "_QWPartyOn" }) Says(start, name, Plain(g, 0, start.x - 200, -1300), -1500);

            // ---- some times a second: what holds now
            var a = new Steps(g, Often(g, "next look", 0.2f, -1800, 0), -900);
            Holds(a, "round", Whole(g, Sum(g, K("target", a.x - 700, 300), 1, 0.1f, a.x - 500, 300), 1 / 1024f, a.x - 350, 300), 0);
            a.x += 500;
            Holds(a, "rest", Less(g, K("target", a.x - 500, 300), Times(g, K("round", a.x - 700, 450), null, 1024, a.x - 500, 450), a.x - 200, 300), 0);
            a.x += 500;
            Holds(a, "count", M("Min", a.x - 100, 300, Whole(g, Sum(g, K("rest", a.x - 700, 300), 1, 0.1f, a.x - 500, 300), 1 / 128f, a.x - 350, 300), (float)PearlCount), 0);
            a.x += 500;
            Holds(a, "mask", M("Round", a.x - 100, 300, Less(g, K("rest", a.x - 600, 300), Times(g, K("count", a.x - 700, 450), null, 128, a.x - 500, 450), a.x - 250, 300)), 0);
            a.x += 300;
            var (other, same) = Fork(a, Apart(K("target", a.x - 400, 300), K("last", a.x - 400, 450), a.x, 300), true, 0.5f, 0);
            Holds(other, "last", K("target", other.x - 250, 300), -400);
            Holds(other, "changed at", Clock(g, other.x - 200, 300), -400);
            a = Joined(g, 0, other, same);
            a.x += 300;
            // Another round, or carried for too long: gone.
            var (next, old) = Fork(a, M("Max", a.x + 100, 300, Apart(K("round", a.x - 400, 300), K("my round", a.x - 400, 450), a.x, 300), M("InverseLerp", a.x, 600, PearlsKeep, PearlsKeep + 0.1f, Since("mine at", a.x - 150, 600))), true, 0.5f, 0);
            Holds(next, "mine", 0, -400);
            Holds(next, "my round", K("round", next.x - 250, 300), -400);
            Holds(next, "mine at", Clock(g, next.x - 200, 300), -400);
            a = Joined(g, 0, next, old);
            Says(a, "_QWPearlMask", K("mask", a.x - 300, 300), 0);
            Says(a, "_QWPearlsMine", K("mine", a.x - 300, 300), 0);
            Shows(a, "wrist", K("mine", a.x - 100, 300), 0.5f, 0);
            Shows(a, "shine", K("mine", a.x - 100, 300), 0.5f, 0);
            // The first player here: another round after the party; and what somebody took and never brought grows again.
            var (first, _) = Fork(a, M("Abs", a.x + 200, 300, Sum(g, Global(g, "_QWRank", a.x - 100, 300), 1, -1, a.x + 50, 300)), false, 0.5f, 0);
            var (full, open) = Fork(first, K("count", first.x, 300), true, PearlCount - 0.5f, 0);
            var (over, _) = Fork(full, K("party", full.x, -300), true, 1.5f, -500);
            over.x += 500;
            Holds(over, "target", Times(g, M("Repeat", over.x - 200, -200, Sum(g, K("round", over.x - 600, -200), 1, 1, over.x - 400, -200), 16f), null, 1024, over.x - 50, -200), -500);
            Shares(over, -500);
            open.x += 600;
            var kept = Sum(g, M("Pow", open.x - 300, 500, 2f, K("count", open.x - 500, 500)), 1, -1, open.x - 200, 500); // as many empty clams as there are pearls in the bowl
            var (lost, _) = Fork(open, M("Min", open.x + 250, 300, M("InverseLerp", open.x + 100, 300, 0.4f, 0.5f, Apart(K("mask", open.x - 300, 300), kept, open.x, 300)),
                M("InverseLerp", open.x + 100, 700, PearlsKeep + 30, PearlsKeep + 30.1f, Since("changed at", open.x - 50, 700))), true, 0.5f, 300);
            lost.x += 500;
            Holds(lost, "target", Plus(g, Less(g, K("target", lost.x - 700, 600), K("mask", lost.x - 700, 750), lost.x - 450, 600), kept, lost.x - 250, 600), 300);
            Shares(lost, 300);

            // ---- at the reef
            const float y = 2500;
            var (there, _) = Fork(new Steps(g, Add(g, new Update(), -1500, y).trigger, -1200), Global(g, "_QWReef", -1200, y + 300), true, 0.01f, y);
            Holds(there, "clam", M("Repeat", there.x - 150, y + 300, Sum(g, K("clam", there.x - 500, y + 300), 1, 1, there.x - 300, y + 300), (float)PearlCount), y);
            Holds(there, "weight", M("Round", there.x - 50, y + 300, M("Pow", there.x - 200, y + 300, 2f, M("Floor", there.x - 350, y + 300, K("clam", there.x - 600, y + 300)))), y);
            there.x += 700;
            var bit = M("Repeat", there.x - 150, y + 300, M("Floor", there.x - 300, y + 300, Times(g, K("mask", there.x - 800, y + 300), M("Pow", there.x - 650, y + 500, K("weight", there.x - 800, y + 500), -1f), 1, there.x - 450, y + 300)), 2f);
            var (free, _) = Fork(there, bit, false, 0.5f, y);
            var item = Add(g, new GetListItem(), free.x, y + 300);
            Kept(g, "spots", free.x - 300, y + 300).ConnectToValid(item.list);
            M("FloorToInt", free.x - 200, y + 500, K("clam", free.x - 400, y + 500)).ConnectToValid(item.index);
            var nearest = Nearest(free, item.item, y);
            var asked = Apart(Global(g, "_QWPearlAsk", free.x - 600, y + 700), Sum(g, K("clam", free.x - 700, y + 850), 1, 1, free.x - 500, y + 850), free.x - 200, y + 700);
            var (takes, _) = Fork(free, M("Min", free.x - 50, y + 400, nearest, asked), false, 0.27f, y);
            Says(takes, "_QWPearlAsk", Plain(g, 0, takes.x - 200, y + 200), y);
            Holds(takes, "mask", Plus(g, K("mask", takes.x - 400, y + 300), K("weight", takes.x - 400, y + 450), takes.x - 200, y + 300), y);
            Holds(takes, "target", Plus(g, K("target", takes.x - 400, y + 300), K("weight", takes.x - 400, y + 450), takes.x - 200, y + 300), y);
            Holds(takes, "mine", Sum(g, K("mine", takes.x - 400, y + 300), 1, 1, takes.x - 200, y + 300), y);
            Holds(takes, "mine at", Clock(g, takes.x - 200, y + 300), y);
            Shares(takes, y);
            Says(takes, "_QWPearlMask", K("mask", takes.x - 300, y + 300), y);
            foreach (string axis in new[] { "x", "y", "z" }) Says(takes, "_QWPearl" + axis.ToUpper(), Along(g, item.item, axis, takes.x - 200, y + 300), y);
            Says(takes, "_QWPearlAt", Clock(g, takes.x - 200, y + 300), y);
            Plays(takes, "bell", y);

            // ---- a hand over the bowl, or a click on it: all that is carried goes in
            const float bowl = 5000;
            var (has, none) = Fork(new Steps(g, Often(g, "next drop", 0.12f, -1800, bowl), -900), M("Min", -700, bowl + 300, K("mine", -1100, bowl + 300), Sum(g, K("count", -1100, bowl + 450), -1, PearlCount, -900, bowl + 450)), true, 0.5f, bowl);
            Says(none, "_QWBowlAsk", Plain(g, 0, none.x - 200, bowl + 1900), bowl + 1700);
            var hand = Nearest(has, Kept(g, "bowl", has.x, bowl + 700), bowl);
            var (drops, _) = Fork(has, M("Min", has.x, bowl + 400, hand, Sum(g, Global(g, "_QWBowlAsk", has.x - 400, bowl + 700), -1, 1, has.x - 200, bowl + 700)), false, 0.34f, bowl);
            Says(drops, "_QWBowlAsk", Plain(g, 0, drops.x - 200, bowl + 200), bowl);
            drops.x += 300;
            Holds(drops, "more", M("Min", drops.x - 100, bowl + 300, K("mine", drops.x - 400, bowl + 300), Sum(g, K("count", drops.x - 500, bowl + 450), -1, PearlCount, drops.x - 300, bowl + 450)), bowl);
            Holds(drops, "target", Plus(g, K("target", drops.x - 400, bowl + 300), Times(g, K("more", drops.x - 500, bowl + 450), null, 128, drops.x - 300, bowl + 450), drops.x - 150, bowl + 300), bowl);
            Holds(drops, "count", Plus(g, K("count", drops.x - 400, bowl + 300), K("more", drops.x - 400, bowl + 450), drops.x - 200, bowl + 300), bowl);
            Holds(drops, "mine", 0, bowl);
            Shares(drops, bowl);

            // ---- they fall in one after another, for everybody
            const float falls = 7500;
            var f = new Steps(g, Lazy(g, "awake", Add(g, new Update(), -2600, falls).trigger, 0.1f, Beyond(g, Apart(K("shown", -2900, falls + 400), K("count", -2900, falls + 550), -2700, falls + 400), 0.001f, -2500, falls + 400), -2300, falls), -1500);
            var up = M("InverseLerp", f.x - 500, falls + 600, 0f, 0.001f, Less(g, K("count", f.x - 900, falls + 600), K("shown", f.x - 900, falls + 750), f.x - 650, falls + 600));
            Holds(f, "shown", M("MoveTowards", f.x - 100, falls + 300, K("shown", f.x - 500, falls + 300), K("count", f.x - 500, falls + 450),
                Times(g, Of(g, typeof(Time), "deltaTime", f.x - 500, falls + 900), Sum(g, up, -4.4f, 7, f.x - 350, falls + 600), 1, f.x - 200, falls + 700)), falls);
            Says(f, "_QWBowlShown", K("shown", f.x - 300, falls + 300), falls);
            Holds(f, "lands", Whole(g, Sum(g, K("shown", f.x - 600, falls + 300), 1, 0.001f, f.x - 400, falls + 300), 1, f.x - 250, falls + 300), falls);
            var (fewer, notFewer) = Fork(f, Less(g, K("lands", f.x - 300, falls + 300), K("landed", f.x - 300, falls + 450), f.x, falls + 300), false, -0.5f, falls);
            Holds(fewer, "landed", K("lands", fewer.x - 300, falls - 200), falls - 400);
            Holds(fewer, "party", 0, falls - 400); // another round has begun
            var (lands, _) = Fork(notFewer, Less(g, K("lands", notFewer.x - 300, falls + 600), K("landed", notFewer.x - 300, falls + 750), notFewer.x, falls + 600), true, 0.5f, falls + 300);
            Holds(lands, "landed", K("lands", lands.x - 300, falls + 600), falls + 300);
            Puts(lands, typeof(AudioSource), "pitch", Sum(g, K("landed", lands.x - 500, falls + 600), 0.125f, 0.875f, lands.x - 300, falls + 600), falls + 300, Kept(g, "plink", lands.x - 200, falls + 900)); // up the overtones
            Plays(lands, "plink", falls + 300);
            var (all, _) = Fork(lands, Less(g, K("landed", lands.x - 300, falls + 600), Times(g, K("party", lands.x - 500, falls + 750), null, 10, lands.x - 300, falls + 750), lands.x, falls + 600), true, PearlCount - 0.5f, falls + 300);
            Holds(all, "began", Clock(g, all.x - 200, falls + 600), falls + 300);
            Holds(all, "party", 1, falls + 300);
            Holds(all, "flag", 1, falls + 300);
            Holds(all, "idle", 0, falls + 300);
            Plays(all, "all", falls + 300);
            Plays(all, "music", falls + 300);

            // ---- the party: 1 while it goes on, 2 when it is over
            const float fun = 10500;
            var ticks = Add(g, new Sequence { outputCount = 2 }, -1300, fun);
            Often(g, "next beat", 0.1f, -1800, fun).ConnectToValid(ticks.enter);
            var p = new Steps(g, ticks.multiOutputs[0], -900);
            Holds(p, "goal", M("InverseLerp", p.x - 100, fun + 300, 0.5f, 0.4f, Apart(K("party", p.x - 500, fun + 300), Plain(g, 1, p.x - 500, fun + 450), p.x - 250, fun + 300)), fun);
            var (goes, _) = Fork(p, M("Max", p.x + 200, fun + 300, K("goal", p.x, fun + 300), K("lit", p.x, fun + 450)), true, 0.0001f, fun);
            Holds(goes, "glow", M("MoveTowards", goes.x - 100, fun + 300, K("glow", goes.x - 400, fun + 300), K("goal", goes.x - 400, fun + 450), 0.03f), fun);
            Holds(goes, "lit", K("glow", goes.x - 250, fun + 300), fun);
            Says(goes, "_QWParty", K("glow", goes.x - 300, fun + 300), fun);
            Says(goes, "_QWPartyOn", K("goal", goes.x - 300, fun + 300), fun);
            Shows(goes, "fireworks", K("glow", goes.x - 100, fun + 300), 0.0001f, fun);
            Puts(goes, typeof(AudioSource), "volume", Times(g, K("glow", goes.x - 400, fun + 300), null, PartyLoud * Loud, goes.x - 200, fun + 300), fun, Kept(g, "music", goes.x - 200, fun + 600));
            var (plays, silent) = Fork(goes, K("goal", goes.x, fun + 300), true, 0.5f, fun);
            var (out_, _) = Fork(silent, K("glow", silent.x, fun + 900), false, 0.0001f, fun + 700);
            var stop = Call(g, typeof(AudioSource), "Stop", out_.x, fun + 700, Kept(g, "music", out_.x - 200, fun + 900));
            out_.Next(stop.enter, stop.exit);
            var (ends, still) = Fork(plays, Since("began", plays.x, fun + 300), true, PartyLasts, fun);
            Holds(ends, "party", 2, fun - 300);
            var slot = Whole(g, Global(g, "_QWClock", still.x - 500, fun + 300), 1 / ShellEvery, still.x - 300, fun + 300);
            var (bang, _) = Fork(still, Apart(slot, K("slot", still.x - 200, fun + 500), still.x + 100, fun + 300), true, 0.5f, fun);
            Holds(bang, "slot", slot, fun);
            Puts(bang, typeof(AudioSource), "pitch", Do(g, typeof(UnityEngine.Random), "Range", bang.x - 200, fun + 300, 0.85f, 1.2f), fun, Kept(g, "bangs", bang.x - 200, fun + 600));
            var shot = Call(g, typeof(AudioSource), "PlayOneShot", bang.x, fun, Kept(g, "bangs", bang.x - 300, fun + 300), Of(g, typeof(AudioSource), "clip", bang.x - 200, fun + 450, Kept(g, "bangs", bang.x - 400, fun + 450)));
            bang.Next(shot.enter, shot.exit);

            // ---- and a bottle drifts by, until somebody has it. One that was out already does not count.
            var (due, _) = Fork(new Steps(g, ticks.multiOutputs[1], -900), K("flag", -900, fun + 2300), true, 0.5f, fun + 2000);
            var (away, taken) = Fork(due, Global(g, "_QWHunt", due.x, fun + 2300), false, 0.5f, fun + 2000);
            Holds(away, "idle", 1, fun + 2000);
            Says(away, "_QWPearls", Plain(g, 1, away.x - 200, fun + 2200), fun + 2000);
            var (found, _) = Fork(taken, K("idle", taken.x, fun + 2900), true, 0.5f, fun + 2600);
            Holds(found, "flag", 0, fun + 2600);
            Says(found, "_QWPearls", Plain(g, 0, found.x - 200, fun + 2800), fun + 2600);
            return SaveGraph("Pearls", g);
        }
    }
}
