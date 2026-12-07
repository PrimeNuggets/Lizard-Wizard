//-- the hover spell under his feet. pointy front and back, see-through edges, ripples moving through it
//-- https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/writing-shaders-urp-basic-unlit-structure.html
Shader "LizardWizard/HoverAura"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.62, 0.97, 1, 1)
        _OuterColor ("Outer Color", Color) = (0.04, 0.76, 1, 0.96)
        _Falloff ("Edge Feather", Range(0.1, 1)) = 0.42
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _OuterColor;
                half _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 viewDirOS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;

                //-- pinch the front and back into points so it doesnt look like a round blob
                float zNorm = saturate(abs(p.z) * 2.0);
                float tipPinch = lerp(1.0, 0.18, zNorm * zNorm);
                p.x *= tipPinch;
                //-- small ridge top and bottom so it has some thickness without looking puffy
                p.y = sign(p.y) * pow(abs(p.y * 2.0), 0.78) * 0.5 * lerp(1.0, 0.35, zNorm * zNorm);

                float t = _Time.y * 5.0;
                float w = sin(p.z * 12.0 - t) * cos(p.x * 10.0 + t * 0.7) * 0.02;
                p += IN.normalOS * w;

                OUT.positionHCS = TransformObjectToHClip(p);
                OUT.posOS = p;
                OUT.normalOS = IN.normalOS;
                OUT.viewDirOS = TransformWorldToObject(GetCameraPositionWS()) - p;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half ndv = saturate(abs(dot(normalize(IN.normalOS), normalize(IN.viewDirOS))));

                half outerEdge = smoothstep(0.0h, _Falloff, ndv);
                half innerRim = exp(-pow((ndv - 0.42h) / 0.18h, 2.0h));
                half flow = 0.88h + 0.12h * sin(IN.posOS.z * 18.0h + _Time.y * 9.0h + sin(IN.posOS.x * 10.0h));
                half bottomFade = smoothstep(-0.48h, -0.08h, IN.posOS.y);

                half3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, saturate(innerRim * 0.85h + ndv * 0.4h)) * flow;
                half alpha = outerEdge * bottomFade * lerp(0.72h, 0.98h, innerRim) * _OuterColor.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
