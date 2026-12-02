Shader "KitchenRumble/Basin Water"
{
    Properties
    {
        _Tap ("Tap impact (local)", Vector) = (0,-.26,0,0)
        _Washing ("Washing", Float) = 0
        _Splash ("Entry position and time", Vector) = (0,0,-1000,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tap, _Splash;
                float _Washing;
            CBUFFER_END
            struct Attributes { float3 p : POSITION; };
            struct Varyings { float4 clipPos : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clipPos = TransformObjectToHClip(v.p);
                o.p = v.p.xy;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Measured inside the original rounded metal rim.
                float2 p = i.p * float2(1.42, .82);
                float2 corner = abs(p) - float2(.52, .22);
                float shore = .19 - length(max(corner, 0)) - min(max(corner.x, corner.y), 0);
                clip(shore);
                float t = _Time.y;
                float sweep = p.x + .43*p.y + .026*sin(17*p.y + t*.85);
                float gleam = (1 - smoothstep(.025,.065,abs(sweep + .25))) *
                              smoothstep(.04,.20,shore) * (.72 + .28*sin(p.y*14-t));
                float distanceToTap = length((i.p-_Tap.xy)*float2(1.42,.82));
                float wave = .5 + .5*cos(distanceToTap*50 - t*7);
                float ripple = _Washing * smoothstep(.88,.99,wave) *
                               (1 - smoothstep(.08,.49,distanceToTap)) * smoothstep(0,.035,shore);
                float edge = 1 - smoothstep(.008,.025,shore);
                float age = t - _Splash.z;
                float2 d = (i.p-_Splash.xy)*float2(1.42,.82);
                float radius = .03 + age*_Splash.w;
                float entry = (1-smoothstep(.007,.025,abs(length(d)-radius))) *
                    saturate(1-age/.5) * step(0,age) * smoothstep(.0,.03,shore);
                float light = saturate(edge*.42 + gleam*.58 + ripple*.9 + entry);
                return half4(lerp(half3(.06,.56,.66),half3(.80,.98,1),light), .67 + .22*light);
            }
            ENDHLSL
        }
    }
}
