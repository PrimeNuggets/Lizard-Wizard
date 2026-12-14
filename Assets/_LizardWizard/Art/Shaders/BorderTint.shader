Shader "UI/BorderTint"
{
    Properties
    {
        _TintColor("Tint Color", Color) = (1, 0, 0, 1)
        _Intensity("Intensity", Range(0,1)) = 0
        _Thickness("Thickness", Range(0.01, 1)) = 0.33
        _Softness("Softness", Range(0.1, 5)) = 2
    }

    SubShader
    {
        Tags {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct v2f {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            fixed4 _TintColor;
            float _Intensity;
            float _Thickness;
            float _Softness;

            v2f vert(appdata v) {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                float2 uv = abs(i.uv * 2.0 - 1.0);
                float edge = max(uv.x, uv.y);
                float tint = smoothstep(1.0 - _Thickness, 1.0, edge);
                tint = pow(tint, _Softness);
                return fixed4(_TintColor.rgb, tint * _Intensity * _TintColor.a);
            }
            ENDCG
        }
    }
}
