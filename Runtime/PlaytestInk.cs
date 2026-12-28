#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Keep the automatic startup hook even when the host has no reference to this assembly.
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace Eslinger.Playtest
{
    [DefaultExecutionOrder(-30000)]
    public sealed class PlaytestInk : MonoBehaviour
    {
        public static bool Active {get; private set;}
        public static bool HasFrame {get; private set;}
        public static Key CaptureKey {get; set;}=Key.F8;
        public static Func<string> Context;
        public static Func<bool> MayPause, CanOpen;
        public static bool BlocksInput => Active || Time.frameCount==releaseFrame;
        static int releaseFrame=-1;
        public static Camera CaptureCamera;
        [Serializable] class Report
        {
            public string utc, scene, product, version, build, revision, unity, context, note, cameraName;
            public Vector3 cameraPosition, cameraEuler;
            public int width,height,frame;
            public float scale,fieldOfView,orthoSize;
            public string[] diagnostics;
            public List<Mark> marks;
        }
        [Serializable] class Mark
        {
            public int tool;
            public Color color;
            public string label="", hit="";
            public Vector3 point;
            public List<Vector2> points=new List<Vector2>();
        }
        readonly Queue<string> logs=new Queue<string>();
        readonly string[] tools={"Pen  P","Arrow  A","Box  R","Text  T"};
        static readonly Color[] Palette={
            new Color(1f,.74f,.08f), new Color(1f,.32f,.32f), new Color(.27f,.95f,.55f),
            new Color(.18f,.82f,1f), new Color(.82f,.56f,1f)
        };
        string root, status="", edit="", draft="";
        Keyboard keyboard;
        Report report;
        Texture2D frame;
        Mark stroke;
        Rect canvas;
        int tool, ink, closed=-1;
        bool saving, wasVisible, pausedByInk;
        static PlaytestInk activeOverlay;
        public static bool DeferCursor(CursorLockMode mode, bool visible)
        {
            if (!Active || !activeOverlay) return false;
            activeOverlay.cursor=mode;
            activeOverlay.wasVisible=visible;
            return true;
        }
        static string ReadContext()
        {
            try { return Context?.Invoke() ?? ""; }
            catch(Exception e) { return "Context unavailable: "+e.Message; }
        }
        float until, scale;
        CursorLockMode cursor;
        Camera cam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Active=HasFrame=false; releaseFrame=-1; activeOverlay=null;
            CanOpen=null; Context=null; MayPause=null; CaptureCamera=null;
            CaptureKey=Key.F8;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartInk()
        {
            if (!Application.isBatchMode && (Application.isEditor || Debug.isDebugBuild))
                DontDestroyOnLoad(new GameObject("Playtest Ink").AddComponent<PlaytestInk>());
        }

        static string ReportDirectory()
        {
            const string folder="PlaytestFeedback";
            var parent=Directory.GetParent(Application.dataPath);
            if(Application.isEditor) return Path.Combine(parent.FullName,folder);

            // A development build may be nested under Build/ or copied off the workstation.
            for(var dir=parent;dir!=null;dir=dir.Parent) {
                if(File.Exists(Path.Combine(dir.FullName,"ProjectSettings","ProjectVersion.txt")) &&
                    Directory.Exists(Path.Combine(dir.FullName,"Assets")))
                    return Path.Combine(dir.FullName,folder);
            }
            return Path.Combine(Application.persistentDataPath,folder);
        }
        void Awake()
        {
            root=ReportDirectory();
            Application.logMessageReceived+=Log;
        }
        void Log(string msg,string trace,LogType type)
        {
            if(type==LogType.Log) return;
            if(logs.Count>=12) logs.Dequeue();
            logs.Enqueue(type+" "+msg.Substring(0,Math.Min(600,msg.Length)));
        }
        void Notify(string msg) { status=msg; until=Time.unscaledTime+8; }
        void OnDestroy() { Application.logMessageReceived-=Log; if(Active) Close(); }
        void Close()
        {
            if(keyboard!=null) keyboard.onTextInput-=Type;
            if(frame) Destroy(frame);
            frame=null; stroke=null; edit="";
            if(pausedByInk) Time.timeScale=scale;
            pausedByInk=false;
            activeOverlay=null;
            Cursor.lockState=cursor; Cursor.visible=wasVisible;
            closed=releaseFrame=Time.frameCount;
            Active=HasFrame=saving=false;
        }
        void Type(char ch)
        {
            if(edit!="" && !char.IsControl(ch) && draft.Length<500 && !keyboard.ctrlKey.isPressed && !keyboard[Key.LeftMeta].isPressed && !keyboard[Key.RightMeta].isPressed)
                draft+=ch;
        }
        void Begin(string mode,string value="") { edit=mode; draft=value; }
        void Commit()
        {
            if(edit=="Note") report.note=draft;
            if(edit=="Label" && stroke!=null) {
                stroke.label=draft;
                if(draft.Trim()=="") report.marks.Remove(stroke);
                stroke=null;
            }
            edit="";
        }
        IEnumerator Capture()
        {
            scale=Time.timeScale; cursor=Cursor.lockState; wasVisible=Cursor.visible;
            Active=true; activeOverlay=this;
            keyboard.onTextInput+=Type;
            yield return new WaitForEndOfFrame();
            try {
                frame=ScreenCapture.CaptureScreenshotAsTexture();
                cam=CaptureCamera?CaptureCamera:Camera.main;
                report=new Report { utc=DateTime.UtcNow.ToString("o"),scene=SceneManager.GetActiveScene().name,
                    product=Application.productName,version=Application.version,build=Application.buildGUID,
                    unity=Application.unityVersion,revision=BuildRevision.Value,
                    scale=scale,frame=Time.frameCount,width=frame.width,height=frame.height,
                    diagnostics=logs.ToArray(),marks=new List<Mark>(),note="",context=ReadContext() };
                if(cam) {
                    report.cameraName=cam.name; report.cameraPosition=cam.transform.position;
                    report.cameraEuler=cam.transform.eulerAngles; report.fieldOfView=cam.fieldOfView;
                    report.orthoSize=cam.orthographic?cam.orthographicSize:0;
                }
                // Stopping fixed updates would also stop the input needed to close the overlay.
                pausedByInk=!FixedInput && (MayPause?.Invoke()??true);
                if(pausedByInk) Time.timeScale=0;
                HasFrame=true; status="";
            } catch(Exception e) { Close(); Notify("Capture failed. "+e.Message); }
        }
        static bool FixedInput=>InputSystem.settings.updateMode==InputSettings.UpdateMode.ProcessEventsInFixedUpdate;
        void Update() { if(!FixedInput) ReadInput(); }
        void FixedUpdate() { if(FixedInput) ReadInput(); }
        void ReadInput()
        {
            if(!Active) {
                keyboard=Keyboard.current;
                if(keyboard!=null && CaptureKey!=Key.None && keyboard[CaptureKey].wasPressedThisFrame && Time.frameCount!=closed) {
                    if(CanOpen?.Invoke()??true) StartCoroutine(Capture());
                    else Notify("Capture is disabled by the application.");
                }
                return;
            }
            if(!HasFrame || saving) return;
            Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
            var k=keyboard;
            bool cmd=k.ctrlKey.isPressed || k[Key.LeftMeta].isPressed || k[Key.RightMeta].isPressed;
            if(k.escapeKey.wasPressedThisFrame) {
                if(edit=="") Close();
                else { if(edit=="Label") Undo(); edit=""; }
                return;
            }
            var m=Mouse.current;
            Vector2 pos=m?.position.ReadValue()??Vector2.zero;
            pos.y=Screen.height-pos.y;
            if(m!=null && m.leftButton.wasPressedThisFrame && pos.y<44) {
                if(edit!="") { if(ButtonRect(7).Contains(pos)) Commit(); return; }
                for(int i=0;i<tools.Length;i++)
                    if(ButtonRect(i).Contains(pos)) tool=i;
                for(int i=0;i<Palette.Length;i++)
                    if(SwatchRect(i).Contains(pos)) ink=i;
                if(ButtonRect(4).Contains(pos)) Undo();
                if(ButtonRect(5).Contains(pos)) Begin("Note",report.note);
                if(ButtonRect(6).Contains(pos)) Close();
                if(ButtonRect(7).Contains(pos)) RequestSave();
                return;
            }
            if(edit!="") {
                if(k.backspaceKey.wasPressedThisFrame && draft.Length>0) draft=draft.Substring(0,draft.Length-1);
                if(cmd && k.vKey.wasPressedThisFrame) {
                    string s=(draft+GUIUtility.systemCopyBuffer).Replace("\n"," ").Replace("\r"," ");
                    draft=s.Substring(0,Math.Min(500,s.Length));
                }
                if(k.enterKey.wasPressedThisFrame) { Commit(); if(cmd) RequestSave(); }
                return;
            }
            if(cmd && k.enterKey.wasPressedThisFrame) { RequestSave(); return; }
            if(cmd && k.zKey.wasPressedThisFrame) Undo();
            if(!cmd && stroke==null) {
                if(k.pKey.wasPressedThisFrame) tool=0;
                if(k.aKey.wasPressedThisFrame) tool=1;
                if(k.rKey.wasPressedThisFrame) tool=2;
                if(k.tKey.wasPressedThisFrame) tool=3;
                if(k.nKey.wasPressedThisFrame) { Begin("Note",report.note); return; }
            }
            LayoutCanvas();
            if(m==null) return;
            if(m.leftButton.wasPressedThisFrame && pos.y>=Screen.height-33) {
                if(pos.x>=Screen.width-116) {
                    try { Directory.CreateDirectory(root); Application.OpenURL(new Uri(root).AbsoluteUri); }
                    catch(Exception e) { Notify(e.Message); }
                }
                return;
            }
            Vector2 uv=Rect.PointToNormalized(canvas,pos);
            if(m.leftButton.wasPressedThisFrame && canvas.Contains(pos)) {
                stroke=new Mark{tool=tool,color=Palette[ink]}; stroke.points.Add(uv); report.marks.Add(stroke);
                if(tool==3) { Begin("Label"); return; }
            }
            if(stroke==null) return;
            var pts=stroke.points;
            if(stroke.tool==0) {
                if((pts[pts.Count-1]-uv).sqrMagnitude>0.000002f) pts.Add(uv);
            } else if(pts.Count==1) pts.Add(uv); else pts[1]=uv;
            if(!m.leftButton.isPressed) stroke=null;
        }
        void Undo() { if(report.marks.Count>0) report.marks.RemoveAt(report.marks.Count-1); stroke=null; }
        void LayoutCanvas()
        {
            float s=Mathf.Min(Screen.width/(float)frame.width,Mathf.Max(1,Screen.height-108)/(float)frame.height);
            int w=Mathf.FloorToInt(frame.width*s), h=Mathf.FloorToInt(frame.height*s);
            canvas=new Rect((Screen.width-w)/2,44+(Screen.height-108-h)/2,w,h);
        }
        static void Fill(Rect r,Color c)
        {
            var old=GUI.color; GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=old;
        }
        static void Line(Vector2 a,Vector2 b,Color color)
        {
            var delta=b-a; var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,a);
            Fill(new Rect(a.x-2,a.y-3,delta.magnitude+4,6),new Color(0,0,0,.7f));
            Fill(new Rect(a.x-1,a.y-2,delta.magnitude+2,4),color);
            GUI.matrix=matrix;
        }
        void Draw(Mark mark,Rect area)
        {
            var pts=mark.points;
            Vector2 At(int i)=>Rect.NormalizedToPoint(area,pts[i]);
            Vector2 a=At(0), b=At(pts.Count-1);
            if(mark.tool==3) {
                string text=mark==stroke?draft:mark.label;
                var style=new GUIStyle(GUI.skin.label){fontSize=17,fontStyle=FontStyle.Bold,wordWrap=true,richText=false};
                style.normal.textColor=mark.color;
                var content=new GUIContent(text);
                float w=Mathf.Min(area.width,Mathf.Min(420,style.CalcSize(content).x+22));
                float h=style.CalcHeight(content,w-12)+10;
                Rect r=new Rect(Mathf.Min(a.x,area.xMax-w),Mathf.Min(a.y,area.yMax-h),w,h);
                Fill(r,new Color(.07f,.10f,.15f,.95f)); Fill(new Rect(r.x,r.y,4,h),mark.color);
                GUI.Label(new Rect(r.x+8,r.y+4,w-12,h),content,style); return;
            }
            if(mark.tool==2) {
                var c=new Vector2(a.x,b.y); var d=new Vector2(b.x,a.y);
                Line(a,c,mark.color); Line(c,b,mark.color); Line(b,d,mark.color); Line(d,a,mark.color); return;
            }
            if(pts.Count==1) Line(a,a,mark.color);
            for(int i=1;i<pts.Count;i++) Line(At(i-1),At(i),mark.color);
            if(mark.tool==1) {
                Vector2 v=(a-b).normalized*18, side=new Vector2(-v.y,v.x)*.55f;
                Line(b,b+v+side,mark.color); Line(b,b+v-side,mark.color);
            }
        }
        // Center the palette between four tools and four actions. Share bounds with input.
        static float PaletteWidth=>Mathf.Min(36*Palette.Length,Screen.width*.28f);
        static Rect ButtonRect(int index)
        {
            float unit=(Screen.width-PaletteWidth)/8;
            return new Rect(index*unit+(index<4?0:PaletteWidth)+2,6,unit-4,32);
        }
        static Rect SwatchRect(int index)
        {
            float unit=PaletteWidth/Palette.Length;
            return new Rect((Screen.width-PaletteWidth)/2+index*unit,6,unit,32);
        }
        void DrawPalette()
        {
            for(int i=0;i<Palette.Length;i++) {
                var slot=SwatchRect(i);
                float size=Mathf.Min(22,slot.width-6);
                var square=new Rect(slot.center.x-size/2,slot.center.y-size/2,size,size);
                if(i==ink) {
                    Fill(new Rect(square.x-3,square.y-3,size+6,size+6),Color.white);
                    Fill(new Rect(square.x-1,square.y-1,size+2,size+2),Color.black);
                }
                Fill(square,Palette[i]);
            }
        }
        void OnGUI()
        {
            GUI.depth=-30000;
            if(!HasFrame) {
                if(!Active && Time.unscaledTime<until) GUI.Box(new Rect(10,10,Mathf.Min(760,Screen.width-20),36),status);
                return;
            }
            LayoutCanvas();
            Rect screen=new Rect(0,0,Screen.width,Screen.height);
            Rect area=saving?screen:canvas;
            Fill(screen,new Color(.055f,.075f,.11f));
            GUI.DrawTexture(area,frame,ScaleMode.StretchToFill,false);
            foreach(var mark in report.marks) Draw(mark,area);
            if(saving) return;
            void Button(int index,string name)=>GUI.Box(ButtonRect(index),name,GUI.skin.button);
            if(edit=="") {
                for(int i=0;i<tools.Length;i++) {
                    GUI.backgroundColor=i==tool?Color.cyan:Color.white;
                    Button(i,tools[i]);
                }
                GUI.backgroundColor=Color.white;
                DrawPalette();
                Button(4,"Undo"); Button(5,"Note  N"); Button(6,"Cancel"); Button(7,"Save");
                GUI.Label(new Rect(12,Screen.height-61,Screen.width-24,28),(pausedByInk?"Paused    ":"LIVE • Game continues    ")+report.note);
                GUI.Label(new Rect(12,Screen.height-32,Screen.width-136,28),status==""?"Drag to draw   •   N to add feedback   •   Cmd/Ctrl + Enter to save":status);
                GUI.Box(new Rect(Screen.width-116,Screen.height-33,110,28),"Reports",GUI.skin.button);
            } else {
                GUI.Label(new Rect(12,9,ButtonRect(7).x-16,30),edit+"   /   Enter to apply, Esc to cancel   "+status);
                Button(7,"Apply");
                GUI.Label(new Rect(12,Screen.height-60,Screen.width-24,56),draft+"|");
            }
        }
        void RequestSave()
        {
            if(saving || edit!="") return;
            if(frame.width!=Screen.width || frame.height!=Screen.height) { Notify("Restore original window size before saving."); return; }
            saving=true; StartCoroutine(Save());
        }
        IEnumerator Save()
        {
            // Allow one complete repaint without controls before capturing the composite.
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D marked=null;
            try {
                marked=ScreenCapture.CaptureScreenshotAsTexture();
                foreach(var m in report.marks) {
                    // A live scene may have moved since the screenshot.
                    if(!pausedByInk || !cam) break;
                    var uv=m.tool==2?(m.points[0]+m.points[m.points.Count-1])*.5f:m.points[m.points.Count-1];
                    var ray=cam.ScreenPointToRay(new Vector3(uv.x*frame.width,(1-uv.y)*frame.height,0));
                    if(Physics.Raycast(ray,out RaycastHit hit,cam.farClipPlane)) {
                        m.point=hit.point; m.hit=hit.transform.name;
                        for(var p=hit.transform.parent;p;p=p.parent) m.hit=p.name+"/"+m.hit;
                    }
                }
                string path=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(path+".partial");
                File.WriteAllBytes(Path.Combine(path+".partial","original.png"),frame.EncodeToPNG());
                File.WriteAllBytes(Path.Combine(path+".partial","marked.png"),marked.EncodeToPNG());
                File.WriteAllText(Path.Combine(path+".partial","report.json"),JsonUtility.ToJson(report,true));
                Directory.Move(path+".partial",path);
                Close();
                Notify($"Saved. {CaptureKey} → Reports to open.");
            } catch(Exception e) { saving=false; Notify("Save failed. "+e.Message); }
            finally { if(marked) Destroy(marked); }
        }
    }
}
#endif
