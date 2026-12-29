using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace FlyLab
{
    // The native plug-in is local to this project. It does no I/O after reading
    // the network and returns a contiguous list of spikes for each time slice.
    internal sealed class Brain : IDisposable
    {
        const string Plugin = "FlyBrain";
        [DllImport(Plugin)] internal static extern int fw_claim([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
        [DllImport(Plugin)] internal static extern void fw_release(int fd);
        [DllImport(Plugin)] static extern IntPtr fw_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
        [DllImport(Plugin)] static extern void fw_close(IntPtr brain);
        [DllImport(Plugin)] static extern int fw_inputs(IntPtr brain, uint mask, uint seed);
        [DllImport(Plugin)] static extern int fw_exclude(IntPtr brain, int edge);
        [DllImport(Plugin)] static extern int fw_run(IntPtr brain, int steps, double hz, out IntPtr spikes);
        [DllImport(Plugin)] static extern double fw_voltage(IntPtr brain, int neuron);
        [DllImport(Plugin)] static extern int fw_connections(IntPtr brain, int neuron,
            [Out] int[] dst, [Out] int[] weights, [Out] int[] edges, int limit, int incoming);

        public const int N = 138639, Second = 10000, Receptors = 21;
        public readonly int[] Targets = new int[23];
        public int[] Inputs { get; private set; }
        public int[] Circuit { get; private set; }
        internal bool Embodied {get;private set;}
        // Visual channels do not change the stimulus population or whether
        // a spike counts as the first MN9 event of the experiment.
        int[] motionGroup;
        internal int VisualRole(int id)
        {
            if(id==Right)return 3;
            if(!Embodied || Kind[id]!=0)return Kind[id];
            return motionGroup[id] switch {
                8 or 9=>4, 10 or 12=>5, 11 or 13=>6, 4 or 5=>7,
                14 or 15=>8, 25 or 26=>9, 23 or 24=>10, _=>0
            };
        }
        internal IntPtr Handle=>handle;
        public bool Restricted => Inputs.Length != Receptors;
        uint inputMask = (1u << Receptors) - 1u;
        public readonly long[] Roots = new long[N];
        public readonly int[] Last = new int[N], Window = new int[N];
        public readonly byte[] Kind = new byte[N];
        public readonly int[] Totals = new int[N];
        public readonly int[] First = new int[N];
        public readonly List<int> Touched = new List<int>(1024);

        public readonly struct Spike
        {
            public readonly int Time, Cell;
            public Spike(int time, int cell) { Time = time; Cell = cell; }
        }
        public readonly struct Change
        {
            public readonly int Time, Hz;
            public Change(int time, int hz) { Time = time; Hz = hz; }
        }

        public readonly List<Change> Changes = new List<Change>();
        // Bound RAM usage even when the application runs for several hours.
        const int Capacity = 1 << 21;
        readonly Spike[] history = new Spike[Capacity];
        readonly int[] neighbors = new int[32768], strength = new int[32768], edgeIds = new int[32768];
        IntPtr handle;
        int[] scratch = new int[8192];
        public int Tick { get; private set; }
        public int Total { get; private set; }
        public int FirstInWindow { get; private set; }
        public int Active { get; private set; }
        public int FirstMotor {get; private set;}=-1;
        public int Seed { get; private set; }
        public int FirstEver => Math.Max(0, Total - Capacity);
        public int Left => Targets[22];   // side from flywire_annotations, not example.ipynb
        public int Right => Targets[21];
        public int Stimulus => Changes.Count == 0 ? 0 : Changes[Changes.Count-1].Hz;
        public Spike Event(int k) => history[k & (Capacity-1)];
        public double Voltage(int i) => fw_voltage(handle, i);

        public Brain()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "network.fw");
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (r.ReadUInt32()!=0x31305746 || r.ReadInt32()!=783 || r.ReadInt32()!=N || r.ReadInt32()!=15091983)
                    throw new InvalidDataException("Archivo de conectividad incompatible");
                for (int i=0; i<Targets.Length; i++)
                {
                    Targets[i] = r.ReadInt32();
                    Kind[Targets[i]] = (byte)(i<Receptors ? 1 : 2);
                }
                for (int i=0; i<N; i++) Roots[i]=r.ReadInt64();
            }
            handle=fw_open(path);
            if (handle==IntPtr.Zero) throw new InvalidDataException("Error al abrir el conectoma");
            Inputs=Targets[..Receptors];
            Circuit=Targets;
            Reset(42);
        }
        public void Dispose()
        {
            if(handle!=IntPtr.Zero) fw_close(handle);
            handle=IntPtr.Zero;
        }
        public void SetInputs(Atlas atlas, bool restricted)
        {
            Embodied=false;Circuit=Targets;Array.Clear(Kind,0,N);
            Kind[Right]=Kind[Left]=2;
            var list=new List<int>();
            inputMask=0;
            for(int i=0;i<Receptors;i++)
            {
                int id=Targets[i];
                var c=atlas.Cells[id];
                bool use=!restricted || c.Type=="LB3c" && c.Subclass=="sugar";
                Kind[id]=(byte)(use?1:0);
                if(use){inputMask|=1u<<i;list.Add(id);}
            }
            if(list.Count!=(restricted?10:Receptors))throw new InvalidDataException("Revisar la selección de GRN");
            Inputs=list.ToArray();
        }
        internal void ForagingInputs(int[] sugar,int[] circuit,int[] groups)
        {
            motionGroup=groups;
            Embodied=true;
            Inputs=sugar;Circuit=circuit;
            Array.Clear(Kind,0,N);
            foreach(int i in sugar)Kind[i]=1;
            Kind[Left]=Kind[Right]=2;
        }
        public void Reset(int seed)
        {
            Seed=seed;
            if(fw_inputs(handle,inputMask,(uint)seed)!=1)throw new InvalidDataException("Entradas no válidas");
            Array.Fill(Last,-100000);
            Array.Clear(Window,0,N);
            Array.Clear(Totals,0,N);
            Changes.Clear();
            Touched.Clear();
            FirstMotor=-1;
            Tick=Total=FirstInWindow=Active=0;
        }
        public void Advance(int steps, int rate)
        {
            if(steps<=0)return;
            int count=fw_run(handle,steps,rate,out var ptr);
            Record(steps,rate,count,ptr);
        }
        internal void Record(int steps,int rate,int count,IntPtr ptr)
        {
            if(Changes.Count==0 || Stimulus!=rate) Changes.Add(new Change(Tick,rate));
            if(count<0) throw new InvalidOperationException("Paso LIF fuera de rango");
            if(count*2>scratch.Length) Array.Resize(ref scratch,Mathf.NextPowerOfTwo(count*2));
            if(count>0) Marshal.Copy(ptr,scratch,0,count*2);
            for(int i=0; i<count*2; i+=2)
            {
                int t=scratch[i], k=scratch[i+1];
                if(FirstMotor<0 && Kind[k]==2)FirstMotor=Total;
                if(Totals[k]++==0){Touched.Add(k);First[k]=t;}
                if(Window[k]++==0) Active++;
                Last[k]=t;
                history[Total++ & (Capacity-1)]=new Spike(t,k);
            }
            Tick+=steps;
            while(FirstInWindow<Total && Event(FirstInWindow).Time<Tick-Second)
                if(--Window[Event(FirstInWindow++).Cell]==0) Active--;
        }
        internal void ExcludeForComparison(int edge)
        {
            if(fw_exclude(handle,edge)!=1)throw new InvalidOperationException("La comparación debe iniciarse desde reposo.");
        }

        public List<(int cell,int signedWeight,int row)> Connections(int cell,bool incoming)
        {
            int count=fw_connections(handle,cell,neighbors,strength,edgeIds,neighbors.Length,incoming?1:0);
            if(count>neighbors.Length)throw new InvalidDataException("Lista de conexiones demasiado larga");
            var result=new List<(int cell,int signedWeight,int row)>(count);
            for(int i=0; i<count; i++)result.Add((neighbors[i],strength[i],edgeIds[i]));
            result.Sort((a,b)=>Math.Abs(b.signedWeight).CompareTo(Math.Abs(a.signedWeight)));
            return result;
        }

        public string Export(string parent)
        {
            string dir=Path.Combine(parent,"FlyLab-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            using(var w=new StreamWriter(Path.Combine(dir,"spikes.csv"),false,Encoding.UTF8))
            {
                w.WriteLine("t_ms,root_id");
                for(int i=FirstEver;i<Total;i++)
                {
                    var s=Event(i);
                    w.WriteLine((s.Time*.1).ToString("F1",CultureInfo.InvariantCulture)+","+Roots[s.Cell]);
                }
            }
            using(var w=new StreamWriter(Path.Combine(dir,"stimulus.csv")))
            {
                w.WriteLine("start_tick,end_tick,hz_per_grn");
                for(int i=0;i<Changes.Count;i++)
                    w.WriteLine($"{Changes[i].Time},{(i+1==Changes.Count?Tick:Changes[i+1].Time)},{Changes[i].Hz}");
            }
            File.WriteAllText(Path.Combine(dir,"session.txt"),
                $"FlyWire 783, LIF, dt = 0.1 ms, seed = {Seed}, ticks = {Tick}\n"+
                $"MN9 L {Roots[Left]} = {Totals[Left]}, MN9 R {Roots[Right]} = {Totals[Right]} (atlas side)\n"+
                $"Spikes saved = {Total-FirstEver} of {Total}. Discarded = {FirstEver}.\n"+
                $"Group = {(Embodied?"walking, all LB3c":Restricted?"LB3c":"benchmark")}\nGRN roots ({Inputs.Length})\n"+
                string.Join("\n",Array.ConvertAll(Inputs,i=>Roots[i])));
            return dir;
        }
    }
}
