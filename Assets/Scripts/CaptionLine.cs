using UnityEngine;
using System.Collections.Generic;
using FontGlyph=UnityEngine.TextCore.Glyph;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UIElements;
using FontAsset=UnityEngine.TextCore.Text.FontAsset;
using static FlyLab.Controls;

namespace FlyLab
{
    // Build the two live action labels in the same coordinate space as
    // the graphs. Preload the local Futura glyphs once so that showing a
    // hidden label or changing the backing scale cannot resize its atlas.
    internal sealed class CaptionLine:VisualElement
    {
        const string Alphabet=" ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"+
            "áéíóúüñÁÉÍÓÚÜÑ·/.,−-+()#¿?¡!";
        const int Points=86;
        internal sealed class Ink
        {
            internal readonly Dictionary<char,FontGlyph> glyphs=new();
            internal Texture2D atlas;
            internal float caps;
        }
        readonly Ink face;
        readonly Label fallback;
        string value="";
        bool useAtlas;
        internal static Ink LoadFace()
        {
            FontAsset f=null;
            try
            {
                f=FontAsset.CreateFontAsset("Futura","Medium",Points,3,GlyphRenderMode.SMOOTH_HINTED);
                if(!f)return null;
                f.name="Futura · Rótulos";
                f.TryAddCharacters(Alphabet,false);
                var ink=new Ink();
                // Unity 6.7's TryGetGlyphMetrics omits the glyph's atlas
                // rectangle. Only this lookup requires the legacy API.
#pragma warning disable CS0618
                var byIndex=f.glyphLookupTable;
#pragma warning restore CS0618
                foreach(char c in Alphabet)
                    if(f.TryGetGlyphIndex(c,out uint id)&&byIndex.TryGetValue(id,out var glyph)&&glyph.atlasIndex==0)
                        ink.glyphs[c]=glyph;
                var source=f.atlasTexture;
                var rgba=source.GetPixels32();
                int lit=0;
                for(int i=0;i<rgba.Length;i++)
                {
                    byte a=source.format==TextureFormat.R8?rgba[i].r:rgba[i].a;
                    if(a>0)lit++;
                    rgba[i]=new Color32(255,255,255,a);
                }
                if(lit==0||lit==rgba.Length||!ink.glyphs.ContainsKey('H'))return null;
                ink.caps=ink.glyphs['H'].metrics.horizontalBearingY;
                ink.atlas=new Texture2D(source.width,source.height,TextureFormat.RGBA32,true){
                    name="Futura · Rótulos",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                ink.atlas.SetPixels32(rgba);ink.atlas.Apply(true,true);
                Debug.Log($"Rótulos de presentación · {ink.glyphs.Count} glifos de Futura");
                return ink;
            }
            catch(System.Exception e){ Debug.LogWarning("Rótulos con la fuente de reserva. "+e.Message);return null; }
            finally
            {
                if(f)
                {
                    if(f.material)Object.Destroy(f.material);
                    if(f.atlasTextures!=null)foreach(var t in f.atlasTextures)if(t)Object.Destroy(t);
                    Object.Destroy(f);
                }
            }
        }
        internal CaptionLine(Ink font)
        {
            face=font;
            pickingMode=PickingMode.Ignore;
            fallback=Text(this,"","caption-fallback");
            fallback.Visible(false);
            generateVisualContent+=Draw;
        }
        internal string text
        {
            set
            {
                if(value==this.value)return;
                this.value=value;
                useAtlas=face!=null && face.atlas && value.Length>0 && value.Length<100;
                if(useAtlas)foreach(char c in value)
                    if(!face.glyphs.ContainsKey(c))
                    {useAtlas=false;break;}
                fallback.Visible(!useAtlas);
                if(!useAtlas)fallback.text=value;
                MarkDirtyRepaint();
            }
        }
        void Draw(MeshGenerationContext context)
        {
            if(!useAtlas||contentRect.width<=0)return;
            var table=face.glyphs;
            var tex=face.atlas;
            int n=0;
            float advance=0;
            foreach(char c in value)
            {
                var glyph=table[c];
                advance+=glyph.metrics.horizontalAdvance;
                if(glyph.glyphRect.width>0 && glyph.glyphRect.height>0)n++;
            }
            if(n==0||advance<=0)return;
            float scale=Mathf.Min(32f/Points,contentRect.width/advance);
            float x=(contentRect.width-advance*scale)*.5f;
            float baseline=(contentRect.height+face.caps*scale)*.5f;
            var mesh=context.Allocate(4*n,6*n,tex);
            int j=0;
            void Point(float px,float py,float u,float v)=>mesh.SetNextVertex(new Vertex{
                position=new Vector3(px,py,Vertex.nearZ),tint=new Color32(250,250,250,255),
                uv=new Vector2(u/tex.width,v/tex.height)});
            foreach(char c in value)
            {
                var g=table[c];
                var r=g.glyphRect;
                var m=g.metrics;
                if(r.width>0 && r.height>0)
                {
                    float l=x+m.horizontalBearingX*scale,t=baseline-m.horizontalBearingY*scale;
                    float right=l+r.width*scale,b=t+r.height*scale;
                    Point(l,t,r.x,r.y+r.height);Point(right,t,r.x+r.width,r.y+r.height);
                    Point(right,b,r.x+r.width,r.y);Point(l,b,r.x,r.y);
                    mesh.SetNextIndex((ushort)j);mesh.SetNextIndex((ushort)(j+1));mesh.SetNextIndex((ushort)(j+2));
                    mesh.SetNextIndex((ushort)j);mesh.SetNextIndex((ushort)(j+2));mesh.SetNextIndex((ushort)(j+3));
                    j+=4;
                }
                x+=m.horizontalAdvance*scale;
            }
        }
    }
}
