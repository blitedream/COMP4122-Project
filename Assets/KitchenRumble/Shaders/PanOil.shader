Shader "KitchenRumble/Pan Oil"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct VertexInput { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 viewXZ : TEXCOORD1;
            };

            Varyings Vert(VertexInput input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * 2.0 - 1.0;
                float3 viewWS = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(input.positionOS.xyz));
                output.viewXZ = TransformWorldToObjectDir(viewWS).xz;
                return output;
            }

            float Glint(float2 p, float length, float thickness)
            {
                float along = abs(p.x) / length;
                float distanceToLine = abs(p.y) + thickness * along * along;
                float aa = max(fwidth(distanceToLine), .002);
                return (1.0 - smoothstep(thickness * .30, thickness + aa, distanceToLine))
                    * (1.0 - smoothstep(.45, 1.0, along));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                // Let the cast-iron surface show through. Only the reflected light draws the oil.
                float coverage = 1.0 - smoothstep(.80, .98, length(input.uv));
                clip(coverage - .001);
                float2 p = input.uv + input.viewXZ * .20;
                p.y += p.x * .25 + .055 * p.x * p.x + .018 * sin(p.x * 6.0 + t * .7);
                float glints = Glint(p - float2(-.30, .21), .32, .011)
                    + Glint(p - float2(.12, .18), .12, .008)
                    + .65 * Glint(p - float2(.35, -.27), .18, .012);
                float broad = exp2(-4.0 * dot(p * float2(1.15, 2.0), p * float2(1.15, 2.0)));
                half3 reflection = lerp(half3(.33,.36,.36), half3(.92,.92,.81), saturate(glints));
                float alpha = .016 + .044 * broad + .45 * glints;
                return half4(reflection, coverage * alpha);
            }
            ENDHLSL
        }
    }
}
