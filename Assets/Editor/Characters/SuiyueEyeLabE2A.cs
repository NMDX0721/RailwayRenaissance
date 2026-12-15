using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>E1.2-E2-A helper: logs the head bone's world axes (rest pose, lab scene) so world displacements can be converted to head-local ones. Output Library/E12E2/axes.txt.</summary>
    public static class SuiyueEyeLabE2A
    {
        public static void Axes()
        {
            E11.Init(); Directory.CreateDirectory("Library/E12E2");
            var body = SuiyueEyeLabAnatomy.body; var R = new StringBuilder();
            var head = body.bones.First(b => b && b.name.ToLower().Contains("head") && !b.name.ToLower().Contains("top") && !b.name.ToLower().Contains("end"));
            R.AppendLine($"head bone {head.name}");
            R.AppendLine($"right {head.right.x:F6} {head.right.y:F6} {head.right.z:F6}");
            R.AppendLine($"up {head.up.x:F6} {head.up.y:F6} {head.up.z:F6}");
            R.AppendLine($"forward {head.forward.x:F6} {head.forward.y:F6} {head.forward.z:F6}");
            R.AppendLine($"lossyScale {head.lossyScale.x:F4} {head.lossyScale.y:F4} {head.lossyScale.z:F4}");
            File.WriteAllText("Library/E12E2/axes.txt", R.ToString()); Debug.Log("[B3] E2A axes done"); EditorApplication.Exit(0);
        }
    }
}
