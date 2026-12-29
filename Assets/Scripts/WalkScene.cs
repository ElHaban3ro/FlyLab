using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace FlyLab
{
    // Repose the CT surfaces, including every bristle. Each transform maps
    // a point in the original static preparation to its current rigid body.
    // Right-handed MuJoCo (x,y,z) becomes Unity (x,z,y), millimetres in both.
    internal sealed class WalkScene : IDisposable
    {
        readonly Assay stage;
        readonly Embodiment animal;
        readonly Transform[] parts=new Transform[Embodiment.Parts];
        readonly Transform head,thorax,food;
        readonly GameObject plate,oldRing;
        readonly Transform[] dust=new Transform[18];
        readonly Transform[] eyes=new Transform[2];
        readonly MaterialPropertyBlock floorProps=new();
        readonly Vector4[] obstacles=new Vector4[8],toes=new Vector4[6];
        readonly Transform[] tips=new Transform[6];
        readonly Vector3[] anchors=new Vector3[6];
        readonly List<Material> materials=new();
        readonly Mesh fruit;
        Vector3 lastTip,currentTip;
        float lastReach,currentReach,lastFraction;
        int lastFrame=-1;
        internal Vector3 Tracked {get;private set;}
        internal float Heading {get;private set;}
        internal Vector3 Head=>head.TransformPoint(Assay.HeadCenter);
        internal Vector3 Mouth=>head.TransformPoint(new Vector3(1.108f,.67f,0));
        internal WalkScene(Assay owner,Embodiment source)
        {
            stage=owner;animal=source;
            for(int i=0;i<parts.Length;i++)parts[i]=GameObject.Find(animal.Pieces[i]).transform;
            head=Find("Head");thorax=Find("Thorax");
            eyes[0]=Find("LFuniculus");eyes[1]=Find("RFuniculus");
            string[] legs={"LF","LM","LH","RF","RM","RH"};
            for(int i=0;i<6;i++)
            {
                tips[i]=Find(legs[i]+"Tarsus5");
                anchors[i]=tips[i].GetComponent<MeshFilter>().sharedMesh.bounds.center;
            }
            oldRing=GameObject.Find("Borde de la placa");
            plate=new GameObject("Locomoción  •  placa de 30 × 22 mm");
            plate.SetActive(false);
            Transform template=owner.barriers.transform.GetChild(0);
            for(int i=0;i<source.Posts.Length;i++)
            {
                Vector3 p=source.Posts[i];obstacles[i]=new Vector4(p.x,p.y,p.z,1);
                var post=Object.Instantiate(template,plate.transform,false);
                post.localPosition=new Vector3(p.x,0,p.y);
                post.localScale=new Vector3(2.5f/.72f,p.z/.32f,p.z/.32f);
                post.name="Vidrio  "+(i+1);
            }
            floorProps.SetVectorArray("_Posts",obstacles);
            floorProps.SetFloat("_Explore",1);
            var wall=Material("Glass",3);
            var sz=source.Bounds;
            foreach(int sign in new[]{-1,1})
            {
                Primitive(plate.transform,PrimitiveType.Cube,wall,"Pared",new Vector3(sign*(sz.x+.25f),1.25f,0),
                    new Vector3(.5f,2.5f,2*sz.y+1));
                Primitive(plate.transform,PrimitiveType.Cube,wall,"Pared",new Vector3(0,1.25f,sign*(sz.y+.25f)),
                    new Vector3(2*sz.x,2.5f,.5f));
            }
            fruit=Meniscus();
            food=new GameObject("Gota de fruta  •  volátiles y sacarosa").transform;
            food.SetParent(plate.transform,false);
            food.gameObject.AddComponent<MeshFilter>().sharedMesh=fruit;
            var liquid=food.gameObject.AddComponent<MeshRenderer>();
            liquid.sharedMaterial=Material("Fruit",0);liquid.shadowCastingMode=ShadowCastingMode.Off;
            var speck=Material("Cuticle",5);
            speck.SetColor("_Base",new Color(.99f,.79f,.32f));
            var rng=new System.Random(127);
            float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            for(int i=0;i<dust.Length;i++)
            {
                var t=eyes[i%2];
                Vector3 p=t.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                var offset=new Vector3(Range(.025f,.058f),Range(-.064f,.081f),Range(-.045f,.045f));
                dust[i]=Primitive(t,PrimitiveType.Sphere,speck,"Partícula",p+offset,Vector3.one*Range(.018f,.038f));
                dust[i].gameObject.SetActive(false);
            }
        }
        Transform Find(string name)=>parts[Array.IndexOf(animal.Pieces,name)];
        Material Material(string shader,float kind)
        {
            var m=new Material(Resources.Load<Shader>("Shaders/"+shader));
            if(m.HasProperty("_Kind"))m.SetFloat("_Kind",kind);
            materials.Add(m);return m;
        }
        static Transform Primitive(Transform root,PrimitiveType type,Material mat,string name,Vector3 pos,Vector3 scale)
        {
            var obj=GameObject.CreatePrimitive(type);obj.name=name;
            Object.Destroy(obj.GetComponent<Collider>());
            var r=obj.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
            var t=obj.transform;t.SetParent(root,false);t.localPosition=pos;t.localScale=scale;
            return t;
        }
        static Mesh Meniscus()
        {
            const int n=144,rings=28;
            var v=new Vector3[(rings+2)*n];var tris=new int[(rings+1)*n*6];
            int k=0;
            for(int j=0;j<=rings+1;j++)
            {
                float phi=Mathf.Min(j,rings)*Mathf.PI/(2*rings);
                float r=Mathf.Max(.00001f,Mathf.Sin(phi));
                float y=j>rings?.001f:.024f+.155f*Mathf.Cos(phi);
                for(int i=0;i<n;i++)
                {
                    int a=j*n+i,b=j*n+(i+1)%n;
                    float angle=i*(2*Mathf.PI/n);
                    v[a]=new Vector3(r*Mathf.Cos(angle),y,r*Mathf.Sin(angle));
                    if(j==0)continue;
                    tris[k++]=a-n;tris[k++]=b;tris[k++]=a;
                    tris[k++]=a-n;tris[k++]=b-n;tris[k++]=b;
                }
            }
            var mesh=new Mesh{name="Menisco",vertices=v,triangles=tris};
            mesh.RecalculateNormals();return mesh;
        }
        internal void Enable(bool value)
        {
            if(value && stage.IsArena)stage.Arena(false);
            stage.Walk=value?this:null;
            stage.pipette.gameObject.SetActive(!value);
            oldRing.SetActive(!value);plate.SetActive(value);
            if(value)
            {
                lastFrame=-1;Place();UpdateDust();
                QualitySettings.shadowDistance=26;
            }
            else
            {
                foreach(var bit in dust)bit.gameObject.SetActive(false);
                foreach(var t in parts)t.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                stage.plate.SetPropertyBlock(null);
                stage.Arena(false);stage.ResetMouth();
                QualitySettings.shadowDistance=20;
            }
        }
        internal void Place()
        {
            food.gameObject.SetActive(animal.DisplayFood);
            food.localScale=new Vector3(animal.Radius,1,animal.Radius);
            food.position=new Vector3(animal.DisplayGoal.x,0,animal.DisplayGoal.y);
            floorProps.SetVector("_Fruit",new Vector4(animal.DisplayGoal.x,animal.DisplayGoal.y,animal.Radius,animal.DisplayFood?1:0));
            stage.plate.SetPropertyBlock(floorProps);
        }
        internal void UpdateDust()
        {
            int count=Mathf.CeilToInt(dust.Length*animal.Display[12]);
            for(int i=0;i<dust.Length;i++)if(dust[i].gameObject.activeSelf!=(i<count))dust[i].gameObject.SetActive(i<count);
        }
        static Quaternion Rotation(float[] a,int i)=>Quaternion.LookRotation(
            new Vector3(a[i+1],a[i+9],a[i+5]),new Vector3(a[i+2],a[i+10],a[i+6]));
        static Vector3 Point(float[] a,int i)=>new(a[i+3],a[i+11],a[i+7]);
        internal void Present(float fraction,bool reset=false)
        {
            var a=animal.DisplayPose;var f=animal.Display;
            fraction=Mathf.Clamp01(fraction);
            if(!reset && lastFrame==animal.DisplayStep && lastFraction>=fraction)return;
            if(!reset && lastFrame==animal.DisplayStep && fraction==1)animal.Revision++;
            lastFraction=fraction;
            float t=fraction*3;
            int j=Mathf.Min(2,(int)t);t-=j;
            for(int i=0;i<parts.Length;i++)
            {
                int p=(j*parts.Length+i)*12,q=p+parts.Length*12;
                if(animal.Reviewing)p=q=i*12;
                parts[i].SetPositionAndRotation(Vector3.Lerp(Point(a,p),Point(a,q),t),
                    Quaternion.Slerp(Rotation(a,p),Rotation(a,q),t));
            }
            if(reset||lastFrame!=animal.DisplayStep)
            {
                lastTip=currentTip;lastReach=currentReach;
                currentTip=new Vector3(f[32],f[34],f[33]);currentReach=f[11];
                if(reset||lastFrame!=animal.DisplayStep-1){lastTip=currentTip;lastReach=currentReach;}
                lastFrame=animal.DisplayStep;
                UpdateDust();
            }
            var tip=Vector3.Lerp(lastTip,currentTip,fraction);
            float reach=Mathf.Lerp(lastReach,currentReach,fraction);
            stage.ForagingMouth(head,tip,reach);
            var ctr=thorax.TransformPoint(new Vector3(0,1.281f,0));
            var front=thorax.right;
            var angle=Mathf.Atan2(front.z,front.x)*Mathf.Rad2Deg;
            var target=new Vector3(ctr.x,.83f,ctr.z)+new Vector3(front.x,0,front.z)*.26f;
            float dt=Time.captureFramerate>0?1f/Time.captureFramerate:Time.unscaledDeltaTime;
            float follow=reset||!Application.isPlaying?1:1-Mathf.Exp(-Mathf.Min(.15f,dt)*10);
            Tracked=Vector3.Lerp(Tracked,target,follow);
            Heading=Mathf.LerpAngle(Heading,angle,reset?1:follow*.45f);
            floorProps.SetVector("_Body",new Vector4(ctr.x,ctr.z,front.x,front.z));
            for(int i=0;i<6;i++)
            {
                var v=tips[i].TransformPoint(anchors[i]);
                toes[i]=new Vector4(v.x,v.z,v.y,0);
            }
            floorProps.SetVectorArray("_Tarsi",toes);
            stage.plate.SetPropertyBlock(floorProps);
        }
        internal bool ShowOdor {get;private set;}
        internal void Field(bool show)
        {
            ShowOdor=show;
            floorProps.SetFloat("_Scent",show && stage.IsArena?1:0);
            stage.plate.SetPropertyBlock(floorProps);
            animal.Revision++;
        }
        internal Vector3 Focus(bool mouth,bool cranial)
        {
            if(mouth)return (Mouth+stage.labellum.position)*.5f+Vector3.up*.225f;
            return cranial?Head:Tracked;
        }
        public void Dispose()
        {
            foreach(var t in dust)if(t)Object.Destroy(t.gameObject);
            if(plate)Object.Destroy(plate);if(fruit)Object.Destroy(fruit);
            foreach(var m in materials)if(m)Object.Destroy(m);
        }
    }
}
