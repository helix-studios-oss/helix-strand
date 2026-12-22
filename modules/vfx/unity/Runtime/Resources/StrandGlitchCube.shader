// The cubes of the Glitch Cubes death effect: unlit translucent faces with brighter edges.
// Every cube has the same colour and only its opacity changes, so the picture does not depend on the order they
// are drawn in. _Fade is per cube (GPU instancing); the edge width follows the cube's own scale.
Shader "Strand/Glitch Cube"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Fade ("Opacity", Range(0, 1)) = 0.25
        _EdgeWidth ("Edge Width", Range(0, 0.5)) = 0.085
    }

    // Universal Render Pipeline
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GlitchCube"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 cubeLocal : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 cubeScale : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _EdgeWidth;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(GlitchCubeProps)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fade)
            UNITY_INSTANCING_BUFFER_END(GlitchCubeProps)

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.cubeLocal = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4x4 toWorld = GetObjectToWorldMatrix();
                output.cubeScale = float3(length(toWorld._m00_m10_m20), length(toWorld._m01_m11_m21), length(toWorld._m02_m12_m22));
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float fade = UNITY_ACCESS_INSTANCED_PROP(GlitchCubeProps, _Fade);
                // 1 on a face's border: where two of the three coordinates reach the cube's surface.
                float3 a = abs(input.cubeLocal) * 2.0;
                float3 cubeScale = max(input.cubeScale, 1e-5);
                float edgeWidth = _EdgeWidth * min(cubeScale.x, min(cubeScale.y, cubeScale.z));
                float3 w = clamp(2.0 * edgeWidth / cubeScale, 0.0, 0.5);
                float3 fw = fwidth(a) * 0.75;
                float3 s = smoothstep(1.0 - w - fw, 1.0 - w + fw, a);
                float edge = saturate(s.x + s.y + s.z - 1.0);
                float3 n = normalize(input.normalWS);
                float face = 0.62 + 0.5 * abs(n.y) + 0.2 * abs(n.x);
                float alpha = lerp(fade * face, saturate(fade * 1.9 + 0.1), edge) * saturate(fade * 40.0);
                half3 color = MixFog(_Color.rgb, input.fogFactor);
                return half4(color, saturate(alpha * _Color.a));
            }
            ENDHLSL
        }
    }

    // Built-in Render Pipeline
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 cubeLocal : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 cubeScale : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            half _EdgeWidth;

            UNITY_INSTANCING_BUFFER_START(GlitchCubeProps)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fade)
            UNITY_INSTANCING_BUFFER_END(GlitchCubeProps)

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.cubeLocal = v.vertex.xyz;
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.cubeScale = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float fade = UNITY_ACCESS_INSTANCED_PROP(GlitchCubeProps, _Fade);
                float3 a = abs(i.cubeLocal) * 2.0;
                float3 cubeScale = max(i.cubeScale, 1e-5);
                float edgeWidth = _EdgeWidth * min(cubeScale.x, min(cubeScale.y, cubeScale.z));
                float3 w = clamp(2.0 * edgeWidth / cubeScale, 0.0, 0.5);
                float3 fw = fwidth(a) * 0.75;
                float3 s = smoothstep(1.0 - w - fw, 1.0 - w + fw, a);
                float edge = saturate(s.x + s.y + s.z - 1.0);
                float3 n = normalize(i.normalWS);
                float face = 0.62 + 0.5 * abs(n.y) + 0.2 * abs(n.x);
                float alpha = lerp(fade * face, saturate(fade * 1.9 + 0.1), edge) * saturate(fade * 40.0);
                fixed4 color = fixed4(_Color.rgb, saturate(alpha * _Color.a));
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }

    Fallback Off
}
