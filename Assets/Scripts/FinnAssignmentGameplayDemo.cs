using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Controls;

// Only enabled by the explicit -finn-assignment-demo command line option.
// Drives the existing controller through Input System devices; never plays Animator states directly.
[DefaultExecutionOrder(-1000)]
public class FinnAssignmentGameplayDemo : MonoBehaviour
{
    ThirdPersonController player;
    CharacterController capsule;
    Keyboard keyboard;
    Mouse mouse;
    Key[] keys=Array.Empty<Key>();
    int mouseButton=-1;
    Camera view;
    Vector3 home;
    string chapter="", controls="";
    string output;
    int frame;
    readonly List<string> chapters=new List<string>();
    string lastChapter="";
    bool recording, finished;
    readonly Dictionary<string,float> observed=new Dictionary<string,float>();
    readonly List<string> evidence=new List<string>();
    Vector3 cameraOffset=new Vector3(2.1f,1.9f,3.1f);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() {
        if(Environment.GetCommandLineArgs().Contains("-finn-assignment-demo"))
            new GameObject("Assignment Gameplay Recording").AddComponent<FinnAssignmentGameplayDemo>();
    }
    IEnumerator Start() {
        Application.runInBackground=true;
        // Native window focus must not disable the virtual gameplay devices during offscreen recording.
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        QualitySettings.vSyncCount=0; Application.targetFrameRate=24;
        Time.captureFramerate=24;
        output=Path.GetFullPath("Submission/Finn/GameplayFrames_"+DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(output);
        player=FindFirstObjectByType<ThirdPersonController>(); capsule=player.GetComponent<CharacterController>();
        view=Camera.main; home=player.transform.position;
        var brain=view.GetComponent<Unity.Cinemachine.CinemachineBrain>(); if(brain) brain.enabled=false;
        keyboard=InputSystem.AddDevice<Keyboard>("AssignmentKeyboard"); mouse=InputSystem.AddDevice<Mouse>("AssignmentMouse");
        InputSystem.onAfterUpdate+=FeedInput;
        view.fieldOfView=48;
        yield return null;
        recording=true; StartCoroutine(Capture());
        yield return Stage("01 / IDLE", "No input",2);
        yield return Tap(Key.LeftCtrl);
        yield return Stage("02 / WALK", "Ctrl + WASD",2.5f,Key.W);
        yield return Tap(Key.LeftCtrl);
        yield return Stage("03 / RUN", "Ctrl + WASD",2.5f,Key.W);
        yield return Stage("RUN TO IDLE", "Release WASD",1.4f);
        Warp(home); yield return Stage("04 / JUMP", "Space",.3f);
        yield return Tap(Key.Space); yield return Hold(1.9f);
        chapter="05 / DASH"; controls="Left Shift";
        yield return Tap(Key.LeftShift); yield return Hold(1.9f);
        Warp(home); yield return Hold(.7f);
        chapter="06 / CROUCH IDLE"; controls="C";
        yield return Tap(Key.C); yield return Hold(2);
        yield return Stage("07 / CROUCH WALK", "C + WASD",2.3f,Key.W);
        yield return Hold(.5f); yield return Tap(Key.C); yield return Hold(.6f);
        Warp(home); yield return Hold(.6f);
        chapter="08-09 / ATTACK COMBO"; controls="Left click, left click in combo window";
        yield return Click(0); yield return Hold(.42f); yield return Click(0); yield return Hold(2.4f);
        yield return Stage("10 / ATTACK IDLE TO IDLE", "Wait for combat stance timeout",6);
        chapter="11 / KICK"; controls="Right click";
        yield return Click(1); yield return Hold(2.3f);
        float[] durations={player.taunt1Duration,player.taunt2Duration,player.taunt3Duration,player.taunt4Duration};
        Key[] digits={Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4};
        for(int i=0;i<4;i++) {
            chapter=(12+i)+" / TAUNT "+(i+1); controls="Key "+(i+1);
            yield return Tap(digits[i]); yield return Hold(durations[i]+.8f);
        }
        var ladder=FindObjectsByType<Ladder>(FindObjectsSortMode.None).First(l=>l.IsValid);
        chapter="LADDER APPROACH"; controls="Gameplay checkpoint: original scene ladder";
        Warp(ladder.climbBottom.position-ladder.transform.forward*.25f+Vector3.up*.05f);
        player.transform.rotation=Quaternion.LookRotation(ladder.transform.forward);
        cameraOffset=-ladder.transform.forward*4.5f+ladder.transform.right*3+Vector3.up*2.3f;
        yield return Hold(1);
        chapter="16 / CLIMB"; controls="E to grab, W/S to climb";
        yield return Tap(Key.E); yield return Hold(.7f);
        keys=new[]{Key.W}; yield return Hold(1.5f); keys=new[]{Key.S}; yield return Hold(.7f);
        chapter="17 / CLIMB END"; controls="W to reach the top";
        keys=new[]{Key.W}; yield return Hold(ladder.GetLength()/player.climbSpeed+1.4f); keys=Array.Empty<Key>();
        yield return Hold(player.ladderExitDuration+1);
        chapter="WATER APPROACH"; controls="Gameplay checkpoint: original water volume";
        var water=FindFirstObjectByType<WaterVolume>();
        var bounds=water.GetComponent<BoxCollider>().bounds;
        Vector3 swimPoint=bounds.center;
        bool found=false;
        for(int x=1;x<=8 && !found;x++) for(int z=1;z<=8 && !found;z++) {
            var candidate=new Vector3(Mathf.Lerp(bounds.min.x,bounds.max.x,x/9f),water.SurfaceHeight-.95f,Mathf.Lerp(bounds.min.z,bounds.max.z,z/9f));
            if(!Physics.Raycast(candidate+Vector3.up*10,Vector3.down,out var hit,40,~(1<<4),QueryTriggerInteraction.Ignore) || hit.point.y<water.SurfaceHeight-1.2f) {swimPoint=candidate;found=true;}
        }
        Warp(swimPoint); cameraOffset=new Vector3(2.1f,2.0f,3.1f); yield return Hold(1.2f);
        yield return Stage("18 / SWIM IDLE", "No movement input in water",2.4f);
        yield return Stage("19 / SWIM", "WASD in water",3,Key.W);
        yield return Hold(1.2f);
        chapter="RETURN TO LAND"; controls="Gameplay checkpoint: spawn"; Warp(home); yield return Hold(1.5f);
        chapter="20 / DEATH"; controls="X - final pose holds; gameplay input disabled";
        yield return Tap(Key.X); yield return Hold(3.7f);
        Vector3 deathPosition=player.transform.position;
        Quaternion deathRotation=player.transform.rotation;
        keys=new[]{Key.W,Key.Space,Key.Digit1}; mouseButton=0;
        yield return Hold(1.2f); keys=Array.Empty<Key>(); mouseButton=-1;
        bool deathLocked=Vector3.Distance(deathPosition,player.transform.position)<.03f && Quaternion.Angle(deathRotation,player.transform.rotation)<.1f && !player.cameraInputController.enabled;
        evidence.Add("Death input lock="+deathLocked);
        string[] required={"idle","walk","run","jump","dash","crouch_idle","crouch_walk","attack_punch_01","attack_punch_02","attack_kick","attack_idle","climb","climb_end","swim","swim_idle","victory","taunt_victory","taunt_3","taunt_4","death"};
        var missing=required.Where(n=>!observed.ContainsKey(n)||observed[n]<.2f).ToArray();
        evidence.AddRange(observed.OrderBy(p=>p.Key).Select(p=>p.Key+" visible seconds="+p.Value.ToString("F2")));
        evidence.Add("Missing="+string.Join(",",missing)); evidence.Add("Frames="+frame);
        evidence.Add("Frame directory="+output);
        evidence.Add("RESULT="+(missing.Length==0 && deathLocked ? "PASS" : "FAIL"));
        File.WriteAllLines("Submission/Finn/gameplay_validation.txt",evidence);
        File.WriteAllLines("Submission/Finn/gameplay_chapters.tsv",chapters);
        yield return Hold(.5f); recording=false; finished=true;
        File.WriteAllText("Submission/Finn/frames_path.txt",output);
        Application.Quit(missing.Length==0 && deathLocked?0:1);
    }
    void FeedInput() {
        if(keyboard==null)return;
        InputState.Change(keyboard,new KeyboardState(keys)); keyboard.MakeCurrent();
        var state=new MouseState(); if(mouseButton>=0)state=state.WithButton((MouseButton)mouseButton);
        InputState.Change(mouse,state); mouse.MakeCurrent();
    }
    void LateUpdate() {
        if(!player||!view)return;
        view.transform.position=player.transform.position+cameraOffset;
        view.transform.LookAt(player.transform.position+Vector3.up*.76f);
        foreach(var info in player.animator.GetCurrentAnimatorClipInfo(0))
            if(info.weight>.2f)observed[info.clip.name]=observed.GetValueOrDefault(info.clip.name)+Time.deltaTime;
        foreach(var info in player.animator.GetNextAnimatorClipInfo(0))
            if(info.weight>.2f)observed[info.clip.name]=observed.GetValueOrDefault(info.clip.name)+Time.deltaTime;
    }
    void Warp(Vector3 destination) {
        capsule.enabled=false; player.transform.position=destination; player.transform.rotation=Quaternion.Euler(0,180,0); capsule.enabled=true;
        Physics.SyncTransforms(); evidence.Add("Checkpoint "+chapter+" "+destination);
    }
    IEnumerator Stage(string title,string input,float duration,params Key[] held) {chapter=title;controls=input;keys=held;yield return Hold(duration);keys=Array.Empty<Key>();}
    IEnumerator Hold(float duration) {for(int n=0;n<Mathf.CeilToInt(duration*24);n++)yield return null;}
    IEnumerator Tap(Key key) {keys=new[]{key};yield return null;keys=Array.Empty<Key>();yield return null;}
    IEnumerator Click(int button) {mouseButton=button;yield return null;mouseButton=-1;yield return null;}
    IEnumerator Capture() {
        var rt=new RenderTexture(1280,720,24); rt.Create(); view.targetTexture=rt;
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
        while(!finished) {
            yield return new WaitForEndOfFrame();
            if(!recording)continue;
            view.Render();
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
            RenderTexture.active=null;
            if(lastChapter!=chapter){chapters.Add((frame/24f).ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+"\t"+chapter+"\t"+controls);lastChapter=chapter;}
            File.WriteAllBytes(Path.Combine(output,frame.ToString("D5")+".jpg"),pixels.EncodeToJPG(86)); frame++;
        }
        view.targetTexture=null; rt.Release(); Destroy(rt); Destroy(pixels);
    }
    void OnGUI() {
        if(!recording)return;
        GUI.color=new Color(0,0,0,.78f);GUI.DrawTexture(new Rect(20,20,Screen.width-40,82),Texture2D.whiteTexture);GUI.color=Color.white;
        var style=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold};
        GUI.Label(new Rect(36,25,Screen.width-70,34),"FINN / FINAL 20   |   "+chapter,style);
        style.fontSize=18;style.fontStyle=FontStyle.Normal;
        GUI.Label(new Rect(36,63,Screen.width-70,30),controls,style);
    }
    void OnDestroy() {InputSystem.onAfterUpdate-=FeedInput; if(keyboard!=null)InputSystem.RemoveDevice(keyboard);if(mouse!=null)InputSystem.RemoveDevice(mouse);Time.captureFramerate=0;}
}
