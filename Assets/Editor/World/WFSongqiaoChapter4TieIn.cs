
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    // Isolated engineering study for the V1 endpoint. The RAW tiles are the original game's
    // terrain source, not real-world survey data. The east data boundary is not a portal.
    public static partial class WFSongqiaoChapter4Preview
    {
        const int West = 8224, BoredStart = 8232, StubStart = 8170;
        const float Inner = 3.35f, Spring = 3.10f, Crown = 5.85f, Skin = .45f;
        const float Formation = -.65f, Wing = 4.28f, Trench = 4.14f;
        const float GaugeX = 2.20f, GaugeY = 4.80f, TrialCover = 3f;
        const int Segments = 24;

        [MenuItem(Menu + "Build Chashan tie-in")]
        static void BuildTieInMenu() => BuildTieIn();

        public static GameObject BuildTieIn() => Build(true);

        // Point coverage is not a construction or train-clearance certificate.
        public static bool HasTieInDemPoint(int chainage, float lateralMetres = 0) =>
            current != null && current.HasDemPoint(chainage, lateralMetres);

        sealed class CorridorDem
        {
            const string Dir = "Assets/Models/World/Terrain_8km/";
            [Serializable]
            sealed class Tile
            {
                public int tx = 0, tz = 0;
                public float originX = 0, originZ = 0;
            }

            [Serializable]
            sealed class Meta
            {
                public int tileHeightRes = 0;
                public float tileSizeM = 0, baseY = 0, heightScale = 0;
                public Tile[] activeTiles = null;
            }

            readonly Meta meta;
            readonly HashSet<(int, int)> registered = new();
            readonly Dictionary<(int, int), byte[]> fetched = new();

            public CorridorDem()
            {
                meta = JsonUtility.FromJson<Meta>(File.ReadAllText(Dir + "Wufeng_8km_Alignment.json"));
                if (meta == null || meta.activeTiles == null || meta.tileHeightRes < 2 || meta.tileSizeM <= 1 || meta.heightScale <= 0)
                    throw new InvalidDataException("Songqiao: invalid V1 DEM metadata.");
                foreach (var tile in meta.activeTiles)
                {
                    if (!registered.Add((tile.tx, tile.tz)) ||
                        Mathf.Abs(tile.originX - tile.tx * meta.tileSizeM) > .01f ||
                        Mathf.Abs(tile.originZ - tile.tz * meta.tileSizeM) > .01f)
                        throw new InvalidDataException("Songqiao: overlapping or shifted DEM tile.");
                }
            }

            float At(byte[] bytes, int x, int z)
            {
                int i = (z * meta.tileHeightRes + x) * 2;
                return (bytes[i] | (bytes[i + 1] << 8)) * (1 / 65535f);
            }

            public float Height(Vector3 world)
            {
                float gx = world.x / meta.tileSizeM, gz = world.z / meta.tileSizeM;
                int x = Mathf.FloorToInt(gx), z = Mathf.FloorToInt(gz);
                var tile = (x, z);
                if (!registered.Contains(tile)) return float.NaN;
                int last = meta.tileHeightRes - 1;
                if (!fetched.TryGetValue(tile, out byte[] bytes))
                {
                    bytes = File.ReadAllBytes(Dir + $"Tile_{x}_{z}_DEM.raw");
                    if (bytes.Length != meta.tileHeightRes * meta.tileHeightRes * 2)
                        throw new InvalidDataException($"Songqiao: broken DEM tile {x}, {z}.");
                    fetched.Add(tile, bytes);
                }

                float u = Mathf.Clamp((gx - x) * last, 0f, last), v = Mathf.Clamp((gz - z) * last, 0f, last);
                int i = Mathf.Min(Mathf.FloorToInt(u), last - 1), j = Mathf.Min(Mathf.FloorToInt(v), last - 1);
                return meta.baseY + meta.heightScale * Mathf.Lerp(
                    Mathf.Lerp(At(bytes, i, j), At(bytes, i + 1, j), u - i),
                    Mathf.Lerp(At(bytes, i, j + 1), At(bytes, i + 1, j + 1), u - i), v - j);
            }
        }

        sealed partial class Draft
        {
            readonly Frame[] stub = new Frame[Join - StubStart];
            readonly List<MeshCollider> lining = new();
            bool tieInOnly;
            CorridorDem dem;
            int targetEnd, rawEnd, minCoverAt, maxEarthAt;
            float minCover, westRoof, maxEarth, minGauge;

            Frame Section(int s) => s < Join ? stub[s - StubStart] : At(s);

            Transform Stake(Transform host, string label, int s)
            {
                var t = Node(host, label);
                t.localPosition = Section(s).p;
                t.localRotation = Section(s).Rotation;
                return t;
            }

            float Relief(int s, float x)
            {
                Vector3 world = root.transform.TransformPoint(Section(s).At(x, 0));
                return dem.Height(world) - world.y;
            }

            public bool HasDemPoint(int chainage, float x) => dem != null && chainage >= StubStart &&
                chainage <= End && !float.IsNaN(x) && !float.IsInfinity(x) && !float.IsNaN(Relief(chainage, x));

            static Vector2 Vault(int i, float d)
            {
                float x = Inner + d;
                if (i == 0) return new Vector2(x, Formation);
                if (i == Segments + 2) return new Vector2(-x, Formation);
                float a = Mathf.PI * (i - 1) / Segments;
                return new Vector2(x * Mathf.Cos(a), Spring + (Crown - Spring + d) * Mathf.Sin(a));
            }

            // Measure cover over polygon edges, not just the planar center; examine <=0.33 m
            // spacing along a vault made from the same facets as the generated mesh.
            float Cover(int s)
            {
                float min = float.PositiveInfinity;
                for (int i = 1; i < Segments + 1; i++)
                {
                    Vector2 a = Vault(i, Skin), b = Vault(i + 1, Skin);
                    int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(b.x - a.x) / .33f));
                    for (int k = 0; k <= n; k++)
                    {
                        Vector2 q = Vector2.Lerp(a, b, (float)k / n);
                        float ground = Relief(s, q.x);
                        if (float.IsNaN(ground)) return float.NaN;
                        min = Mathf.Min(min, ground - q.y);
                    }
                }
                return min;
            }

            static float RoofIn(float absX)
            {
                for (int i = 1; i < 1 + Segments / 2; i++)
                {
                    Vector2 a = Vault(i, 0f), b = Vault(i + 1, 0f);
                    if (absX <= a.x && absX >= b.x)
                        return Mathf.Lerp(a.y, b.y, (a.x - absX) / (a.x - b.x));
                }
                return Crown;
            }

            void Survey()
            {
                dem = new CorridorDem();
                float initial = Relief(Join, 0f);
                if (float.IsNaN(initial) || initial > -.5f || initial < -1f)
                    throw new InvalidOperationException("Recheck V1 rail and raw DEM datum at K8+200.");
                minCover = float.PositiveInfinity;
                maxEarth = float.NegativeInfinity;
                westRoof = Cover(West);
                rawEnd = targetEnd = Join;
                for (int s = Join; s <= End; s++)
                {
                    float middle = Relief(s, 0);
                    if (float.IsNaN(middle)) break;
                    rawEnd = s;
                    if (middle > maxEarth) { maxEarth = middle; maxEarthAt = s; }
                    if (s < West || (s > West && targetEnd != s - 1)) continue;
                    float cover = Cover(s);
                    if (float.IsNaN(cover)) continue;
                    targetEnd = s;
                    if (s >= BoredStart && cover < minCover)
                    {
                        minCover = cover;
                        minCoverAt = s;
                    }
                }
                minGauge = RoofIn(GaugeX) - GaugeY;
                if (!(westRoof > .15f && minCover >= TrialCover && targetEnd >= BoredStart + 50 &&
                      minGauge >= .15f && Inner - GaugeX >= .9f &&
                      targetEnd < rawEnd && rawEnd < Stop))
                    throw new InvalidOperationException("Replan Songqiao cut/portal: sample coverage or candidate clearance changed.");
                // The last fully supported crossing must still be underground, or there is
                // a real daylight alternative to investigate instead of asserting open-ended bore.
                if (!(Relief(rawEnd, 0) >= Crown + Skin + TrialCover))
                    throw new InvalidOperationException("Review the last DEM point before assigning an east portal.");
            }

            const string PortalArt = "WF_Songqiao_WestPortalDetail";
            const string BankMaterial = "Songqiao_Bank_Contact_Local";
            const string CollarMaterial = "Songqiao_Collar_Local";
            const string BoreMaterial = "Songqiao_Bore_Local";
            const string ServiceMaterial = "Songqiao_Service_Local";

            void LocalMaterial(string token, string sample, string rock, float smoothness)
            {
                Shader lit = Shader.Find("Railway/Wufeng/SongqiaoLocalPreview");
                if (!lit || !lit.isSupported) throw new InvalidOperationException("Missing local Songqiao URP shader.");
                var mat = new Material(lit) { name = token, hideFlags = HideFlags.DontSave };
                generated.Add(mat);
                CloneAlbedo(mat, "_BaseMap", "_BaseColor", Mat(sample));
                CloneAlbedo(mat, "_OtherMap", "_OtherColor", Mat(rock));
                mat.SetFloat("_Smoothness", smoothness);
                palette.Add(token, mat);
            }

            static void CloneAlbedo(Material target, string map, string tint, Material src)
            {
                string key = src.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                target.SetTexture(map, src.HasProperty(key) ? src.GetTexture(key) : null);
                if (!target.GetTexture(map)) target.SetTexture(map, Texture2D.whiteTexture);
                if (src.HasProperty(key))
                {
                    target.SetTextureScale(map, src.GetTextureScale(key));
                    target.SetTextureOffset(map, src.GetTextureOffset(key));
                }
                target.SetColor(tint, src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") :
                    src.HasProperty("_Color") ? src.color : Color.white);
            }

            static float Shoulder(int s, int side)
            {
                // At the exact tie and west portal this returns the existing edge. Widen the
                // preview bank OUTWARD only, asymmetrically, between those two fixed stations.
                float window = (float)(Ramp(s, Join + 3, Join + 12) * (1 - Ramp(s, West - 6, West)));
                float irregular = .97f + .46f * Mathf.Sin(s * .51f + side * 1.09f)
                    + .23f * Mathf.Sin(s * .89f - side * .29f);
                return Wing + window * irregular;
            }

            static float WarpCut(int s, float lateral)
            {
                float side = Mathf.Sign(lateral), x = Mathf.Abs(lateral);
                float w = Shoulder(s, side < 0 ? -1 : 1);
                return side * (x <= Wing ? x * w / Wing :
                    x < 12 ? Mathf.Lerp(w, 12, (x - Wing) / (12 - Wing)) : x);
            }

            Vector2 Contact(int s, float x)
            {
                float d = Mathf.Abs(x) - Shoulder(s, x < 0 ? -1 : 1);
                float activity = (float)(Ramp(s, Join + 4, Join + 13) * (1 - Ramp(s, West + 1, West + 12)));
                float band = 1.25f + .50f * Mathf.Sin(.84f * s + .36f * x);
                return new Vector2(activity * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(d / band))), 1);
            }

            static readonly int[] ServiceLampOffsets = { 12, 33, 57, 88, 122, 161 };

            static float LampBounce(double s, float x, float y)
            {
                float weight = 0;
                for (int i = 0; i < ServiceLampOffsets.Length; ++i)
                {
                    int sign = i % 2 == 0 ? 1 : -1;
                    if (sign * x < 0f) continue;
                    float d = (float)Math.Abs(s - (West + ServiceLampOffsets[i]));
                    float along = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01(d / 6.4f));
                    if (along <= 0f) continue;
                    float local = (3.35f - Mathf.Abs(x)) / .72f, v = (y - 2.64f) / 1.12f;
                    float wall = Mathf.Exp(-local * local - v * v);
                    float walk = y < .08f ? .47f * Mathf.Exp(-local * local * .21f) : 0f;
                    weight = Mathf.Max(weight, along * Mathf.Max(wall, walk));
                }
                return weight;
            }

            static Vector4 Exposure(double s, float x, float h)
            {
                float depth = (float)Math.Max(0, s - West);
                float baseDay = .21f + .79f * Mathf.Exp(-depth / 23f);
                // The same spill runs through all nearby materials, including rail and ballast.
                // Fade over the throat and first 23 m; no discontinuity right at the portal.
                float mouth = (float)(Ramp(s,West-5,West+2) * (1-Ramp(s,West+7,West+29)));
                float shape = .78f + .18f * Mathf.Clamp01(h / 3.8f) - .19f * Mathf.Clamp01(Mathf.Abs(x)/3.8f);
                return new Vector4(0,Mathf.Clamp01(baseDay-.045f*Mathf.Clamp01(h/5f)),
                    LampBounce(s,x,h),mouth*shape);
            }

            static readonly float[] GroundWidths =
            {
                -42f, -35f, -27f, -20f, -15f, -11f, -8f, -6f, -5.18f, -Wing, -3.8f, -2.4f, 0,
                2.4f, 3.8f, Wing, 5.18f, 6f, 8f, 11f, 15f, 20f, 27f, 35f, 42f
            };

            void DrawDem(Transform land, int start, int end, int step, bool cutting)
            {
                var shape = new Surface();
                int cells = 0;
                for (int s = start; s < end; s += step)
                {
                    int k = Math.Min(end, s + step);
                    Frame a = Section(s), b = Section(k);
                    for (int i = 0; i + 1 < GroundWidths.Length; i++)
                    {
                        float x = GroundWidths[i], y = GroundWidths[i + 1];
                        if (cutting && x >= -Wing && y <= Wing) continue;
                        float ax = cutting ? WarpCut(s, x) : x, ay = cutting ? WarpCut(s, y) : y;
                        float bx = cutting ? WarpCut(k, x) : x, by = cutting ? WarpCut(k, y) : y;
                        float ya = Relief(s, ax), yb = Relief(s, ay), yc = Relief(k, by), yd = Relief(k, bx);
                        if (float.IsNaN(ya + yb + yc + yd)) continue; // do not fill missing RAW coverage
                        shape.PlanFace(a.At(ax, ya), a.At(ay, yb), b.At(by, yc), b.At(bx, yd));
                        if (start < West + 12) shape.Paint(Contact(s, ax), Contact(s, ay), Contact(k, by), Contact(k, bx));
                        cells++;
                    }
                }
                if (cells != 0) PutMesh(land, $"DEM_{start}_{end}", shape, start < West + 12 ? BankMaterial : "Grass_Slope", true);
            }

            static float FloorY(int s, float h) =>
                Mathf.Lerp(h, Mathf.Min(Formation, h), (float)Ramp(s, Join, Join + 5));

            // A continuous foundation, carved slots for both supported paths, and an outward
            // masonry-to-rock casting at the last metres close the previous three patch edges.
            void Cut(Transform parent)
            {
                DrawDem(parent, StubStart, Join, 2, false);
                DrawDem(parent, Join, West, 1, true);
                var floor = new Surface();
                var back = new Surface();
                var railside = new Surface();
                var coping = new Surface();
                for (int s = Join; s < West; s++)
                {
                    Frame a = Section(s), b = Section(s + 1);
                    float toeA = Toe(s), toeB = Toe(s + 1);
                    if (s < PathStart)
                        FloorBand(floor,a,b,s,-toeA,toeA,-toeB,toeB);
                    else
                    {
                        FloorBand(floor,a,b,s,-toeA,-Inner+.004f,-toeB,-Inner+.004f);
                        FloorBand(floor,a,b,s,-WalkIn,WalkIn,-WalkIn,WalkIn);
                        FloorBand(floor,a,b,s,Inner-.004f,toeA,Inner-.004f,toeB);
                    }
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float xa=sign*toeA, xb=sign*toeB;
                        float outA=sign*Shoulder(s,sign), outB=sign*Shoulder(s+1,sign);
                        float lowA=FloorY(s,Relief(s,xa)),lowB=FloorY(s+1,Relief(s+1,xb));
                        float upA=Relief(s,outA),upB=Relief(s+1,outB);
                        float faceA=BankBack(s,upA,lowA),faceB=BankBack(s+1,upB,lowB);
                        float topA=faceA+.013f,topB=faceB+.013f;
                        float padA=xa-sign*.025f,padB=xb-sign*.025f;
                        float endA=xa+sign*.21f,endB=xb+sign*.21f;
                        Vector3 al=a.At(xa,lowA), ah=a.At(xa,faceA-.06f), bl=b.At(xb,lowB), bh=b.At(xb,faceB-.06f);
                        RockFace(railside,al,ah,bh,bl,-sign*a.r,s,s+1,.12f,.32f);
                        back.PlanFace(a.At(endA,topA),a.At(outA,upA),b.At(outB,upB),b.At(endB,topB));
                        back.Paint(Contact(s,endA),Contact(s,outA),Contact(s+1,outB),Contact(s+1,endB));
                        // Cast coping has a face, top and actual depth; it meets the matching
                        // stone around the portal at K8+224 rather than stopping against a plate.
                        coping.PlanFace(a.At(padA,topA),a.At(endA,topA),b.At(endB,topB),b.At(padB,topB));
                        var oa=a.At(padA,topA-.104f); var ob=b.At(padB,topB-.104f);
                        RockFace(coping,oa,a.At(padA,topA),b.At(padB,topB),ob,-sign*a.r,s,s+1,.09f,.14f);
                    }
                }
                PutMesh(parent,"Positive_formation_no_duplicate_skin",floor,JointBed,true);
                PutMesh(parent,"Profiles_merge_back_into_original_DEM",back,BankMaterial,true);
                PutMesh(parent,"Cut_masonry_retaining_and_return",railside,JointMasonry,true);
                PutMesh(parent,"Cast_continuous_capstones",coping,JointMasonry,true);
            }

            void FloorBand(Surface mesh,Frame a,Frame b,int s,float x,float y,float xx,float yy)
            {
                if (Mathf.Abs(x-y) < .001f && Mathf.Abs(xx-yy) < .001f) return;
                Vector3 p=a.At(x,FloorY(s,Relief(s,x))),q=a.At(y,FloorY(s,Relief(s,y))),
                    r=b.At(yy,FloorY(s+1,Relief(s+1,yy))),t=b.At(xx,FloorY(s+1,Relief(s+1,xx)));
                mesh.PlanFace(p,q,r,t);
                mesh.Paint(ShadeLocal(a,s,p),ShadeLocal(a,s,q),ShadeLocal(b,s+1,r),ShadeLocal(b,s+1,t));
            }

            void RockFace(Surface mesh,Vector3 p,Vector3 q,Vector3 r,Vector3 t,Vector3 n,int s,int end,float damper,float outer)
            {
                Vector2 U(Vector3 a,int when)=>new Vector2(when*.71f,a.y*.85f);
                mesh.SetFace(p,q,r,t,n,U(p,s),U(q,s),U(r,end),U(t,end));
                Vector4 P(Vector3 a,int when,float rock)
                {
                    Vector4 c=Exposure(when,0,a.y);
                    c.x=rock;
                    return c;
                }
                mesh.Paint(P(p,s,damper),P(q,s,outer),P(r,end,outer),P(t,end,damper));
            }
            MeshCollider Lining(Transform parent, string label, Surface mesh, string material)
            {
                PutMesh(parent, label, mesh, material, true);
                var collider = parent.GetChild(parent.childCount - 1).GetComponent<MeshCollider>();
                lining.Add(collider);
                return collider;
            }

            float MatchWestTerrainEdge(float x)
            {
                // Match DrawDem's first row exactly, even between raw sample columns.
                for (int i = 1; i < GroundWidths.Length; i++)
                {
                    float a = GroundWidths[i - 1], b = GroundWidths[i];
                    if (x < a || x > b) continue;
                    return Mathf.Lerp(Relief(West, a), Relief(West, b), (x - a) / (b - a));
                }
                return Relief(West, x);
            }

            void Mouth(Transform stage)
            {
                // All generated face vertices here are local to the WestPortal stake.
                // The local +Z faces back toward Chashan; don't apply the route offset twice.
                Frame f = new Frame(Vector3.zero, Vector3.back);
                var rim = new Surface();
                var groundFace = new Surface();
                var returning = new Surface();
                void Facade(Surface mesh,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,float m0,float m1)
                {
                    Vector2 U(Vector3 q)=>new Vector2(q.x*.91f,q.y*.95f);
                    Vector4 P(Vector3 q,float soil){var t=Exposure(West,q.x,q.y);t.x=soil;return t;}
                    mesh.SetFace(a,b,c,d,n,U(a),U(b),U(c),U(d));
                    mesh.Paint(P(a,m0),P(b,m0),P(c,m1),P(d,m1));
                }
                for (int i = 0; i < Segments + 2; i++)
                {
                    Vector2 a = Vault(i, 0), b = Vault(i + 1, 0), c = Vault(i + 1, Skin), d = Vault(i, Skin);
                    Facade(rim,f.At(a.x,a.y),f.At(b.x,b.y),f.At(c.x,c.y),f.At(d.x,d.y),-f.f,.06f,.07f);
                    if (i >= 1 && i <= Segments)
                    {
                        float topC = MatchWestTerrainEdge(c.x) + .018f, topD = MatchWestTerrainEdge(d.x) + .018f;
                                                Facade(groundFace,f.At(d.x,d.y),f.At(c.x,c.y),f.At(c.x,topC),f.At(d.x,topD),-f.f,.05f,.37f);
                    }
                }

                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float a = sign * (Inner + Skin), b = sign * Wing;
                    Facade(groundFace,f.At(a,Formation),f.At(b,Formation),
                        f.At(b,MatchWestTerrainEdge(b)+.018f),f.At(a,MatchWestTerrainEdge(a)+.018f),-f.f,.07f,.12f);
                }
                for(int i=-16;i<16;++i)
                {
                    float x=i*Wing/16f,y=(i+1)*Wing/16f;
                    float h=MatchWestTerrainEdge(x)-.044f,k=MatchWestTerrainEdge(y)-.044f;
                    // A narrow, soil-embedded, changing-elevation stone coping instead of a dark
                    // cutoff plane. Keep its back sunk into the existing terrain surface.
                    Facade(returning,new Vector3(x,h-.157f,.241f),new Vector3(y,k-.157f,.241f),
                        new Vector3(y,k+.016f,.194f),new Vector3(x,h+.016f,.194f),Vector3.forward,.08f,.16f);
                    Facade(returning,new Vector3(x,h+.016f,.194f),new Vector3(y,k+.016f,.194f),
                        new Vector3(y,k+.012f,-.077f),new Vector3(x,h+.012f,-.077f),Vector3.up,.16f,.44f);
                }
                Lining(stage, "Visible_arch_ring_not_a_blocker", rim, JointMasonry);
                Lining(stage, "Native_elevation_headwall_infill", groundFace, JointMasonry);
                PutMesh(stage,"Embedded_crest_coping_not_a_terrain_cut",returning,JointMasonry);
                Box(stage, "Enamel_quoin_plate", 0, Crown + Skin + .17f, .059f, 1.93f, .34f, .11f, "PaintBlue");
                Label(stage, "K8+224", 0, Crown + Skin + .17f, .124f, .24f, new Color(.94f, .93f, .81f), 180f);
                Transform mounted = Model(stage, PortalArt, "Blender_Metre_Overlay", 0, 0, 0);
                // Keep the Blender cut stones in the same parent material family. The older
                // bright-orange placeholders read as appliqué even when the shape was seated.
                foreach (var renderer in mounted.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; ++i)
                    {
                        string raw = slots[i].name;
                        if (!raw.StartsWith("Wufeng_FieldStone",StringComparison.Ordinal)) continue;
                        string token = "Songqiao_Quoin_" + raw[raw.Length-1];
                        if (!palette.TryGetValue(token,out Material stone))
                        {
                            stone = new Material(Mat("Granite_Masonry")) { name=token, hideFlags=HideFlags.DontSave };
                            Color tint = raw.EndsWith("B",StringComparison.Ordinal) ? new Color(.81f,.786f,.74f) :
                                raw.EndsWith("C",StringComparison.Ordinal) ? new Color(.96f,.94f,.89f) : new Color(.88f,.855f,.80f);
                            stone.SetColor("_BaseColor",tint);
                            palette.Add(token,stone);
                            generated.Add(stone);
                        }
                        slots[i]=stone;
                    }
                    renderer.sharedMaterials=slots;
                }
            }

            static Vector3 Q(Frame a, Vector2 p) => a.At(p.x, p.y);

            static readonly float[] VaultUvMetres = BuildVaultUvMetres();

            static float[] BuildVaultUvMetres()
            {
                var u = new float[Segments + 3];
                for (int i = 1; i < u.Length; ++i)
                    u[i] = u[i - 1] + .91f * Vector2.Distance(Vault(i - 1, 0), Vault(i, 0));
                return u;
            }

            void Tunnel(Transform parent, int start, int end, int step, string material)
            {
                var inside = new Surface();

                for (int s = start; s < end; s += step)
                {
                    int kEnd = Math.Min(s + step, end);
                    Frame a = Section(s), b = Section(kEnd);
                    for (int i = 0; i < Segments + 2; i++)
                    {
                        Vector2 lo = Vault(i, 0), hi = Vault(i + 1, 0);
                        Vector3 inward = -a.r * (lo.x + hi.x) + Vector3.down * Mathf.Max(0, lo.y + hi.y - 2 * Spring);
                        float u0=VaultUvMetres[i],u1=VaultUvMetres[i+1];
                        inside.SetFace(Q(a, lo),Q(a, hi),Q(b, hi),Q(b, lo),inward,
                            new Vector2(u0,s*.57f),new Vector2(u1,s*.57f),
                            new Vector2(u1,kEnd*.57f),new Vector2(u0,kEnd*.57f));
                        inside.Paint(Exposure(s, lo.x, lo.y), Exposure(s, hi.x, hi.y), Exposure(kEnd, hi.x, hi.y), Exposure(kEnd, lo.x, lo.y));
                    }

                    inside.Face(a.At(-Inner, Formation), a.At(Inner, Formation),
                        b.At(Inner, Formation), b.At(-Inner, Formation), Vector3.up);
                    inside.Paint(Exposure(s, -Inner, Formation), Exposure(s, Inner, Formation), Exposure(kEnd, Inner, Formation), Exposure(kEnd, -Inner, Formation));
                }
                Lining(parent, $"Vault_{start}_{end}", inside, material);

            }

            void DressBanks(Transform stage)
            {
                var random = new System.Random(8224);
                for (int i = 0; i < 29; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1;
                    int s = random.Next(8201, 8243);
                    float x = side * (Shoulder(s, side) + .36f + (float)random.NextDouble() * 4.5f);
                    float y = Relief(s, x);
                    if (float.IsNaN(y)) continue;
                    Vector3 p = Section(s).At(x, y-.025f);
                    bool rock = i % 4 == 0;
                    Transform d = Model(stage, rock ? (i % 8 == 0 ? "WF_Rock_Outcrop_A" : "WF_Rock_Outcrop_B")
                        : "WF_Grass_Cluster_3D", "Bank_Edge_" + i, p.x, p.y, p.z, random.Next(360));
                    float scale = rock ? .16f + .15f * (float)random.NextDouble() : .65f + .65f * (float)random.NextDouble();
                    d.localScale *= scale;
                }
            }

            void InteriorLight(Transform stage)
            {
                // Soft, cool portal spill warms a little on stone. It is local to the isolated preview.
                Transform mouth = Stake(stage, "Preview_daylight_spill", West + 1);
                for (int j = -1; j <= 1; j += 2)
                {
                    var l = Node(mouth, "Broad_day_spill_" + j, j * 1.48f, 3.4f, 0).gameObject.AddComponent<Light>();
                    l.type = LightType.Spot;
                    l.transform.localRotation = Quaternion.LookRotation(new Vector3(-j * .085f, -.11f, -1f));
                    l.color = new Color(.67f, .77f, .88f);
                    l.intensity = 1.18f;
                    l.range = 34;
                    l.spotAngle = 58;
                    l.innerSpotAngle = 33;
                    l.shadows = LightShadows.None;
                }
                const string glowToken = "Songqiao_WarmLens_Local";
                var lensShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!lensShader) throw new InvalidOperationException("Missing URP fixture glass.");
                var glow = new Material(lensShader) { name = glowToken, hideFlags = HideFlags.DontSave };
                glow.SetColor("_BaseColor", new Color(1.52f, .96f, .55f));
                palette.Add(glowToken, glow);
                generated.Add(glow);
                for (int i = 0; i < ServiceLampOffsets.Length; ++i)
                {
                    int s = West + ServiceLampOffsets[i], sign = i % 2 == 0 ? 1 : -1;
                    Transform a = Stake(stage, "Preview_service_lamp_" + s, s);
                    Box(a, "Recessed_wall_plate", sign * 3.309f, 3.26f, 0, .105f, .237f, .224f,"Steel_Dark");
                    Box(a, "Corbel_connects_to_wall", sign * 3.216f, 3.251f, 0, .208f, .079f, .158f,"Steel_Dark");
                    Box(a, "Cable_shroud", sign * 3.10f, 3.24f, 0, .395f, .142f, .245f, "Steel_Dark");
                    Box(a, "Frosted_glass_luminous_face", sign * 3.005f, 3.162f, 0, .305f, .042f, .184f, glowToken);
                    var spot = Node(a, "Warm_walkway_pool", sign * 2.91f, 3.12f, .005f).gameObject.AddComponent<Light>();
                    spot.type = LightType.Spot;
                    spot.transform.localRotation = Quaternion.LookRotation(new Vector3(-sign * .42f, -.93f, -.24f));
                    spot.color = new Color(1, .78f, .52f);
                    spot.intensity = s < West + 45 ? 2.5f : 3.3f;
                    spot.spotAngle = 84;
                    spot.innerSpotAngle = 52;
                    spot.range = 8.3f;
                    spot.shadows = LightShadows.None;
                }
            }

            void CreateTieIn()
            {
                Survey();
                LocalMaterial(BankMaterial, "Grass_Slope", "Rock_Gorge", .16f);
                LocalMaterial(CollarMaterial, "Platform_Concrete", "Platform_Concrete", .11f);
                LocalMaterial(BoreMaterial, "Granite_Masonry", "Granite_Masonry", .14f);
                LocalMaterial(ServiceMaterial, "Platform_Concrete", "Platform_Concrete", .12f);
                LocalMaterial(JointMasonry, "Granite_Masonry", "Rock_Gorge", .14f);
                var stage = Stake(root.transform, "ChashanTieIn_K08200", Join);
                // The exact route start is also the root datum; descendants take route-local poses.
                var land = Node(stage, "DEM_ExistingRelief_v1_ReadOnly");
                var way = Node(stage, "ConnectingTrack_independent_not_operational");
                ContinuousPreviewTrack(way);
                ContinuousServicePath(way);
                Cut(land);
                var portal = Stake(stage, "WestPortal_K08224", West);
                Mouth(portal);
                Tunnel(stage, West, BoredStart, 1, CollarMaterial);
                for (int s = BoredStart; s < targetEnd; s += 112)
                    Tunnel(stage, s, Math.Min(targetEnd, s + 112), 2, BoreMaterial);

                for (int s = West; s < targetEnd; s += 120)
                    DrawDem(land, s, Math.Min(targetEnd, s + 120), 2, false);
                // No bounding wall at the east limit: it is a section cut with no verified portal.
                Transform boundary = Stake(stage, "EastPortal_PendingDEM", targetEnd);
                Box(boundary, "Dem_section_caption", 0, 7.20f, -.22f, 4.0f, 1.24f, .09f, "Platform_Concrete");
                Label(boundary, "资料边界", 0, 7.44f, -.277f, .42f, new Color(.19f, .23f, .22f), 0f);
                Label(boundary, "东洞门未定", 0, 6.95f, -.277f, .34f, new Color(.34f, .30f, .23f), 0f);
                Stake(stage, "ThinCover_Minimum", minCoverAt);
                Stake(stage, "DeepCover_Maximum", maxEarthAt);

                DressBanks(stage);
                InteriorLight(stage);

                // Cameras are transforms, not actual Cameras: the user's scene gets no new render source.
                View(stage, "Camera_WestPortal", 8213, -2.10f, 2.12f, 8224, .10f, 3.26f);
                View(stage, "Camera_Masonry_Detail", 8217, 2.15f, 2.20f, 8224, 2.65f, 3.76f);
                View(stage, "Camera_Transition_Interior", 8228, -.95f, 1.72f, 8268, .7f, 2.28f);
                View(stage, "Camera_DeepInterior", 8295, 1.10f, 1.66f, 8263, -.4f, 2.50f);
                View(stage, "Camera_Approach", 8198, -2.0f, 1.72f, 8224, .0f, 2.7f);
                View(stage, "Camera_Cut_Overview", 8196, -12.4f, 17.0f, 8223, .0f, 3.8f);
                View(stage, "Camera_Bore", 8251, -.9f, 1.68f, 8209, .3f, 2.1f);
                View(stage, "Camera_Unmeasured", targetEnd + 18, -7.0f, 13f, targetEnd, .0f, 8.0f);
                foreach(int s in new[]{8212,8220,8224,8228,8236,8245})
                    View(stage,$"Camera_Axis_K{s:00000}",s,0,2.28f,s+24,0,1.2f);
                CheckTieIn();
            }

            void View(Transform stage, string name, int s, float x, float y, int t, float tx, float ty)
            {
                Vector3 position = Section(s).At(x, y), target = Section(t).At(tx, ty);
                Transform camera = Node(stage, name);
                camera.localPosition = position;
                camera.localRotation = Quaternion.LookRotation(target - position, Vector3.up);
            }

            float FirstLiningHit(Ray probe)
            {
                float first = float.PositiveInfinity;
                foreach (MeshCollider c in lining)
                    if (c.bounds.SqrDistance(probe.origin) < 64f && c.Raycast(probe, out RaycastHit hit, 8f))
                        first = Mathf.Min(first, hit.distance);
                return first;
            }

            void CheckTieIn()
            {
                if (!root.transform.Find("ChashanTieIn_K08200/WestPortal_K08224") ||
                    !root.transform.Find("ChashanTieIn_K08200/EastPortal_PendingDEM") ||
                    Math.Abs(distance - (targetEnd - Join)) > .10f ||
                    Vector3.Distance(stub[stub.Length - 1].p, Section(Join).p) < .999f ||
                    Vector3.Distance(stub[stub.Length - 1].p, Section(Join).p) > 1.001f)
                    throw new InvalidOperationException("The preview lost its V1 seam, portal, or surveyed length.");

                if (LampBounce(West + 12, Inner, 2.64f) < .95f ||
                    LampBounce(West + 22, Inner, 2.64f) > .01f ||
                    LampBounce(West + 12, -Inner, 2.64f) > .01f ||
                    Exposure(West + 110, 0, 2).y >= .25f || Exposure(West, 0, 2).w <= .35f)
                    throw new InvalidOperationException("Songqiao fixture pools lost separation or daylight is leaking down the bore.");
                Physics.SyncTransforms();
                AuditPortalJoint();
                // Regression guard: the front headwall must be at the West stake, not one local offset further on.
                Transform portal = root.transform.Find("ChashanTieIn_K08200/WestPortal_K08224");
                Transform art = portal.Find("Blender_Metre_Overlay");
                var detail = art ? art.GetComponentsInChildren<MeshRenderer>() : Array.Empty<MeshRenderer>();
                if (detail.Length < 7 || art.GetComponentInChildren<Collider>())
                    throw new InvalidOperationException("Songqiao must retain the multi-part Blender overlay with no colliders.");
                int vertices = 0;
                float highest = float.NegativeInfinity, backward = float.PositiveInfinity, towardApproach = float.NegativeInfinity;
                foreach (var piece in art.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = piece.sharedMesh;
                    if (!mesh || !mesh.isReadable) throw new InvalidOperationException("Need readable Blender detail vertices for this review.");
                    foreach (Vector3 v in mesh.vertices)
                    {
                        Vector3 local = portal.InverseTransformPoint(piece.transform.TransformPoint(v));
                        if (Mathf.Abs(local.x) < GaugeX && local.y > .015f && local.y < GaugeY)
                            throw new InvalidOperationException("Imported Blender detail intrudes into Songqiao review gauge: " + piece.name);
                        highest = Mathf.Max(highest, local.y);
                        backward = Mathf.Min(backward, local.z);
                        towardApproach = Mathf.Max(towardApproach, local.z);
                        vertices++;
                    }
                }
                if (vertices < 2000 || highest < 6.52f || highest > 6.65f || backward > -8.5f || towardApproach < 5.15f)
                    throw new InvalidOperationException($"Blender portal does not match the 1m Unity basis: y={highest:F3}, z={backward:F3}..{towardApproach:F3}.");
                MeshCollider front = portal.Find("Native_elevation_headwall_infill").GetComponent<MeshCollider>();
                if (Mathf.Abs(portal.InverseTransformPoint(front.bounds.center).z) > .02f ||
                    !front.Raycast(new Ray(portal.TransformPoint(3.98f, 2.2f, 2f), -portal.forward), out var face, 3f) ||
                    Mathf.Abs(face.distance - 2f) > .02f)
                    throw new InvalidOperationException("West portal frontage is not at the K8+224 section.");
                int hitRoofs = 0, hitWalls = 0;
                foreach (int s in new[] { West + 1, BoredStart + 1, West + 26, minCoverAt, maxEarthAt, targetEnd - 1 })
                {
                    Frame f = Section(s);
                    foreach (float x in new[] { -GaugeX, 0f, GaugeX })
                    {
                        var roofRay = new Ray(root.transform.TransformPoint(f.At(x, .18f)), Vector3.up);
                        float first = FirstLiningHit(roofRay);
                        if (float.IsInfinity(first) || first + .18f < GaugeY)
                            throw new InvalidOperationException($"Missing or intruded vault at chainage {s} ({x:+0.00;-0.00;0} m).");
                        hitRoofs++;
                    }
                    foreach (float y in new[] { 1f, GaugeY })
                    {
                        for (int k = -1; k <= 1; k += 2)
                        {
                            var sideRay = new Ray(root.transform.TransformPoint(f.At(0, y)),
                                root.transform.TransformDirection(k * f.r));
                            float first = FirstLiningHit(sideRay);
                            if (float.IsInfinity(first) || first < GaugeX)
                                throw new InvalidOperationException($"Missing or intruded wall at chainage {s} (height {y:F2} m).");
                            hitWalls++;
                        }
                    }
                }

                Debug.Log($"WF_SONGQIAO_TIEIN_OK seam K8+200 / west K8+224 / bored K8+232–K{targetEnd / 1000}+{targetEnd % 1000:000}; " +
                    $"west crown cover {westRoof:F2} m, least bored crown cover {minCover:F2} m at s={minCoverAt}, " +
                    $"deepest center-to-surface {maxEarth:F2} m at s={maxEarthAt}; " +
                    $"static sample box ±{GaugeX:F2} m × {GaugeY:F2} m above rail, " +
                    $"{hitRoofs} mesh roof and {hitWalls} side rays, west face at its stake, profile corner spare {minGauge:F2} m. " +
                    $"Center DEM ends at K{rawEnd / 1000}+{rawEnd % 1000:000}; east portal deliberately unset. " +
                    $"Blender detail import {detail.Length} parts; visible vertex coordinates/gauge {vertices} vertices checked. " +
                    "Does not validate actual rolling stock dynamics, drainage, geotechnics or any operational route.", root);
            }
        }
    }
}
#endif
