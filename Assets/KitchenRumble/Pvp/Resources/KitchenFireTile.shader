Shader "KitchenRumble/Fire on tile"
{
    Properties { _Molten ("Projectile", Float) = 0 }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Molten;
            CBUFFER_END
            struct A {float3 p:POSITION; float2 uv:TEXCOORD0;float3 n:NORMAL;};
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 n:TEXCOORD2;};
            V Vert(A v) {
                V o;o.p=TransformObjectToHClip(v.p);o.world=TransformObjectToWorld(v.p);o.uv=v.uv;o.n=TransformObjectToWorldNormal(v.n);return o;
            }
            half4 Frag(V i):SV_Target {
                float2 p=i.world.xz;
                float t=_Time.y;
                float heat=.5+.25*sin(11*p.x+2*sin(5*p.y+t)+t*2)+.25*sin(7*p.y-6*p.x+1.4*t);
                if(_Molten>.5) {
                    float core=dot(normalize(i.n),normalize(float3(-.35,1,-.46)))+.35*heat;
                    return half4(lerp(half3(1,.18,.012),half3(1,.89,.27),smoothstep(-.06,.63,core)),1);
                }
                float2 edge=min(i.uv,1-i.uv);
                float border=smoothstep(.002,.035,min(edge.x,edge.y));
                half3 bed=lerp(half3(.32,.055,.025),half3(.98,.36,.025),smoothstep(.25,.68,heat));
                bed=lerp(bed,half3(1,.76,.12),smoothstep(.72,.86,heat));
                return half4(bed,border*(.50+.27*heat));
            }
            ENDHLSL
        }
    }
}
