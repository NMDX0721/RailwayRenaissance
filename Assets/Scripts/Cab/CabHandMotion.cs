using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Something a hand moves: while its prompt is being worked the object goes with it (amount 0..1 of the movement asked for);
    // letting go early leaves it to spring back, finishing leaves it to carry on to the end.
    public interface IHandDriven
    {
        void Hand(float amount, bool lastStep);
        void Free(bool done);
    }

    // Something that stays wherever the hand leaves it: a tap, a sliding door, a blind.
    public interface IHandDial
    {
        float Level { get; }
        void Turn(float level);
        void Settle();                       // let go
        Vector2 Travel(Camera cam);          // how the grabbed part moves on screen from 0 to 1, in pixels at 1080p; zero = drag upwards
    }

    // a dial worked by circling it, clockwise towards 1
    public interface IHandRotary : IHandDial { float Sweep { get; } }    // degrees of circling from 0 to 1

    // marks a part that is worked by hand, so the older card-and-key interaction leaves it alone
    public sealed class CabWorkedByHand : MonoBehaviour { }

    // A damped spring between two stops. A part that runs into a stop with some speed knocks against it and bounces.
    public struct Spring
    {
        public float value, velocity;

        public Spring(float at) { value = at; velocity = 0f; }

        public bool Resting(float goal) => value == goal && velocity == 0f;

        // returns the speed it struck a stop with during this step, 0 if it did not
        public float Step(float goal, float stiffness, float damping, float dt, float low = float.MinValue, float high = float.MaxValue, float bounce = .3f)
        {
            if (Resting(goal)) return 0f;
            float struck = 0f, span = Mathf.Max(1e-4f, Mathf.Abs(goal - value));
            for (float left = Mathf.Min(dt, .1f); left > 0f; left -= .008f)
            {
                float h = Mathf.Min(left, .008f);
                velocity += ((goal - value) * stiffness - velocity * damping) * h; value += velocity * h;
                if (value > high || value < low)
                {
                    value = Mathf.Clamp(value, low, high);
                    struck = Mathf.Max(struck, Mathf.Abs(velocity)); velocity = -velocity * bounce;
                }
            }
            float near = Mathf.Min(.002f, span * .05f + 1e-4f);
            if (Mathf.Abs(goal - value) < near && Mathf.Abs(velocity) < near * 12f) { value = goal; velocity = 0f; }
            return struck;
        }
    }
}
