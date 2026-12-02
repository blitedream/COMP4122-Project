Shader "KitchenRumble/Patty Sear"
{
    Properties {
        _BaseMap ("Cooked palette", 2D) = "white" {}
        _Charred ("Charred", Float) = 0
        _CookProgress ("Time in pan", Range(0,1)) = 0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "KitchenCelLighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _CookProgress;
                float _Charred;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half side : TEXCOORD3; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.side = -input.normalOS.y;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                if (_Charred > .5)
                {
                    half grain = saturate(dot(albedo, half3(.4,.45,.15)) * 1.9 + input.normalWS.y * .12);
                    return half4(lerp(half3(.018,.013,.012),half3(.115,.069,.050),grain),1);
                }
                half t = saturate(_CookProgress);
                half opacity = smoothstep(0, 1, t + t * (1 - t) * input.side * .65h);
                return half4(KitchenCelColor(albedo, normalize(input.normalWS), input.positionWS, 0), opacity);
            }
            ENDHLSL
        }
    }
}
