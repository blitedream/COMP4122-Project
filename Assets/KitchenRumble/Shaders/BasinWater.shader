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
            struct Varyings { float4 clipPos : SV_POSITION; float2 p : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.p);
                o.clipPos = TransformWorldToHClip(o.world);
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
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float grazing = (1 - saturate(view.y)) * (1 - saturate(view.y));
                // Broad broken reflections follow the water, with smaller ripples across them.
                float2 motion = float2(sin(p.y*11.0 + t), sin(p.x*6.0 - t*.8));
                float band = p.x + p.y*.65 + .018*motion.x + .034*motion.y + view.x*.055;
                float highlight = (1-smoothstep(.018,.031,abs(band+.26))) *
                                  smoothstep(-.30,-.12,p.y) * (1-smoothstep(.07,.21,p.y));
                float echo = (1-smoothstep(.006,.014,abs(band+.20))) *
                             smoothstep(-.23,-.14,p.y) * (1-smoothstep(-.05,.045,p.y));
                float gleam = max(highlight, echo);
                float2 bed = p*float2(14,21) + motion*.45;
                float caustic = 1-smoothstep(.025,.15,abs(sin(bed.x+t*.48) + .84*sin(bed.y-t*.36)));
                float depth = smoothstep(.012,.22,shore);
                float tapDistance = length((i.p-_Tap.xy)*float2(1.42,.82));
                float wave = cos(tapDistance*52-t*7);
                float ripple = _Washing * smoothstep(.87,.98,wave) *
                               (1-smoothstep(.07,.50,tapDistance));
                float meniscus = 1-smoothstep(.008,.026,shore);
                float age = t - _Splash.z;
                float2 d = (i.p-_Splash.xy)*float2(1.42,.82);
                float radius = .03 + age*_Splash.w;
                float entry = (1-smoothstep(.007,.025,abs(length(d)-radius))) *
                    saturate(1-age/.5) * step(0,age) * smoothstep(.0,.03,shore);
                half3 water = lerp(half3(.10,.62,.65),half3(.020,.36,.46),depth);
                water += half3(.05,.14,.11)*caustic*depth + half3(.07,.12,.13)*grazing;
                float glint = max(meniscus*.62, max(gleam*.82, max(ripple*.87,entry)));
                return half4(lerp(water,half3(.78,.97,1),glint),.43+.16*depth+.28*glint);
            }
            ENDHLSL
        }
    }
}
