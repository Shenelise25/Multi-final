using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class FinnFinal20Checks
{
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);
    public static void Run()
    {
        var report=new List<string>();
        try {
            EditorSceneManager.OpenScene("Assets/Scenes/FinnPlayground.unity");
            var original=UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            var clone=UnityEngine.Object.Instantiate(original.gameObject);original.gameObject.SetActive(false);
            var p=clone.GetComponent<ThirdPersonController>();var cc=clone.GetComponent<CharacterController>();
            Call(p,"Awake");p.transform.position=new Vector3(50,10,50);
            var ceiling=GameObject.CreatePrimitive(PrimitiveType.Cube);ceiling.transform.position=new Vector3(50,11.5f,50);ceiling.transform.localScale=new Vector3(2,.4f,2);
            Call(p,"SetCrouch",true);Physics.SyncTransforms();
            Require(Mathf.Abs(cc.height-1)<.001f && !p.CanStand(),"Crouch capsule/ceiling check failed");
            UnityEngine.Object.DestroyImmediate(ceiling);Physics.SyncTransforms();Require(p.CanStand(),"Cannot stand after ceiling removed");Call(p,"SetCrouch",false);
            report.Add("PASS crouch height 1m and ceiling guard");
            Require(p.enableTaunt1&&p.enableTaunt2&&p.enableTaunt3&&p.enableTaunt4,"Four taunts not enabled");
            var cameraInput=p.cameraInputController;Require(cameraInput!=null,"Camera input missing");Call(p,"Die");Require(!cameraInput.enabled,"Death camera input not disabled");cameraInput.enabled=true;
            report.Add("PASS four taunt controls and death camera lock");
            var bones=p.animator.GetComponentsInChildren<Transform>();
            Require(bones.Count(b=>b.name.Contains(".deform_"))==20,"Finn segmented arm bones missing");
            var skins=p.animator.GetComponentsInChildren<SkinnedMeshRenderer>();Require(skins.Length>0,"Finn skin missing");
            p.transform.position=Vector3.zero;
            var rest=bones.Select(b=>b.localPosition).ToArray();
            var oldClips=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Character/Finn/Finn.fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToArray();
            var paths=Directory.GetFiles("Assets/Animations/FinnFinal20","*.fbx");Require(paths.Length==20,"Expected 20 exported clips");
            Directory.CreateDirectory("Tools/Finn20Poses");
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(!renderer.transform.IsChildOf(clone.transform))renderer.enabled=false;
            var camera=new GameObject("Finn Pose Camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.16f,.20f);
            var texture=new RenderTexture(640,640,24);camera.targetTexture=texture;
            foreach(var path in paths.OrderBy(v=>v)) {
                var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview"));
                var bindings=AnimationUtility.GetCurveBindings(clip);
                Require(bindings.Any(b=>b.propertyName.StartsWith("m_LocalScale")),"Scale channels missing: "+clip.name);
                Require(bindings.Select(b=>b.path).Distinct().Count(v=>v.Contains(".deform_"))==20,"Arm deformation bake missing: "+clip.name);
                var old=oldClips.FirstOrDefault(c=>c.name==clip.name);
                if(old!=null) {
                    int changed=0;
                    foreach(float phase in new[]{0f,.2f,.4f,.65f,.9f}) {
                        old.SampleAnimation(p.animator.gameObject,old.length*phase);var previous=bones.Select(b=>b.localRotation).ToArray();var positions=bones.Select(b=>b.localPosition).ToArray();
                        clip.SampleAnimation(p.animator.gameObject,clip.length*phase);
                        for(int i=0;i<bones.Length;i++)if(Quaternion.Angle(previous[i],bones[i].localRotation)>2 || Vector3.Distance(positions[i],bones[i].localPosition)>.01f)changed++;
                    }
                    Require(changed>=10,"Motion too similar to previous Finn version: "+clip.name);report.Add("PASS independent poses "+clip.name+" changed samples="+changed);
                }
                float peakStep=0,gap=0,maxHeight=0;Quaternion[] previousRotation=null;
                var baked=new Mesh();
                for(int frame=0;frame<=Mathf.RoundToInt(clip.length*24);frame++) {
                    clip.SampleAnimation(p.animator.gameObject,frame/24f);
                    for(int i=0;i<bones.Length;i++) {
                        var bone=bones[i];Require(float.IsFinite(bone.localPosition.sqrMagnitude)&&float.IsFinite(bone.localScale.sqrMagnitude),"Non-finite bone: "+clip.name);
                        if(previousRotation!=null && bone.name.StartsWith("DEF_"))peakStep=Mathf.Max(peakStep,Quaternion.Angle(previousRotation[i],bone.localRotation));
                        if(bone.name.StartsWith("DEF_") && !bone.name.Contains(".deform_") && bone.name!="DEF_Pelvis")gap=Mathf.Max(gap,Vector3.Distance(rest[i],bone.localPosition));
                    }
                    previousRotation=bones.Select(b=>b.localRotation).ToArray();
                    foreach(var skin in skins) {
                        skin.BakeMesh(baked);
                        foreach(var vertex in baked.vertices) {
                            var point=skin.transform.TransformPoint(vertex);Require(float.IsFinite(point.sqrMagnitude)&&point.magnitude<5,"Invalid/exploded skinned mesh: "+clip.name);
                            maxHeight=Mathf.Max(maxHeight,point.y);
                        }
                    }
                }
                UnityEngine.Object.DestroyImmediate(baked);
                Require(gap<.002f,"Connected joint offset changed: "+clip.name+" "+gap);
                Require(peakStep<60,"Abrupt rotation: "+clip.name+" "+peakStep);
                if(clip.name.StartsWith("crouch_"))Require(maxHeight<1.10f,"Crouch mesh exceeds tunnel headroom: "+maxHeight);
                report.Add("PASS all-frame mesh/arm continuity "+clip.name+" peakAngularStep="+peakStep+" jointGap="+gap+" maxHeight="+maxHeight);
                if(clip.isLooping) {
                    clip.SampleAnimation(p.animator.gameObject,0);var positions=bones.Select(b=>b.localPosition).ToArray();var rotations=bones.Select(b=>b.localRotation).ToArray();
                    clip.SampleAnimation(p.animator.gameObject,clip.length);
                    for(int i=0;i<bones.Length;i++)Require(Vector3.Distance(positions[i],bones[i].localPosition)<.001f && Quaternion.Angle(rotations[i],bones[i].localRotation)<.2f,"Loop seam: "+clip.name+" "+bones[i].name);
                    report.Add("PASS seamless loop "+clip.name);
                }
                clip.SampleAnimation(p.animator.gameObject,clip.length*(clip.name=="death"?.95f:.44f));
                var poseObjects=new List<GameObject>();var bounds=new Bounds();bool first=true;
                foreach(var skin in skins) {
                    var mesh=new Mesh();skin.BakeMesh(mesh);
                    foreach(var vertex in mesh.vertices){var point=skin.transform.TransformPoint(vertex);if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);}
                    var pose=new GameObject("Baked Finn Pose");pose.transform.SetParent(skin.transform,false);pose.AddComponent<MeshFilter>().sharedMesh=mesh;pose.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;poseObjects.Add(pose);skin.enabled=false;
                }
                camera.transform.position=bounds.center+new Vector3(.8f,.3f,1).normalized*bounds.size.magnitude*1.05f;camera.transform.LookAt(bounds.center);camera.Render();RenderTexture.active=texture;
                var image=new Texture2D(640,640,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,640,640),0,0);image.Apply();File.WriteAllBytes("Tools/Finn20Poses/"+clip.name+".png",image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
                foreach(var pose in poseObjects){UnityEngine.Object.DestroyImmediate(pose.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.DestroyImmediate(pose);}foreach(var skin in skins)skin.enabled=true;
            }
            RenderTexture.active=null;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(clone);
            report.Add("RESULT PASS: 20 custom Finn animations, segmented arms, loops, controls and previous-version differences");
            File.WriteAllLines("Tools/finn20_checks.txt",report);EditorSceneManager.OpenScene("Assets/Scenes/FinnPlayground.unity");
        }catch(Exception ex){report.Add("FAIL "+ex);File.WriteAllLines("Tools/finn20_checks.txt",report);throw;}
    }
}
