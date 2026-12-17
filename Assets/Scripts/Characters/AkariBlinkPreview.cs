using System;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Independent of the Animator and physics. Seconds, not a frame count.
    public sealed class AkariBlinkTiming
    {
        public const double Closing = .083;
        public const double Hold = .030;
        public const double Opening = .127;
        public const double RightDelay = .006;
        public const double Span = Closing + Hold + Opening + RightDelay;
        readonly System.Random random;
        double t, start;
        bool peak, nextIsSecond;
        Vector2 result;
        public int Completed { get; private set; }
        public double FirstBlink => start;
        public AkariBlinkTiming(int seed, double firstBlink = -1.0)
        {
            random = new System.Random(seed);
            start = firstBlink >= 0.0 ? firstBlink : 1.85 + 2.4*random.NextDouble();
        }
        static double Smooth(double a)
        {
            a = Math.Max(0d, Math.Min(1d, a));
            return a*a*(3d - 2d*a);
        }
        public static float Level(double phase)
        {
            if (phase<=0.0 || phase>=Closing+Hold+Opening) return 0f;
            if (phase<Closing) return (float)Smooth(phase / Closing);
            if (phase<=Closing+Hold) return 1f;
            return (float)(1d-Smooth((phase-Closing-Hold)/Opening));
        }

        public Vector2 Step(double deltaSeconds)
        {
            if (deltaSeconds<=0 || double.IsNaN(deltaSeconds)) return result;
            t += Math.Min(.333,deltaSeconds);
            double phase=t-start;
            if (!peak && phase>=Closing)
            {
                // If a sparse frame steps across full closure, show one matched closed pose.
                // Latch once per blink; jitter cannot leave one eye permanently part-open.
                peak=true;
                result=Vector2.one;
            }
            else
            {
                // The pair meet together. A slight opening offset prevents a mechanical snap,
                // but is suppressed when the display is slower than 20 frames/s.
                double delay=deltaSeconds>1d/20d || phase<Closing+Hold ? 0d : RightDelay;
                result=new Vector2(Level(phase),Level(phase-delay));
            }
            if (phase>=Span)
            {
                ++Completed;
                if (!nextIsSecond && random.NextDouble() < .081)
                {
                    start += Span + .16 + .10*random.NextDouble();
                    nextIsSecond=true;
                }
                else
                {
                    start += Span + 2.2 + 3.25*random.NextDouble();
                    nextIsSecond=false;
                }
                peak=false;
            }
            return result;
        }

    }

    [DisallowMultipleComponent]
    public sealed class AkariBlinkPreview : MonoBehaviour
    {
        static readonly int Patches=Shader.PropertyToID("_AkariLidPatches");
        static readonly int Amount=Shader.PropertyToID("_AkariBlinkLR");
        static readonly int BaseMap=Shader.PropertyToID("_BaseMap");
        SkinnedMeshRenderer skin;
        Material original, owned;
        static int seedSerial;
        MaterialPropertyBlock block;
        Texture2D foreheadTexture;
        AkariBlinkTiming timing;
        Vector2 last;
        bool manual;

        public static AkariBlinkPreview Install(SkinnedMeshRenderer skin, Shader shader, Texture2D patches, Texture2D forehead=null)
        {
            if (!skin || !shader || !shader.isSupported || !patches) return null;
            var source=skin.sharedMaterial;
            if (!source || source.shader.name!="RailwayRenaissance/AnimeToon" ||
                !skin.sharedMesh || skin.sharedMesh.vertexCount!=183681 ||
                !(source.GetTexture(BaseMap) is Texture2D baseMap) ||
                baseMap.width!=4096 || baseMap.height!=4096) return null;
            var blink=skin.gameObject.AddComponent<AkariBlinkPreview>();
            blink.skin=skin;
            blink.original=source;
            blink.owned=new Material(shader);
            blink.owned.CopyPropertiesFromMaterial(source);
            blink.owned.name="Akari R6 · inspection eyelids";
            blink.owned.SetTexture(Patches,patches);
            blink.foreheadTexture=forehead;
            blink.owned.SetVector(Amount,Vector4.zero);
            blink.owned.hideFlags=HideFlags.DontSave;
            blink.block=new MaterialPropertyBlock();
            blink.timing=new AkariBlinkTiming(System.Environment.TickCount^unchecked(++seedSerial*2027));
            blink.last=Vector2.zero;
            skin.sharedMaterial=blink.owned;
            if(forehead)blink.SetForeheadStrength(.82f);
            return blink;
        }
        void Apply(Vector2 closure)
        {
            if (!skin || !owned || block==null || last.Equals(closure)) return;
            last=closure;
            skin.GetPropertyBlock(block);
            block.SetVector(Amount,new Vector4(closure.x,closure.y,0f,0f));
            skin.SetPropertyBlock(block);
        }
        public bool ForeheadReady => foreheadTexture != null;
        public void SetForeheadStrength(float strength)
        {
            if (!skin || !foreheadTexture) return;
            skin.GetPropertyBlock(block);
            block.SetTexture("_AkariForeheadMask",foreheadTexture);
            block.SetFloat("_AkariForeheadStrength",strength);
            skin.SetPropertyBlock(block);
        }
        public Vector2 CurrentClosure => last;
        void Update() { if (!manual && timing!=null && Time.deltaTime>0f) Apply(timing.Step(Time.deltaTime)); }
        // Runtime inspection only; does not touch the animator or serialise any pose.
        public void Sample(float left, float right)
        {
            manual=true;
            Apply(new Vector2(Mathf.Clamp01(left),Mathf.Clamp01(right)));
        }
        public void Resume() { manual=false;Apply(Vector2.zero); }
        public void RestartClock(int seed, float initialDelay)
        { timing=new AkariBlinkTiming(seed,initialDelay);Resume(); }
        void OnDisable() { Apply(Vector2.zero); }
        void OnDestroy()
        {
            if (skin && owned && skin.sharedMaterial==owned) skin.sharedMaterial=original;
            if (owned) Destroy(owned);
        }
    }
}





