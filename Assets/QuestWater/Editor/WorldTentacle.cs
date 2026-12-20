using System;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Whoever wades out too far is seized by a giant tentacle out of the sea and thrown back onto the beach. A graph notices, places the
    /// tentacle and throws; its movement is an ordinary animation. It also tells everyone else in the space, and there another tentacle,
    /// one for each player, plays the same.
    /// </summary>
    public static partial class WorldSetup
    {
        const float TooFar = -22f, KrakenOdds = 0.5f;               // the sea lies towards -z
        static readonly Vector3 LandAt = new(-2.5f, 0, 3f);
        const float Grabbed = 1.05f, Thrown = 1.6f, ArmTime = 3.4f; // seconds from its coming up
        const float UpSpeed = 11f;                                  // m/s, so 2.2 s in the air
        const float SeaFloor = ColliderBake.Wade;                   // where players stand out there
        const string Word = "tentacle";                             // what its messages begin with
        const int Bones = 30, OtherArms = 8;

        static void Tentacle()
        {
            var skin = Prop("Tentacle", "Tentacle.png", Color.white);
            var mesh = TentacleMesh();
            var moves = TentacleClip();
            GameObject One(string name)
            {
                var root = new GameObject(name);
                var rig = new GameObject("Rig").transform;
                rig.SetParent(root.transform, false);
                var bones = Enumerable.Range(0, Bones).Select(i =>
                {
                    var b = new GameObject($"Bone {i}").transform;
                    b.SetParent(rig, false);
                    b.localPosition = new Vector3(0, i, 0);
                    return b;
                }).ToArray();
                var o = new GameObject("Skin");
                o.transform.SetParent(rig, false);
                var r = o.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = mesh;
                r.bones = bones;
                r.rootBone = rig;
                r.sharedMaterial = skin;
                r.quality = SkinQuality.Bone2;
                r.localBounds = new Bounds(new Vector3(0, 4, 0), new Vector3(8, 20, 18));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = moves;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.gameObject.SetActive(false);
                return root;
            }
            var mine = One("Tentacle");
            Run(mine, ThrowGraph());
            mine.GetComponent<Variables>().declarations.Set("busy", false);
            mine.GetComponent<Variables>().declarations.Set("past", false);
            // One for each of the others, so that several can be thrown at once.
            var seen = SeenGraph();
            for (int i = 0; i < OtherArms; i++)
            {
                var theirs = One("Tentacle for others " + (i + 1));
                Run(theirs, seen);
                var kept = theirs.GetComponent<Variables>().declarations;
                kept.Set("busy", false);
                kept.Set("code", 0f);
                kept.Set("slot", (float)i);
            }
        }

        /// <summary>The straight tentacle from Art/tentacle.py, thick at its root, each point held by the two bones beside it.</summary>
        static Mesh TentacleMesh()
        {
            var mesh = Hut("Tentacle")["Tentacle 0"];
            float Along(Vector3 p) => Mathf.Clamp01(p.y) * (Bones - 1);
            mesh.boneWeights = mesh.vertices.Select(p =>
            {
                int i = Mathf.Min((int)Along(p), Bones - 2);
                float f = Along(p) - i;
                return new BoneWeight { boneIndex0 = i, weight0 = 1 - f, boneIndex1 = i + 1, weight1 = f };
            }).ToArray();
            mesh.vertices = mesh.vertices.Select(p =>
            {
                float thick = Mathf.Lerp(1.75f, 0.42f, Mathf.Pow(Mathf.Clamp01(p.y), 0.8f));
                return new Vector3(p.x * thick, Along(p), p.z * thick);
            }).ToArray();
            mesh.bindposes = Enumerable.Range(0, Bones).Select(i => Matrix4x4.Translate(new Vector3(0, -i, 0))).ToArray();
            mesh.colors = Enumerable.Repeat(new Color(1, 1, 1, 0.55f), mesh.vertexCount).ToArray(); // wet: it shines
            mesh.RecalculateNormals();
            // Where the texture has its seam, points lie double: give both the same normal.
            var normals = mesh.normals;
            foreach (var same in mesh.vertices.Select((p, i) => (p, i)).GroupBy(v => Vector3Int.RoundToInt(v.p * 2000)))
            {
                var n = same.Aggregate(Vector3.zero, (a, v) => a + normals[v.i]).normalized;
                foreach (var v in same) normals[v.i] = n;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();
            var path = $"{Folder}/Meshes/Tentacle.asset";
            AssetDatabase.DeleteAsset(path); // copying over a mesh leaves out its bones
            mesh.name = "Tentacle";
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ---------------------------------------------------------------- movement

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t), Vector3.Lerp(Vector3.Lerp(b, c, t), Vector3.Lerp(c, d, t), t), t);

        /// <summary>Evenly spaced along a line given by many points.</summary>
        static Vector3[] Even(Vector3[] line)
        {
            var far = new float[line.Length];
            for (int i = 1; i < line.Length; i++) far[i] = far[i - 1] + (line[i] - line[i - 1]).magnitude;
            int at = 1;
            return Enumerable.Range(0, Bones).Select(i =>
            {
                float want = far[^1] * i / (Bones - 1);
                while (at < line.Length - 1 && far[at] < want) at++;
                return Vector3.Lerp(line[at - 1], line[at], Mathf.InverseLerp(far[at - 1], far[at], want));
            }).ToArray();
        }

        /// <summary>
        /// The tentacle at one moment, from the player's feet, +z towards the beach: its middle line, and for each point the side its
        /// suckers are on. It rises behind the player, bends over them, winds round them from above, lifts, and flings them to the beach.
        /// </summary>
        static (Vector3[] line, Vector3[] inner) TentacleAt(float time)
        {
            float At(params (float t, float v)[] keys)
            {
                var c = new AnimationCurve(keys.Select(k => new Keyframe(k.t, k.v)).ToArray());
                for (int i = 0; i < c.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                return c.Evaluate(time);
            }
            float up = Mathf.SmoothStep(0, 1, time / 0.5f) * (1 - Mathf.SmoothStep(0, 1, (time - 2.6f) / 0.75f));
            float sway = Mathf.Sin(time * 3.1f) * 0.5f * Mathf.Clamp01(time - 1.8f);
            var root = new Vector3(0.4f, -2.5f - 11 * (1 - up), -4.6f);

            // Free: from the root up and over to its tip.
            var tip = new Vector3(sway,
                At((0, 9.5f), (0.55f, 6), (1, 2.4f), (1.55f, 3.4f), (1.78f, 5.4f), (2.2f, 5.8f), (2.7f, 8), (ArmTime, 8)) - 11 * (1 - up),
                At((0, -3.2f), (0.55f, 1.2f), (1, 1), (1.55f, 0.8f), (1.78f, 5.6f), (2.2f, 2), (2.7f, -2.5f), (ArmTime, -2.5f)));
            float lean = At((0, 0.3f), (0.55f, 2.5f), (1.55f, 2.6f), (1.78f, 0.8f), (2.2f, 1.6f), (ArmTime, 0.4f));
            const int fine = 160;
            var free = new Vector3[fine];
            for (int i = 0; i < fine; i++) free[i] = Bezier(root, root + new Vector3(0, 6.5f, -0.6f), tip + new Vector3(0, lean, -2.4f), tip, i / (fine - 1f));

            float wind = Mathf.SmoothStep(0, 1, (time - 0.62f) / 0.4f) * (1 - Mathf.SmoothStep(0, 1, (time - 1.42f) / 0.32f));
            // Wound: over the player's head, down before them and round their body, which the first push lifts.
            const float around = 0.62f;
            float turns = 1.35f * wind; // it winds and unwinds, and does not only fade from one shape to the other
            float since = Mathf.Max(0, time - Grabbed), body = Mathf.Max(1.35f, 1.35f + 5 * since - 4.9f * since * since);
            var wound = new Vector3[fine];
            var start = new Vector3(0, body + 0.35f, around);
            for (int i = 0; i < fine; i++)
            {
                float f = i / (fine - 1f);
                if (f < 0.6f) { wound[i] = Bezier(root, root + new Vector3(0, 7, -0.8f), start + new Vector3(-0.9f, 3.6f, 0.3f), start, f / 0.6f); continue; }
                float g = (f - 0.6f) / 0.4f, a = g * turns * 2 * Mathf.PI;
                wound[i] = new Vector3(Mathf.Sin(a) * around, body + 0.35f - 0.75f * g, Mathf.Cos(a) * around);
            }

            Vector3[] one = Even(free), two = Even(wound);
            var line = one.Select((p, i) => Vector3.Lerp(p, two[i], wind)).ToArray();
            var inner = new Vector3[Bones];
            for (int i = 0; i < Bones; i++)
            {
                var along = Along(line, i);
                var side = new Vector3(0, -along.z, along.y); // the hollow side of a bend over to the beach
                var axis = new Vector3(-line[i].x, 0, -line[i].z);
                float held = wind * Mathf.SmoothStep(0, 1, (i / (Bones - 1f) - 0.5f) / 0.15f);
                side = Vector3.Slerp(side, axis.normalized, held);
                inner[i] = (side - along * Vector3.Dot(side, along)).normalized;
            }
            return (line, inner);
        }

        static Vector3 Along(Vector3[] line, int i) => (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;

        static AnimatorController TentacleClip()
        {
            const int rate = 24;
            int frames = Mathf.RoundToInt(ArmTime * rate);
            var place = new Vector3[Bones, frames + 1];
            var turn = new Quaternion[Bones, frames + 1];
            for (int f = 0; f <= frames; f++)
            {
                var (line, inner) = TentacleAt((float)f / rate);
                for (int i = 0; i < Bones; i++)
                {
                    var along = Along(line, i);
                    place[i, f] = line[i];
                    var q = Quaternion.LookRotation(Vector3.Cross(inner[i], along), along); // the suckers are on the mesh's +x
                    turn[i, f] = f > 0 && Quaternion.Dot(q, turn[i, f - 1]) < 0 ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;
                }
            }
            var clip = new AnimationClip { frameRate = rate, name = "Throw" };
            for (int i = 0; i < Bones; i++)
            {
                int b = i;
                void Key(string property, Func<int, float> of)
                {
                    var c = new AnimationCurve(Enumerable.Range(0, frames + 1).Select(f => new Keyframe((float)f / rate, of(f))).ToArray());
                    for (int k = 0; k < c.length; k++) c.SmoothTangents(k, 0);
                    clip.SetCurve($"Rig/Bone {b}", typeof(Transform), property, c);
                }
                for (int a = 0; a < 3; a++) { int n = a; Key("localPosition." + "xyz"[n], f => place[b, f][n]); }
                for (int a = 0; a < 4; a++) { int n = a; Key("localRotation." + "xyzw"[n], f => turn[b, f][n]); }
            }
            clip = Put(clip, Folder + "/Tentacle throw.anim");
            string at = Folder + "/Tentacle.controller";
            AssetDatabase.DeleteAsset(at);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(at);
            controller.AddMotion(clip).name = "Throw";
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- graphs

        static ValueOutput PlayerAxis(FlowGraph g, string axis, float x, float y)
        {
            var number = Add(g, new GetMember(new Member(typeof(Vector3), axis)), x, y);
            Add(g, new GetLocalUserState(), x - 240, y).userPosition.ConnectToValid(number.target);
            return number.value;
        }

        static ValueOutput Sum(FlowGraph g, ValueOutput a, float times, float plus, float x, float y)
        {
            var product = Add(g, new ScalarMultiply(), x, y);
            a.ConnectToValid(product.a);
            product.b.SetDefaultValue(times);
            var sum = Add(g, new ScalarSum(), x + 160, y);
            product.product.ConnectToValid(sum.multiInputs[0]);
            sum.multiInputs[1].SetDefaultValue(plus);
            return sum.sum;
        }

        static InvokeMember Triple(FlowGraph g, float x, float y) =>
            Add(g, new InvokeMember(new Member(typeof(Vector3), ".ctor", new[] { typeof(float), typeof(float), typeof(float) })), x, y);

        /// <summary>Steps of a graph one after the other.</summary>
        sealed class Steps
        {
            public readonly FlowGraph g;
            public ControlOutput last;
            public float x;
            public Steps(FlowGraph graph, ControlOutput first, float at) { g = graph; last = first; x = at; }

            public void Next(ControlInput enter, ControlOutput exit) { last.ConnectToValid(enter); last = exit; x += 260; }

            public void Wait(float seconds)
            {
                var wait = Add(g, new WaitForSecondsUnit(), x, 600);
                wait.seconds.SetDefaultValue(seconds);
                Next(wait.enter, wait.exit);
            }

            public void Rig(bool on)
            {
                var child = Add(g, new InvokeMember(new Member(typeof(Transform), "GetChild", new[] { typeof(int) })), x, 600);
                Give(child, 0, 0);
                Next(child.enter, child.exit);
                var its = Add(g, new GetMember(new Member(typeof(Transform), "gameObject")), x - 100, 760);
                child.result.ConnectToValid(its.target);
                var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), x, 600);
                its.value.ConnectToValid(show.target);
                Give(show, 0, on);
                Next(show.enter, show.exit);
            }

            /// <summary>Its feet there (null: on the sea's floor), turned to the beach.</summary>
            public void Place(ValueOutput px, Func<float, ValueOutput> py, ValueOutput pz)
            {
                void Height(InvokeMember to) { if (py == null) Give(to, 1, SeaFloor); else py(x).ConnectToValid(to.inputParameters[1]); }
                var feet = Triple(g, x, 600);
                px.ConnectToValid(feet.inputParameters[0]);
                Height(feet);
                pz.ConnectToValid(feet.inputParameters[2]);
                Next(feet.enter, feet.exit);
                var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), x, 600);
                feet.result.ConnectToValid(put.input);
                Next(put.assign, put.assigned);
                var look = Triple(g, x, 600);
                Give(look, 0, LandAt.x);
                Height(look);
                Give(look, 2, LandAt.z);
                Next(look.enter, look.exit);
                var turn = Add(g, new InvokeMember(new Member(typeof(Transform), "LookAt", new[] { typeof(Vector3) })), x, 600);
                look.result.ConnectToValid(turn.inputParameters[0]);
                Next(turn.enter, turn.exit);
            }

            public void Play()
            {
                var play = Add(g, new InvokeMember(new Member(typeof(Animator), "Play", new[] { typeof(string), typeof(int), typeof(float) })), x, 600);
                Give(play, 0, "Throw");
                Give(play, 1, 0);
                Give(play, 2, 0f);
                Next(play.enter, play.exit);
            }

            public void Keeps(string name, bool value)
            {
                var keep = Keep(g, name, Add(g, new Literal(typeof(bool), value), x, 760).output, x, 600);
                Next(keep.assign, keep.assigned);
            }
        }

        static ScriptGraphAsset ThrowGraph()
        {
            var g = new FlowGraph { title = "Tentacle", summary = "Throws this player back onto the beach when they wade out too far, and tells the others." };
            var update = Add(g, new Update(), -1100, 0);
            var idle = AskWhether(g, Kept(g, "busy", -1100, 120), -860, 0);
            var far = Ask(g, PlayerAxis(g, "z", -800, 220), false, TooFar, -620, 0);
            update.trigger.ConnectToValid(idle.enter);
            idle.ifFalse.ConnectToValid(far.enter);
            // Once on each way out it is drawn whether it wakes. Who flies over it, or is past it, does not wake it.
            far.ifFalse.ConnectToValid(Keep(g, "past", Add(g, new Literal(typeof(bool), false), -500, -300).output, -380, -400).assign);
            var past = AskWhether(g, Kept(g, "past", -560, -150), -380, 0);
            far.ifTrue.ConnectToValid(past.enter);
            var low = Ask(g, PlayerAxis(g, "y", -300, 260), false, 1.8f, -100, 0);
            past.ifFalse.ConnectToValid(low.enter);
            var drawn = Keep(g, "past", Add(g, new Literal(typeof(bool), true), 100, 200).output, 200, 0);
            // Nor does who rides the surfboard.
            var afoot = Ask(g, Afloat(g, 0, 400), true, 0.5f, 100, 0);
            low.ifTrue.ConnectToValid(afoot.enter);
            afoot.ifTrue.ConnectToValid(drawn.assign);
            var near = Ask(g, PlayerAxis(g, "z", 400, 260), true, TooFar - 10, 600, 0);
            drawn.assigned.ConnectToValid(near.enter);
            var aside = Ask(g, Do(g, typeof(Mathf), "Abs", 800, 260, PlayerAxis(g, "x", 700, 260)), false, 40f, 1000, 0);
            near.ifTrue.ConnectToValid(aside.enter);
            var wakes = Ask(g, Do(g, typeof(UnityEngine.Random), "Range", 1200, 260, 0f, 1f), false, KrakenOdds, 1400, 0);
            aside.ifTrue.ConnectToValid(wakes.enter);
            var busy = Keep(g, "busy", Add(g, new Literal(typeof(bool), true), 1500, 120).output, 1700, 0);
            wakes.ifTrue.ConnectToValid(busy.assign);
            busy.assigned.ConnectToValid(Tell(g, "throw", null, 1950, 0).enter);

            var go = Add(g, new CustomEvent { coroutine = true }, -1100, 600);
            go.name.SetDefaultValue("throw");
            var s = new Steps(g, go.trigger, -860);
            void Place() => s.Place(PlayerAxis(g, "x", s.x - 100, 1000), x => Sum(g, PlayerAxis(g, "y", x - 200, 1120), 1, -1.6f, x, 1120), PlayerAxis(g, "z", s.x - 100, 1240));
            // One whole number, in steps of 10 cm: a number with a comma would be read differently in some languages.
            void Send()
            {
                ValueOutput Tenths(string axis, float y) => Do(g, typeof(Mathf), "Round", s.x + 200, y, Sum(g, PlayerAxis(g, axis, s.x - 100, y), 10, 500, s.x, y));
                // The millions say whose it is.
                var both = Add(g, new ScalarSum { inputCount = 3 }, s.x + 300, 1400);
                Times(g, Do(g, typeof(Mathf), "Repeat", s.x + 100, 1900, Sum(g, Do(g, typeof(Mathf), "Max", s.x - 100, 1900, Global(g, "_QWRank", s.x - 300, 1900), 1f), 1, -1, s.x, 1900), (float)OtherArms), null, 1e6f, s.x + 250, 1900).ConnectToValid(both.multiInputs[2]);
                Times(g, Tenths("x", 1400), null, 1000, s.x + 250, 1400).ConnectToValid(both.multiInputs[0]);
                Tenths("z", 1700).ConnectToValid(both.multiInputs[1]);
                var text = Add(g, new InvokeMember(new Member(typeof(int), "ToString", Type.EmptyTypes)), s.x, 600);
                Do(g, typeof(Mathf), "RoundToInt", s.x + 400, 1400, both.sum).ConnectToValid(text.target);
                s.Next(text.enter, text.exit);
                var send = Add(g, new SendOneShot(), s.x, 600);
                Do(g, typeof(string), "Concat", s.x - 60, 900, Add(g, new Literal(typeof(string), Word), s.x - 200, 900).output, text.result).ConnectToValid(send.data);
                s.Next(send.inputTrigger, send.outputTrigger);
            }
            void Push(Action<InvokeMember> speeds)
            {
                var speed = Triple(g, s.x, 600);
                speeds(speed);
                s.Next(speed.enter, speed.exit);
                var push = Add(g, new AddPlayerForce(), s.x, 600);
                speed.result.ConnectToValid(push.force);
                push.forceMode.SetDefaultValue(ForceMode.VelocityChange);
                s.Next(push.inputTrigger, push.outputTrigger);
            }
            Place();
            s.Rig(true);
            s.Play();
            Send();
            // It follows whoever tries to get away.
            for (int i = 0; i < 4; i++) { s.Wait(Grabbed / 4); Place(); Send(); }
            Push(v => { Give(v, 0, 0f); Give(v, 1, 5f); Give(v, 2, 0f); });
            s.Wait(Thrown - Grabbed);
            const float air = 2 * UpSpeed / 9.81f;
            Push(v =>
            {
                Sum(g, PlayerAxis(g, "x", s.x - 200, 1000), -1 / air, LandAt.x / air, s.x, 1000).ConnectToValid(v.inputParameters[0]);
                Give(v, 1, UpSpeed);
                Sum(g, PlayerAxis(g, "z", s.x - 200, 1240), -1 / air, LandAt.z / air, s.x, 1240).ConnectToValid(v.inputParameters[2]);
            });
            s.Wait(ArmTime - Thrown);
            s.Rig(false);
            s.Wait(1.5f);
            // Where a world may not push players, or somebody held on: set down on the beach instead.
            var still = Ask(g, PlayerAxis(g, "z", s.x - 160, 800), false, TooFar, s.x, 600);
            s.last.ConnectToValid(still.enter);
            var back = Add(g, new TeleportTo(), s.x + 260, 500);
            back.targetPosition.SetDefaultValue(new Vector3(LandAt.x, ColliderBake.Height(ColliderBake.ReadSand(), LandAt.x, LandAt.z) + 0.05f, LandAt.z));
            back.targetRotation.SetDefaultValue(158f);
            back.stopVelocity.SetDefaultValue(true);
            still.ifTrue.ConnectToValid(back.inputTrigger);
            var done = Keep(g, "busy", Add(g, new Literal(typeof(bool), false), s.x + 520, 760).output, s.x + 520, 600);
            back.outputTrigger.ConnectToValid(done.assign);
            still.ifFalse.ConnectToValid(done.assign);
            return SaveGraph("Tentacle", g);
        }

        /// <summary>When another player is thrown: the same there. The first message starts it, the next ones move it after them.</summary>
        static ScriptGraphAsset SeenGraph()
        {
            var g = new FlowGraph { title = "Tentacle for others", summary = "Shows how another player is thrown back." };
            var heard = Add(g, new OnOneShot(), -1400, 0);
            var ours = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), -1200, 200);
            heard.result.ConnectToValid(ours.target);
            Give(ours, 0, Word);
            heard.trigger.ConnectToValid(ours.enter);
            var ask = AskWhether(g, ours.result, -1100, 0);
            ours.exit.ConnectToValid(ask.enter);
            var bare = Add(g, new InvokeMember(new Member(typeof(string), "Replace", new[] { typeof(string), typeof(string) })), -900, 0);
            heard.result.ConnectToValid(bare.target);
            Give(bare, 0, Word);
            Give(bare, 1, "");
            ask.ifTrue.ConnectToValid(bare.enter);
            var number = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), -700, 0);
            bare.result.ConnectToValid(number.inputParameters[0]);
            bare.exit.ConnectToValid(number.enter);
            var code = Keep(g, "code", number.result, -500, 0);
            number.exit.ConnectToValid(code.assign);
            var s = new Steps(g, code.assigned, -300);
            ValueOutput Whose(float y) => Do(g, typeof(Mathf), "Floor", -900, y, Times(g, KeptAs(g, "code", -1200, y), null, 1e-6f, -1000, y));
            var own = Ask(g, Do(g, typeof(Mathf), "Abs", -500, 400, Less(g, Whose(400), KeptAs(g, "slot", -900, 550), -700, 400)), false, 0.5f, s.x, 600);
            s.Next(own.enter, own.ifTrue);
            var bareCode = Keep(g, "code", Less(g, KeptAs(g, "code", -500, 700), Times(g, Whose(850), null, 1e6f, -700, 850), -300, 700), s.x, 600);
            s.Next(bareCode.assign, bareCode.assigned);
            ValueOutput High(float y) => Do(g, typeof(Mathf), "Floor", -400, y, Times(g, KeptAs(g, "code", -800, y), null, 0.001f, -600, y));
            var rest = Add(g, new ScalarSubtract(), -200, 1300);
            KeptAs(g, "code", -500, 1300).ConnectToValid(rest.minuend);
            Times(g, High(1500), null, 1000, -300, 1500).ConnectToValid(rest.subtrahend);
            s.Place(Sum(g, High(1000), 0.1f, -50, -200, 1000), null, Sum(g, rest.difference, 0.1f, -50, 0, 1300));
            var idle = AskWhether(g, Kept(g, "busy", s.x - 100, 760), s.x, 600);
            s.last.ConnectToValid(idle.enter);
            idle.ifFalse.ConnectToValid(Tell(g, "show", null, s.x + 260, 600).enter);

            var go = Add(g, new CustomEvent { coroutine = true }, -1100, 2200);
            go.name.SetDefaultValue("show");
            s = new Steps(g, go.trigger, -860);
            s.Keeps("busy", true);
            s.Rig(true);
            s.Play();
            s.Wait(ArmTime);
            s.Rig(false);
            s.Keeps("busy", false);
            return SaveGraph("Tentacle for others", g);
        }
    }
}
