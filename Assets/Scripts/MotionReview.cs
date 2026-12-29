using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Embodiment
    {
        // The recorded end pose of each interval is independent of render
        // interpolation. Looking at a past interval never writes to MuJoCo.
        const int SavedPoses=Brain.Second/Tick+2, PoseSize=Parts*12;
        readonly float[] archive=new float[SavedPoses*PoseSize];
        readonly float[] reviewValues=new float[Columns],reviewPose=new float[PoseSize];
        readonly byte[] reviewEyes=new byte[2*Facets];
        readonly List<int> pathTimes=new();
        int review=-1;
        internal bool Reviewing=>review>=0;
        internal int DisplayStep=>Reviewing?review+1:Steps;
        internal float[] Display=>Reviewing?reviewValues:Values;
        internal float[] DisplayPose=>Reviewing?reviewPose:Poses;
        internal byte[] DisplayEyes=>Reviewing?reviewEyes:Shades;
        internal bool DisplayFood=>Reviewing?reviewValues[Signals+2]!=0:Food;
        internal Vector2 DisplayGoal=>Reviewing?new Vector2(reviewValues[Signals],reviewValues[Signals+1]):Goal;
        internal Vector2 DisplayPosition=>new(Display[1],Display[2]);
        internal int TrackEnd
        {
            get
            {
                int n=Track.Count;
                while(n>0 && pathTimes[n-1]>DisplayStep)n--;
                return n;
            }
        }
        internal void InspectPose(int tick)
        {
            int k=tick<0||Steps==0?-1:Mathf.Clamp(tick/Tick,Mathf.Max(0,Steps-SavedPoses),Steps-1);
            if(review==k)return;
            review=k;
            if(Reviewing)
            {
                Array.Copy(log,k%MaxRows*Columns,reviewValues,0,Columns);
                Array.Copy(archive,k%SavedPoses*PoseSize,reviewPose,0,PoseSize);
                int start=k%MaxRows*EyeBytes;
                for(int j=0;j<reviewEyes.Length;j++)
                    reviewEyes[j]=(byte)((eyeHistory[start+(j>>2)]>>((j&3)*2))&3);
            }
            Revision++;
            Scene.Place();
            Scene.Present(1,true);
        }
    }

    internal sealed partial class Workbench
    {
        Button reviewBar;
        internal void InspectInterval(int requested)
        {
            if(!lab.Walking || brain.Tick==0)return;
            lab.Running=false;
            lab.animal.Finish();
            int k=Mathf.Clamp(requested,Mathf.Max(0,brain.Tick-Brain.Second),brain.Tick-1);
            int end=(k/Embodiment.Tick+1)*Embodiment.Tick;
            brainView.InspectTime(end-1);
            lab.animal.InspectPose(end-1);
            Refresh();
        }
        void EnableReview(VisualElement scope)
        {
            void Scrub(float x)
            {
                float u=Mathf.Clamp01(x/Mathf.Max(1,motorPlot.contentRect.width));
                InspectInterval(brain.Tick-Brain.Second+Mathf.FloorToInt(Brain.Second*u));
            }
            motorPlot.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||!lab.Walking)return;
                motorPlot.CapturePointer(e.pointerId);Scrub(e.localPosition.x);
            });
            motorPlot.RegisterCallback<PointerMoveEvent>(e=>{
                if(motorPlot.HasPointerCapture(e.pointerId))Scrub(e.localPosition.x);
            });
            motorPlot.RegisterCallback<PointerUpEvent>(e=>{
                if(motorPlot.HasPointerCapture(e.pointerId))motorPlot.ReleasePointer(e.pointerId);
            });
            reviewBar=ActionButton(scope,"",()=>{
                if(brainView.Cursor>=0)
                {
                    brainView.InspectTime(-1);lab.animal.InspectPose(-1);Blur();Refresh();
                }
                else if(brain.Tick>0)InspectInterval(brain.Tick-1);
            },"review-bar");
            reviewBar.name="returnLive";
        }
        void ReviewStatus()
        {
            var a=lab.animal;
            bool past=brainView.Cursor>=0;
            reviewBar.EnableInClassList("reviewing",past);
            reviewBar.text=past?$"Postura a {a.DisplayStep*15} ms    ·    Volver al presente":
                "Arrastra para revisar la postura. Barras de 15 ms por grupo y total en 1 s.";
            dustToggle.SetEnabled(!past);
            foodToggle.SetEnabled(!past);
        }
        void DrawReview(MeshGenerationContext ctx)
        {
            if(brainView.Cursor<0 || !lab.Walking)return;
            float w=motorPlot.contentRect.width,h=motorPlot.contentRect.height;
            var p=ctx.painter2D;
            float x=w*(1-(lab.animal.Steps-lab.animal.DisplayStep+.5f)*.015f);
            p.BeginPath();p.lineWidth=Mathf.Max(2,w*.015f);p.strokeColor=new Color(.7f,.9f,1,.16f);
            p.MoveTo(new Vector2(x,0));p.LineTo(new Vector2(x,h));p.Stroke();
            p.BeginPath();p.lineWidth=1.3f;p.strokeColor=ColorOf("e2f7ff");
            p.MoveTo(new Vector2(x,0));p.LineTo(new Vector2(x,h));p.Stroke();
        }
    }
}
