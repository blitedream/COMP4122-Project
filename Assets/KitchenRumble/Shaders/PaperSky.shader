Shader "KitchenRumble/PaperSky"
{
 Properties {
  _Top("Top", Color)=(0.46,0.64,0.82,1)
  _Horizon("Horizon", Color)=(0.73,0.68,0.61,1)
  _Spread("Spread", Range(0.2,3))=0.5
 }
 SubShader {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off
  ZWrite Off
  Pass {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _Top;
    half4 _Horizon;
    float _Spread;
   CBUFFER_END
   struct Varyings { float4 positionCS:SV_POSITION; float3 dir:TEXCOORD0; };
   Varyings Vert(float4 positionOS:POSITION) {
    Varyings o;
    o.positionCS=TransformObjectToHClip(positionOS.xyz);
    #if UNITY_REVERSED_Z
     o.positionCS.z=o.positionCS.w*0.000001;
    #else
     o.positionCS.z=o.positionCS.w*0.999999;
    #endif
    o.dir=positionOS.xyz;
    return o;
   }
   half4 Frag(Varyings i):SV_Target {
    float up=pow(saturate(normalize(i.dir).y),_Spread);
    return half4(lerp(_Horizon.rgb,_Top.rgb,up),1);
   }
   ENDHLSL
  }
 }
}
