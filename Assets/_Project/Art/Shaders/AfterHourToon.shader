// AfterHour/Toon - shared cel-shaded URP shader for characters and props ("3D in 2D", Brawl Stars look).
// Features: 2-3 band cel shading of the main light (+ stepped additional lights, so club lights tint the
// characters), soft ambient + shadow tint, rim light, emission, inverted-hull outline pass,
// main-light shadow receiving and casting. All per-material data lives in UnityPerMaterial (SRP Batcher).
Shader "AfterHour/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadowColor("Shadow Tint", Color) = (0.42, 0.36, 0.62, 1)
        _Bands("Cel Bands (2-3)", Range(2, 3)) = 3
        _Threshold1("Band 1 Threshold", Range(0, 1)) = 0.38
        _Threshold2("Band 2 Threshold", Range(0, 1)) = 0.68
        _Softness("Band Softness", Range(0.001, 0.3)) = 0.04
        _LightStrength("Light Strength", Range(0, 2)) = 1.0
        _AmbientStrength("Ambient Strength", Range(0, 2)) = 0.55
        _AddLightStrength("Additional Lights", Range(0, 2)) = 0.8
        [HDR] _RimColor("Rim Color", Color) = (1, 0.55, 1, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 2.6
        _RimStrength("Rim Strength", Range(0, 2)) = 0.55
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _OutlineColor("Outline Color", Color) = (0.05, 0.02, 0.1, 1)
        _OutlineWidth("Outline Width (px @1080p, 0 = off)", Range(0, 8)) = 2.2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _ShadowColor;
        half _Bands;
        half _Threshold1;
        half _Threshold2;
        half _Softness;
        half _LightStrength;
        half _AmbientStrength;
        half _AddLightStrength;
        half4 _RimColor;
        half _RimPower;
        half _RimStrength;
        half4 _EmissionColor;
        half4 _OutlineColor;
        half _OutlineWidth;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 200

        // ------------------------------------------------------------------ main lit pass
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.shadowCoord = GetShadowCoord(p);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // stepped light response with 2 or 3 bands
            half Cel(half ndl)
            {
                half s = _Softness;
                half v = smoothstep(_Threshold1 - s, _Threshold1 + s, ndl);
                half v2 = smoothstep(_Threshold2 - s, _Threshold2 + s, ndl);
                return _Bands > 2.5h ? (v + v2) * 0.5h : v;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 base = tex.rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));

                Light main = GetMainLight(i.shadowCoord);
                half ndl = dot(n, main.direction) * 0.5h + 0.5h;
                half term = Cel(ndl) * main.shadowAttenuation;
                half3 ambient = SampleSH(n) * _AmbientStrength;
                half3 lit = lerp(_ShadowColor.rgb, main.color * _LightStrength, term);
                half3 col = base * (lit + ambient);

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                    [loop] for (uint fi = 0; fi < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); fi++)
                    {
                        Light l = GetAdditionalLight(fi, i.positionWS);
                        col += base * l.color * (Cel(dot(n, l.direction) * 0.5h + 0.5h) * l.distanceAttenuation * _AddLightStrength);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        col += base * l.color * (Cel(dot(n, l.direction) * 0.5h + 0.5h) * l.distanceAttenuation * _AddLightStrength);
                    LIGHT_LOOP_END
                }
                #endif

                // rim light: strongest on the silhouette so it reads as a backlight
                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
                rim = smoothstep(0.35h, 0.95h, rim) * _RimStrength;
                col += _RimColor.rgb * rim;
                col += _EmissionColor.rgb;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ inverted hull outline
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half fogFactor : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float4 posCS = TransformWorldToHClip(posWS);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float2 dir = nCS / max(length(nCS), 1e-4);
                // constant screen-space width (1 unit ~ 1 px at 1080p), independent of object scale / bone scale
                float2 px = float2(_ScreenParams.y / _ScreenParams.x, 1.0) * (0.002 * _OutlineWidth);
                posCS.xy += dir * px * posCS.w;
                // width 0 = outline off: push the hull behind everything
                posCS.z += (_OutlineWidth <= 0.001) ? 10.0 * posCS.w : 0.0;
                o.positionCS = posCS;
                o.fogFactor = ComputeFogFactor(posCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ shadow caster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0 Cull Back ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = posCS;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth only
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R Cull Back ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
