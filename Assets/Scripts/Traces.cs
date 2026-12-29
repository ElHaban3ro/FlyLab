using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    // One mark for each discharge of the selected cell, in the same one
    // second window as the main plot. Preserve the exact 0.1 ms timestamps
    // so a click can jump to the nearest real event without interpolation.
    internal sealed class CellSpikes:VisualElement
    {
        readonly Lab lab;
        readonly System.Collections.Generic.List<int> ticks=new();
        readonly Label title;
        readonly Button first;
        Color grid=>ColorOf("304459");
        int start;
        Color color;
        (int cell,int tick,int total,int cursor,Color color) shown;
        public int Count=>ticks.Count;
        public CellSpikes(Lab owner,VisualElement parent,string suffix)
        {
            lab=owner;
            var row=Box(parent,"row");
            row.style.height=25;
            title=Text(row,"","small medium one-line");
            title.Width(126);
            this.AddTo(row,"cell-spikes");
            first=ActionButton(row,"",()=>Seek(0),"trace-start");
            first.name="first-"+suffix;
            first.Width(140);
            generateVisualContent+=Draw;
            RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0 || ticks.Count==0)return;
                float where=start+Brain.Second*e.localPosition.x/Mathf.Max(1,contentRect.width);
                int nearest=0;
                for(int i=1;i<ticks.Count;i++)
                    if(Mathf.Abs(ticks[i]-where)<Mathf.Abs(ticks[nearest]-where))nearest=i;
                Seek(nearest);
            });
        }
        void Seek(int i)
        {
            if(ticks.Count<=i || ticks[i]<lab.brain.Tick-Brain.Second || ticks[i]>=lab.brain.Tick)return;
            lab.Running=false;
            lab.view.InspectTime(ticks[i]);
            lab.ui.Blur();lab.ui.Refresh();
        }
        public void Refresh(int id,Color tone)
        {
            var state=(id,lab.brain.Tick,lab.brain.Total,lab.view.Cursor,tone);
            if(shown.Equals(state))return;
            shown=state;
            ticks.Clear();
            parent.Visible(id>=0);
            if(id<0)return;
            color=tone;
            title.style.color=color;
            title.text=lab.atlas.Label(id);
            var b=lab.brain;
            start=b.Tick-Brain.Second;
            for(int j=b.FirstInWindow;j<b.Total;j++)
            {
                var spike=b.Event(j);
                if(spike.Cell==id)ticks.Add(spike.Time);
            }
            first.text=ticks.Count==0?"Sin disparos":"1.º  "+(ticks[0]*.1).ToString("0.0").Replace('.',',')+" ms";
            first.SetEnabled(ticks.Count>0);
            MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext context)
        {
            var painter=context.painter2D;
            float width=contentRect.width,h=contentRect.height;
            if(width<1 || h<1)return;
            float X(int tick)=>width*(tick-start)/Brain.Second;
            void Line(float x,float y,float u,float v){painter.MoveTo(new Vector2(x,y));painter.LineTo(new Vector2(u,v));}
            painter.lineCap=LineCap.Butt;
            painter.strokeColor=grid;painter.lineWidth=1;
            painter.BeginPath();Line(0,h/2,width,h/2);
            for(int i=0;i<=4;i++)Line(width*i/4,4,width*i/4,h-4);
            painter.Stroke();
            if(ticks.Count>0)
            {
                painter.strokeColor=color;painter.lineWidth=1.4f;
                painter.BeginPath();
                foreach(int tick in ticks)Line(X(tick),4,X(tick),h-4);
                painter.Stroke();
            }
            if(lab.view.Cursor<0)return;
            float x=X(lab.view.Cursor);
            painter.strokeColor=Color.white;painter.lineWidth=1.7f;
            painter.BeginPath();Line(x,1,x,h-1);painter.Stroke();
        }
    }

    // Temporal resolution is 0.1 ms. The top lane counts GRN spikes per
    // 10 ms, and the two motor lanes show individual spike times.
    internal class Traces:VisualElement
    {
        readonly Brain brain;
        readonly Lab lab;
        readonly int[] bins=new int[100];
        Color gold=>ColorOf("ffc05b");
        Color green=>ColorOf("59e2bd");
        Color pink=>ColorOf("ff8298");
        readonly Label note;
        int cursor=-1;
        (int tick,int total,int cursor,int at) lastDraw;
        public Traces(Lab source)
        {
            lab=source;
            brain=lab.brain;
            style.flexGrow=1;style.height=114;
            generateVisualContent+=Draw;
            note=Text(this,"","chart-note");note.Visible(false);
            void Scrub(float px)
            {
                if(brain.Tick==0)return;
                lab.Running=false;
                int tick=brain.Tick-Brain.Second+Mathf.RoundToInt(Brain.Second*px/contentRect.width);
                lab.view.InspectTime(Mathf.Max(0,tick));
                MarkDirtyRepaint();
            }
            RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0)return;
                this.CapturePointer(e.pointerId);
                Scrub(e.localPosition.x);
            });
            RegisterCallback<PointerUpEvent>(e=>{
                if(this.HasPointerCapture(e.pointerId))this.ReleasePointer(e.pointerId);
            });
            RegisterCallback<PointerMoveEvent>(e=>
            {
                if(this.HasPointerCapture(e.pointerId))Scrub(e.localPosition.x);
                cursor=Mathf.Clamp((int)(100*e.localPosition.x/contentRect.width),0,99);
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerLeaveEvent>(e=>{cursor=-1;note.Visible(false);MarkDirtyRepaint();});
        }
        public void Refresh()
        {
            var state=(brain.Tick,brain.Total,cursor,lab.view.Cursor);
            if(lastDraw.Equals(state))return;
            lastDraw=state;
            if(cursor>=0 && lab.view.Cursor<0)
            {
                int t=brain.Tick-Brain.Second+cursor*100;
                if(t+100>0)
                {
                    int a=0,b=0,c=0;
                    for(int k=brain.FirstInWindow;k<brain.Total;k++)
                    {
                        var ev=brain.Event(k);
                        if(ev.Time>=t+100)break;
                        if(ev.Time<t)continue;
                        if(brain.Kind[ev.Cell]==1)a++;
                        if(ev.Cell==brain.Left)b++;
                        if(ev.Cell==brain.Right)c++;
                    }
                    note.text=$"{Mathf.Max(0,t/10)}–{(t+100)/10} ms    GRN {a}    Izq. {b}    Der. {c}";
                    note.style.left=Mathf.Clamp((cursor+.5f)*contentRect.width*.01f-115,0,Mathf.Max(0,contentRect.width-275));
                    note.style.top=-18;note.Visible(true);
                }
                else note.Visible(false);
            }
            else note.Visible(false);
            MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext context)
        {
            var p=context.painter2D;
            p.lineCap=LineCap.Butt;
            float w=contentRect.width,h=contentRect.height,lane=h/3;
            if(w<=0 || h<=0)return;
            int minTime=brain.Tick-Brain.Second;
            float X(int t)=>w*(t-minTime)/Brain.Second;
            void Line(float x,float y,float u,float v){p.MoveTo(new Vector2(x,y));p.LineTo(new Vector2(u,v));}
            void Begin(Color color,float size){p.BeginPath();p.lineWidth=size;p.strokeColor=color;}
            Begin(ColorOf("253548"),.9f);
            for(int j=0;j<3;j++)Line(0,(j+.5f)*lane,w,(j+.5f)*lane);
            for(int k=0;k<=20;k++)
            {
                float x=w*k/20f;
                if(k%5==0)Line(x,0,x,h);
                else Line(x,h-6,x,h);
            }
            p.Stroke();
            Begin(new Color(.98f,.72f,.28f,.42f),2);
            for(int j=brain.Changes.Count-1;j>=0;j--)
            {
                var c=brain.Changes[j];
                int end=(j+1==brain.Changes.Count?brain.Tick:brain.Changes[j+1].Time);
                if(end<=minTime)break;
                if(c.Hz>0)Line(X(Mathf.Max(minTime,c.Time)),1,X(end),1);
            }
            p.Stroke();
            System.Array.Clear(bins,0,bins.Length);
            for(int k=brain.FirstInWindow;k<brain.Total;k++)
            {
                var ev=brain.Event(k);
                if(brain.Kind[ev.Cell]==1)bins[(ev.Time-minTime)/100]++;
            }
            Begin(gold,Mathf.Max(1,w/100f-1.4f));
            for(int j=0;j<100;j++)
            {
                if(bins[j]==0)continue;
                float x=w*(j+.5f)/100;
                float dy=Mathf.Min(1,bins[j]/82f)*lane*.70f;
                Line(x,lane-4,x,lane-4-dy);
            }
            p.Stroke();
            for(int row=0;row<2;row++)
            {
                int id=row==0?brain.Left:brain.Right;
                Begin(row==0?green:pink,1.42f);
                for(int j=brain.FirstInWindow;j<brain.Total;j++)
                {
                    var ev=brain.Event(j);
                    if(ev.Cell!=id)continue;
                    float x=X(ev.Time);
                    Line(x,(row+1)*lane+8,x,(row+2)*lane-8);
                }
                p.Stroke();
            }
            if(lab.view.Cursor>=0)
            {
                float x=X(lab.view.Cursor);
                Begin(ColorOf("ffffff"),1.65f);Line(x,0,x,h);p.Stroke();
                Begin(ColorOf("ffffff"),4);Line(x-4,1,x+4,1);p.Stroke();
            }
            else if(cursor>=0)
            {
                float x=(cursor+.5f)*w/100f;
                Begin(ColorOf("cee4f4"),1.2f);Line(x,0,x,h);p.Stroke();
            }
        }
    }
}
