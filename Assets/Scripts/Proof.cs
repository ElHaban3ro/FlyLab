using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyLab
{
    // Executed only by ./inspect or by a player launched with -verifyFly.
    internal static class Proof
    {
        // In batch mode macOS provides no drawable for ScreenCapture. Route
        // the same two cameras and UI Toolkit panel into an offscreen target.
        public static RenderTexture Target()
        {
            var args=Environment.GetCommandLineArgs();
            int Dimension(string name,int fallback)
            {
                int i=Array.IndexOf(args,name);
                return i>=0 && i+1<args.Length && int.TryParse(args[i+1],out int n)
                    ?Mathf.Clamp(n,450,4096):fallback;
            }
            var rt=new RenderTexture(Dimension("-screen-width",1440),Dimension("-screen-height",900),24,
                RenderTextureFormat.ARGB32){name="FlyLab verification"};
            if(!rt.Create())throw new InvalidOperationException("No se pudo crear la superficie de prueba.");
            Debug.Log($"Offscreen target {rt.width}x{rt.height}");
            return rt;
        }
        static IEnumerator Grab(Lab lab,string name)
        {
            lab.ui.Refresh();
            yield return new WaitForSecondsRealtime(.16f);
            yield return null;yield return null;
            yield return new WaitForEndOfFrame();
            var img=lab.CaptureFrame();
            var pixels=img.GetRawTextureData<byte>();
            bool varied=false;
            for(int k=513;k<pixels.Length;k+=513)if(Math.Abs(pixels[k]-pixels[0])>32){varied=true;break;}
            Check(varied,"Blank image "+name);
            File.WriteAllBytes("/tmp/fly-"+name+".png",img.EncodeToPNG());
            UnityEngine.Object.Destroy(img);
        }
        static void Trial(Lab lab,bool sugar,int seed,int expected,int left,int right)
        {
            lab.SetRate(200);
            lab.Reset(sugar,seed,true);lab.Running=false;
            for(int frame=0;frame<402 && !lab.Finished;frame++)lab.Advance(25+frame%67);
            var b=lab.brain;
            Check(b.Total==expected && b.Window[b.Left]==left && b.Window[b.Right]==right && lab.Finished && b.Tick==10000,
                "Unexpected assay result at seed "+seed);
            Debug.Log($"Assay {seed}, {b.Active} cells fired, {b.Total} spikes, L={b.Window[b.Left]}, R={b.Window[b.Right]}");
            Debug.Log("Validation CSV "+b.Export("/tmp/FlyLab-validation"));
        }
        static void Check(bool good,string message)
        {
            if(good)return;
            Debug.LogError("Test failed: "+message);Application.Quit(1);
            throw new InvalidOperationException(message);
        }
        internal static void Click(Lab lab,string name)
        {
            var b=lab.screen.rootVisualElement.Q<Button>(name);
            Check(b!=null,"Control not found: "+name);
            using var ev=NavigationSubmitEvent.GetPooled();
            ev.target=b;b.SendEvent(ev);
        }
        static IEnumerator Optics(Lab lab)
        {
            var s=lab.stage;
            var head=lab.ui.cranial;
            var map=lab.view;
            var model=lab.brain;
            int tick=model.Tick,total=model.Total;
            Check(s.Interior && s.Depth,"The two visual layers should start enabled");
            var projected=s.lens.WorldToViewportPoint(Assay.HeadCenter);
            Check(s.HitsHead(new Vector2(projected.x,1-projected.y)) && !s.HitsHead(Vector2.zero),"Head click target");
            var left=head.Position(new Vector3(-347.43f,-47.54f,18.35f));
            var right=head.Position(new Vector3(311.36f,-32.25f,-17.02f));
            Check(left.z>.20f && right.z<-.20f && left.x<.757f && right.x<.757f,"Optic lobe registration");
            Click(lab,"head");
            for(int i=0;i<360 && s.Moving;i++)yield return null;
            Check(!s.Moving && s.Width<1.5f && s.Touching,"Head framing changed the assay");
            yield return Grab(lab,"head");
            Check(head.RenderedTime==tick && head.RecentCount>0 && head.RecentSomas>0,"Missing activity in head");
            var expected=new System.Collections.Generic.HashSet<int>();
            for(int i=total-1;i>=model.FirstInWindow;i--)
            {
                var e=model.Event(i);
                if(e.Time<tick-AnatomicalView.Flash)break;
                if(model.Kind[e.Cell]==0 && e.Cell!=map.Neuron)expected.Add(e.Cell);
            }
            Check(expected.Count==head.RecentCount,"Different flash window in the specimen");
            int structure=head.Projections;
            int graph=lab.ui.MapFrames;
            Click(lab,"depth");
            yield return Grab(lab,"focus-off");
            Check(!s.Depth && s.Interior && structure==head.Projections && graph==lab.ui.MapFrames,"Optics triggered neural work");
            Click(lab,"depth");Click(lab,"interior");
            yield return Grab(lab,"exterior");
            Check(s.Depth && !s.Interior && graph==lab.ui.MapFrames,"Exterior toggle affected map");
            Click(lab,"interior");
            map.InspectTime(0);
            yield return Grab(lab,"head-zero");
            Check(head.RenderedTime==0 && head.RecentCount==0,"Future spikes in head");
            lab.ui.Expand(0);
            map.InspectTime(-1);
            yield return Grab(lab,"head-full");
            Check(head.RenderedTime==tick,"Hidden neural panel blocked the cranial rendering");
            int first=model.Event(model.FirstMotor).Time;
            int mapFrames=lab.ui.MapFrames,projections=head.Projections;
            map.InspectTime(first);
            yield return Grab(lab,"head-onset");
            Check(head.RenderedTime==first,$"Scrubbing head at {first}, got {head.RenderedTime}");
            Check(mapFrames==lab.ui.MapFrames,$"Hidden map rendered {lab.ui.MapFrames-mapFrames} extra frames");
            Check(head.Projections==projections,$"Changed cranial projection while scrubbing {projections} -> {head.Projections}");
            map.InspectTime(-1);
            var center=s.Center;
            s.Azimuth=90;s.Elevation=12;yield return Grab(lab,"head-front");
            s.Azimuth=18;s.Elevation=12;yield return Grab(lab,"head-side");
            s.Azimuth=129;s.Elevation=37;yield return Grab(lab,"head-left");
            s.Azimuth=40;s.Elevation=78;yield return Grab(lab,"head-top");
            Check(s.Center==center && head.Projections>=projections+4,"Orbit did not update the brain projection");
            lab.ui.Expand(0);
            s.Home();
            yield return Grab(lab,"head-return");
            Check(tick==model.Tick && total==model.Total && s.Touching && map.Cursor<0 && s.Depth && s.Interior,
                "Camera inspection changed the trial");
            Debug.Log($"Optics verified, both lobes, aperture, exterior, {expected.Count} recent SWC arbors, {head.RecentSomas} glints, time 0 / {first} / {tick}, four orbits and hidden map.");
        }
        // Exercise both skins and the clean presentation without advancing
        // the model while testing the visual changes.
        static IEnumerator Art(Lab lab)
        {
            var u=lab.ui;
            Click(lab,"explore");yield return null;
            Check(u.IsEditorial&&lab.Walking&&!lab.Running,"Margen launch");
            yield return Grab(lab,"art-ready");
            Click(lab,"presentation");yield return Grab(lab,"art-figure");
            Check(u.Presenting,"Presentation button");
            u.Back();yield return null;
            Click(lab,"edition");yield return Grab(lab,"art-original");
            Check(!u.Presenting&&!u.IsEditorial&&lab.brain.Tick==0,"Laboratory switch");
            Click(lab,"edition");yield return Grab(lab,"art-back");
            u.FilmTime=0;yield return Grab(lab,"art-sky");
            Click(lab,"presentation");u.FilmTime=.5f;
            yield return Grab(lab,"art-enter");u.Back();
            u.FilmTime=-1;yield return Grab(lab,"art-interrupt");
            Check(!u.Presenting&&lab.brain.Tick==0,"Interrupted entrance");
            // A resolved clip rectangle during the real entrance can differ
            // from a snapshot at the final time, especially at fractional DPI.
            u.FilmTime=0;Click(lab,"presentation");
            for(int i=0;i<=38;i++){u.FilmTime=i/30f;yield return null;}
            yield return Grab(lab,"art-after-enter");
            u.Back();u.FilmTime=-1;
            Click(lab,"protocol");yield return Grab(lab,"art-controls");u.CloseModal();
            Click(lab,"help");yield return Grab(lab,"art-guide");u.CloseModal();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-artQuick")>=0)yield break;
            lab.Advance(66*Embodiment.Tick);lab.animal.Scene.Present(1,true);
            yield return Grab(lab,"art-motion");
            Click(lab,"overview");yield return null;u.Refresh();yield return null;
            Click(lab,"odorField");Click(lab,"eyes");
            yield return Grab(lab,"art-odor");
            Check(lab.animal.Scene.ShowOdor&&lab.stage.IsArena,"Plate and odor contours");
            Click(lab,"presentation");yield return Grab(lab,"art-plate");
            int end=lab.animal.TrackEnd;
            u.InspectInterval(32*Embodiment.Tick);
            int timeAtCursor=lab.view.Cursor;
            yield return Grab(lab,"art-rewind");
            Check(lab.animal.TrackEnd<end&&lab.animal.DisplayStep==33,"Future positions in review");
            u.Back();yield return null;
            Check(lab.view.Cursor==timeAtCursor,"Closing the presentation dropped the review");
            Click(lab,"returnLive");yield return null;
            Check(lab.animal.TrackEnd==end&&lab.view.Cursor<0,"Review did not return");
            Click(lab,"follow");Click(lab,"eyes");
            lab.Advance(209*Embodiment.Tick);lab.animal.Scene.Present(1,true);
            yield return Grab(lab,"art-meal");
            lab.stage.FocusHead(true);yield return Grab(lab,"art-head");
            int time=lab.brain.Tick,count=lab.brain.Total;
            var pos=lab.animal.Position;
            Click(lab,"presentation");yield return Grab(lab,"art-feeding");
            u.Back();Click(lab,"edition");Click(lab,"presentation");yield return null;
            Check(u.IsEditorial,"Presentation appearance");
            u.Back();yield return null;
            Check(!u.IsEditorial&&lab.animal.Position==pos&&lab.brain.Tick==time&&count==60452&&
                lab.brain.Total==count&&lab.animal.Mode==5,"Styling changed the animal");
            Click(lab,"edition");Click(lab,"sucrose");yield return Grab(lab,"art-sugar");
            Trial(lab,true,42,16330,60,89);
            lab.stage.Home();yield return Grab(lab,"art-taste");
            Click(lab,"presentation");yield return Grab(lab,"art-assay");
            Click(lab,"strips");yield return Grab(lab,"art-no-strips");
            Check(lab.brain.Total==16330,"Hiding the measurement changed the trial");
            Click(lab,"strips");
            u.Back();u.Select(lab.brain.Left,2);
            yield return Grab(lab,"art-cell");
            lab.view.Orbit(new Vector2(70,18));lab.view.Zoom(.81f,new Vector2(.52f,.4f));
            float angle=lab.view.Angle,tilt=lab.view.Tilt,size=lab.view.Size;
            Click(lab,"presentation");yield return Grab(lab,"art-single");
            u.Back();yield return null;yield return null;
            Check(lab.view.Mode==2&&lab.view.Neuron==lab.brain.Left&&lab.brain.Total==16330&&
                lab.view.Angle==angle&&lab.view.Tilt==tilt&&Mathf.Abs(lab.view.Size-size)<.01f,
                "Presentation changed the selected neuron or trial");
            Debug.Log("Art check passed. Both experiments, both skins and the presentation matched.");
        }
        public static IEnumerator Verify(Lab lab)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            Check(lab.ui.Ready,"UI not ready");
            Debug.Log("Export directory "+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
            Check(lab.atlas.HasSynapses && lab.atlas.Skeletons==Brain.N,"Incomplete anatomical atlas");
            Check(!lab.stage.Touching && lab.Armed && lab.brain.Tick==0,"Expected resting preparation");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-layersFly")>=0)
            {
                Trial(lab,true,42,16330,60,89);
                lab.stage.Home();lab.stage.Interior=lab.stage.Depth=true;
                lab.ui.Select(lab.brain.Left,0);
                yield return null;yield return new WaitForEndOfFrame();
                PrintLayers.Save(lab);
                Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-artFly")>=0)
            {
                yield return Art(lab);Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-walkFly")>=0)
            {
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-walkClip")>=0)
                    yield return Demo.Foraging(lab);
                else yield return Walking(lab);
                Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-opticFly")>=0)
            {
                yield return Grab(lab,"initial");
                Trial(lab,true,42,16330,60,89);
                yield return Optics(lab);Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-demoOnly")>=0)
            {
                yield return Demo.Render(lab);Application.Quit();yield break;
            }
            yield return Grab(lab,"initial");
            int startBody=lab.ui.BodyFrames,startMap=lab.ui.MapFrames;
            for(int i=0;i<12;i++)yield return null;
            Check(startBody==lab.ui.BodyFrames && startMap==lab.ui.MapFrames,"Redrawing a paused scene");
            lab.stage.Orbit(new Vector2(5,0));
            yield return null;
            Check(lab.ui.BodyFrames>startBody && lab.ui.MapFrames==startMap,"Orbit invalidated the wrong camera");
            lab.stage.Home();
            lab.view.Orbit(new Vector2(5,0));
            yield return null;
            Check(lab.ui.MapFrames>startMap,"Missing map after orbit");
            lab.view.Home();
            Debug.Log("Camera cache verified, no 3D passes while resting and orbit refreshes independently.");
            Click(lab,"drop");
            Check(lab.Protocol && lab.Armed && !lab.stage.Touching && lab.brain.Tick==0,"First contact not armed");
            double until=Time.realtimeSinceStartupAsDouble+12;
            while(!lab.Finished && Time.realtimeSinceStartupAsDouble<until)
            {
                if(lab.Armed)Check(lab.brain.Tick==0,"Ran before contact");
                yield return null;
            }
            Check(!lab.Running && lab.Finished && lab.brain.Tick==10000 && lab.brain.Total==16330,
                "Default click must stop after one second");
            Debug.Log("Single click verified, no pre-contact events, 16,330 spikes in one second.");
            lab.Reset(true,42,true,true);lab.Running=false;
            lab.Advance(10000);
            var model=lab.brain;
            Check(model.Inputs.Length==10 && model.Active==343 && model.Total==9990 &&
                  model.Window[model.Left]==47 && model.Window[model.Right]==72,"Unexpected LB3c result");
            Debug.Log("Validation CSV "+model.Export("/tmp/FlyLab-validation"));
            yield return Grab(lab,"lb3c");
            lab.Reset(false,42,true,false);
            Trial(lab,false,43,0,0,0);
            yield return Grab(lab,"baseline");
            Trial(lab,true,44,16981,63,96);
            Trial(lab,true,45,16626,57,84);
            Trial(lab,true,42,16330,60,89);
            yield return Grab(lab,"lab");
            yield return Optics(lab);
            lab.stage.Arena(true);
            Check(lab.stage.barriers.GetComponentsInChildren<MeshCollider>().Length==8,"Missing glass posts");
            yield return Grab(lab,"plate");
            lab.stage.Home();
            lab.ui.Expand(0);
            yield return Grab(lab,"specimen");
            lab.ui.Expand(0);
            lab.stage.FocusMouth();
            yield return Grab(lab,"tip");
            lab.stage.Home();
            lab.ui.Select(lab.brain.Left,1);
            yield return Grab(lab,"circuit");
            Check(lab.view.ExtraTrees>0,"No recent active arbors");
            int last=lab.brain.Last[lab.brain.Left];
            lab.view.InspectTime(last-1);
            Check(lab.view.LastAt(lab.brain.Left)<last,"Future spike in snapshot");
            lab.view.InspectTime(last);
            Check(lab.view.LastAt(lab.brain.Left)==last,"Spike missing in snapshot");
            lab.view.InspectTime(3333);
            yield return Grab(lab,"history");
            lab.ui.Back();
            Check(lab.view.Cursor<0 && lab.brain.Tick==10000 && lab.brain.Total==16330,"Map altered network");
            Click(lab,"mode3");
            yield return null;
            yield return new WaitForSecondsRealtime(.19f);
            yield return Grab(lab,"population");
            Check(lab.view.ExtraTrees==410 && lab.view.DrawnSegments==3768792,"Incomplete SWC coverage");
            Debug.Log($"Population {lab.view.ExtraTrees} active neurons, {lab.view.DrawnSegments} SWC segments");
            lab.ui.Expand(1);
            yield return Grab(lab,"all-arbors");
            lab.ui.Expand(1);
            lab.ui.Select(lab.brain.Left,2);
            yield return Grab(lab,"cell");
            var partner=lab.brain.Connections(lab.brain.Left,true)[0];
            lab.ui.Connect(partner);
            if(lab.atlas.HasSynapses)Check(lab.view.Sites==Math.Abs(partner.signedWeight),"Wrong contact count");
            yield return Grab(lab,"pair");
            Check(lab.ui.cellSpikes.Count==60 && lab.ui.peerSpikes.Count==1,"Single-cell raster mismatch");
            Click(lab,"first-peer");
            Check(lab.view.Cursor==7335 && lab.view.LastAt(partner.cell)==7335,"Wrong partner onset");
            yield return Grab(lab,"peer-spike");
            Click(lab,"first-selected");
            Check(lab.view.Cursor==276 && lab.view.LastAt(partner.cell)<0,"Partner spike visible before onset");
            lab.view.InspectTime(-1);
            Debug.Log("Single-cell raster verified, MN9 left 27.6 ms and DNge062 733.5 ms.");
            if(lab.view.Sites>0)
            {
                string dir=lab.Export("/tmp/FlyLab-validation");
                Debug.Log("Pair CSV "+dir);
                Check(File.ReadAllLines(Path.Combine(dir,"contacts.csv")).Length==632,"Missing contacts in export");
                Check(File.ReadAllLines(Path.Combine(dir,"active.csv")).Length==411,"Missing active cells in export");
                lab.view.FocusContacts();
                yield return Grab(lab,"sites");
                Vector3 p=lab.view.Lens.WorldToViewportPoint(lab.view.Contact(0));
                Check(lab.view.PickSite(new Vector2(p.x,1-p.y),400) && lab.view.Site==0,"Synapse picking");
                Debug.Log("Sample synapse "+lab.view.SiteInfo);
                yield return Grab(lab,"coordinate");
                lab.view.FocusContacts();
                yield return Grab(lab,"closeup");
                var other=lab.brain.Connections(lab.brain.Left,true)[1];
                lab.ui.Connect(other);
                lab.ui.Refresh();
                Check(lab.ui.peerSpikes.Count==67,"Wrong CB0553 spike count");
                Check(other.signedWeight==472,"Unexpected second connection");
                Click(lab,"experiment");
                for(int i=0;i<80 && lab.ui.Comparing;i++)yield return null;
                var counts=lab.ui.Outcomes;
                Check(!lab.ui.Comparing && counts[0,0]==60 && counts[0,1]==89 && counts[0,2]==16330 &&
                    counts[1,0]==15 && counts[1,1]==93 && counts[1,2]==16423,"Edge perturbation mismatch");
                Check(model.Total==16330 && model.Tick==10000 && model.Window[model.Left]==60,"Live assay changed during comparison");
                Debug.Log("Comparison verified, CB0553 to MN9 left, 60 vs 15 spikes.");
                yield return Grab(lab,"compare");
                lab.ui.CloseModal();
                Debug.Log("Comparison CSV "+lab.Export("/tmp/FlyLab-validation"));
            }
            lab.ui.Back();Click(lab,"protocol");
            yield return Grab(lab,"protocol");
            Check(lab.ui.ModalOpen,"Cannot open protocol using UI");
            Click(lab,"restricted");Click(lab,"standard");
            Check(lab.brain.Restricted && !lab.ui.ModalOpen && lab.Protocol,"Protocol button binding");
            lab.Reset(true,42,true,false);lab.Running=false;lab.Advance(10000);
            Click(lab,"search");
            yield return Grab(lab,"search");
            var root=lab.screen.rootVisualElement;
            var results=root.Q<ListView>("matches");
            Check(results.itemsSource.Count==Brain.N,"Search missed cells");
            Click(lab,"filter1");
            Check(results.itemsSource.Count==410,"Active set truncated");
            results.ScrollToItem(409);
            yield return Grab(lab,"active");
            Click(lab,"filter0");
            root.Q<TextField>("searchText").value="720575940618238523";
            Check(results.itemsSource.Count==1 && (int)results.itemsSource[0]==lab.brain.Left,"Lookup by root ID failed");
            yield return Grab(lab,"found");
            lab.ui.CloseModal();lab.ui.Guide();
            yield return Grab(lab,"guide");
            lab.ui.CloseModal();
            Click(lab,"present");
            Check(lab.view.Cursor==lab.brain.Event(lab.brain.FirstMotor).Time,"Onset control");
            yield return Grab(lab,"onset");
            Click(lab,"present");
            Check(lab.view.Cursor<0,"Return to present");
            lab.ui.Select(lab.brain.Left,0);
            lab.ui.Expand(1);
            yield return Grab(lab,"overview");
            lab.ui.Expand(1);
            lab.Reset(true,27591);lab.Running=false;
            Check(lab.stage.Touching,"Missing labellar contact");
            lab.Advance(6000);int driven=lab.brain.Total;
            lab.SetDrop(0,true);
            Check(!lab.stage.Touching,"Spurious contact");
            lab.Advance(4000);
            Check(lab.brain.Total==10279 && lab.brain.Total-driven==292,"Pulse and withdrawal");
            Debug.Log("Pulse 600 ms, withdrawal 400 ms. Exact 10279 / 292 residual.");
            yield return Grab(lab,"pulse");
            lab.Reset(false,637);lab.Running=false;
            lab.Advance(1200);
            lab.SetDrop(1,true);lab.Advance(2300);
            lab.SetDrop(0,true);lab.Advance(1400);
            lab.SetDrop(1,true);lab.Advance(3100);
            lab.SetDrop(0,true);lab.Advance(2000);
            Check(model.Total==9591 && model.Window[model.Left]==35 && model.Window[model.Right]==54,"Two contacts");
            Debug.Log("Validation CSV "+model.Export("/tmp/FlyLab-validation"));
            yield return Grab(lab,"recontact");
            lab.Reset(true,42);lab.Running=false;lab.SetRate(0);lab.Advance(10000);
            Check(lab.brain.Total==0,"Zero input");
            lab.Step();Check(lab.brain.Tick==10010,"Single step");
            lab.SetRate(200);lab.Reset(true,42);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-benchmarkFly")>=0)
            {
                lab.Speed=3;var t=Time.realtimeSinceStartupAsDouble;
                int frames=0;float worst=0;
                while(Time.realtimeSinceStartupAsDouble-t<10)
                {
                    frames++;worst=Mathf.Max(worst,Time.unscaledDeltaTime);
                    yield return null;
                }
                double duration=Time.realtimeSinceStartupAsDouble-t;
                Debug.Log($"Measured {lab.FrameWidth}x{lab.FrameHeight}: {frames/duration:F2} fps, {lab.brain.Tick*.0001/duration:F3} biological s/s, max frame {worst:F4} s, {lab.brain.Total} spikes");
                yield return Grab(lab,"live");
                lab.ui.Select(lab.brain.Left,1);
                yield return new WaitForSecondsRealtime(2);
                frames=0;worst=0;t=Time.realtimeSinceStartupAsDouble;
                int startTick=lab.brain.Tick;
                while(Time.realtimeSinceStartupAsDouble-t<8)
                {
                    frames++;worst=Mathf.Max(worst,Time.unscaledDeltaTime);
                    yield return null;
                }
                duration=Time.realtimeSinceStartupAsDouble-t;
                Debug.Log($"Circuit {lab.FrameWidth}x{lab.FrameHeight}: {frames/duration:F2} fps, {(lab.brain.Tick-startTick)*.0001/duration:F3} biological s/s, max frame {worst:F4} s, {lab.view.ExtraTrees} extra arbors");
                yield return Grab(lab,"live-circuit");
                lab.ui.Select(lab.brain.Left,3);
                yield return new WaitForSecondsRealtime(2);
                frames=0;worst=0;t=Time.realtimeSinceStartupAsDouble;
                startTick=lab.brain.Tick;
                while(Time.realtimeSinceStartupAsDouble-t<6)
                {
                    frames++;worst=Mathf.Max(worst,Time.unscaledDeltaTime);
                    yield return null;
                }
                duration=Time.realtimeSinceStartupAsDouble-t;
                Debug.Log($"Population live {lab.FrameWidth}x{lab.FrameHeight}: {frames/duration:F2} fps, {(lab.brain.Tick-startTick)*.0001/duration:F3} biological s/s, max frame {worst:F4} s, {lab.view.ExtraTrees} trees");
                yield return Grab(lab,"live-population");
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-demoFly")>=0)yield return Demo.Render(lab);
            Debug.Log("FlyLab verification complete");
            Application.Quit();
        }
        static IEnumerator Walking(Lab lab)
        {
            Click(lab,"explore");yield return null;
            Check(lab.Walking&&!lab.Running&&lab.brain.Inputs.Length==32,"Missing walking preparation");
            var fly=lab.animal;
            var s=lab.stage;
            var plot=lab.screen.rootVisualElement.Q("motorPlot");
            var axis=lab.screen.rootVisualElement.Q("walkAxis");
            Check(plot!=null && plot.resolvedStyle.width>120 && plot.resolvedStyle.height>=139 &&
                axis!=null && axis.worldBound.yMin>=plot.worldBound.yMax-1 &&
                lab.screen.rootVisualElement.Q("walkToggle").resolvedStyle.height>=40,
                "Exploration styles or plot dimensions");
            void Move(int n)
            {
                lab.Advance(n*Embodiment.Tick);
                fly.Scene.Present(1,true);
                Debug.Log($"WALK step {fly.Steps} brain {lab.brain.Total}, contacts {fly.Contacts}, mode {fly.Mode}, distance {fly.Values[6]:0.000}, position {fly.Position}, extension {fly.Values[11]}");
            }
            yield return Grab(lab,"walk-ready");
            Click(lab,"next");yield return null;
            Check(lab.brain.Tick==150&&!lab.Running,"Single coupled step");
            Move(65);yield return Grab(lab,"walk");
            Check(fly.Values[6]>2,"No travel");
            Click(lab,"overview");yield return Grab(lab,"walk-plate");
            Check(s.IsArena,"Overview switch");
            var oldPosition=fly.Position;
            Click(lab,"odorField");yield return Grab(lab,"walk-odor");
            Check(fly.Scene.ShowOdor && fly.Position==oldPosition && fly.Steps==66,"Odor visualization altered the simulation");
            Click(lab,"eyes");yield return Grab(lab,"walk-eyes");
            Check(Array.IndexOf(fly.Shades,(byte)2)>=0,"No visible barriers");
            Click(lab,"eyes");
            Click(lab,"odorField");
            Click(lab,"overview");
            Move(103);yield return Grab(lab,"walk-near");
            var near=fly.Position;var nearHead=fly.Scene.Head;
            byte[] shades=(byte[])fly.Shades.Clone();
            Move(36);
            var current=fly.Position;var head=fly.Scene.Head;int spikes=lab.brain.Total;
            lab.ui.InspectInterval(169*150-1);
            yield return Grab(lab,"walk-review");
            Check(fly.Reviewing && fly.Position==current && fly.DisplayPosition==near &&
                (fly.Scene.Head-nearHead).magnitude<.0001f && fly.Display[11]<.001f &&
                fly.Values[11]>.95f && lab.brain.Total==spikes,"Historical head pose or readout");
            for(int j=0;j<shades.Length;j++)Check(shades[j]==fly.DisplayEyes[j],"Retinal history");
            lab.Step();Check(fly.DisplayStep==170 && fly.Steps==205,"Stepping in a recording");
            Click(lab,"returnLive");yield return null;
            Check(!fly.Reviewing && lab.view.Cursor<0 && fly.Position==current &&
                (fly.Scene.Head-head).magnitude<.0001f && lab.brain.Total==spikes && !lab.Running,"Returning to live posture");
            Move(70);yield return Grab(lab,"walk-feed");
            Check(fly.Mode==5&&fly.Values[10]>0&&lab.brain.FirstMotor>=0,"No feeding at food contact");
            s.FocusMouth();yield return Grab(lab,"walk-mouth");
            s.FocusHead(true);yield return Grab(lab,"walk-head");
            Click(lab,"protocol");yield return Grab(lab,"walk-protocol");lab.ui.CloseModal();
            Click(lab,"channel4");yield return Grab(lab,"walk-circuit");
            Check(lab.view.Mode==1,"Motor graph click");
            Debug.Log("Walking export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"food");yield return null;
            Check(!fly.Food,"Food removal");
            Move(32);Check(fly.Values[28]==0&&fly.Mode!=5,"Feeding without food");
            Check(fly.SetFood(new Vector2(8.4f,2.5f),true),"Restore target");
            lab.Explore(true);Move(32);
            Click(lab,"dust");yield return null;
            Move(21);yield return Grab(lab,"walk-brush");
            Check(fly.Mode==6&&fly.Dust,"No antennal response");
            Move(77);Check(!fly.Dust&&fly.Mode!=6,"Grooming did not resolve");
            Move(190);yield return Grab(lab,"walk-recovery");
            Check(lab.brain.Tick==fly.Steps*150&&fly.Values[6]>10&&fly.Mode==5,"Desync or no feeding after grooming");
            Debug.Log("Recovery export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"flag16");Click(lab,"startWalk");
            Check(fly.Flags==16 && lab.Running && fly.Steps==0,"MN9 intervention via the actual protocol dialog");
            lab.Running=false;
            Move(232);
            Check(lab.brain.FirstMotor>=0 && fly.Values[11]==0 && fly.Values[29]==0,"Blocking the motor readout failed");
            yield return Grab(lab,"walk-block");
            Check(!fly.SetFood(fly.Posts[0],true) && fly.SetFood(new Vector2(10,0),true),"Food placement validation");
            Click(lab,"protocol");Click(lab,"resetProtocol");Click(lab,"flag512");Click(lab,"startWalk");
            Check(fly.Flags==Embodiment.AirDust && lab.Running && fly.Goal==Embodiment.DefaultFood && fly.Food,"Environmental dust configuration");
            lab.Running=false;
            bool grooming=false;
            for(int i=0;i<320;i++)
            {
                lab.Advance(150);
                grooming|=fly.Mode==6;
            }
            Check(grooming && !fly.Dust && fly.Exposures.Count>0 && fly.Mode==5,"Automatic exposure, grooming and food contact");
            Debug.Log($"Automatic dust verified at {fly.Exposures[0]} ticks, distance {fly.Values[6]} mm");
            Debug.Log("Dust export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"resetProtocol");
            var direction=lab.screen.rootVisualElement.Q<IntegerField>("initialHeading");
            Check(direction!=null&&direction.value==Embodiment.DefaultHeading,"Initial heading field");
            direction.value=-180;
            Click(lab,"startWalk");lab.Running=false;
            Check(fly.InitialHeading==-180&&fly.Flags==0&&Mathf.Cos(fly.Values[4])<-.99f,"Reversed start");
            Move(309);
            Check(fly.Mode==5&&fly.Values[6]>24,"Reorientation and feeding");
            Debug.Log("Reverse export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"flag1");Click(lab,"startWalk");lab.Running=false;
            lab.Reset(false,42);lab.Running=false;
            Check(fly.InitialHeading==-180&&fly.Flags==1,"Reset lost the initial orientation");
            Move(533);
            Check(fly.Values[29]==0&&fly.Values[6]>40&&fly.Values[24]==0,"Reversed olfactory control");
            Debug.Log("Reverse control export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"resetProtocol");
            lab.screen.rootVisualElement.Q<IntegerField>("initialHeading").value=-135;
            Click(lab,"startWalk");lab.Running=false;
            Move(51);
            Check(fly.Mode==8&&fly.Values[46]<0,"MDN response to the front leg touching the post");
            Click(lab,"channel6");yield return Grab(lab,"walk-retreat");
            Check(fly.Group[lab.view.Neuron]>=25,"MDN trace selection");
            Move(300);
            Check(fly.Values[46]>=0&&fly.Mode==5,"No recovery after backing away from the post");
            Debug.Log("Retreat export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"flag1024");Click(lab,"startWalk");lab.Running=false;
            bool backed=false,discharge=false;
            for(int i=0;i<351;i++)
            {
                lab.Advance(150);
                backed|=fly.Values[46]<0;
                discharge|=fly.Values[73]+fly.Values[74]>0;
            }
            Check(fly.InitialHeading==-135&&fly.Flags==1024&&!backed&&discharge,"MDN readout intervention");
            Debug.Log("Retreat control export "+lab.Export("/tmp/FlyLab-validation"));
            Click(lab,"protocol");Click(lab,"resetProtocol");Click(lab,"startWalk");lab.Running=false;
            Check(fly.InitialHeading==Embodiment.DefaultHeading&&fly.Flags==0,"Restore start orientation");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-benchmarkFly")>=0)
            {
                // The dust test advances 320 intervals inside a single frame.
                // Let the paused scene settle before timing live playback.
                lab.Speed=1;lab.Explore(true,false,42);
                yield return null;yield return null;
                lab.Running=true;
                double start=Time.realtimeSinceStartupAsDouble;
                int frames=0;float worst=0;
                while(fly.Steps<275 && Time.realtimeSinceStartupAsDouble-start<50)
                {
                    yield return null;
                    frames++;worst=Mathf.Max(worst,Time.unscaledDeltaTime);
                }
                lab.Running=false;
                double elapsed=Time.realtimeSinceStartupAsDouble-start;
                Debug.Log($"Exploration measured {lab.FrameWidth}x{lab.FrameHeight}: {frames/elapsed:F2} fps, {lab.brain.Tick*.0001/elapsed:F3} biological s/s, max frame {worst:F4} s, {lab.brain.Total} spikes");
                Check(fly.Mode==5 && fly.Steps==275 && lab.brain.Tick==150*fly.Steps,"Timed playback failed");
                Debug.Log("Timed export "+lab.Export("/tmp/FlyLab-validation"));
            }
            Click(lab,"sucrose");yield return Grab(lab,"walk-return");
            Check(!lab.Walking&&lab.Armed&&lab.brain.Inputs.Length==21,"Return to the assay");
            Trial(lab,true,42,16330,60,89);
            Debug.Log("Walking and recovery verified.");
        }
    }
}
