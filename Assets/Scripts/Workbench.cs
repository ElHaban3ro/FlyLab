using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench : IDisposable
    {
        readonly Lab lab;
        readonly Brain brain;
        readonly Atlas atlas;
        readonly Assay body;
        readonly AnatomicalView brainView;
        readonly VisualElement root;
        readonly Image[] images=new Image[2];
        readonly RenderTexture[] textures=new RenderTexture[2];
        (Vector3 center,float yaw,float pitch,float width,float approach,int mouth,bool dish,bool depth) renderedBody;
        internal readonly HeadView cranial;
        internal int BodyFrames{get;private set;}
        internal int MapFrames{get;private set;}
        readonly VisualElement[] panels=new VisualElement[2],scaleLines=new VisualElement[2];
        readonly Label[] scaleText=new Label[2],totals=new Label[3];
        readonly Glyph[] expand=new Glyph[2];
        readonly Button[] modes=new Button[4];
        int expanded=-1;
        bool changingLayout;
        Label status,clock,contact,hzText,activity,record,cellName,cellStats,cellId,tip,notice,atlasSubtitle;
        Label viewHint;
        Button plate,interior,depth,odorField,follow;
        Label plateLabel;
        VisualElement lamp,readout,modeTools,legend;
        Button sample,speed,pause,step,inspect,grnLabel,networkLayer,focusSites,resumeMap;
        Glyph playIcon;
        SliderInt rate;
        Traces traces;
        float zoomFactor=1,noticeUntil;
        bool initialized;
        public bool Ready=>initialized;
        public bool ModalOpen=>modal!=null;
        public Workbench(Lab source)
        {
            lab=source;brain=source.brain;atlas=source.atlas;body=lab.stage;brainView=source.view;
            cranial=new HeadView(lab);
            root=source.screen.rootVisualElement;
            root.Clear();root.AddToClassList("lab");
            root.styleSheets.Add(Resources.Load<StyleSheet>("Lab"));
            PrepareArt();
            tip=Text(null,"","hover-note");tip.Visible(false);
            Header();
            FigureTitle();
            var frame=Box(root,"frame");
            Specimen(frame);
            Anatomy(frame);
            Footer();
            ExploreFooter();
            FigureNotes();
            notice=Text(root,"","notice");notice.Visible(false);root.Add(tip);
            Paint(Editorial);
        }
        public void Blur()=> (root.panel?.focusController?.focusedElement as VisualElement)?.Blur();
        void Hint(VisualElement target,string text)
        {
            target.RegisterCallback<PointerEnterEvent>(_=>{
                if(ModalOpen)return;
                tip.text=text;tip.Visible(true);tip.BringToFront();
                tip.schedule.Execute(()=>{if(tip.text==text)tip.Visible(false);}).StartingIn(3200);
                var b=target.worldBound;
                tip.style.left=Mathf.Clamp(b.x,7,Mathf.Max(7,root.resolvedStyle.width-338));
                tip.style.top=b.y<100?b.yMax+7:b.y-44;
            });
            target.RegisterCallback<PointerLeaveEvent>(_=>tip.Visible(false));
            target.RegisterCallback<PointerDownEvent>(_=>tip.Visible(false));
        }
        Button Tool(VisualElement parent,string icon,string hint,Action action,string cls="")
        {
            var b=ActionButton(parent,"",()=>{action();tip.Visible(false);Blur();},"tool "+cls);
            new Glyph(icon).AddTo(b);Hint(b,hint);b.name=icon;
            return b;
        }
        void Header()
        {
            var bar=header=Box(root,"header row");
            mark=new Glyph("fly",31).AddTo(bar);
            logo=Text(bar,"FlyLab","roman logo");
            Box(bar,"sep");
            var tabs=Box(bar,"tabs");
            exploreTab=ActionButton(tabs,"Exploración",()=>ChangeExperiment(true),"tab");
            exploreTab.name="explore";
            assayTab=ActionButton(tabs,"Sacarosa",()=>ChangeExperiment(false),"tab");
            assayTab.name="sucrose";
            Hint(exploreTab,"Iniciar una sesión con la mosca libre en la placa");
            Hint(assayTab,"Cambiar al ensayo de contacto con microcapilar");
            Space(bar);
            lamp=Box(bar,"pulse");
            status=Text(bar,"En vivo","on medium");status.style.minWidth=62;
            clock=Text(bar,"0,000 s","clock mono");
            speed=ActionButton(bar,"0,25×",()=>{lab.Speed=(lab.Speed+1)%lab.Speeds.Length;Blur();},"time-control");
            Hint(speed,"Cambiar velocidad del tiempo biológico");
            pause=Tool(bar,"pause","Pausar o continuar · Espacio",lab.Toggle);
            playIcon=pause.Q<Glyph>();
            step=Tool(bar,"next","Un paso y pausa · 15 ms en la placa o 1 ms en sacarosa",lab.Step);
            Tool(bar,"restart","Reiniciar con la misma semilla · R",()=>lab.Reset(body.Requested>.5f,brain.Seed,lab.Protocol||lab.Finished));
            Box(bar,"sep");
            Editions(bar);
            Box(bar).Width(10);
            var plan=ActionButton(bar,"",()=>{if(lab.Walking)Conditions();else Protocol();});
            plan.name="protocol";plan.Width(124);
            new Glyph("tune",17).AddTo(plan).style.marginRight=8;
            Text(plan,"Protocolo","medium");
            Tool(bar,"export","Guardar CSV en Descargas. En Neurona incluye la anatomía y las conexiones.",lab.Save).style.marginLeft=7;
            Tool(bar,"help","Guía y procedencia de los datos",()=>{if(lab.Walking)WalkingGuide();else Guide();});
        }
        internal void Head()
        {
            if(inspecting)Select(brainView.Neuron,0);
            if(expanded==1)Expand(1);
            body.FocusHead();Blur();Refresh();
        }
        internal void Interior(){body.Interior=!body.Interior;Blur();Refresh();}
        internal void Depth(){body.Depth=!body.Depth;Blur();Refresh();}
        Button OpticalTool(VisualElement parent,string name,string icon,string label,string hint,Action action)
        {
            var b=ActionButton(parent,"",action,"optical");
            b.name=name;
            new Glyph(icon,18).AddTo(b).style.marginRight=7;
            Text(b,label,"medium small");
            Hint(b,hint);
            return b;
        }
        void Specimen(VisualElement frame)
        {
            var panel=panels[0]=Box(frame,"view stage");
            MakeImage(0);
            PathOverlay(panel);
            ControlShade(panel);
            var top=Box(panel,"view-top row instruments");
            var text=Box(top,"specimen-label");
            scientific=Text(text,"Drosophila melanogaster","title medium emphasis");
            byline=Text(text,"Hembra adulta   /   NeuroMechFly","small mono specimen-meta");
            Space(top);
            OpticalTool(top,"head","search","Cabeza","Acercar y ver el cerebro · H",Head).AddToClassList("chip");
            plate=OpticalTool(top,"dish","dish","Placa","Alternar entre la placa y la mosca · M",()=>{body.Arena(!body.IsArena);Blur();});
            plate.AddToClassList("chip");plateLabel=plate.Q<Label>();
            Tool(top,"focus","Acercar la cámara a la boca",body.FocusMouth,"chip");
            ViewTools(top,0);
            var bottom=Box(panel,"view-bottom row instruments");
            Scale(bottom,0);Space(bottom);
            viewHint=Text(bottom,"","small");
            viewHint.style.color=ColorOf("e2edf5");
            Space(bottom);
            var optical=Box(bottom,"row optics");
            interior=OpticalTool(optical,"interior","eye","Cerebro","Mostrar u ocultar el atlas dentro de la cabeza · B",Interior);
            depth=OpticalTool(optical,"depth","aperture","Desenfoque","Activar o desactivar la profundidad de campo · D",Depth);
            odorField=OpticalTool(optical,"odorField","scent","Campo de olor","Concentración relativa del volátil de fruta. Las curvas indican saltos del 10 %.",()=>{
                if(lab.Walking)lab.animal.Scene.Field(!lab.animal.Scene.ShowOdor);
                Blur();Refresh();
            });
            follow=OpticalTool(optical,"follow","target","Seguir mosca","Volver a la cámara de seguimiento · M",()=>{body.Home();Blur();Refresh();});
            readout=Box(panel,"readout");readout.Visible(false);
        }
        void Anatomy(VisualElement frame)
        {
            var panel=panels[1]=Box(frame,"view");
            MakeImage(1);
            ControlShade(panel);
            var top=Box(panel,"view-top row instruments");
            modeTools=Box(top,"tabs");
            var items=new[]{"Cerebro","Circuito","Neurona","Activas"};
            foreach(int i in new[]{0,1,3,2})
            {
                int mode=i;
                modes[i]=ActionButton(modeTools,items[i],()=>{Select(brainView.Neuron,mode);Blur();},"tab");
                modes[i].name="mode"+i;
            }
            Hint(modes[0],"Mapa de FlyWire con el pulso reciente de cada célula.");
            Hint(modes[1],"Entrada gustativa, motoneuronas y las demás células que acaban de disparar.");
            Hint(modes[3],"Árbol completo de cada célula que disparó durante la ventana visible.");
            Hint(modes[2],"Inspeccionar la célula elegida y sus conexiones.");
            Space(top);
            networkLayer=Tool(top,"activity","Ver ramas de otras células activas en los últimos 2 ms",()=>{
                brainView.ShowActive=!brainView.ShowActive;Refresh();
            });
            focusSites=Tool(top,"focus","Centrar en las sinapsis del par",brainView.FocusContacts);
            Tool(top,"search","Buscar por ID o tipo celular · F",Search);
            ViewTools(top,1);
            var info=Box(panel,"row instruments");
            info.style.position=Position.Absolute;info.style.left=21;info.style.right=18;info.style.bottom=69;
            Scale(info,1);Space(info);
            legend=Box(info,"row");
            atlasSubtitle=Text(legend,"FlyWire  /  FAFB v783","axis map-caption");
            var band=Box(panel,"detail-band row instruments");
            cellName=Text(band,"","medium detail-title");
            cellId=Text(band,"","mono quiet small");cellId.style.marginLeft=12;
            Tool(band,"copy","Copiar ID de FlyWire",CopyId);
            Space(band);
            cellStats=Text(band,"","mono small");
            inspect=ActionButton(band,"Inspeccionar",()=>{if(inspecting)Select(brainView.Neuron,1);else Inspect();},"link short-control");
            inspect.name="inspect";inspect.style.marginLeft=5;
        }
        void ViewTools(VisualElement parent,int index)
        {
            string cls=index==0?"chip":"";
            Tool(parent,"target","Restablecer vista",()=>{if(index==0)body.Home();else brainView.Home();},cls);
            expand[index]=Tool(parent,"expand","Ampliar o dividir la vista",()=>Expand(index),cls).Q<Glyph>();
        }
        void Scale(VisualElement parent,int i)
        {
            var el=Box(parent);
            scaleLines[i]=Box(el,"scale-bar");
            scaleText[i]=Text(el,"","mono small");
        }
        public void Expand(int index)
        {
            expanded=expanded==index?-1:index;
            changingLayout=true;
            for(int i=0;i<2;i++)
            {
                panels[i].Visible(expanded<0||expanded==i);
                expand[i].Set(expanded==i?"shrink":"expand");
            }
        }
        void MakeImage(int i)
        {
            var img=images[i]=new Image{scaleMode=ScaleMode.ScaleAndCrop,name=i==0?"fly":"brain"};
            img.Full();img.pickingMode=PickingMode.Position;panels[i].Add(img);
            Vector2 start=default,prev=default;
            bool drag=false, pipette=false;
            int button=0;
            img.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button>2)return;
                Vector2 p=e.localPosition;
                start=prev=p;drag=true;button=e.button;
                img.CapturePointer(e.pointerId);
                if(i==0 && button==0 && !lab.Walking)
                {
                    var c=body.lens.WorldToViewportPoint(body.drop.position);
                    Vector2 center=new(c.x*img.contentRect.width,(1-c.y)*img.contentRect.height);
                    float radius=Assay.DropRadius*img.contentRect.height/(2*c.z*Mathf.Tan(body.lens.fieldOfView*Mathf.Deg2Rad*.5f));
                    pipette=(p-center).magnitude<Mathf.Max(18,radius*1.2f);
                }
            });
            img.RegisterCallback<PointerMoveEvent>(e=>{
                if(!drag || !img.HasPointerCapture(e.pointerId))return;
                Vector2 p=e.localPosition, delta=p-prev;prev=p;
                bool pan=button!=0||e.shiftKey;
                if(i==0)
                {
                    if(pipette)
                    {
                        Vector2 near=body.lens.WorldToViewportPoint(new Vector3(Assay.NearX,.742f,0));
                        Vector2 far=body.lens.WorldToViewportPoint(new Vector3(Assay.FarX,.742f,0));
                        Vector2 cursor=new(p.x/img.contentRect.width,1-p.y/img.contentRect.height);
                        float fraction=Vector2.Dot(cursor-far,near-far)/Mathf.Max(.00001f,(near-far).sqrMagnitude);
                        lab.SetDrop(fraction>.963f?1:fraction,true);
                    }
                    else if(pan)body.Pan(delta,img.contentRect.height);
                    else body.Orbit(delta);
                }
                else if(pan)brainView.Pan(delta,img.contentRect.height);
                else brainView.Orbit(delta);
            });
            img.RegisterCallback<PointerUpEvent>(e=>{
                if(!drag)return;
                Vector2 p=e.localPosition;drag=false;img.ReleasePointer(e.pointerId);
                if((p-start).sqrMagnitude<10 && button==0)
                {
                    if(i==1)
                    {
                        var uv=new Vector2(p.x/img.contentRect.width,p.y/img.contentRect.height);
                        if(brainView.PickSite(uv,img.contentRect.height)){Refresh();return;}
                        int k=brainView.Pick(uv,img.contentRect.height);
                        if(k>=0)Select(k,brainView.Mode,false);
                    }
                    else if(lab.Walking && body.IsArena)
                    {
                        var ray=body.lens.ViewportPointToRay(new Vector3(p.x/img.contentRect.width,1-p.y/img.contentRect.height,0));
                        if(new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float distance))
                        {
                            var hit=ray.GetPoint(distance);
                            MoveFood(new Vector2(hit.x,hit.z));
                        }
                    }
                    else if(pipette)lab.ToggleDrop();
                    else if(body.HitsHead(new Vector2(p.x/img.contentRect.width,p.y/img.contentRect.height)))Head();
                }
                pipette=false;
            });
            img.RegisterCallback<PointerCaptureOutEvent>(_=>{drag=pipette=false;});
            img.RegisterCallback<WheelEvent>(e=>{
                float f=Mathf.Exp(Mathf.Clamp(e.delta.y*.04f,-.38f,.38f));
                var uv=new Vector2(e.localMousePosition.x/img.contentRect.width,e.localMousePosition.y/img.contentRect.height);
                if(i==0)body.Zoom(f,uv);else brainView.Zoom(f,uv);
                e.StopPropagation();
            });
        }

        public void Resize(PanelSettings settings)
        {
            float s=Mathf.Clamp(Mathf.Min(lab.FrameWidth/1320f,lab.FrameHeight/820f),.57f,2.1f);
            if(Mathf.Abs(settings.scale-s)>.002f)settings.scale=s;
            zoomFactor=s;
        }
        public void Cameras()
        {
            AnimateArt();
            // UI Toolkit applies display changes after Update. On the frame
            // of an expand/collapse, use the available row width immediately
            // so the old full-frame texture never gets squeezed into a pane.
            var frame=panels[0].parent.contentRect;
            float left=panels[0].resolvedStyle.flexGrow,right=panels[1].resolvedStyle.flexGrow;
            float border=panels[0].resolvedStyle.borderRightWidth;
            for(int i=0;i<2;i++)
            {
                var camera=i==0?body.lens:brainView.Lens;
                var box=images[i].contentRect;
                if(changingLayout && frame.width>5 && left>0 && right>0)
                {
                    box.height=frame.height;
                    box.width=expanded<0?(frame.width-border)*(i==0?left:right)/(left+right):
                        frame.width-(i==0?border:0);
                }
                if(expanded>=0 && expanded!=i || i==0 && inspecting && !Presenting || !(box.width>5 && box.height>5)){camera.enabled=false;continue;}
                float supersampling=i==0?1.4f:1.45f;
                float pixels=Mathf.Min(zoomFactor*supersampling,2560/box.width,1840/box.height);
                int w=Mathf.RoundToInt(box.width*pixels),h=Mathf.RoundToInt(box.height*pixels);
                bool resized=!textures[i] || textures[i].width!=w || textures[i].height!=h;
                if(resized)
                {
                    var old=textures[i];
                    var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){name="FlyLab "+i,antiAliasing=i==0?4:1,filterMode=FilterMode.Bilinear};
                    textures[i]=rt;camera.targetTexture=rt;images[i].image=rt;camera.enabled=true;
                    if(old){old.Release();UnityEngine.Object.Destroy(old);}
                    if(i==1)
                    {
                        brainView.PixelScale=pixels;
                        brainView.Resize((float)w/h);
                    }
                }
                // Both panels already own persistent render textures. Avoid
                // resubmitting static geometry when only labels have changed.
                bool redraw=relight[i] || resized || !textures[i].IsCreated();
                relight[i]=false;
                if(i==0)
                {
                    var pose=(body.Center,body.Azimuth,body.Elevation,body.Width,body.Approach,
                        Mathf.RoundToInt(body.Extension*16384),body.IsArena,body.Depth);
                    bool inside=body.Interior&&!(lab.Walking && body.IsArena);
                    int revision=lab.Walking?lab.animal.Revision:-1;
                    redraw|=!pose.Equals(renderedBody) || cranial.NeedsFrame(inside) ||
                        renderedRevision!=revision || (lab.Walking && lab.Running);
                    renderedRevision=revision;
                    if(redraw)
                    {
                        // A subpixel flex adjustment that keeps the same
                        // raster dimensions also keeps the same projection.
                        body.Frame((float)w/h);
                        UpdatePath();
                        cranial.Draw(inside);
                        renderedBody=pose;BodyFrames++;
                    }
                }
                else
                {
                    redraw|=brainView.NeedsFrame;
                    if(redraw)MapFrames++;
                }
                camera.enabled=redraw;
                if(Application.isBatchMode && lab.Verifying && camera.enabled)
                {
                    // The windowless player renders the UI but skips the
                    // automatic camera pass when no display is connected.
                    camera.enabled=false;
                    camera.Render();
                }
                float units=i==0?2*body.FocusDistance*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f):brainView.Size;
                float len=units*80/box.height;
                float decade=Mathf.Pow(10,Mathf.Floor(Mathf.Log10(len)));
                float bar=decade*(len/decade>=5?5:len/decade>=2?2:1);
                scaleLines[i].style.width=box.height*bar/units;
                scaleText[i].text=bar.ToString("0.###").Replace('.',',')+(i==0?" mm":" µm");
            }
            changingLayout=false;
            initialized=textures[0] && textures[1];
        }
        public void Dispose()
        {
            EndComparison();
            DisposeArt();
            cranial.Dispose();
            for(int i=0;i<2;i++)if(textures[i])
            {
                var cam=i==0?body.lens:brainView.Lens;
                if(cam)cam.targetTexture=null;
                textures[i].Release();UnityEngine.Object.Destroy(textures[i]);
            }
        }

        void Footer()
        {
            var bottom=assayFooter=Box(root,"footer");var controls=Box(bottom,"control");
            var r=Box(controls,"row");
            Text(r,"Estímulo","title bold");Space(r);
            contact=Text(r,"","small medium entry");
            Gap(controls,11);
            var line=Box(controls,"row");
            Text(line,"Entrada por neurona gustativa","size");Space(line);
            hzText=Text(line,"200 Hz","mono sample-value");
            rate=new SliderInt(0,300){value=lab.Rate,name="rate"};
            rate.RegisterValueChangedCallback(e=>{lab.SetRate(e.newValue);Refresh();});controls.Add(rate);
            var marks=Box(controls,"row");
            Text(marks,"0","tick");Space(marks);Text(marks,"150","tick");Space(marks);Text(marks,"300 Hz","tick");
            Space(controls);
            sample=ActionButton(controls,"Retirar gota",()=>{lab.ToggleDrop();Blur();},"primary");
            sample.name="drop";Hint(sample,"S aplica o retira la gota. Arrástrala para controlar el contacto libremente.");
            Gap(controls,8);
            var info=Text(controls,"La extensión de la boca es ilustrativa.","size");
            info.style.unityTextAlign=TextAnchor.MiddleCenter;
            var scope=Box(bottom,"trace");
            var top=Box(scope,"row");
            Text(top,"Actividad neuronal","title bold");
            activity=Text(top,"","quiet small");activity.style.marginLeft=16;
            Space(top);record=Text(top,"","small quiet");Gap(scope,12);
            var chart=Box(scope,"row");
            var names=Box(chart);names.Width(136);
            var rows=new[]{"GRN  ·  21 células","MN9 izquierda","MN9 derecha"};
            var style=new[]{"entry","mn-left","mn-right"};
            for(int i=0;i<3;i++)
            {
                int k=i;
                var b=ActionButton(names,rows[i],()=>{
                    Select(k==0?brain.Inputs[0]:k==1?brain.Left:brain.Right,1);Blur();
                },"raster-label "+style[i]);
                if(k==0)grnLabel=b;
                Hint(b,k==0?"Suma de disparos de las GRN estimuladas en intervalos de 10 ms":"Ver esta motoneurona en el circuito");
            }
            traces=new Traces(lab);traces.name="traces";chart.Add(traces);
            var column=Box(chart);column.Width(77);
            for(int i=0;i<3;i++)totals[i]=Text(column,"0","counter mono "+style[i]);
            var axis=Box(scope,"row");axis.style.marginLeft=136;axis.style.marginRight=77;
            foreach(string tick in new[]{"−1 s","−750 ms","−500 ms","−250 ms","Ahora"})
            {
                if(tick!="−1 s")Space(axis);
                Text(axis,tick,"axis");
            }
            Gap(scope,6);
            var legendRow=Box(scope,"row");
            Text(legendRow,"GRN · disparos por 10 ms      /      MN9 · un trazo por disparo","size");
            Space(legendRow);
            resumeMap=ActionButton(legendRow,"",()=>{
                if(brainView.Cursor>=0)brainView.InspectTime(-1);
                else if(brain.FirstMotor>=brain.FirstInWindow)
                {
                    var first=brain.Event(brain.FirstMotor);
                    lab.Running=false;
                    Select(first.Cell,1);brainView.InspectTime(first.Time);
                }
                else if(brain.Tick>0)
                {
                    lab.Running=false;
                    brainView.InspectTime(brain.Tick);
                }
                Blur();Refresh();
            },"map-label");
            resumeMap.name="present";
            Hint(resumeMap,"Selecciona un instante en las trazas para ver qué neuronas dispararon.");
        }
        public void Refresh()
        {
            if(notice!=null && Time.unscaledTime>=noticeUntil)notice.Visible(false);
            bool live=lab.Running&&!ModalOpen;
            status.text=lab.Armed?"Preparado":brainView.Cursor>=0?"Lectura":lab.Finished?"Fin de ensayo":lab.Protocol&&live?"Ensayo":live?"En vivo":"Pausa";
            status.style.color=lamp.style.backgroundColor=ColorOf(lab.Armed?"98d8f4":live?"59e2bd":"ffbf58");
            clock.text=brainView.Cursor>=0?(brainView.Cursor*.1).ToString("0.0").Replace('.',',')+" ms":
                (brain.Tick*.0001).ToString("0.000").Replace('.',',')+" s";
            speed.text=lab.Speeds[lab.Speed].ToString("0.##").Replace('.',',')+"×";
            playIcon.Set(live?"pause":"play");
            exploreTab.EnableInClassList("selected",lab.Walking);
            assayTab.EnableInClassList("selected",!lab.Walking);
            assayFooter.Visible(!Presenting&&!lab.Walking);exploreFooter.Visible(!Presenting&&lab.Walking);
            plate.EnableInClassList("enabled-tool",body.IsArena);
            bool overview=lab.Walking && body.IsArena;
            plateLabel.Visible(lab.Walking && panels[0].resolvedStyle.width>625);
            plateLabel.text=overview?"Mosca":"Placa";
            odorField.Visible(overview);follow.Visible(overview);
            odorField.SetEnabled(overview && lab.animal.DisplayFood);
            odorField.EnableInClassList("selected",overview && lab.animal.Scene.ShowOdor && lab.animal.DisplayFood);
            interior.Visible(!overview);depth.Visible(!overview);
            interior.EnableInClassList("selected",body.Interior);
            depth.EnableInClassList("selected",body.Depth);
            viewHint.Visible(panels[0].resolvedStyle.width>=(overview?714:723) && body.Width>1.9f);
            viewHint.text=body.IsArena?(lab.Walking?"Pulsa para mover el alimento":"8 micropilares de vidrio   ·   Ø 0,64 mm"):"Arrastra para girar   ·   Rueda para acercar";
            networkLayer.Visible(brainView.Mode==1);
            networkLayer.EnableInClassList("enabled-tool",brainView.ShowActive);
            focusSites.Visible(brainView.Sites>0);
            int at=brainView.Cursor;
            bool onset=brain.FirstMotor>=brain.FirstInWindow && brain.FirstMotor>=0;
            resumeMap.text=at>=0?"Mapa a "+(at*.1).ToString("0.0").Replace('.',',')+" ms  ·  Volver al presente":
                onset?"Ver primer disparo MN9  ·  "+(brain.Event(brain.FirstMotor).Time*.1).ToString("0.0").Replace('.',',')+" ms":
                "Pulsa la gráfica para explorar el tiempo";
            resumeMap.EnableInClassList("pinned",at>=0 || onset);
            hzText.text=lab.Rate+" Hz";
            rate.SetValueWithoutNotify(lab.Rate);
            contact.text=body.Touching?"En contacto":Mathf.Abs(body.Approach-body.Requested)>.005f?"En movimiento":"Sin contacto";
            contact.style.color=ColorOf(body.Touching?"ffc05b":"a1b6cb");
            sample.text=body.Requested>.5f?"Retirar gota":lab.Armed?"Aplicar sacarosa  ·  1 s":"Aplicar sacarosa";
            int grn=0;
            grnLabel.text=brain.Restricted?"GRN  ·  10 LB3c":"GRN  ·  21 células";
            foreach(int id in brain.Inputs)grn+=brain.Window[id];
            totals[0].text=grn.ToString("N0").Replace(',','.');totals[1].text=brain.Window[brain.Left].ToString();totals[2].text=brain.Window[brain.Right].ToString();
            activity.text=brain.Active+" activas de 138.639";
            record.text=$"{brain.Total-brain.FirstInWindow:N0} disparos   ·   Último segundo".Replace(',','.');
            if(lab.Walking)RefreshExploration();
            else traces.Refresh();
            int n=brainView.Neuron;
            cellName.text=atlas.Label(n);
            cellName.style.color=ColorOf(brainView.Peer>=0?"52deef":n==brain.Left?"59e2bd":n==brain.Right?"ff8298":brain.Kind[n]==1?"ffc05b":"98d8f4");
            cellId.text=brain.Roots[n].ToString();
            cellId.Visible(panels[1].resolvedStyle.width>517);
            cellStats.text=Probe(n,"0.0");
            for(int j=0;j<modes.Length;j++)modes[j].EnableInClassList("selected",brainView.Mode==j);
            inspect.text=inspecting?"Ver circuito":"Inspeccionar";
            atlasSubtitle.EnableInClassList("coordinates",brainView.Site>=0);
            atlasSubtitle.text=brainView.Site>=0?brainView.SiteInfo:brainView.Peer>=0 ?
                (atlas.HasSynapses?"Cian · selección   /   Rosa · par   /   Amarillo · sinapsis":"Cian · selección   /   Rosa · par") :
                brainView.Mode==2?"Morfología 3D   /   FAFB v783":
                brainView.Mode==3?(brainView.ExtraTrees==0?"Aún no hay disparos":brainView.ExtraTrees+" árboles · "+(at>=0?"hasta el cursor":"último segundo")):
                brainView.Mode==1 && brainView.ShowActive?"Azul · otras activas en 2 ms":
                "Disparos recientes   /   FAFB v783";
            InspectRefresh();Caption();
        }
        string Probe(int n,string format)
        {
            if(brainView.Cursor<0)
            {
                double? voltage=lab.Walking?lab.animal.ProbeVoltage(n):brain.Voltage(n);
                return voltage.HasValue?voltage.Value.ToString(format).Replace('.',',')+" mV":"…";
            }
            int last=brainView.LastAt(n);
            return last<0?"Sin disparo":last==brainView.Cursor?"Disparó":"Hace "+((brainView.Cursor-last)*.1).ToString("0.0").Replace('.',',')+" ms";
        }
        internal void Notice(string message)
        {
            notice.text=message;notice.Visible(true);noticeUntil=Time.unscaledTime+4f;
        }
        void CopyId(){GUIUtility.systemCopyBuffer=brain.Roots[brainView.Neuron].ToString();Notice("Identificador copiado");}
    }
}
