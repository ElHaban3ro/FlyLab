Shader "FlyLab/Cranial" {
 SubShader {
  Cull Off ZWrite Off ZTest Always Blend One One
  CGINCLUDE
  #include "UnityCG.cginc"
  float4x4 _BrainToClip;
  float3 _FromLens;
  float _Pixel, _Oblique;
  float4 Project(float3 p) {
   float4 pos=mul(_BrainToClip,float4(p,1));
   // The optical projection integrates the volume in depth. Opaque
   // occlusion is resolved later by the actual CT shell's depth test.
   pos.z=pos.w*.5;
   return pos;
  }
  float brightness(float3 p){
   return lerp(.37,1.12,saturate(.54+dot(p,_FromLens)/lerp(280.,640.,_Oblique)))
          *lerp(1.,.59,_Oblique*_Oblique);
  }
  float3 tint(float3 p){
   return lerp(float3(.12,.78,1.),float3(.4,.53,1.),saturate(.5+p.x/575.));
  }
  ENDCG
  Pass {
   CGPROGRAM
   #pragma target 4.5
   #pragma vertex vert
   #pragma fragment frag
   struct v2f {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 c:TEXCOORD1;};
   v2f vert(appdata_base v) {
    v2f o;
    o.pos=Project(v.vertex.xyz);
    o.n=v.normal;
    o.c=tint(v.vertex.xyz)*brightness(v.vertex.xyz);
    return o;
   }
   float4 frag(v2f i):SV_Target{
    float fres=pow(1.-saturate(abs(dot(normalize(i.n),_FromLens))),2.65);
    return float4(i.c*(.026+.215*fres),0.);
   }
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma target 4.5
   #pragma vertex vert
   #pragma fragment frag
   StructuredBuffer<float4> _Points;
   float _Cloud;
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 c:TEXCOORD1;};
   v2f vert(uint id:SV_VertexID,uint index:SV_InstanceID){
    float4 site=_Points[_Cloud>.5?index*3:index];
    float3 p=site.xyz;
    float2 uv=id==0?float2(-1.733,-1.):id==1?float2(1.733,-1.):float2(0.,2.);
    v2f o;
    o.pos=Project(p);
    float radius=_Cloud<-.5?1.35+site.w*2.72:(_Cloud>.5?.91:1.35);
    o.pos.xy+=uv*(_Pixel*radius)*o.pos.w;
    o.uv=uv;
    o.c=_Cloud<-.5?float3(.66,1.14,1.6)*site.w:tint(p)*brightness(p)*(_Cloud>.5?.051:.189);
    return o;
   }
   float4 frag(v2f i):SV_Target {
    float w=1.-smoothstep(.035,.94,length(i.uv));
    return float4(i.c*w,0.);
   }
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma target 4.5
   #pragma vertex vert
   #pragma fragment frag
   StructuredBuffer<float> _Branches;
   struct v2f {float4 pos:SV_POSITION;float3 c:TEXCOORD0;};
   v2f vert(uint id:SV_VertexID,uint index:SV_InstanceID){
    int j=index*7+id*3;
    float3 p=float3(_Branches[j],_Branches[j+1],_Branches[j+2]);
    v2f o;
    o.pos=Project(p);
    o.c=lerp(tint(p),float3(.74,1.,1.),.34)*brightness(p)*.167;
    return o;
   }
   float4 frag(v2f i):SV_Target { return float4(i.c,0.); }
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma target 4.5
   #pragma vertex vert
   #pragma fragment frag
   StructuredBuffer<float> _Branches;
   float4 _Ink;
   float _Width;
   struct v2f {float4 pos:SV_POSITION;float off:TEXCOORD0;float3 c:TEXCOORD1;};
   v2f vert(uint id:SV_VertexID,uint index:SV_InstanceID){
    int j=index*7;
    float3 p=float3(_Branches[j],_Branches[j+1],_Branches[j+2]);
    float3 q=float3(_Branches[j+3],_Branches[j+4],_Branches[j+5]);
    float4 a=Project(p), b=Project(q);
    float2 axis=b.xy/b.w-a.xy/a.w;
    float2 dir=axis/max(length(axis),1.e-8);
    float2 normal=float2(-dir.y,dir.x);
    float side=(id==0 || id==2 || id==3)?-1.:1.;
    float along=(id==2 || id==3 || id==4)?1.:0.;
    v2f o;
    o.pos=lerp(a,b,along);
    o.pos.xy+=(dir*(along-.5)*.92+normal*side*_Width)*_Pixel*o.pos.w;
    o.off=side;
    o.c=_Ink.rgb*_Ink.a;
    return o;
   }
   float4 frag(v2f i):SV_Target{
    return float4(i.c*(1.-smoothstep(.02,.99,abs(i.off))),0.);
   }
   ENDCG
  }
 }
}
