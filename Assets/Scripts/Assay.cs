using UnityEngine;

namespace FlyLab
{
    // One Unity world unit is one millimetre. The motor-to-joint map is an
    // illustration. Contact, in contrast, is measured from the scene geometry.
    public class Assay : MonoBehaviour
    {
        public Camera lens;
        public Transform pipette, drop, baseLink, distal, labellum;
        public GameObject barriers;
        public Renderer plate;
        internal WalkScene Walk;
        bool overview,closeHead;
        public bool IsArena=>Walk!=null?overview:barriers && barriers.activeSelf;
        internal bool Following=>Walk!=null&&!overview;
        public static readonly Vector2[] Posts={
            new(-2.78f,1.15f),new(-1.12f,2.76f),new(1.43f,2.38f),new(2.86f,1.13f),
            new(2.26f,-1.92f),new(.45f,-2.83f),new(-1.78f,-2.42f),new(-3.11f,-.73f)
        };
        public Transform[] palps;
        public const float DropRadius=.218f, TipRadius=.057f;
        public const float NearX=1.286f, FarX=2.20f;
        public float Approach {get;private set;}
        public float Requested {get;private set;}
        public float Extension {get;private set;}
        public bool Touching => Walk==null && (drop.position-labellum.position).sqrMagnitude <= (DropRadius+TipRadius)*(DropRadius+TipRadius);
        public float Gap => Mathf.Max(0,Vector3.Distance(drop.position,labellum.position)-DropRadius-TipRadius);
        public float Azimuth=28,Elevation=14, Width=5.3f;
        public Vector3 Center=new Vector3(.016f,.89f,0);
        internal static readonly Vector3 HeadCenter=new(.748f,1.295f,0);
        internal bool Interior=true,Depth=true;
        internal bool Moving=>travel<1;
        float travel=1;
        Vector3 startCenter;
        float startAzimuth,startElevation,startWidth;
        bool mouthFocus;
        internal float FocusDistance=>lens.GetComponent<MacroLens>().focus;
        static Vector3 StartPoint=>new Vector3(.83f,.91f,0);
        public void Set(float fraction,bool immediate=false)
        {
            Requested=Mathf.Clamp01(fraction);
            if(immediate){Approach=Requested;Place();}
        }
        void Place()
        {
            pipette.position=new Vector3(Mathf.Lerp(FarX,NearX,Approach),.742f,0);
        }
        static void Link(Transform link,Vector3 a,Vector3 b,float radius)
        {
            link.position=(a+b)*.5f;
            link.up=b-a;
            link.localScale=new Vector3(radius*2,Vector3.Distance(a,b)+radius,radius*2);
        }
        public void ResetMouth(){Extension=0;Mouth(0,1);}
        public void Animate(float dt)
        {
            if(Walk==null)
            {
                Approach=Mathf.MoveTowards(Approach,Requested,dt*2.7f);
                Place();
            }
            AnimateCamera(dt);
        }
        void AnimateCamera(float dt)
        {
            if(!Moving)return;
            travel=Mathf.Min(1,travel+dt/.73f);
            float t=Mathf.SmoothStep(0,1,travel);
            Center=Vector3.Lerp(startCenter,Walk==null?HeadCenter-Vector3.up*.012f:Vector3.zero,t);
            Azimuth=Mathf.LerpAngle(startAzimuth,72,t);
            Elevation=Mathf.Lerp(startElevation,27,t);
            Width=Mathf.Exp(Mathf.Lerp(Mathf.Log(startWidth),Mathf.Log(1.34f),t));
        }
        public void Mouth(float signal,float dtBio)
        {
            Extension=Mathf.Lerp(Extension,signal,1-Mathf.Exp(-dtBio/.046f));
            Vector3 joint=Vector3.Lerp(new Vector3(.924f,.803f,0),new Vector3(1.022f,.689f,0),Extension);
            Vector3 end=Vector3.Lerp(new Vector3(1.03f,.744f,0),new Vector3(1.196f,.650f,0),Extension);
            DrawMouth(StartPoint,joint,end,Vector3.forward);
        }
        internal void ForagingMouth(Transform head,Vector3 end,float extension)
        {
            Extension=extension;
            Vector3 start=head.TransformPoint(StartPoint);
            var joint=Vector3.Lerp(start,end,.50f)+head.right*.033f-head.up*.022f;
            DrawMouth(start,joint,end,head.forward);
        }
        void DrawMouth(Vector3 start,Vector3 joint,Vector3 end,Vector3 sideAxis)
        {
            Link(baseLink,start,joint,.068f);
            Link(distal,joint,end,.044f);
            labellum.position=end;
            labellum.up=end-joint;
            labellum.localScale=new Vector3(.068f,.088f,.036f);
            for(int i=0;i<palps.Length;i++)
            {
                int side=i==0?-1:1;
                palps[i].position=end+sideAxis*side*(.025f+Extension*.015f);
                palps[i].rotation=Quaternion.AngleAxis(side*(12+19*Extension),Vector3.up)*
                    Quaternion.FromToRotation(Vector3.up,(end-joint).normalized);
            }
        }
        public void Arena(bool show)
        {
            travel=1;mouthFocus=closeHead=false;
            if(Walk!=null)
            {
                overview=show;
                if(show){Azimuth=0;Elevation=81;Center=Vector3.zero;Width=33.5f;}
                else Home();
                Walk.Field(Walk.ShowOdor);
                return;
            }
            barriers.SetActive(show);
            var block=new MaterialPropertyBlock();
            var centers=new Vector4[Posts.Length];
            for(int i=0;i<centers.Length;i++)centers[i]=new Vector4(Posts[i].x,Posts[i].y,0,0);
            block.SetVectorArray("_Posts",centers);
            block.SetFloat("_Arena",show?1:0);
            plate.SetPropertyBlock(block);
            if(show){Azimuth=-3;Elevation=69;Center=new Vector3(0,0,-.56f);Width=9.85f;}
            else Home();
        }
        public void FocusMouth()
        {
            Home();Center=new Vector3(1.065f,.98f,0);
            Azimuth=11;Elevation=10;Width=2.37f;mouthFocus=true;
            if(Walk!=null){Center=Vector3.zero;Azimuth=24;Elevation=16;Width=2.92f;}
        }
        public void FocusHead(bool immediate=false)
        {
            if(IsArena)Arena(false);
            if(Walk!=null)Center+=Walk.Focus(mouthFocus,closeHead)-Walk.Head;
            Interior=true;mouthFocus=false;closeHead=true;
            startCenter=Center;startWidth=Width;startAzimuth=Azimuth;startElevation=Elevation;travel=0;
            if(immediate)AnimateCamera(1);
        }
        public bool HitsHead(Vector2 uv)
        {
            var ray=lens.ViewportPointToRay(new Vector3(uv.x,1-uv.y,0));
            Vector3 relative=(Walk!=null?Walk.Head:HeadCenter)-ray.origin;
            var axes=new Vector3(1/.256f,1/.34f,1/.412f);
            var dir=Vector3.Scale(axes,ray.direction).normalized;
            var offset=Vector3.Scale(axes,relative);
            return (offset-dir*Vector3.Dot(offset,dir)).sqrMagnitude<1;
        }
        public void Zoom(float factor,Vector2 uv)
        {
            travel=1;
            float h=Height(lens.aspect);
            Width=Mathf.Clamp(Width*factor,.87f,Walk!=null?(overview?42:15):11);
            float delta=(h-Height(lens.aspect))*FocusDistance/Distance;
            Center+=delta*(lens.transform.right*((uv.x-.5f)*lens.aspect)+lens.transform.up*(.5f-uv.y));
            ClampCenter();
        }
        public void Home()
        {
            if(Walk!=null)
            {
                overview=mouthFocus=closeHead=false;travel=1;
                Center=Vector3.zero;Width=5.65f;Elevation=21;Azimuth=28;
                Walk.Field(Walk.ShowOdor);
                return;
            }
            if(IsArena){Arena(false);return;}
            travel=1;mouthFocus=false;
            Azimuth=28;Elevation=14;Width=5.3f;Center=new Vector3(.016f,.89f,0);
        }
        float Height(float aspect)
        {
            if(Walk!=null&&overview)return Width/Mathf.Min(1.135f,aspect);
            if(IsArena)return Width/Mathf.Min(1,aspect);
            float vertical=Mathf.Lerp(.67f,.56f,Mathf.InverseLerp(1.4f,3.3f,Width));
            return Mathf.Max(Width/aspect,Width*vertical);
        }
        float Distance=>Walk==null?8.9f:overview?65:Mathf.Max(9.6f,Width*1.65f);
        public void Frame(float aspect)
        {
            lens.aspect=aspect;
            float distance=Distance;
            float viewHeight=Height(aspect);
            lens.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(.5f*viewHeight/distance);
            Vector3 aim=Center;
            float orbit=Azimuth;
            if(Following)
            {
                aim+=Walk.Focus(mouthFocus,closeHead);
                orbit+=Walk.Heading;
            }
            lens.transform.position=aim+Quaternion.Euler(Elevation,-orbit,0)*Vector3.back*distance;
            lens.transform.LookAt(aim);
            var optics=lens.GetComponent<MacroLens>();
            Vector3 focusPoint=mouthFocus?new Vector3(1.12f,.824f,0):HeadCenter;
            if(Following)focusPoint=mouthFocus?Walk.Mouth:Walk.Head;
            float focus=lens.WorldToViewportPoint(focusPoint).z;
            if(!mouthFocus)focus-=.16f;
            optics.focus=IsArena?distance:focus;
            optics.Aperture=!Depth?0:IsArena?(Walk==null?.28f:0):Following&&!closeHead?.57f:1;
        }
        public void Orbit(Vector2 delta)
        {
            travel=1;
            Azimuth+=delta.x*.34f;
            Elevation=Mathf.Clamp(Elevation+delta.y*.34f,6.5f,88);
        }
        public void Pan(Vector2 delta,float height)
        {
            travel=1;
            float units=2*Distance*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,height);
            Center+=(-lens.transform.right*delta.x+lens.transform.up*delta.y)*units;
            ClampCenter();
        }
        void ClampCenter()
        {
            if(Walk!=null)
            {
                if(overview)Center=new Vector3(Mathf.Clamp(Center.x,-15,15),0,Mathf.Clamp(Center.z,-11,11));
                else Center=Vector3.ClampMagnitude(Center,2.7f);
                return;
            }
            Center=new Vector3(Mathf.Clamp(Center.x,-1.9f,2.35f),Mathf.Clamp(Center.y,.38f,1.85f),Mathf.Clamp(Center.z,-1.3f,1.3f));
        }
    }
}
