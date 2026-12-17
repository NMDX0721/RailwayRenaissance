#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// Asset-only baking, invoked explicitly in Edit Mode. No corridor, terrain,
    /// route marker, NPC address, gate state or save file is changed.
    /// </summary>
    public static partial class WufengVillageWhitebox
    {
        const string RepairModelDir = "Assets/Models/World/LiRepair/";
        const string RepairPrefabDir = "Assets/Prefabs/World/LiRepair/";
        const string RepairPath = RepairPrefabDir + "WF_H01_LiRepair.prefab";
        const string CottagePath = RepairPrefabDir + "WF_UnassignedTeaCottage.prefab";
        const string ArchivePath = RepairPrefabDir + "TeaCottageDetails.asset";
        const string RepairNode = "RepairHome";

        [Serializable] sealed class Contact
        {
#pragma warning disable CS0649
            public string id;
            public float x, y, z, w, h, d, a;
#pragma warning restore CS0649
        }

        [Serializable] sealed class ContactList
        {
#pragma warning disable CS0649
            public Contact[] items;
#pragma warning restore CS0649
        }

        static T RequiredLiAsset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Li Repair: missing " + path);
            return asset;
        }

        static void PlaceRepair(Transform plot)
        {
            var asset = RequiredLiAsset<GameObject>(RepairPath);
            var repair = Object.Instantiate(asset, plot, false);
            repair.name = RepairNode;
            var landing = repair.transform.Find("Entry");
            if (!landing) throw new InvalidOperationException("Lost the repair yard gate.");
            // Expose the same plot-level entry marker as the original five-lot review.
            Node(plot, "Entry").localPosition = landing.localPosition;
        }

        static void VerifyRepair(Transform repair)
        {
            if (!repair || !repair.Find("FrontHall") || !repair.Find("Bedroom") || !repair.Find("Garage") ||
                !repair.Find("DogRest") || !repair.Find("Contacts") || !repair.Find("Apron") || !repair.Find("PathLip"))
                throw new InvalidOperationException("H01 lost a space, floor or contact root.");
            var meshes = repair.Find("Blender").GetComponentsInChildren<MeshFilter>(true);
            if (meshes.Length < 29) throw new InvalidOperationException("Incomplete H01 component set.");
            foreach (var mf in meshes)
            {
                var mesh = mf.sharedMesh;
                var mat = mf.GetComponent<MeshRenderer>().sharedMaterial;
                if (!mesh || !mesh.HasVertexAttribute(VertexAttribute.Color) ||
                    !mesh.HasVertexAttribute(VertexAttribute.TexCoord1) ||
                    !mat || !mat.shader || (mf.name.StartsWith("29_", StringComparison.Ordinal)
                        ? mat.shader.name != "RailwayRenaissance/World/LiRepairDust"
                        : mf.name.StartsWith("21_", StringComparison.Ordinal)
                            ? mat.shader.name != "RailwayRenaissance/World/LiRepairGauze"
                            : mat.shader.name != "RailwayRenaissance/World/LiRepair" || !mat.GetTexture("_BaseMap")))
                    throw new InvalidOperationException("Broken H01 painted mesh " + mf.name);
            }
            int boxes = repair.Find("Contacts").GetComponentsInChildren<BoxCollider>().Length;
            if (boxes < 64) throw new InvalidOperationException("Missing H01 contacts.");
            if ((repair.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                throw new InvalidOperationException("H01 requires a unit-scale dock.");
            Debug.Log($"[WF H01] {meshes.Length} Blender groups, {boxes} proxies, front hall + bedroom + open garage.");
        }

        static void SaveLiPrefab(GameObject root, string path)
        {
            var result = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
            if (!ok || !result) throw new InvalidOperationException("Could not save parcel: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        // Only the old H01's house, porch, clayware, bowl and pad are portable.
        // The walkway shoulder is regenerated against the live terrain, not copied.
        static void PreserveUnassignedCottage(Kit kit)
        {
            if (File.Exists(CottagePath))
            {
                CheckUnassignedCottage();
                return; // never overwrite a cottage which another artist has since edited
            }
            if (File.Exists(ArchivePath)) throw new InvalidOperationException("Review incomplete cottage archive first.");
            if (plotMeshes.Count != 0 || liMaterials.Count != 0 || livePane)
                throw new InvalidOperationException("Finish the live preview before archiving a cottage.");
            var old = new GameObject("WF_UnassignedTeaCottage");
            try
            {
                livePane = new Material(kit.window) { name = "OccupiedWindow" };
                livePane.EnableKeyword("_EMISSION");
                Pad(old.transform, new Lot("H01", DoorX, 8.8f, 9.05f), kit);
                House(old.transform, "H01", kit);
                if (old.transform.Find("Heizi_Bowl")) old.transform.Find("Heizi_Bowl").name = "EnamelBowl";
                if (old.transform.Find("DogRest")) old.transform.Find("DogRest").name = "ShelterAnchor";
                // Persist transient gallery meshes and private paint finishes, keeping
                // all original FBX and project material references unchanged.
                if (plotMeshes.Count < 1) throw new InvalidOperationException("Cottage lost its tea gallery.");
                var transient = new List<Object>();
                transient.AddRange(plotMeshes);
                transient.AddRange(liMaterials);
                transient.Add(livePane);
                for (int k = 0; k < transient.Count; k++)
                {
                    var t = transient[k];
                    t.hideFlags = HideFlags.None;
                    if (k == 0) AssetDatabase.CreateAsset(t, ArchivePath);
                    else AssetDatabase.AddObjectToAsset(t, ArchivePath);
                    EditorUtility.SetDirty(t);
                }
                AssetDatabase.SaveAssetIfDirty(transient[0]);
                AssetDatabase.ImportAsset(ArchivePath, ImportAssetOptions.ForceSynchronousImport);
                SaveLiPrefab(old, CottagePath);
            }
            finally
            {
                Object.DestroyImmediate(old);
                foreach (var m in plotMeshes) if (m && !EditorUtility.IsPersistent(m)) Object.DestroyImmediate(m);
                foreach (var m in liMaterials) if (m && !EditorUtility.IsPersistent(m)) Object.DestroyImmediate(m);
                if (livePane && !EditorUtility.IsPersistent(livePane)) Object.DestroyImmediate(livePane);
                plotMeshes.Clear();
                liMaterials.Clear();
                livePane = null;
            }
            CheckUnassignedCottage();
        }

        public static void CheckUnassignedCottage()
        {
            var p = RequiredLiAsset<GameObject>(CottagePath);
            if (!p.transform.Find("Shell_WF_Village_Cottage") || !p.transform.Find("H01_TeaGallery") ||
                !p.transform.Find("H01_Blender_CloseDetails") || !p.transform.Find("EnamelBowl"))
                throw new InvalidOperationException("Cottage missing geometry or furnishings.");
            var filters = p.GetComponentsInChildren<MeshFilter>(true);
            foreach (var f in filters)
            {
                if (!f.sharedMesh) throw new InvalidOperationException("Cottage lost mesh " + f.name);
                var r = f.GetComponent<Renderer>();
                foreach (var m in r.sharedMaterials)
                    if (!m || !m.shader) throw new InvalidOperationException("Cottage lost paint " + f.name);
            }
            Debug.Log($"[WF H01] Old tea cottage preserved: {filters.Length} mesh filters, no new occupant or dock.");
        }

        [MenuItem(Menu + "Bake H01 repair prefab (Edit Mode)")]
        public static void BakeRepair()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || built)
                throw new InvalidOperationException("Bake only in Edit Mode, outside Play.");
            var kit = new Kit();
            var source = RequiredLiAsset<GameObject>(RepairModelDir + "WF_LiRepair.fbx");
            var atlas = RequiredLiAsset<Texture2D>(RepairModelDir + "Li_Print.png");
            var shader = RequiredLiAsset<Shader>(RepairModelDir + "Li_Painted.shader");
            if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Compile Li_Painted first.");
            var contacts = JsonUtility.FromJson<ContactList>(File.ReadAllText(RepairModelDir + "Li_Contacts.json"));
            if (contacts == null || contacts.items == null || contacts.items.Length < 64)
                throw new InvalidOperationException("Invalid Li_Contacts.");
            string matPath = RepairModelDir + "Li_Painted.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!paint)
            {
                paint = new Material(shader) { name = "Li_Painted" };
                AssetDatabase.CreateAsset(paint, matPath);
            }
            paint.shader = shader;
            paint.SetFloat("_PaintGamma", .875f);
            paint.SetTexture("_BaseMap", atlas);
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssetIfDirty(paint);
            var dustShader = RequiredLiAsset<Shader>(RepairModelDir + "Li_Dust.shader");
            if (ShaderUtil.ShaderHasError(dustShader)) throw new InvalidOperationException("Compile Li_Dust first.");
            string dustPath = RepairModelDir + "Li_Dust.mat";
            var dust = AssetDatabase.LoadAssetAtPath<Material>(dustPath);
            if (!dust)
            {
                dust = new Material(dustShader) {name = "Li_Dust"};
                AssetDatabase.CreateAsset(dust, dustPath);
            }
            var gauzeShader = RequiredLiAsset<Shader>(RepairModelDir + "Li_Gauze.shader");
            if (ShaderUtil.ShaderHasError(gauzeShader)) throw new InvalidOperationException("Compile Li_Gauze first.");
            string gauzePath = RepairModelDir + "Li_Gauze.mat";
            var gauze = AssetDatabase.LoadAssetAtPath<Material>(gauzePath);
            if (!gauze)
            {
                gauze = new Material(gauzeShader) { name = "Li_Gauze" };
                AssetDatabase.CreateAsset(gauze, gauzePath);
            }
            var parcel = new GameObject("WF_H01_LiRepair");
            try
            {
                var tr = parcel.transform;
                var instance = Object.Instantiate(source, tr, false);
                instance.name = "Blender";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                var bounds = new Bounds(new Vector3(0,1,4),Vector3.zero);
                foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool shaft = r.name.StartsWith("29_", StringComparison.Ordinal);
                    bool woven = r.name.StartsWith("21_", StringComparison.Ordinal);
                    r.sharedMaterial = shaft ? dust : woven ? gauze : paint;
                    if (shaft || woven) r.shadowCastingMode = ShadowCastingMode.Off;
                    bounds.Encapsulate(r.bounds);
                    if (r.name.StartsWith("22_", StringComparison.Ordinal))
                    {
                        Debug.Log("[WF H01] Rail-facing toy bounds: " + r.bounds);
                        if ((r.bounds.center - new Vector3(-4.246f,1.074f,8.395f)).sqrMagnitude > .04f)
                            throw new InvalidOperationException("H01 coordinate convention did not survive FBX import.");
                    }
                }
                Debug.Log("[WF H01] Complete origin-relative bounds: " + bounds);
                if (bounds.size.x < 13 || bounds.size.x > 14.65f || bounds.min.z < -.02f || bounds.max.z > 9.065f)
                    throw new InvalidOperationException("H01 geometry falls outside the reviewed parcel.");
                var proxies = Node(tr, "Contacts");
                int next = 0;
                foreach (var b in contacts.items)
                {
                    if (b.w <= 0 || b.h <= 0 || b.d <= 0) throw new InvalidOperationException("Bad contact " + b.id);
                    var node = Node(proxies, $"{next++:00}_{b.id}", b.x, b.y, b.z);
                    node.localRotation = Quaternion.Euler(0, b.a, 0);
                    node.gameObject.AddComponent<BoxCollider>().size = new Vector3(b.w,b.h,b.d);
                }
                Pad(tr, Lots[0], kit);
                Node(tr, "FrontHall", 0f, 0f, 5.32f);
                Node(tr, "Porch", 0f, 0f, 3.57f);
                Node(tr, "Bedroom", -3.48f, 0f, 6.31f);
                Node(tr, "Garage", 2.11f, 0f, 3.44f);
                Node(tr, "DogRest", -1.96f, .12f, 1.16f);
                VerifyRepair(tr);
                SaveLiPrefab(parcel, RepairPath);
            }
            finally { Object.DestroyImmediate(parcel); }
            VerifyRepair(RequiredLiAsset<GameObject>(RepairPath).transform);
            PreserveUnassignedCottage(kit);
        }
    }
}
#endif
