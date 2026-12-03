using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Several things can answer at once (action prompts, the fittings' card, the cab's action card, name tags). Where they sit close
    // together only one speaks: every prompt reports in once a frame, the one nearest the pointer wins, and any other within its room
    // keeps quiet. Prompts far apart are left alone. The winner is read one frame late, so the order scripts run in does not matter.
    public static class PromptFocus
    {
        const float Room = 460f;      // pixels at 1080p: closer than this two cards would cover each other
        const float Keep = 40f;       // the one already speaking keeps the floor against near ties
        const float Pick = 64f;       // a pointer put right on a prompt chooses it, wherever it is in the view
        static object holder; static int heldFrame = -10;

        // call every frame while something is being dragged: until it is let go nothing else takes the aim or the press
        public static void Grip(object owner) { holder = owner; heldFrame = Time.frameCount; }
        public static bool Busy => Application.isPlaying && Time.frameCount - heldFrame <= 1;
        public static bool Taken(object owner) => Busy && !ReferenceEquals(holder, owner);
        // for keys: only the prompt that leads answers, so one press never works two things
        public static bool Leads(object owner) { Turn(); return winner == null || winner == owner; }
        static int frame = -1;
        static object winner, next;
        static Vector2 winnerAt, nextAt;
        static float best;

        static void Turn()
        {
            if (frame == Time.frameCount) return;
            bool fresh = Time.frameCount == frame + 1;
            winner = fresh ? next : null; winnerAt = nextAt; next = null; best = float.MaxValue; frame = Time.frameCount;
        }

        static float Scale => Mathf.Max(.5f, Screen.height / 1080f);

        // for what only informs (name tags): true while something that can be done speaks nearby. It never takes the floor itself,
        // or the thing it names could not be used.
        public static bool Crowded(Vector2 at)
        {
            if (!Application.isPlaying) return false;
            Turn();
            return winner != null && Vector2.Distance(at, winnerAt) < Room * Scale;
        }

        // The lead goes to whatever is nearest the middle of the view.
        // at: the prompt's anchor in screen pixels. engaged: being handled right now. bias: handicap for prompts that only inform.
        // True when this prompt should keep quiet (and not take input).
        public static bool Yields(object owner, Vector2 at, bool engaged = false, float bias = 0f)
        {
            if (!Application.isPlaying) return false;
            Turn();
            if (Taken(owner)) return true;
            float k = Scale;
            bool onIt = Vector2.Distance(AimInput.Position, at) < Pick * k;
            float score = (onIt ? Vector2.Distance(AimInput.Position, at) / k - 5000f : Vector2.Distance(AimInput.Centre, at) / k) + bias - (owner == winner ? Keep : 0f) - (engaged ? 100000f : 0f);
            if (score < best) { best = score; next = owner; nextAt = at; }
            return winner != null && winner != owner && !engaged && Vector2.Distance(at, winnerAt) < Room * k;
        }
    }
}
