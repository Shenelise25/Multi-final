using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

public static class FinnFinal20Integration
{
    const string Root = "Assets/Animations/FinnFinal20/";
    const string ControllerPath = "Assets/Art/Character/Finn/AC_FinnFinal20.controller";
    static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
    static readonly List<string> Report = new List<string>();

    [MenuItem("Tools/Finn Final 20/Prepare and Validate")]
    public static void Prepare()
    {
        try
        {
            Report.Clear(); Clips.Clear();
            if(File.Exists("Tools/finn20_integration.error"))File.Delete("Tools/finn20_integration.error");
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
            if (!File.Exists(ControllerPath)) AssetDatabase.CopyAsset("Assets/Art/Character/Finn/Finn_Movement.controller",ControllerPath);
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (var layer in ac.layers) ReplaceStates(layer.stateMachine);
            AddTauntStates(ac);
            EditorUtility.SetDirty(ac);
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.path.EndsWith("FinnPlayground.unity"))
                scene = EditorSceneManager.OpenScene("Assets/Scenes/FinnPlayground.unity");
            var player = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if (player == null) throw new Exception("Player missing");
            ConfigurePlayer(player,ac);
            EditorUtility.SetDirty(player);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate(player, ac);
            File.WriteAllLines("Tools/finn20_integration_report.txt", Report);
            FinnFinal20Checks.Run();
            // Keep the original Finn entry scene on the same completed animation set.
            var entry=EditorSceneManager.OpenScene("Assets/Scenes/AnimationPlayground.unity");
            var entryPlayer=UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if(entryPlayer!=null && entryPlayer.animator.gameObject.name=="Finn") {
                ConfigurePlayer(entryPlayer,ac);EditorUtility.SetDirty(entryPlayer);
                EditorSceneManager.MarkSceneDirty(entry);EditorSceneManager.SaveScene(entry);
                Validate(entryPlayer,ac);Report.Add("PASS AnimationPlayground Finn uses all 20 new clips");
            }
            File.WriteAllLines("Tools/finn20_integration_report.txt",Report);
            EditorSceneManager.OpenScene("Assets/Scenes/FinnPlayground.unity");
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/FinnPlayground.unity",true)};
            AssetDatabase.SaveAssets();
            File.WriteAllText("Tools/finn20_prepare.done",DateTime.Now.ToString("O"));
            return;

        }
        catch (Exception ex) { File.WriteAllLines("Tools/finn20_integration_report.txt", Report); File.WriteAllText("Tools/finn20_integration.error", ex.ToString()); Debug.LogException(ex); if(Application.isBatchMode) EditorApplication.Exit(1); }
    }


    static void ConfigurePlayer(ThirdPersonController player,AnimatorController ac)
    {
            EnsureFinnVisual(player);
            player.cameraInputController = UnityEngine.Object.FindFirstObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();
            player.animator.runtimeAnimatorController = ac;
            player.animator.applyRootMotion = false;
            player.enableTaunt1=player.enableTaunt2=player.enableTaunt3=player.enableTaunt4=true;
            player.taunt3Duration=Clips["taunt_3"].length;
            player.taunt4Duration=Clips["taunt_4"].length;
            player.walkSpeed=1.2f; player.runSpeed=2.88f; player.crouchSpeed=.45f;
            player.crouchHeight = 1f;
            player.jumpAnticipation = 0.15f;
            player.dashAnticipation = 0.15f;
            player.dashDuration = 0.25f;
            player.dashRecovery = 0.35f;
            player.taunt1Duration = Clips["victory"].length;
            player.taunt2Duration = Clips["taunt_victory"].length;
            player.ladderExitDuration = Clips["climb_end"].length;
    }

    static void EnsureFinnVisual(ThirdPersonController player)
    {
        if(player.animator.GetComponentsInChildren<Transform>().Count(t=>t.name.Contains(".deform_"))>=20)return;
        var old=player.animator.transform;
        var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Animations/FinnFinal20/idle.fbx");
        var visual=(GameObject)PrefabUtility.InstantiatePrefab(model,old.parent);
        visual.name="Finn";visual.transform.localPosition=old.localPosition;visual.transform.localRotation=old.localRotation;visual.transform.localScale=old.localScale;
        var animator=visual.GetComponent<Animator>();if(!animator)animator=visual.AddComponent<Animator>();
        var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Character/Finn/Finn.mat");
        foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) {skin.sharedMaterials=skin.sharedMaterials.Select(m=>material).ToArray();skin.updateWhenOffscreen=true;}
        player.animator=animator;UnityEngine.Object.DestroyImmediate(old.gameObject);
        Report.Add("REPAIRED scene visual: instantiate Finn model with all 20 segmented arm bones");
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
            scenes=new[]{"Assets/Scenes/FinnPlayground.unity"},locationPathName="Builds/FinnFinal20/FinnFinal20.exe",
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        File.WriteAllText("Tools/finn20_build.txt",build.summary.result+" errors="+build.summary.totalErrors+" warnings="+build.summary.totalWarnings);
        if(build.summary.result!=BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Tools/Finn Final 20/Open Finn and Animator")]
    public static void OpenForReview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/FinnPlayground.unity");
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
                if(children[i].motion && children[i].motion.name=="walk") children[i].threshold=1.2f;
                if(children[i].motion && children[i].motion.name=="run") children[i].threshold=2.88f;
                if(children[i].motion && children[i].motion.name=="crouch_walk") children[i].threshold=.45f;
            }
            tree.children = children; EditorUtility.SetDirty(tree); return tree;
        }
        if (!(motion is AnimationClip clip)) return motion;
        string key = clip.name.ToLowerInvariant();
        if (key.StartsWith("a_")) key = key.Substring(2);
        if (key == "crouch") key = "crouch_walk";
        if (!Clips.TryGetValue(key, out var replacement))
            throw new Exception("Missing original Blender variant for " + clip.name);
        Report.Add("BOUND " + clip.name + " -> original Finn20 " + key);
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
        File.WriteAllLines("Tools/finn20_hierarchy.txt", player.animator.GetComponentsInChildren<Transform>().Select(t => AnimationUtility.CalculateTransformPath(t, player.animator.transform)));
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

