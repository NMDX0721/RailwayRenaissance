using UnityEngine;

namespace RailwayRenaissance.Characters
{
    [DefaultExecutionOrder(-100)]
    public sealed class XingningFace : MonoBehaviour
    {
        public enum Emotion { Normal, Excited, Curious, Serious, Worried }
        [SerializeField] SkinnedMeshRenderer body;
        [SerializeField] Emotion emotion;
        public bool autoBlink = true;
        float nextBlink, blinkStart;
        int blink, smile, focus, surprise, concern, frown, speak;
        Animator animator;
        [SerializeField] SkinnedMeshRenderer lips;
        [SerializeField] SkinnedMeshRenderer bottoms;
        int bottomsSeated;
        int lipSmile, lipFrown, lipSpeak, lipRound, joy, question, grin, lipGrin;


        static readonly int Warmth = Shader.PropertyToID("_CheekWarmth");
        static readonly int Gaze = Shader.PropertyToID("_XNGaze");
        static readonly int EyeStretch = Shader.PropertyToID("_XNEyeStretch");
        Vector2 gaze, gazeSpeed;
        Vector2? attention;
        public Vector2 GazeMillimetres => gaze;
        // Portrait coordinates, positive to the viewer's right and up.
        public void SetGaze(Vector2 direction) => attention = Vector2.ClampMagnitude(direction,1);
        public void ResumeActionGaze() => attention = null;
        MaterialPropertyBlock tint;
        // x excitement, y curiosity, z concentration, w concern.
        Vector4 eyes, mouth, gesture;
        Vector4 eyeVelocity, mouthVelocity, gestureVelocity;
        float speech, speechSpeed;
        public Vector4 Gesture => gesture;
        bool explicitEmotion;
        static readonly int Wave = Animator.StringToHash("Wave");
        static readonly int Run = Animator.StringToHash("Run");
        static readonly int Inspect = Animator.StringToHash("Inspect");

        static Vector4 Target(Emotion e) => e switch
        {
            Emotion.Excited => new Vector4(1,0,0,0),
            Emotion.Curious => new Vector4(0,1,0,0),
            Emotion.Serious => new Vector4(0,0,1,0),
            Emotion.Worried => new Vector4(0,0,0,1),
            _ => Vector4.zero
        };

        Vector4 ForState(int id)
        {
            if (explicitEmotion || emotion!=Emotion.Normal) return Target(emotion);
            if (id==Wave) return Target(Emotion.Excited);
            if (id==Inspect) return Target(Emotion.Curious);
            if (id==Run) return Target(Emotion.Serious)*.58f;
            return Vector4.zero;
        }

        // Exact critically damped step. Keep velocity when a request interrupts
        // another transition, with one common response time per feature group.
        static void Follow(ref Vector4 value, ref Vector4 velocity, Vector4 target, float rate)
        {
            float dt = Time.deltaTime;
            float decay = Mathf.Exp(-rate*dt);
            Vector4 diff = value-target;
            Vector4 impulse = (velocity+rate*diff)*dt;
            value = target+(diff+impulse)*decay;
            velocity = (velocity-rate*impulse)*decay;
        }
        static readonly int Talk = Animator.StringToHash("Talk");
        static readonly int Sitting = Animator.StringToHash("Sit_Idle");
        int seated;
        public float MouthOpening { get; private set; }

        public void Bind(SkinnedMeshRenderer renderer, SkinnedMeshRenderer mouth, SkinnedMeshRenderer lower)
        {
            body = renderer;
            lips = mouth;
            bottoms = lower;
        }
        public void SetEmotion(Emotion value) { emotion = value; explicitEmotion = true; }
        public void ResumeActionEmotion() { emotion = Emotion.Normal; explicitEmotion = false; }
        public void BlinkOnce() => blinkStart = Time.time;

        void Awake()
        {
            var mesh = body.sharedMesh;
            tint = new MaterialPropertyBlock();
            joy = mesh.GetBlendShapeIndex("Joy");
            question = mesh.GetBlendShapeIndex("Question");
            grin = mesh.GetBlendShapeIndex("Grin");
            lipGrin = lips.sharedMesh.GetBlendShapeIndex("Grin");
            lipRound = lips.sharedMesh.GetBlendShapeIndex("Round");
            blink = mesh.GetBlendShapeIndex("Blink");
            smile = mesh.GetBlendShapeIndex("Smile");
            focus = mesh.GetBlendShapeIndex("Focus");
            surprise = mesh.GetBlendShapeIndex("Surprise");
            concern = mesh.GetBlendShapeIndex("Concern");
            frown = mesh.GetBlendShapeIndex("Frown");
            speak = mesh.GetBlendShapeIndex("Speak");
            seated = mesh.GetBlendShapeIndex("Seated");
            bottomsSeated = bottoms ? bottoms.sharedMesh.GetBlendShapeIndex("Seated") : -1;
            animator = GetComponent<Animator>();
            lipSmile = lips.sharedMesh.GetBlendShapeIndex("Smile");
            lipFrown = lips.sharedMesh.GetBlendShapeIndex("Frown");
            lipSpeak = lips.sharedMesh.GetBlendShapeIndex("Speak");
            blinkStart = -1f;
            nextBlink = Time.time + 3f;
        }

        void LateUpdate()
        {
            if (autoBlink && Time.time >= nextBlink)
            {
                BlinkOnce();
                nextBlink = Time.time + 3.6f + Mathf.Sin(Time.time);
            }
            float t = Time.time - blinkStart;
            float closed = Mathf.SmoothStep(0, 1, Mathf.Min(t / .09f, (.26f - t) / .13f));
            var state = animator.GetCurrentAnimatorStateInfo(0);
            var incoming = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : state;
            float blend = animator.IsInTransition(0) ?
                Mathf.SmoothStep(0,1,animator.GetAnimatorTransitionInfo(0).normalizedTime) : 0;
            var target = Vector4.Lerp(ForState(state.shortNameHash),ForState(incoming.shortNameHash),blend);
            Follow(ref eyes,ref eyeVelocity,target,19f);
            Follow(ref mouth,ref mouthVelocity,target,15f);
            Follow(ref gesture,ref gestureVelocity,target,11f);
            // Lead the arm: the nut is shown on screen right, inspection
            // happens to the left. Ease back towards the listener on a hold.
            Vector2 look = attention ?? new Vector2(
                .90f*eyes.x-.68f*gesture.x-.88f*eyes.y+.37f*gesture.y+.41f*eyes.w,
                -.45f*eyes.x+.39f*gesture.x-.50f*eyes.y-.15f*eyes.z-.64f*eyes.w);
            Vector2 desired = Vector2.Scale(Vector2.ClampMagnitude(look,1),new Vector2(4.4f,2.3f));
            gaze = Vector2.SmoothDamp(gaze,desired,ref gazeSpeed,.056f);
            body.GetPropertyBlock(tint);
            tint.SetFloat(EyeStretch,1+.17f*eyes.x+.08f*eyes.y-.11f*eyes.z);
            tint.SetVector(Gaze,new Vector4(gaze.x,gaze.y,1+.12f*eyes.x+.08f*eyes.y-.065f*eyes.z,closed));
            tint.SetFloat(Warmth,.13f+.32f*gesture.x+.055f*gesture.y);
            body.SetPropertyBlock(tint);
            // The workshop portraits communicate through the eyes. Blinks
            // remain independent of excitement, including repeated cues.
            body.SetBlendShapeWeight(blink,100*closed);
            float visible = 1-closed;
            float neutral = Mathf.Clamp01(1-mouth.x-mouth.y-mouth.z-mouth.w);
            float neutralEyes = Mathf.Clamp01(1-eyes.x-eyes.y-eyes.z-eyes.w);
            float curve = .96f*neutral;
            float purse = .81f*mouth.z+.68f*mouth.w;
            body.SetBlendShapeWeight(smile,100*curve);
            body.SetBlendShapeWeight(frown,100*purse);
            body.SetBlendShapeWeight(joy,visible*(56*neutralEyes+32*eyes.x));
            body.SetBlendShapeWeight(concern,93*eyes.w);
            body.SetBlendShapeWeight(focus,visible*(85*eyes.z+21*neutralEyes));
            body.SetBlendShapeWeight(question,visible*86*eyes.y);
            body.SetBlendShapeWeight(surprise,visible*98*eyes.x);

            float seatedAmount = Mathf.Lerp(state.shortNameHash==Sitting ? 1 : 0,
                incoming.shortNameHash==Sitting ? 1 : 0,blend);
            body.SetBlendShapeWeight(seated,100f*seatedAmount);
            if (bottomsSeated>=0 && bottoms) bottoms.SetBlendShapeWeight(bottomsSeated,100f*seatedAmount);

            float Voice(AnimatorStateInfo clip)
            {
                if (clip.shortNameHash!=Talk) return 0;
                float s = clip.normalizedTime*clip.length;
                return Mathf.Clamp01(.32f+.30f*Mathf.Sin(18*s)+.14f*Mathf.Sin(30*s));
            }
            speech = Mathf.SmoothDamp(speech,Mathf.Lerp(Voice(state),Voice(incoming),blend),
                ref speechSpeed,.042f);
            // The open grin is sculpted on this same surface. Blend to it
            // from the smirk, rather than adding two complete jaw openings.
            float excitement = mouth.x*mouth.x;
            float grinAmount = excitement*(.94f-.24f*speech);
            float opening = .38f*mouth.y*mouth.y+.065f*mouth.w;
            float syllable = opening+(1-opening)*speech*(1-.75f*excitement);
            MouthOpening = Mathf.Clamp01(grinAmount+syllable);
            body.SetBlendShapeWeight(grin,100*grinAmount);
            lips.SetBlendShapeWeight(lipGrin,100*grinAmount);
            body.SetBlendShapeWeight(speak,100*syllable);
            lips.SetBlendShapeWeight(lipSmile,100*curve);
            lips.SetBlendShapeWeight(lipFrown,100*purse);
            lips.SetBlendShapeWeight(lipRound,96*mouth.y);
            lips.SetBlendShapeWeight(lipSpeak,100*syllable);
        }
    }
}
