using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace FlyLab
{
    // Local recording of the actual player. The only scripted actions are
    // those of the operator and cameras. All neural events are computed live.
    internal static class Demo
    {
        const int Fps=30;
        internal const int Length=26*Fps;
        internal const int MacroLength=13*Fps;
        const int SugarLength=15*Fps;
        static float Ease(int frame,int a,int b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,frame));
        public static IEnumerator Foraging(Lab lab)
        {
            var dir=Environment.GetEnvironmentVariable("FLY_FRAMES");
            if(string.IsNullOrEmpty(dir))throw new ArgumentException("Falta FLY_FRAMES");
            Directory.CreateDirectory(dir);
            lab.Capturing=true;Time.captureFramerate=Fps;
            lab.Speed=1;lab.Explore(true,false,42,Embodiment.AirDust);
            var s=lab.stage;var fly=lab.animal;
            var wait=new WaitForEndOfFrame();
            for(int k=0;k<10;k++)yield return null;
            bool figure=Array.IndexOf(Environment.GetCommandLineArgs(),"-figureClip")>=0;
            if(figure){lab.ui.FilmTime=0;lab.ui.ToggleFigure();}
            bool brushed=false,ate=false;
            const int frames=23*Fps;
            for(int k=0;k<frames;k++)
            {
                // Only operate the UI and the camera. The brain controls
                // the order, duration and outcome of all motor actions.
                lab.ui.FilmTime=(float)k/Fps;
                if(figure)
                {
                    // Keep the anatomy and clock continuous through the camera cuts.
                    int nearest=Math.Min(Math.Abs(k-189),Math.Min(Math.Abs(k-338),Math.Abs(k-462)));
                    lab.ui.SpecimenOpacity=Ease(nearest,0,10);
                }
                if(k==24 || k==630)
                {
                    if(figure)lab.Toggle();else Proof.Click(lab,"walkToggle");
                }
                if(k>=82 && k<187)
                {
                    float t=Ease(k,82,119)-Ease(k,153,185);
                    s.Width=5.65f-1.95f*t;s.Azimuth=28+20*t;s.Elevation=21-8*t;
                    s.Center=new Vector3(.33f,0,0)*t;
                }
                if(k==189){if(figure)s.Arena(true);else Proof.Click(lab,"overview");}
                if(k==227){if(figure)fly.Scene.Field(true);else Proof.Click(lab,"odorField");}
                if(!figure&&(k==253 || k==389))Proof.Click(lab,"eyes");
                if(k==338){if(figure)s.Home();else Proof.Click(lab,"follow");}
                if(k>=340 && k<439)s.Azimuth=28-15*Ease(k,345,429);
                if(k==462)s.FocusMouth();
                if(k==564){if(figure)lab.ui.Head();else Proof.Click(lab,"head");}
                if(k>=587 && k<640)s.Azimuth=72+22*Ease(k,587,639);
                if(!figure && k==644)Proof.Click(lab,"channel4");
                yield return null;
                yield return wait;
                brushed|=fly.Mode==6;ate|=fly.Mode==5;
                var frame=lab.CaptureFrame();
                File.WriteAllBytes(Path.Combine(dir,k.ToString("D4")+".jpg"),frame.EncodeToJPG(96));
                UnityEngine.Object.Destroy(frame);
            }
            if(!brushed || fly.Dust || !ate || lab.Running || fly.Exposures.Count==0)
                throw new InvalidOperationException("Sesión de vídeo incompleta");
            Debug.Log("Video export "+lab.Export("/tmp/FlyLab-validation"));
            Debug.Log($"Walk clip saved {frames} frames at {Fps} fps. {lab.brain.Tick} ticks, {lab.brain.Total} spikes.");
            Time.captureFramerate=0;lab.Capturing=false;
        }
        // A second, focused walkthrough, recorded from the full UI. Use
        // the same commands as the operator, including the ordinary trial.
        static void MacroFrame(Lab lab,int k)
        {
            var s=lab.stage;
            if(k==0){s.Depth=false;s.Interior=false;s.Azimuth=21;s.Elevation=15;}
            if(k==30)Proof.Click(lab,"depth");
            if(k==57)Proof.Click(lab,"drop");
            if(k>=61 && k<=99)
            {
                float u=Ease(k,61,99);
                s.Width=Mathf.Lerp(5.3f,2.66f,u);
                s.Center=Vector3.Lerp(new Vector3(.016f,.89f,0),new Vector3(.87f,1.08f,0),u);
                s.Azimuth=21+19*u;
                s.Elevation=15+3*u;
            }
            if(k==99)Proof.Click(lab,"interior");
            if(k==121)Proof.Click(lab,"head");
            if(k>=145 && k<=244)
            {
                s.Azimuth=72+36*Ease(k,145,244);
                s.Elevation=27-7*Ease(k,145,244);
            }
            if(k==207)
            {
                if(!lab.Finished || lab.brain.Total!=16330)throw new Exception("Incomplete macro trial");
                lab.ui.Expand(0);
            }
            if(k==249)Proof.Click(lab,"interior");
            if(k==277)Proof.Click(lab,"interior");
            if(k>=277 && k<366)
            {
                s.Azimuth=108-40*Ease(k,277,365);
                s.Elevation=20+10*Ease(k,277,365);
            }
            if(k==314)lab.ui.Expand(0);
            if(k>=320 && k<=370)lab.view.InspectTime(Mathf.RoundToInt(500*Ease(k,320,370)));
            if(k==371)lab.view.InspectTime(-1);
        }
        // Keep the frontal atlas stationary. The specimen camera moves
        // from physical contact to the cranial projection and back again.
        static void SugarFrame(Lab lab,int k)
        {
            var s=lab.stage;
            if(k==51)lab.ToggleDrop();
            if(k>=86 && k<=160)
            {
                float u=Ease(k,86,160);
                s.Width=Mathf.Lerp(5.3f,2.53f,u);
                s.Center=Vector3.Lerp(new Vector3(.016f,.89f,0),new Vector3(.95f,1.025f,0),u);
                s.Azimuth=28-9*u;s.Elevation=14-3*u;
            }
            if(k==190)lab.ui.Head();
            if(k>=213 && k<=313)
            {
                float u=Ease(k,213,313);
                s.Azimuth=72+29*u;s.Elevation=27-8*u;
            }
            if(k>=318 && k<=391)
            {
                float u=Ease(k,318,391);
                s.Center=Vector3.Lerp(Assay.HeadCenter-Vector3.up*.012f,new Vector3(.016f,.89f,0),u);
                s.Azimuth=101-73*u;s.Elevation=19-5*u;
                s.Width=Mathf.Exp(Mathf.Lerp(Mathf.Log(1.34f),Mathf.Log(5.3f),u));
            }
        }
        public static IEnumerator Render(Lab lab)
        {
            var dir=Environment.GetEnvironmentVariable("FLY_FRAMES");
            if(string.IsNullOrEmpty(dir))throw new ArgumentException("Falta FLY_FRAMES");
            Directory.CreateDirectory(dir);
            lab.Capturing=true;Time.captureFramerate=Fps;
            lab.Speed=1;lab.SetRate(200);lab.Reset(false,42,false,false);
            lab.Running=false;lab.Armed=true;
            lab.stage.Home();
            lab.stage.Interior=false;
            lab.stage.Depth=true;
            lab.ui.Select(lab.brain.Left,0);
            lab.view.ShowActive=true;
            var wait=new WaitForEndOfFrame();
            for(int k=0;k<10;k++)yield return null;
            bool macro=Array.IndexOf(Environment.GetCommandLineArgs(),"-macroClip")>=0;
            bool sugar=Array.IndexOf(Environment.GetCommandLineArgs(),"-sugarClip")>=0;
            if(sugar)
            {
                lab.Speed=0;lab.stage.Interior=true;
                lab.ui.FilmTime=0;lab.ui.ToggleFigure();
            }
            int frames=sugar?SugarLength:macro?MacroLength:Length;
            for(int k=0;k<frames;k++)
            {
                lab.ui.FilmTime=(float)k/Fps;
                if(sugar)SugarFrame(lab,k);
                else if(macro)MacroFrame(lab,k);
                else GeneralFrame(lab,k);
                yield return null;
                yield return wait;
                var frame=lab.CaptureFrame();
                File.WriteAllBytes(Path.Combine(dir,k.ToString("D4")+".jpg"),frame.EncodeToJPG(96));
                UnityEngine.Object.Destroy(frame);
            }
            if(sugar)
            {
                var b=lab.brain;
                if(!lab.Finished || b.Tick!=Brain.Second || b.Total!=16330 || b.Window[b.Left]!=60 || b.Window[b.Right]!=89)
                    throw new InvalidOperationException("La grabación de sacarosa no reproduce el ensayo.");
                Debug.Log("Sugar clip export "+lab.Export("/tmp/FlyLab-validation"));
            }
            Debug.Log($"FlyLab rendered {frames} frames at {Fps} fps");
            Time.captureFramerate=0;lab.Capturing=false;
        }
        static void GeneralFrame(Lab lab,int k)
        {
            if(k<67)
            {
                float move=Ease(k,24,65);
                lab.stage.Azimuth=18+16*Ease(k,0,65);
                lab.stage.Elevation=18-5*move;
                lab.stage.Width=5.42f-2.49f*move;
                lab.stage.Center=Vector3.Lerp(new Vector3(.016f,.89f,0),new Vector3(.74f,1,0),move);
            }
            if(k==33)Proof.Click(lab,"drop");
            if(k==54)Proof.Click(lab,"interior");
            if(k==67)Proof.Click(lab,"head");
            if(k>=91 && k<218)
            {
                lab.stage.Azimuth=72+40*Ease(k,91,210);
                lab.stage.Elevation=27-7*Ease(k,91,210);
            }
            if(k==119)Proof.Click(lab,"mode1");
            if(k>=122 && k<162)lab.view.Orbit(new Vector2(.53f,.04f));
            if(k==172)
            {
                if(lab.Running || !lab.Finished || lab.brain.Total!=16330 || lab.brain.Tick!=10000)
                    throw new Exception("Unexpected acquisition "+lab.brain.Tick+" / "+lab.brain.Total);
                Proof.Click(lab,"present");
            }
            if(k==218){Proof.Click(lab,"present");Proof.Click(lab,"mode3");}
            if(k>=218 && k<292)
            {
                float move=Ease(k,218,291);
                lab.stage.Azimuth=112-40*move;
                lab.stage.Elevation=20+7*move;
            }
            if(k>=222 && k<290)lab.view.Orbit(new Vector2(.75f,.08f));
            if(k==292)lab.ui.Select(lab.brain.Left,2);
            if(k>=302 && k<358)lab.view.Orbit(new Vector2(-.7f,-.09f));
            if(k==360)lab.ui.Connect(lab.brain.Connections(lab.brain.Left,true)[0]);
            if(k>=368 && k<422)lab.view.Orbit(new Vector2(.77f,.08f));
            if(k==424)lab.view.FocusContacts();
            if(k==459 && lab.view.Sites>0)
            {
                var p=lab.view.Lens.WorldToViewportPoint(lab.view.Contact(0));
                lab.view.PickSite(new Vector2(p.x,1-p.y),400);
            }
            if(k==499)
            {
                lab.ui.Connect(lab.brain.Connections(lab.brain.Left,true)[1]);
                Proof.Click(lab,"experiment");
            }
            if(k==624)
            {
                lab.ui.CloseModal();
                lab.ui.Select(lab.brain.Left,1);
                lab.stage.FocusMouth();
                lab.Toggle();
            }
            if(k==657)Proof.Click(lab,"drop");
            if(k==705){lab.stage.Home();lab.ui.Select(lab.brain.Left,0);}
            if(k==737)lab.stage.Arena(true);
            if(k>737)lab.stage.Azimuth+=.18f;
        }
    }
}
