#if UNITY_EDITOR
using System;
using UnityEngine;
using static RailwayRenaissance.World.EditorTools.WalkExperience.WufengWalkExperience;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    // Optional, original procedural stems: no audio from the source videos. Existing
    // weather automations and accessibility/volume settings remain authoritative.
    internal sealed class WufengWalkSound : IDisposable
    {
        readonly GameObject root;
        readonly AudioClip wind, runOff;
        internal WufengWalkSound(Transform parent, RailwayCorridorAlignment line)
        {
            Need(line, "雾峰线路没有准备好。");
            root=new GameObject("WF_Walk_Optional_Environmental_Sound"){hideFlags=HideFlags.DontSave};
            root.transform.SetParent(parent,false);
            wind=MakeLoop(false);
            runOff=MakeLoop(true);
            var roof=Source("檐边点滴",runOff,At(line,-22f,2.65f,2.5f),.9f,8f);
            var slope=Source("近茶坡风",wind,At(line,37f,-25f,2.25f),4.8f,50f);
            var edge=Source("道口南山坡风",wind,At(line,186.4f,-20.8f,1.6f),3.2f,20f);
            edge.pitch=.79f;
            root.AddComponent<WufengWalkAudioLive>().Set(roof,slope,edge);
        }

        AudioSource Source(string name,AudioClip clip,Vector3 p,float near,float far)
        {
            var child=new GameObject(name){hideFlags=HideFlags.DontSave};
            child.transform.SetParent(root.transform,false);
            child.transform.position=p;
            var a=child.AddComponent<AudioSource>();
            a.clip=clip;
            a.loop=true;
            a.playOnAwake=false;
            a.spatialBlend=1;
            a.rolloffMode=AudioRolloffMode.Linear;
            a.dopplerLevel=0;
            a.priority=230;
            a.minDistance=near;
            a.maxDistance=far;
            a.volume=0;
            a.Play();
            return a;
        }

        static AudioClip MakeLoop(bool drips)
        {
            const int rate=16000;
            const int length=rate*6;
            var data = new float[length];
            var random = new System.Random(drips?52188:21727);
            double slow=0, body=0;
            if (!drips)
            {
                for(int i=0;i<length;i++)
                {
                    double t=i/(double)rate;
                    double n=random.NextDouble()*2-1;
                    body=.942*body+.058*n;
                    slow=.996*slow+.004*body;
                    data[i]=(float)(.56*body*(.65+.24*Math.Sin(t*1.07)+.10*Math.Sin(t*2.17))+slow*.18);
                }
                const int seam=rate/15;
                for(int i=0;i<seam;++i)
                {
                    float w=Mathf.SmoothStep(0,1,i/(float)seam);
                    data[i]*=w;
                    data[length-1-i]*=w;
                }
            }
            else
            {
                for(int pulse=0;pulse<22;pulse++)
                {
                    int start=(int)((pulse*.255 + random.NextDouble()*.22)*rate);
                    double f=720+random.NextDouble()*530;
                    double g=.14+random.NextDouble()*.18;
                    for(int j=0;j<rate*.10;j++)
                    {
                        double t=j/(double)rate;
                        double env=Math.Exp(-86*t)*(1-Math.Exp(-605*t));
                        double v=(Math.Sin(t*f*6.28318)*.61+Math.Sin(t*f*9.16)*.26+
                            (random.NextDouble()*2-1)*.13)*env*g;
                        data[(start+j)%length]+=(float)v;
                    }
                }
            }
            var clip=AudioClip.Create(drips?"WF eave drops (procedural)":"WF valley wind (procedural)",length,1,rate,false);
            clip.hideFlags=HideFlags.HideAndDontSave;
            clip.SetData(data,0);
            return clip;
        }

        public void Dispose()
        {
            if (root) HideAndDestroy(root);
            DestroyTransient(wind);
            DestroyTransient(runOff);
        }
    }

    internal sealed class WufengWalkAudioLive : MonoBehaviour
    {
        AudioSource eave, tea, edge;
        internal void Set(AudioSource a,AudioSource b,AudioSource c) {eave=a;tea=b;edge=c;}
        void Update()
        {
            var v=GameData.EffectsLevel;
            var rain=CorridorWeatherState.RainIntensity;
            var wind=CorridorWeatherState.WindStrength;
            if (eave) Fade(eave,Mathf.SmoothStep(0,.13f,Mathf.InverseLerp(.04f,.82f,rain))*v);
            if (tea) Fade(tea,(.035f+.068f*wind)*v);
            if (edge) Fade(edge,(.017f+.059f*wind)*v);
        }
        static void Fade(AudioSource a,float v) =>
            a.volume=Mathf.Lerp(a.volume,v,1f-Mathf.Exp(-4f*Time.unscaledDeltaTime));
    }
}
#endif
