using System;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    public sealed class PawSet : ScriptableObject
    {
        [Serializable]
        public struct OriginalArm
        {
            public Mesh mesh;
            public float upper, forearm, tip;
        }

        public Mesh left, right, arm;
        public Material material;
        public float forearm = .025f, radius = .01f;
        public OriginalArm originalLeft, originalRight;
    }
}
