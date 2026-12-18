using RailwayRenaissance.UI.Tablet;
using RailwayRenaissance.World;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Directional weather is sampled infrequently. The solver handles gusts
    // and spring response separately, including crossings into shelter.
    [DefaultExecutionOrder(-40), RequireComponent(typeof(CharacterSpringBone))]
    public sealed class XingningWind : MonoBehaviour
    {
        public enum Exposure { Automatic, Outdoors, Indoors }
        public Exposure exposure;
        [SerializeField] LayerMask shelter = Physics.DefaultRaycastLayers;
        CharacterSpringBone springs;
        Transform head;
        Vector3 wind, target, current;
        float nextProbe, nextWeather;
        readonly RaycastHit[] hits = new RaycastHit[12];

        void Start()
        {
            springs = GetComponent<CharacterSpringBone>();
            head = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        }

        static Vector3 Weather()
        {
            var reading = TabletWeather.Now;
            // Wind names specify where it comes from. North is world -Z.
            float angle = reading.WindDirection switch
            {
                "东北" => 45, "东" => 90, "东南" => 135, "南" => 180,
                "西南" => 225, "西" => 270, "西北" => 315, _ => 0
            };
            return Quaternion.Euler(0,-angle,0)*Vector3.forward*Mathf.Min(reading.WindMs,7f);
        }

        bool Blocked(Vector3 origin, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(origin,direction,hits,distance,shelter,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
                if (!hits[i].collider.transform.IsChildOf(transform)) return true;
            return false;
        }

        public float ShelterFactor(Vector3 origin, Vector3 incoming)
        {
            bool covered = Blocked(origin,Vector3.up,12f);
            bool wall = Blocked(origin,-incoming.normalized,5f);
            if (covered && wall) return 0;
            if (covered) return .24f;
            return wall ? .32f : 1f;
        }

        void LateUpdate()
        {
            if (Time.time>=nextProbe)
            {
                nextProbe = Time.time+.2f;
                var corridor = CorridorAtmosphereController.Current;
                bool outside = exposure==Exposure.Outdoors ||
                    (exposure==Exposure.Automatic && corridor && corridor.gameObject.scene==gameObject.scene);
                if (outside && Time.time>=nextWeather)
                {
                    nextWeather = Time.time+10f;
                    wind = Weather();
                }
                target = outside ? wind*ShelterFactor(head.position,wind) : Vector3.zero;
            }
            current = Vector3.Lerp(current,target,1-Mathf.Exp(-3.8f*Time.deltaTime));
            springs.SetEnvironmentWind(current);
        }

        void OnDisable()
        {
            if (springs) springs.SetEnvironmentWind(Vector3.zero);
            current = target = Vector3.zero;
            nextProbe = nextWeather = 0;
        }
    }
}
