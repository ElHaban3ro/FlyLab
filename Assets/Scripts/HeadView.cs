using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace FlyLab
{
    // The geometry is projected twice with the specimen lens. A high-resolution
    // crop lets even a small head retain fine 3D branches. Only the original
    // head and eye fragments sample it, so the thorax, limbs and tool occlude it.
    internal sealed class HeadView : IDisposable
    {
        [Serializable] sealed class Registration { public float[] matrix=Array.Empty<float>(); }
        internal const int Resolution=896;
        readonly Renderer[] shell;
        readonly Matrix4x4 fit;
        readonly Camera lens;
        readonly AnatomicalView map;
        readonly Brain brain;
        readonly Atlas atlas;
        readonly Material paint;
        readonly CommandBuffer cmd=new(){name="FlyLab · Anatomía de la cabeza"};
        readonly MaterialPropertyBlock props=new();
        readonly HashSet<int> included=new();
        readonly RenderTexture structure,activity;
        readonly ComputeBuffer sample;
        readonly ComputeBuffer glints=new(Brain.N,16);
        readonly Vector4[] flashes=new Vector4[Brain.N];
        Matrix4x4 previous;
        bool visible;
        (int time,int count,int neuron,int seed,bool restricted,bool editorial) last;
        (int,int,int,int,bool,bool) FrameKey=>(map.DisplayTime,brain.Total,map.Neuron,brain.Seed,brain.Restricted,Controls.Editorial);
        internal bool NeedsFrame(bool on)=>on!=visible || on && (!FrameKey.Equals(last) ||
            !structure.IsCreated() || !activity.IsCreated());
        internal int RenderedTime=>last.time;
        internal int RecentCount {get;private set;}
        internal int RecentSomas {get;private set;}
        internal int Projections {get;private set;}
        internal Vector3 Position(Vector3 microns)=>shell[0].localToWorldMatrix.MultiplyPoint3x4(fit.MultiplyPoint3x4(microns));

        static RenderTexture Layer(string name)
        {
            var rt=new RenderTexture(Resolution,Resolution,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {
                name=name,useMipMap=true,autoGenerateMips=false,
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
            };
            if(!rt.Create())throw new InvalidOperationException("No se pudo crear "+name);
            return rt;
        }
        public HeadView(Lab lab)
        {
            map=lab.view;brain=lab.brain;atlas=lab.atlas;lens=lab.stage.lens;
            var registrations=JsonUtility.FromJson<Registration>(Resources.Load<TextAsset>("HeadRegistration").text);
            if(registrations.matrix?.Length!=12)throw new FormatException("Registro espacial incompleto");
            fit=Matrix4x4.identity;
            for(int i=0;i<12;i++)fit[i/4,i%4]=registrations.matrix[i];
            var names=new[]{"Head","LEye","REye","Sedas de la cutícula","LPedicel","RPedicel","LFuniculus","RFuniculus","LArista","RArista"};
            shell=new Renderer[names.Length];
            for(int i=0;i<shell.Length;i++)shell[i]=GameObject.Find(names[i]).GetComponent<Renderer>();
            paint=new Material(Resources.Load<Shader>("Shaders/Cranial"));
            structure=Layer("FAFB · estructura");
            activity=Layer("FAFB · disparos");
            // A repeatable, stimulus-independent sample for fine background
            // texture. Every segment is an actual SWC child-parent edge.
            var context=new List<Atlas.Fiber>(330000);
            for(int id=157;id<Brain.N;id+=887)
            {
                var tree=atlas.ReadTree(id);
                if(tree!=null)context.AddRange(tree.Fibers);
            }
            sample=AnatomicalView.Pack(context.ToArray());
        }

        // The same projective transform is used for the 3D volume and its
        // surface lookup. Positions stay in specimen space at any orbit or zoom.
        Matrix4x4 Crop(Matrix4x4 registration)
        {
            var view=lens.projectionMatrix*lens.worldToCameraMatrix;
            var p=view*(registration*new Vector4(0,0,0,1));
            float radius=.475f;
            var m=view;
            for(int i=0;i<2;i++)
                m.SetRow(i,(p.w*view.GetRow(i)-p[i]*view.GetRow(3))/(radius*lens.projectionMatrix[i,i]));
            return m;
        }
        void Procedural(int pass, ComputeBuffer data, int vertices, MeshTopology mode, int count)
        {
            props.SetBuffer(pass==1?"_Points":"_Branches",data);
            cmd.DrawProcedural(Matrix4x4.identity,paint,pass,mode,vertices,count,props);
        }
        void DrawStructure()
        {
            cmd.SetRenderTarget(structure);
            cmd.ClearRenderTarget(false,true,Color.clear);
            props.Clear();
            foreach(var region in atlas.Regions)cmd.DrawMesh(region.Mesh,Matrix4x4.identity,paint,0,0);
            Procedural(2,sample,2,MeshTopology.Lines,sample.count/7);
            props.Clear();
            props.SetFloat("_Cloud",1);
            Procedural(1,map.BodyCloud,3,MeshTopology.Triangles,map.BodyCloud.count/3);
            props.SetFloat("_Cloud",0);
            Procedural(1,map.BodyAnchors,3,MeshTopology.Triangles,map.BodyAnchors.count);
            cmd.GenerateMips(structure);
            Projections++;
        }
        void Arbor(int id)
        {
            if(!included.Add(id))return;
            var tree=map.ArborFor(id);
            if(tree==null)return;
            int role=brain.VisualRole(id);
            int kind=role>=4?2:brain.Kind[id];
            bool selected=id==map.Neuron;
            int age=map.DisplayTime-map.LastAt(id);
            float pulse=Mathf.Clamp01(1-age/(kind==0?AnatomicalView.Flash:235f));
            float tail=Mathf.Clamp01(1-age/600f);
            Color neural=new(.20f,.73f,1f);
            Color c=id==brain.Left?new Color(.065f,1,.46f):
                id==brain.Right?new Color(1,.14f,.36f):kind==1?new Color(1,.47f,.04f):neural;
            if(role>=4)c=(Color)AnatomicalView.MotionLight[role-4];
            c=Color.Lerp(neural,c,Mathf.Clamp01(tail*2));
            float energy=kind==1?.00055f:kind==2?.0023f:0;
            energy+=pulse*pulse*(kind==0?.018f:kind==1?.102f:.25f)+tail*(kind==0?.006f:kind==1?.014f:.042f);
            // In Margen a coloured arbor means a recent spike. Selection
            // alone has no optical energy in the head of the animal.
            if(Controls.Editorial)energy*=Mathf.Clamp01(tail*2);
            else if(selected)energy+=.012f;
            float width=(kind==0?1.24f:kind==1?1.47f:1.94f)+(selected?.6f:0)+pulse*.65f;
            props.SetVector("_Ink",new Vector4(c.r,c.g,c.b,energy));
            props.SetFloat("_Width",width);
            Procedural(3,tree,6,MeshTopology.Triangles,tree.count/7);
        }
        void DrawActivity()
        {
            cmd.SetRenderTarget(activity);
            cmd.ClearRenderTarget(false,true,Color.clear);
            included.Clear();props.Clear();RecentCount=0;
            int end=map.DisplayTime+(map.Cursor<0?0:1);
            for(int j=brain.Total-1;j>=brain.FirstInWindow;j--)
            {
                var e=brain.Event(j);
                if(e.Time<end-AnatomicalView.Flash)break;
                if(e.Time>=end || brain.VisualRole(e.Cell)!=0 || e.Cell==map.Neuron)continue;
                Arbor(e.Cell);
            }
            RecentCount=included.Count;
            foreach(int id in brain.Circuit)if(brain.Embodied || brain.Kind[id]!=0)Arbor(id);
            Arbor(map.Neuron);
            // A short afterglow at the measured soma/anchor of each recent
            // spike matches the anatomical view even outside the GRN circuit.
            RecentSomas=0;
            foreach(int id in brain.Touched)
            {
                int age=map.DisplayTime-map.LastAt(id);
                if(age<0 || age>=235 || atlas.Cells[id].Flag==0 || brain.VisualRole(id)!=0)continue;
                Vector3 p=atlas.Cells[id].Point;
                float f=1-age/235f;
                flashes[RecentSomas++]=new Vector4(p.x,p.y,p.z,f*f);
            }
            if(RecentSomas>0)
            {
                props.Clear();
                glints.SetData(flashes,0,0,RecentSomas);
                props.SetFloat("_Cloud",-1);
                Procedural(1,glints,3,MeshTopology.Triangles,RecentSomas);
            }
            cmd.GenerateMips(activity);
        }
        public void Draw(bool on)
        {
            if(!on)
            {
                if(visible)foreach(var r in shell)r.SetPropertyBlock(null);
                visible=false;
                return;
            }
            var registration=shell[0].localToWorldMatrix*fit;
            var crop=Crop(registration);
            var projection=crop*registration;
            bool project=!visible || !previous.Equals(projection) || !structure.IsCreated();
            if(project || NeedsFrame(true))
            {
                if(!structure.IsCreated())structure.Create();
                if(!activity.IsCreated())activity.Create();
                paint.SetMatrix("_BrainToClip",projection);
                var front=-lens.transform.forward;
                paint.SetVector("_FromLens",registration.transpose.MultiplyVector(front).normalized);
                paint.SetFloat("_Pixel",2f/Resolution);
                paint.SetFloat("_Oblique",Mathf.Abs(Vector3.Dot(front,shell[0].transform.forward)));
                cmd.Clear();
                if(project)DrawStructure();
                DrawActivity();
                Graphics.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                map.TrimArbors(included);
                previous=projection;
                last=FrameKey;
            }
            if(project)
            {
                props.Clear();
                props.SetMatrix("_HeadUV",crop);
                props.SetTexture("_Structure",structure);props.SetTexture("_Activity",activity);
                props.SetFloat("_Window",1);
                for(int i=0;i<shell.Length;i++)
                {
                    props.SetFloat("_Peripheral",i<3?0:1);
                    shell[i].SetPropertyBlock(props);
                }
            }
            visible=true;
        }
        public void Dispose()
        {
            foreach(var r in shell)if(r)r.SetPropertyBlock(null);
            cmd.Release();sample.Release();glints.Release();Object.Destroy(paint);
            structure.Release();activity.Release();
            Object.Destroy(structure);Object.Destroy(activity);
        }
    }
}
