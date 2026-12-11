using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Linq;
using System.Collections.Generic;
public static class AnimationDiagnostics
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
        var p = Object.FindFirstObjectByType<ThirdPersonController>();
        var rows = new List<string>();
        foreach (var t in p.animator.GetComponentsInChildren<Transform>())
            rows.Add("BEFORE " + AnimationUtility.CalculateTransformPath(t,p.animator.transform) + " p=" + t.localPosition + " r=" + t.localRotation + " s=" + t.localScale);
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Custom/walk.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview"));
        clip.SampleAnimation(p.animator.gameObject, 0);
        foreach (var t in p.animator.GetComponentsInChildren<Transform>())
            rows.Add("AFTER " + AnimationUtility.CalculateTransformPath(t,p.animator.transform) + " p=" + t.localPosition + " r=" + t.localRotation + " s=" + t.localScale);
        foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b=>b.path=="Armature_Jake"))
            rows.Add("CURVE " + b.path+" "+b.propertyName+" "+AnimationUtility.GetEditorCurve(clip,b).Evaluate(0));
        File.WriteAllLines("Tools/animation_diagnostics.txt",rows);
    }
}
