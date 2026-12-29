using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace FlyLab
{
    // One native animal uses the very same FlyBrain instance as the atlas.
    // One row describes the sensor sample, LIF spikes and resulting physical
    // state for a single 15 ms interval. Coordinate order here is MuJoCo XYZ.
    internal sealed partial class Embodiment : IDisposable
    {
        const string Plugin="FlyBody";
        [DllImport(Plugin)] static extern IntPtr fb_open([MarshalAs(UnmanagedType.LPUTF8Str)]string path,IntPtr brain);
        [DllImport(Plugin)] static extern void fb_close(IntPtr handle);
        [DllImport(Plugin)] static extern IntPtr fb_error();
        [DllImport(Plugin)] static extern int fb_reset(IntPtr handle,int seed,int flags,double x,double y,double yaw);
        [DllImport(Plugin)] static extern void fb_food(IntPtr handle,double x,double y,int present);
        [DllImport(Plugin)] static extern void fb_dust(IntPtr handle,double amount);
        [DllImport(Plugin)] static extern int fb_next(IntPtr handle,out IntPtr spikes);
        [DllImport(Plugin,EntryPoint="fb_report_v2")] static extern void fb_report(IntPtr handle,[Out] float[] buffer);
        [DllImport(Plugin)] static extern void fb_pose(IntPtr handle,[Out] float[] buffer);
        [DllImport(Plugin)] static extern void fb_kinematics(IntPtr handle,[Out] float[] buffer);
        [DllImport(Plugin)] static extern IntPtr fb_name(IntPtr handle,int i);
        static string Failure()=>Marshal.PtrToStringAnsi(fb_error())??"Error del modelo físico";
        internal const int Tick=150,Parts=69,Signals=77;
        internal const int OdorOff=1,TasteOff=2,P9Off=4,Raw=8,MnOff=16,GroomOff=32,SteerOff=64,WalkOff=128;
        internal static readonly string[] Modes={"En reposo","Explorando","Siguiendo el olor","Evitando un obstáculo",
            "Probando el alimento","Alimentándose","Limpiando las antenas","Tras la ingesta","Retrocediendo"};
        internal readonly float[] Values=new float[Signals];
        internal readonly float[] Poses=new float[4*Parts*12];
        internal readonly string[] Pieces=new string[Parts];
        internal readonly List<int>[] Channels=new List<int>[27];
        internal readonly int[] Group=new int[Brain.N];
        internal readonly Vector3[] Posts;
        internal readonly Vector2 Bounds;
        internal readonly WalkScene Scene;
        internal static readonly Vector2 DefaultFood=new(8.4f,2.5f);
        internal const int DefaultHeading=18;
        internal int InitialHeading {get;private set;}=DefaultHeading;
        internal Vector2 Goal=DefaultFood;
        internal bool Food=true,Active;
        internal int Flags,Steps;
        internal int Revision;
        internal int Mode=>(int)Values[13];
        internal bool Dust=>Values[12]>.001f;
        internal const int AirDust=512;
        System.Random air;
        double nextExposure;
        internal readonly List<int> Exposures=new();
        // Virtual dust encounters. Independent spatial Poisson process,
        // mean free distance 12 mm, with a separate RNG from the LIF model.
        double DustSpacing()=>-12*Math.Log(Math.Max(1e-12,air.NextDouble()));
        internal float Radius=>Display[47];
        internal Vector2 Position=>new(Values[1],Values[2]);
        internal int Contacts {get{
            int n=(int)Display[7],count=0;
            while(n!=0){count+=n&1;n>>=1;}
            return count;
        }}
        internal readonly List<Vector2> Track=new();
        const int MaxRows=40000, Columns=Signals+3; // most recent 600 biological seconds
        readonly float[] log=new float[MaxRows*Columns];
        const int KinematicFields=120;
        readonly float[] joints=new float[KinematicFields];
        readonly float[] kinematics=new float[MaxRows*KinematicFields];
        readonly Brain brain;
        readonly Lab lab;
        readonly int[] sugar,circuit;
        IntPtr handle;
        internal Embodiment(Lab owner)
        {
            lab=owner;brain=owner.brain;
            string path=Application.streamingAssetsPath;
            LoadEyes(path);
            for(int i=0;i<Channels.Length;i++)Channels[i]=new List<int>();
            Array.Fill(Group,-1);
            using(var sr=File.OpenText(Path.Combine(path,"circuits.tsv")))
            {
                sr.ReadLine();
                while(sr.ReadLine() is string line)
                {
                    var a=line.Split('\t');int g=int.Parse(a[0]),k=int.Parse(a[2]);
                    if(long.Parse(a[3])!=brain.Roots[k])throw new InvalidDataException("ID del circuito");
                    Channels[g].Add(k);Group[k]=g;
                }
            }
            sugar=Channels[20].ToArray();
            var list=new List<int>();
            for(int i=0;i<Channels.Length;i++)
            {
                if(i==6 || i==7 || i==2 || i==3)list.Add(Channels[i][0]);
                else list.AddRange(Channels[i]);
            }
            circuit=list.ToArray();
            using(var r=new BinaryReader(File.OpenRead(Path.Combine(path,"strides.bin"))))
            {
                if(r.ReadInt32()!=0x31464d4e||r.ReadInt32()!=Parts||r.ReadInt32()!=256)
                    throw new InvalidDataException("Registro del cuerpo");
                Posts=new Vector3[r.ReadInt32()];
                Bounds=new Vector2((float)r.ReadDouble(),(float)r.ReadDouble());
                for(int i=0;i<Posts.Length;i++)
                    Posts[i]=new Vector3((float)r.ReadDouble(),(float)r.ReadDouble(),(float)r.ReadDouble());
            }
            handle=fb_open(path,brain.Handle);
            if(handle==IntPtr.Zero)throw new InvalidDataException(Failure());
            try
            {
                for(int i=0;i<Parts;i++)Pieces[i]=Marshal.PtrToStringAnsi(fb_name(handle,i));
                Scene=new WalkScene(owner.stage,this);
            }
            catch {fb_close(handle);handle=IntPtr.Zero;throw;}
        }
        internal void Start(int seed,int flags,int heading)
        {
            Finish(false);
            Flags=flags;
            InitialHeading=Mathf.Clamp(heading,-180,180);
            Exposures.Clear();air=new System.Random(seed);nextExposure=DustSpacing();
            brain.Reset(seed);
            if(fb_reset(handle,seed,flags&~AirDust,-10.8,-2.1,InitialHeading*Math.PI/180.0)!=1)
                throw new InvalidOperationException(Failure());
            brain.ForagingInputs(sugar,circuit,Group);
            lab.view.RefreshInputs();
            Active=true;Steps=0;review=-1;Track.Clear();pathTimes.Clear();
            fb_food(handle,Goal.x,Goal.y,Food?1:0);
            fb_report(handle,Values);fb_pose(handle,Poses);
            ReadEyes(false);
            Track.Add(Position);pathTimes.Add(0);
            Scene.Enable(true);
            Scene.Present(1,true);
            Revision++;
        }
        internal void Leave()
        {
            Finish(false);
            Active=false;Scene.Enable(false);
        }
        internal void SetDust(bool enabled)
        {
            Finish();
            fb_dust(handle,enabled?1:0);
            fb_report(handle,Values);
            Scene.UpdateDust();
            Revision++;
        }
        internal bool SetFood(Vector2 point,bool enabled)
        {
            Finish();
            if(enabled)
            {
                if(Mathf.Abs(point.x)>Bounds.x-1.86f||Mathf.Abs(point.y)>Bounds.y-1.86f)return false;
                foreach(var post in Posts)if((point-(Vector2)post).magnitude<post.z+1.93f)return false;
            }
            Goal=point;Food=enabled;
            fb_food(handle,point.x,point.y,enabled?1:0);
            fb_report(handle,Values);
            ReadEyes(false);
            Scene.Place();
            Revision++;
            return true;
        }
        internal void Advance()
        {
            Finish();
            int count=fb_next(handle,out var ptr);
            if(count<0)throw new InvalidOperationException(Failure());
            Publish(count,ptr);
        }
        void Publish(int count,IntPtr ptr)
        {
            fb_report(handle,Values);fb_pose(handle,Poses);
            brain.Record(Tick,(int)Values[28],count,ptr);
            var k=Steps%MaxRows*Columns;
            Array.Copy(Values,0,log,k,Signals);
            log[k+Signals]=Goal.x;log[k+Signals+1]=Goal.y;log[k+Signals+2]=Food?1:0;
            fb_kinematics(handle,joints);
            Array.Copy(joints,0,kinematics,(Steps%MaxRows)*KinematicFields,KinematicFields);
            ReadEyes(true);
            Array.Copy(Poses,3*PoseSize,archive,Steps%SavedPoses*PoseSize,PoseSize);
            Steps++;Revision++;
            if((Track[^1]-Position).sqrMagnitude>.018f)
            {
                if(Track.Count==3200){Track.RemoveRange(0,400);pathTimes.RemoveRange(0,400);}
                Track.Add(Position);pathTimes.Add(Steps);
            }
            if((Flags&AirDust)!=0 && Values[6]>=nextExposure)
            {
                // Introduce only the perturbation between samples. The
                // network and the legs determine if the fly will clean it.
                do nextExposure+=DustSpacing();while(nextExposure<=Values[6]);
                Exposures.Add(Steps*Tick);
                SetDust(true);
            }
        }
        internal float At(int stepsAgo,int field)=>stepsAgo<Steps?log[((Steps-1-stepsAgo)%MaxRows)*Columns+field]:0;
        internal void Export(string dir)
        {
            var inv=CultureInfo.InvariantCulture;
            using(var w=new StreamWriter(Path.Combine(dir,"locomotion.csv")))
            {
                w.WriteLine("end_s,x_mm,y_mm,z_mm,yaw_rad,speed_mm_s,path_mm,support_mask,collision_mask,taste_mask,mouth_contact,extension,dust,behavior,oDN1_Hz,steer_L_Hz,steer_R_Hz,DNg103_Hz,aDN1_Hz,ORN_L_Hz,ORN_R_Hz,amp_L,amp_R,turn,odor_in_L_Hz,odor_in_R_Hz,P9_in_L_Hz,P9_in_R_Hz,LB3c_in_Hz,feeding_s,refractory_s,bias,tip_x,tip_y,tip_z,foreleg_lift,brush_gap_L,brush_gap_R,volatile_L,volatile_R,LgAG2_in_L_Hz,LgAG2_in_R_Hz,JO_in_Hz,upright,range_L,range_R,stride_Hz,radius_mm,P9_L,P9_R,ORN_L,ORN_R,LgAG2_L,LgAG2_R,JO_L,JO_R,oDN1_L,oDN1_R,DNa01_L,DNa01_R,DNa02_L,DNa02_R,aDN1_L,aDN1_R,DNg103_L,DNg103_R,PN_L,PN_R,LB3c,MN9_L,MN9_R,TLA_L,TLA_R,MDN_L,MDN_R,TLA_in_L_Hz,TLA_in_R_Hz,food_x_mm,food_y_mm,food_enabled");
                for(int i=Math.Max(0,Steps-MaxRows);i<Steps;i++)
                {
                    int first=i%MaxRows*Columns;
                    for(int j=0;j<Columns;j++)
                    {
                        if(j>0)w.Write(',');
                        w.Write(log[first+j].ToString("R",inv));
                    }
                    w.WriteLine();
                }
            }
            using(var w=new StreamWriter(Path.Combine(dir,"kinematics.csv")))
            {
                w.Write(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"kinematics.txt")));
                for(int i=Math.Max(0,Steps-MaxRows);i<Steps;i++)
                {
                    int first=i%MaxRows*KinematicFields;
                    w.Write(log[i%MaxRows*Columns].ToString("R",inv));
                    for(int j=0;j<KinematicFields;j++)
                    {
                        w.Write(',');
                        w.Write(kinematics[first+j].ToString("R",inv));
                    }
                    w.WriteLine();
                }
            }
            SaveEyes(dir);
            foreach(string f in new[]{"circuits.tsv","antennal.tsv","retina.bin"})
                File.Copy(Path.Combine(Application.streamingAssetsPath,f),Path.Combine(dir,f),true);
            File.AppendAllText(Path.Combine(dir,"session.txt"),
                $"\nNeuroMechFly / MuJoCo, dt 0.05 ms, controller interval 15 ms. Filters disabled bit mask {Flags&~AirDust}.\n"+
                $"Initial yaw = {InitialHeading} deg. Origin before settling in mm = -10.8, -2.1.\n"+
                $"Ambient dust = {(Flags&AirDust)!=0}. Mean spacing 12 mm. Exposure ticks = {string.Join(", ",Exposures)}.\n"+
                $"Rows saved = {Math.Min(Steps,MaxRows)} of {Steps}. First column is end of interval. Sensors at start, position at end.\n"+
                "1 odor, 2 taste, 4 P9, 8 AL calibration, 16 MN9 readout, 32 grooming readout, 64 steering, 128 oDN1 readout, 256 vision, 1024 MDN readout.\n"+
                "retina.csv in ommatidium ID order. A air, S substrate, P post or rim, F food. Obstacle readout only uses P.\n"+
                "range_L/R are normalized silhouette and touch. stimulus.csv is labellar input only.\n"+
                "Behavior 0..8 = "+string.Join(", ",Modes)+". Mask bits 0..5 = LF LM LH RF RM RH. Axes +X forward, +Y left at zero yaw, +Z up.\n"+
                "Inputs are programmed Hz per afferent. P9_L through MDN_R are counts per 15 ms. P9 is externally driven. TLA input follows foreleg contact.\n");
        }
        public void Dispose()
        {
            StopWorker();
            Scene?.Dispose();
            if(handle!=IntPtr.Zero)fb_close(handle);
            handle=IntPtr.Zero;
        }
    }
}
