using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Hologram-card switch for the ceiling light strips (both passenger circuits together).
    public sealed class SaloonCeilingSwitch : MonoBehaviour
    {
        public CabInteriorLighting lighting;
        public void Toggle()
        {
            if (lighting == null) lighting = FindAnyObjectByType<CabInteriorLighting>();
            if (lighting == null) return;
            bool on = lighting.PassengerZoneOn(0) || lighting.PassengerZoneOn(1);
            lighting.SetPassengerZone(0, !on); lighting.SetPassengerZone(1, !on);
        }
    }
}
