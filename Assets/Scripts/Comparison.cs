using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench
    {
        // The open assay stays paused and intact. Each comparison is integrated
        // from rest in a separate solver handle within this same process.
        Brain comparison;
        int phase,comparisonEdge=-1;
        Label progress,explanation;
        readonly Label[,] metrics=new Label[3,3];
        internal readonly int[,] Outcomes=new int[2,3];
        internal bool Comparing=>comparison!=null;
        string comparisonCsv;
        void EndComparison()
        {
            comparison?.Dispose();comparison=null;
        }
        void Compare()
        {
            if(brainView.Peer<0)return;
            var box=Dialog("Efecto de una conexión");
            int src=brainView.Incoming?brainView.Peer:brainView.Neuron;
            int dst=brainView.Incoming?brainView.Neuron:brainView.Peer;
            Text(box,atlas.Label(src)+"  →  "+atlas.Label(dst),"title medium one-line");
            Text(box,$"{brain.Roots[src]}   →   {brain.Roots[dst]}","quiet mono small");
            Gap(box,10);
            Text(box,$"Dos ensayos desde reposo con la misma entrada durante 1 s. El segundo silencia los {brainView.Sites} contactos de este par en la dirección indicada.","copy");
            Text(box,$"{brain.Inputs.Length} GRN   ·   {lab.Rate} Hz por célula   ·   Semilla {brain.Seed}","medium small");
            Box(box,"rule");
            var labels=new[]{"Red completa","Sin este enlace","Cambio"};
            for(int j=-1;j<3;j++)
            {
                var row=Box(box,"trial");
                Text(row,j<0?"Condición":labels[j],j<0?"small quiet":"medium").Width(155);
                for(int k=0;k<3;k++)
                {
                    string title=k==0?"MN9 izq.":k==1?"MN9 der.":"Red total";
                    var cell=Text(row,j<0?title:"…",j<0?"small quiet":"mono");
                    cell.Width(112);cell.style.unityTextAlign=TextAnchor.MiddleRight;
                    if(j>=0)
                    {
                        metrics[j,k]=cell;
                        cell.style.color=ColorOf(k==0?"59e2bd":k==1?"ff8298":"dce6f5");
                    }
                }
            }
            Box(box,"rule");
            progress=Text(box,"Integrando la red…","medium");
            explanation=Text(box,"Tu sesión permanece en pausa durante la comparación.","copy");
            var bottom=Box(box,"row");Space(bottom);
            ActionButton(bottom,"Volver a la neurona",CloseModal,"primary");
            phase=0;comparisonCsv=null;comparisonEdge=brainView.Edge;
            comparison=new Brain();
            comparison.SetInputs(atlas,brain.Restricted);comparison.Reset(brain.Seed);
        }
        internal void ProcessComparison()
        {
            if(comparison==null)return;
            comparison.Advance(500,lab.Rate);
            progress.text=$"Calculando disparos   ·   {phase*50+comparison.Tick/200} %";
            if(comparison.Tick<Brain.Second)return;
            Outcomes[phase,0]=comparison.Window[brain.Left];
            Outcomes[phase,1]=comparison.Window[brain.Right];
            Outcomes[phase,2]=comparison.Total;
            for(int i=0;i<3;i++)metrics[phase,i].text=Outcomes[phase,i].ToString("N0").Replace(',','.');
            if(phase==0)
            {
                phase=1;
                comparison.Reset(brain.Seed);comparison.ExcludeForComparison(comparisonEdge);
                return;
            }
            EndComparison();
            for(int i=0;i<3;i++)metrics[2,i].text=(Outcomes[1,i]-Outcomes[0,i]).ToString("+0;-0;0");
            progress.text="Disparos en 1 segundo";
            explanation.text="El cambio corresponde a esta entrada y semilla. La sesión original sigue intacta. La descarga de este par incluirá la comparación.";
            long a=brain.Roots[brainView.Incoming?brainView.Peer:brainView.Neuron];
            long b=brain.Roots[brainView.Incoming?brainView.Neuron:brainView.Peer];
            comparisonCsv="pre_root_id,post_root_id,inputs,hz,seed,excluded,mn9_left,mn9_right,total_spikes\n";
            for(int k=0;k<2;k++)
                comparisonCsv+=$"{a},{b},{brain.Inputs.Length},{lab.Rate},{brain.Seed},{k},{Outcomes[k,0]},{Outcomes[k,1]},{Outcomes[k,2]}\n";
        }
        internal void ExportComparison(string dir)
        {
            if(comparisonCsv!=null && brainView.Edge==comparisonEdge)
                File.WriteAllText(Path.Combine(dir,"comparison.csv"),comparisonCsv);
        }
    }
}
