#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    // The existing TextMesh font is often drawn as UI. Keep the original glyphs and only
    // switch their depth test for this explicit town rehearsal; never write the shared font.
    [ExecuteAlways,DisallowMultipleComponent]
    public sealed class WFClockTownReviewGlyphs : MonoBehaviour
    {
        const string Depth="Railway/Wufeng/ClockTownDepthText";
        readonly Dictionary<Font,Material> local=new Dictionary<Font,Material>();
        readonly List<(MeshRenderer target,Font font,Material original)> entries =
            new List<(MeshRenderer,Font,Material)>();
        public int BoundCount=>entries.Count;

        void OnEnable()
        {
            if(entries.Count!=0)return;
            if(!transform.Find("TownClockFront_ActIII"))return;
            Shader shader=Shader.Find(Depth);
            if(!shader)throw new System.InvalidOperationException("Missing local clock glyph depth shader.");
            foreach(var t in GetComponentsInChildren<TextMesh>(true))
            {
                if(!t.font || !t.TryGetComponent(out MeshRenderer r))continue;
                // Warm exact glyphs and style once. All existing text, size and positions are preserved.
                t.font.RequestCharactersInTexture(t.text,t.fontSize,t.fontStyle);
                if(!local.ContainsKey(t.font))
                    local.Add(t.font,new Material(shader)
                    {
                        name="Clock shop glyphs - local depth",
                        hideFlags=HideFlags.DontSaveInBuild|HideFlags.DontSaveInEditor
                    });
                entries.Add((r,t.font,r.sharedMaterial));
            }
            foreach(var p in local)OnAtlas(p.Key);
            Font.textureRebuilt+=OnAtlas;
        }

        void OnAtlas(Font f)
        {
            if(!f || !local.TryGetValue(f,out var m))return;
            m.mainTexture=f.material.mainTexture;
            foreach(var v in entries)
                if(v.font==f && v.target && (v.target.sharedMaterial==v.original || !v.target.sharedMaterial))
                    v.target.sharedMaterial=m;
        }

        void OnDisable()
        {
            Font.textureRebuilt-=OnAtlas;
            foreach(var v in entries)
                if(v.target && local.TryGetValue(v.font,out var m) && v.target.sharedMaterial==m)
                    v.target.sharedMaterial=v.original;
            foreach(var m in local.Values)
            {
                if(!m)continue;
                if(Application.isPlaying)Destroy(m);
                else DestroyImmediate(m);
            }
            entries.Clear();local.Clear();
        }
    }
}
#endif

