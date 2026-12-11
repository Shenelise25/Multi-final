using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class AssignmentFinalChecks
{
    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    static void Require(bool result, string message) { if (!result) throw new Exception(message); }

    public static void Run()
    {
        var results = new List<string>();
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
            var original = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            var clone = UnityEngine.Object.Instantiate(original.gameObject);
            clone.name = "ValidationPlayer";
            original.gameObject.SetActive(false);
            var p = clone.GetComponent<ThirdPersonController>();
            var cc = p.GetComponent<CharacterController>();
            Call(p, "Awake");
            p.transform.position = new Vector3(50f, 10f, 50f);
            var ceilingFixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceilingFixture.name = "Temporary Ceiling Check";
            ceilingFixture.transform.position = new Vector3(50f, 11.5f, 50f);
            ceilingFixture.transform.localScale = new Vector3(2.3f, 0.4f, 4f);
            Call(p, "SetCrouch", true);
            Physics.SyncTransforms();
            Require(Mathf.Abs(cc.height - 1f) < 0.001f, "Crouch height must be 1m");
            Require(Mathf.Abs(cc.center.y - 0.5f) < 0.001f, "Crouch capsule feet moved");
            Require(!p.CanStand(), "Standing allowed inside tunnel");
            results.Add("PASS crouch height=1.0, center=0.5, tunnel blocks standing");
            Vector3 start = p.transform.position;
            for (int i = 0; i < 180; i++) cc.Move(Vector3.forward * 0.025f);
            Require(p.transform.position.z > start.z + 3.5f, "Crouched capsule cannot leave tunnel");
            Physics.SyncTransforms();
            Require(p.CanStand(), "Standing blocked outside tunnel");
            Call(p, "SetCrouch", false);
            Require(Mathf.Abs(cc.height - 2f) < 0.001f, "Standing height not restored");
            results.Add("PASS crouched tunnel traversal and standing height=2.0 outside");
            var dummyFixture = new GameObject("Temporary Dummy Check");
            var dummy = dummyFixture.AddComponent<TrainingDummy>();
            Call(dummy, "Awake"); dummy.ReceiveHit(20); dummy.ReceiveHit(30);
            Require(dummy.hitCount == 2 && dummy.totalDamage == 50, "Dummy hit accounting failed");
            results.Add("PASS training dummy hitboxes/counters 2 hits, 50 damage");
            var ladder = UnityEngine.Object.FindObjectsByType<Ladder>(FindObjectsSortMode.None).First(l => l.IsValid);
            Require(ladder.IsValid && ladder.GetLength() > 2f, "Accessible ladder invalid");
            p.transform.position = ladder.climbBottom.position;
            Call(p, "StartClimbing", ladder);
            Require(!cc.enabled, "Ladder mounting did not disable controller");
            Call(p, "StopClimbing");
            Require(cc.enabled, "Ladder release did not restore collisions");
            results.Add("PASS accessible ladder endpoints, mount/release controller lifecycle");
            var input = p.cameraInputController;
            Require(input != null, "Camera input missing");
            Call(p, "Die");
            Require(!input.enabled, "Death failed to disable camera input");
            results.Add("PASS X death disables Cinemachine input");
            input.enabled = true;
            UnityEngine.Object.DestroyImmediate(ceilingFixture);
            UnityEngine.Object.DestroyImmediate(dummyFixture);
            foreach (string path in Directory.GetFiles("Assets/Animations/Final20", "*.fbx"))
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                var bindings = AnimationUtility.GetCurveBindings(clip);
                Require(bindings.Any(b => b.propertyName.StartsWith("m_LocalScale")), "Scale curves missing: " + clip.name);
                foreach (float phase in new[] {0f, 0.25f, 0.5f, 0.75f, 1f})
                {
                    clip.SampleAnimation(p.animator.gameObject, clip.length * phase);
                    foreach (var bone in p.animator.GetComponentsInChildren<Transform>())
                    {
                        Require(float.IsFinite(bone.localPosition.sqrMagnitude) && float.IsFinite(bone.localScale.sqrMagnitude), "Non-finite bone: " + bone.name);
                    }
                }
                if (true)
                {
                    float worstGap = 0f;
                    for (int frame = 0; frame <= Mathf.CeilToInt(clip.length * clip.frameRate); frame++)
                    {
                        clip.SampleAnimation(p.animator.gameObject, Mathf.Min(clip.length, frame / clip.frameRate));
                        foreach (var joint in p.animator.GetComponentsInChildren<Transform>().Where(t =>
                                     t.name.StartsWith("arm1.") || t.name.StartsWith("arm2.") || t.name.StartsWith("hand.") || t.name.StartsWith("leg1.") || t.name.StartsWith("leg2.")))
                        {
                            // A connected bone's local position is its rest offset; compare to the original saved model.
                            string pathToJoint = AnimationUtility.CalculateTransformPath(joint, p.animator.transform);
                            var restJoint = original.animator.transform.Find(pathToJoint);
                            float gap = Vector3.Distance(joint.localPosition, restJoint.localPosition);
                            worstGap = Mathf.Max(worstGap, gap);
                        }
                    }
                    Require(worstGap < 0.001f, "Arm joint offsets changed: " + clip.name + " gap=" + worstGap);
                    results.Add("PASS every-frame arm and leg joint continuity: " + clip.name + " maxLocalGap=" + worstGap);
                }
                results.Add("PASS sample 5 poses, finite transforms and baked scale curves: " + clip.name);
            }
            // All Animator motions must differ in pose from the teacher clips, not only in their file names.
            var teacherClips = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Character/Jake/Models" })
                .Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath)
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            var bones = p.animator.GetComponentsInChildren<Transform>();
            foreach (string file in Directory.GetFiles("Assets/Animations/Final20", "*.fbx"))
            {
                var custom = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                var references = teacherClips.Where(c => c.name == custom.name).ToArray();
                // The two additional taunts have no template counterpart.
                Require(references.Length > 0 || custom.name=="taunt_3" || custom.name=="taunt_4", "No teacher reference for " + custom.name);
                var first=AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Custom/"+custom.name+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview"));
                references=references.Concat(first).ToArray();
                foreach (var teacher in references)
                {
                    int changed = 0;
                    foreach (float phase in new[] { 0f, 0.2f, 0.4f, 0.65f, 0.9f })
                    {
                        teacher.SampleAnimation(p.animator.gameObject, teacher.length*phase);
                        var rotations = bones.Select(t => t.localRotation).ToArray();
                        var positions = bones.Select(t => t.localPosition).ToArray();
                        custom.SampleAnimation(p.animator.gameObject, custom.length*phase);
                        for (int i = 0; i < bones.Length; i++)
                            if (Quaternion.Angle(rotations[i], bones[i].localRotation) > 2f || Vector3.Distance(positions[i], bones[i].localPosition) > 0.01f) changed++;
                    }
                    Require(changed >= 10, "Variant too similar to teacher: " + custom.name);
                }
                var importer = (ModelImporter)AssetImporter.GetAtPath(file);
                if (importer.clipAnimations.Any(c => c.loopTime))
                {
                    custom.SampleAnimation(p.animator.gameObject, 0);
                    var startPositions = bones.Select(t => t.localPosition).ToArray();
                    var startRotations = bones.Select(t => t.localRotation).ToArray();
                    custom.SampleAnimation(p.animator.gameObject, custom.length);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Require(Vector3.Distance(startPositions[i], bones[i].localPosition) < 0.001f, "Loop position seam: " + custom.name);
                        Require(Quaternion.Angle(startRotations[i], bones[i].localRotation) < 0.2f, "Loop rotation seam: " + custom.name);
                    }
                    results.Add("PASS seamless loop " + custom.name);
                }
                results.Add("PASS authored poses differ from every teacher reference: " + custom.name);
            }
            Require(!EditorSceneManager.GetActiveScene().GetRootGameObjects().Any(root =>
                root.name == "Distant Practice Area" || root.name == "Final Homework Test Area"),
                "Practice area still present");
            results.Add("PASS practice area removed");

            p.transform.position = Vector3.zero;
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (!renderer.transform.IsChildOf(clone.transform)) renderer.enabled = false;
            var previewCamera = new GameObject("ValidationCamera").AddComponent<Camera>();
            previewCamera.transform.position = new Vector3(2.8f, 1.8f, 3.5f);
            previewCamera.transform.LookAt(Vector3.up);
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.17f, 0.19f, 0.22f);
            var rt = new RenderTexture(800, 800, 24);
            previewCamera.targetTexture = rt;
            foreach (string name in Directory.GetFiles("Assets/Animations/Final20", "*.fbx").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n))
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Final20/" + name + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                float previewPhase = name == "death" ? 0.92f : name == "idle" ? 0.25f : name == "swim" ? 0.25f : 0.48f;
                clip.SampleAnimation(p.animator.gameObject, clip.length * previewPhase);
                var poseMeshes = new List<GameObject>();
                var bounds = new Bounds();
                bool first = true;
                foreach (var skin in p.animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked = new Mesh(); skin.BakeMesh(baked);
                    foreach (var vertex in baked.vertices)
                    {
                        Vector3 world = skin.transform.TransformPoint(vertex);
                        if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                        else bounds.Encapsulate(world);
                    }
                    // Render the CPU-baked pose; an immediate editor Camera.Render can otherwise
                    // reuse a skinned renderer's previous GPU pose.
                    var poseMesh = new GameObject("Baked Pose " + skin.name);
                    poseMesh.transform.SetParent(skin.transform, false);
                    poseMesh.AddComponent<MeshFilter>().sharedMesh = baked;
                    poseMesh.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    poseMeshes.Add(poseMesh);
                    skin.enabled = false;
                }
                Require(bounds.size.magnitude < 10f, "Retarget scale differs from 2m character: " + name);
                results.Add("BOUNDS " + name + " center=" + bounds.center + " size=" + bounds.size);
                previewCamera.transform.position = bounds.center + new Vector3(0.8f, 0.3f, 1f).normalized * bounds.size.magnitude * 1.3f;
                previewCamera.transform.LookAt(bounds.center);
                previewCamera.Render();
                RenderTexture.active = rt;
                var image = new Texture2D(800, 800, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 800, 800), 0, 0); image.Apply();
                File.WriteAllBytes("Tools/final20_pose_" + name + ".png", image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                foreach (var poseMesh in poseMeshes)
                {
                    UnityEngine.Object.DestroyImmediate(poseMesh.GetComponent<MeshFilter>().sharedMesh);
                    UnityEngine.Object.DestroyImmediate(poseMesh);
                }
            }
            RenderTexture.active = null;
            previewCamera.targetTexture = null;
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(previewCamera.gameObject);
            UnityEngine.Object.DestroyImmediate(clone);
            File.WriteAllLines("Tools/final20_checks.txt", results);
            EditorSceneManager.OpenScene("Assets/Scenes/JakePlayground.unity");
        }
        catch (Exception ex) { results.Add("FAIL " + ex); File.WriteAllLines("Tools/final20_checks.txt", results); throw; }
    }
}
