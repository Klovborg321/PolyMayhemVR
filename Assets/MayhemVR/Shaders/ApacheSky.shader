Shader "Mayhem/Apache Sky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.12, 0.32, 0.62, 1)
        _HorizonColor ("Horizon", Color) = (0.98, 0.62, 0.36, 1)
        _SunColor ("Sun", Color) = (1.0, 0.82, 0.5, 1)
        _SunDir ("Sun Direction", Vector) = (0.3, 0.5, -0.8, 0)
        _Night ("Night", Range(0, 1)) = 0
        _StarStrength ("Stars", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ApacheSky"
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma vertex SkyVert
            #pragma fragment SkyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _HorizonColor;
                float4 _SunColor;
                float4 _SunDir;
                float _Night;
                float _StarStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SkyVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 SkyFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.direction);
                float up = saturate(dir.y);
                half3 colour = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, 0.55));
                float3 sunDir = normalize(_SunDir.xyz);
                float sun = saturate(dot(dir, sunDir));
                colour += _SunColor.rgb * (pow(sun, 900.0) * 3.5 + pow(sun, 18.0) * 0.18);
                // A thin warm band where the sun meets the sea.
                colour += _SunColor.rgb * pow(saturate(1.0 - abs(dir.y) * 8.0), 8.0) * pow(sun, 4.0) * 0.25;

                float starField = 0;
                if (_StarStrength > 0.001 && dir.y > 0.02)
                {
                    float3 cell = floor(dir * 460.0);
                    float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.0 + h * 40.0);
                    starField = step(0.9975, h) * twinkle * saturate(dir.y * 3.0);
                }
                colour += half3(starField, starField, starField) * _StarStrength;
                colour = lerp(colour, colour * 0.45 + half3(0.02, 0.03, 0.06), _Night * 0.45);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
