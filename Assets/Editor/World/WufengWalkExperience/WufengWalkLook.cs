#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static RailwayRenaissance.World.EditorTools.WalkExperience.WufengWalkExperience;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    // The source meshes and material assets are read-only. Owned render slots,
    // fixture poses and cone shapes are restored by comparing their identities.
    internal sealed class WufengWalkLook : IDisposable
    {
        internal const string ShaderPath = "Assets/Editor/World/WufengWalkExperience/WufengWalkSurface.shader";
        static readonly float[] StandardLampS = { -46, -34, 16, 34, 48 };
        static readonly int[] EaveS = { -27, -21, -15 };
        readonly List<LightPose> lamps = new();
        readonly List<SurfaceBinding> surfaces = new();
        readonly Dictionary<Material, Material> created = new();
        readonly WufengWalkMesh masonry;
        readonly Transform station;
        readonly RailwayCorridorAlignment alignment;
        readonly Shader finish;
        readonly List<Material> lampSurfaces = new();
        readonly List<Material> eaveMaterials = new();
        bool eaveDrainage;
        internal bool EaveDrainage => eaveDrainage;
        bool benchFinish;
        bool platformEdge;
        internal bool PlatformEdge => platformEdge;
        readonly List<SurfaceBinding> edgeMaterials = new();
        readonly Dictionary<Material,Material> edgeClones = new();

        SurfaceBinding benchBinding;
        internal bool BenchFinish => benchFinish;
        readonly List<Material> benchMaterials = new();

        WufengLampLevel lampDriver;
        WufengExteriorGlassScope cabOnly;
        readonly Vector3 origin, right, along;
        readonly float y;
        int polePairs, eavePools, stoneSlots, asphaltSlots, roofSlots, coatSlots, glowSlots;
        bool disposed;

        internal string Diagnostics =>
            $"poles={polePairs}/5, under-roof pools={eavePools}/3, paved slots={stoneSlots}, asphalt slots={asphaltSlots}, roof slots={roofSlots}, coat slots={coatSlots}, lamp lens slots={glowSlots}, eave drainage={eaveDrainage}, bench={benchFinish}, edge={platformEdge}, meshes={masonry?.Diagnostics}";

        sealed class LightPose
        {
            internal Light Lamp;
            internal Transform Pole;
            internal Vector3 OriginalAt, TrialAt, OriginalPole, TrialPole;
            internal Quaternion OriginalTurn, TrialTurn;
            internal LightType OriginalType, TrialType;
            internal float OriginalRange, OriginalAngle, OriginalInner, TrialRange, TrialAngle, TrialInner;
            internal void Set()
            {
                if (Pole) Pole.position = TrialPole;
                Lamp.transform.SetPositionAndRotation(TrialAt, TrialTurn);
                if (TrialType != OriginalType) Lamp.type = TrialType;
                if (TrialRange != OriginalRange) Lamp.range = TrialRange;
                if (TrialAngle != OriginalAngle) Lamp.spotAngle = TrialAngle;
                if (TrialInner != OriginalInner) Lamp.innerSpotAngle = TrialInner;
            }
            internal void Restore()
            {
                if (Pole && Vector3.Distance(Pole.position, TrialPole) < .001f) Pole.position = OriginalPole;
                if (!Lamp) return;
                var t = Lamp.transform;
                if (Vector3.Distance(t.position, TrialAt) < .001f) t.position = OriginalAt;
                if (Quaternion.Angle(t.rotation, TrialTurn) < .05f) t.rotation = OriginalTurn;
                if (Mathf.Abs(Lamp.range - TrialRange) < .001f) Lamp.range = OriginalRange;
                if (Mathf.Abs(Lamp.innerSpotAngle - TrialInner) < .1f) Lamp.innerSpotAngle = OriginalInner;
                if (Mathf.Abs(Lamp.spotAngle - TrialAngle) < .1f) Lamp.spotAngle = OriginalAngle;
                if (Lamp.type == TrialType) Lamp.type = OriginalType;
            }
        }

        sealed class SurfaceBinding
        {
            internal MeshRenderer Renderer;
            internal Material[] Old, New;
            internal void Restore()
            {
                if (!Renderer) return;
                var current = Renderer.sharedMaterials;
                if (current.Length != Old.Length) return;
                bool touched = false;
                for (int i = 0; i < current.Length; ++i)
                {
                    if (current[i] == New[i] && New[i] != Old[i])
                    { current[i] = Old[i]; touched = true; }
                }
                if (touched) Renderer.sharedMaterials = current;
            }
        }

        internal WufengWalkLook(Scene scene, RailwayCorridorAlignment align, Transform root)
        {
            alignment = align;
            station = Find(scene, "Station_Wufeng");
            Need(station, "找不到唯一的原有雾峰站。");
            var deck = station.Find("Wufeng_Platform_Deck");
            Need(deck && deck.TryGetComponent<BoxCollider>(out _), "站台体积不匹配。");
            var spec = alignment.Stations.Single(s => s.stationId == "wufeng");
            var zero = alignment.SampleAt(spec.stopS);
            origin = zero.Position;
            right = Vector3.ProjectOnPlane(zero.Right, Vector3.up).normalized;
            along = Vector3.ProjectOnPlane(zero.Forward, Vector3.up).normalized;
            y = origin.y + spec.platformHeightAboveRail;
            Need(Mathf.Abs(spec.edgeOffsetFromCenterX - 2.15f) < .02f && Mathf.Abs(spec.platformWidth - 5f) < .02f &&
                 Mathf.Abs((float)spec.stopS) < .04f && Mathf.Abs(spec.platformHeightAboveRail - .55f) < .006f,
                 "站台的黄带依据过时，先不移动灯。");
            finish = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Need(finish && finish.isSupported && !ShaderUtil.ShaderHasError(finish), "局部地面材质不可用。");
            masonry = new WufengWalkMesh(root, "WF_Station_Rivets_and_PathEdges");
            try
            {
                Fixtures();
                BuildEaveDrain(deck.GetComponent<BoxCollider>());
                BuildBenchFinish(deck.GetComponent<BoxCollider>());
                Pavers();
                BuildPlatformEdge(deck.GetComponent<BoxCollider>());
                FixturesMaterial();
                AsphaltBase(scene);
                StageSigns();
                DrainVerge(scene);
                masonry.Flush();
                var fixtureState = new GameObject("WF Eave light state") { hideFlags = HideFlags.DontSave };
                fixtureState.transform.SetParent(root, false);
                lampDriver = fixtureState.AddComponent<WufengLampLevel>();
                lampDriver.Bind(lampSurfaces, lamps.Where(x=>x.TrialType==LightType.Spot).Select(x=>x.Lamp).ToArray());
                cabOnly = fixtureState.AddComponent<WufengExteriorGlassScope>();
                cabOnly.Bind(Find<WufengCorridorTrainBridge>(scene));
            }
            catch { Dispose(); throw; }
        }

        void Fixtures()
        {
            var source = station.Cast<Transform>().Where(t => t.name == "Warm_PointLight")
                .Select(t => t.GetComponent<Light>()).Where(l => l && l.type == LightType.Point).ToArray();
            Light At(Vector3 pos)
            {
                var found = source.Where(l => Vector3.Distance(l.transform.position, pos) < .045f).ToArray();
                Need(found.Length == 1 && !lamps.Any(p => p.Lamp == found[0]), "灯具与原光源不能一一对应。");
                return found[0];
            }

            foreach (float s in StandardLampS)
            {
                var pole = station.Find("Wufeng_Lamp_" + (int)s);
                Need(pole && pole.GetComponentsInChildren<Collider>(true).Length == 0, "立灯缺失或已具有碰撞体。");
                float r = Vector3.Dot(pole.position - origin, right);
                Need(Mathf.Abs(Vector3.Dot(pole.position - origin, along) - s) < .06f, "立灯的沿线位置已变。");
                if (Mathf.Abs(r - 3.35f) < .019f) continue; // Equivalent project change was already made elsewhere.
                Need(Mathf.Abs(r - 2.85f) < .019f, "某盏立灯横距已变，不能套旧建议。");
                var light = At(pole.position - right * .48f + Vector3.up * 3.60f);
                Shift(light, pole, right * .50f, light.range, LightType.Point, light.transform.rotation,
                    light.spotAngle, light.innerSpotAngle);
                polePairs++;
            }
            foreach (var s in EaveS)
            {
                var canopy = station.Find("Wufeng_Canopy_" + s);
                Need(canopy && Mathf.Abs(Vector3.Dot(canopy.position - origin, right) - 6.05f) < .06f,
                    "雨棚原柱不匹配。");
                var lamp = At(canopy.position - right * 2.15f + Vector3.up * 2.55f);
                // Relens the existing three emitters, leaving their weather/day enable and gain untouched.
                // Soft spill falls along the deck, not across the beam or into the valley.
                Quaternion down = Quaternion.LookRotation((Vector3.down + right * .09f).normalized, along);
                Shift(lamp, null, Vector3.zero, 8.1f, LightType.Spot, down, 103f, 54f);
                eavePools++;

                // Base plate and rivets over an existing pedestal: shallow details add no collision.
                var at = canopy.position;
                var slate = masonry.Asset("StoneTrim", new Color(.28f,.30f,.29f));
                var iron = masonry.Asset("RustIronA", new Color(.24f,.29f,.27f));
                var floorRing = masonry.Asset("Granite_Masonry", new Color(.41f,.39f,.34f));
                var rot = Quaternion.LookRotation(along, Vector3.up);
                masonry.Box(at + Vector3.up * .316f, new Vector3(.226f,.024f,.226f), rot, iron);
                masonry.Box(at + Vector3.up * .075f, new Vector3(.351f,.020f,.351f), rot, floorRing);
                for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                {
                    var rivet = at + right * (i * .088f) + along * (j * .088f) + Vector3.up * .335f;
                    masonry.Box(rivet, new Vector3(.024f,.019f,.024f), rot * Quaternion.Euler(0,25,0), slate);
                }
            }
        }

        void BuildEaveDrain(BoxCollider deck)
        {
            // Survey of the actual Blender Bay FBX, checked against live Unity render bounds:
            // land-side tile lip R6.723, local roof height 3.138..3.258. Don't plaster the
            // feature onto any alternate-looking canopy and never create obstructions.
            if(!deck || !deck.enabled || Mathf.Abs(deck.bounds.max.y-y)>.013f) return;
            foreach(int s in EaveS)
            {
                var node=station.Find("Wufeng_Canopy_"+s);
                if(!node || !node.TryGetComponent<MeshRenderer>(out var rb))
                {
                    var all=node ? node.GetComponentsInChildren<MeshRenderer>() : null;
                    if(all==null||all.Length!=1)return;
                    rb=all[0];
                }
                var b=rb.bounds;
                float r=Vector3.Dot(b.center-origin,right)+Mathf.Abs(right.x)*b.extents.x+Mathf.Abs(right.z)*b.extents.z;
                if(Mathf.Abs(r-6.723f)>.028f || Mathf.Abs(b.max.y-y-3.5816f)>.039f)return;
            }
            float safeR=6.84f,safeH=3.28f;
            var footRay=origin+along*(-21.0f)+right*6.62f;
            var ray=new Vector3(footRay.x,y+1.64f,footRay.z);
            if(!Physics.Raycast(ray,Vector3.down,out var floor,1.69f,~0,QueryTriggerInteraction.Ignore)
                || floor.collider!=deck || Mathf.Abs(floor.point.y-y)>.015f)return;

            int before=masonry.Triangles;
            Vector3 D(float s,float r,float h)=>new(origin.x+along.x*s+right.x*r,y+h,origin.z+along.z*s+right.z*r);
            var beforeColors=new []
            {
                new Color(.383f,.396f,.374f), // aged zinc, not brushed aluminium
                new Color(.283f,.307f,.287f), // dark lap joints and iron brackets
                new Color(.237f,.248f,.222f)  // recessed grate and spout wall
            };
            foreach(var tint in beforeColors)
            {
                var mat=new Material(finish){name="WF eave drainage "+eaveMaterials.Count,hideFlags=HideFlags.HideAndDontSave};
                mat.SetColor("_Colour",tint);
                mat.SetFloat("_SurfaceMode",3f);
                mat.SetVector("_Frame",new Vector4(origin.x,origin.z,right.x,right.z));
                mat.SetVector("_Chain",new Vector4(along.x,along.z,0,0));
                eaveMaterials.Add(mat);
            }
            var zinc=eaveMaterials[0]; var iron=eaveMaterials[1]; var recess=eaveMaterials[2];

            // 18 m of one continuous land-side gutter, gently pitched from both
            // ends into the bay on the central steel post. Sleepy colours, real edges.
            const float mouthR=6.765f;
            float Height(float s)=>3.230f+Mathf.Abs(s+21f)*.0031f;
            Vector3 Gut(float s,int k,bool inside)
            {
                float angle=Mathf.PI*k/10f;
                float breadth=inside?.0735f:.080f;
                float depth=inside?.0700f:.077f;
                float rise=Height(s)-Mathf.Sin(angle)*depth;
                var point=D(s,mouthR-Mathf.Cos(angle)*breadth,rise);
                Need(Vector3.Dot(point-origin,right) <= safeR+.006f && rise<=safeH,
                    "檐沟超出测得轮廓");
                return point;
            }

            float[] segments={-29.99f,-28.90f,-27.5f,-26.1f,-24.04f,-22.9f,-21.48f,
                              -21.0f,-20.52f,-19.1f,-17.97f,-16.2f,-14.9f,-13.05f,-12.01f};
            for(int i=0;i<segments.Length-1;++i)
            {
                float a=segments[i],b=segments[i+1];
                for(int k=0;k<10;++k)
                {
                    masonry.Face(zinc,Gut(a,k,false),Gut(b,k,false),Gut(b,k+1,false),Gut(a,k+1,false));
                    masonry.Face(zinc,Gut(a,k,true),Gut(a,k+1,true),Gut(b,k+1,true),Gut(b,k,true));
                }
                foreach(int e in new[]{0,10})
                    masonry.Face(iron,Gut(a,e,false),Gut(b,e,false),Gut(b,e,true),Gut(a,e,true));
            }
            foreach(float end in new[]{segments[0],segments[^1]})
                for(int k=0;k<10;++k)
                {
                    var cen=D(end,mouthR,Height(end));
                    var a=Gut(end,k,false);var b=Gut(end,k+1,false);
                    masonry.Face(zinc,cen,a,b);masonry.Face(zinc,cen,b,a);
                }

            Quaternion axis=Quaternion.LookRotation(along,Vector3.up);
            void Bar(Vector3 a,Vector3 b,float thick,float dep,Material m)
            {
                var len=Vector3.Distance(a,b);
                masonry.Box((a+b)*.5f,new Vector3(thick,dep,len),
                    Quaternion.LookRotation((b-a)/len,along),m);
            }
            foreach(int t in EaveS)
            {
                // Bolt from the real cantilever at R~6.49. Brackets reach the curve,
                // rather than floating just under a stitched-looking gutter.
                Bar(D(t,6.480f,3.277f),D(t,6.734f,3.178f),.028f,.032f,iron);
                Bar(D(t,6.545f,3.222f),D(t,6.788f,3.163f),.027f,.019f,iron);
                masonry.Box(D(t,6.482f,3.274f),new Vector3(.036f,.063f,.092f),axis,iron);
                masonry.Box(D(t,6.745f,3.178f),new Vector3(.105f,.024f,.058f),axis,iron);
            }

            var pipe=new [] {D(-21.00f,mouthR,3.166f),D(-21.00f,mouthR,3.009f),
                D(-21.00f,6.697f,2.919f),D(-21.00f,6.515f,2.749f),
                D(-21.00f,6.275f,2.557f),D(-21.00f,6.189f,2.449f),D(-21.00f,6.185f,2.377f),
                D(-21.00f,6.185f,.487f),D(-21.00f,6.221f,.409f),D(-21.00f,6.282f,.337f),
                D(-21.00f,6.282f,.210f),D(-21.00f,6.321f,.148f),D(-21.00f,6.418f,.102f),
                D(-21.00f,6.488f,.098f)};
            Vector3 PipeRing(int j,int k,float radius)
            {
                var tangent=(pipe[Mathf.Min(j+1,pipe.Length-1)]-pipe[Mathf.Max(j-1,0)]).normalized;
                Vector3 radial=Vector3.Cross(along,tangent).normalized;
                float f=Mathf.PI*2f*(k%12)/12f;
                return pipe[j]+radius*(Mathf.Cos(f)*along+Mathf.Sin(f)*radial);
            }
            for(int i=0;i<pipe.Length-1;++i)
                for(int k=0;k<12;++k)
                    masonry.Face(zinc,PipeRing(i,k,.040f),PipeRing(i+1,k,.040f),
                        PipeRing(i+1,k+1,.040f),PipeRing(i,k+1,.040f));
            int lip=pipe.Length-1;
            for(int k=0;k<12;++k)
            {
                masonry.Face(iron,PipeRing(lip,k,.041f),PipeRing(lip,k+1,.041f),
                    PipeRing(lip,k+1,.034f),PipeRing(lip,k,.034f));
                var cross=Vector3.Cross(pipe[lip]-pipe[lip-1],along).normalized;
                var back=pipe[lip]-(pipe[lip]-pipe[lip-1]).normalized*.045f-cross*.001f;
                masonry.Face(recess,PipeRing(lip,k,.034f),PipeRing(lip,k+1,.034f),back);
            }
            foreach(float h in new[]{.57f,1.32f,2.18f})
            {
                var pos=D(-21.0f,6.185f,h);
                // two short clamp jaws and the locating strap on the existing post.
                masonry.Box(pos-right*.060f,new Vector3(.052f,.023f,.114f),axis,iron);
                for(int k=0;k<12;++k)
                {
                    Vector3 R(int i,float yy) => pos+Vector3.up*yy+
                        .044f*(Mathf.Cos(i*Mathf.PI/6f)*along+Mathf.Sin(i*Mathf.PI/6f)*right);
                    masonry.Face(iron,R(k,-.011f),R(k+1,-.011f),R(k+1,.011f),R(k,.011f));
                }
            }

            // Visual recess only: all metal here is within 8 mm of the existing
            // physical paved level, not a new collider, drain hole or mouse step.
            var lidAt=D(-21f,6.662f,.0039f);
            masonry.Box(lidAt,new Vector3(.336f,.0028f,.157f),axis,recess);
            foreach(int n in new[]{-1,1})
            {
                masonry.Box(lidAt+along*(.075f*n)+Vector3.up*.0022f,new Vector3(.353f,.0033f,.013f),axis,iron);
                masonry.Box(lidAt+right*(.171f*n)+Vector3.up*.0022f,new Vector3(.013f,.0033f,.158f),axis,iron);
            }
            for(int k=-4;k<=4;++k)
                masonry.Box(lidAt+right*(k*.033f)+Vector3.up*.0025f,new Vector3(.009f,.0038f,.144f),axis,zinc);
            int count=masonry.Triangles-before;
            Need(count<1600 && count>500,"棚后排水预览超预算或模型缺失");
            eaveDrainage=true;
            Debug.Log($"[WF_WALK_EAVE] three real canopy bounds verified; floor={deck.name} exact; 17.98 m gutter; " +
                      $"land edge only; drain height=8.3mm max; added tris={count}; zero new lights/colliders.");
        }

        void BuildBenchFinish(BoxCollider deck)
        {
            // Only the existing bench under the west canopy, surveyed from its original
            // 1.74 m bamboo/green steel FBX. Other benches and existing sign/edge aren't rebound.
            var bench=station.Find("Wufeng_Bench_-20");
            if(!bench || !deck || bench.GetComponentsInChildren<Collider>(true).Length!=0) return;
            var meshes=bench.GetComponentsInChildren<MeshRenderer>();
            if(meshes.Length!=1)return;
            var renderer=meshes[0];
            var b=renderer.bounds;
            var p=bench.position-origin;
            float length=Mathf.Abs(along.x)*b.size.x+Mathf.Abs(along.z)*b.size.z;
            if(Mathf.Abs(length-1.740f)>.024f || Mathf.Abs(b.max.y-y-.9075f)>.028f ||
                Mathf.Abs(Vector3.Dot(p,along)+20f)>.018f ||
                Mathf.Abs(Vector3.Dot(p,right)-5.20f)>.018f||
                Mathf.Abs(p.y-(y-origin.y))>.010f)return;
            var old=renderer.sharedMaterials;
            var n=(Material[])old.Clone();
            int bamboo=Array.FindIndex(old,x=>x && x.name.Split(' ')[0] is "Mat_Bamboo" or "Wufeng_Bamboo" or "Wufeng_Bamboo_Basket");
            int green=Array.FindIndex(old,x=>x && x.name.Split(' ')[0] is "Mat_LampGreen" or "Wufeng_LampGreen");
            if(old.Length!=2||bamboo<0||green<0||bamboo==green)return;

            Vector3 P(float s,float r,float h) =>
                new (bench.position.x+along.x*s+right.x*r,y+h,bench.position.z+along.z*s+right.z*r);
            float[] bows={-.74f,0,.74f};
            float[] ends={-.230f,.240f}; // mirror of Blender's surveyed X
            foreach(float s in bows)
            foreach(float r in ends)
            {
                if(!Physics.Raycast(P(s,r,.183f),Vector3.down,out var support,.217f,~0,
                    QueryTriggerInteraction.Ignore)||support.collider!=deck||Mathf.Abs(support.point.y-y)>.012f)
                    return;
            }

            var baseColors=new []
            {
                new Color(.64f,.475f,.294f), // washed bamboo, keeps the installed warm character
                new Color(.178f,.303f,.248f), // existing green frame role, no more shine than bamboo
                new Color(.277f,.262f,.225f), // patinated fasteners, thin old damp edges
                new Color(.138f,.136f,.107f)
            };
            for(int i=0;i<baseColors.Length;++i)
            {
                var mat=new Material(finish){name="WF lone bench finish "+i,hideFlags=HideFlags.HideAndDontSave};
                mat.SetColor("_Colour",baseColors[i]);
                mat.SetFloat("_SurfaceMode",5+i);
                mat.SetVector("_Frame",new Vector4(origin.x,origin.z,right.x,right.z));
                mat.SetVector("_Chain",new Vector4(along.x,along.z,0f,0f));
                mat.SetFloat("_BenchDeck",y);
                benchMaterials.Add(mat);
            }
            n[bamboo]=benchMaterials[0];n[green]=benchMaterials[1];
            benchBinding=new SurfaceBinding{Renderer=renderer,Old=old,New=n};
            surfaces.Add(benchBinding);
            renderer.sharedMaterials=n;

            // Stock slats are already beveled. Add only small screws where they meet the
            // two real outside supports; the native beam/gaps/fasteners-under-seat stay.
            var ring=benchMaterials[2];var cut=benchMaterials[3];
            Quaternion axis=Quaternion.LookRotation(along,Vector3.up);
            void Mark(Vector3 at,Vector3 normal,float dia,int index)
            {
                var tangent=(along+normal*.003f).normalized;
                var cross=Vector3.Cross(normal,tangent).normalized;
                Vector3 A(int k,float r,float hh) => at+hh*normal+
                    r*(Mathf.Cos(k*Mathf.PI/4f)*tangent+Mathf.Sin(k*Mathf.PI/4f)*cross);
                const float thick=.0015f;
                for(int k=0;k<8;++k)
                {
                    masonry.Face(ring,A(k,dia*.505f,0),A(k+1,dia*.505f,0),A(k+1,dia*.484f,thick),A(k,dia*.484f,thick));
                    masonry.Face(ring,at+normal*thick,A(k,dia*.484f,thick),A(k+1,dia*.484f,thick));
                }
                // Cross slot is resolved at mouse scale, naturally lost from 3 m.
                var qp=Quaternion.LookRotation(normal,tangent)*Quaternion.Euler(0,0,(index*47)%22-11);
                masonry.Box(at+normal*.0018f,new Vector3(.0018f,dia*.641f,.0004f),qp,cut);
                if(index%3!=2)
                    masonry.Box(at+normal*.0018f,new Vector3(dia*.581f,.0018f,.0004f),qp,cut);
            }
            int first=masonry.Triangles;
            int key=0;
            foreach(float s in new[]{-.738f,.737f})
            {
                foreach(float r in new[]{-.177f,-.068f,.043f,.151f})
                    Mark(P(s,r,.4725f),Vector3.up,.0183f+(key%3)*.0010f,key++);
                foreach(var v in new[]{(r:.1745f,h:.600f),(r:.2015f,h:.731f),(r:.2285f,h:.861f)})
                    Mark(P(s,v.r,v.h),-right,.0167f+(key%2)*.0006f,key++);
            }
            foreach(float s in bows)
            foreach(float r in ends)
            {
                var pad=P(s,r,-.0007f);
                // This has only a 3.8mm visible lip. It joins the base of the existing
                // tubular leg to the existing paver rather than painting a floating block.
                masonry.Box(pad,new Vector3(.082f,.0090f,.085f),axis,cut);
                masonry.Box(pad+Vector3.up*.0026f,new Vector3(.067f,.0044f,.071f),axis,ring);
            }
            int tris=masonry.Triangles-first;
            Need(tris>=250 && tris<1250,"长椅细节预算不符。");
            benchFinish=true;
            Debug.Log($"[WF_WALK_BENCH] unique existing K-20 / seven slats; {key} heads; " +
                      $"six exact platform contact rays; {tris} added tris; native bench mesh intact; 0 colliders.");
        }

        internal void SetBenchVisible(bool shown)
        {
            // Native camera A/B: only this one bench's material slots and its new
            // renderers change. The live weather, R4 eave and pre-existing benches stay.
            if(!benchFinish || benchBinding==null || !benchBinding.Renderer)return;
            if(!shown)benchBinding.Restore();
            else
            {
                var current=benchBinding.Renderer.sharedMaterials;
                if(current.Length==benchBinding.Old.Length)
                {
                    for(int k=0;k<current.Length;++k)
                        if(current[k]==benchBinding.Old[k])
                            current[k]=benchBinding.New[k];
                    benchBinding.Renderer.sharedMaterials=current;
                }
            }
            foreach(Transform r in masonry.Root)
                if(r.TryGetComponent<MeshRenderer>(out var child) && benchMaterials.Contains(child.sharedMaterial))
                    child.enabled=shown;
        }

        internal const string EdgeProofRejectKey = "RR.WF.WalkExperience.SoloQA.RejectEdgeMesh";
        const string PlatformMeshGuid = "46442c980b6229f4ab75eda19fc9d918";
        static readonly string[] EdgeSlotNames =
            { "Wufeng_StoneTrim","Wufeng_FieldStoneA","Wufeng_FieldStoneB","Wufeng_FieldStoneC" };

        void BuildPlatformEdge(BoxCollider deck)
        {
            // The copied AnimeStation path preserves original face/slots. Stage both
            // sections and exact compiled native bindings before touching any renderer.
            var staged=new List<SurfaceBinding>();
            bool accepted=false;
            try
            {
                const string path="Assets/Editor/World/WufengWalkExperience/WufengPlatformEdgeFinish.shader";
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
                Need(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),
                    "站台压顶 Shader 不可用。");
                Need(deck && deck.enabled && Mathf.Abs(deck.bounds.max.y-y)<=.014f,
                    "原站台边缘高度已改变。");
                bool rejectForTest=Application.isBatchMode && SessionState.GetBool(EdgeProofRejectKey,false);
                for(int section=8;section<=9;++section)
                {
                    // Reject the second section in batch to test undoing the first staged copies.
                    string expectedGuid=rejectForTest && section==9?"native-guid-mismatch-fixture":PlatformMeshGuid;
                    var node=station.Find("Wufeng_PlatSec_"+section.ToString("D2"));
                    Need(node && Mathf.Abs(Vector3.Dot(node.position-origin,along)-(section*10f-50f))<=.025f &&
                            Mathf.Abs(Vector3.Dot(node.position-origin,right)-2.15f)<=.025f,
                        "原站台压顶段坐标已改变。");
                    var render=node.GetComponentsInChildren<MeshRenderer>();
                    var mesh=render.Length==1 ? render[0].GetComponent<MeshFilter>() : null;
                    Need(mesh && mesh.sharedMesh && string.Equals(
                          AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mesh.sharedMesh)),
                          expectedGuid,StringComparison.Ordinal),"原站台压顶网格不是已验收原件。");
                    var r=render[0];var old=r.sharedMaterials;
                    var next=Enumerable.Range(0,old.Length)
                        .Where(idx=>old[idx] && EdgeSlotNames.Contains(NativeName(old[idx]))).ToArray();
                    Need(next.Length==4 && next.Select(i=>NativeName(old[i])).Distinct().Count()==4 &&
                            old.Count(m=>m && NativeName(m)=="Wufeng_Tactile_Yellow")==1,
                        "原站台石槽或黄带材质名称不再一一对应。");
                    var n=(Material[])old.Clone();
                    foreach(int i in next)
                    {
                        var m=old[i];
                        Need(m.shader && m.shader.name=="RailwayRenaissance/AnimeStation" &&
                            m.HasProperty("_WorldTone") && m.GetFloat("_WorldTone")>=.5f,
                            "站台原石槽材质变体已改变。");
                        if(!edgeClones.TryGetValue(m,out var copy))
                        {
                            copy=new Material(m){name="WF surveyed local stone "+m.name,hideFlags=HideFlags.HideAndDontSave};
                            edgeClones.Add(m,copy);
                            int queue=m.renderQueue;
                            copy.shader=shader;
                            copy.renderQueue=queue;
                            copy.SetVector("_CopingWorldFrame",new Vector4(origin.x,origin.z,right.x,right.z));
                            copy.SetVector("_CopingChain",new Vector4(along.x,along.z,0,0));
                            copy.SetVector("_CopingDatum",new Vector4(origin.y,NativeName(m)=="Wufeng_StoneTrim"?1f:0f,0,0));
                            ShaderUtil.CompilePass(copy,0,true);
                            Need(!ShaderUtil.ShaderHasError(shader),"站台压顶 ForwardLit 原生变体无法编译。");
                        }
                        n[i]=copy;
                    }
                    staged.Add(new SurfaceBinding{Renderer=r,Old=old,New=n});
                }
                foreach(var b in staged)
                {
                    edgeMaterials.Add(b);
                    surfaces.Add(b);
                    b.Renderer.sharedMaterials=b.New;
                }
                platformEdge=accepted=true;
                Debug.Log($"[WF_WALK_COPING] native sections 08/09; {edgeMaterials.Count} batches, {edgeClones.Count} local copies; " +
                          "17.55 m bounded fade; tactile/rails original; added meshes, vertices, and collisions = 0.");
            }
            catch(Exception e) when(e is InvalidOperationException || e is ArgumentException || e is UnityException)
            {
                Debug.LogWarning("[WF_WALK_COPING] R5 fallback; " + e.Message);
            }
            finally
            {
                if(!accepted)
                {
                    for(int i=edgeMaterials.Count-1;i>=0;--i)
                    {
                        edgeMaterials[i].Restore();
                        surfaces.Remove(edgeMaterials[i]);
                    }
                    edgeMaterials.Clear();
                    foreach(var m in edgeClones.Values) DestroyTransient(m);
                    edgeClones.Clear();
                }
            }
            static string NativeName(Material m)=>m.name.Split(' ')[0];
        }
        
        internal void SetEdgeVisible(bool shown)
        {
            foreach(var b in edgeMaterials)
            {
                if(!b.Renderer)continue;
                if(!shown){b.Restore();continue;}
                var now=b.Renderer.sharedMaterials;
                if(now.Length!=b.Old.Length)continue;
                for(int i=0;i<now.Length;++i)
                    if(now[i]==b.Old[i])now[i]=b.New[i];
                b.Renderer.sharedMaterials=now;
            }
        }

        void Shift(Light lamp, Transform pole, Vector3 delta, float range, LightType type,
            Quaternion direction, float angle, float inner)
        {
            var pose = new LightPose
            {
                Lamp = lamp, Pole = pole,
                OriginalPole = pole ? pole.position : default, TrialPole = pole ? pole.position + delta : default,
                OriginalAt = lamp.transform.position, TrialAt = lamp.transform.position + delta,
                OriginalTurn = lamp.transform.rotation, TrialTurn = direction,
                OriginalType = lamp.type, TrialType = type, OriginalRange = lamp.range, TrialRange = range,
                OriginalAngle = lamp.spotAngle, TrialAngle = angle,
                OriginalInner = lamp.innerSpotAngle, TrialInner = inner
            };
            lamps.Add(pose);
            pose.Set();
        }

        void Pavers()
        {
            for (int i = 0; i < 11; ++i)
            {
                var tile = station.Find("Wufeng_PlatSec_" + i.ToString("D2"));
                Need(tile, "缺少原站台板件 " + i);
                foreach (var r in tile.GetComponentsInChildren<MeshRenderer>(true)) Paint(r, 0);
            }
            Need(stoneSlots > 0, "没有匹配原地面的 Paver 材质槽。");
        }

        void AsphaltBase(Scene scene)
        {
            var slab = Find(scene, "Crossing_Road_Slab");
            if (slab && slab.TryGetComponent<MeshRenderer>(out var renderer)) Paint(renderer, 1);
        }

        void FixturesMaterial()
        {
            foreach (var s in EaveS)
            {
                var roof=station.Find("Wufeng_Canopy_"+s);
                foreach (var r in roof.GetComponentsInChildren<MeshRenderer>())
                {
                    Paint(r,2); Paint(r,3); Paint(r,4);
                }
            }
            foreach (int s in StandardLampS)
            {
                var pole=station.Find("Wufeng_Lamp_"+s);
                if (pole) foreach (var r in pole.GetComponentsInChildren<MeshRenderer>()) Paint(r,3);
            }
        }

        void Paint(MeshRenderer renderer, int mode)
        {
            var old = renderer.sharedMaterials;
            var dst = (Material[])old.Clone();
            bool found = false;
            for (int i = 0; i < old.Length; ++i)
            {
                var slot = old[i];
                if (!slot) continue;
                string label = slot.name.Split(' ')[0];
                if (mode == 0 && label is not ("Wufeng_PaverA" or "Wufeng_PaverB" or "Wufeng_PaverC"))
                    continue;
                if (mode == 2 && label != "Wufeng_Jiangnan_Tile") continue;
                if (mode == 3 && label is not ("Wufeng_Steel_Dark" or "Wufeng_LampGreen")) continue;
                if (mode == 4 && label != "Wufeng_Lamp_Warm") continue;
                if (!created.TryGetValue(slot, out var sample))
                {
                    var stock = slot.HasProperty("_BaseColor") ? slot.GetColor("_BaseColor") :
                        slot.HasProperty("_Color") ? slot.GetColor("_Color") : Color.gray;
                    var preferred = mode switch
                    {
                        1 => new Color(.24f,.255f,.272f),
                        2 => new Color(.324f,.337f,.352f),
                        3 => label=="Wufeng_LampGreen" ? new Color(.179f,.287f,.238f) :
                            new Color(.246f,.265f,.272f),
                        4 => new Color(.86f,.71f,.47f),
                        _ => new Color(.52f,.515f,.48f)
                    };
                    sample = new Material(finish)
                    {
                        hideFlags = HideFlags.HideAndDontSave, name = "WF local " + label
                    };
                    sample.SetColor("_Colour", Color.Lerp(preferred, stock, mode == 0 ? .44f : mode == 2 ? .045f : .22f));
                    sample.SetFloat("_SurfaceMode", mode);
                    if (mode==0 && eaveDrainage) sample.SetFloat("_PhysicalDrain",1);
                    sample.SetVector("_Frame", new Vector4(origin.x, origin.z, right.x, right.z));
                    sample.SetVector("_Chain", new Vector4(along.x, along.z, 0, 0));
                    created.Add(slot, sample);
                    if (mode == 0 || mode == 4) lampSurfaces.Add(sample);
                }
                dst[i] = sample;
                if (mode == 1) asphaltSlots++; else if (mode == 2) roofSlots++; else if (mode == 3) coatSlots++; else if (mode == 4) glowSlots++; else stoneSlots++;
                found = true;
            }
            if (!found) return;
            surfaces.Add(new SurfaceBinding { Renderer = renderer, Old = old, New = dst });
            renderer.sharedMaterials = dst;
        }

        void StageSigns()
        {
            // Don't change the authored text/sign orientation. Add attachment points to existing iron posts.
            var mat = masonry.Asset("Steel", new Color(.26f, .29f, .28f));
            var rot = Quaternion.LookRotation(along, Vector3.up);
            foreach(int s in new[]{-38,26})
            {
                var sign = station.Find("Wufeng_Sign_" + s);
                if (!sign || Mathf.Abs(Vector3.Dot(sign.position-origin,right)-3.35f) > .025f) continue;
                // There are two feet along the sign. This fin sits behind the readable face.
                var at = sign.position + right * .04f;
                for (int side = -1; side <= 1; side += 2)
                    masonry.Box(at + along * (side * .91f) + Vector3.up * .019f,
                        new Vector3(.19f,.038f,.23f),rot,mat);
            }
        }

        void DrainVerge(Scene scene)
        {
            var slab = Find(scene, "Crossing_Road_Slab");
            if (!slab || !slab.TryGetComponent<BoxCollider>(out var col) ||
                Mathf.Abs(col.bounds.size.z - 5.4f) > .02f) return;
            var gravel = masonry.Asset("FieldStoneB", new Color(.27f,.275f,.242f));
            var light = masonry.Asset("FieldStoneC", new Color(.41f,.385f,.32f));
            var rnd = new System.Random(18567);
            var rot = Quaternion.LookRotation(right,Vector3.up);
            for (int side = -1; side <= 1; side += 2)
            {
                // Broken gravel at field edge, outside the drivable slab, clear of the crossing's signal housings.
                for (int i = 0; i < 24; ++i)
                {
                    float r = side * (12.1f + i * .49f) + (float)rnd.NextDouble() * .10f;
                    float s = 185 + side * (2.91f + (float)rnd.NextDouble() * .22f);
                    Vector3 pos = At(alignment,s,r);
                    if (side > 0 && r > 18.4f && r < 21.1f) continue; // P10 and mapped H01 spur.
                    var ray = pos + Vector3.up * (3.2f + .12f*i);
                    if (!Physics.Raycast(ray, Vector3.down, out var hit, 8.5f, ~0, QueryTriggerInteraction.Ignore)
                        || hit.collider == col || !(hit.collider is TerrainCollider)) continue;
                    float width = .09f + (float)rnd.NextDouble() * .12f;
                    if (hit.normal.y < .74f) continue;
                    masonry.Box(hit.point + Vector3.up * .004f,new Vector3(width,.032f,width*.80f),
                        rot * Quaternion.Euler(0,(float)rnd.NextDouble()*115,0),
                        i % 5 == 2 ? light : gravel);
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = surfaces.Count - 1; i >= 0; --i) surfaces[i].Restore();
            for (int i = lamps.Count - 1; i >= 0; --i) lamps[i].Restore();
            if (cabOnly) cabOnly.Restore();
            if (lampDriver) HideAndDestroy(lampDriver.gameObject);
            foreach (var m in created.Values) DestroyTransient(m);
            foreach (var m in eaveMaterials) DestroyTransient(m);
            foreach (var m in benchMaterials) DestroyTransient(m);
            foreach (var m in edgeClones.Values) DestroyTransient(m);
            masonry?.Dispose();
        }
    }

    // This preview scopes the cab-only rain overlay to the cab. No other rain,
    // puddle, light, transparency or weather setting is affected. Renderer state
    // returns intact when the preview is off or the player enters the cab.
    internal sealed class WufengExteriorGlassScope : MonoBehaviour
    {
        WufengCorridorTrainBridge walker;
        Renderer overlay;
        bool? old;
        internal static Renderer CurrentOverlay()
        {
            var weather = CabWindshieldWeather.Current;
            if (!weather) return null;
            var r = weather.transform.Find("CabWindshieldWeatherOverlay")?.GetComponent<MeshRenderer>();
            return r && r.sharedMaterial && r.sharedMaterial.shader &&
                   r.sharedMaterial.shader.name=="RailwayRenaissance/CabWindshieldWeather" ? r : null;
        }

        internal void Bind(WufengCorridorTrainBridge bridge) {walker=bridge; Refresh();}
        void LateUpdate() => Refresh();
        void OnDisable() => Restore();

        void Refresh()
        {
            if (!overlay)
            {
                overlay=CurrentOverlay();
                old = overlay ? overlay.forceRenderingOff : (bool?)null;
            }
            if (!overlay || !walker || !old.HasValue) return;
            var wanted=old.Value || walker.IsWorldWalking || walker.IsFreeFlying;
            if (overlay.forceRenderingOff != wanted) overlay.forceRenderingOff=wanted;
        }

        internal void Restore()
        {
            if (overlay && old.HasValue) overlay.forceRenderingOff=old.Value;
            overlay=null;
            old=null;
        }
    }

    // Read the authoritative lamps. These floats go only to this opt-in's materials,
    // once on a meaningful change; no bakes, world globals or extra realtime lights.
    internal sealed class WufengLampLevel : MonoBehaviour
    {
        IReadOnlyList<Material> mats;
        Light[] lamps;
        Vector3 prior = new(-1,-1,-1);
        static readonly int Level = Shader.PropertyToID("_LampLevel");
        internal void Bind(IReadOnlyList<Material> m, Light[] source)
        { mats = m; lamps = source; Sync(); }
        void LateUpdate() => Sync();
        void Sync()
        {
            if (lamps==null||lamps.Length!=3||mats==null)return;
            float Env(Light l) => l && l.enabled ? Mathf.Clamp01(l.intensity / 2.10f) : 0f;
            var state=new Vector3(Env(lamps[0]),Env(lamps[1]),Env(lamps[2]));
            if ((prior-state).sqrMagnitude<.000018f)return;
            prior=state;
            for(int i=0;i<mats.Count;++i)
                if (mats[i]) mats[i].SetVector(Level,new Vector4(state.x,state.y,state.z,0));
        }
    }
}
#endif
