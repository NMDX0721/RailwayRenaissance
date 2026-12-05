using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // The things a human hand does. Shared by every human figure; the mice have paws and need their own.
    public enum HandGesture { Auto, Relaxed, Press, Flick, Pinch, Knob, Grip, Squeeze, Palm, Hook, Hold, Rub, Cradle }      // new ones go at the end: the table is saved by value

    // which part of the hand arrives at the thing
    public enum HandContact { IndexTip, Pinch, Grip, Palm }

    // One gesture's shape. Directions are for a RIGHT hand in the "reach frame" (z towards the thing, y up, x outwards);
    // the left hand mirrors x. Curls run 0 (straight) to 1 (closed): thumb, index, middle, ring, little.
    [Serializable]
    public sealed class HandShape
    {
        public HandGesture gesture;
        public float[] curl = { .25f, .2f, .3f, .35f, .4f };
        public float[] closed;                          // the curl at full effort (a trigger squeezed); empty = same as curl
        public Vector3 fingers = new Vector3(0f, 0f, 1f), back = new Vector3(0f, 1f, 0f);
        public HandContact contact = HandContact.Grip;
        public float seconds = .6f;                     // how long a single movement takes, there and back
        public float stroke = .03f;                     // how far it goes on into the thing (metres)
    }

    // The project's shared hand movements. Resources/World/SharedHandGestures.asset overrides the built-in table when it exists.
    [CreateAssetMenu(menuName = "Railway Renaissance/Hand Gestures")]
    public sealed class HandGestureLibrary : ScriptableObject
    {
        public const string ResourcePath = "World/SharedHandGestures";
        public List<HandShape> shapes = Defaults();

        static HandGestureLibrary shared;
        static List<HandShape> builtIn;
        public static HandGestureLibrary Shared
        {
            get
            {
                if (shared == null) shared = Resources.Load<HandGestureLibrary>(ResourcePath) ?? CreateInstance<HandGestureLibrary>();
                return shared;
            }
        }

        public HandShape Get(HandGesture gesture) =>
            shapes.Find(s => s.gesture == gesture) ?? (builtIn ??= Defaults()).Find(s => s.gesture == gesture) ?? shapes.Find(s => s.gesture == HandGesture.Relaxed) ?? new HandShape();     // a saved table older than a gesture: the built-in one

        public static List<HandShape> Defaults()
        {
            HandShape S(HandGesture g, float t, float i, float m, float r, float l, Vector3 fingers, Vector3 back, HandContact contact, float seconds = .6f, float stroke = .03f, float[] closed = null) =>
                new HandShape { gesture = g, curl = new[] { t, i, m, r, l }, closed = closed, fingers = fingers, back = back, contact = contact, seconds = seconds, stroke = stroke };
            return new List<HandShape>
            {
                S(HandGesture.Relaxed, .25f, .2f, .3f, .35f, .4f, new Vector3(-.2f, .25f, 1f), new Vector3(.85f, 1f, 0f), HandContact.Grip),
                // one finger to a button
                S(HandGesture.Press, .75f, 0f, .92f, .95f, 1f, new Vector3(-.38f, .08f, 1f), new Vector3(.95f, .5f, .3f), HandContact.IndexTip, .55f, .025f),
                // thumb and forefinger flicking a toggle
                S(HandGesture.Flick, .35f, .35f, .65f, .75f, .8f, new Vector3(-.1f, -.35f, 1f), new Vector3(.25f, 1f, .2f), HandContact.Pinch, .6f, .035f, new[] { .55f, .55f, .7f, .8f, .85f }),
                // a key or a small knob held between them, palm inwards
                S(HandGesture.Pinch, .5f, .45f, .75f, .85f, .9f, new Vector3(-.15f, -.1f, 1f), new Vector3(1f, .45f, 0f), HandContact.Pinch, .7f, .02f),
                // fingertips round a round knob
                S(HandGesture.Knob, .35f, .4f, .45f, .5f, .6f, new Vector3(-.05f, -.1f, 1f), new Vector3(.35f, 1f, 0f), HandContact.Pinch, .7f, .015f),
                // the whole hand round a lever or a wheel's rim
                S(HandGesture.Grip, .6f, .72f, .8f, .82f, .85f, new Vector3(-.2f, -.25f, 1f), new Vector3(.45f, 1f, .1f), HandContact.Grip, .75f, .05f),
                // forefinger and the rest closing on a catch or a trigger
                S(HandGesture.Squeeze, .3f, .2f, .35f, .4f, .45f, new Vector3(-.15f, -.1f, 1f), new Vector3(1f, .5f, 0f), HandContact.Grip, .7f, .02f, new[] { .75f, .85f, .9f, .92f, .95f }),
                // flat against a door or a seat back
                S(HandGesture.Palm, .15f, .05f, .08f, .1f, .12f, new Vector3(-.2f, 1f, .45f), new Vector3(0f, .35f, -1f), HandContact.Palm, .7f, .09f),
                // fingers hooked behind an edge
                S(HandGesture.Hook, .2f, .65f, .7f, .72f, .75f, new Vector3(-.1f, -.55f, .85f), new Vector3(.15f, .85f, .55f), HandContact.Grip, .7f, .06f),
                // round a cup or a sheet of paper
                S(HandGesture.Hold, .35f, .45f, .5f, .55f, .6f, new Vector3(-.55f, .1f, 1f), new Vector3(1f, .15f, .2f), HandContact.Grip, .9f, 0f),
                // palms together
                S(HandGesture.Rub, .15f, .12f, .15f, .2f, .25f, new Vector3(-.5f, .1f, 1f), new Vector3(1f, .15f, 0f), HandContact.Palm, 1f, 0f),
                // a tablet carried flat on the palm: palm up under its lower edge, fingers spread along the back, thumb over the bezel
                S(HandGesture.Cradle, .45f, .18f, .2f, .24f, .3f, new Vector3(-.85f, .2f, .5f), new Vector3(0f, -1f, .15f), HandContact.Palm, .9f, 0f),      // direction is set by HeldTablet (HoldAligned); this is only the finger curl
            };
        }
    }
}
