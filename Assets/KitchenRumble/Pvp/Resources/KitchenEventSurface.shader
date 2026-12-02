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
            float2 CellHash(float2 cell)
            {
                float3 v = frac(cell.xyx * float3(.1031,.11369,.13787));
                v += dot(v, v.yzx + 19.19);
                return frac((v.xx + v.yz) * v.zy);
            }

            half4 FloodColor(float2 p, float3 view)
            {
                float2 from = p - _Origin.xz;
                float depth = _Origin.w-length(from) + .13*sin(3*p.x+2*p.y) + .08*sin(4*p.y);
                clip(depth);
                float2 along = float2(dot(from,_Flow.xz), dot(from,float2(_Flow.z,-_Flow.x)));
                float t = _Time.y;
                float wave = along.x*3.1 + sin(along.y*2.4+t*.57)*.48 - t*1.7;
                float streak = smoothstep(.85,.97,cos(wave)) *
                               smoothstep(.32,.8,cos(along.y*1.8+along.x*.31+t*.34));
                float small = smoothstep(.94,.995,cos(wave*1.9+.7)) *
                              smoothstep(.65,.93,sin(along.y*2.6-t*.26));
                float grazing = 1-saturate(view.y);
                float whitecap = 1-smoothstep(.015,.072,depth);
                float shallow = 1-smoothstep(.075,.34,depth);
                half3 water = lerp(half3(.032,.34,.46),half3(.11,.60,.63),shallow);
                float glint = max(whitecap*.88, saturate(streak*(.48+.38*grazing)+small*.26));
                return half4(lerp(water,half3(.72,.93,.98),glint), .34+.12*grazing+.33*glint);
            }

            // Stable ice plates. Each nearest pair defines a hairline with a dark lower lip.
            half4 IceColor(float2 p, float3 n, float3 view, float basinEdge)
            {
                float scale = lerp(.84,2.2,_Basin);
                float2 uv = p*scale;
                uv += .032*sin(uv.yx*8.7+sin(uv*3.5));
                float2 cell = floor(uv), f = frac(uv);
                float near1=9, near2=9;
                float2 seed=0;
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 neighbor=float2(x,y);
                    float2 h=CellHash(cell+neighbor);
                    float2 delta=neighbor+.16+.68*h-f;
                    float d=dot(delta,delta);
                    if(d<near1) { near2=near1; near1=d; seed=h; }
                    else near2=min(near2,d);
                }
                float gap=sqrt(near2)-sqrt(near1);
                float aa=max(.003,fwidth(gap)*.85);
                float variation=.56+.44*sin(dot(p,float2(2.7,3.5))+.28*sin(p.y*11));
                float core=(1-smoothstep(.004,.012+aa,gap))*variation;
                float shoulder=(1-smoothstep(.015,.036+aa,gap))*variation;
                float graze=1-abs(dot(n,view));
                float reflection = dot(p,float2(.69,.44)) + dot(view.xz,float2(.62,.28));
                float sheen=smoothstep(.72,.96,cos(reflection*2.55+seed.x*.45));
                float haze=smoothstep(.39,.79,near1)*.20+basinEdge*.45;
                half3 ice=lerp(half3(.15,.42,.62),half3(.37,.67,.77),seed.y*.85);
                ice+=half3(.08,.11,.12)*(sheen+.48*graze);
                ice=lerp(ice,half3(.045,.27,.46),shoulder*.66);
                ice=lerp(ice,half3(.84,.95,1),saturate(core+haze));
                return half4(ice, lerp(.34,.59,_Basin)+sheen*.075+shoulder*.18+haze*.15);
            }

            half4 Frag(Varyings i):SV_Target {
                clip(i.p.y-_MinY);
                half3 view=GetWorldSpaceNormalizeViewDir(i.p);
                if (_Water>.5) return FloodColor(i.p.xz,view);
                float basinEdge=0;
                if (_Basin>.5) {
                    float2 q=abs(i.bowl)-float2(.52,.22);
                    float shore=.19-length(max(q,0))-min(max(q.x,q.y),0);
                    clip(shore);
                    basinEdge=1-smoothstep(.008,.055,shore);
                }
                half3 n=normalize(i.n);
                float2 p=i.p.xz;
                if(abs(n.y)<.5) p=float2(abs(n.x)>.5?i.p.z:i.p.x,i.p.y);
                return IceColor(p,n,view,basinEdge);
            }
            ENDHLSL
        }
    }
}
