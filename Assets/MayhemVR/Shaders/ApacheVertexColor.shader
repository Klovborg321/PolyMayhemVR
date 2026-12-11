Shader "Mayhem/Apache Vertex Lit"
{
    Properties
    {
        _FogColor ("Fog Colour", Color) = (0.55, 0.65, 0.75, 1)
        _FogStart ("Fog Start", Float) = 700
        _FogEnd ("Fog End", Float) = 3400
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ApacheForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma vertex ApacheVert
            #pragma fragment ApacheFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _FogStart;
                float _FogEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ApacheVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                return output;
            }

            half4 ApacheFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float distanceToEye = distance(input.positionWS, _WorldSpaceCameraPos.xyz);
                float fog = saturate((distanceToEye - _FogStart) / max(1.0, _FogEnd - _FogStart));
                half3 colour = lerp(input.color.rgb, _FogColor.rgb, fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
