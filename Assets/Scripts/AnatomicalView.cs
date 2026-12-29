using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyLab
{
    // All world-space lengths in this camera are micrometres. The render
    // buffers never participate in neural integration or connection lookup.
    [RequireComponent(typeof(Camera))]
    public class AnatomicalView : MonoBehaviour
    {
        Camera lens;
        Brain network;
        Atlas atlas;
        Material neuropil, dots, arbor, activeSet;
        ComputeBuffer points, cloud, types, last, fibers, selected, contacts, spot, terminalA, terminalB;
        Vector4[] locations=Array.Empty<Vector4>();
        internal Atlas.Synapse[] Synapses=Array.Empty<Atlas.Synapse>();
        public int Site {get;private set;}=-1;
        public string SiteInfo
        {
            get
            {
                if(Site<0)return "";
                var p=locations[Site];
                var site=Synapses[Site];
                return $"{site.Region}   ·   ID {site.Id}    /   {p.x+524:0.000} / {255-p.y:0.000} / {p.z+139:0.000} µm";
            }
        }
        // For a circuit frame, read ALL non-target arbors that fired in the
        // preceding 2 ms. A capped GPU cache only affects I/O, never inclusion.
        internal const int Flash=20;
        const int MaxGpuSegments=6000000;
        int renderedAt=-1;
        bool dirty=true;
        float nextMap;
        public int DrawnSegments {get;private set;}
        readonly Dictionary<int,ComputeBuffer> recent=new();
        readonly Queue<int> uploadOrder=new();
        readonly HashSet<int> flashes=new();
        // Saturated variants of the chart ink for additive light. Order
        // matches VisualRole from 4 up. MN9 and GRNs keep the assay palette.
        internal static readonly Vector4[] MotionLight={
            new(.22f,.85f,1f,1),new(.09f,1f,.64f,1),new(1,.19f,.46f,1),
            new(1,.53f,.07f,1),new(.69f,.38f,1,1),new(1,.32f,.13f,1),new(1,.64f,.23f,1)
        };
        readonly List<int> drawOrder=new(1024);
        int resident;
        bool showActive=true;
        public bool ShowActive
        {
            get=>showActive;
            set { if(value!=showActive){showActive=value;dirty=true;} }
        }
        public int ExtraTrees=>flashes.Count;
        public int Cursor {get; private set;}=-1;
        internal int DisplayTime=>Cursor<0?network.Tick:Cursor;
        internal ComputeBuffer BodyAnchors=>points;
        internal ComputeBuffer BodyCloud=>cloud;
        readonly int[] past=new int[Brain.N];
        public int LastAt(int cell)=>(Cursor<0?network.Last:past)[cell];
        Bounds siteBounds;
        int lines,contactCount;
        Atlas.Fiber[] visible=Array.Empty<Atlas.Fiber>();
        public int Mode {get; private set;}
        internal bool Presenting {get;set;}
        public int Neuron {get; private set;}
        public int Peer {get;private set;}=-1;
        public int Edge {get;private set;}=-1;
        public bool Incoming {get;private set;}
        public int Sites=>contactCount;
        public string Neuropil {get; private set;}="";
        bool showRegions=true;
        public bool ShowRegions
        {
            get=>showRegions;
            set { if(value!=showRegions){showRegions=value;dirty=true;} }
        }
        public float Size=>lens.orthographicSize*2;
        public float Angle {get;private set;}
        public float Tilt {get;private set;}
        public float PixelScale=1;
        Vector3 center;
        readonly Vector4[] marker=new Vector4[1];
        public Camera Lens=>lens;

        static ComputeBuffer Buffer<T>(T[] data,int stride) where T:struct
        {
            if(data==null || data.Length==0)return null;
            var result=new ComputeBuffer(data.Length,stride);
            result.SetData(data);return result;
        }
        internal void Init(Brain brain,Atlas info)
        {
            network=brain;atlas=info;
            lens=GetComponent<Camera>();
            lens.orthographic=true;lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color32(9,16,26,255);lens.cullingMask=0;
            lens.nearClipPlane=.1f;lens.farClipPlane=2600;lens.allowHDR=false;
            neuropil=new Material(Resources.Load<Shader>("Shaders/Neuropil"));
            dots=new Material(Resources.Load<Shader>("Shaders/AtlasPoints"));
            arbor=new Material(Resources.Load<Shader>("Shaders/Arbor"));
            activeSet=new Material(Resources.Load<Shader>("Shaders/Population"));
            points=Buffer(info.Anchors.ToArray(),16);
            cloud=Buffer(atlas.Cloud,16);
            int[] coloring=Array.ConvertAll(brain.Kind,b=>(int)b);
            coloring[brain.Right]=3;
            types=Buffer(coloring,4);last=Buffer(brain.Last,4);
            selected=Buffer(marker,16);
            spot=Buffer(marker,16);
            terminalA=Buffer(marker,16);terminalB=Buffer(marker,16);
            dots.SetBuffer("_Last",last);dots.SetBuffer("_Type",types);
            arbor.SetBuffer("_Last",last);arbor.SetBuffer("_Type",types);
            activeSet.SetBuffer("_Type",types);activeSet.SetBuffer("_Last",last);
            dots.SetVectorArray("_FlyMotion",MotionLight);
            arbor.SetVectorArray("_FlyMotion",MotionLight);
            activeSet.SetVectorArray("_FlyMotion",MotionLight);
            Select(brain.Left,0);
        }
        public void Select(int id,int mode,int peer=-1,int edge=-1,bool incoming=false)
        {
            Neuron=id;Peer=peer;Mode=mode;Edge=edge;Incoming=incoming;
            Site=-1;locations=Array.Empty<Vector4>();Synapses=Array.Empty<Atlas.Synapse>();
            contacts?.Release();contacts=null;contactCount=0;Neuropil="";
            if(peer>=0)
            {
                var data=atlas.ContactPoints(edge,out var np,out Synapses);
                locations=data;
                Neuropil=np;contacts=Buffer(data,16);contactCount=data.Length;
                if(contactCount>0)
                {
                    siteBounds=new Bounds(data[0],Vector3.zero);
                    foreach(Vector4 p in data)siteBounds.Encapsulate(p);
                }
            }
            RefreshFibers();
            Home();
        }
        public void PickCell(int neuron)
        {
            dirty=true;
            Neuron=neuron;
            RefreshFibers();
        }
        public void FocusContacts()
        {
            if(contactCount==0)return;
            if(Site>=0)
            {
                center=locations[Site];
                Fit(4,3.25f);Aim();return;
            }
            center=siteBounds.center;Tilt=Angle=0;
            Fit(Mathf.Max(7,siteBounds.size.x)*1.35f,Mathf.Max(7,siteBounds.size.y)*1.45f);
            Aim();
        }
        public bool PickSite(Vector2 uv,float height)
        {
            if(contactCount==0)return false;
            float best=81;
            int id=-1;
            for(int j=0;j<locations.Length;j++)
            {
                var q=lens.WorldToViewportPoint(locations[j]);
                float dx=(q.x-uv.x)*height*lens.aspect,dy=(1-q.y-uv.y)*height;
                float d=dx*dx+dy*dy;
                if(d<best){id=j;best=d;}
            }
            if(id<0)return false;
            Site=id;
            dirty=true;
            spot.SetData(locations,Site,0,1);
            var syn=Synapses[Site];
            terminalA.SetData(new Vector4[]{Atlas.Synapse.World(Incoming?syn.Post:syn.Pre)});
            terminalB.SetData(new Vector4[]{Atlas.Synapse.World(Incoming?syn.Pre:syn.Post)});
            return true;
        }
        internal Vector3 Contact(int index)=>locations[index];
        public void InspectTime(int tick)
        {
            dirty=true;
            if(tick<0){Cursor=-1;return;}
            // Only the anatomical display rewinds. Simulation state, spikes
            // and the voltage probe are untouched.
            Cursor=Mathf.Clamp(tick,Mathf.Max(0,network.Tick-Brain.Second),Mathf.Max(0,network.Tick-1));
            Array.Fill(past,-100000);
            for(int j=network.FirstInWindow;j<network.Total;j++)
            {
                var e=network.Event(j);
                if(e.Time>Cursor)break;
                past[e.Cell]=e.Time;
            }
        }
        internal static ComputeBuffer Pack(Atlas.Fiber[] data)
        {
            // Flat floats avoid float3 padding differences on Metal.
            var flat=new float[data.Length*7];
            for(int i=0;i<data.Length;i++)
            {
                var e=data[i];int j=i*7;
                flat[j]=e.A.x;flat[j+1]=e.A.y;flat[j+2]=e.A.z;
                flat[j+3]=e.B.x;flat[j+4]=e.B.y;flat[j+5]=e.B.z;
                flat[j+6]=e.Index;
            }
            return Buffer(flat,4);
        }
        // Both cameras use the same resident FlyWire arbors. The cranial
        // pass and the scientific map run serially on Unity's render thread.
        internal ComputeBuffer ArborFor(int id)
        {
            if(recent.TryGetValue(id,out var gpu))return gpu;
            var tree=atlas.ReadTree(id);
            if(tree==null || tree.Fibers.Length==0)return null;
            gpu=recent[id]=Pack(tree.Fibers);
            resident+=tree.Fibers.Length;
            uploadOrder.Enqueue(id);
            return gpu;
        }
        internal void TrimArbors(HashSet<int> keep)
        {
            int maxAttempts=uploadOrder.Count;
            while(resident>MaxGpuSegments && maxAttempts-->0)
            {
                int old=uploadOrder.Dequeue();
                if(keep.Contains(old)){uploadOrder.Enqueue(old);continue;}
                var gpu=recent[old];resident-=gpu.count/7;
                gpu.Release();recent.Remove(old);
            }
        }
        void ActiveArbors()
        {
            flashes.Clear();
            DrawnSegments=0;
            bool population=Mode==3;
            if(population)
            {
                int start=Mathf.Max(0,network.Tick-Brain.Second);
                foreach(int n in network.Touched)if(LastAt(n)>=start)flashes.Add(n);
                activeSet.SetInt("_Selected",Neuron);
                activeSet.SetInt("_TimeStep",DisplayTime);
                activeSet.SetFloat("_Light",Mathf.Clamp(390/Size,.65f,8));
            }
            else if(Mode!=1 || !ShowActive)return;
            if(!population)for(int j=network.Total-1;j>=network.FirstInWindow;j--)
            {
                var spike=network.Event(j);
                int end=Cursor<0?network.Tick:Cursor+1;
                if(spike.Time<end-Flash)break;
                if(spike.Time>=end || spike.Cell==Neuron || network.VisualRole(spike.Cell)!=0)continue;
                flashes.Add(spike.Cell);
            }
            arbor.SetInt("_View",3);
            drawOrder.Clear();
            if(population)
            {
                // Give the selected arbor and targets the front layer. The
                // density of the neuropil otherwise washes out their colours.
                foreach(int id in flashes)if(network.VisualRole(id)==0 && id!=Neuron)drawOrder.Add(id);
                foreach(int id in flashes)if(network.VisualRole(id)!=0 && id!=Neuron)drawOrder.Add(id);
                if(flashes.Contains(Neuron))drawOrder.Add(Neuron);
            }
            else drawOrder.AddRange(flashes);
            foreach(int id in drawOrder)
            {
                var gpu=ArborFor(id);
                if(gpu==null)continue;
                var paint=population?activeSet:arbor;
                paint.SetBuffer("_Branches",gpu);paint.SetPass(0);
                DrawnSegments+=gpu.count/7;
                Graphics.DrawProceduralNow(population?MeshTopology.Lines:MeshTopology.Triangles,population?2:6,gpu.count/7);
            }
            TrimArbors(flashes);
        }
        internal void RefreshInputs()
        {
            var colors=new int[Brain.N];
            for(int i=0;i<colors.Length;i++)colors[i]=network.VisualRole(i);
            types.SetData(colors);
            RefreshFibers();
        }
        public void RefreshFibers()
        {
            dirty=true;
            var branches=new List<Atlas.Fiber>();
            void Add(int id)
            {
                var tree=atlas.ReadTree(id);
                if(tree!=null)branches.AddRange(tree.Fibers);
            }
            Add(Neuron);
            if(Peer!=-1)Add(Peer);
            if(Mode<2)foreach(int id in network.Circuit)if(id!=Neuron && (network.Embodied || network.Kind[id]!=0))Add(id);
            fibers?.Release();fibers=null;
            visible=branches.ToArray();lines=visible.Length;
            if(lines>0)fibers=Pack(visible);
            var cell=atlas.Cells[Neuron];
            var p=cell.Flag>0?cell.Point:atlas.ReadTree(Neuron)?.Start??Vector3.zero;
            marker[0]=new Vector4(p.x,p.y,p.z,Neuron);selected.SetData(marker);
        }

        public void Home()
        {
            Tilt=Angle=0;
            if(Mode==0){center=new Vector3(0,-3,0);Fit(950,508);}
            else if(Mode==1){center=new Vector3(-18,-76,-48);Fit(297,217);}
            else if(Mode==3){center=Vector3.zero;Fit(560,424);}
            else
            {
                var bounds=atlas.ReadTree(Neuron)?.Bounds??new Bounds(
                    atlas.Cells[Neuron].Flag!=0 ? atlas.Cells[Neuron].Point : Vector3.zero,Vector3.one*75);
                if(Peer>=0 && atlas.HasTree(Peer))bounds.Encapsulate(atlas.ReadTree(Peer).Bounds);
                center=bounds.center;
                Fit(Mathf.Max(15,bounds.size.x)*1.22f,Mathf.Max(15,bounds.size.y)*1.29f);
            }
            Aim();
        }
        float fitWidth,fitHeight,fitSpan;
        void Fit(float w,float h)
        {
            fitWidth=w;fitHeight=h;fitSpan=Mathf.Max(h,w/lens.aspect);
            lens.orthographicSize=.5f*fitSpan;
        }
        internal void Resize(float aspect)
        {
            // Entering presentation changes the viewport, not the chosen
            // viewpoint or synaptic site. Keep zoom relative to its own fit.
            float zoom=fitSpan>0?Size/fitSpan:1;
            lens.aspect=aspect;
            if(fitSpan<=0){Home();return;}
            Fit(fitWidth,fitHeight);lens.orthographicSize*=zoom;dirty=true;
        }
        void Aim()
        {
            dirty=true;
            var q=Quaternion.Euler(Tilt,Angle,0);
            lens.transform.SetPositionAndRotation(center+q*Vector3.back*1200,q);
        }
        // A cached texture keeps the full morphology view responsive. Redraw
        // orbit and selection immediately, and the rolling population at 10 Hz.
        internal bool NeedsFrame=>dirty || (DisplayTime!=renderedAt && (Mode!=3 || Time.unscaledTime>=nextMap));
        public void Orbit(Vector2 delta)
        {
            Angle+=delta.x*.4f;Tilt=Mathf.Clamp(Tilt+delta.y*.4f,-89,89);Aim();
        }
        public void Pan(Vector2 delta,float h)
        {
            center+=(-lens.transform.right*delta.x+lens.transform.up*delta.y)*(Size/Mathf.Max(1,h));
            Aim();
        }
        public void Zoom(float factor,Vector2 uv)
        {
            float before=Size;
            lens.orthographicSize=Mathf.Clamp(lens.orthographicSize*factor,.60f,850);
            center+=(lens.transform.right*((uv.x-.5f)*lens.aspect)+lens.transform.up*(.5f-uv.y))*(before-Size);
            Aim();
        }
        public int Pick(Vector2 uv,float height)
        {
            var right=lens.transform.right;var up=lens.transform.up;
            var target=center+Size*(right*((uv.x-.5f)*lens.aspect)+up*(.5f-uv.y));
            float best=Mathf.Pow(10f*Size/height,2);int key=-1;
            void Consider(Vector3 point,int id,float factor)
            {
                Vector3 d=point-target;
                float x=Vector3.Dot(d,right),y=Vector3.Dot(d,up);
                float dist=(x*x+y*y)*factor;
                if(dist<best){key=id;best=dist;}
            }
            if(Mode<2)
                foreach(var a in atlas.Anchors)Consider(a,(int)a.w,network.Kind[(int)a.w]>0?.12f:1);
            if(Mode!=3)foreach(var fiber in visible)Consider(fiber.B,(int)fiber.Index,.23f);
            if(Mode==3 || (Mode==1 && ShowActive))
            {
                var ray=new Ray(target-lens.transform.forward*1200,lens.transform.forward);
                foreach(int id in flashes)
                {
                    var t=atlas.ReadTree(id);
                    var b=t.Bounds;b.Expand(20*Size/height);
                    if(!b.IntersectRay(ray))continue;
                    foreach(var fiber in t.Fibers)Consider(fiber.B,id,.55f);
                }
            }
            return key;
        }
        void Discs(ComputeBuffer buffer,int mode,float alpha)
        {
            if(buffer==null)return;
            dots.SetBuffer("_Points",buffer);dots.SetInt("_PassMode",mode);
            // Opaque centres for physical contacts keep the yellow markers
            // legible when many cyan branches project onto the same pixel.
            dots.SetInt("_Destination",(int)(mode==2 || mode>=4
                ?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
                :UnityEngine.Rendering.BlendMode.OneMinusSrcColor));
            dots.SetFloat("_Strength",alpha);dots.SetPass(0);
            Graphics.DrawProceduralNow(MeshTopology.Triangles,3,mode==1?buffer.count/3:buffer.count);
        }
        void OnPostRender()
        {
            if(network==null||last==null)return;
            dirty=false;renderedAt=DisplayTime;nextMap=Time.unscaledTime+.10f;
            last.SetData(Cursor<0?network.Last:past);
            if(ShowRegions && Mode!=2)
            {
                neuropil.SetFloat("_Density",Mode==0?1.16f:Mode==3?.29f:.56f);neuropil.SetPass(0);
                foreach(var region in atlas.Regions)Graphics.DrawMeshNow(region.Mesh,Matrix4x4.identity);
            }
            int focus=Presenting && Mode==0?-1:Neuron;
            dots.SetInt("_TimeStep",DisplayTime);dots.SetInt("_Selected",focus);
            dots.SetFloat("_Scale",PixelScale);
            dots.SetFloat("_ContactRadius",Mathf.Clamp(1.8f+70/Size,2.3f,6.5f));
            if(Mode<2)
            {
                Discs(cloud,1,Mode==0?1f:.75f);
                Discs(points,0,Mode==0?1f:.78f);
            }
            if(Mode==3)ActiveArbors();
            else if(fibers!=null)
            {
                arbor.SetInt("_Selected",focus);
                arbor.SetInt("_Peer",Peer);arbor.SetInt("_TimeStep",DisplayTime);
                arbor.SetFloat("_Scale",PixelScale);arbor.SetFloat("_Strength",Mode==0?.42f:1);
                ActiveArbors();
                arbor.SetBuffer("_Branches",fibers);
                arbor.SetInt("_View",Mode);
                arbor.SetPass(0);Graphics.DrawProceduralNow(MeshTopology.Triangles,6,lines);
            }
            bool anchor=atlas.Cells[Neuron].Flag>0;
            if(Mode==2 && anchor)Discs(selected,0,1f);
            if(focus>=0 && (anchor||atlas.HasTree(Neuron)) && (Mode!=3 || flashes.Contains(Neuron)))Discs(selected,3,1f);
            Discs(contacts,2,1f);
            if(Site>=0)
            {
                Discs(spot,3,1f);
                if(Size<12){Discs(terminalA,4,1f);Discs(terminalB,5,1f);}
            }
        }
        void OnDestroy()
        {
            foreach(var item in recent.Values)item.Release();
            points?.Release();cloud?.Release();types?.Release();last?.Release();
            fibers?.Release();selected?.Release();contacts?.Release();
            spot?.Release();terminalA?.Release();terminalB?.Release();
            if(dots)Destroy(dots);if(neuropil)Destroy(neuropil);if(arbor)Destroy(arbor);if(activeSet)Destroy(activeSet);
        }
    }
}
