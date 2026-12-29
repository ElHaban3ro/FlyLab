using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyLab
{
    internal static class Controls
    {
        internal static bool Editorial;
        internal static EditorialType Typefaces;
        internal static Color ColorOf(string s)
        {
            if(Editorial)s=s switch {
                "233344"=>"191919","2b3c51" or "253548"=>"252525","304459"=>"383838",
                "344859"=>"151515","607b91"=>"b4b4b4","52697e"=>"858585",
                "75542b"=>"443c28","65d7d6"=>"d7d7d7","0b1521"=>"000000",
                "a5f8ff" or "a1e7f8" or "eff5fc" or "e2edf5" or "98d8f4"=>"ffffff",
                "93a8bf" or "a1b6cb" or "b7cbe0" or "cedde6"=>"b1b1b1",
                "ffbf58" or "ffb95b" or "ffc05b" or "ffcb70"=>"f6d394",
                "59e2bd"=>"9ce3cd","ff8298"=>"ffa0af","bcadff"=>"d7caf6","ff9e74"=>"ffbe96",
                "7589a0"=>"828282","cee4f4" or "e2f7ff" or "dce6f5" or "e8f6ff"=>"ececec",
                _=>s
            };
            ColorUtility.TryParseHtmlString("#"+s,out var c);return c;
        }
        internal static T AddTo<T>(this T control, VisualElement parent, string classes="") where T:VisualElement
        {
            foreach(string x in classes.Split(' ')) if(x.Length>0)control.AddToClassList(x);
            if(control is TextElement t)Typefaces?.Apply(t);
            parent?.Add(control);return control;
        }
        internal static VisualElement Box(VisualElement parent,string cls="") => new VisualElement().AddTo(parent,cls);
        internal static Label Text(VisualElement parent,string value,string cls="")
        {
            var t=new Label(value).AddTo(parent,cls);
            t.pickingMode=PickingMode.Ignore;
            return t;
        }
        internal static Button ActionButton(VisualElement parent,string label,Action action,string classes="button-border")
        {
            var b=new Button(action){text=label};
            return b.AddTo(parent,classes);
        }
        internal static void Visible(this VisualElement item,bool show)=>item.style.display=show?DisplayStyle.Flex:DisplayStyle.None;
        internal static void Space(VisualElement parent)=>Box(parent,"space");
        internal static void Gap(VisualElement parent,float height)
        {
            var g=Box(parent);g.style.height=height;g.style.flexShrink=0;
        }
        internal static void Width(this VisualElement item,float width)
        {
            item.style.width=width;item.style.flexShrink=0;
        }
        internal static void Full(this VisualElement el)
        {
            el.style.position=Position.Absolute;el.style.left=0;el.style.top=0;el.style.bottom=0;el.style.right=0;
        }
    }

    internal class Glyph:VisualElement
    {
        string glyph;
        internal Glyph(string type,int size=20)
        {
            glyph=type;pickingMode=PickingMode.Ignore;
            style.width=size;style.height=size;style.flexShrink=0;
            generateVisualContent+=Draw;
        }
        public void Set(string type){if(glyph==type)return;glyph=type;MarkDirtyRepaint();}
        void Draw(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D;
            float scale=contentRect.width/24f;
            Vector2 At(float x,float y)=>new Vector2(x,y)*scale;
            p.strokeColor=p.fillColor=resolvedStyle.color;
            p.lineJoin=LineJoin.Round;p.lineCap=LineCap.Round;p.lineWidth=1.65f*scale;
            void Path(params float[] v)
            {
                p.BeginPath();p.MoveTo(At(v[0],v[1]));
                for(int i=2;i<v.Length;i+=2)p.LineTo(At(v[i],v[i+1]));p.Stroke();
            }
            void Circle(float x,float y,float r,bool fill=false){
                p.BeginPath();p.Arc(At(x,y),scale*r,Angle.Degrees(0),Angle.Degrees(360));
                if(fill)p.Fill();else p.Stroke();
            }
            switch(glyph)
            {
                case "edition":
                    Circle(12,12,8.5f);
                    p.BeginPath();p.Arc(At(12,12),8.5f*scale,Angle.Degrees(90),Angle.Degrees(270));p.ClosePath();p.Fill();break;
                case "presentation":
                    Path(2,5,22,5,22,18,2,18,2,5);Path(8,21,16,21);
                    p.BeginPath();p.MoveTo(At(10,8));p.LineTo(At(15.5f,11.5f));p.LineTo(At(10,15));p.ClosePath();p.Fill();break;
                case "fly":
                    p.lineWidth=1.25f*scale;
                    Circle(12,4,2,true);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        p.BeginPath();p.MoveTo(At(12,8));
                        p.BezierCurveTo(At(12+sign*7,5),At(12+sign*13,13),At(12+sign*9,16));
                        p.BezierCurveTo(At(12+sign*5,17),At(12+sign*3,13),At(12,8));p.ClosePath();p.Stroke();
                        Path(12,8,12+sign*8,14);
                        Path(12,7,12+sign*5,4,12+sign*6,2);
                        Path(12,13,12+sign*4,17,12+sign*5,21);
                    }
                    p.lineWidth=3*scale;Path(12,8,12,17);break;
                case "play":
                    p.BeginPath();p.MoveTo(At(7,4));p.LineTo(At(20,12));p.LineTo(At(7,20));p.ClosePath();p.Fill();break;
                case "pause":p.lineWidth=3*scale;Path(8,5,8,19);Path(16,5,16,19);break;
                case "restart":
                    p.BeginPath();p.Arc(At(12,12),8*scale,Angle.Degrees(-146),Angle.Degrees(142));p.Stroke();
                    Path(4,3,4,8,9,8);break;
                case "expand":Path(4,9,4,4,9,4);Path(15,4,20,4,20,9);Path(20,15,20,20,15,20);Path(9,20,4,20,4,15);break;
                case "shrink":Path(9,4,9,9,4,9);Path(15,4,15,9,20,9);Path(20,15,15,15,15,20);Path(4,15,9,15,9,20);break;
                case "target":Circle(12,12,7);Circle(12,12,2,true);Path(12,2,12,5);Path(12,19,12,22);Path(2,12,5,12);Path(19,12,22,12);break;
                case "search":Circle(10,10,6.5f);Path(15,15,21,21);break;
                case "eye":
                    p.BeginPath();p.MoveTo(At(1.5f,12));p.BezierCurveTo(At(7,2),At(17,2),At(22.5f,12));
                    p.BezierCurveTo(At(17,22),At(7,22),At(1.5f,12));p.ClosePath();p.Stroke();Circle(12,12,3.4f);break;
                case "aperture":
                    Circle(12,12,9.6f);
                    for(int j=0;j<6;j++)
                    {
                        float a=j*Mathf.PI/3;
                        Path(12+9.5f*Mathf.Cos(a),12+9.5f*Mathf.Sin(a),
                            12+4.1f*Mathf.Cos(a+1.63f),12+4.1f*Mathf.Sin(a+1.63f));
                    }
                    break;
                case "close":Path(5,5,19,19);Path(5,19,19,5);break;
                case "arrow":Path(9,5,16,12,9,19);break;
                case "export":Path(12,3,12,15);Path(7,10,12,15,17,10);Path(4,15,4,20,20,20,20,15);break;
                case "next":Path(18,5,18,19);Path(6,5,14,12,6,19,6,5);break;
                case "help":Circle(12,12,9);Circle(12,16.5f,1,true);p.BeginPath();p.MoveTo(At(9,9));p.BezierCurveTo(At(9,4.5f),At(17,6),At(14,10.5f));p.LineTo(At(12,12.5f));p.LineTo(At(12,13.3f));p.Stroke();break;
                case "tune":Path(3,7,7,7);Circle(10,7,2.6f);Path(13,7,21,7);Path(3,17,12,17);Circle(15,17,2.6f);Path(18,17,21,17);break;
                case "copy":Path(6,15,3,15,3,3,15,3,15,6);Path(9,9,21,9,21,21,9,21,9,9);break;
                case "focus":Path(2,7,2,3,7,3);Path(17,3,22,3,22,7);Path(2,17,2,21,7,21);Path(17,21,22,21,22,17);Circle(12,12,4);break;
                case "activity":Path(2,13,6,13,9,4,13,21,17,9,19,13,22,13);break;
                case "dish":Circle(12,12,9);Circle(9,8,1.5f,true);Circle(15,11,1.5f,true);Circle(10,15,1.5f,true);break;
                case "scent":Circle(12,12,9.3f);Circle(12,12,5.4f);Circle(12,12,1.6f,true);break;
            }
        }
    }
}
