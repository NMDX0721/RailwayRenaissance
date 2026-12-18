using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Feeds the head position to the hair shader so hair roots darken where the strands sink into the scalp
    // (soft contact shadow between hair and head instead of a pasted-on edge).
    [DisallowMultipleComponent]
    public sealed class SuiyueHairBlend : MonoBehaviour
    {
        static readonly int HeadCenterId = Shader.PropertyToID("_HeadCenter");
        static readonly int HeadFrameId = Shader.PropertyToID("_HeadFrame");
        static readonly int HeadRadiusId = Shader.PropertyToID("_HeadRadius");

        [SerializeField] SkinnedMeshRenderer hair;
        [SerializeField] Vector3 headCenterLocal = new Vector3(0f, 0.075f, 0.01f);   // in head-bone space, metres
        [SerializeField] float headRadius = 0.088f;

        [SerializeField] SkinnedMeshRenderer body;
        Transform head;
        MaterialPropertyBlock bodyBlock;
        MaterialPropertyBlock block;

        bool bound;

        void Bind()
        {
            bound = true;
            var animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hair == null)
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == "Suiyue_Hair") { hair = r; break; }
            if (body == null)
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == "Suiyue_Body") { body = r; break; }
            if (head == null || hair == null) enabled = false;
        }

        void LateUpdate() => Apply();

        public void Apply()
        {
            if (!bound) Bind();
            if (head == null || hair == null) return;
            block ??= new MaterialPropertyBlock();
            hair.GetPropertyBlock(block);
            block.SetVector(HeadCenterId, head.TransformPoint(headCenterLocal));
            block.SetFloat(HeadRadiusId, headRadius * Mathf.Abs(head.lossyScale.y));
            hair.SetPropertyBlock(block);
            if (body != null)
            {
                // world -> upright character frame centred on the head (axes follow the character root, not the tilting head bone)
                var frame = Matrix4x4.TRS(head.TransformPoint(headCenterLocal), Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.one).inverse;
                bodyBlock ??= new MaterialPropertyBlock();
                body.GetPropertyBlock(bodyBlock);
                bodyBlock.SetMatrix(HeadFrameId, frame);
                body.SetPropertyBlock(bodyBlock);
            }
        }
    }
}
