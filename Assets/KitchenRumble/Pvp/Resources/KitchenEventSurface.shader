Shader "KitchenRumble/Event Surface"
{
    Properties {
        _Origin ("Spill origin and radius", Vector) = (0,0,0,4)
        _Flow ("Flow direction", Vector) = (0,0,1,0)
        _Water ("Water", Float) = 0
        _Basin ("Clip to basin", Float) = 0
        _MinY ("Lowest frost height", Float) = -65536
    }
    SubShader {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Origin, _Flow;
                float _Water, _Basin, _MinY;
            CBUFFER_END
            struct Attributes {float3 pos:POSITION; float3 normal:NORMAL;};
            struct Varyings {float4 clipPos:SV_POSITION; float3 p:TEXCOORD0; half3 n:TEXCOORD1; float2 bowl:TEXCOORD2;};
            Varyings Vert(Attributes v) {
                Varyings o; o.p=TransformObjectToWorld(v.pos); o.clipPos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(v.normal); o.bowl=v.pos.xy*float2(1.42,.82); return o;
            }
            half4 Frag(Varyings i):SV_Target {
                clip(i.p.y-_MinY);
                if (_Basin>.5) {
                    float2 q=abs(i.bowl)-float2(.52,.22);
                    clip(.19-length(max(q,0))-min(max(q.x,q.y),0));
                }
                float2 p=i.p.xz;
                if (_Water>.5) {
                    float2 from=p-_Origin.xz;
                    float depth=_Origin.w-length(from)+.12*sin(4*p.x+3*p.y)+.09*sin(5*p.y);
                    clip(depth);
                    float t=dot(from,_Flow.xz)*5-_Time.y*4.2;
                    float wave=cos(t+1.15*sin(dot(p,float2(2.5,1.7))+_Time.y*.8));
                    float crest=smoothstep(.89,.98,wave)*smoothstep(.1,.72,cos(dot(p,float2(-1.4,2.3))-1.5*_Time.y));
                    float foam=max(crest,1-smoothstep(.025,.075,depth));
                    return half4(lerp(half3(.035,.49,.68),half3(.85,1,1),foam), .51+.36*foam);
                }
                // Three families of short crystalline seams with a glint crossing each facet.
                if(abs(i.n.y)<.5) p=float2(abs(i.n.x)>.5?i.p.z:i.p.x,i.p.y);
                p+=.12*sin(p.yx*2.3);
                float2 a=mul(float2x2(.94,-.34,.34,.94),p)*1.5;
                float3 bands=frac(float3(a.x,a.y,(a.x+a.y)*.73));
                float3 seams=min(bands,1-bands);
                float seam=1-smoothstep(.007,.025,min(seams.x,min(seams.y,seams.z)));
                float segment=smoothstep(.05,.7,sin(a.x*3.1+a.y*4.7));
                float glint=pow(saturate(.5+.5*cos(a.x*2.2-a.y*1.6-_Time.y*.55)),18);
                float crystal=max(seam*segment,glint*.33);
                return half4(lerp(half3(.22,.63,.84),half3(.87,.98,1),crystal), max(_Basin*.70,.38+.38*crystal));
            }
            ENDHLSL
        }
    }
}
