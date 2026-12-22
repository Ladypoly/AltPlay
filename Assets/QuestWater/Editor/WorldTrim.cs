using System;
using System.Collections.Generic;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;
using Cache = Unity.VisualScripting.Cache;
using LessThan = Unity.VisualScripting.Less;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Makes each graph cheaper before it is saved, without changing what it does. A graph works a value out anew for every node that asks for it:
    /// one that is asked for three times by something that is itself asked for three times is worked out nine times. And in the app each call of a
    /// Unity function goes through reflection, the dearest thing a graph can do. So here
    /// - plain sums that Unity's Mathf does become nodes of their own, which need no reflection;
    /// - what one step asks for more than once is worked out once before it (a Cache node), and kept for the steps behind it, as far as nothing
    ///   there can have changed it: another variable or shader number of that name set, something moved, a wait or a loop.
    /// </summary>
    public static partial class WorldSetup
    {
        sealed class Trimmer
        {
            const float Stored = 1.5f; // what a Cache node costs, in sums
            readonly FlowGraph g;
            readonly Dictionary<string, int> names = new();
            readonly List<Known> all = new();
            readonly Dictionary<ValueOutput, int> ids = new();
            public int Caches, Sums;

            /// <summary>One value, by how it is worked out: nodes that do the same share one of these. What goes into it always has a lower number.</summary>
            sealed class Known
            {
                public int[] From;     // values it asks for each time
                public float Cost;     // of its own node alone
                public bool Fixed;     // cannot be kept: told by a step already
                public bool Chance;    // nor what is made of it: chance, or something unknown
                public HashSet<string> Reads = new(); // "v:" a variable, "s:" a shader's number, "o:" something of an object, by type
            }

            public Trimmer(FlowGraph graph) => g = graph;

            public void Run()
            {
                Plain();
                for (int i = 0; i < 400 && Once(); i++) Caches++;
                Unused();
            }

            // ---------------------------------------------------------------- nodes

            static bool Steps(IUnit u) => u.controlInputs.Any(c => c.hasValidConnection);
            static bool Pure(IUnit u) => u is not IEventUnit && !Steps(u);
            static ValueOutput Source(ValueInput i) => i.hasValidConnection ? i.connection.source : null;
            static bool Walks(IUnit u) => u is InvokeMember or SetMember or SetVariable or If or Cache;

            static string Called(Member m) => m.targetType.FullName + "." + m.name + "(" + string.Join(",", m.parameterTypes?.Select(t => t.FullName) ?? Array.Empty<string>()) + ")";

            static string Text(IUnit u, ValueInput i)
            {
                if (!u.defaultValues.TryGetValue(i.key, out object v) || v == null) return "-";
                return v is UnityEngine.Object o ? "#" + (o ? o.GetHashCode() : 0) : v.GetType().Name + ":" + (v is float f ? f.ToString("R") : v is Vector3 w ? w.ToString("R") : v.ToString());
            }

            static string Named(ValueInput name, IUnit u) => name.hasValidConnection ? "*" : u.defaultValues.TryGetValue(name.key, out object v) ? v as string ?? "*" : "*";

            int Id(ValueOutput o)
            {
                if (ids.TryGetValue(o, out int id)) return id;
                var u = o.unit;
                var known = new Known { From = Array.Empty<int>() };
                string key = null;
                if (Pure(u))
                {
                    string kind = u switch
                    {
                        InvokeMember m => "call " + Called(m.member),
                        GetMember m => "get " + Called(m.member),
                        GetVariable v => "var " + v.kind,
                        Literal l => "literal " + (l.value is UnityEngine.Object x ? "#" + (x ? x.GetHashCode() : 0) : l.value + " " + l.type),
                        Greater c => "greater " + c.numeric, LessThan c => "less " + c.numeric,
                        ScalarMoveTowards t => "towards " + t.perSecond,
                        ScalarSum or ScalarMultiply or ScalarSubtract or ScalarDivide or ScalarMaximum or ScalarMinimum or ScalarAbsolute or ScalarLerp => u.GetType().Name,
                        GetLocalUserState or IsHeldByMe or HolderId => u.GetType().Name,
                        _ => null,
                    };
                    if (kind != null)
                    {
                        known.From = u.valueInputs.Select(Source).Where(s => s != null).Select(Id).ToArray();
                        foreach (int f in known.From) { known.Reads.UnionWith(all[f].Reads); known.Chance |= all[f].Chance; }
                        known.Cost = u is Literal ? 0.2f : 1;
                        if (u is MemberUnit part)
                        {
                            known.Cost = 4;
                            var type = part.member.targetType;
                            if (type == typeof(UnityEngine.Random)) known.Chance = true;
                            else if (type == typeof(Shader)) known.Reads.Add("s:" + Named(((InvokeMember)u).inputParameters[0], u));
                            else if (!Sums_(type)) known.Reads.Add("o:" + type.Name);
                        }
                        else if (u is GetVariable v) known.Reads.Add("v:" + Named(v.name, u));
                        else if (u is GetLocalUserState or IsHeldByMe or HolderId) { known.Cost = 4; known.Reads.Add("o:Player"); }
                        if (!known.Chance) key = kind + "|" + o.key + "|" + string.Join(",", u.valueInputs.Select(i => Source(i) is { } s ? "=" + Id(s) : Text(u, i)));
                    }
                    // Of any other kind nothing is known: it stays as it is, what it asks for too.
                    else { known.Chance = true; known.From = u.valueInputs.Select(Source).Where(s => s != null).Select(Id).ToArray(); foreach (int f in known.From) known.Reads.UnionWith(all[f].Reads); known.Cost = 2; }
                }
                else known.Fixed = true; // told by a step or an event
                if (key != null && names.TryGetValue(key, out id)) return ids[o] = id;
                all.Add(known);
                if (key != null) names[key] = all.Count - 1;
                return ids[o] = all.Count - 1;
            }

            static bool Sums_(Type t) => t == typeof(Mathf) || t == typeof(Vector3) || t == typeof(Quaternion) || t == typeof(Time) || t == typeof(string) || t == typeof(float) || t == typeof(Color) || t == typeof(RaycastHit);

            // ---------------------------------------------------------------- the way there

            /// <summary>The step that always comes right before this one, with nothing between them.</summary>
            static IUnit Before(IUnit u)
            {
                var ways = u.controlInputs.SelectMany(c => c.validConnections).ToArray();
                if (ways.Length != 1) return null;
                var from = ways[0].source.unit;
                return Walks(from) ? from : null;
            }

            /// <summary>Can this step change a value worked out from these?</summary>
            static bool Changes(IUnit step, HashSet<string> reads)
            {
                switch (step)
                {
                    case If or Cache: return false;
                    case SetVariable v:
                        string name = Named(v.name, v);
                        return reads.Any(r => r == "v:*" || r.StartsWith("v:") && (name == "*" || r == "v:" + name));
                    case InvokeMember m when m.member.targetType == typeof(Shader):
                        string number = Named(m.inputParameters[0], m);
                        return reads.Any(r => r == "s:*" || r.StartsWith("s:") && (number == "*" || r == "s:" + number));
                    case InvokeMember m when Sums_(m.member.targetType) || m.member.targetType == typeof(Physics): return false;
                    case SetMember m when m.member.targetType == typeof(AudioSource) || m.member.targetType == typeof(TrailRenderer) || m.member.targetType == typeof(Light):
                        return reads.Contains("o:" + m.member.targetType.Name);
                    default: // moves something, or worse
                        bool deep = step is MemberUnit part && (part.member.targetType.Namespace is not "UnityEngine" || part.member.targetType == typeof(GameObject));
                        return reads.Any(r => r.StartsWith("o:") || deep && r.StartsWith("v:"));
                }
            }

            /// <summary>How often a step asks for each value, with all that those ask for.</summary>
            Dictionary<int, int> Asked(IUnit u)
            {
                var asked = new SortedDictionary<int, int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));
                void One(int id, int times) => asked[id] = Math.Min(asked.TryGetValue(id, out int was) ? was + times : times, 1000000);
                foreach (var s in u.valueInputs.Select(Source).Where(s => s != null)) One(Id(s), 1);
                var done = new Dictionary<int, int>();
                while (asked.Count > 0)
                {
                    var (id, times) = asked.First(); // the highest number: all that ask for it have been
                    asked.Remove(id);
                    done[id] = times;
                    foreach (int f in all[id].From) One(f, times);
                }
                return done;
            }

            /// <summary>Finds what is best worked out only once, and does that. False: nothing left that is worth it.</summary>
            bool Once()
            {
                ids.Clear(); names.Clear(); all.Clear();
                var steps = g.units.Where(u => Walks(u) && Steps(u)).Cast<IUnit>().ToArray();
                var asks = steps.ToDictionary(u => u, Asked);
                var whole = new float[all.Count]; // what it costs with all it asks for
                for (int i = 0; i < whole.Length; i++) whole[i] = all[i].Cost + all[i].From.Sum(f => whole[f]);
                var before = steps.ToDictionary(u => u, Before);
                // For each value: the steps that ask for it, gathered at the first of them.
                var best = (gain: 1f, id: -1, at: (IUnit)null, users: (List<IUnit>)null);
                var groups = new Dictionary<(int, IUnit), List<IUnit>>();
                foreach (var u in steps)
                    foreach (int id in asks[u].Keys)
                    {
                        if (all[id].Fixed || all[id].Chance || whole[id] < 1) continue;
                        var first = u;
                        for (var b = before[u]; b != null && asks.ContainsKey(b) && !Changes(b, all[id].Reads); b = before[b]) if (asks[b].ContainsKey(id)) first = b;
                        if (!groups.TryGetValue((id, first), out var users)) groups[(id, first)] = users = new List<IUnit>();
                        users.Add(u);
                    }
                foreach (var (at, users) in groups.OrderBy(p => p.Key.Item1))
                {
                    if (at.Item2.controlInputs.Count(c => c.hasValidConnection) != 1) continue;
                    float gain = (users.Sum(u => asks[u][at.Item1]) - 1) * (whole[at.Item1] - 0.3f) - Stored;
                    if (gain > best.gain) best = (gain, at.Item1, at.Item2, users);
                }
                if (best.id < 0) return false;

                // The step in between: all that led to the first one leads there now.
                var first_ = best.at;
                var into = first_.controlInputs.First(c => c.hasValidConnection);
                var kept = Add(g, new Cache(), first_.position.x - 130, first_.position.y - 90);
                foreach (var way in into.validConnections.Select(c => c.source).ToArray()) way.ConnectToValid(kept.enter);
                kept.exit.ConnectToValid(into);
                ValueOutput origin = null;
                var copies = new Dictionary<ValueOutput, ValueOutput>();
                var holds = new Dictionary<int, bool> { [best.id] = true };
                bool Holds(int id) => holds.TryGetValue(id, out bool yes) ? yes : holds[id] = all[id].From.Any(Holds);
                ValueOutput Now(ValueOutput s)
                {
                    int id = Id(s);
                    if (id == best.id) { origin ??= s; return kept.output; }
                    if (!Holds(id)) return s;
                    if (copies.TryGetValue(s, out var copy)) return copy;
                    // Others may ask the node itself, at a time when nothing is kept yet: these here get their own.
                    var unit = (Unit)s.unit;
                    var twin = unit.CloneViaFakeSerialization();
                    twin.guid = Guid.NewGuid();
                    twin.position = unit.position + new Vector2(20, 20);
                    g.units.Add(twin);
                    foreach (var o in unit.valueOutputs) copies[o] = twin.valueOutputs[o.key];
                    foreach (var i in unit.valueInputs) if (Source(i) is { } from) Now(from).ConnectToValid(twin.valueInputs[i.key]);
                    return copies[s];
                }
                foreach (var u in best.users)
                    foreach (var i in u.valueInputs.ToArray())
                        if (Source(i) is { } s && Now(s) is var n && n != s) { i.Disconnect(); n.ConnectToValid(i); }
                origin.ConnectToValid(kept.input);
                Unused();
                return true;
            }

            void Unused()
            {
                for (bool more = true; more;)
                {
                    more = false;
                    foreach (var u in g.units.Where(u => u is not IEventUnit && u is MemberUnit or GetVariable or Literal or ScalarSum or ScalarMultiply or ScalarSubtract or ScalarDivide or ScalarMaximum or ScalarMinimum or ScalarAbsolute or ScalarLerp or ScalarMoveTowards or Greater or LessThan).ToArray())
                    {
                        if (u.controlInputs.Any(c => c.hasAnyConnection) || u.valueOutputs.Any(o => o.hasAnyConnection)) continue;
                        g.units.Remove(u);
                        more = true;
                    }
                }
            }

            // ---------------------------------------------------------------- sums

            void Plain()
            {
                foreach (var m in g.units.OfType<InvokeMember>().Where(m => m.member.targetType == typeof(Mathf) && !Steps(m)).ToArray())
                {
                    var types = m.member.methodInfo.GetParameters().Select(p => p.ParameterType).ToArray();
                    if (types.Any(t => t != typeof(float)) || m.result == null) continue;
                    float x = m.position.x, y = m.position.y;
                    void Set(ValueInput to, int n)
                    {
                        var from = m.inputParameters[n];
                        if (Source(from) is { } s) s.ConnectToValid(to);
                        else Number(to, m.defaultValues.TryGetValue(from.key, out object v) && v != null ? Convert.ToSingle(v) : 0f);
                    }
                    // Greatest and least forget a number written into them when the graph is saved: it gets a node.
                    void Number(ValueInput to, float f)
                    {
                        if (to.unit is ScalarMaximum or ScalarMinimum) Add(g, new Literal(typeof(float), f), x - 120, y + 60).output.ConnectToValid(to);
                        else to.SetDefaultValue(f);
                    }
                    ValueOutput Two(bool most, Action<ValueInput> a, Action<ValueInput> b, float aside)
                    {
                        if (most) { var u = Add(g, new ScalarMaximum(), x + aside, y); a(u.multiInputs[0]); b(u.multiInputs[1]); return u.maximum; }
                        var l = Add(g, new ScalarMinimum(), x + aside, y); a(l.multiInputs[0]); b(l.multiInputs[1]); return l.minimum;
                    }
                    ValueOutput now = null;
                    switch (m.member.name)
                    {
                        case "Max" when types.Length == 2: now = Two(true, i => Set(i, 0), i => Set(i, 1), 0); break;
                        case "Min" when types.Length == 2: now = Two(false, i => Set(i, 0), i => Set(i, 1), 0); break;
                        case "Clamp": { var low = Two(true, i => Set(i, 0), i => Set(i, 1), 0); now = Two(false, i => low.ConnectToValid(i), i => Set(i, 2), 70); break; }
                        case "Clamp01": { var low = Two(true, i => Set(i, 0), i => Number(i, 0), 0); now = Two(false, i => low.ConnectToValid(i), i => Number(i, 1), 70); break; }
                        case "Abs": { var u = Add(g, new ScalarAbsolute(), x, y); Set(u.input, 0); now = u.output; break; }
                        case "Lerp": { var u = Add(g, new ScalarLerp(), x, y); Set(u.a, 0); Set(u.b, 1); Set(u.t, 2); now = u.interpolation; break; }
                        case "MoveTowards": { var u = Add(g, new ScalarMoveTowards(), x, y); Set(u.current, 0); Set(u.target, 1); Set(u.maxDelta, 2); now = u.result; break; }
                    }
                    if (now == null) continue;
                    foreach (var to in m.result.validConnections.Select(c => c.destination).ToArray()) { to.Disconnect(); now.ConnectToValid(to); }
                    g.units.Remove(m);
                    Sums++;
                }
            }
        }

        static readonly List<string> Trimmed = new();

        static void Trim(string name, FlowGraph g)
        {
            var t = new Trimmer(g);
            int was = g.units.Count;
            t.Run();
            if (t.Caches + t.Sums > 0) Trimmed.Add($"{name}: {was} nodes, now {g.units.Count}, {t.Caches} kept, {t.Sums} sums");
            UnityEditor.SessionState.SetString("qw_trimmed", string.Join("\n", Trimmed));
        }
    }
}
