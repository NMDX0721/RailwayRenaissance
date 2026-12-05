using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RailwayRenaissance.Cab;

// Redesigns the saloon lighting on the existing scene (no full rebuild): old rectangular luminaires out, long LED light bands along both
// ceiling edges, a centre row of round downlights, a warm cove above the windows, wall-wash lights, bloom on the cab camera, and a
// cream headrest cloth on every seat. Re-runnable: it deletes what it built before.
public static class AtoSaloonRelight
{
    const string Marker = "Saloon_Relight_v2";
    static readonly Color Warm = new Color(1f, .93f, .82f);   // ~3800 K clean warm white, not orange   // ~3000 K

    [MenuItem("Tools/Ato/Relight Saloon")]
    public static void Menu() { Apply(); }

    public static void Batch()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Apply();
        EditorApplication.Exit(0);
    }

    static Material Mat(string name, Color color, float smooth, bool emissive, string normal = null, float bump = 0)
    {
        string path = "Assets/Resources/Cab/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetColor("_BaseColor", color); mat.SetFloat("_Metallic", 0); mat.SetFloat("_Smoothness", smooth);
        if (emissive) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        if (normal != null)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Materials/Detail/" + normal + ".png");
            if (tex != null) { mat.SetTexture("_BumpMap", tex); mat.SetFloat("_BumpScale", bump); mat.EnableKeyword("_NORMALMAP"); }
        }
        EditorUtility.SetDirty(mat); return mat;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool casts)
    {
        var o = GameObject.CreatePrimitive(type); o.name = name; o.layer = 30; o.transform.SetParent(parent, false);
        o.transform.localPosition = pos; o.transform.localScale = scale;
        var r = o.GetComponent<Renderer>(); r.sharedMaterial = mat;
        if (!casts) r.shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }

    static Light MakeSpot(string name, Transform parent, Vector3 pos, Vector3 aimLocal, float angle, float range, Color color, bool shadows)
    {
        var o = new GameObject(name); o.layer = 30; o.transform.SetParent(parent, false); o.transform.localPosition = pos;
        o.transform.localRotation = Quaternion.LookRotation((aimLocal - pos).normalized);
        var l = o.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = angle; l.innerSpotAngle = angle * .12f;   /* very soft cone edge: a hard edge shows as a curved dark band on the seat backs */ l.range = range;
        l.color = color; l.intensity = 0; l.enabled = false; l.cullingMask = ~0;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None; l.shadowBias = .003f; l.shadowNormalBias = .01f;
        CabLightPalette.Apply(l); l.color = Color.white * color.maxColorComponent;   // keep the caller's relative strength (Warm * .6 etc.); the hue now comes from the 3800 K setting
        return l;
    }

    static Light MakePoint(string name, Transform parent, Vector3 pos, float range, Color color)
    {
        var o = new GameObject(name); o.layer = 30; o.transform.SetParent(parent, false); o.transform.localPosition = pos;
        var l = o.AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.color = color; l.intensity = 0; l.enabled = false;
        l.cullingMask = ~0; l.shadows = LightShadows.None;
        CabLightPalette.Apply(l); l.color = Color.white * color.maxColorComponent;   // keep the caller's relative strength (Warm * .6 etc.); the hue now comes from the 3800 K setting
        return l;
    }

    public static void Apply()
    {
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        var state = lighting.GetComponentInChildren<CabEngineState>();
        var assembly = GameObject.Find("Interior_Lighting_Assembly").transform;

        // 0. Raise the outer roof crown (+60 % of its rise above 2.10) so the saloon ceiling can be a proper arch.
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || (mf.name != "Barrel_Roof" && mf.name != "Curved_Front_Roof_Brow" && mf.name != "Rear_Curved_Roof_Cap")) continue;
            var m = mf.sharedMesh; if (m.bounds.max.y > 2.40f) continue;
            var v = m.vertices; for (int i = 0; i < v.Length; i++) if (v[i].y > 2.10f) v[i].y = 2.10f + (v[i].y - 2.10f) * 1.6f;
            m.vertices = v; m.RecalculateBounds(); m.RecalculateNormals(); EditorUtility.SetDirty(m);
        }
        foreach (var gn in new[] { "Interior_Blockout_Glass", "Passage_Glass" })
        {
            var gm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + gn + ".mat");
            if (gm == null) continue; gm.SetFloat("_Smoothness", .6f); gm.SetFloat("_SpecularHighlights", 0f); gm.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); EditorUtility.SetDirty(gm);
        }
        // 1. Remove old saloon luminaires and anything this script built before.
        var keep = new List<CabInteriorLighting.Fixture>();
        foreach (var f in lighting.Fixtures)
        {
            bool saloon = f.circuit == InteriorLightCircuit.PassengerFront || f.circuit == InteriorLightCircuit.PassengerRear;
            if (!saloon) { keep.Add(f); continue; }
            if (f.light != null && (f.light.name == "Toilet_Light" || f.light.name == "Passage_Light" || f.light.name == "Toilet_Mirror_Light" || f.light.name.StartsWith("Vestibule_Light_"))) continue;   // parented under the toilet group: never destroy that parent; re-registered below
            if (f.light != null && f.light.transform.parent != null && f.light.transform.parent != assembly) Object.DestroyImmediate(f.light.transform.parent.gameObject);
            else if (f.light != null) Object.DestroyImmediate(f.light.gameObject);
            if (f.bounce != null) Object.DestroyImmediate(f.bounce.gameObject);
            if (f.lowerBounce != null) Object.DestroyImmediate(f.lowerBounce.gameObject);
        }
        var old = assembly.Find(Marker); if (old != null) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(Marker).transform; root.SetParent(assembly, false); root.gameObject.layer = 30;

        // 2. New materials.
        var housing = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Interior_Luminaire_Housing.mat");
        var emitter = Mat("Passenger_Strip_Emitter", new Color(.05f, .045f, .035f), .15f, true);
        {   // soft band: brightest on the centre line, fading toward the edges (like a diffused LED cove), not a hard white bar
            const string gp = "Assets/Art/Materials/Detail/vault_emitter_grad.png";
            AssetDatabase.ImportAsset(gp);
            var imp = AssetImporter.GetAtPath(gp) as TextureImporter;
            if (imp != null && imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
            var grad = AssetDatabase.LoadAssetAtPath<Texture2D>(gp);
            if (grad != null) { emitter.SetTexture("_BaseMap", grad); emitter.SetTexture("_EmissionMap", grad); emitter.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(emitter); }
        }
        var cloth = Mat("Passenger_Headrest_Cover", new Color(.80f, .76f, .66f), .10f, false, "detail_weave_n", .08f);
        cloth.SetTextureScale("_BaseMap", new Vector2(4, 4));
        // Cloth, not plastic: no specular lobe, no environment reflection, slightly less bright so it does not clip to white.
        cloth.SetColor("_BaseColor", new Color(.72f, .68f, .59f)); cloth.SetFloat("_Smoothness", .02f);
        cloth.SetTexture("_BumpMap", null); cloth.DisableKeyword("_NORMALMAP"); cloth.SetColor("_BaseColor", new Color(.50f, .47f, .41f)); cloth.SetFloat("_Smoothness", 0f);
        cloth.SetFloat("_SpecularHighlights", 0f); cloth.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); cloth.SetFloat("_EnvironmentReflections", 0f); cloth.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        foreach (var n in new[] { "Passenger_Seat_Enamel", "Passenger_Armrest_HPL" })
        {
            var mm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + n + ".mat");
            if (mm != null) { if (n == "Passenger_Seat_Enamel") mm.SetColor("_BaseColor", new Color(.31f, .33f, .29f)); mm.SetFloat("_Smoothness", n == "Passenger_Seat_Enamel" ? .12f : .30f); EditorUtility.SetDirty(mm); }
        }
        var ceiling = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Interior_Ceiling_Liner.mat");
        if (ceiling != null) { ceiling.SetColor("_BaseColor", new Color(.55f, .52f, .47f)); EditorUtility.SetDirty(ceiling); }

        // 3. Seats and ceiling come from Blender (seat pair, barrel vault with one continuous centre strip); the lights only add beams and wall wash.
        AtoSaloonCarpentry.ReplaceSeats();
        AtoSaloonCarpentry.ReplaceBlinds();
        AtoSaloonCarpentry.ReplaceEndFittings();
        AtoSaloonCarpentry.AddCabinDetails();
        AtoSaloonCarpentry.AddHoloPanels();
        {   // Seat shell: own dark non-metal material so the shell stops reading as a bright white rim (the shared satin steel stays untouched).
            const string sp = "Assets/Resources/Cab/Passenger_Seat_Shell_Steel.mat";
            var sm = AssetDatabase.LoadAssetAtPath<Material>(sp);
            if (sm == null) { sm = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(sm, sp); }
            sm.SetColor("_BaseColor", new Color(.20f, .21f, .19f)); sm.SetFloat("_Metallic", 0f); sm.SetFloat("_Smoothness", .18f); EditorUtility.SetDirty(sm);
            foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rr.name != "Passenger_Seat_Shell") continue;
                var ms = rr.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && (ms[i].name == "Passenger_Satin_Steel" || ms[i].name == "Passenger_Seat_Enamel" || ms[i].name == "Passenger_Headrest_Cover")) { ms[i] = sm; ch = true; }
                if (ch) rr.sharedMaterials = ms;
            }
        }
        {   // local lift of the seat fabric's shadow side (a tiny emission floor, seats only): shrinks the dark band without touching exposure
            var tm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Woven_Teal.mat");
            if (tm != null) { tm.EnableKeyword("_EMISSION"); tm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; tm.SetColor("_EmissionColor", new Color(.030f, .085f, .080f)); EditorUtility.SetDirty(tm); }
        }
        {   // The original extinguishers/manual were deleted by an earlier run of this step: regenerate them from the model builder and graft them back (only when missing).
            bool have = false;
            foreach (var t0 in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t0.name == "Extinguisher_Back_Mount") { have = true; break; }
            if (!have)
            {
                Transform kp = null;
                foreach (var t0 in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t0.name == "Cab_Service_Fittings") { kp = t0; break; }
                if (kp != null && kp.parent != null)
                {
                    var host = kp.parent; kp.name = "Cab_Service_Fittings_keep";
                    try
                    {
                        NF5KCabFittings.Apply(host);
                        var fresh = host.Find("Cab_Service_Fittings"); int grafted = 0;
                        if (fresh != null)
                        {
                            var list = new List<Transform>(); foreach (Transform c in fresh) if (c.name.StartsWith("Extinguisher_") || c.name.StartsWith("Fire_Equipment_")) list.Add(c);
                            foreach (var c in list) { c.SetParent(kp, false); grafted++; }
                            Object.DestroyImmediate(fresh.gameObject);
                        }
                        Debug.Log("RELIGHT restored old extinguisher/manual parts: " + grafted);
                    }
                    catch (System.Exception ex) { Debug.LogError("RELIGHT restore failed: " + ex.Message); }
                    kp.name = "Cab_Service_Fittings";
                }
            }
        }
        {   // Move the original detailed extinguishers FX-01/FX-02 (bottle, band, plate, nameplate, dock) into the -x end-wall cabinets, and the manual pocket onto the saloon face. Idempotent: targets are absolute.
            int moved = 0;
            foreach (var bm in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bm.name != "Extinguisher_Back_Mount" || bm.parent == null) continue;
                var lp = bm.localPosition; bool front = lp.z < 8f;
                var delta = new Vector3(-1.04f - lp.x, .56f, (front ? 2.068f : 15.607f) - lp.z);
                if (Mathf.Abs(delta.x) < .001f && Mathf.Abs(delta.z) < .001f) continue;   // already placed
                foreach (Transform c in bm.parent)
                    if (c.name.StartsWith("Extinguisher_") && Mathf.Abs(c.localPosition.z - lp.z) < .3f && Mathf.Abs(c.localPosition.x - lp.x) < .12f) { c.localPosition += delta; moved++; }
            }
            foreach (var pt in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {   // identification plate and nameplate sit flat on the wall above the cabinet frame (where the old red legend was), not floating in front of the opening
                if (pt.parent == null || pt.parent.name != "Cab_Service_Fittings" || !(pt.name == "Extinguisher_Identification_Plate" || pt.name == "Extinguisher_Nameplate")) continue;
                bool fr = pt.localPosition.z < 8f; float wz = fr ? 2.074f : 15.601f; if (pt.name == "Extinguisher_Nameplate") wz += fr ? .008f : -.008f;
                if (Mathf.Abs(pt.localPosition.y - 1.43f) > .001f || Mathf.Abs(pt.localPosition.z - wz) > .001f) pt.localPosition = new Vector3(-1.04f, 1.43f, wz);
            }
            foreach (var mp in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mp.name == "Fire_Equipment_Manual_Pocket" && mp.localPosition.z < 2.04f) mp.localPosition += new Vector3(0, 0, .075f);
            Debug.Log("RELIGHT moved old extinguisher parts into cabinets: " + moved);
        }
        AtoTextDepth.Apply();   // signs are depth-tested: no lettering through walls or roofs
        AtoLightReview.SmoothCushions(true);   // soft normals on the seat-back cushions: no hard crease band on the right-hand seat backs
        AtoSaloonCarpentry.AddContactAO();
        AtoSaloonCarpentry.ReplaceLuggageRacks();
        var (frontStrip, rearStrip) = AtoSaloonCarpentry.ReplaceVault(root, emitter);
        var frontRings = new List<Renderer>(); var rearRings = new List<Renderer>();
        frontRings.AddRange(AtoSaloonCarpentry.BinStripsFront); rearRings.AddRange(AtoSaloonCarpentry.BinStripsRear);
        {   // Round downlights, one row down the middle of the centre strip (as on the Shinkansen).
            var dl = Mat("Passenger_Downlight", new Color(.95f, .92f, .84f), .2f, false);
            dl.EnableKeyword("_EMISSION"); dl.SetColor("_EmissionColor", new Color(3.2f, 2.6f, 1.7f)); dl.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var rim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Satin_Steel.mat");
            var dlRoot = new GameObject("Saloon_Downlights"); dlRoot.layer = 30; dlRoot.transform.SetParent(root, false);
            var dark = Mat("Passenger_Downlight_Core", new Color(.92f, .88f, .78f), .1f, true);   // lit lens (emission set by the fixture), not a dark hole
            for (float z = 2.5f; z < 15.6f; z += 1.1f)
            {
                float y = 2.08f + .30f - .012f;   // row of small rings on the arc crown, between the two strip panels
                var ringObj = Prim(PrimitiveType.Cylinder, "Downlight_Ring", dlRoot.transform, new Vector3(0, y, z), new Vector3(.15f, .002f, .15f), dl, false);
                (z < 9.3f ? frontRings : rearRings).Add(ringObj.GetComponent<Renderer>());
                var coreObj = Prim(PrimitiveType.Cylinder, "Downlight_Core", dlRoot.transform, new Vector3(0, y - .0015f, z), new Vector3(.088f, .002f, .088f), dark, false);
                (z < 9.3f ? frontRings : rearRings).Add(coreObj.GetComponent<Renderer>());
            }
        }
        var readingByK = new List<Light>[6]; var lensByK = new List<Renderer>[6];
        for (int k = 0; k < 6; k++) { readingByK[k] = new List<Light>(); lensByK[k] = new List<Renderer>(); }
        {   // Reading lights: one small shadowless spot per seat pair under the luggage-bin shelf (underside y ~1.86, x .78-1.38), aimed at the seat cushions.
            // Lit only in the Reading mode (CabInteriorLighting switches them off otherwise), so the normal modes keep today's light count.
            var lens = Mat("Passenger_Reading_Lens", new Color(.86f, .83f, .75f), .3f, true);
            lens.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(lens);
            var rdRoot = new GameObject("Saloon_Reading_Lights"); rdRoot.layer = 30; rdRoot.transform.SetParent(root, false);
            for (int row = 0; row < 12; row++)
            {
                float z = 2.85f + row * 1.1f;   // seat-pair rows, as placed by AtoSaloonCarpentry.ReplaceSeats
                int k = Mathf.Clamp(Mathf.RoundToInt((z - 3.0f) / 2.6f), 0, 5);   // the ceiling bay (and so the front/rear circuit) this row sits under
                foreach (int side in new[] { -1, 1 })
                {
                    var sp = MakeSpot("Saloon_Reading_" + (side > 0 ? "R" : "L") + row, rdRoot.transform, new Vector3(side * .92f, 1.84f, z), new Vector3(side * .84f, .45f, z), 48, 2.2f, Warm, false);
                    sp.innerSpotAngle = 24;   // a visible pool with a soft rim on the seat, not a wash over the neighbours
                    readingByK[k].Add(sp);
                    var lo = Prim(PrimitiveType.Cylinder, "Reading_Lens", rdRoot.transform, new Vector3(side * .92f, 1.853f, z), new Vector3(.055f, .002f, .055f), lens, false);
                    lensByK[k].Add(lo.GetComponent<Renderer>());
                }
            }
        }
        var created = new List<CabInteriorLighting.Fixture>();
        for (int k = 0; k < 6; k++)
        {
            float z = 3.0f + k * 2.6f;
            var circuit = k < 3 ? InteriorLightCircuit.PassengerFront : InteriorLightCircuit.PassengerRear;
            var main = MakeSpot("Saloon_Wide_Beam_" + k, root, new Vector3(0, 2.22f, z), new Vector3(0, .4f, z), 150, 4.6f, Warm, true); main.shadowStrength = .55f;   // softer shadows: the seats cast hard dark bands onto the neighbouring seat backs
            var washL = MakeSpot("Saloon_Wall_Wash_L_" + k, root, new Vector3(-.5f, 2.2f, z), new Vector3(-1.37f, .8f, z), 70, 2.6f, Warm, false);   // steep and narrow: lights the wall and seat backs, not the luggage racks
            var washR = MakeSpot("Saloon_Wall_Wash_R_" + k, root, new Vector3(.5f, 2.2f, z), new Vector3(1.37f, .8f, z), 70, 2.6f, Warm, false);
            var glowA = MakeSpot("Saloon_Ceiling_Glow_" + k + "_a", root, new Vector3(0, 1.30f, z - .65f), new Vector3(0, 2.6f, z - .65f), 170, 3.6f, Warm, false);
            var glowB = MakeSpot("Saloon_Ceiling_Glow_" + k + "_b", root, new Vector3(0, 1.30f, z + .65f), new Vector3(0, 2.6f, z + .65f), 170, 3.6f, Warm, false);
            glowA.innerSpotAngle = glowB.innerSpotAngle = 120;
            // Soft seat fill: shadowless points low in the aisle between rows so every seat back is lit, not only those the beams reach.
            var seatA = MakePoint("Saloon_Seat_Fill_" + k + "_a", root, new Vector3(0, 1.6f, z - 1.3f), 3.6f, Warm);
            var seatB = MakePoint("Saloon_Seat_Fill_" + k + "_b", root, new Vector3(0, 1.6f, z), 3.6f, Warm);
            // Low weak fill right in the aisle so the seat backs nearest the camera are not half in shadow.
            var seatC = MakePoint("Saloon_Seat_Fill_" + k + "_c", root, new Vector3(0, 1.0f, z - .7f), 2.4f, Warm * .6f);
            var seatD = MakePoint("Saloon_Seat_Fill_" + k + "_d", root, new Vector3(0, 1.0f, z + .5f), 2.4f, Warm * .6f);
            // Faint fill under the luggage bins (right under the lip, shadowless) so the bin undersides are not black.
            var rackL = MakePoint("Saloon_Rack_Fill_L_" + k, root, new Vector3(-.80f, 1.70f, z), 1.8f, Warm * .3f);
            var rackR = MakePoint("Saloon_Rack_Fill_R_" + k, root, new Vector3(.80f, 1.70f, z), 1.8f, Warm * .3f);
            created.Add(new CabInteriorLighting.Fixture
            {
                light = main, intensity = 1.9f * (1f - .075f * k) * (k == 0 ? .80f : .17f),   // the wide beams light the mid/far seat backs about as strongly as the near ones (near seats are lit by the seat fill, not the beams); measured far/near 0.79 -> ~0.62 with these factors
                 bounce = washL, bounceIntensity = .4f * (1f - .075f * k), lowerBounce = washR, lowerBounceIntensity = .4f * (1f - .075f * k),
                diffuser = k == 0 ? frontStrip : k == 3 ? rearStrip : null, extraEmitters = k == 0 ? frontRings.ToArray() : k == 3 ? rearRings.ToArray() : null, circuit = circuit, glowLights = new[] { glowA, glowB, rackL, rackR }, glowIntensity = (k >= 3 ? .24f : .21f) * (1f - .075f * k), seatFillLights = new[] { seatA, seatB, seatC, seatD }, readingLights = readingByK[k].ToArray(), readingIntensity = .55f, readingEmitters = lensByK[k].ToArray(), seatFillIntensity = (k >= 4 ? .44f : .40f) * (1f - .075f * k) * (k == 0 ? 1f : k == 1 ? .6f : .3f)   // depth falloff on seat-back brightness (far/near 0.64, measured on the seat-back boxes and by LIGHT_REVIEW)
            });
        }
        {   // End-wall / partition grab rails: the grain normal map stretched along the tube looked like a corrugated pipe. Plain satin metal, no normal map.
            const string rp = "Assets/Resources/Cab/Passenger_Rail_Satin.mat";
            var rm = AssetDatabase.LoadAssetAtPath<Material>(rp);
            if (rm == null) { rm = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(rm, rp); }
            rm.SetColor("_BaseColor", new Color(.60f, .61f, .60f)); rm.SetFloat("_Metallic", .55f); rm.SetFloat("_Smoothness", .42f); rm.SetTexture("_BumpMap", null); rm.DisableKeyword("_NORMALMAP"); EditorUtility.SetDirty(rm);
            int nr = 0;
            foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rr.name.Contains("Grab_Rail") || rr.name.Contains("Grab_Wall_StandOff") || rr.name.StartsWith("Lamp_")) { rr.sharedMaterial = rm; nr++; }
            Debug.Log("RELIGHT grab rails re-skinned: " + nr);
        }
        {   // toilet cell and passage lights join the rear passenger circuit (so they follow the switches and the light modes)
            var tl = GameObject.Find("Toilet_Light"); var pl = GameObject.Find("Passage_Light"); var ml = GameObject.Find("Toilet_Mirror_Light"); Renderer tdisc = null;
            var tdiscs = new List<Renderer>(); foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (rr.name.StartsWith("Ceiling_Light_Diffuser")) tdiscs.Add(rr); tdisc = tdiscs.Count > 0 ? tdiscs[0] : null;
            if (tl != null) { var l = tl.GetComponent<Light>(); l.range = 3.2f; created.Add(new CabInteriorLighting.Fixture { light = l, intensity = 1.05f, diffuser = tdisc, extraGain = 1f, extraEmitters = tdiscs.Count > 1 ? tdiscs.GetRange(1, tdiscs.Count - 1).ToArray() : null, circuit = InteriorLightCircuit.PassengerRear }); }
            if (ml != null) { var l = ml.GetComponent<Light>(); created.Add(new CabInteriorLighting.Fixture { light = l, intensity = 0.5f, circuit = InteriorLightCircuit.PassengerRear }); }
            if (pl != null) { var l = pl.GetComponent<Light>(); l.range = 3.2f; created.Add(new CabInteriorLighting.Fixture { light = l, intensity = 0.9f, circuit = InteriorLightCircuit.PassengerRear }); }
            foreach (var vg in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (vg.name.StartsWith("Vestibule_Light_")) { Renderer vd = null; foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (rr.name == "Vestibule_Downlight_" + vg.name.Substring(vg.name.Length - 1)) vd = rr; created.Add(new CabInteriorLighting.Fixture { light = vg, intensity = .9f, diffuser = vd, extraGain = vg.name.EndsWith("C") ? 2.4f : 1f, extraEmitters = vg.name.EndsWith("C") ? System.Array.FindAll(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None), q => q.name.StartsWith("Vestibule_Strip_")) : null, circuit = InteriorLightCircuit.PassengerRear }); }
            Debug.Log("RELIGHT toilet lights on circuit: " + (tl != null) + "/" + (pl != null));
            var cellFill = lighting.GetComponent<CabDiffuseFill>();
            if (cellFill != null && tl != null && tl.transform.parent != null)
            {
                var cellList = new List<Renderer>();
                foreach (var rr in tl.transform.parent.GetComponentsInChildren<Renderer>(true))
                {
                    string n = rr.name;
                    if (n.StartsWith("Lining_") || n.StartsWith("Liner_") || n.StartsWith("Window_Frosted") || n.StartsWith("Wall_Upper") || n.StartsWith("Partition_") || n.StartsWith("Corner_Round") || n.StartsWith("Corner_Arc") || n.StartsWith("Cell_Round") || n.StartsWith("Cell_Cove") || n.StartsWith("Rear_Corner") || n.StartsWith("Vestibule_Liner") || n.StartsWith("Front_Wall") || n.StartsWith("Cell_Floor") || n.StartsWith("Threshold") || n == "Ceiling_Arch" || n == "Floor"
                        || n.StartsWith("Waste_Bin") || n.StartsWith("Trash_") || n.StartsWith("Litter_Floor") || n.StartsWith("Basin_Scale") || n.StartsWith("Basin_Droplet") || n.StartsWith("Splashback_Droplet") || n == "Soap_Smear" || n.StartsWith("Drain_") || n.StartsWith("Plug_") || n.StartsWith("Cell_Skirting") || n == "Front_Wall_Arch_Fill" || n.StartsWith("Door_") || n.StartsWith("Sign_") || n.StartsWith("Bay_") || n == "Cell_Ceiling_Panel" || n.StartsWith("Wall_Upper_L") || rr.GetComponentInParent<Transform>().name == "Toilet_Fixtures" || (rr.transform.parent != null && rr.transform.parent.name == "Toilet_Fixtures")) cellList.Add(rr);
                }
                // rear end of the car: the gangway door and its frame, and the pantry/rack/cabinet fittings of the vestibule, were never in the receiver list and read black
                foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    string n = rr.name; bool rear = rr.transform.position.z > 16.9f;
                    bool door = n.StartsWith("Fixed_") || n.StartsWith("Hinge_") || n.StartsWith("Leaf_") || n.StartsWith("Window_Seal") || n.StartsWith("Window_Bead") || n == "Kick_Plate" || n.StartsWith("Handle_Rose") || n.StartsWith("Lock_Rose") || n == "Key_Slot" || n == "Continuous_Lever" || n.StartsWith("Passenger_Passage_Door") || n.StartsWith("Door_Stop_Seal") || n.StartsWith("Rear_Passenger_") || n == "Passenger_Rear_End_Liner" || n == "Right_Rear_Entry_Inner_Lining" || n == "Vestibule_Door_Reveal" || n == "Rear_Vestibule_Safety_Panel" || n.StartsWith("Emergency_Hammer");
                    bool fit = false; for (var pt = rr.transform.parent; pt != null; pt = pt.parent) if (pt.name == "End_Structures_v1") { fit = true; break; }
                    if (rear && (door || fit) && !cellList.Contains(rr)) cellList.Add(rr);
                }
                cellFill.ConfigureCell(cellList.ToArray(), tl.GetComponent<Light>(), 2.0f); EditorUtility.SetDirty(cellFill);
                Debug.Log("RELIGHT toilet cell receivers: " + cellList.Count);
            }
        }
        keep.AddRange(created);
        // Emergency aisle lights hung under the old flat ceiling: lift them into the vault, beside the centre strip.
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Emergency_Aisle_Light_") && t.parent != null && !t.name.Contains("_Housing") && !t.name.Contains("_Diffuser") && !t.name.Contains("_Retainer"))
            {
                var lp = t.localPosition; t.localPosition = new Vector3(.62f, 2.31f, lp.z);
                var dlm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Downlight.mat");
                foreach (var rr in t.GetComponentsInChildren<Renderer>(true))
                    rr.sharedMaterial = rr.name.Contains("_Diffuser") ? dlm : ceiling;   // flush, ceiling-coloured body, warm lens (no black box)
            }
        lighting.Configure(state, keep.ToArray());

        // 4. Cream cloth on every headrest.
        int heads = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.name == "Passenger_Headrest") { r.sharedMaterial = cloth; heads++; }

        // 5. Bloom on the cab camera's volume: the HDR light bands glow instead of being flat white rectangles.
        const string path = "Assets/Settings/URP/NF5KLightingVolume.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null)
        {
            if (!profile.TryGet<Bloom>(out var bloom)) { bloom = profile.Add<Bloom>(); AssetDatabase.AddObjectToAsset(bloom, profile); }
            bloom.active = true;
            // Expose first: tonemapping rolls the highlights off so near seats and the ceiling keep shape instead of clipping to white.
            if (!profile.TryGet<Tonemapping>(out var tm)) { tm = profile.Add<Tonemapping>(); AssetDatabase.AddObjectToAsset(tm, profile); }
            tm.active = true; tm.mode.Override(TonemappingMode.Neutral);
            if (!profile.TryGet<ColorAdjustments>(out var ca)) { ca = profile.Add<ColorAdjustments>(); AssetDatabase.AddObjectToAsset(ca, profile); }
            ca.active = true; ca.postExposure.Override(-.4f);
            bloom.threshold.Override(1.0f); bloom.intensity.Override(.45f); bloom.scatter.Override(.65f); bloom.tint.Override(new Color(1f, .93f, .8f));
            EditorUtility.SetDirty(bloom); EditorUtility.SetDirty(profile);
        }

        var liner = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Warm_Liner.mat");
        if (liner != null) { liner.SetColor("_BaseColor", new Color(.52f, .49f, .42f)); EditorUtility.SetDirty(liner); }
        var floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Rubber_Floor.mat");
        if (floor != null) { floor.SetColor("_BaseColor", new Color(.10f, .095f, .09f)); EditorUtility.SetDirty(floor); }
        var fill = lighting.GetComponent<CabDiffuseFill>(); if (fill != null) { fill.SaloonLampFill = 1.7f; EditorUtility.SetDirty(fill); }
        EditorUtility.SetDirty(lighting);
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("RELIGHT done: fixtures=" + created.Count + " headrests=" + heads);
    }
}
