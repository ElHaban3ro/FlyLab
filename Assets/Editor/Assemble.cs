using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using FlyLab;
using R=UnityEngine.Random;
using Object=UnityEngine.Object;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class Assemble
{
    const string Folder="Assets/Specimen/";
    const string Scene="Assets/FlyLab.unity";
    static readonly List<Vector3> hairVertices=new();
    static readonly List<int> hairIndices=new();

    static T Store<T>(T source,string name) where T:Object
    {
        string p=Folder+name;
        var original=AssetDatabase.LoadAssetAtPath<T>(p);
        if(original!=null)
        {
            EditorUtility.CopySerialized(source,original);
            EditorUtility.SetDirty(original);
            Object.DestroyImmediate(source);
            return original;
        }
        AssetDatabase.CreateAsset(source,p);
        return source;
    }
    static Material Mat(string name,string shader,float kind,string pigment="FFFFFF",Mesh mesh=null)
    {
        var m=new Material(Resources.Load<Shader>("Shaders/"+shader)){name=name};
        if(m.HasProperty("_Kind"))m.SetFloat("_Kind",kind);
        if(m.HasProperty("_Base") && ColorUtility.TryParseHtmlString("#"+pigment,out var color))m.SetColor("_Base",color);
        if(mesh)m.SetVector("_Bounds",new Vector4(mesh.bounds.min.x,mesh.bounds.max.x,0,0));
        return Store(m,name+".mat");
    }
    static Transform Shape(Transform parent,string name,Material mat,PrimitiveType primitive=PrimitiveType.Sphere)
    {
        var o=GameObject.CreatePrimitive(primitive);
        o.name=name;o.transform.SetParent(parent,false);
        Object.DestroyImmediate(o.GetComponent<Collider>());
        var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
        if(mat.renderQueue>=3000)r.shadowCastingMode=ShadowCastingMode.Off;
        return o.transform;
    }
    static Transform Geometry(Transform parent,string name,Mesh mesh,Material mat)
    {
        var o=new GameObject(name);
        o.transform.SetParent(parent,false);
        o.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
        if(mat.renderQueue>=3000)r.shadowCastingMode=ShadowCastingMode.Off;
        return o.transform;
    }
    static void Hair(Vector3 a,Vector3 b,float radius)
    {
        int k=hairVertices.Count;
        var d=(b-a).normalized;
        var j=Vector3.Cross(d,Mathf.Abs(d.y)>.9f?Vector3.right:Vector3.up).normalized*radius;
        var h=Vector3.Cross(d,j);
        hairVertices.Add(a+j);hairVertices.Add(a+h);hairVertices.Add(a-j);hairVertices.Add(a-h);
        hairVertices.Add(b);
        for(int t=0;t<4;t++)hairIndices.AddRange(new[]{k+t,k+(t+1)%4,k+4});
    }
    static void Bristles(string n,Mesh mesh)
    {
        bool eye=n.EndsWith("Eye");
        bool leg=n.Contains("Femur")||n.Contains("Tibia")||n.Contains("Tarsus");
        bool body=n=="Thorax"||n.StartsWith("A")||n=="Head";
        if(!body&&!leg&&!eye)return;
        var normals=mesh.normals;
        var v=mesh.vertices;
        for(int i=0;i<v.Length;i++)
        {
            var p=v[i];
            if(p.y<.065f || normals[i].sqrMagnitude<.3f)continue;
            if(eye)
            {
                if(Mathf.Abs(p.z)>.251f && R.value<.012f)
                    Hair(p-normals[i]*.002f,p+normals[i]*R.Range(.009f,.021f),.00135f);
                continue;
            }
            if(n=="Head" && (Mathf.Abs(p.z)>.25f || p.y<1.07f))continue;
            if(n=="Thorax" && p.y<.93f)continue;
            float density=leg?.055f:n=="Head"?.013f:n=="Thorax"?.40f:.105f;
            if(R.value>density)continue;
            bool longHair=R.value<(n=="Thorax"?.045f:.025f);
            float len=R.Range(.018f,.058f)*(longHair?2.65f:1)*(leg?.75f:1);
            var slope=leg?Vector3.down*.72f:Vector3.left*.80f;
            if(n=="Head")slope=Vector3.up*.4f;
            var dir=(normals[i]+slope+R.insideUnitSphere*.19f).normalized;
            Hair(p-normals[i]*.003f,p+dir*len,longHair?.004f:.0019f);
        }
    }
    // Average only adjacent, similarly oriented normals. The micro-CT
    // vertices, silhouettes and joint positions remain unchanged.
    static void LightingNormals(Mesh mesh,int passes)
    {
        var ns=mesh.normals;
        var tri=mesh.triangles;
        var sum=new Vector3[ns.Length];
        while(passes-->0)
        {
            for(int j=0;j<ns.Length;j++)sum[j]=ns[j]*5;
            for(int i=0;i<tri.Length;i++)
            {
                int a=tri[i],b=tri[i%3==2?i-2:i+1];
                if(Vector3.Dot(ns[a],ns[b])<.40f)continue;
                sum[a]+=ns[b];sum[b]+=ns[a];
            }
            for(int j=0;j<ns.Length;j++)ns[j]=sum[j].normalized;
        }
        mesh.normals=ns;
    }
    static void Body()
    {
        hairVertices.Clear();hairIndices.Clear();
        var parent=new GameObject("Drosophila melanogaster  •  1 u = 1 mm").transform;
        var shell=Mat("Tórax","Cuticle",0,"A76226");
        var head=Mat("Cabeza","Cuticle",0,"B57832");
        var eye=Mat("Omatidios","Cuticle",1);
        var rightWing=Mat("Membrana","Glass",0);
        var leftWing=Mat("Membrana izquierda","Glass",5);
        var leg=Mat("Quitina","Cuticle",3,"80411B");
        var mouth=Mat("Rostro","Cuticle",5,"A55E28");
        var hair=Mat("Sedas","Cuticle",4,"301C10");
        using var rd=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Body").bytes));
        while(rd.BaseStream.Position<rd.BaseStream.Length)
        {
            string n="";char ch;
            while((ch=rd.ReadChar())!=0)n+=ch;
            var v=new Vector3[rd.ReadInt32()];
            var tr=new int[rd.ReadInt32()];
            for(int i=0;i<v.Length;i++)v[i]=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
            for(int i=0;i<tr.Length;i++)tr[i]=rd.ReadInt32();
            if(n=="Thorax")tr=ThoraxSeam.Close(v,tr);
            var mesh=new Mesh{name=n,vertices=v,triangles=tr};mesh.RecalculateNormals();
            LightingNormals(mesh,n.EndsWith("Wing")?6:n.EndsWith("Eye")?5:2);
            Bristles(n,mesh);
            mesh=Store(mesh,n+".asset");
            Material mat=n.EndsWith("Wing")?(n.StartsWith("L")?leftWing:rightWing):n.EndsWith("Eye")?eye:n=="Head"?head:n=="Thorax"?shell:
                n.StartsWith("A")?Mat("Banda "+n,"Cuticle",2,"BC7B32",mesh):
                n.EndsWith("Arista")?hair:n=="Rostrum"||n=="Haustellum"?mouth:leg;
            var part=Geometry(parent,n,mesh,mat);
            // Eye facets are rigid with the head. Keep those three sets
            // together for the translucent cranial aperture. Leg bristles
            // must be children of their own moving segment.
            if(n=="Head"||n=="LEye"||hairVertices.Count==0)continue;
            bool cranium=n=="REye";
            string key=cranium?"Sedas":"Sedas-"+n;
            var brush=new Mesh{name=key,vertices=hairVertices.ToArray(),triangles=hairIndices.ToArray()};
            brush.RecalculateNormals();
            Geometry(cranium?parent.Find("Head"):part,cranium?"Sedas de la cutícula":key,
                Store(brush,key+".asset"),hair);
            hairVertices.Clear();hairIndices.Clear();
        }
    }
    // Surface of revolution around X. Profile is a list of axial positions and radii.
    static Mesh Lathe(string name,params Vector2[] profile)
    {
        const int sides=128;
        var v=new List<Vector3>();var idx=new List<int>();
        for(int k=0;k<profile.Length;k++)
        for(int j=0;j<sides;j++)
        {
            float phi=j*(2*Mathf.PI/sides);
            v.Add(new Vector3(profile[k].x,Mathf.Cos(phi)*profile[k].y,Mathf.Sin(phi)*profile[k].y));
            if(k==0)continue;
            int p=k*sides+j,q=k*sides+(j+1)%sides;
            idx.AddRange(new[]{p-sides,q-sides,p,p,q-sides,q});
        }
        var m=new Mesh{name=name,vertices=v.ToArray(),triangles=idx.ToArray()};
        m.RecalculateNormals();return Store(m,name+".asset");
    }
    static void Instrument(Assay a)
    {
        var stage=new GameObject("Cámara de observación").transform;
        var floor=Shape(stage,"Placa de vidrio esmerilado",Mat("Placa","Stage",0),PrimitiveType.Plane);
        floor.localScale=Vector3.one*32;
        floor.gameObject.AddComponent<MeshCollider>();
        a.plate=floor.GetComponent<MeshRenderer>();
        var rim=Mat("Borde de vidrio","Glass",3);
        var ring=Geometry(stage,"Borde de la placa",Lathe("Cámara",new(-.04f,4.33f),new(.32f,4.33f),new(.34f,4.31f),new(.34f,4.25f),new(.32f,4.22f),new(-.04f,4.22f)),rim);
        ring.localRotation=Quaternion.Euler(0,0,90);
        ring.gameObject.AddComponent<MeshCollider>();
        a.barriers=new GameObject("Obstáculos • vidrio de 640 µm");
        a.barriers.transform.SetParent(stage,false);
        var lens=Mat("Micropilar","Glass",4);
        var column=Lathe("Columna de vidrio",new(.004f,.30f),new(.018f,.32f),new(.69f,.32f),
                         new(.705f,.315f),new(.719f,.301f),new(.72f,.286f),new(.72f,0));
        for(int j=0;j<Assay.Posts.Length;j++)
        {
            var location=Assay.Posts[j];
            var post=Geometry(a.barriers.transform,$"Pilar {j+1}",column,lens);
            post.localRotation=Quaternion.Euler(0,0,90);
            post.localPosition=new Vector3(location.x,0,location.y);
            post.gameObject.AddComponent<MeshCollider>();
        }
        a.barriers.SetActive(false);
        var pipe=Mat("Micropipeta","Glass",1);
        var sugar=Mat("Sacarosa","Glass",2);
        a.pipette=new GameObject("Microcapilar de estímulo").transform;
        var body=Geometry(a.pipette,"Microcapilar",Lathe("Microcapilar",new(.185f,.072f),new(.168f,.08f),new(.175f,.096f),new(.4f,.099f),new(1.22f,.126f),new(1.56f,.205f),new(4.3f,.21f)),pipe);
        body.localRotation=Quaternion.Euler(0,0,16);
        var liquid=Geometry(a.pipette,"Columna de sacarosa",Lathe("Columna",new(.195f,.052f),new(.365f,.066f),new(.57f,.065f),new(.615f,.056f),new(.633f,0)),sugar);
        liquid.localRotation=body.localRotation;
        a.drop=Shape(a.pipette,"Gota",sugar);
        a.drop.localScale=Vector3.one*Assay.DropRadius*2;
        var root=new GameObject("Probóscide  •  transducción ilustrativa").transform;
        var labium=Mat("Probóscide","Cuticle",5,"934C20");var pad=Mat("Labelos","Cuticle",6,"D59952");
        a.baseLink=Shape(root,"Base",labium);a.distal=Shape(root,"Extremo",labium);
        a.labellum=Shape(root,"Sensor labial",pad);
        a.palps=new[]{Shape(root,"Lóbulo 1",pad),Shape(root,"Lóbulo 2",pad)};
        foreach(var t in a.palps)t.localScale=new Vector3(.101f,.115f,.066f);
        a.Set(0,true);a.ResetMouth();
    }
    [MenuItem("FlyLab/Reconstruir escena")]
    public static void Make()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        R.InitState(783);Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        var root=new GameObject("FlyLab");
        var a=root.AddComponent<Assay>();
        Body();Instrument(a);
        var sun=new GameObject("Iluminación cenital").AddComponent<Light>();
        sun.type=LightType.Directional;sun.shadows=LightShadows.Soft;sun.shadowBias=.009f;sun.shadowNormalBias=.065f;
        sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.42f,-.81f,.56f));
        RenderSettings.ambientLight=new Color(.4f,.47f,.55f);
        a.lens=new GameObject("Objetivo macro").AddComponent<Camera>();
        a.lens.tag="MainCamera";a.lens.nearClipPlane=.1f;a.lens.farClipPlane=200;
        a.lens.cullingMask=1;a.lens.clearFlags=CameraClearFlags.SolidColor;
        a.lens.backgroundColor=new Color(.074f,.123f,.16f);a.lens.allowHDR=false;
        a.lens.gameObject.AddComponent<MacroLens>();a.Frame(1.43f);
        var lab=root.AddComponent<Lab>();lab.stage=a;
        var panel=ScriptableObject.CreateInstance<PanelSettings>();
        panel.name="Instrumentos";panel.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/LabTheme.tss");
        panel.scaleMode=PanelScaleMode.ConstantPixelSize;
        var doc=root.AddComponent<UIDocument>();doc.panelSettings=Store(panel,"Panel.asset");
        lab.screen=doc;
        EditorSceneManager.SaveScene(scene,Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        PlayerSettings.companyName="FlyLab";
        PlayerSettings.productName="FlyLab";
        PlayerSettings.bundleVersion="3.1.0";
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/FlyLab.png");
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown,new[]{icon},IconKind.Application);
        PlayerSettings.SplashScreen.show=false;
        PlayerSettings.forceSingleInstance=true;
        PlayerSettings.runInBackground=true;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.defaultScreenWidth=1440;
        PlayerSettings.defaultScreenHeight=900;
        AssetDatabase.SaveAssets();
    }
    public static void Compile(){Make();Build();}
    public static void Build()
    {
        string file=Environment.GetEnvironmentVariable("FLY_TARGET")??"Build/FlyLab.app";
        bool test=Environment.GetEnvironmentVariable("FLY_TEST")=="1";
        string previous=PlayerSettings.applicationIdentifier;
        if(test)PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"com.FlyLab.Verification");
        BuildReport report;
        try { report=BuildPipeline.BuildPlayer(new[]{Scene},file,BuildTarget.StandaloneOSX,BuildOptions.None); }
        finally { if(test)PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,previous); }
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed");
    }
}
