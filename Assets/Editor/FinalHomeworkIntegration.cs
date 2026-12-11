using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

[InitializeOnLoad]
public static class FinalHomeworkIntegration
{
    const string Root = "Assets/Animations/Custom/";
    const string ControllerPath = "Assets/Art/Character/Jake/Models/AC_ThirdPerson.controller";
    static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
    static readonly List<string> Report = new List<string>();
    static FinalHomeworkIntegration() { EditorApplication.delayCall += RunRequested; }

    [MenuItem("Tools/Final Homework/Integrate and Build")]
    public static void Run()
    {
        try
        {
            Report.Clear(); Clips.Clear();
            if (File.Exists("Tools/integration.request")) File.Delete("Tools/integration.request");
            foreach (string file in Directory.GetFiles(Root, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.globalScale = 1f;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.resampleCurves = true;
                importer.optimizeGameObjects = false;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                string name = Path.GetFileNameWithoutExtension(path);
                var takes = importer.defaultClipAnimations;
                foreach (var take in takes)
                {
                    take.name = name;
                    take.loopTime = new[] { "idle", "attack_idle", "walk", "run", "crouch_idle", "crouch_walk", "climb", "swim_idle", "swim" }.Contains(name);
                    take.loopPose = take.loopTime;
                    take.keepOriginalOrientation = true;
                    take.keepOriginalPositionXZ = true;
                    take.keepOriginalPositionY = true;
                    take.lockRootRotation = true;
                    take.lockRootPositionXZ = true;
                    take.lockRootHeightY = true;
                }
                importer.clipAnimations = takes;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                Clips.Add(name, clip);
                Report.Add("IMPORTED " + name + " length=" + clip.length + " curves=" + AnimationUtility.GetCurveBindings(clip).Length);
            }
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (var layer in ac.layers) ReplaceStates(layer.stateMachine);
            EditorUtility.SetDirty(ac);
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.path.EndsWith("JakePlayground.unity"))
                scene = EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
            var player = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if (player == null) throw new Exception("Player missing");
            player.cameraInputController = UnityEngine.Object.FindFirstObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();
            player.animator.applyRootMotion = false;
            player.crouchHeight = 1f;
            player.jumpAnticipation = 0.15f;
            player.dashAnticipation = 0.15f;
            player.dashDuration = 0.25f;
            player.dashRecovery = 0.35f;
            player.taunt1Duration = Clips["victory"].length;
            player.taunt2Duration = Clips["taunt_victory"].length;
            player.ladderExitDuration = Clips["climb_end"].length;
            EditorUtility.SetDirty(player);
            RemovePracticeArea(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate(player, ac);
            File.WriteAllLines("Tools/unity_integration_report.txt", Report);
            FinalHomeworkChecks.Run();
            Directory.CreateDirectory("Builds/Windows");
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] {"Assets/Scenes/JakePlayground.unity"}, locationPathName = "Builds/Windows/JakeFinal.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            Report.Add("BUILD " + build.summary.result + " errors=" + build.summary.totalErrors + " warnings=" + build.summary.totalWarnings);
            File.WriteAllLines("Tools/unity_integration_report.txt", Report);
            if (build.summary.result != BuildResult.Succeeded) throw new Exception("Player build failed");
            File.WriteAllText("Tools/integration.done", DateTime.Now.ToString("O"));
        }
        catch (Exception ex) { File.WriteAllLines("Tools/unity_integration_report.txt", Report); File.WriteAllText("Tools/integration.error", ex.ToString()); Debug.LogException(ex); }
    }

    static void RunRequested()
    {
        if (!File.Exists("Tools/integration.request")) return;
        File.Delete("Tools/integration.request");
        Run();
    }

    static void ReplaceStates(AnimatorStateMachine machine)
    {
        foreach (var child in machine.states)
        {
            var state = child.state;
            state.motion = ReplaceMotion(state.motion);
            state.speed = 1f;
            EditorUtility.SetDirty(state);
        }
        foreach (var child in machine.stateMachines) ReplaceStates(child.stateMachine);
    }

    static Motion ReplaceMotion(Motion motion)
    {
        if (motion is BlendTree tree)
        {
            var children = tree.children;
            for (int i = 0; i < children.Length; i++) children[i].motion = ReplaceMotion(children[i].motion);
            tree.children = children; EditorUtility.SetDirty(tree); return tree;
        }
        if (!(motion is AnimationClip clip)) return motion;
        string key = clip.name.ToLowerInvariant();
        if (key.StartsWith("a_")) key = key.Substring(2);
        if (key == "crouch") key = "crouch_walk";
        if (!Clips.TryGetValue(key, out var replacement))
            throw new Exception("Missing original Blender variant for " + clip.name);
        Report.Add("BOUND " + clip.name + " -> original V2 " + key);
        return replacement;
    }

    static void RemovePracticeArea(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Distant Practice Area" || root.name == "Final Homework Test Area")
                UnityEngine.Object.DestroyImmediate(root);
        }
        Report.Add("SCENE practice area removed");
    }

    static void Validate(ThirdPersonController player, AnimatorController ac)
    {
        var used = new HashSet<AnimationClip>(ac.animationClips);
        File.WriteAllLines("Tools/unity_hierarchy.txt", player.animator.GetComponentsInChildren<Transform>().Select(t => AnimationUtility.CalculateTransformPath(t, player.animator.transform)));
        foreach (var pair in Clips)
        {
            if (!used.Contains(pair.Value)) throw new Exception("Unbound custom clip: " + pair.Key);
            var bindings = AnimationUtility.GetCurveBindings(pair.Value);
            var missing = bindings.Where(b => !string.IsNullOrEmpty(b.path) && player.animator.transform.Find(b.path) == null).Select(b => b.path).Distinct().ToArray();
            if (missing.Length > 0) throw new Exception("Skeleton path mismatch: " + string.Join(",", missing));
            Report.Add("PASS bindings " + pair.Key);
        }
        if (player.cameraInputController == null) throw new Exception("Camera input reference missing");
        if (Clips.Count != 18) throw new Exception("Expected 18 authored variants");
        if (ac.animationClips.Any(c => !AssetDatabase.GetAssetPath(c).StartsWith(Root)))
            throw new Exception("Teacher animation still bound to Animator");
        Report.Add("PASS all 18 controller motions are custom Blender variants");
    }
}

