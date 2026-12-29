Shader "FlyLab/Neuropil" {
 SubShader { Pass {
  Cull Back ZTest Always ZWrite Off Blend One OneMinusSrcColor
  CGPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  float _Density,_FerEditorial;
  struct v2f {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 p:TEXCOORD1;};
  v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.n=mul((float3x3)UNITY_MATRIX_V,v.normal);o.p=v.vertex.xyz;return o;
  }
  float4 frag(v2f i):SV_Target {
    float angle=abs(normalize(i.n).z);
    float fres=pow(1.-saturate(angle),2.8);
    float3 top=lerp(float3(.22,.42,.64),float3(.38,.63,.78),saturate(.55+i.p.y/265.));
    if(_FerEditorial>.5)
       return float4(float3(.84,.84,.845)*(.022+.165*fres)*_Density,1.);
    return float4(top*(.037+.24*fres)*_Density,0.);
  }
  ENDCG
 } }
}
