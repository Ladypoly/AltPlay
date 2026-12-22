using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>What nobody uses rests: most of the toys lie about most of the time, and a graph that runs in every frame costs the same then.</summary>
    public static partial class WorldSetup
    {
        /// <summary>
        /// Goes on in every frame while "much" is above a half, else only every so many seconds; that often it also looks at "much" again.
        /// What it found is kept in the variable of this name, for other parts of the graph.
        /// </summary>
        static ControlOutput Lazy(FlowGraph g, string name, ControlOutput frame, float seconds, ValueOutput much, float x, float y)
        {
            var clock = Add(g, new Cooldown(), x, y);
            clock.duration.SetDefaultValue(seconds);
            frame.ConnectToValid(clock.enter);
            var look = Keep(g, name, much, x + 200, y - 150);
            clock.exitReady.ConnectToValid(look.assign);
            var awake = Ask(g, KeptAs(g, name, x + 100, y + 250), true, 0.5f, x + 300, y + 100);
            clock.exitNotReady.ConnectToValid(awake.enter);
            var both = Add(g, new Sequence { outputCount = 1 }, x + 500, y);
            look.assigned.ConnectToValid(both.enter);
            awake.ifTrue.ConnectToValid(both.enter);
            return both.multiOutputs[0];
        }

        /// <summary>Goes on only when this has moved since it last did. of: another thing than the graph's own.</summary>
        static ControlOutput Moved(FlowGraph g, ControlOutput frame, float x, float y, string of = null)
        {
            var moved = AskWhether(g, Of(g, typeof(Transform), "hasChanged", x - 200, y + 200, of == null ? null : Kept(g, of, x - 400, y + 200)), x, y);
            frame.ConnectToValid(moved.enter);
            var seen = Add(g, new SetMember(new Member(typeof(Transform), "hasChanged")), x + 200, y);
            if (of != null) Kept(g, of, x + 50, y + 200).ConnectToValid(seen.target);
            seen.valueInputs[seen.input.key].SetDefaultValue(false);
            moved.ifTrue.ConnectToValid(seen.assign);
            return seen.assigned;
        }

        /// <summary>Above a half when a is above than. Only to ask for: it may be any number.</summary>
        static ValueOutput Beyond(FlowGraph g, ValueOutput a, float than, float x, float y, float sharp = 1000) => Sum(g, a, sharp, 0.5f - sharp * than, x, y);
        /// <summary>Above a half when this player is no further than that from a place.</summary>
        static ValueOutput Within(FlowGraph g, ValueOutput place, float metres, float x, float y) =>
            Sum(g, Do(g, typeof(Vector3), "Distance", x - 150, y, Add(g, new GetLocalUserState(), x - 350, y).userPosition, place), -1000, 0.5f + 1000 * metres, x, y);
        static ValueOutput Most(FlowGraph g, float x, float y, params ValueOutput[] of)
        {
            var all = of[0];
            for (int i = 1; i < of.Length; i++) all = Do(g, typeof(Mathf), "Max", x + 60 * i, y, all, of[i]);
            return all;
        }
    }
}
