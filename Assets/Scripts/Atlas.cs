using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;

namespace FlyLab
{
    internal sealed class Atlas : IDisposable
    {
        internal struct Cell
        {
            public Vector3 Point;
            public byte Flag; // 2 soma, 1 annotated anchor, 0 unannotated
            public string Group, Class, Subclass, Type, Side, Transmitter;
        }
        internal struct Fiber
        {
            public Vector3 A, B;
            public float Index;
            public Fiber(Vector3 a,Vector3 b,int id) { A=a; B=b; Index=id; }
        }
        internal struct Synapse
        {
            public uint Id;
            public Vector3Int Pre,Post;
            public string Region;
            public static Vector3 World(Vector3 nm)=>new Vector3(nm.x*.001f-524,255-nm.y*.001f,nm.z*.001f-139);
        }
        internal class Tree
        {
            public Bounds Bounds;
            public Fiber[] Fibers;
            public Vector3 Start;
        }
        internal struct Region
        {
            public string Name;
            public Mesh Mesh;
        }
        struct Address { public int File, Offset, Count; }

        static string InputPath(string file)=>Path.Combine(Application.streamingAssetsPath,file);
        static BinaryReader Reader(string file)=>new BinaryReader(File.OpenRead(InputPath(file)));
        static bool HasFile(string file)=>File.Exists(InputPath(file));
        static string Text(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        public readonly Cell[] Cells = new Cell[Brain.N];
        public readonly List<Region> Regions = new();
        public readonly List<Vector4> Anchors=new(Brain.N);
        public readonly Vector4[] Cloud;
        readonly Brain brain;
        readonly Address[] index = new Address[Brain.N];
        readonly Dictionary<int,BinaryReader> files = new();
        readonly Dictionary<int,Tree> recent = new();
        readonly Queue<int> order = new();
        long pointsStart;
        readonly BinaryReader sites,terminals;
        readonly string[] codes;
        public int Skeletons {get; private set;}
        public bool HasSynapses=>sites!=null;
        public string Label(int i)
        {
            var c=Cells[i];
            if(i==brain.Left) return "MN9 izquierda";
            if(i==brain.Right) return "MN9 derecha";
            if(brain.Embodied)
            {
                if(c.Type=="DNg97")return "oDN1 · DNg97";
                if(c.Type=="DNg62")return "aDN1 · DNg62";
                if(c.Type=="DNp09")return "P9 · DNp09";
                if(c.Type=="AN_multi_63")return "TLA · AN_multi_63";
            }
            string type=c.Type.Length>0 ? c.Type : c.Class.Length>0 ? c.Class : c.Group;
            if(type.Length==0)type="Sin clasificar";
            return brain.Kind[i]==1?"GRN · "+type:type;
        }
        public Atlas(Brain model)
        {
            brain=model;
            foreach(string f in new[]{"trees.fw","cells.fw","regions.fw","cloud.fw","sites.fw","terminals.fw",
                                     "arbors-0.fw","arbors-1.fw","arbors-2.fw","arbors-3.fw"})
                if(!HasFile(f))throw new InvalidDataException("Falta "+f+" del atlas de FlyWire. Revisa Science/prepare.py.");
            using(var r=Reader("cells.fw"))
            {
                if(r.ReadInt32()!=0x32305746 || r.ReadInt32()!=Brain.N)
                    throw new InvalidDataException("Atlas incompatible con el conectoma");
                var vocab=new string[r.ReadInt32()];
                for(int i=0;i<vocab.Length;i++)vocab[i]=Text(r);
                for(int i=0;i<Brain.N;i++)
                {
                    if(r.ReadInt64()!=model.Roots[i])throw new InvalidDataException("ID de FlyWire sin correspondencia");
                    var c=new Cell
                    {
                        Point=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()), Flag=r.ReadByte(),
                        Group=vocab[r.ReadUInt16()], Class=vocab[r.ReadUInt16()], Subclass=vocab[r.ReadUInt16()],
                        Type=vocab[r.ReadUInt16()], Side=vocab[r.ReadUInt16()], Transmitter=vocab[r.ReadUInt16()]
                    };
                    Cells[i]=c;
                    if(c.Flag!=0) Anchors.Add(new Vector4(c.Point.x,c.Point.y,c.Point.z,i));
                }
            }
            using(var r=Reader("regions.fw"))
            {
                if(r.ReadInt32()!=0x33305746)throw new InvalidDataException("Regiones no válidas");
                int count=r.ReadInt32();
                for(int n=0;n<count;n++)
                {
                    string id=Text(r);
                    var v=new Vector3[r.ReadInt32()];
                    var t=new int[r.ReadInt32()];
                    for(int j=0;j<v.Length;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    for(int j=0;j<t.Length;j++)t[j]=r.ReadInt32();
                    var m=new Mesh{name=id,vertices=v,triangles=t};
                    m.RecalculateNormals();
                    Regions.Add(new Region{Name=id,Mesh=m});
                }
            }
            {
                using var r=Reader("trees.fw");
                if(r.ReadInt32()!=0x35305746 || r.ReadInt32()!=Brain.N)
                    throw new InvalidDataException("Índice de morfologías incompatible");
                for(int i=0;i<Brain.N;i++)
                {
                    if(r.ReadInt64()!=model.Roots[i])throw new InvalidDataException("Error de registro de esqueletos");
                    index[i]=new Address{File=r.ReadInt32(),Offset=r.ReadInt32(),Count=r.ReadInt32()};
                    if(index[i].Count>0) Skeletons++;
                }
                using var q=Reader("cloud.fw");
                if(Skeletons!=Brain.N)throw new InvalidDataException("Faltan morfologías del modelo");
                Cloud=new Vector4[q.ReadInt32()];
                for(int i=0;i<Cloud.Length;i++)Cloud[i]=new Vector4(q.ReadSingle(),q.ReadSingle(),q.ReadSingle(),q.ReadSingle());
            }
            {
                sites=Reader("sites.fw");
                if(sites.ReadInt32()!=0x34305746 || sites.ReadInt32()!=15091983)throw new InvalidDataException("Índice de sinapsis incompatible");
                int count=sites.ReadInt32();
                terminals=Reader("terminals.fw");
                if(count!=54492922 || terminals.ReadInt32()!=0x36305746 || terminals.ReadInt32()!=count ||
                    terminals.BaseStream.Length!=8+8L*count)
                    throw new InvalidDataException("Índice de terminales sinápticos incompatible");
                codes=new string[sites.ReadInt32()];
                for(int i=0;i<codes.Length;i++)codes[i]=Text(sites);
                pointsStart=sites.BaseStream.Position;
                if(sites.BaseStream.Length!=pointsStart+4L*15091984+8L*count)
                    throw new InvalidDataException("Faltan posiciones de sinapsis");
            }
        }
        public Vector4[] ContactPoints(int edge,out string neuropil,out Synapse[] detail)
        {
            neuropil="";detail=Array.Empty<Synapse>();
            if(sites==null||edge<0||edge>=15091983)return Array.Empty<Vector4>();
            sites.BaseStream.Position=pointsStart+4L*edge;
            int first=sites.ReadInt32(),end=sites.ReadInt32();
            sites.BaseStream.Position=pointsStart+4L*15091984+8L*first;
            terminals.BaseStream.Position=8+8L*first;
            var points=new Vector4[end-first];
            detail=new Synapse[points.Length];
            var frequencies=new int[codes.Length];int top=0;
            for(int i=0;i<points.Length;i++)
            {
                ulong packed=sites.ReadUInt64();
                int code=(int)(packed>>51);
                if(++frequencies[code]>frequencies[top])top=code;
                ulong ends=terminals.ReadUInt64();
                var center=new Vector3Int((int)(packed&524287)*2,(int)((packed>>19)&262143)*2,(int)((packed>>37)&16383)*20);
                var half=new Vector3Int(((int)((ends>>32)&4095)-2048)*2,((int)((ends>>44)&4095)-2048)*2,((int)(ends>>56)-128)*20);
                detail[i]=new Synapse{Id=(uint)ends,Pre=center-half,Post=center+half,Region=codes[code]};
                points[i]=Synapse.World(center);
            }
            if(points.Length>0)neuropil=codes[top];
            return points;
        }
        public Tree ReadTree(int neuron)
        {
            if(recent.TryGetValue(neuron,out Tree hit))return hit;
            Address slot=index[neuron];
            if(slot.Count==0)return null;
            if(!files.TryGetValue(slot.File,out var r))files[slot.File]=r=Reader($"arbors-{slot.File}.fw");
            r.BaseStream.Position=slot.Offset;
            var bytes=r.ReadBytes(checked(slot.Count*10));
            var points=new Vector3[slot.Count];
            var tree=new Tree();
            for(int k=0;k<slot.Count;k++)
            {
                int j=k*10;
                var pos=new Vector3(BitConverter.ToUInt16(bytes,j)*.016f-524,255-BitConverter.ToUInt16(bytes,j+2)*.016f,BitConverter.ToUInt16(bytes,j+4)*.016f-139);
                points[k]=pos;
                if(k==0)tree.Bounds=new Bounds(pos,Vector3.zero);
                else tree.Bounds.Encapsulate(pos);
            }
            var segments=new Fiber[Math.Max(0,points.Length-1)];
            int count=0;
            for(int k=0;k<slot.Count;k++)
            {
                int parent=BitConverter.ToInt32(bytes,k*10+6);
                if(parent<0){tree.Start=points[k];continue;}
                segments[count++]=new Fiber(points[parent],points[k],neuron);
            }
            if(count!=segments.Length)Array.Resize(ref segments,count);
            tree.Fibers=segments;
            // A bounded cache avoids reading the same active cells from disk.
            if(order.Count>=640)recent.Remove(order.Dequeue());
            order.Enqueue(neuron);
            return recent[neuron]=tree;
        }
        public bool HasTree(int id)=>index[id].Count>0;
        public void Export(string dir,AnatomicalView view)
        {
            static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
            static string Time(int tick)=>(tick*.1).ToString("F1",CultureInfo.InvariantCulture);
            static string XYZ(Vector3 p)=>FormattableString.Invariant($"{p.x+524:F3},{255-p.y:F3},{p.z+139:F3}");
            using(var cells=new StreamWriter(Path.Combine(dir,"active.csv")))
            {
                cells.WriteLine("root_id,cell_type,cell_class,cell_sub_class,side,top_nt,stimulated_input,spikes,spikes_last_s,first_ms,last_ms");
                foreach(int n in brain.Touched)
                {
                    var c=Cells[n];
                    cells.WriteLine($"{brain.Roots[n]},{Quote(c.Type)},{Quote(c.Class)},{Quote(c.Subclass)},{Quote(c.Side)},{Quote(c.Transmitter)},{(brain.Kind[n]==1?1:0)},{brain.Totals[n]},{brain.Window[n]},{Time(brain.First[n])},{Time(brain.Last[n])}");
                }
            }
            if(view.Mode!=2)return;
            using(var swc=new StreamWriter(Path.Combine(dir,"segments.csv")))
            {
                swc.WriteLine("root_id,parent_x_um,parent_y_um,parent_z_um,child_x_um,child_y_um,child_z_um");
                foreach(int n in new[]{view.Neuron,view.Peer})
                {
                    if(n<0 || !HasTree(n))continue;
                    foreach(var f in ReadTree(n).Fibers)
                        swc.WriteLine($"{brain.Roots[n]},{XYZ(f.A)},{XYZ(f.B)}");
                }
            }
            using(var pairs=new StreamWriter(Path.Combine(dir,"partners.csv")))
            {
                pairs.WriteLine("pre_root_id,post_root_id,signed_synapse_count,selected_pair");
                foreach(bool inputs in new[]{true,false})
                foreach(var p in brain.Connections(view.Neuron,inputs))
                {
                    long a=brain.Roots[inputs?p.cell:view.Neuron],b=brain.Roots[inputs?view.Neuron:p.cell];
                    pairs.WriteLine($"{a},{b},{p.signedWeight},{(p.row==view.Edge?1:0)}");
                }
            }
            if(view.Peer<0 || !HasSynapses)return;
            long src=brain.Roots[view.Incoming?view.Peer:view.Neuron];
            long dst=brain.Roots[view.Incoming?view.Neuron:view.Peer];
            using var writer=new StreamWriter(Path.Combine(dir,"contacts.csv"));
            writer.WriteLine("synapse_id,pre_root_id,post_root_id,pre_x_nm,pre_y_nm,pre_z_nm,post_x_nm,post_y_nm,post_z_nm,mid_x_um,mid_y_um,mid_z_um,neuropil");
            foreach(var s in view.Synapses)
                writer.WriteLine($"{s.Id},{src},{dst},{s.Pre.x},{s.Pre.y},{s.Pre.z},{s.Post.x},{s.Post.y},{s.Post.z},{XYZ(Synapse.World((s.Pre+s.Post)/2))},{Quote(s.Region)}");
        }
        public void Dispose()
        {
            foreach(var entry in files.Values)entry.Dispose();
            sites?.Dispose();
            terminals?.Dispose();
            foreach(var region in Regions)UnityEngine.Object.Destroy(region.Mesh);
        }
    }
}
