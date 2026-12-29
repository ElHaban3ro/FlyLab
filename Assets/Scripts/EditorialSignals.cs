using System;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench
    {
        // One common, rolling second. Histograms use the native 0.1 ms
        // event timestamps. The two MN9 rows retain each individual spike.
        VisualElement leftStrip,rightStrip;
        readonly int[] samples=new int[100];
        bool showStrips=true;
        (int time,int total,bool walking) lastStrip=(-1,0,false);
        void AddStrips()
        {
            leftStrip=Box(figureLeft,"figure-strip");
            rightStrip=Box(figureRight,"figure-strip");
            leftStrip.pickingMode=rightStrip.pickingMode=PickingMode.Ignore;
            leftStrip.generateVisualContent+=ctx=>Plot(ctx,leftStrip,true);
            rightStrip.generateVisualContent+=ctx=>Plot(ctx,rightStrip,false);
        }
        internal void ToggleStrips()
        {
            if(!Presenting)return;
            showStrips=!showStrips;RefreshStrips();Blur();
        }
        void RefreshStrips()
        {
            bool visible=showStrips && !inspecting && brainView.Cursor<0;
            leftStrip.Visible(visible);rightStrip.Visible(visible);
            var key=(brain.Tick,brain.Total,lab.Walking);
            if(!visible||lastStrip.Equals(key))return;
            lastStrip=key;
            leftStrip.MarkDirtyRepaint();rightStrip.MarkDirtyRepaint();
        }
        void Plot(MeshGenerationContext ctx,VisualElement strip,bool left)
        {
            if(!Presenting||!showStrips||brainView.Cursor>=0||inspecting)return;
            float w=strip.contentRect.width,h=strip.contentRect.height;
            if(w<1||h<1)return;
            var p=ctx.painter2D;
            void Line(float x,float y,float u,float v){p.MoveTo(new Vector2(x,y));p.LineTo(new Vector2(u,v));}
            int start=brain.Tick-Brain.Second;
            float X(int tick)=>w*(tick-start)/Brain.Second;
            p.lineCap=LineCap.Butt;p.lineWidth=1;p.strokeColor=ColorOf("454545");
            p.BeginPath();
            Line(0,h,w,h);
            for(int j=0;j<=4;j++)Line(w*j/4,h,w*j/4,h-4);
            p.Stroke();
            if(lab.Walking && left)
            {
                var a=lab.animal;
                int bins=Math.Min(67,a.Steps);
                if(bins==0)return;
                float top=10;
                for(int i=0;i<bins;i++)top=Mathf.Max(top,a.At(i,5));
                p.strokeColor=ColorOf("f3f3f3");p.lineWidth=1.7f;p.lineJoin=LineJoin.Round;
                p.BeginPath();
                Vector2 Speed(int ago)=>new(X(brain.Tick-ago*Embodiment.Tick),h-1-(h-2)*Mathf.Max(0,a.At(ago,5))/top);
                p.MoveTo(Speed(bins-1));
                for(int i=bins-2;i>=0;i--)p.LineTo(Speed(i));
                p.Stroke();p.BeginPath();p.fillColor=Color.white;
                p.Arc(Speed(0),2.75f,Angle.Degrees(0),Angle.Degrees(360));p.Fill();
            }
            else if(!lab.Walking && !left)
            {
                for(int row=0;row<2;row++)
                {
                    int motor=row==0?brain.Left:brain.Right;
                    p.strokeColor=ColorOf(row==0?"59e2bd":"ff8298");p.lineWidth=1.65f;
                    p.BeginPath();
                    for(int j=brain.FirstInWindow;j<brain.Total;j++)
                    {
                        var e=brain.Event(j);
                        if(e.Cell==motor)Line(X(e.Time),row*h*.5f,X(e.Time),(row+1)*h*.5f-3);
                    }
                    p.Stroke();
                }
            }
            else
            {
                Array.Clear(samples,0,samples.Length);
                int peak=left?82:200;
                for(int j=brain.FirstInWindow;j<brain.Total;j++)
                {
                    var e=brain.Event(j);
                    if(!left||brain.Kind[e.Cell]==1)peak=Math.Max(peak,++samples[(e.Time-start)/100]);
                }
                p.strokeColor=ColorOf(left?"ffc05b":"eeeeee");p.lineWidth=w/150;
                p.BeginPath();
                for(int j=0;j<samples.Length;j++)if(samples[j]>0)
                {
                    float x=(j+.5f)*w/100;
                    Line(x,h,x,h-1-(h-1)*samples[j]/peak);
                }
                p.Stroke();
            }
        }
    }
}
