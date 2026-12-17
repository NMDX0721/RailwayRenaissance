using System.Collections.Generic;
using RailwayRenaissance.Cab.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    // The train leaves the rails, shown like a film: the simulation stops, the cars become rigid bodies on their couplers
    // (CabWreckPhysics) and fall as weight, speed and the ground have it, blows crumple them and break their windows
    // (CabWreckDamage, which the player can switch off), and the camera cuts between the cab, the leading wheels, the lineside and
    // the air, slowed where there is something to see. Letterbox bars and a caption; then R puts the train back, whole and
    // standing, short of where it went wrong. The masses and the way it is thrown off are set for the game, not a safety analysis.
    [DefaultExecutionOrder(200)]
    public sealed class CabDerailment : MonoBehaviour
    {
        const float RailHalf = .75f, BackMetres = 260f, ConsistMetres = 60f;
        // length of each shot in seconds, and how fast the world runs during it
        static readonly float[] Lengths = { 1.5f, 2.8f, 3.4f, 4f };
        static readonly float[] Rates = { .55f, .22f, .5f, .85f };

        static CabDerailment instance;

        // the player's choice in the settings page: off leaves the cars whole (they still leave the rails)
        const string DamagePref = "Cab.Damage.v1";
        static bool? damage;
        public static bool DamageOn
        {
            get => damage ??= PlayerPrefs.GetInt(DamagePref, 1) == 1;
            set { damage = value; PlayerPrefs.SetInt(DamagePref, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static bool Active => instance != null && instance.running;
        public static bool Finished => instance != null && instance.running && instance.over;
        public static bool Overturned => instance != null && instance.overturn;
        public static float Elapsed => instance != null ? instance.real : 0f;
        // what the last crash broke, for checking
        public static string Report => instance?.damageWork == null ? "" : $"dents {instance.damageWork.Dents}, windows {instance.damageWork.Windows}, parts {instance.damageWork.Parts}, sim {instance.sim:F1} {instance.world?.Heights()}";

        // a place on a car that smokes (and may burn) after a heavy blow
        struct Wound { public Transform car; public Vector3 local; public float since; public bool burns; }

        AtoCameraViews views; CabRailMotion motion; CabSimulationDriver driver; Camera cam;
        readonly List<CabWreckPhysics.Car> cars = new List<CabWreckPhysics.Car>();
        readonly List<Wound> wounds = new List<Wound>();
        CabWreckPhysics world; CabWreckDamage damageWork; bool breaks;
        ParticleSystem smoke, flame; Material solid; Light flash, blaze;
        float blow, heard, smoulder; int markShot; Vector3 mark;
        bool running, over, overturn, wasPaused, wasSuspended;
        float kmh, limit, speed, real, sim, side, railY, fov, heading = 1f;      // heading: +1 the crash was running forward, -1 backward
        Vector3 forward, right; Transform camParent; Vector3 camAt; Quaternion camTurn;
        ParticleSystem sparks, dust; Material glow, haze; Texture2D dot;
        VisualElement sheet, fade, top, bottom, card; Label caption, detail;
        AudioSource roar; AudioClip crash, grind;

        public static void Begin(AtoCameraViews views, bool overturn, float kmh, float limit, float curvature)
        {
            if (!Application.isPlaying || Active || views == null) return;
            if (instance == null) instance = views.gameObject.AddComponent<CabDerailment>();
            instance.views = views; instance.Go(overturn, kmh, limit, curvature);
        }

        void Go(bool tips, float atKmh, float atLimit, float curvature)
        {
            motion = FindAnyObjectByType<CabRailMotion>(); driver = FindAnyObjectByType<CabSimulationDriver>(); cam = Camera.main;
            if (motion == null || motion.Vehicle == null || driver == null || driver.Model == null || cam == null) return;
            overturn = tips; kmh = atKmh; limit = atLimit; speed = atKmh / 3.6f; real = sim = 0f; over = false; running = true; blow = heard = smoulder = 0f; markShot = -1; breaks = DamageOn;
            var vehicle = motion.Vehicle;
            float direction = heading = driver.Model.State.SpeedMps >= 0 ? 1f : -1f;
            forward = Vector3.ProjectOnPlane(vehicle.rotation * Vector3.back, Vector3.up).normalized * direction;
            right = Vector3.Cross(Vector3.up, forward).normalized;
            // flung to the outside of a curve; on the straight, whichever way the track lets it go
            side = Mathf.Abs(curvature) > 1e-5f ? -Mathf.Sign(curvature) : ((int)(motion.Station / 25.0) & 1) == 0 ? 1f : -1f;
            railY = motion.Track.At(motion.Station, motion.TrackSeed).Position.y;

            cars.Clear(); wounds.Clear();
            cars.Add(new CabWreckPhysics.Car { body = vehicle, centreZ = 8.6f });
            foreach (var f in FindObjectsByType<CabConsistFollower>(FindObjectsSortMode.None))
                cars.Add(new CabWreckPhysics.Car { body = f.transform, follower = f, centreZ = f.name == "Car3_Tail" ? 51.98f : 30.29f, delay = f.name == "Car3_Tail" ? .55f : .28f });
            if (cars.Count > 2 && cars[1].delay > cars[2].delay) (cars[1], cars[2]) = (cars[2], cars[1]);
            // running backwards, the tail leads and is the first off
            if (direction < 0f) { float last = 0f; foreach (var c in cars) last = Mathf.Max(last, c.delay); foreach (var c in cars) c.delay = last - c.delay; }
            foreach (var c in cars) { c.start = c.body.position; c.startTurn = c.body.rotation; if (c.follower != null) c.follower.enabled = false; }

            wasPaused = driver.SimulationPaused; driver.SimulationPaused = true;
            driver.Model.State.SpeedMps = 0; driver.Model.State.Acceleration = 0;
            wasSuspended = views.WorldWalkSuspended; views.WorldWalkSuspended = true;
            camParent = cam.transform.parent; camAt = cam.transform.localPosition; camTurn = cam.transform.localRotation; fov = cam.fieldOfView;
            Effects();
            world = new CabWreckPhysics();
            var rail = new Vector3[71];      // the line 140 m each way, for telling track meshes from things standing on it
            for (int i = 0; i < rail.Length; i++) rail[i] = motion.Track.At(motion.Station + (i - 35) * 4.0, motion.TrackSeed).Position;
            world.Build(new List<CabWreckPhysics.Car>(cars), forward, railY, rail, speed, overturn, side);
            damageWork = new CabWreckDamage();
            damageWork.Begin(world.Scene, world.Cars, world.Hulls(), solid);
            CabMotionFx.Jolt(1f);
            Screen_();
            roar.volume = .7f * GameData.EffectsLevel; roar.PlayOneShot(crash, 1f); roar.clip = grind; roar.loop = true; roar.Play();
        }

        void LateUpdate()
        {
            if (!running) return;
            // the pause menu stops the film too: no physics, no cuts, no keys, and nothing drawn over the menu
            bool held = AtoLineLauncher.IsPaused;
            if (sheet != null) sheet.style.display = held ? DisplayStyle.None : DisplayStyle.Flex;
            if (held) { foreach (var ps in new[] { sparks, dust, smoke, flame }) { var main = ps.main; main.simulationSpeed = 0f; } return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            var keys = Keyboard.current;
            if (!over)
            {
                real += dt;
                if (keys != null && real > .6f && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)) { while (real < Total) { real += .05f; Wreck(.05f * Rates[Shot(out _)]); } }
                int shot = Shot(out float into);
                Wreck(dt * Rates[shot]);
                if (cars[0].body != null) Film(shot, into);
                if (real >= Total) { over = true; roar.Stop(); }
            }
            else if (keys != null && keys.rKey.wasPressedThisFrame) { Rewind(); return; }
            else Wreck(sim < 12f ? dt * Rates[Rates.Length - 1] : 0f);      // things go on settling and smoking behind the card
            Dress();
        }

        // one slice of the crash: move the bodies, act on what they struck, keep sparks, smoke and fire going
        void Wreck(float step)
        {
            sim += step; blow = Mathf.MoveTowards(blow, 0f, step * 1.6f);
            var rate = over ? Rates[Rates.Length - 1] : Rates[Shot(out _)];
            foreach (var ps in new[] { sparks, dust, smoke, flame }) { var main = ps.main; main.simulationSpeed = rate; }
            if (step > 0f)
            {
                world.Advance(step);
                int lit = 0;
                foreach (var hit in world.Contacts)
                {
                    if (breaks && hit.jolt > .45f)
                    {
                        int before = damageWork.Dents;
                        damageWork.Hit(hit.car, hit.point, hit.inward, hit.jolt);
                        if (damageWork.Dents > before && hit.jolt > .9f && wounds.Count < 4)
                            wounds.Add(new Wound { car = hit.car.body, local = hit.car.body.InverseTransformPoint(hit.point), since = sim, burns = wounds.Count == 1 && (overturn || kmh > 75f) });
                    }
                    if (hit.jolt > .35f)
                    {
                        blow = Mathf.Max(blow, Mathf.Clamp01(hit.jolt / 2.2f)); CabMotionFx.Jolt(hit.jolt / 2.5f);
                        if (sim >= heard) { heard = sim + .16f; roar.PlayOneShot(crash, Mathf.Clamp(hit.jolt * .4f, .1f, 1f)); }
                    }
                    if (hit.sliding < 1.5f) continue;
                    // sparks off steel, dust and stones where it ploughs
                    float hard = Mathf.Clamp01(hit.sliding / 15f);
                    var carried = hit.car.proxy.GetPointVelocity(hit.point);
                    int count = Mathf.RoundToInt(hard * 3f * Random.Range(.3f, 1.2f));
                    for (int i = 0; i < count; i++)
                        sparks.Emit(new ParticleSystem.EmitParams { position = hit.point + Random.insideUnitSphere * .25f, velocity = carried * Random.Range(.25f, .9f) + hit.inward * Random.Range(.5f, 4f) + Random.insideUnitSphere * 2.5f }, 1);
                    if (count > 0 && lit == 0) { lit = 1; flash.transform.position = hit.point + Vector3.up * .6f; flash.intensity = 4f + 8f * hard * Random.value; }
                    if (hit.point.y < railY + .7f)
                    {
                        if (Random.value < .22f * hard) dust.Emit(new ParticleSystem.EmitParams { position = hit.point + Vector3.up * .3f, velocity = carried * .15f + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(.4f, 1.8f), startSize = Random.Range(.8f, 2.4f) }, 1);
                        if (Random.value < .12f * hard) damageWork.Kick(hit.point, carried);
                    }
                }
                world.Contacts.Clear();
                damageWork.Advance(step);
                Smoulder(step);
            }
            flash.intensity = Mathf.MoveTowards(flash.intensity, 0f, Mathf.Max(step, .004f) * 60f);
            CabPhysicsQueries.MarkDirty();
        }

        void Smoulder(float step)
        {
            blaze.intensity = 0f;
            if (wounds.Count == 0) return;
            smoulder += step;
            bool puff = smoulder >= .07f; if (puff) smoulder = 0f;
            foreach (var w in wounds)
            {
                if (w.car == null || sim - w.since < .25f) continue;
                var at = w.car.TransformPoint(w.local);
                if (puff)
                {
                    smoke.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * .3f, velocity = Vector3.up * Random.Range(.7f, 1.8f) + Random.insideUnitSphere * .4f, startSize = Random.Range(.5f, 1.3f) }, 1);
                    if (w.burns && sim - w.since > .9f)
                        for (int i = 0; i < 4; i++) flame.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * .35f, velocity = Vector3.up * Random.Range(.8f, 2.2f) + Random.insideUnitSphere * .5f, startSize = Random.Range(.25f, .7f) }, 1);
                }
                if (w.burns && sim - w.since > .9f) { blaze.transform.position = at + Vector3.up * .5f; blaze.intensity = 3f + 3f * Mathf.PerlinNoise(sim * 17f, 2f); }
            }
        }

        static float Total { get { float t = 0f; foreach (var l in Lengths) t += l; return t; } }

        int Shot(out float into)
        {
            float t = real;
            for (int i = 0; i < Lengths.Length; i++) { if (t < Lengths[i]) { into = t / Lengths[i]; return i; } t -= Lengths[i]; }
            into = 1f; return Lengths.Length - 1;
        }

        void Film(int shot, float into)
        {
            var head = cars[0].body; var t = cam.transform; var lead = world.Cars[0]; var c = lead.Position; c.y = railY;
            float jolt = (shot == 0 ? .7f : shot == 1 ? .25f : shot == 2 ? .15f : .05f) + blow * (shot == 3 ? .15f : .7f);
            var shake = new Vector3(Mathf.PerlinNoise(real * 27f, .1f) - .5f, Mathf.PerlinNoise(real * 31f, .7f) - .5f, 0f) * jolt;
            Vector3 eye, look; float wide;
            switch (shot)
            {
                case 0:     // in the driver's seat, looking along the line as it all goes over
                    eye = head.TransformPoint(.42f, 1.36f, .9f); look = head.TransformPoint(.3f, 1.12f, -4f); wide = 68f;
                    t.position = eye + t.rotation * (shake * .22f);
                    t.rotation = Quaternion.LookRotation(look - eye, head.up) * Quaternion.Euler(shake.y * 14f, shake.x * 14f, shake.x * 20f);
                    cam.fieldOfView = wide; return;
                case 1:     // close on the leading wheels as they leave the rail
                {
                    // from the inner side: those are the wheels that come up off the rail. Far enough off that the car cannot
                    // swing into the lens, and never below the ground
                    var wheel = lead.Position + lead.Turn * new Vector3(0f, .5f, CabWreckPhysics.BogieAt);
                    wheel.y = Mathf.Max(wheel.y, railY + .3f);
                    eye = wheel - right * (side * Mathf.Lerp(5.6f, 6.4f, into)) + forward * Mathf.Lerp(5f, 3.4f, into);
                    eye.y = Mathf.Max(railY, world.GroundUnder(eye, railY - .6f)) + .9f;
                    look = wheel + Vector3.up * .4f; wide = Mathf.Lerp(46f, 40f, into); break;
                }
                case 2:     // from the lineside ahead, the train coming down on the lens
                {
                    if (markShot != shot)
                    {
                        markShot = shot;
                        var going = Vector3.Project(lead.proxy.linearVelocity, forward);
                        mark = c + going * 1.3f + forward * 13f + right * (side * 8.5f);
                        mark.y = Mathf.Max(railY, world.GroundUnder(mark, railY - .3f)) + .55f;
                    }
                    eye = mark; look = c + forward * 4f + Vector3.up * 1.5f; wide = Mathf.Lerp(40f, 50f, into); break;
                }
                default:    // up and away over the wreck
                {
                    var middle = Vector3.zero; foreach (var car in world.Cars) middle += car.Position; middle /= world.Cars.Count; middle.y = railY;
                    eye = middle + right * (-side * Mathf.Lerp(10f, 15f, into)) + forward * Mathf.Lerp(30f, 38f, into) + Vector3.up * Mathf.Lerp(6f, 14f, Mathf.SmoothStep(0f, 1f, into));
                    look = middle + Vector3.up * 1f; wide = 48f; break;
                }
            }
            t.position = eye + shake * .25f;
            t.rotation = Quaternion.LookRotation(look - eye, Vector3.up) * Quaternion.Euler(shake.y * 3f, shake.x * 3f, shot == 1 ? side * 5f : 0f);
            cam.fieldOfView = wide;
        }

        void Effects()
        {
            if (sparks == null)
            {
                dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float r = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                        dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f)));
                    }
                dot.Apply();
                var shader = Shader.Find("Sprites/Default");
                glow = new Material(shader) { mainTexture = dot }; haze = new Material(shader) { mainTexture = dot };
                ParticleSystem Make(string name, Material material, float life, float size, float gravity, Color colour, bool streak)
                {
                    var go = new GameObject(name); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main; main.loop = false; main.playOnAwake = false; main.startLifetime = life; main.startSize = size; main.startColor = colour; main.startSpeed = 0f;
                    main.gravityModifier = gravity; main.maxParticles = 1500; main.simulationSpace = ParticleSystemSimulationSpace.World; main.useUnscaledTime = true;
                    var emission = ps.emission; emission.enabled = false;
                    var shape = ps.shape; shape.enabled = false;
                    var fadeOut = ps.colorOverLifetime; fadeOut.enabled = true;
                    var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0f, 1f) });
                    fadeOut.color = gradient;
                    if (!streak) { var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .4f, 1f, 1.8f)); }
                    var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
                    if (streak) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 2f; }
                    return ps;
                }
                sparks = Make("Derail_Sparks", glow, .8f, .07f, 1f, new Color(1f, .72f, .28f, 1f), true);
                dust = Make("Derail_Dust", haze, 2.6f, 1.4f, -.02f, new Color(.62f, .53f, .4f, .42f), false);
                smoke = Make("Derail_Smoke", haze, 4.5f, 1f, -.03f, new Color(.17f, .16f, .16f, .5f), false);
                flame = Make("Derail_Flame", glow, .55f, .5f, -.25f, new Color(1f, .52f, .12f, .85f), false);
                Light Lamp(string name, Color colour, float range) { var l = new GameObject(name).AddComponent<Light>(); l.type = LightType.Point; l.color = colour; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None; return l; }
                flash = Lamp("Derail_SparkLight", new Color(1f, .7f, .35f), 9f);
                blaze = Lamp("Derail_FireLight", new Color(1f, .48f, .16f), 12f);
                solid = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Derail_Debris" };
                roar = gameObject.AddComponent<AudioSource>(); roar.spatialBlend = 0f; roar.playOnAwake = false;
                crash = Noise("Derail_Crash", 2.6f, (t, low, hiss) => (low * 2.4f + hiss * .5f * Mathf.Exp(-t * 5f) + Mathf.Sin(2f * Mathf.PI * (60f - 12f * t) * t) * .6f) * Mathf.Exp(-t * 1.7f));
                grind = Noise("Derail_Grind", 1.7f, (t, low, hiss) => (low * 1.6f + (hiss - low) * .18f * (Mathf.PerlinNoise(t * 14f, 3f)) + Mathf.Sin(2f * Mathf.PI * 1870f * t) * .08f * Mathf.PerlinNoise(t * 6f, 1f)) * (.5f + .5f * Mathf.PerlinNoise(t * 11f, 5f)));
            }
            foreach (var ps in new[] { sparks, dust, smoke, flame }) { ps.Clear(); ps.Play(); }
            flash.intensity = blaze.intensity = 0f;
        }

        static AudioClip Noise(string name, float seconds, System.Func<float, float, float, float> at)
        {
            const int Rate = 44100; var data = new float[(int)(Rate * seconds)]; var random = new System.Random(name.Length * 977); float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0); low += (n - low) * .045f;
                data[i] = Mathf.Clamp(at(i / (float)Rate, low, n), -1f, 1f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false); clip.SetData(data, 0); return clip;
        }

        void Screen_()
        {
            sheet = InteractLayer.Sheet("derail", InteractLayer.Hover + 3); if (sheet == null) return;
            sheet.Clear(); sheet.pickingMode = PickingMode.Ignore; sheet.style.display = DisplayStyle.Flex;
            VisualElement Plate(Color colour)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.left = e.style.right = 0f; e.style.backgroundColor = colour; sheet.Add(e); return e;
            }
            fade = Plate(Color.clear); fade.style.top = fade.style.bottom = 0f;
            top = Plate(Color.black); top.style.top = 0f; bottom = Plate(Color.black); bottom.style.bottom = 0f;
            caption = T.Label("", T.Body + 18, Color.white, true); caption.style.position = Position.Absolute; caption.style.left = 80f; caption.style.bottom = Length.Percent(14f); sheet.Add(caption);
            detail = T.Label("", T.Body + 2, new Color(1f, 1f, 1f, .85f), false); detail.style.position = Position.Absolute; detail.style.left = 82f; detail.style.bottom = Length.Percent(11f); sheet.Add(detail);
            card = new VisualElement { pickingMode = PickingMode.Ignore }; card.style.position = Position.Absolute; card.style.left = card.style.right = 0f; card.style.top = Length.Percent(36f); card.style.alignItems = Align.Center; sheet.Add(card);
            var title = T.Label(limit <= 0f ? "冲出线路尽头" : overturn ? "列车倾覆" : "列车脱轨", T.Body + 30, Color.white, true); card.Add(title);
            card.Add(T.Label(limit <= 0f ? $"到达尽头时仍有 {Mathf.RoundToInt(kmh)} km/h" : $"超速 {Mathf.RoundToInt(kmh)} km/h，限速 {Mathf.RoundToInt(limit)} km/h", T.Body + 4, new Color(1f, .8f, .75f), false));
            var hint = T.Label("按 R 回到出事前", T.Body + 2, Color.white, true); hint.style.marginTop = 24f; card.Add(hint);
        }

        void Dress()
        {
            if (sheet == null) return;
            float bars = 11f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(real / .5f));
            top.style.height = Length.Percent(bars); bottom.style.height = Length.Percent(bars);
            // a short black blink at each cut, a white flash as it first lets go
            float since = real; int shot = 0; while (shot < Lengths.Length - 1 && since >= Lengths[shot]) since -= Lengths[shot++];
            float black = over ? .55f : shot > 0 ? Mathf.Clamp01(1f - since / .14f) : 0f;
            fade.style.backgroundColor = real < .18f ? new Color(1f, 1f, 1f, .8f * (1f - real / .18f)) : new Color(0f, 0f, 0f, black);
            bool captioned = !over && shot >= 2;
            caption.text = captioned ? overturn ? "倾覆" : "脱轨" : "";
            detail.text = captioned ? (limit <= 0f ? $"{Mathf.RoundToInt(kmh)} km/h" : $"{Mathf.RoundToInt(kmh)} km/h · 限速 {Mathf.RoundToInt(limit)}") + "　　空格跳过" : "";
            card.style.display = over ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Back the way it came, inside the line: running forward it never goes behind the start (leaving room for the cars
        // behind the head), running backward never past the far end.
        public static double RewindTo(double at, float heading, double start, double end) => heading >= 0f
            ? System.Math.Max(at - BackMetres, System.Math.Min(at, start + ConsistMetres))
            : System.Math.Min(at + BackMetres, System.Math.Max(at, end - 10));

        // everything back on the rails, standing, far enough short of the place to do it properly this time
        public void Rewind()
        {
            if (!running) return;
            running = false;
            // mend first (torn-off parts have to be home before their physics world goes), then stand the cars where they were
            damageWork?.Restore();
            foreach (var car in cars)
            {
                if (car.body == null) continue;
                car.body.SetPositionAndRotation(car.start, car.startTurn);
                if (car.follower != null) car.follower.enabled = true;
            }
            cars.Clear(); wounds.Clear();
            world?.Close(); world = null;
            var s = driver.Model.State;
            s.PositionM = RewindTo(s.PositionM, heading, motion.Track.RangeStart, motion.Track.RangeEnd); s.SpeedMps = 0; s.Acceleration = 0;
            var facade = driver.GetComponent<CabEngineState>();
            facade.SetThrottle(0); facade.SetBrakeNotch(BrakeNotch.Common);
            driver.SimulationPaused = wasPaused;
            motion.ApplyBackend(true);
            if (cam != null)
            {
                cam.transform.SetParent(camParent, false); cam.transform.localPosition = camAt; cam.transform.localRotation = camTurn; cam.fieldOfView = fov;
            }
            views.WorldWalkSuspended = wasSuspended;
            foreach (var ps in new[] { sparks, dust, smoke, flame }) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            flash.intensity = blaze.intensity = 0f;
            roar.Stop();
            if (sheet != null) { sheet.Clear(); sheet.style.display = DisplayStyle.None; }
            CabPhysicsQueries.MarkDirty();
        }

        void OnDisable()
        {
            if (!running) return;
            // while the scene is being unloaded nothing can be put back (and need not be): only let go of what the crash made
            if (gameObject.scene.isLoaded && driver != null && driver.Model != null) Rewind(); else Abandon();
        }

        void Abandon()
        {
            running = false;
            damageWork?.Discard();
            cars.Clear(); wounds.Clear();
            world?.Close(); world = null;
            if (sheet != null) { sheet.Clear(); sheet.style.display = DisplayStyle.None; }
        }
        void OnDestroy()
        {
            if (sparks != null) Destroy(sparks.gameObject);
            if (dust != null) Destroy(dust.gameObject);
            if (smoke != null) Destroy(smoke.gameObject);
            if (flame != null) Destroy(flame.gameObject);
            if (flash != null) Destroy(flash.gameObject);
            if (blaze != null) Destroy(blaze.gameObject);
            if (solid != null) Destroy(solid);
            if (glow != null) Destroy(glow); if (haze != null) Destroy(haze); if (dot != null) Destroy(dot);
        }
    }
}
