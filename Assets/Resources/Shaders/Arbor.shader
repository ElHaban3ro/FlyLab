Shader "FlyLab/Arbor" {
 SubShader { Pass {
  ZTest Always Cull Off ZWrite Off Blend One OneMinusSrcColor
  CGPROGRAM
  #pragma target 4.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  StructuredBuffer<float> _Branches;
  StructuredBuffer<int> _Last, _Type;
  float4 _FlyMotion[7];
  float _Scale, _Strength,_FerEditorial;
  int _TimeStep, _Selected, _Peer, _View;
  struct v2f {float4 pos:SV_POSITION;float2 dist:TEXCOORD0;float4 color:TEXCOORD1;};
  v2f vert(uint id:SV_VertexID,uint index:SV_InstanceID) {
    int j=index*7;
    float3 p=float3(_Branches[j],_Branches[j+1],_Branches[j+2]);
    float3 q=float3(_Branches[j+3],_Branches[j+4],_Branches[j+5]);
    int k=(int)_Branches[j+6];
    int type=_Type[k];
    float age=float(_TimeStep-_Last[k]);
    float fade=saturate(1.-age/205.);
    float warm=saturate(1.-age/600.);
    bool focus=(k==_Selected);
    float4 a=UnityWorldToClipPos(p),b=UnityWorldToClipPos(q);
    float2 axis=(b.xy-a.xy)*_ScreenParams.xy;
    float len=max(length(axis),.0001);
    float2 dir=axis/len;
    float2 normal=float2(-dir.y,dir.x);
    float3 rgb=type==1?float3(1.,.53,.09):type==2?float3(.09,1.,.74):type==3?float3(1.,.17,.42):float3(.28,.69,1.);
    if(type>=4)rgb=_FlyMotion[max(0,type-4)].rgb;
    float strength=type==1?.009:type>1?.023:.085;
    float w=type>1?1.14:.82;
    strength+=warm*(type==1?.037:.103)+fade*fade*(type>0?.19:.16);
    rgb=lerp(float3(.28,.49,.71),rgb,saturate(warm*1.8));
    if(focus){w=1.34;strength+=.031+fade*.1;}
    if(type>=4 && focus){
      rgb=lerp(rgb,_FlyMotion[max(0,type-4)].rgb,.62);
      strength+=.055;w=1.57;
    }
    if(_View==3){
      w=.73;
      rgb=float3(.25,.63,1.);
      strength=.012+.042*saturate(1.-age/20.);
    }
    if(_View==2){
      rgb=type==1?float3(1.,.53,.09):type==2?float3(.09,1.,.74):type==3?float3(1.,.17,.42):float3(.28,.69,1.);
      if(type>=4)rgb=_FlyMotion[max(0,type-4)].rgb;
      w=1.31;
      strength=.36+fade*.33;
      if(_Peer>=0)rgb=focus?float3(.1,.85,.99):float3(1.,.32,.49);
      else if(type==0)rgb=float3(.34,.80,1.);
      float z=mul(UNITY_MATRIX_V,float4(p,1.)).z;
      strength*=lerp(.68,1.,saturate((z+1290.)/170.));
    }
    if(_FerEditorial>.5 && _View<2){
      float3 lit=type==0?float3(1.,1.,1.):rgb;
      rgb=lerp(float3(.66,.66,.66),lit,saturate(warm*1.9));
      if(_View==0)strength*=lerp(.19,.94,saturate(warm*2.));
    }
    float side=(id==0 || id==2 || id==3)?-1.:1.;
    float along=(id==2 || id==3 || id==4)?1.:0.;
    v2f o; o.pos=lerp(a,b,along);
    o.pos.xy+=(dir*(along-.5)*.86+normal*side*w)*2.*_Scale/_ScreenParams.xy;
    o.dist=float2(side,along);
    o.color=float4(rgb,strength*_Strength);
    return o;
  }
  float4 frag(v2f i):SV_Target{
    float weight=1.-smoothstep(.02,.97,abs(i.dist.x));
    return float4(i.color.rgb*weight*i.color.a,_FerEditorial*saturate(weight*4.));
  }
  ENDCG
 } }
}
