using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

public static class Final20Integration
{
    const string Root = "Assets/Animations/Final20/";
    const string ControllerPath = "Assets/Art/Character/Jake/Models/AC_JakeFinal20.controller";
    static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
    static readonly List<string> Report = new List<string>();

    [MenuItem("Tools/Final 20/Prepare and Validate")]
    public static void Prepare()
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
            if (!File.Exists(ControllerPath)) AssetDatabase.CopyAsset("Assets/Art/Character/Jake/Models/AC_ThirdPerson.controller",ControllerPath);
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (var layer in ac.layers) ReplaceStates(layer.stateMachine);
            AddTauntStates(ac);
            EditorUtility.SetDirty(ac);
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.path.EndsWith("JakePlayground.unity"))
                scene = EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
            var player = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if (player == null) throw new Exception("Player missing");
            player.cameraInputController = UnityEngine.Object.FindFirstObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();
            player.animator.runtimeAnimatorController = ac;
            player.animator.applyRootMotion = false;
            player.enableTaunt1=player.enableTaunt2=player.enableTaunt3=player.enableTaunt4=true;
            player.taunt3Duration=Clips["taunt_3"].length;
            player.taunt4Duration=Clips["taunt_4"].length;
            player.walkSpeed=1.55f; player.runSpeed=3.1f; player.crouchSpeed=.76f;
            player.crouchHeight = 1f;
            player.jumpAnticipation = 0.15f;
            player.dashAnticipation = 0.15f;
            player.dashDuration = 0.25f;
            player.dashRecovery = 0.35f;
            player.taunt1Duration = Clips["victory"].length;
            player.taunt2Duration = Clips["taunt_victory"].length;
            player.ladderExitDuration = Clips["climb_end"].length;
            EditorUtility.SetDirty(player);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate(player, ac);
            File.WriteAllLines("Tools/final20_integration_report.txt", Report);
            AssignmentFinalChecks.Run();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/JakePlayground.unity",true)};
            AssetDatabase.SaveAssets();
            File.WriteAllText("Tools/final20_prepare.done",DateTime.Now.ToString("O"));
            return;

        }
        catch (Exception ex) { File.WriteAllLines("Tools/final20_integration_report.txt", Report); File.WriteAllText("Tools/final20_integration.error", ex.ToString()); Debug.LogException(ex); if(Application.isBatchMode) EditorApplication.Exit(1); }
    }


    static void AddTauntStates(AnimatorController ac)
    {
        var sm=ac.layers[0].stateMachine;
        var locomotion=sm.states.First(s=>s.state.name=="Locomotion").state;
        for(int i=3;i<=4;i++) {
            string name="taunt_"+i;
            var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name) ?? sm.AddState(name,new Vector3(550,100+i*90));
            state.motion=Clips[name]; state.speed=1;
            if(!locomotion.transitions.Any(t=>t.destinationState==state)) {
                var enter=locomotion.AddTransition(state); enter.hasExitTime=false; enter.duration=.12f;
                enter.AddCondition(AnimatorConditionMode.If,0,"IsTaunting");
                enter.AddCondition(AnimatorConditionMode.Equals,i,"TauntIndex");
            }
            if(!state.transitions.Any(t=>t.destinationState==locomotion)) {
                var exit=state.AddTransition(locomotion); exit.hasExitTime=false; exit.duration=.14f;
                exit.AddCondition(AnimatorConditionMode.IfNot,0,"IsTaunting");
            }
        }
    }
    public static void PrepareAndBuild() { Prepare(); Build(); }
    public static void Build()
    {
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/JakePlayground.unity"},locationPathName="Builds/Final20/JakeFinal20.exe",
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        File.WriteAllText("Tools/final20_build.txt",build.summary.result+" errors="+build.summary.totalErrors+" warnings="+build.summary.totalWarnings);
        if(build.summary.result!=BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Tools/Final 20/Open Jake and Animator")]
    public static void OpenForReview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
        Selection.activeObject=AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorApplication.ExecuteMenuItem("Window/Animation/Animator");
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
            tree.useAutomaticThresholds=false;
            for(int i=0;i<children.Length;i++) {
                if(children[i].motion && children[i].motion.name=="walk") children[i].threshold=1.55f;
                if(children[i].motion && children[i].motion.name=="run") children[i].threshold=3.1f;
                if(children[i].motion && children[i].motion.name=="crouch_walk") children[i].threshold=.76f;
            }
            tree.children = children; EditorUtility.SetDirty(tree); return tree;
        }
        if (!(motion is AnimationClip clip)) return motion;
        string key = clip.name.ToLowerInvariant();
        if (key.StartsWith("a_")) key = key.Substring(2);
        if (key == "crouch") key = "crouch_walk";
        if (!Clips.TryGetValue(key, out var replacement))
            throw new Exception("Missing original Blender variant for " + clip.name);
        Report.Add("BOUND " + clip.name + " -> original V3 " + key);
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
        if (Clips.Count != 20) throw new Exception("Expected 20 authored variants");
        if (ac.animationClips.Any(c => !AssetDatabase.GetAssetPath(c).StartsWith(Root)))
            throw new Exception("Teacher animation still bound to Animator");
        Report.Add("PASS all 20 controller motions are custom Blender variants");
    }
}

