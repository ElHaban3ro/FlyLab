Shader "FlyLab/Glass" {
 Properties { _Kind("0 wing 1 pipette 2 solution 3 rim",Float)=0 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "UnityCG.cginc"
   struct v2f {float4 pos:SV_POSITION; float3 n:TEXCOORD0;float3 w:TEXCOORD1;float3 p:TEXCOORD2;};
   float _Kind, _FerEditorial;
   v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.n=UnityObjectToWorldNormal(v.normal);
    o.p=v.vertex.xyz;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
   }
   float hairline(float x,float w){return 1-smoothstep(w,w+max(.003,fwidth(x)),abs(x));}
   fixed4 frag(v2f i):SV_Target{
    float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.w);
    float3 r=reflect(-v,n);
    float fres=pow(1-saturate(dot(n,v)),2.6);
    float studio=smoothstep(.76,.79,r.y)*(1-smoothstep(.94,.97,r.y));
    float key=smoothstep(.89,.91,dot(r,normalize(float3(-.58,.67,-.46))));
    float stripe=pow(saturate(dot(r,normalize(float3(.17,.26,-.98)))),66.);
    float3 color=float3(.78,.91,.98);
    float alpha;
    if(_Kind==0 || _Kind==5){
     float t=saturate((.069-i.p.x)/2.406);
     float z=i.p.z*(_Kind==0?-1.:1.);
     // Wing-local coordinates keep the pattern continuous across the midline.
     float a=.365+.72*t-.25*t*t-1.9*max(t-.72,0.)*max(t-.72,0.);
     float b=.325+.26*t+.054*sin(t*6.28);
     float c=.33-.51*t+.58*t*t;
     float d=.335-.8*t+.665*t*t;
     float e=.34-1.3*t+.874*t*t;
     float v1=hairline(z-a,.0065)+hairline(z-b,.0036);
     float v2=hairline(z-c,.004)+hairline(z-d,.004)+hairline(z-e,.0035);
     float crossline=hairline(t-.48+.11*z,.0016)*step(d,z)*step(z,c)
                    +hairline(t-.685+.09*z,.0012)*step(e,z)*step(z,d);
     float veins=saturate(v1+v2+crossline);
     float3 film=.62+.105*cos(float3(.1,1.5,2.8)+5.*dot(n,v)+t*4.);
     color=lerp(float3(.67,.68,.60),film,.61)+studio*.19+fres*.21;
     color=lerp(color,float3(.25,.159,.08),veins*.89);
     alpha=.225+.15*fres+.19*studio+.48*veins;
     if(_FerEditorial>.5){
       color=lerp(.43,.93,saturate(.19*studio+.62*fres+.98*veins));
       alpha=.15+.21*fres+.15*studio+.57*veins;
     }
    }else if(_Kind==4){
     float h=i.p.x;
     float radius=length(i.p.yz);
     float edge=smoothstep(.273,.31,radius);
     float lip=smoothstep(.685,.718,h);
     color=lerp(float3(.16,.32,.40),float3(.5,.81,.88),saturate(fres+lip*.84));
     color=lerp(color,float3(.94,.985,1),saturate(1.35*key+studio*.55+stripe*1.7+lip*edge*.54));
     alpha=.39+edge*.19+fres*.33+lip*.14+stripe*.5;
     if(_FerEditorial>.5){
       float edgeLine=hairline(h-.708,.005)+hairline(h-.018,.004);
       float glint=pow(fres,1.75);
       color=.068+.108*lip+.043*edge+.69*glint+.78*edgeLine+.59*stripe+.24*key;
       alpha=.54+.39*glint+.36*edgeLine+.25*stripe;
     }
    }else if(_Kind==2){
     float glass=smoothstep(.15,.85,-n.y);
     color=lerp(float3(.84,.40,.036),float3(1.,.86,.46),glass);
     color=lerp(color,float3(1,.91,.62),fres);
     float sparkle=saturate(studio*.34+stripe*.95+key+.7*pow(saturate(-n.y),12.));
     color=lerp(color,float3(1,1,.99),sparkle);
     alpha=.65+.35*saturate(fres+sparkle);
     if(_FerEditorial>.5)color=lerp(color,float3(1.,.867,.56),.28);
    }else{
     float stripe2=hairline(r.y-.30,.035);
     color=lerp(float3(.38,.55,.62),float3(.87,.96,1),saturate(studio+fres+.66*stripe2+key));
     alpha=.088+fres*.68+.42*studio+.24*stripe2+.38*key;
     if(_Kind==3) alpha*=.5;
     if(_FerEditorial>.5){
       color=lerp(.18,1.,saturate(fres+studio+.72*stripe2+key));
       alpha*=(_Kind==3?.48:1.);
     }
    }
    return fixed4(color,saturate(alpha));
   }
   ENDCG
  }
  Pass {
   ZWrite Off Cull Back ColorMask A Blend Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "MacroDepth.cginc"
   struct v2f {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
   v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
   }
   float4 frag(v2f i):SV_Target{return float4(0.,0.,0.,AxialDepth(i.world));}
   ENDCG
  }
 }
}
