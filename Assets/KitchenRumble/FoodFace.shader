Shader "KitchenRumble/FoodFace"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font", 2D) = "white" {}
        _TextureSampleAdd ("Texture Sample Add", Vector) = (1, 1, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _TextureSampleAdd;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.texcoord) + (half4)_TextureSampleAdd;
                half coverage = tex.a;
                // Some font atlases store the ink in the color and leave a solid white plate in the alpha.
                half ink = saturate(1.0h - dot(tex.rgb, half3(0.299h, 0.587h, 0.114h)));
                half plate = step(0.97h, tex.a) * step(0.08h, ink);
                coverage = lerp(coverage, ink, plate);
                clip(coverage - 0.4h);
                return fixed4(i.color.rgb, coverage * i.color.a);
            }
            ENDCG
        }
    }
}
