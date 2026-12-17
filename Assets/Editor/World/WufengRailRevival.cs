using System;
using UnityEngine;
using RailwayRenaissance.Cab;
using Object=UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    // Artwork state, not an adhesion or maintenance model. No persistence / official rail control.
    internal sealed class WufengRailRevival : IDisposable
    {
        internal const int Cells=27;
        internal const float Bin=2.5f, Start=-32, End=35, HalfLifeHours=15;
        internal const float PulseMetres=.86f, PeakDisplacement=.0024f;
        static readonly int Settings=Shader.PropertyToID("_WFReopenSettings");
        static readonly int WheelCoords=Shader.PropertyToID("_WFReopenAxles");
        static readonly int HistoryId=Shader.PropertyToID("_WFReopenHistory");
        static readonly int BedStateId=Shader.PropertyToID("_WFReopenBallast");
        readonly RailwayCorridorAlignment line;
        readonly CorridorTrackSample origin;
        readonly float[] clear=new float[Cells];
        readonly Color32[] pixels=new Color32[Cells];
        readonly float[] previous=new float[4], current=new float[4];
        readonly Texture2D history;
        double clock=double.NaN;
        bool edited;
        int uploads, usable;
        float rolling, recentTravel;
        float bed=.12f;
        bool validLast;
        public string Status=> $"27 格 · 抛光均值 {Mean:F3} · 砟床 {(Clean?"换砟后":"欠养护")} · 轮轴 {usable}/4 · 上传 {uploads}";
        public bool Clean => bed>.5f;
        public float Mean { get {float sum=0;foreach(float b in clear)sum+=b;return sum/Cells;} }
        public int MovingAxles=>rolling>0?usable:0;
        public float KnownTravel=>recentTravel;
        public WufengRailRevival(RailwayCorridorAlignment rail,CorridorTrackSample anchor)
        {
            line=rail;origin=anchor;
            history=new Texture2D(Cells,1,TextureFormat.RGBA32,false,true)
            {
                name="WF27 temporary rail contact history",filterMode=FilterMode.Bilinear,
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave
            };
            Reset();
        }
        public void Reset()
        {
            Array.Clear(clear,0,clear.Length);
            clock=double.NaN;
            bed=.12f;usable=0;rolling=0;
            validLast=false;recentTravel=0;
            UpdateTexture(true);
        }
        public float Cell(double s)
        {
            int k=(int)Math.Floor((s-origin.s-Start)/Bin);
            return k<0 || k>=Cells ? 0 : clear[k];
        }
        public void SetBallast(bool clean) { bed=clean?.93f:.12f;UpdateTexture(true); }
        public void Rebase() { validLast=false;rolling=0;usable=0;recentTravel=0; }
        public void Apply(Material m,bool enabled)
        {
            if(!m)return;
            m.SetTexture(HistoryId,history);
            m.SetFloat(BedStateId,bed);
            m.SetVector(Settings,new Vector4(enabled?1:0,rolling,PulseMetres,PeakDisplacement));
            m.SetVector(WheelCoords,new Vector4(coordinate(0),coordinate(1),coordinate(2),coordinate(3)));
            float coordinate(int i)=>i<usable?current[i]:9000;
        }
        // Only the actual four powered wheelsets from the displayed CabRailMotion.
        // Do not infer stance from ticket, timetable or an unseen reserve movement.
        public void Sample(CabRailMotion loco,double elapsed,double absoluteHours,float wetness)
        {
            var advanced=absoluteHours-clock;
            if(!double.IsNaN(advanced) && advanced>0)
                Age((float)Math.Min(96,advanced),wetness);
            clock=absoluteHours;
            usable=0;rolling=0;recentTravel=0;
            if(!loco || !loco.isActiveAndEnabled || !loco.Vehicle || loco.Track==null ||
                !loco.Track.IsCustom || loco.Bogies==null || elapsed<0 ||
                double.IsNaN(elapsed) || double.IsInfinity(elapsed))
            {
                validLast=false;UpdateTexture(false);return;
            }
            foreach(var bogie in loco.Bogies)
            {
                if(bogie?.axles==null)continue;
                foreach(var wheel in bogie.axles)
                {
                    if(!wheel || usable>=4 || !OnMain(wheel.position,out current[usable]))
                    { usable=0;validLast=false;UpdateTexture(false);return; }
                    usable++;
                }
            }
            if(usable!=4){validLast=false;UpdateTexture(false);return;}
            if(validLast && elapsed>.009 && elapsed<=.6)
            {
                float maxStep=(float)(.20+elapsed*23);
                bool jump=false;
                for(int i=0;i<usable;i++)if(Mathf.Abs(current[i]-previous[i])>maxStep)jump=true;
                if(!jump)
                {
                    float peak=0;
                    for(int i=0;i<usable;i++)
                    {
                        float length=Mathf.Abs(current[i]-previous[i]);
                        if(length<.003f)continue;
                        Sweep(previous[i],current[i]);
                        peak=Mathf.Max(peak,length);
                    }
                    recentTravel=peak;
                    if(peak>0)
                        rolling=Mathf.SmoothStep(0,1,Mathf.Clamp01((float)(peak/elapsed)/6f));
                }
            }
            Array.Copy(current,previous,4);
            validLast=true;
            UpdateTexture(false);
        }
        bool OnMain(Vector3 axle,out float s)
        {
            var delta=axle-origin.Position;
            s=Vector3.Dot(delta,origin.Forward);
            if (float.IsNaN(s) || float.IsInfinity(s)) return false;
            if (s<Start-30 || s>End+30) return false;
            var at=line.SampleAt(origin.s+s);
            // The existing straight station is exact, so a main/loop branch is distinguishable
            // by the true axle's lateral and vertical offset instead of the travel-counter value.
            return Mathf.Abs(Vector3.Dot(axle-at.Position,at.Right))<.33f &&
                   Mathf.Abs(axle.y-at.Position.y-(float)CabRailMotion.RollingRadius)<.14f;
        }
        void Sweep(float a,float b)
        {
            float low=Math.Max(Start,Math.Min(a,b)),high=Math.Min(End,Math.Max(a,b));
            if(high<=low)return;
            int from=Math.Max(0,(int)Math.Floor((low-Start)/Bin));
            int to=Math.Min(Cells-1,(int)Math.Floor((high-Start)/Bin));
            for(int k=from;k<=to;k++)
            {
                float bin0=Start+k*Bin;
                float length=Math.Max(0,Math.Min(high,bin0+Bin)-Math.Max(low,bin0));
                if(length<=0)continue;
                // Authoring rates selected for readable first / repeated passes, not measured wear.
                clear[k]=1-(1-clear[k])*Mathf.Pow(.922f,length/Bin);
                edited=true;
            }
        }
        public void Age(float hours,float wetness)
        {
            if(!(hours>0))return;
            float keep=Mathf.Pow(.5f,hours*(1+Mathf.Clamp01(wetness)*.42f)/HalfLifeHours);
            for(int i=0;i<Cells;i++)clear[i]*=keep;
            edited=true;
        }
        void UpdateTexture(bool force)
        {
            if(!edited && !force)return;
            bool differs=force;
            for(int i=0;i<Cells;i++)
            {
                byte wear=(byte)Mathf.RoundToInt(clear[i]*255);
                if(pixels[i].r!=wear) differs=true;
                pixels[i]=new Color32(wear,(byte)(bed*255),0,255);
            }
            if(differs)
            {
                history.SetPixels32(pixels);
                history.Apply(false,false);
                uploads++;
            }
            edited=false;
        }
        public void Dispose(){if(history)Object.DestroyImmediate(history);}
    }
}
