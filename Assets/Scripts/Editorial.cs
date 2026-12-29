using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using FontAsset=UnityEngine.TextCore.Text.FontAsset;
using UnityEngine.UIElements;
using static FlyLab.Controls;
using Object=UnityEngine.Object;

namespace FlyLab
{
    // The fonts are read from the user's Mac. No OS font files are packaged.
    internal sealed class EditorialType : IDisposable
    {
        readonly FontAsset roman,italic,sans,mono;
        internal readonly CaptionLine.Ink captions;
        internal EditorialType()
        {
            roman=Face("Baskerville","Regular");
            italic=Face("Baskerville","Italic");
            sans=Face("Futura","Medium");
            mono=Face("Menlo","Regular");
            captions=CaptionLine.LoadFace();
        }
        static FontAsset Face(string family,string style)
        {
            try {
                // The family/style overload resolves the TTC face through
                // TextCore's DynamicOS path, including subsequent glyphs.
                var a=FontAsset.CreateFontAsset(family,style,84,8,GlyphRenderMode.SDFAA);
                if(a)
                {
                    a.name=family+" "+style;
                    Debug.Log("Tipografía editorial · "+a.faceInfo.familyName+" "+a.faceInfo.styleName);
                }
                else Debug.LogWarning("Fuente alternativa para "+family+" "+style);
                return a;
            }catch(Exception e){Debug.LogWarning("Fuente alternativa para "+family+". "+e.Message);return null;}
        }
        internal void Apply(TextElement t)
        {
            bool Has(string c)=>t.ClassListContains(c);
            var face=Has("emphasis")?italic:Has("roman")||Has("modal-title")?roman:
                Has("mono")||Has("axis")||Has("kicker")||Has("trace-start")?mono:sans;
            t.style.unityFontDefinition=Editorial && face?new StyleFontDefinition(face):new StyleFontDefinition(StyleKeyword.Null);
        }
        public void Dispose()
        {
            if(captions!=null && captions.atlas)Object.Destroy(captions.atlas);
            foreach(var f in new[]{roman,italic,sans,mono})if(f)
            {
                if(f.material)Object.Destroy(f.material);
                if(f.atlasTextures!=null)foreach(var t in f.atlasTextures)if(t)Object.Destroy(t);
                Object.Destroy(f);
            }
        }
    }

    // Margen server/motion/sky.js. One continuous field in screen coordinates,
    // independent of the two camera projections, the stimulus and the solver.
    internal sealed class OrbitSky : VisualElement, IDisposable
    {
        const int Count=480;
        readonly Vector3[] stars=new Vector3[Count];
        readonly Texture2D disc;
        float seconds=-1;
        internal OrbitSky()
        {
            name="orbita";pickingMode=PickingMode.Ignore;
            this.Full();
            var seq=Regex.Matches(Resources.Load<TextAsset>("Orbita").text,@"-?\d+(?:\.\d+)?");
            if(seq.Count!=Count*3)throw new InvalidDataException("Mapa de Órbita incompleto.");
            float At(int i)=>float.Parse(seq[i].Value,CultureInfo.InvariantCulture);
            for(int i=0;i<Count;i++)stars[i]=new Vector3(At(i*3)/1000f,At(i*3+1)/750f,At(i*3+2)/1000f);
            const int size=32;
            disc=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Microestrella",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)*2/size-1,v=(y+.5f)*2/size-1;
                disc.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01((1-Mathf.Sqrt(u*u+v*v))*6)));
            }
            disc.Apply(true,true);
            generateVisualContent+=Draw;
        }
        public void AtTime(float t)
        {
            if(Mathf.Abs(t-seconds)<.032f)return;
            seconds=t;MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext ctx)
        {
            float w=contentRect.width,h=contentRect.height;
            if(!(w>0&&h>0))return;
            var mesh=ctx.Allocate(4*Count,6*Count,disc);
            Rect uv=new Rect(0,0,1,1);
            for(int i=0;i<Count;i++)
            {
                Vector3 s=stars[i];
                float x=w*s.x,y=h*s.y,r=s.z*w;
                var tint=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*(.17f+.09f*Mathf.Sin(1.4f*seconds+i))));
                void Point(float px,float py,float u,float v)=>mesh.SetNextVertex(new Vertex{
                    position=new Vector3(px,py,Vertex.nearZ),tint=tint,uv=new Vector2(u,v)});
                Point(x-r,y-r,uv.xMin,uv.yMax);Point(x+r,y-r,uv.xMax,uv.yMax);
                Point(x+r,y+r,uv.xMax,uv.yMin);Point(x-r,y+r,uv.xMin,uv.yMin);
                ushort a=(ushort)(4*i);
                mesh.SetNextIndex(a);mesh.SetNextIndex((ushort)(a+1));mesh.SetNextIndex((ushort)(a+2));
                mesh.SetNextIndex(a);mesh.SetNextIndex((ushort)(a+2));mesh.SetNextIndex((ushort)(a+3));
            }
        }
        public void Dispose()=>Object.Destroy(disc);
    }

    internal sealed partial class Workbench
    {
        const string EditionKey="FlyLab.Margen";
        OrbitSky sky;
        VisualElement header,figureTitle,figureNotes,storyTools,figureLeft,figureRight,headline,route;
        Label styleName,logo,scientific,byline,chapter,emphasis,subline,subjectValue,signalValue;
        CaptionLine subject,signal;
        Glyph mark,storyPlay;
        Button edition;
        readonly bool[] relight=new bool[2];
        float figureStarted,lastMotion;
        bool priorStyle;
        internal bool Presenting {get;private set;}
        internal float FilmTime=-1;
        internal float SpecimenOpacity=1;
        internal bool IsEditorial=>Editorial;
        float ArtClock=>FilmTime>=0?FilmTime:lab.Verifying?2:Time.unscaledTime;
        internal void PrepareArt()
        {
            Typefaces=new EditorialType();
            Editorial=lab.Verifying||PlayerPrefs.GetInt(EditionKey,1)==1;
            sky=new OrbitSky().AddTo(root);
            root.styleSheets.Add(Resources.Load<StyleSheet>("Editorial"));
            root.RegisterCallback<PointerMoveEvent>(e=>{if(Presenting)lastMotion=ArtClock;});
        }
        void Editions(VisualElement parent)
        {
            edition=ActionButton(parent,"",ToggleEdition,"edition");
            edition.name="edition";
            new Glyph("edition",18).AddTo(edition).style.marginRight=7;
            styleName=Text(edition,"Margen","small");
            Hint(edition,"Alternar la estética de Margen y la de laboratorio · E");
            Tool(parent,"presentation","Presentación de Margen · T",ToggleFigure);
        }
        // A screen-space trace of the *recorded* path. Project through the
        // same pinhole camera after Frame so the line follows zoom and orbit.
        void PathOverlay(VisualElement panel)
        {
            route=Box(panel);route.name="recorrido";
            route.Full();route.pickingMode=PickingMode.Ignore;
            route.generateVisualContent+=DrawPath;
            route.Visible(false);
        }
        // The camera may fill either frame with bright hairs or neuropil.
        // Shade only the strip directly underneath the instruments. The
        // presentation and the standalone layers never include this mesh.
        static void ControlShade(VisualElement panel)
        {
            var shade=Box(panel,"instruments contrast");
            shade.Full();shade.pickingMode=PickingMode.Ignore;
            shade.generateVisualContent+=ctx=>
            {
                float w=shade.contentRect.width,h=shade.contentRect.height;
                if(w<1||h<260)return;
                var mesh=ctx.Allocate(16,36);
                void Row(float y,byte alpha)
                {
                    var tint=new Color32(0,0,0,alpha);
                    mesh.SetNextVertex(new Vertex{position=new Vector3(0,y,Vertex.nearZ),tint=tint});
                    mesh.SetNextVertex(new Vertex{position=new Vector3(w,y,Vertex.nearZ),tint=tint});
                }
                void Quad(ushort j)
                {
                    mesh.SetNextIndex(j);mesh.SetNextIndex((ushort)(j+1));mesh.SetNextIndex((ushort)(j+2));
                    mesh.SetNextIndex((ushort)(j+1));mesh.SetNextIndex((ushort)(j+3));mesh.SetNextIndex((ushort)(j+2));
                }
                Row(0,222);Row(49,211);Row(76,90);Row(113,0);
                Row(h-90,0);Row(h-66,60);Row(h-41,164);Row(h,192);
                Quad(0);Quad(2);Quad(4);Quad(8);Quad(10);Quad(12);
            };
        }
        void UpdatePath()
        {
            bool show=Editorial && lab.Walking && body.IsArena && body.Elevation>45;
            route.Visible(show);
            if(show)route.MarkDirtyRepaint();
        }
        void DrawPath(MeshGenerationContext ctx)
        {
            if(!Editorial||!lab.Walking||!body.IsArena)return;
            var fly=lab.animal;
            int end=fly.TrackEnd,start=Math.Max(0,end-700);
            if(end-start<2)return;
            float w=route.contentRect.width,h=route.contentRect.height;
            var p=ctx.painter2D;
            p.lineJoin=LineJoin.Round;p.lineCap=LineCap.Round;p.lineWidth=1.3f;
            p.strokeColor=new Color(1,1,1,.76f);
            bool drawing=false;
            p.BeginPath();
            Vector2 origin=default;
            for(int j=start;j<end;j++)
            {
                var q=fly.Track[j];
                var uv=body.lens.WorldToViewportPoint(new Vector3(q.x,.01f,q.y));
                // Keep a clearance around the body, including at crossings.
                if(uv.z<=0 || (q-fly.DisplayPosition).sqrMagnitude<2.25f){drawing=false;continue;}
                var v=new Vector2(uv.x*w,(1-uv.y)*h);
                if(drawing)p.LineTo(v);else p.MoveTo(v);
                if(j==0)origin=v;
                drawing=true;
            }
            p.Stroke();
            if(origin!=default)
            {
                p.BeginPath();p.Arc(origin,3.35f,Angle.Degrees(0),Angle.Degrees(360));
                p.fillColor=Color.white;p.Fill();
            }
        }
        void Paint(bool useMargen)
        {
            Editorial=useMargen;
            root.EnableInClassList("fer",useMargen);
            sky.Visible(useMargen);
            root.Query<TextElement>().ForEach(t=>Typefaces.Apply(t));
            Shader.SetGlobalFloat("_FerEditorial",useMargen?1:0);
            body.lens.backgroundColor=useMargen?Color.black:new Color(.074f,.123f,.16f);
            brainView.Lens.backgroundColor=useMargen?Color.clear:new Color32(9,16,26,255);
            relight[0]=relight[1]=true;
            edition.EnableInClassList("selected",useMargen);
            styleName.text=useMargen?"Margen":"Laboratorio";
            mark.style.color=ColorOf("a1e7f8");
            byline.style.color=ColorOf("cedde6");
            viewHint.style.color=ColorOf("e2edf5");
            UpdateInks();
            SwitchEyes();
            traces.MarkDirtyRepaint();
            miniature.MarkDirtyRepaint();
            motorPlot.MarkDirtyRepaint();
            eyesPanel.MarkDirtyRepaint();
            Refresh();
        }
        internal void ToggleEdition()
        {
            if(Presenting||ModalOpen)return;
            Paint(!Editorial);
            if(!lab.Verifying)PlayerPrefs.SetInt(EditionKey,Editorial?1:0);
            tip.Visible(false);Blur();
        }
        void FigureTitle()
        {
            figureTitle=Box(root,"figure-heading");
            headline=Box(figureTitle,"row");
            chapter=Text(headline,"","roman headline");
            emphasis=Text(headline,"","emphasis headline");
            subline=Text(figureTitle,"","mono subline");
            storyTools=Box(figureTitle,"row story-tools");
            var b=Tool(storyTools,"play","Reproducir o pausar · Espacio",()=>{lab.Toggle();Refresh();});
            storyPlay=b.Q<Glyph>();
            Tool(storyTools,"activity","Mostrar u ocultar los registros del último segundo · G",ToggleStrips).name="strips";
            Tool(storyTools,"close","Volver a los controles · Esc",ToggleFigure).name="closeFigure";
            figureTitle.Visible(false);
        }
        void FigureNotes()
        {
            figureNotes=Box(root,"figure-notes row");
            VisualElement Note(out CaptionLine title,out Label value)
            {
                var box=Box(figureNotes,"figure-note");
                title=new CaptionLine(Typefaces.captions).AddTo(box,"figure-text");
                value=Text(box,"","mono figure-value");
                return box;
            }
            figureLeft=Note(out subject,out subjectValue);
            figureLeft.AddToClassList("figure-left");
            figureRight=Note(out signal,out signalValue);
            AddStrips();
            figureNotes.Visible(false);
        }
        internal void ToggleFigure()
        {
            if(ModalOpen)return;
            if(!Presenting)
            {
                priorStyle=Editorial;
                if(!Editorial)Paint(true);
                figureStarted=ArtClock;
                lastMotion=lab.Verifying?-100:figureStarted;
            }
            Presenting=!Presenting;
            brainView.Presenting=Presenting;
            Shader.SetGlobalFloat("_FerFigure",Presenting?1:0);
            relight[0]=relight[1]=true;
            root.EnableInClassList("figure",Presenting);
            header.Visible(!Presenting);
            readout.Visible(inspecting&&!Presenting);
            figureTitle.Visible(Presenting);figureNotes.Visible(Presenting);
            if(!Presenting)foreach(var panel in panels)
            {
                panel.style.opacity=StyleKeyword.Null;
                panel.style.translate=StyleKeyword.Null;
            }
            if(!Presenting&&!priorStyle)Paint(false);
            tip.Visible(false);notice.Visible(false);Blur();Refresh();AnimateArt();
        }
        void Caption()
        {
            if(!Presenting)return;
            bool left=expanded!=1,right=expanded!=0;
            figureLeft.Visible(left);figureRight.Visible(right);
            chapter.text=lab.Walking?"En busca de":"La respuesta al";
            emphasis.text=lab.Walking?"alimento":"azúcar";
            subline.text="Drosophila melanogaster    ·    FlyWire 783    ·    "+clock.text;
            subject.text=lab.Walking?action.text:contact.text;
            subjectValue.text=lab.Walking?pace.text+"    ·    "+pathLength.text:
                (body.Touching?hzText.text+" por GRN":"Al contacto, "+hzText.text+" por GRN");
            signal.text=lab.Walking?"Actividad neuronal":"Disparos de MN9";
            signalValue.text=lab.Walking?neuralCount.text+"    ·    "+totalEvents.text:
                "MN9 izq. "+totals[1].text+"    ·    MN9 der. "+totals[2].text+"    ·    1 s";
            if(brainView.Cursor>=0||inspecting)
            {
                // The aggregate counters refer to the present. While
                // scrubbing show only the selected cell at the cursor.
                signal.text=cellName.text;
                signalValue.text=Probe(brainView.Neuron,"0.0");
                if(brainView.Cursor>=0 && !lab.Walking)
                {
                    subject.text="Ensayo de sacarosa";
                    subjectValue.text="Revisión del registro";
                }
            }
            RefreshStrips();
            storyPlay.Set(lab.Running?"pause":"play");
        }
        internal void AnimateArt()
        {
            if(!Editorial)return;
            float time=ArtClock;
            sky.AtTime(time);
            if(!Presenting)return;
            float elapsed=lab.Verifying&&FilmTime<0?1.5f:time-figureStarted;
            void Enter(VisualElement item,float delay,float opacity=1)
            {
                float u=Mathf.Clamp01((elapsed-delay)/.65f);
                float a=u*u*u*(10+u*(6*u-15));
                if(u==1 && item.style.opacity.value==opacity && item.style.translate.value.y.value==0)return;
                item.style.opacity=a*opacity;
                item.style.translate=new Translate(0,16*(1-a));
            }
            Enter(headline,0);Enter(subline,.1f);
            Enter(panels[0],.18f,SpecimenOpacity);Enter(panels[1],.28f);
            Enter(figureLeft,.36f);Enter(figureRight,.46f);
            storyTools.Visible(!lab.Verifying&&time-lastMotion<2.6f);
        }
        void DisposeArt()
        {
            Shader.SetGlobalFloat("_FerEditorial",0);
            Shader.SetGlobalFloat("_FerFigure",0);
            sky?.Dispose();
            Typefaces?.Dispose();Typefaces=null;
            Editorial=false;
        }
    }
}
