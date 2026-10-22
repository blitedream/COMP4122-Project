Shader "KitchenRumble/Ink"
{
 Properties { _InkColor("Ink",Color)=(.035,.055,.065,1) _Width("Pixels",Float)=1.25 }
 SubShader {
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-1"}
  Pass {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Cull Front
   ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _InkColor;float _Width;
   CBUFFER_END
   struct A {float4 vertex:POSITION;float3 normal:NORMAL;};
   float4 Vert(A i):SV_POSITION {
    float3 p=TransformObjectToWorld(i.vertex.xyz);
    float3 n=TransformObjectToWorldNormal(i.normal);
    float4 clip=TransformWorldToHClip(p);
    float4 adjacent=TransformWorldToHClip(p+n*.02);
    float2 direction=adjacent.xy/max(.001,adjacent.w)-clip.xy/max(.001,clip.w);
    direction=normalize(direction+float2(.000001,.000001));
    clip.xy+=direction*_Width*2/_ScreenParams.xy*clip.w;
    return clip;
   }
   half4 Frag():SV_Target{return _InkColor;}
   ENDHLSL
  }
 }
}
