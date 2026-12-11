Shader "Mayhem/Apache Water"
{
    Properties
    {
        _DeepColor ("Deep", Color) = (0.015, 0.12, 0.24, 1)
        _ShallowColor ("Shallow", Color) = (0.04, 0.52, 0.58, 1)
        _SunColor ("Sun", Color) = (1.0, 0.86, 0.6, 1)
        _SunDir ("Sun Direction", Vector) = (0.3, 0.5, -0.8, 0)
        _FogColor ("Fog Colour", Color) = (0.55, 0.65, 0.75, 1)
        _FogStart ("Fog Start", Float) = 900
        _FogEnd ("Fog End", Float) = 4200
        _WaveHeight ("Wave Height", Float) = 0.9
        _WaveScale ("Wave Scale", Float) = 1.0
        _IslandA ("Island A (xyz radius)", Vector) = (0, 0, 0, 560)
        _IslandB ("Island B (xyz radius)", Vector) = (0, 0, -1550, 300)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ApacheWater"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma vertex WaterVert
            #pragma fragment WaterFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _SunColor;
                float4 _SunDir;
                float4 _FogColor;
                float _FogStart;
                float _FogEnd;
                float _WaveHeight;
                float _WaveScale;
                float4 _IslandA;
                float4 _IslandB;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y;
                float wave = sin(world.x * 0.045 * _WaveScale + t * 1.1) * 0.6
                           + sin(world.z * 0.062 * _WaveScale - t * 0.92) * 0.5
                           + sin((world.x + world.z) * 0.028 * _WaveScale + t * 0.7) * 0.9;
                world.y += wave * _WaveHeight;
                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                return output;
            }

            half4 WaterFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float3 normal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                if (normal.y < 0.0) normal = -normal;
                float fresnel = pow(1.0 - saturate(dot(view, normal)), 3.0);
                float2 p = input.positionWS.xz;
                float shoreA = 1.0 - smoothstep(_IslandA.w * 0.88, _IslandA.w * 1.22, distance(p, _IslandA.xz));
                float shoreB = 1.0 - smoothstep(_IslandB.w * 0.88, _IslandB.w * 1.22, distance(p, _IslandB.xz));
                float shore = saturate(max(shoreA, shoreB));
                half3 shallow = _ShallowColor.rgb + half3(0.05, 0.11, 0.08) * shore;
                half3 colour = lerp(_DeepColor.rgb, shallow, saturate(0.18 + fresnel * 0.82 + shore * 0.72));
                float3 sunDir = normalize(_SunDir.xyz);
                float glint = pow(saturate(dot(reflect(-sunDir, normal), view)), 90.0);
                colour += _SunColor.rgb * glint * 1.4;
                float d = distance(input.positionWS, _WorldSpaceCameraPos.xyz);
                float fog = saturate((d - _FogStart) / max(1.0, _FogEnd - _FogStart));
                colour = lerp(colour, _FogColor.rgb, fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
