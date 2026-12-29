Shader "FlyLab/Matte" {
 Properties { _MainTex ("Radiance",2D)="black" {} _White ("White backing",2D)="white" {} }
 SubShader { Pass {
  Cull Off ZWrite Off ZTest Always
  CGPROGRAM
  #pragma target 3.5
  #pragma vertex vert_img
  #pragma fragment frag
  #include "UnityCG.cginc"
  sampler2D _MainTex, _White;
  float _Atlas, _Glass, _Black;
  float4 frag(v2f_img i):SV_Target{
    float4 b=tex2D(_MainTex,i.uv);
    float peak=max(b.r,max(b.g,b.b));
    float a;
    if(_Atlas>.5){
      // Additive brain projections have no material surface. Keep the
      // internal shadows and make the thin light at the rim translucent.
      a=max(peak,min(b.a,sqrt(2.25*peak)));
    } else {
      // Both passes have the same depth plane. The contribution of the
      // background gives coverage including refraction, membranes and blur.
      float3 w=tex2D(_White,i.uv).rgb;
      a=max(peak,1.-dot(saturate(w-b.rgb),float3(.3333333,.3333333,.3333333)));
    }
    float fade=_Glass>.5 ? 1.-smoothstep(.905,.997,i.uv.x):1.;
    if(_Black>.5)return float4(b.rgb*fade,1.);
    return a<.002 ? 0.:float4(b.rgb/a,a*fade);
  }
  ENDCG
 } }
}
