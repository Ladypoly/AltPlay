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
        static readonly Dictionary<string, float> Lift = new() { ["Beach ball"] = 0.12f, ["Red swim ring"] = -0.03f, ["Teal swim ring"] = -0.03f, ["Surfboard"] = -0.02f };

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
                seat.Pose = pose;
                Run(o.gameObject, rides);
                var kept = o.GetComponent<Variables>().declarations;
                kept.Set("seat", seat);
                kept.Set("speed", speed);
                kept.Set("next ride", 0f);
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
                Ridden(ring, inRing, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.5f, 0.9f), 0.9f);
            }
            var astride = new SeatPose
            {
                pelvisPosition = new Vector3(0, 0.06f, 0), pelvisRotation = Quaternion.identity,
                leftFootPosition = new Vector3(-0.36f, -0.36f, 0.16f), leftFootRotation = Quaternion.Euler(20, 0, 0),
                rightFootPosition = new Vector3(0.36f, -0.36f, 0.16f), rightFootRotation = Quaternion.Euler(20, 0, 0),
                leftKneeHint = new Vector3(-0.4f, 0.02f, 0.4f), rightKneeHint = new Vector3(0.4f, 0.02f, 0.4f),
            };
            {
                var board = Thing(world, "Surfboard", "Surfboard", OnSand(sand, 3.7f, 0.1f) + Vector3.up * 0.075f, Quaternion.Euler(0, 172, 0), 4, 120, null);
                var flat = Shape<BoxCollider>(board, "Body", new Vector3(0, 0, -0.05f), Quaternion.identity, slippery);
                flat.size = new Vector3(0.46f, 0.08f, 1.8f);
                foreach (float side in new[] { -1f, 1f }) Grip(board, new Vector3(0.265f * side, 0, 0.05f), Quaternion.Euler(90, 0, 0), 0.5f, 0.03f);
                Ridden(board, astride, new Vector3(0, 0.045f, 0.42f), new Vector3(0.55f, 0.45f, 0.7f), 2f); // in front: alone, or as the surfer's guest
                Surfed(board);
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
                    var can = Thing(stall, "Can " + (n + 1), n % 2 == 0 ? "Can" : "Canteal", new Vector3((i - (2 - row) / 2f) * 0.112f, 0.8005f + 0.1385f * row, 0), Quaternion.Euler(0, 40 * n, 0), 0.12f, 15, "Can");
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
                var nut = Thing(nuts, "Coconut " + (i + 1), "Coconut", new Vector3(0.18f * (i - 1.5f), 0.782f, 0), Quaternion.Euler(-60, 50 * i, 0), 0.6f, 25, "Knock");
                Round(nut, 0.08f, null);
                Aimed(nut, heap, 0.2f, false);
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

        /// <summary>Who sits on it goes where they look, in the water only; the waves push on top of that.</summary>
        static ScriptGraphAsset RideGraph()
        {
            var g = new FlowGraph { title = "Rides the waves", summary = "A float under this player turns and goes where they look." };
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
            sits.ifTrue.ConnectToValid(ridden.assign);
            var alone = Ask(g, KeptAs(g, "loose", -500, 700), true, 0.5f, -300, 600);
            sits.ifFalse.ConnectToValid(alone.enter);
            alone.ifTrue.ConnectToValid(empty.assign);
            // Says so, that the waves do not push the rider as well.
            var says = SetGlobal(g, "SetGlobalFloat", typeof(float), -100, -350);
            Give(says, 0, "_QWRides");
            Of(g, typeof(Time), "time", -300, -350).ConnectToValid(says.inputParameters[1]);
            ridden.assigned.ConnectToValid(says.enter);
            says.exit.ConnectToValid(theirs.enter);
            theirs.ifFalse.ConnectToValid(dry.enter);
            var s = new Steps(g, dry.ifFalse, 300);
            var off = Do(g, typeof(Mathf), "DeltaAngle", s.x, 300, Of(g, typeof(Vector3), "y", s.x - 200, 300, Of(g, typeof(Transform), "eulerAngles", s.x - 400, 300)),
                Of(g, typeof(Vector3), "y", s.x - 200, 450, Of(g, typeof(Quaternion), "eulerAngles", s.x - 400, 450, Add(g, new GetLocalUserState(), s.x - 600, 450).userRotation)));
            s.x += 300;
            var turn = Triple(g, s.x, 0);
            Upright(g, "x", s.x - 200, 900).ConnectToValid(turn.inputParameters[0]);
            Do(g, typeof(Mathf), "Clamp", s.x - 100, 300, Times(g, off, null, 1 / 70f, s.x - 200, 300), -0.7f, 0.7f).ConnectToValid(turn.inputParameters[1]);
            Upright(g, "z", s.x - 200, 1200).ConnectToValid(turn.inputParameters[2]);
            s.Next(turn.enter, turn.exit);
            var spin = Add(g, new SetMember(new Member(body, "angularVelocity")), s.x, 0);
            turn.result.ConnectToValid(spin.input);
            s.Next(spin.assign, spin.assigned);
            // Not out to where the tentacle waits.
            var near = Ask(g, Of(g, typeof(Vector3), "z", s.x - 200, 300, Of(g, body, "position", s.x - 400, 300)), true, -18.5f, s.x, 0);
            s.Next(near.enter, near.ifTrue);
            s.x += 400;
            var push = Triple(g, s.x, 0);
            ValueOutput Ahead(string axis, float y) => Times(g, Of(g, typeof(Vector3), axis, s.x - 400, y, Of(g, typeof(Transform), "forward", s.x - 600, y)), Times(g, KeptAs(g, "speed", s.x - 500, y + 120), null, 0.3f, s.x - 300, y + 120), 1, s.x - 150, y);
            Ahead("x", 300).ConnectToValid(push.inputParameters[0]);
            Give(push, 1, 0f);
            Ahead("z", 600).ConnectToValid(push.inputParameters[2]);
            s.Next(push.enter, push.exit);
            var go = Call(g, body, "AddForce", s.x, 0, null, push.result, ForceMode.VelocityChange);
            s.Next(go.enter, go.exit);
            return SaveGraph("Rides the waves", g);
        }
    }
}
