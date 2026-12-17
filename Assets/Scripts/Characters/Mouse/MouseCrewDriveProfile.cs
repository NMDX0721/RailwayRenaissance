
using System;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    /// <summary>Only for an explicitly selected alternate third-person mouse.
    /// The shared mouse clearance, traversal ceilings and save data are unchanged.</summary>
    [Serializable]
    public struct MouseCrewDriveProfile
    {
        [Range(.40f,.54f)] public float walk;
        [Range(.90f,1.08f)] public float sprint;
        [Range(2.6f,7.0f)] public float acceleration;
        [Range(5.5f,10f)] public float braking;
        [Range(2f,2.26f)] public float jumpLaunch;

        public bool IsSet => walk >= .4f && sprint >= .9f && acceleration >= 2.6f &&
            braking >= 5.5f && jumpLaunch >= 2f;

        MouseCrewDriveProfile(float walk, float sprint, float acceleration, float braking, float jumpLaunch)
        {
            this.walk=walk; this.sprint=sprint; this.acceleration=acceleration;
            this.braking=braking; this.jumpLaunch=jumpLaunch;
        }

        // Starting values mirror their work and habits, not kilograms or stature.
        public static MouseCrewDriveProfile For(MouseCrewLook look) => look switch
        {
            MouseCrewLook.Zisu    => new(.46f,.95f,4.75f,8.2f,2.04f),
            MouseCrewLook.Xiaosui => new(.48f,1.02f,5.55f,8.8f,2.20f),
            MouseCrewLook.Shitou  => new(.45f,.90f,3.25f,6.5f,2.00f),
            MouseCrewLook.Doubao  => new(.46f,.97f,6.35f,9.5f,2.10f),
            _ => new(.45f,.90f,4.5f,8f,2f)
        };
    }
}

