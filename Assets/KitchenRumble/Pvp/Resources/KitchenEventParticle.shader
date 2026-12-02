Shader "KitchenRumble/Event Particle"
{
    Properties { _Shape ("Sprite shape", Float) = 0 }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shape;
            CBUFFER_END
            struct A { float4 pos:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            V Vert(A v) { V o; o.pos=TransformObjectToHClip(v.pos.xyz);o.uv=v.uv*2-1;o.tint=v.tint;return o; }
            half4 Frag(V i):SV_Target {
                float2 p=i.uv;
                float edge=length(p);
                if (_Shape==1) {
                    p.x=(p.x-.12*sin(p.y*3))*lerp(.9,2.6,saturate(p.y));
                    edge=length(float2(p.x,p.y*1.02));
                }
                if (_Shape==2) edge=abs(p.x)*1.45+abs(p.y);
                if (_Shape==3) edge=abs(length(p)-.7)*5.2;
                if (_Shape==4) edge=length(float2(p.x*1.2,p.y));
                float alpha=1-smoothstep(_Shape==0?.15:.7,1,edge);
                clip(alpha-.004); return half4(i.tint.rgb,alpha*i.tint.a);
            }
            ENDHLSL
        }
    }
}
