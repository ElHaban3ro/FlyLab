Shader "FlyLab/Fruit" {
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Tags {"LightMode"="ForwardBase"}
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap novertexlight
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   #include "MacroDepth.cginc"
   float _FerEditorial;
   struct v2f{float4 pos:SV_POSITION;float3 local:TEXCOORD0;float3 w:TEXCOORD1;float3 n:TEXCOORD2;SHADOW_COORDS(3)};
   v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.w=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.n=UnityObjectToWorldNormal(v.normal);o.local=v.vertex.xyz;
    TRANSFER_SHADOW(o)
    return o;
   }
   float random(float2 p) {
     float3 h=frac(p.xyx*.1031);h+=dot(h,h.yzx+33.33);return frac((h.x+h.y)*h.z);
   }
   float flecks(float2 p,float limit){
     float2 a=floor(p),r=frac(p)-.5;
     r+=(float2(random(a+.67),random(a+.12))-.5)*.65;
     return (1.-smoothstep(.018,.11,length(r)))*step(limit,random(a));
   }
   fixed4 frag(v2f i):SV_Target{
     float2 p=i.local.xz;
     float r=length(p);
     float3 v=normalize(_WorldSpaceCameraPos-i.w);
     float3 n=normalize(i.n);
     float3 reflected=reflect(-v,n);
     float fres=pow(1.-saturate(dot(n,v)),4.);
     float depth=sqrt(saturate(1.-r*r));
     float ring=exp(-abs(r-.987)*145.);
     float sparkle=pow(saturate(dot(reflected,normalize(float3(-.38,.62,.72)))),78.);
     float box=smoothstep(.98,.996,dot(reflected,normalize(float3(.51,.47,.74))));
     float strip=smoothstep(.013,.001,abs(reflected.x+.38))*smoothstep(.11,.4,reflected.y);
     float3 color=lerp(float3(1.,.791,.344),float3(.812,.391,.068),depth);
     color+=.086*sin(p.x*3+p.y*2)*depth;
     color+=float3(.18,.116,.017)*ring;
     color+=float3(.1,.21,.06)*flecks(p*16,.83)-float3(.22,.13,.023)*flecks(p*24,.94);
     color*=.59+.41*SHADOW_ATTENUATION(i);
     color=lerp(color,float3(1.,.975,.77),.32*fres);
     color+=float3(1.,.99,.91)*(.65*sparkle+.25*box+.37*strip+.11*ring);
     if(_FerEditorial>.5) {
        float glow=.42+.49*(1.-depth)+.23*fres;
        float3 nectar=lerp(float3(.57,.375,.132),float3(1.,.886,.627),saturate(glow));
        color=lerp(color,nectar,.71);
        color+=float3(1.,.96,.91)*(.49*sparkle+.6*strip+.59*ring+.17*box);
        color+=.08*saturate(dot(n,normalize(float3(-.8,.2,.35))));
     }
     return float4(color,AxialDepth(i.w));
   }
   ENDCG
  }
 }
}
