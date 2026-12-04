using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // The two arms and hands of any human figure: found through its Humanoid avatar when it has one, otherwise by the usual bone
    // names (LeftArm, LeftForeArm, LeftHand, LeftHandIndex1 ...). All posing is measured from the figure itself, so it fits any size.
    public sealed class HandRig
    {
        public sealed class Arm
        {
            public int side;                                    // +1 right, -1 left
            public Transform upper, fore, wrist;
            public readonly Transform[][] fingers = new Transform[5][];      // thumb, index, middle, ring, little
            internal readonly List<(Transform bone, Quaternion rest)> rest = new List<(Transform, Quaternion)>();
            public float Length => Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, wrist.position);
        }

        public Arm Left { get; private set; }
        public Arm Right { get; private set; }
        public Arm Side(int side) => side > 0 ? Right : Left;

        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        public static HandRig Bind(GameObject figure)
        {
            if (figure == null) return null;
            var animator = figure.GetComponentInChildren<Animator>(true);
            var names = new Dictionary<string, Transform>();
            foreach (var t in figure.GetComponentsInChildren<Transform>(true))
            {
                int colon = t.name.LastIndexOf(':'); var short_ = colon >= 0 ? t.name.Substring(colon + 1) : t.name;
                if (!names.ContainsKey(short_)) names[short_] = t;
            }
            var left = Take(animator, names, -1); var right = Take(animator, names, 1);
            return left == null || right == null ? null : new HandRig { Left = left, Right = right };
        }

        static Arm Take(Animator animator, Dictionary<string, Transform> names, int side)
        {
            bool human = animator != null && animator.avatar != null && animator.isHuman;
            string s = side > 0 ? "Right" : "Left";
            Transform Find(HumanBodyBones bone, params string[] tries)
            {
                if (human) { var t = animator.GetBoneTransform(bone); if (t != null) return t; }
                foreach (var n in tries) if (names.TryGetValue(s + n, out var found)) return found;
                return null;
            }
            var arm = new Arm
            {
                side = side,
                upper = Find(side > 0 ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm, "Arm", "UpperArm"),
                fore = Find(side > 0 ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm, "ForeArm", "LowerArm"),
                wrist = Find(side > 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand, "Hand"),
            };
            if (arm.upper == null || arm.fore == null || arm.wrist == null) return null;
            var first = side > 0
                ? new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal }
                : new[] { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal };
            for (int f = 0; f < 5; f++)
            {
                var root = human ? animator.GetBoneTransform(first[f]) : null;
                if (root == null)
                    foreach (Transform child in arm.wrist)
                        if (child.name.Contains(FingerNames[f]) || f == 4 && child.name.Contains("Little")) { root = child; break; }
                var chain = new List<Transform>();
                for (var t = root; t != null && chain.Count < 3; t = t.childCount > 0 ? t.GetChild(0) : null) chain.Add(t);
                arm.fingers[f] = chain.ToArray();
            }
            if (arm.fingers[1].Length == 0 || arm.fingers[4].Length == 0) return null;
            foreach (var t in arm.upper.GetComponentsInChildren<Transform>(true)) arm.rest.Add((t, t.localRotation));
            return arm;
        }

        // back to the pose the figure was bound in
        public void Restore(Arm arm) { foreach (var (bone, rotation) in arm.rest) if (bone != null) bone.localRotation = rotation; }

        // Set shoulder, elbow and wrist so the wrist comes to `wrist`, turn the hand so the fingers point along `fingers` with the
        // back of the hand towards `back`, then close the fingers. `elbowHint` says which way the elbow sticks out.
        public void Pose(Arm h, Vector3 wrist, Vector3 fingers, Vector3 back, float[] curl, Vector3 elbowHint)
        {
            Restore(h);
            Vector3 shoulder = h.upper.position;
            float a = Vector3.Distance(h.upper.position, h.fore.position), b = Vector3.Distance(h.fore.position, h.wrist.position);
            var line = wrist - shoulder; float length = Mathf.Clamp(line.magnitude, Mathf.Abs(a - b) + .02f, a + b - .004f); line.Normalize();
            wrist = shoulder + line * length;
            var hint = Vector3.ProjectOnPlane(elbowHint, line).normalized;
            float along = (a * a - b * b + length * length) / (2f * length);
            var elbow = shoulder + line * along + hint * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            h.upper.rotation = Quaternion.FromToRotation(h.fore.position - h.upper.position, elbow - h.upper.position) * h.upper.rotation;
            h.fore.rotation = Quaternion.FromToRotation(h.wrist.position - h.fore.position, wrist - h.fore.position) * h.fore.rotation;

            Transform index = h.fingers[1][0], little = h.fingers[4][0];
            Vector3 toIndex = index.position - h.wrist.position, toLittle = little.position - h.wrist.position;
            var points = (toIndex + toLittle).normalized;
            var upside = Vector3.Cross(toIndex, toLittle).normalized * h.side;
            h.wrist.rotation = Quaternion.LookRotation(fingers.normalized, back.normalized) * Quaternion.Inverse(Quaternion.LookRotation(points, upside)) * h.wrist.rotation;

            // the fingers close about the line of the knuckles, towards the palm
            var knuckles = (little.position - index.position).normalized;
            var palm = -Vector3.Cross(index.position - h.wrist.position, little.position - h.wrist.position).normalized * h.side;
            float way = Mathf.Sign(Vector3.Dot(Vector3.Cross(knuckles, (index.position - h.wrist.position).normalized), palm));
            for (int f = 1; f < 5; f++)
                for (int j = 0; j < h.fingers[f].Length; j++)
                {
                    var joint = h.fingers[f][j];
                    var axis = (little.position - index.position).normalized;
                    joint.rotation = Quaternion.AngleAxis(way * curl[f] * (j == 0 ? 68f : j == 1 ? 82f : 55f), axis) * joint.rotation;
                }
            var thumb = h.fingers[0];
            for (int j = 0; j < thumb.Length; j++)
            {
                var joint = thumb[j]; var tip = j + 1 < thumb.Length ? thumb[j + 1].position : joint.position + (joint.position - thumb[Mathf.Max(0, j - 1)].position);
                var towards = h.fingers[1][Mathf.Min(1, h.fingers[1].Length - 1)].position + palm * .012f - joint.position;
                var axis = Vector3.Cross(tip - joint.position, towards).normalized;
                joint.rotation = Quaternion.AngleAxis(curl[0] * (j == 0 ? 20f : j == 1 ? 30f : 40f), axis) * joint.rotation;
            }
        }

        static Vector3 Tip(Transform[] chain) =>
            chain.Length < 2 ? chain[chain.Length - 1].position : chain[chain.Length - 1].position + (chain[chain.Length - 1].position - chain[chain.Length - 2].position) * .8f;

        // where the given part of the posed hand is
        public Vector3 Contact(Arm h, HandContact kind)
        {
            var palm = -Vector3.Cross(h.fingers[1][0].position - h.wrist.position, h.fingers[4][0].position - h.wrist.position).normalized * h.side;
            var middle = h.fingers[2].Length > 0 ? h.fingers[2] : h.fingers[1];
            switch (kind)
            {
                case HandContact.IndexTip: return Tip(h.fingers[1]);
                case HandContact.Pinch: return h.fingers[0].Length > 0 ? (Tip(h.fingers[0]) + Tip(h.fingers[1])) * .5f : Tip(h.fingers[1]);
                case HandContact.Palm: return Vector3.Lerp(h.wrist.position, middle[0].position, .75f) + palm * .016f;
                default: return middle[0].position + palm * .028f;
            }
        }
    }
}
