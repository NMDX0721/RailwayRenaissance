using UnityEditor;
using UnityEngine;

// Single owner of the materials several build scripts share (cab wall, cab floor, passage-door enamel).
// Other scripts may only GET them (create-if-missing, no value writes); the look is written in exactly one place: ApplyFinal().
// ApplyFinal is idempotent and is called at the end of every script that touches these assets, so run order no longer matters.
public static class CabSharedMaterials
{
    const string Folder = "Assets/Resources/Cab/";
    public static readonly Color WallColor = new Color(.60f, .58f, .50f);
    public static readonly Color DoorColor = new Color(.50f, .54f, .47f);
    public static readonly Color FloorColor = new Color(.085f, .09f, .088f);

    public static Material Get(string name)
    {
        string path = Folder + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        return m;
    }
    public static Material Wall => Get("Interior_Blockout_Wall");
    public static Material Floor => Get("Interior_Blockout_Floor");
    public static Material DoorLeaf => Get("Passage_Enamel");

    public static void ApplyFinal()
    {
        var w = Wall; w.SetTexture("_BumpMap", null); w.DisableKeyword("_NORMALMAP"); w.SetColor("_BaseColor", WallColor); w.SetFloat("_Smoothness", .34f); w.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(w);
        var d = DoorLeaf; d.SetTexture("_BumpMap", null); d.DisableKeyword("_NORMALMAP"); d.SetColor("_BaseColor", DoorColor); d.SetFloat("_Smoothness", .34f); d.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(d);
        var f = Floor; f.SetTexture("_BumpMap", AtoMaterialDetail.FloorStudsNormal()); f.EnableKeyword("_NORMALMAP"); f.SetFloat("_BumpScale", 1f);
        f.SetTextureScale("_BaseMap", new Vector2(11f, 10f)); f.mainTextureScale = new Vector2(11f, 10f); f.SetColor("_BaseColor", FloorColor); f.SetFloat("_Smoothness", .22f); EditorUtility.SetDirty(f);
        AssetDatabase.SaveAssets();
    }

    // Reads the three assets back and fails loudly if anything drifted (used by the rebuild flow and as a batch entry point).
    public static bool Verify()
    {
        bool ok = true;
        void Chk(string n, Material m, Color c) { var got = m.GetColor("_BaseColor"); bool good = Mathf.Abs(got.r - c.r) + Mathf.Abs(got.g - c.g) + Mathf.Abs(got.b - c.b) < .004f; ok &= good; Debug.Log("SHARED_MAT " + n + " " + got + (good ? " OK" : " DRIFT")); }
        Chk("wall", Wall, WallColor); Chk("door", DoorLeaf, DoorColor); Chk("floor", Floor, FloorColor);
        return ok;
    }
    public static void VerifyBatch() { EditorApplication.Exit(Verify() ? 0 : 3); }
}
