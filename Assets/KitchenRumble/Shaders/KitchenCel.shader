Shader "KitchenRumble/Cel"
{
 Properties {
  [MainTexture] _BaseMap("Texture", 2D) = "white" {}
  [MainColor] _BaseColor("Color", Color)=(1,1,1,1)
  _Cutoff("Alpha Cutoff", Range(0,1))=.5
  _Cull("Cull", Float)=2
  _Smoothness("Smoothness", Range(0,1))=.3
 }
 SubShader {
  Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
  Pass {
   Name "CelForward"
   Tags {"LightMode"="UniversalForward"}
   Cull [_Cull]
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap);
   SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    float _Cutoff;
    float _Cull;
    float _Smoothness;
   CBUFFER_END
   struct A {float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0;};
   struct V {float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float3 positionWS:TEXCOORD1; float2 uv:TEXCOORD2;};
   V Vert(A i) {
    V o;
    o.positionWS=TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.positionWS);
    o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.uv=TRANSFORM_TEX(i.uv, _BaseMap);
    return o;
   }
   half4 Frag(V i, FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target {
    half4 albedo=SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv)*_BaseColor;
    clip(albedo.a-_Cutoff);
    half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(facing,1,-1);
    Light light=GetMainLight();
    half ndl=dot(n,light.direction);
    half band=ndl<-.12?.56:(ndl<.38?.78:1.04);
    half3 tint=ndl<-.12?half3(.77,.86,1):half3(1,.98,.91);
    half3 viewDir=normalize(GetWorldSpaceViewDir(i.positionWS));
    half spec=step(.96,dot(n,normalize(light.direction+viewDir)))*_Smoothness*.3;
    return half4(saturate(albedo.rgb*tint*band+spec),1);
   }
   ENDHLSL
  }
 }
}
