using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // One seat's gooseneck reading lamp: the hologram card on it toggles just this lamp (the L key / light mode still drive all of them).
    public sealed class SaloonReadingLamp : MonoBehaviour
    {
        public SaloonReadingLights owner; public int index;
        public void Toggle() { if (owner != null) owner.Toggle(index); }
    }
}
