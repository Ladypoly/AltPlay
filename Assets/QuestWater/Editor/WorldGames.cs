using System;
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
    /// <summary>Things to play with: floats to ride on the waves, a ball and a net, cans to knock down, rings to throw over pegs.</summary>
    public static partial class WorldSetup
    {
        /// <summary>How far a thing's origin swims above the water, in metres; for all others 0.</summary>
        static readonly Dictionary<string, float> Lift = new() { ["Beach ball"] = 0.12f, ["Red swim ring"] = 0.15f, ["Teal swim ring"] = 0.15f, ["Surfboard"] = 0.08f, ["Surfboard short"] = 0.08f, ["Surfboard long"] = 0.08f, ["Message bottle"] = 0.05f };

        static Transform[] Games(Color[] sand)
        {
            var look = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            PhysicsMaterial Bounce(string name, float bounce, float friction)
            {
                string path = $"{Folder}/{name}.physicMaterial";
                var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
                if (!m) AssetDatabase.CreateAsset(m = new PhysicsMaterial(name), path);
                (m.bounciness, m.dynamicFriction, m.staticFriction, m.bounceCombine) = (bounce, friction, friction, PhysicsMaterialCombine.Maximum);
                EditorUtility.SetDirty(m);
                return m;
            }
            PhysicsMaterial springy = Bounce("Springy", 0.72f, 0.4f), slippery = Bounce("Slippery", 0.1f, 0.2f);
            var world = new GameObject("Games").transform;
            ScriptGraphAsset hits = HitGraph(), rides = RideGraph();

            Transform Thing(Transform on, string name, string file, Vector3 at, Quaternion turn, float mass, float back, string sound)
            {
                var o = Tool(on, name, at, turn, mass);
                Draw(o, "Look", Toy(file), look);
                var body = o.GetComponent<Rigidbody>();
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Set(o.GetComponent<BSSyncedObject>(), "resetAfterSeconds", p => p.floatValue = back);
                if (sound == null) return o;
                Sound(o.gameObject, sound, 0.5f, 1, 18, false, false);
                Run(o.gameObject, hits);
                return o;
            }
            T Shape<T>(Transform on, string name, Vector3 at, Quaternion turn, PhysicsMaterial material = null) where T : Collider
            {
                var o = new GameObject(name) { layer = 20 };
                o.transform.SetParent(on, false);
                o.transform.SetLocalPositionAndRotation(at, turn);
                var c = o.AddComponent<T>();
                c.sharedMaterial = material;
                return c;
            }
            void Round(Transform on, float radius, PhysicsMaterial material)
            {
                var ball = Shape<SphereCollider>(on, "Grip", Vector3.zero, Quaternion.identity, material);
                ball.radius = radius;
                var handle = ball.gameObject.AddComponent<BSGrabHandle>();
                Set(handle, "grabType", p => p.intValue = (int)BSGrabType.Ball);
                Set(handle, "grabRadius", p => p.floatValue = radius);
            }
            // A ring from short rods, since a collider that moves cannot be hollow.
            void Hoop(Transform on, float big, float small, int pieces, bool grips, PhysicsMaterial material)
            {
                for (int i = 0; i < pieces; i++)
                {
                    var way = Quaternion.Euler(0, 360f * i / pieces, 0);
                    var c = Shape<CapsuleCollider>(on, grips ? "Grip" : "Ring", way * Vector3.forward * big, way * Quaternion.Euler(0, 0, 90), material);
                    c.radius = small;
                    c.height = 2 * big * Mathf.Tan(Mathf.PI / pieces) + 2 * small;
                    if (!grips) continue;
                    var handle = c.gameObject.AddComponent<BSGrabHandle>();
                    Set(handle, "grabType", p => p.intValue = (int)BSGrabType.Cylinder);
                    Set(handle, "grabRadius", p => p.floatValue = small);
                }
            }

            // ---------------- to ride on
            void Ridden(Transform o, SeatPose pose, Vector3 at, Vector3 size, float speed)
            {
                var body = o.GetComponent<Rigidbody>();
                body.angularDamping = 4; // the graphs turn it level: frozen, it kept for good any tilt it was let go with
                var seat = Seat(o, "Ride", at, 0, size);
                Set(seat, "useExitPosition", p => p.boolValue = false);
                Set(seat, "unseatOnMove", p => p.boolValue = false); // the stick steers; a jump gets off
                seat.Pose = pose;
                Run(o.gameObject, rides);
                var kept = o.GetComponent<Variables>().declarations;
                kept.Set("seat", seat);
                kept.Set("speed", speed);
                kept.Set("next ride", 0f);
                kept.Set("ridden", 0f);
                kept.Set("glides", 1f);
            }
            var inRing = new SeatPose
            {
                pelvisPosition = new Vector3(0, -0.03f, -0.05f), pelvisRotation = Quaternion.Euler(-14, 0, 0),
                leftFootPosition = new Vector3(-0.15f, 0.02f, 0.72f), leftFootRotation = Quaternion.Euler(-35, 0, 0),
                rightFootPosition = new Vector3(0.15f, 0.02f, 0.72f), rightFootRotation = Quaternion.Euler(-35, 0, 0),
                leftKneeHint = new Vector3(-0.17f, 0.3f, 0.38f), rightKneeHint = new Vector3(0.17f, 0.3f, 0.38f),
            };
            foreach (var (name, file, x, z, yaw) in new[] { ("Red swim ring", "Swimring", 0.6f, -0.2f, 165f), ("Teal swim ring", "Swimringteal", 2.0f, 0.2f, 190f) })
            {
                var ring = Thing(world, name, file, OnSand(sand, x, z) + Vector3.up * 0.13f, Quaternion.Euler(0, yaw, 0), 3, 120, null);
                Hoop(ring, 0.37f, 0.125f, 8, false, slippery);
                foreach (float side in new[] { -1f, 1f }) Grip(ring, new Vector3(0.5f * side, 0, 0), Quaternion.Euler(90, 0, 0), 0.3f, 0.03f);
                Ridden(ring, inRing, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.5f, 0.9f), 4f);
            }
            var astride = new SeatPose
            {
                pelvisPosition = new Vector3(0, 0.06f, 0), pelvisRotation = Quaternion.identity,
                leftFootPosition = new Vector3(-0.36f, -0.36f, 0.16f), leftFootRotation = Quaternion.Euler(20, 0, 0),
                rightFootPosition = new Vector3(0.36f, -0.36f, 0.16f), rightFootRotation = Quaternion.Euler(20, 0, 0),
                leftKneeHint = new Vector3(-0.4f, 0.02f, 0.4f), rightKneeHint = new Vector3(0.4f, 0.02f, 0.4f),
            };
            // The short one turns quickly, the long one is faster and steadier.
            foreach (var (name, x, z, yaw, length, nimble, quick) in new[] { ("Surfboard", 3.7f, 0.1f, 172f, 1.8f, 1f, 1f), ("Surfboard short", 2.95f, 0.1f, 184f, 1.6f, 1.35f, 0.95f), ("Surfboard long", 4.85f, -0.1f, 176f, 2.35f, 0.72f, 1.3f) })
            {
                var board = Thing(world, name, name.Replace(" ", ""), OnSand(sand, x, z) + Vector3.up * 0.075f, Quaternion.Euler(0, yaw, 0), 4, 120, null);
                var flat = Shape<BoxCollider>(board, "Body", new Vector3(0, 0, -0.05f), Quaternion.identity, slippery);
                flat.size = new Vector3(0.46f, 0.08f, length);
                foreach (float side in new[] { -1f, 1f }) Grip(board, new Vector3(0.265f * side, 0, 0.05f), Quaternion.Euler(90, 0, 0), 0.5f, 0.03f);
                Ridden(board, astride, new Vector3(0, 0.045f, 0.45f), new Vector3(0.5f, 0.2f, 0.6f), 4.5f); // in front: alone, or as the surfer's guest
                Surfed(board, nimble, quick);
            }

            // ---------------- ball and net
            var net = Made("Net", "Net", OnSand(sand, 10.4f, 11.2f), 84);
            Block(net, "Net", new Vector3(0, 1.57f, 0), new Vector3(4.7f, 0.9f, 0.05f));
            foreach (float x in new[] { -2.42f, 2.42f }) Block(net, "Post", new Vector3(x, 0.9f, 0), new Vector3(0.12f, 2.6f, 0.12f));
            var play = Thing(world, "Beach ball", "Beachball", OnSand(sand, 8.6f, 10.6f) + Vector3.up * 0.2f, Quaternion.Euler(20, 30, 0), 0.25f, 60, "Ball");
            Round(play, 0.2f, springy);
            var air = play.GetComponent<Rigidbody>();
            (air.linearDamping, air.angularDamping) = (0.55f, 0.6f); // light, so it flies slowly enough to be caught
            // Played without taking hold of it; who owns it when is up to its graph (WorldSport.cs).

            Transform Table(string name, float x, float z, float yaw)
            {
                var table = Made("ThrowingTable", name, OnSand(sand, x, z), yaw);
                Block(table, "Top", new Vector3(0, 0.68f, 0), new Vector3(0.8f, 0.04f, 0.34f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Block(table, "Rim", new Vector3(0, 0.72f, 0.17f * side), new Vector3(0.8f, 0.06f, 0.02f));
                    Block(table, "Rim", new Vector3(0.4f * side, 0.72f, 0), new Vector3(0.02f, 0.06f, 0.36f));
                    Block(table, "Legs", new Vector3(0.32f * side, 0.3f, 0), new Vector3(0.07f, 0.75f, 0.3f));
                }
                return table;
            }

            // ---------------- cans: six in a heap, coconuts to throw
            var stall = Made("CanStall", "Can stall", OnSand(sand, 10.3f, 4.9f), 80);
            Block(stall, "Top", new Vector3(0, 0.78f, 0), new Vector3(1.5f, 0.04f, 0.42f));
            foreach (float side in new[] { -1f, 1f }) Block(stall, "Legs", new Vector3(0.67f * side, 0.35f, 0), new Vector3(0.08f, 0.85f, 0.38f));
            Label(stall, "<b>COCONUT SHY</b>", new Vector3(0, 0.568f, -0.2565f), new Vector2(1.3f, 0.3f), 1.5f, Ink, TextAlignmentOptions.Center);
            for (int row = 0, n = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++, n++)
                {
                    var can = Thing(stall, "Can " + (n + 1), n % 2 == 0 ? "Can" : "Canteal", new Vector3((i - (2 - row) / 2f) * 0.112f, 0.8005f + 0.1385f * row, 0), Quaternion.Euler(0, 40 * n, 0), 0.12f, 120, "Can");
                    var shape = Shape<BoxCollider>(can, "Body", new Vector3(0, 0.069f, 0), Quaternion.Euler(0, -40 * n, 0));
                    shape.size = new Vector3(0.086f, 0.138f, 0.086f); // a box stands more quietly in a heap than a round one
                    Grip(can, new Vector3(0, 0.069f, 0), Quaternion.identity, 0.12f, 0.042f);
                    // These must move when a nut hits them, though nobody took them in hand.
                    Set(can.GetComponent<BSSyncedObject>(), "kinematicIfNotOwned", p => p.boolValue = false);
                }
            var heap = Aims(stall, new Vector3(-0.1f, 0.87f, 0), new Vector3(0.1f, 0.87f, 0), new Vector3(0, 0.95f, 0));
            var nuts = Table("Coconut table", 6.9f, 4.4f, 80);
            for (int i = 0; i < 4; i++)
            {
                var nut = Thing(nuts, "Coconut " + (i + 1), "Coconut", new Vector3(0.18f * (i - 1.5f), 0.782f, 0), Quaternion.Euler(-60, 50 * i, 0), 0.6f, 120, "Knock");
                Round(nut, 0.08f, null);
                Aimed(nut, heap, 0.2f, false);
            }
            {
                // All nuts thrown: ten seconds later cans and nuts stand as at first.
                var round = Vars(stall.gameObject);
                var things = Enumerable.Range(1, 4).Select(i => GameObject.Find("Coconut " + i)).Concat(Enumerable.Range(1, 6).Select(i => GameObject.Find("Can " + i))).ToArray();
                AotList all = new(), homes = new(), turns = new();
                foreach (var o in things) { all.Add(o.GetComponent<Rigidbody>()); homes.Add(o.transform.position); turns.Add(o.transform.rotation); }
                round.Set("things", all);
                round.Set("homes", homes);
                round.Set("turns", turns);
                for (int i = 0; i < 4; i++) { round.Set("nut " + i, things[i]); }
                var says = ThrownGraph();
                foreach (var nut in things.Take(4))
                {
                    var its = Vars(nut);
                    its.Set("rack", nut.transform.position);
                    its.Set("thrown", 0f);
                    its.Set("next thrown", 0f);
                    Run(nut, says);
                }
                round.Set("next round", 0f);
                round.Set("since", 0f);
                Run(stall.gameObject, RoundGraph());
            }

            // ---------------- rings and pegs
            var pegs = Made("RingPegs", "Ring pegs", OnSand(sand, 6.0f, 1.7f), 110);
            var pins = new[] { (0f, 0f), (-0.55f, 0.35f), (0.55f, 0.35f), (-0.3f, -0.5f), (0.3f, -0.5f) };
            var tops = Aims(pegs, pins.Select(p => new Vector3(p.Item1, 0.44f, p.Item2)).ToArray());
            foreach (var (x, z) in pins)
                Block(pegs, "Peg", new Vector3(x, 0.1f, z), new Vector3(0.04f, 0.63f, 0.04f));
            var rings = Table("Ring table", 3.5f, 2.6f, 110);
            for (int i = 0; i < 4; i++)
            {
                var ring = Thing(rings, "Throwing ring " + (i + 1), "Throwingring", new Vector3(i % 2 == 0 ? -0.17f : 0.17f, 0.718f + 0.036f * (i / 2), 0), Quaternion.Euler(0, 25 * i, 0), 0.25f, 30, "Knock");
                Hoop(ring, 0.13f, 0.016f, 10, true, null);
                Aimed(ring, tops, 0.75f, true);
            }

            // A thicker one to watch the game from, across the corner of the court. It looks along its -z.
            Transform NetLog()
            {
                var log = Made("Driftwood", "Driftwood at the net", OnSand(sand, 14.35f, 8.55f), 148);
                foreach (Transform look in log) (look.localScale, look.localPosition) = (new Vector3(1, 1.9f, 1.35f), Vector3.down * 0.06f); // half sunk into the sand
                Block(log, "Log", new Vector3(0, 0.15f, 0.13f), new Vector3(2.3f, 0.42f, 0.36f));
                int n = 0;
                foreach (var (x, z) in new[] { (-0.78f, 0.13f), (-0.14f, 0.18f), (0.5f, 0.06f) })
                {
                    var seat = Seat(log, "Seat at the net " + ++n, new Vector3(x, 0.38f, z), 180, new Vector3(0.6f, 0.75f, 0.5f));
                    float Down(float side)
                    {
                        var p = seat.transform.TransformPoint(new Vector3(side, 0, 0.44f));
                        return ColliderBake.Height(sand, p.x, p.z) - p.y;
                    }
                    seat.Pose = Sitting(Down(-0.12f), Down(0.12f));
                    Exit(seat, sand, new Vector3(0, 0, 0.8f));
                }
                return log;
            }
            Transform Log(string name, float x, float z, float yaw)
            {
                var log = Made("Driftwood", name, OnSand(sand, x, z), yaw);
                Block(log, "Log", new Vector3(0, 0.1f, 0.08f), new Vector3(2.3f, 0.22f, 0.24f));
                return log;
            }
            return new[] { WaterGuns(sand, look), net, stall, nuts, pegs, rings, Log("Driftwood", -14.6f, 4.6f, 28), NetLog() };
        }

        // ---------------------------------------------------------------- graphs

        /// <summary>The harder it hits something, the louder.</summary>
        static ScriptGraphAsset HitGraph()
        {
            var g = new FlowGraph { title = "Sounds when it hits", summary = "Plays this thing's sound, as loud as the blow." };
            var hit = Add(g, new OnCollisionEnter(), -900, 0);
            var loud = Ask(g, Of(g, typeof(Vector3), "magnitude", -600, 200, hit.relativeVelocity), true, 0.7f, -300, 0);
            hit.trigger.ConnectToValid(loud.enter);
            var set = Add(g, new SetMember(new Member(typeof(AudioSource), "volume")), 0, 0);
            Times(g, Do(g, typeof(Mathf), "InverseLerp", -200, 320, 0.3f, 6f, Of(g, typeof(Vector3), "magnitude", -400, 320, hit.relativeVelocity)), null, Loud, -100, 320).ConnectToValid(set.input);
            loud.ifTrue.ConnectToValid(set.assign);
            set.assigned.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), 300, 0).enter);
            return SaveGraph("Sound of a hit", g);
        }

        /// <summary>On a nut: it lies somewhere else and nobody has it in hand. Only its own graph can ask who holds it.</summary>
        static ScriptGraphAsset ThrownGraph()
        {
            var g = new FlowGraph { title = "Thrown", summary = "Whether this nut was thrown. In the pouch of a slingshot it was not, yet." };
            var held = AskWhether(g, Add(g, new HolderId(), 0, 200).isHeld, 200, 0);
            Often(g, "next thrown", 0.2f, -1200, 0).ConnectToValid(held.enter);
            var no = Keep(g, "thrown", Plain(g, 0, 700, -200), 900, -300);
            held.ifTrue.ConnectToValid(no.assign);
            var gone = Ask(g, Do(g, typeof(Vector3), "Distance", 350, 200, Kept(g, "rack", 150, 300), Of(g, typeof(Transform), "position", 150, 400)), true, 0.7f, 550, 0);
            var lies = Ask(g, KeptAs(g, "loaded", 250, -200), true, 0.5f, 400, -100);
            held.ifFalse.ConnectToValid(lies.enter);
            lies.ifTrue.ConnectToValid(no.assign);
            lies.ifFalse.ConnectToValid(gone.enter);
            gone.ifFalse.ConnectToValid(no.assign);
            gone.ifTrue.ConnectToValid(Keep(g, "thrown", Plain(g, 1, 700, 300), 900, 200).assign);
            return SaveGraph("Nut thrown", g);
        }

        static ScriptGraphAsset RoundGraph()
        {
            var g = new FlowGraph { title = "Coconut shy", summary = "Ten seconds after the last nut is thrown, all stands again. Each player's machine puts it back; the owner's counts." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            var s = new Steps(g, Often(g, "next round", 0.25f, -1500, 0), 0);
            var wait = Keep(g, "since", Now(0, -1300), 300, -1500);
            for (int i = 0; i < 4; i++)
            {
                var is_ = Add(g, new GetVariable { kind = VariableKind.Object }, s.x - 400, 200);
                is_.name.SetDefaultValue("thrown");
                Kept(g, "nut " + i, s.x - 600, 300).ConnectToValid(is_.@object);
                var thrown = Ask(g, Sum(g, is_.value, 1, 0, s.x - 250, 200), true, 0.5f, s.x, 0);
                thrown.ifFalse.ConnectToValid(wait.assign);
                s.Next(thrown.enter, thrown.ifTrue);
                s.x += 500;
            }
            var over = Ask(g, Less(g, Now(s.x - 400, 200), KeptAs(g, "since", s.x - 400, 300), s.x - 200, 200), true, 10f, s.x, 0);
            s.Next(over.enter, over.ifTrue);
            var again = Keep(g, "since", Now(s.x - 200, 200), s.x, 0);
            s.Next(again.assign, again.assigned);
            var each = Add(g, new ForEach(), s.x, 0);
            Kept(g, "things", s.x - 200, 200).ConnectToValid(each.collection);
            s.Next(each.enter, each.exit);
            ValueOutput Item(string list, float x, float y)
            {
                var item = Add(g, new GetListItem(), x, y);
                Kept(g, list, x - 200, y).ConnectToValid(item.list);
                each.currentIndex.ConnectToValid(item.index);
                return item.item;
            }
            var b = new Steps(g, each.body, s.x + 300);
            foreach (string still in new[] { "linearVelocity", "angularVelocity" })
            {
                var stop = Add(g, new SetMember(new Member(typeof(Rigidbody), still)), b.x, -600);
                each.currentItem.ConnectToValid(stop.target);
                stop.valueInputs[stop.input.key].SetDefaultValue(Vector3.zero);
                b.Next(stop.assign, stop.assigned);
            }
            foreach (var (what, list) in new[] { ("position", "homes"), ("rotation", "turns") })
            {
                var put = Add(g, new SetMember(new Member(typeof(Rigidbody), what)), b.x, -600);
                each.currentItem.ConnectToValid(put.target);
                Item(list, b.x - 200, -300).ConnectToValid(put.input);
                b.Next(put.assign, put.assigned);
            }
            return SaveGraph("Coconut shy", g);
        }

        /// <summary>Who sits on it paddles with the left stick or WASD, in the water only; the waves push on top of that.</summary>
        static ScriptGraphAsset RideGraph()
        {
            var g = new FlowGraph { title = "Rides the waves", summary = "A float under this player goes as they steer it, with the left stick or WASD." };
            Type body = typeof(Rigidbody);
            var sits = AskWhether(g, Of(g, typeof(BSSeat), "IsOccupiedByLocalPlayer", -600, 300, Kept(g, "seat", -800, 300)), -300, 0);
            Often(g, "next ride", Tick, -1500, 0).ConnectToValid(sits.enter);
            var dry = AskWhether(g, Of(g, body, "useGravity", -200, 300), 0, 0);
            var theirs = AskWhether(g, Of(g, body, "isKinematic", -400, -600), 150, -600); // a guest on it does not steer
            // The rider hangs on it with their whole weight: light as it is to carry, it would sink. Ridden, it is heavy, and so is what drives it.
            SetMember Heavy(float mass, float y)
            {
                var set = Add(g, new SetMember(new Member(body, "mass")), -150, y);
                set.valueInputs[set.input.key].SetDefaultValue(mass);
                return set;
            }
            SetMember ridden = Heavy(1500, -200), empty = Heavy(3, 600);
            // 1 while this player sits on it: then what drives it here stands in for the drift in DriftGraph.
            SetVariable Holds(string name, float value, float x, float y) => Keep(g, name, Plain(g, value, x - 200, y + 200), x, y);
            SetVariable mine = Holds("ridden", 1, -700, -200), held = Holds("loose", 0, -450, -200);
            sits.ifTrue.ConnectToValid(mine.assign);
            mine.assigned.ConnectToValid(held.assign);
            held.assigned.ConnectToValid(ridden.assign);
            var left = Ask(g, KeptAs(g, "ridden", -900, 700), true, 0.5f, -700, 600);
            sits.ifFalse.ConnectToValid(left.enter);
            SetVariable off = Holds("ridden", 0, -450, 500), free = Holds("loose", 1, -300, 500);
            left.ifTrue.ConnectToValid(off.assign);
            off.assigned.ConnectToValid(free.assign);
            free.assigned.ConnectToValid(empty.assign);
            // Says so, that the waves do not push the rider as well.
            var says = SetGlobal(g, "SetGlobalFloat", typeof(float), -100, -350);
            Give(says, 0, "_QWRides");
            Of(g, typeof(Time), "time", -300, -350).ConnectToValid(says.inputParameters[1]);
            ridden.assigned.ConnectToValid(says.enter);
            var sailing = SaysAfloat(g, 400, -1000);
            says.exit.ConnectToValid(sailing.enter);
            sailing.exit.ConnectToValid(theirs.enter);
            var borne = Ask(g, Borne(g, 0, -500), false, 0.5f, 250, -450); // on the great wave or on ice, see WaveRideGraph and IceRideGraph
            theirs.ifFalse.ConnectToValid(borne.enter);
            borne.ifTrue.ConnectToValid(dry.enter);
            // On the sand it can be shoved along as well, slowly, down to the water.
            SetVariable land = Holds("glides", 0.4f, 250, -200), water = Holds("glides", 1, 250, 100);
            dry.ifTrue.ConnectToValid(land.assign);
            dry.ifFalse.ConnectToValid(water.assign);
            var join = Add(g, new Sequence { outputCount = 1 }, 450, 0);
            land.assigned.ConnectToValid(join.enter);
            water.assigned.ConnectToValid(join.enter);
            var s = new Steps(g, join.multiOutputs[0], 600);
            s.x += 300;
            var turn = Triple(g, s.x, 0);
            Upright(g, "x", s.x - 200, 900).ConnectToValid(turn.inputParameters[0]);
            Times(g, Steered(g, "X", s.x - 300, 300), null, 1.6f, s.x - 100, 300).ConnectToValid(turn.inputParameters[1]);
            Upright(g, "z", s.x - 200, 1200).ConnectToValid(turn.inputParameters[2]);
            s.Next(turn.enter, turn.exit);
            var spin = Add(g, new SetMember(new Member(body, "angularVelocity")), s.x, 0);
            turn.result.ConnectToValid(spin.input);
            s.Next(spin.assign, spin.assigned);
            // It goes the way it looks, backwards half as fast. The waves carry it along where they break; on the open sea nothing does.
            s.x += 3500;
            ValueOutput Place(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 150, y, Of(g, typeof(Transform), "position", x, y));
            var rush = Times(g, Rush(g, Wave(g, Place("z", s.x - 3600, 1800), s.x - 3300, 1800), Place("z", s.x - 2000, 2300), s.x - 1800, 1800), Times(g, InSurf(g, Place("x", s.x - 2600, 2800), Place("z", s.x - 2600, 3100), 0, s.x - 2300, 2800), Do(g, typeof(Mathf), "InverseLerp", s.x - 900, 3000, 0.5f, 1f, KeptAs(g, "glides", s.x - 1100, 3000)), 1, s.x - 800, 2800), 1, s.x - 700, 1800);
            var pace = Times(g, Do(g, typeof(Mathf), "Max", s.x - 900, 700, Steered(g, "Y", s.x - 1200, 700), -0.5f), Times(g, KeptAs(g, "speed", s.x - 1100, 900), KeptAs(g, "glides", s.x - 1100, 1000), 1, s.x - 900, 900), 1, s.x - 700, 700);
            ValueOutput Gains(string axis, float y)
            {
                var wish = Times(g, Of(g, typeof(Vector3), axis, s.x - 600, y, Of(g, typeof(Transform), "forward", s.x - 800, y)), pace, 1, s.x - 450, y);
                if (axis == "z") wish = Plus(g, wish, rush, s.x - 350, y);
                return Times(g, Less(g, wish, Of(g, typeof(Vector3), axis, s.x - 600, y + 150, Of(g, body, "linearVelocity", s.x - 800, y + 150)), s.x - 250, y), null, 0.14f, s.x - 100, y);
            }
            var push = Triple(g, s.x, 0);
            Gains("x", 300).ConnectToValid(push.inputParameters[0]);
            Give(push, 1, 0f);
            Gains("z", 600).ConnectToValid(push.inputParameters[2]);
            s.Next(push.enter, push.exit);
            var go = Call(g, body, "AddForce", s.x, 0, null, push.result, ForceMode.VelocityChange);
            s.Next(go.enter, go.exit);
            return SaveGraph("Rides the waves", g);
        }
    }
}
