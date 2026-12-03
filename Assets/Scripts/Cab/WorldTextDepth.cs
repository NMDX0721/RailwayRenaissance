using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The built-in TextMesh material (GUI/Text Shader) ignores depth, so world signs show through walls and roofs.
    // This swaps in the depth-tested RR/WorldText material and keeps its font texture in step when the dynamic font atlas is rebuilt.
    [ExecuteAlways, RequireComponent(typeof(TextMesh))]
    public sealed class WorldTextDepth : MonoBehaviour
    {
        public Material depthMaterial;
        void OnEnable() { Font.textureRebuilt += OnRebuilt; Apply(); }
        void OnDisable() { Font.textureRebuilt -= OnRebuilt; }
        void OnRebuilt(Font f) { var tm = GetComponent<TextMesh>(); if (tm != null && tm.font == f) Apply(); }
        void Apply()
        {
            var tm = GetComponent<TextMesh>(); var mr = GetComponent<MeshRenderer>();
            if (tm == null || tm.font == null || mr == null || depthMaterial == null) return;
            depthMaterial.mainTexture = tm.font.material.mainTexture;
            if (mr.sharedMaterial != depthMaterial) mr.sharedMaterial = depthMaterial;
        }
        void LateUpdate() { if (depthMaterial != null && GetComponent<TextMesh>().font != null && depthMaterial.mainTexture != GetComponent<TextMesh>().font.material.mainTexture) Apply(); }
    }
}
