Shader "KitchenRumble/Cel"
{
 Properties {
  [MainTexture] _BaseMap("Texture", 2D) = "white" {}
  [MainColor] _BaseColor("Color", Color)=(1,1,1,1)
  _Cutoff("Alpha Cutoff", Range(0,1))=.5
  _Cull("Cull", Float)=2
  _Smoothness("Smoothness", Range(0,1))=.3
  _InkColor("Ink", Color)=(.07,.05,.045,1)
  _Width("Ink Width", Float)=1.6
  [HideInInspector] _PortraitLight("Portrait Light", Float)=0
 }
 SubShader {
  Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
  Pass {
   Name "Ink"
   Tags {"LightMode"="SRPDefaultUnlit"}
   Cull Front
   ZWrite On
   HLSLPROGRAM
   #pragma vertex InkVert
   #pragma fragment InkFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    float _Cutoff;
    float _Cull;
    float _Smoothness;
    half4 _InkColor;
    float _Width;
    float _PortraitLight;
   CBUFFER_END
   struct IA {float4 vertex:POSITION; float3 normal:NORMAL;};
   float4 InkVert(IA i):SV_POSITION {
    float3 p=TransformObjectToWorld(i.vertex.xyz);
    float3 n=TransformObjectToWorldNormal(i.normal);
    float4 clipPos=TransformWorldToHClip(p);
    float4 adjacent=TransformWorldToHClip(p+n*.02);
    float2 direction=adjacent.xy/max(.001,adjacent.w)-clipPos.xy/max(.001,clipPos.w);
    direction=normalize(direction+float2(.000001,.000001));
    clipPos.xy+=direction*_Width*2/_ScreenParams.xy*clipPos.w;
    return clipPos;
   }
   half4 InkFrag():SV_Target {return _InkColor;}
   ENDHLSL
  }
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
    half4 _InkColor;
    float _Width;
    float _PortraitLight;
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
    half3 toView=normalize(GetWorldSpaceViewDir(i.positionWS));
    half ndl=lerp(dot(n,light.direction),dot(n,toView),saturate(_PortraitLight));
    half lit=step(.02,ndl);
    half3 color=albedo.rgb*lerp(half3(.52,.49,.45),1,lit);
    return half4(saturate(color),1);
   }
   ENDHLSL
  }
 }
}
