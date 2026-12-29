using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using FlyLab;

public class Lab : MonoBehaviour
{
    public Assay stage;
    public UIDocument screen;
    internal Brain brain;
    internal Atlas atlas;
    internal AnatomicalView view;
    internal Workbench ui;
    internal Embodiment animal;
    internal bool Walking=>animal!=null&&animal.Active;
    internal bool Running, Protocol, Finished, Armed=true;
    internal int Rate=200;
    internal readonly float[] Speeds={.1f,.25f,.5f,1f};
    internal int Speed=1;
    internal bool Verifying, Capturing;
    double pending;
    float nextRefresh;
    PanelSettings runtimePanel;
    RenderTexture proofTarget;
    internal int FrameWidth=>proofTarget?proofTarget.width:Screen.width;
    internal int FrameHeight=>proofTarget?proofTarget.height:Screen.height;
    int instance=-1;

    void Start()
    {
        try
        {
            Verifying=Array.IndexOf(Environment.GetCommandLineArgs(),"-verifyFly")>=0;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            var data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support","FlyLab");
            Directory.CreateDirectory(data);
            instance=Brain.fw_claim(Path.Combine(data,"player.lock"));
            if(instance==-1)
            {
                Debug.Log("FlyLab ya está abierto.");
                enabled=false;
                Application.Quit(Verifying?73:0);
                return;
            }
            if(instance<0)throw new IOException("No se pudo reservar la sesión de FlyLab.");
#endif
            QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowDistance=20;
            QualitySettings.shadowResolution=ShadowResolution.VeryHigh;QualitySettings.antiAliasing=4;
            QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            Application.runInBackground=true;
            runtimePanel=Instantiate(screen.panelSettings);
            if(Verifying && Application.isBatchMode)
            {
                proofTarget=Proof.Target();
                runtimePanel.targetTexture=proofTarget;
                runtimePanel.clearColor=true;
            }
            screen.panelSettings=runtimePanel;
            brain=new Brain();
            atlas=new Atlas(brain);
            stage.Set(0,true);stage.ResetMouth();stage.Home();
            view=new GameObject("Anatomía  •  FAFB v783").AddComponent<AnatomicalView>();
            view.Init(brain,atlas);
            stage.lens.enabled=false;view.Lens.enabled=false;
            ui=new Workbench(this);
            if(!Verifying)Explore(true);
            Debug.Log($"FlyLab initialized. Indexed {atlas.Skeletons} skeletons. Synapses: {atlas.HasSynapses}");
            if(Verifying)
            {
                Running=false;
                Application.logMessageReceived+=CheckVerification;
                StartCoroutine(Proof.Verify(this));
            }
        }
        catch(Exception e)
        {
            Debug.LogException(e);enabled=false;
            if(Verifying){Application.Quit(1);return;}
            var root=screen.rootVisualElement;
            root.Clear();root.style.backgroundColor=Color.black;
            var msg=new Label("No se pudo iniciar FlyLab. "+e.Message);
            msg.style.color=Color.white;msg.style.fontSize=20;msg.style.whiteSpace=WhiteSpace.Normal;root.Add(msg);
        }
    }
    internal Texture2D CaptureFrame()
    {
        if(!proofTarget)return ScreenCapture.CaptureScreenshotAsTexture();
        var previous=RenderTexture.active;
        try
        {
            RenderTexture.active=proofTarget;
            var image=new Texture2D(FrameWidth,FrameHeight,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,FrameWidth,FrameHeight),0,0,false);
            image.Apply(false);
            return image;
        }
        finally {RenderTexture.active=previous;}
    }
    static void CheckVerification(string logString,string stackTrace,LogType type)
    {
        if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert)
            Application.Quit(1);
    }
    internal void Explore(bool enable,bool run=false,int seed=42,int flags=0,int heading=Embodiment.DefaultHeading)
    {
        view.InspectTime(-1);
        Running=false;pending=0;Protocol=Finished=Armed=false;
        if(enable)
        {
            try
            {
                animal??=new Embodiment(this);
                animal.Start(seed,flags,heading);
                stage.Home();
                ui.Select(animal.Channels[8][0],0);
                Running=run;
                Debug.Log($"Exploración lista. Semilla {seed}, controles {flags}, {animal.Pieces.Length} piezas, {animal.Posts.Length} pilares, dt {Embodiment.Tick/10} ms.");
            }
            catch(Exception error)
            {
                Debug.LogException(error);
                Explore(false);
                ui.Notice("No se pudo iniciar la marcha. "+error.Message);
                return;
            }
        }
        else
        {
            animal?.Leave();
            brain.SetInputs(atlas,false);brain.Reset(seed);
            stage.Set(0,true);stage.ResetMouth();stage.Home();
            view.RefreshInputs();
            ui.Select(brain.Inputs[0],0);
            Armed=true;
        }
        ui.Refresh();
    }
    internal void Reset(bool contact,int seed,bool fixedDuration=false,bool? restricted=null)
    {
        if(Walking){Explore(true,true,seed,animal.Flags,animal.InitialHeading);return;}
        view.InspectTime(-1);
        Armed=false;
        if(restricted.HasValue && restricted.Value!=brain.Restricted)
        {
            brain.SetInputs(atlas,restricted.Value);
            view.RefreshInputs();
        }
        stage.Set(contact?1:0,true);stage.ResetMouth();
        pending=0;Protocol=fixedDuration;Finished=false;
        brain.Reset(seed);Running=true;
        ui?.Refresh();
    }
    internal void Toggle()
    {
        view.InspectTime(-1);
        if(Walking){animal.Finish();animal.InspectPose(-1);}
        Armed=false;
        if(Finished){Finished=false;Protocol=false;}
        Running=!Running;
    }
    internal void SetDrop(float location,bool immediate=false)
    {
        view.InspectTime(-1);
        if(Finished)Running=true;
        Protocol=Finished=false;
        stage.Set(location,immediate);
    }
    internal void ToggleDrop()
    {
        if(Walking){animal.SetFood(animal.Goal,!animal.Food);ui.Refresh();return;}
        // The first click runs the reproducible assay. Dragging the
        // capillary, withdrawing early or resuming gives manual control.
        bool start=Armed && stage.Requested<=.5f && brain.Tick==0;
        SetDrop(stage.Requested>.5f?0:1);
        if(start)Protocol=true;
    }
    internal void SetRate(int hz)
    {
        view.InspectTime(-1);
        Rate=Mathf.Clamp(hz,0,300);Protocol=Finished=false;
    }
    internal void Step()
    {
        if(view.Cursor>=0)
        {
            if(Walking&&view.Cursor<brain.Tick-1)ui.InspectInterval(view.Cursor+Embodiment.Tick);
            else view.InspectTime(view.Cursor<brain.Tick-1?view.Cursor+10:-1);
            return;
        }
        Armed=false;
        Running=false;Finished=false;
        Advance(Walking?Embodiment.Tick:10);
    }
    internal void Advance(int ticks)
    {
        if(Walking)
        {
            for(int k=0;k+Embodiment.Tick<=ticks;k+=Embodiment.Tick)animal.Advance();
            animal.Scene.Present(1);return;
        }
        if(Protocol)ticks=Math.Min(ticks,Brain.Second-brain.Tick);
        if(ticks<=0)return;
        // A substep never spans more than 5 ms of biological time.
        while(ticks>0)
        {
            int n=Math.Min(50,ticks);
            brain.Advance(n,stage.Touching?Rate:0);
            ticks-=n;
            int sum=0;
            for(int k=brain.Total-1;k>=brain.FirstInWindow;k--)
            {
                var e=brain.Event(k);
                if(e.Time<brain.Tick-500)break;
                if(brain.Kind[e.Cell]==2)sum++;
            }
            stage.Mouth(Mathf.Clamp01(sum/6f),n*.0001f);
        }
        if(Protocol && brain.Tick>=Brain.Second){Running=false;Protocol=false;Finished=true;pending=0;}
    }
    void Update()
    {
        if(ui==null)return;
        ui.ProcessComparison();
        int limit=Verifying||Application.isFocused?60:Running?20:10;
        if(Application.targetFrameRate!=limit)Application.targetFrameRate=limit;
        ui.Resize(runtimePanel);
        if(!Verifying && !ui.ModalOpen)
        {
            if(Input.GetKeyDown(KeyCode.Space)){Toggle();ui.Blur();}
            if(Input.GetKeyDown(KeyCode.R))Reset(stage.Requested>.5f,brain.Seed,Protocol||Finished);
            if(Input.GetKeyDown(KeyCode.S) && (!Walking || view.Cursor<0))ToggleDrop();
            if(Walking && view.Cursor<0 && Input.GetKeyDown(KeyCode.P))animal.SetDust(!animal.Dust);
            if(Walking && Input.GetKeyDown(KeyCode.V))ui.ToggleEyes();
            if(Walking && Input.GetKeyDown(KeyCode.M))stage.Arena(!stage.IsArena);
            if(Input.GetKeyDown(KeyCode.RightArrow))Step();
            if(Input.GetKeyDown(KeyCode.LeftArrow) && brain.Tick>0)
            {
                Running=false;
                if(Walking)ui.InspectInterval((view.Cursor<0?brain.Tick-1:view.Cursor)-Embodiment.Tick);
                else view.InspectTime(Mathf.Max(0,(view.Cursor<0?brain.Tick:view.Cursor)-10));
            }
            if(Input.GetKeyDown(KeyCode.F))ui.Search();
            if(Input.GetKeyDown(KeyCode.H))ui.Head();
            if(Input.GetKeyDown(KeyCode.E))ui.ToggleEdition();
            if(Input.GetKeyDown(KeyCode.T))ui.ToggleFigure();
            if(Input.GetKeyDown(KeyCode.G))ui.ToggleStrips();
            if(Input.GetKeyDown(KeyCode.B))ui.Interior();
            if(Input.GetKeyDown(KeyCode.D))ui.Depth();
            if(Input.GetKeyDown(KeyCode.Escape))ui.Back();
        }
        else if(!Verifying && Input.GetKeyDown(KeyCode.Escape))ui.CloseModal();
        float delta=Capturing?1f/30:Mathf.Min(.08f,Time.unscaledDeltaTime);
        if(Walking)animal.InspectPose(view.Cursor);
        stage.Animate(delta);
        if(Armed && stage.Touching){Armed=false;Running=true;}
        if(Running && !ui.ModalOpen && ui.Ready)
        {
            pending+=delta*Speeds[Speed]*Brain.Second;
            if(Walking)
            {
                try
                {
                    if(Capturing)
                    {
                        while(pending>=Embodiment.Tick){animal.Advance();pending-=Embodiment.Tick;}
                        animal.Scene.Present((float)pending/Embodiment.Tick);
                    }
                    else animal.RealTime(ref pending);
                }
                catch(Exception e)
                {
                    Running=false;pending=0;Debug.LogException(e);ui.Notice(e.Message);
                }
            }
            else
            {
                int n=(int)pending;pending-=n;
                Advance(n);
            }
        }
        else if(Walking)
        {
            try{animal.Finish();animal.Scene.Present(1);}
            catch(Exception e){Running=false;pending=0;Debug.LogException(e);ui.Notice(e.Message);}
        }
        ui.Cameras();
        if(Capturing || Time.unscaledTime>=nextRefresh)
        {
            ui.Refresh();nextRefresh=Time.unscaledTime+.0333f;
        }
    }
    internal string Export(string parent)
    {
        string dir=brain.Export(parent);
        atlas.Export(dir,view);
        if(Walking)animal.Export(dir);
        ui.ExportComparison(dir);
        return dir;
    }
    internal void Save()
    {
        try
        {
            string dir=Export(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
            Debug.Log("Saved recording "+dir);
            ui.Notice("Registro guardado en Descargas  /  "+Path.GetFileName(dir));
        }
        catch(Exception e){Debug.LogException(e);ui.Notice("No se pudo exportar el registro. "+e.Message);}
    }
    void OnDestroy()
    {
        if(Verifying)Application.logMessageReceived-=CheckVerification;
        if(view)view.Lens.enabled=false;
        ui?.Dispose();animal?.Dispose();atlas?.Dispose();brain?.Dispose();
        if(view)Destroy(view.gameObject);
        if(proofTarget){runtimePanel.targetTexture=null;proofTarget.Release();Destroy(proofTarget);}
        if(runtimePanel)Destroy(runtimePanel);
        if(instance>=0){Brain.fw_release(instance);instance=-1;}
    }
}
