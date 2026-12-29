using System;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench
    {
        int renderedRevision=-1;
        VisualElement assayFooter,exploreFooter,miniature,motorPlot;
        Button exploreTab,assayTab,walkToggle,dustToggle,foodToggle;
        Label action,pace,pathLength,contacts,neuralCount,totalEvents,condition;
        readonly Label[] odors=new Label[2],motorCount=new Label[7];
        readonly VisualElement[] bars=new VisualElement[2];
        readonly int[][] channelRows={new[]{8,9},new[]{10,12},new[]{11,13},new[]{4,5},new[]{21,22},new[]{14,15},new[]{25,26}};
        readonly Color[] rowInk=new Color[7];
        readonly Label[] sides=new Label[2];
        readonly Button[] channelLabels=new Button[7];
        void UpdateInks()
        {
            string[] colors=Editorial?
                new[]{"ffffff","a9ddcf","f1b9c4","efce95","ffe7b3","d1c9ec","ffbb95"}:
                new[]{"8ddafb","59e2bd","ff93ae","ffc05b","ffe4a5","bcadff","ff9e74"};
            for(int i=0;i<colors.Length;i++)
            {
                rowInk[i]=ColorOf(colors[i]);
                channelLabels[i].style.color=Editorial?ColorOf("dddddd"):rowInk[i];
                motorCount[i].style.color=rowInk[i];
            }
            for(int i=0;i<2;i++)
            {
                bars[i].style.backgroundColor=rowInk[i+1];
                sides[i].style.color=Editorial?ColorOf("dddddd"):rowInk[i+1];
            }
        }
        const float LabelWidth=155,NumberWidth=58;
        void ChangeExperiment(bool walking)
        {
            if(lab.Walking==walking)return;
            if(expanded>=0)Expand(expanded);
            CloseModal();Blur();
            lab.Explore(walking);
        }
        void MoveFood(Vector2 point)
        {
            if(!lab.Walking)return;
            if(brainView.Cursor>=0){Notice("Vuelve al presente para mover el alimento.");return;}
            if(!lab.animal.SetFood(point,true))
                Notice("Elige un espacio libre, lejos del borde y los pilares.");
            Refresh();Blur();
        }
        void ExploreFooter()
        {
            var bottom=exploreFooter=Box(root,"footer");
            var controls=Box(bottom,"control");controls.Width(321);
            var state=Box(controls,"row");
            action=Text(state,"En reposo","title bold");
            Space(state);contacts=Text(state,"","quiet small");
            Hint(contacts,"Patas que tocan el suelo en este instante.");
            var reading=Box(controls,"row");
            Gap(reading,36);
            pace=Text(reading,"","mono medium");
            Space(reading);pathLength=Text(reading,"","mono quiet small");
            var antenna=Box(controls,"row");
            Text(antenna,"Olfato","small medium");Space(antenna);
            Text(antenna,"Hz por neurona","size");
            Gap(controls,3);
            for(int side=0;side<2;side++)
            {
                var row=Box(controls,"row");row.style.height=22;
                var name=sides[side]=Text(row,side==0?"Izq.":"Der.","small");name.Width(39);
                var bg=Box(row,"meter grow");bars[side]=Box(bg,"meter-fill");
                odors[side]=Text(row,"0,0","mono small");odors[side].Width(54);
                odors[side].style.unityTextAlign=TextAnchor.MiddleRight;
                int pick=2+side;
                row.RegisterCallback<PointerDownEvent>(_=>PickGroup(new[]{pick}));
                Hint(row,"Disparos de las neuronas DM1 y VA2 de esta antena. Pulsa para inspeccionar una.");
            }
            Space(controls);
            var buttons=Box(controls,"row");
            walkToggle=ActionButton(buttons,"Iniciar",()=>{lab.Toggle();Blur();Refresh();},"primary grow");
            walkToggle.name="walkToggle";
            Hint(walkToggle,"Iniciar o pausar la exploración · Espacio");
            Box(buttons).Width(9);
            dustToggle=ActionButton(buttons,"Polvo",()=>{
                lab.animal.SetDust(!lab.animal.Dust);Blur();Refresh();
            },"button-border");
            dustToggle.style.height=43;dustToggle.name="dust";
            Hint(dustToggle,"Añadir o retirar polvo en las antenas · P");
            Gap(controls,7);
            condition=Text(controls,"","size");
            condition.style.unityTextAlign=TextAnchor.MiddleCenter;

            var arena=Box(bottom,"map-column");
            var legend=Box(arena,"row");
            mapTab=ActionButton(legend,"Mapa",()=>{if(showEyes)ToggleEyes();else {body.Arena(!body.IsArena);Blur();}},"board-title");
            mapTab.name="overview";Hint(mapTab,"Volver al mapa o alternar la vista de la placa · M");
            Box(legend).Width(11);
            eyeTab=ActionButton(legend,"Ojos",ToggleEyes,"board-title");eyeTab.name="eyes";
            Hint(eyeTab,"Ver las muestras de los dos ojos compuestos · V");
            Space(legend);
            foodToggle=ActionButton(legend,"Retirar alimento",()=>{lab.ToggleDrop();Blur();},"map-label entry");
            foodToggle.name="food";Hint(foodToggle,"Quitar o reponer el alimento · S");
            miniature=Box(arena,"mini-map");miniature.name="map";
            miniature.generateVisualContent+=DrawMap;
            miniature.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||!lab.Walking)return;
                var point=(Vector2)e.localPosition-miniature.contentRect.size*.5f;
                point.y*=-1;
                MoveFood(point/MapScale());
            });
            EyesPanel(arena);
            var scope=Box(bottom,"trace");
            scope.style.paddingTop=13;scope.style.paddingBottom=9;
            var header=Box(scope,"row");header.style.height=24;header.style.flexShrink=0;
            Text(header,"Actividad neuronal","title bold");
            neuralCount=Text(header,"","quiet small");neuralCount.style.marginLeft=13;
            Space(header);totalEvents=Text(header,"","small quiet");
            Gap(scope,5);
            var chart=Box(scope,"row");chart.style.height=140;chart.style.flexShrink=0;
            var names=Box(chart);names.Width(LabelWidth);
            string[] labels={"Marcha · oDN1","Giro izq. · DNa","Giro der. · DNa","Patas · LgAG2","Boca · MN9","Aseo · aDN1","Retroceso · MDN"};
            for(int j=0;j<channelRows.Length;j++)
            {
                int index=j;
                var b=channelLabels[j]=ActionButton(names,labels[j],()=>PickGroup(channelRows[index]),"channel");
                b.name="channel"+j;
                Hint(b,j==6?"El contacto con una barrera estimula las TLA. Pulsa para ver la MDN más activa.":
                    j==1||j==2?"DNa01 y DNa02 de este lado. Pulsa para ver la célula más activa.":
                    "Pulsa para localizar en el cerebro la célula más activa del grupo.");
            }
            motorPlot=Box(chart,"motor-plot grow");motorPlot.name="motorPlot";
            motorPlot.generateVisualContent+=DrawMotors;
            var counts=Box(chart);counts.Width(NumberWidth);
            for(int j=0;j<channelRows.Length;j++)
            {
                var row=motorCount[j]=Text(counts,"0","mono small");
                row.style.unityTextAlign=TextAnchor.MiddleRight;row.style.height=20;
            }
            var axis=Box(scope,"row");axis.name="walkAxis";axis.style.height=16;axis.style.flexShrink=0;
            axis.style.marginLeft=LabelWidth;axis.style.marginRight=NumberWidth;
            foreach(string tick in new[]{"−1 s","−750 ms","−500 ms","−250 ms","Ahora"})
            {
                if(tick!="−1 s")Space(axis);
                Text(axis,tick,"axis");
            }
            Gap(scope,6);
            EnableReview(scope);
            bottom.Visible(false);
        }
        void PickGroup(int[] channels)
        {
            if(!lab.Walking)return;
            int chosen=-1;
            foreach(int i in channels)foreach(int k in lab.animal.Channels[i])
                if(chosen<0 || brain.Window[k]>brain.Window[chosen])chosen=k;
            if(chosen>=0)Select(chosen,1);
            Blur();
        }
        void RefreshExploration()
        {
            var a=lab.animal;var v=a.Display;int mode=(int)v[13];
            ReviewStatus();
            bool empty=a.Steps==0;
            action.text=empty?"Lista para salir":Embodiment.Modes[mode];
            action.style.color=ColorOf(mode switch {4 or 5=>"ffc05b",6=>"bcadff",8=>"ff9e74",_=>"eff5fc"});
            contacts.text="Apoyo "+a.Contacts+"/6";
            pace.text=Dec(v[5])+" mm/s";
            pathLength.text=Dec(v[6])+" mm recorridos";
            for(int i=0;i<2;i++)
            {
                odors[i].text=Dec(v[19+i]);
                bars[i].style.width=Length.Percent(Mathf.Clamp(v[19+i]*100/75,0,100));
            }
            if(empty && !lab.Running){status.text="Preparada";status.style.color=lamp.style.backgroundColor=ColorOf("98d8f4");}
            walkToggle.text=lab.Running?"Pausar":empty?"Iniciar exploración":"Continuar";
            dustToggle.text=v[12]>.001f?"Quitar polvo":"Polvo";
            foodToggle.text=a.DisplayFood?"Retirar alimento":"Poner alimento";
            string experiment=a.Flags switch {
                0=>"MuJoCo + FlyWire",1=>"Sin olfato",2=>"Sin gusto",4=>"Sin impulso P9",
                8=>"Sin ajuste olfativo",16=>"Sin salida MN9",32=>"Sin salida aDN1",
                64=>"Sin giro DNa",128=>"Sin salida oDN1",256=>"Sin visión",512=>"Polvo ambiental",1024=>"Sin salida MDN",_=>"Varios controles"
            };
            condition.text=experiment+"   ·   Semilla "+brain.Seed;
            condition.style.color=ColorOf(a.Flags==0?"93a8bf":"ffbf58");
            neuralCount.text=brain.Active.ToString("N0").Replace(',','.')+" activas";
            totalEvents.text=(brain.Total-brain.FirstInWindow).ToString("N0").Replace(',','.')+" disparos  /  1 s";
            for(int j=0;j<channelRows.Length;j++)
            {
                int sum=0;
                foreach(int g in channelRows[j])foreach(int k in a.Channels[g])sum+=brain.Window[k];
                motorCount[j].text=sum.ToString("N0").Replace(',','.');
                if(Editorial)
                {
                    var tint=sum>0?rowInk[j]:ColorOf("a1a1a1");
                    if(channelLabels[j].style.color.value!=tint)
                        motorCount[j].style.color=channelLabels[j].style.color=tint;
                }
            }
            if(showEyes)eyesPanel.MarkDirtyRepaint();else miniature.MarkDirtyRepaint();
            motorPlot.MarkDirtyRepaint();
        }
        static string Dec(float number)=>number.ToString("0.0").Replace('.',',');
        float MapScale()=>Mathf.Min((miniature.contentRect.width-10)/30,(miniature.contentRect.height-8)/22);
        void DrawMap(MeshGenerationContext ctx)
        {
            if(!lab.Walking)return;
            var a=lab.animal;var p=ctx.painter2D;
            var center=miniature.contentRect.size*.5f;
            float s=MapScale();if(s<=0)return;
            Vector2 Map(Vector2 v)=>center+new Vector2(v.x,-v.y)*s;
            void Dot(Vector2 v,float r,string tone,bool solid=true){
                p.fillColor=p.strokeColor=ColorOf(tone);p.lineWidth=1.3f;
                p.BeginPath();p.Arc(Map(v),r*s,Angle.Degrees(0),Angle.Degrees(360));
                if(solid)p.Fill();else p.Stroke();
            }
            p.lineWidth=.75f;p.strokeColor=ColorOf("233344");p.BeginPath();
            for(int j=-10;j<=10;j+=5){
                p.MoveTo(Map(new Vector2(j,-11)));p.LineTo(Map(new Vector2(j,11)));
                p.MoveTo(Map(new Vector2(-15,j)));p.LineTo(Map(new Vector2(15,j)));
            }
            p.Stroke();
            p.strokeColor=ColorOf("52697e");p.lineWidth=1;p.BeginPath();
            p.MoveTo(Map(new Vector2(-15,-11)));p.LineTo(Map(new Vector2(15,-11)));
            p.LineTo(Map(new Vector2(15,11)));p.LineTo(Map(new Vector2(-15,11)));
            p.ClosePath();p.Stroke();
            foreach(var post in a.Posts){Dot(post,post.z,"344859");Dot(post,post.z,"607b91",false);}
            if(a.DisplayFood)
            {
                Dot(a.DisplayGoal,a.Radius,"75542b");Dot(a.DisplayGoal,a.Radius,"ffb95b",false);
                Dot(a.DisplayGoal,.74f,"ffcb70");
            }
            int end=a.TrackEnd;
            if(end>1)
            {
                p.lineWidth=1.65f;p.strokeColor=ColorOf("65d7d6");p.lineJoin=LineJoin.Round;
                p.BeginPath();p.MoveTo(Map(a.Track[0]));
                for(int j=Mathf.Max(1,end-700);j<end;j++)
                {
                    if(j==end-700)p.MoveTo(Map(a.Track[j]));
                    else p.LineTo(Map(a.Track[j]));
                }
                p.LineTo(Map(a.DisplayPosition));p.Stroke();
            }
            var v=new Vector2(Mathf.Cos(a.Display[4]),Mathf.Sin(a.Display[4]));
            var n=new Vector2(-v.y,v.x);
            p.fillColor=ColorOf("a5f8ff");p.strokeColor=ColorOf("0b1521");p.lineWidth=1.2f;
            p.BeginPath();p.MoveTo(Map(a.DisplayPosition+1.46f*v));
            p.LineTo(Map(a.DisplayPosition-v+.8f*n));p.LineTo(Map(a.DisplayPosition-.56f*v));
            p.LineTo(Map(a.DisplayPosition-v-.8f*n));p.ClosePath();p.Fill();p.Stroke();
        }
        void DrawMotors(MeshGenerationContext ctx)
        {
            if(!lab.Walking)return;
            var a=lab.animal;var p=ctx.painter2D;
            float w=motorPlot.contentRect.width,h=motorPlot.contentRect.height;
            if(w<1||h<1)return;
            float lane=h/channelRows.Length,bin=w*.015f;
            void Line(float x,float y,float u,float v){p.MoveTo(new Vector2(x,y));p.LineTo(new Vector2(u,v));}
            p.BeginPath();p.strokeColor=ColorOf("2b3c51");p.lineWidth=1;
            for(int j=0;j<channelRows.Length;j++)Line(0,(j+.78f)*lane,w,(j+.78f)*lane);
            for(int j=0;j<=4;j++)Line(w*j/4,0,w*j/4,h);
            p.Stroke();
            p.lineCap=LineCap.Butt;
            for(int j=0;j<channelRows.Length;j++)
            {
                float y=(j+.78f)*lane;
                p.BeginPath();p.strokeColor=rowInk[j];p.lineWidth=Mathf.Max(1.25f,bin*.51f);
                int bins=Mathf.Min(a.Steps,67);
                float high=j==3?20:j==4?5:3;
                float Sum(int binIndex)
                {
                    float sum=0;
                    foreach(int k in channelRows[j])sum+=a.At(binIndex,48+k);
                    return sum;
                }
                for(int b=0;b<bins;b++)high=Mathf.Max(high,Sum(b));
                for(int b=0;b<bins;b++)
                {
                    float sum=Sum(b);
                    if(sum==0)continue;
                    float x=Mathf.Max(1,w-(b+.5f)*bin);
                    Line(x,y,x,y-3-12*sum/high);
                }
                p.Stroke();
            }
            DrawReview(ctx);
        }
    }
}
