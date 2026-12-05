// Small self-lit lights that animate on the GPU, so any number of them cost nothing on the CPU.
//   Blink: aviation lights. Each light flashes briefly once per cycle; its phase is in the vertex colour (R),
//          set per light in Blender, so neighbouring lights don't flash in step.
//   Chase: a row of lights with pulses running along it; the vertex colour (R) is each light's place in the row (0..1).
// Works with Entities Graphics (DOTS instancing).
Shader "Spacey/FactionLights"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.16, 0.1, 1)
        _Intensity ("Intensity", Float) = 6
        [Enum(Blink, 0, Chase, 1)] _Mode ("Mode", Float) = 0
        _Rate ("Blink: flashes per second", Float) = 0.7
        _Duty ("Blink: share of the cycle that's lit", Range(0.02, 1)) = 0.15
        _Dim ("Brightness when off", Range(0, 1)) = 0.06
        _ChaseSpeed ("Chase: speed (rows per second)", Float) = 0.5
        _ChaseCount ("Chase: pulses along the row", Float) = 3
        _ChaseWidth ("Chase: pulse length", Range(0.05, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Intensity;
            float _Mode;
            float _Rate;
            float _Duty;
            float _Dim;
            float _ChaseSpeed;
            float _ChaseCount;
            float _ChaseWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Lights"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float phase : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.phase = v.color.r;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float level;
                if (_Mode < 0.5)
                {
                    float t = frac(_Time.y * _Rate + i.phase);
                    level = lerp(_Dim, 1.0, 1.0 - smoothstep(_Duty * 0.7, _Duty, t));
                }
                else
                {
                    float x = frac(i.phase * _ChaseCount - _Time.y * _ChaseSpeed);
                    level = lerp(_Dim, 1.0, smoothstep(1.0 - _ChaseWidth, 1.0, x));
                }
                return half4(_Color.rgb * _Intensity * level, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
