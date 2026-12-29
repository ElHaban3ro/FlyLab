using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Embodiment
    {
        [DllImport(Plugin)] static extern void fb_retina(IntPtr handle,[Out] byte[] facets);
        internal const int Facets=721;
        const int EyeBytes=(2*Facets+3)/4;
        internal readonly Vector2[] FacetPosition=new Vector2[2*Facets];
        internal readonly byte[] Shades=new byte[2*Facets];
        readonly byte[] eyeHistory=new byte[MaxRows*EyeBytes];
        void LoadEyes(string path)
        {
            using var reader=new BinaryReader(File.OpenRead(Path.Combine(path,"retina.bin")));
            if(reader.ReadInt32()!=0x31455945 || reader.ReadInt32()!=Facets)
                throw new InvalidDataException("Registro de los ojos compuestos");
            for(int i=0;i<2;i++)
            {
                reader.BaseStream.Seek(3*(1+Facets)*sizeof(double),SeekOrigin.Current);
                for(int j=0;j<Facets;j++)
                    FacetPosition[i*Facets+j]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
            }
        }
        void ReadEyes(bool save)
        {
            fb_retina(handle,Shades);
            if(!save)return;
            int start=Steps%MaxRows*EyeBytes;
            Array.Clear(eyeHistory,start,EyeBytes);
            for(int j=0;j<Shades.Length;j++)
                eyeHistory[start+(j>>2)]|=(byte)(Shades[j]<<((j&3)*2));
        }
        void SaveEyes(string directory)
        {
            using var w=new StreamWriter(Path.Combine(directory,"retina.csv"));
            w.WriteLine("end_s,left,right");
            var chars=new char[2*Facets+1];chars[Facets]=',';
            for(int i=Math.Max(0,Steps-MaxRows);i<Steps;i++)
            {
                int start=i%MaxRows*EyeBytes;
                for(int j=0;j<Shades.Length;j++)
                    chars[j+(j<Facets?0:1)]="ASPF"[(eyeHistory[start+(j>>2)]>>((j&3)*2))&3];
                w.Write(log[i%MaxRows*Columns].ToString("R",CultureInfo.InvariantCulture));
                w.Write(',');w.WriteLine(chars);
            }
        }
    }

    internal sealed partial class Workbench
    {
        Button mapTab,eyeTab;
        Label mapHint;
        VisualElement eyesPanel;
        bool showEyes;
        readonly Color32[] visualPalette={ColorOf("30475d"),ColorOf("50949d"),ColorOf("d1efff"),ColorOf("ffb44f")};
        void EyesPanel(VisualElement arena)
        {
            eyesPanel=Box(arena,"mini-map");
            eyesPanel.generateVisualContent+=DrawEyes;
            var legend=Box(eyesPanel,"row");legend.style.marginTop=7;
            foreach(string label in new[]{"Izquierdo","Derecho"})
            {
                var text=Text(legend,label,"quiet small grow");
                text.style.unityTextAlign=TextAnchor.MiddleCenter;text.style.width=Length.Percent(50);
            }
            Hint(eyesPanel,"Vista esquemática de 721 omatidios por ojo. Solo la silueta de las barreras influye en la marcha.");
            mapHint=Text(arena,"","size");
            mapHint.style.unityTextAlign=TextAnchor.MiddleCenter;
            SwitchEyes();
        }
        internal void ToggleEyes()
        {
            showEyes=!showEyes;SwitchEyes();Blur();
        }
        void SwitchEyes()
        {
            var tones=Editorial?new[]{"1e1e1e","777777","f7f7f7","f6d394"}:
                new[]{"30475d","50949d","d1efff","ffb44f"};
            for(int i=0;i<tones.Length;i++)visualPalette[i]=ColorOf(tones[i]);
            eyesPanel.MarkDirtyRepaint();
            mapTab.EnableInClassList("selected",!showEyes);eyeTab.EnableInClassList("selected",showEyes);
            miniature.Visible(!showEyes);eyesPanel.Visible(showEyes);
            mapHint.text=showEyes?$"<color=#{tones[2]}>● Barreras</color>    <color=#{(Editorial?"aaaaaa":"66b1ba")}>● Suelo</color>    <color=#{tones[3]}>● Fruta</color>":"Pulsa para mover el alimento";
        }
        // One batched hexagon mesh for the two fields. Samples stay in
        // FlyGym ommatidium ID order, even for the right-eye camera.
        void DrawEyes(MeshGenerationContext ctx)
        {
            if(!lab.Walking||!showEyes)return;
            var a=lab.animal;var shades=a.DisplayEyes;int n=shades.Length;
            float w=eyesPanel.contentRect.width*.5f,h=eyesPanel.contentRect.height;
            if(w<2||h<5)return;
            float size=Mathf.Min(w-3,(h-31)*450/512);
            var mesh=ctx.Allocate(n*6,n*12);
            var corner=new Vector2[6];
            for(int u=0;u<6;u++)
            {
                float angle=(u+.5f)*Mathf.PI/3;
                corner[u]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(size*.0174f);
            }
            for(int j=0;j<n;j++)
            {
                var uv=a.FacetPosition[j]-Vector2.one*.5f;
                float x=(j/Embodiment.Facets+.5f)*w+size*uv.x;
                float y=h*.5f+10+size*uv.y*512/450;
                for(int u=0;u<6;u++)
                    mesh.SetNextVertex(new Vertex{position=new Vector3(x+corner[u].x,y+corner[u].y,Vertex.nearZ),tint=visualPalette[shades[j]]});
                for(int u=1;u<5;u++)
                {
                    mesh.SetNextIndex((ushort)(j*6));mesh.SetNextIndex((ushort)(j*6+u));mesh.SetNextIndex((ushort)(j*6+u+1));
                }
            }
        }
    }
}
