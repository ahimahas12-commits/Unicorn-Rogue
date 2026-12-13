// (Ninetails Unicorn TB_SpriteSilhouette 복사) 스프라이트 모양(알파)만 살리고 색은 SpriteRenderer.color 한 가지로 칠한다 (피격 번쩍임 · Tab 고르기 번쩍임용)
//
// URP 2D용. 유니티 기본 "Universal Render Pipeline/2D/Sprite-Unlit-Default"와 같은 틀에서 마지막 색만 바꿨다.
// (예전에는 옛 파이프라인용 UnitySprites.cginc로 썼는데, URP에서는 스프라이트 그림이 셰이더에 전달되지 않아
//  모양 대신 네모 박스가 통째로 칠해졌다)
Shader "UR/SpriteSilhouette"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}

        // 옛 스프라이트 셰이더와 같은 이름 — 재질(UR_SpriteSilhouette.mat)에 저장된 값이 그대로 맞게 남겨 둔다
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex SilhouetteVertex
            #pragma fragment SilhouetteFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings SilhouetteVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;   // SpriteRenderer.color
                return o;
            }

            half4 SilhouetteFragment(Varyings input) : SV_Target
            {
                // 그림의 색은 버리고 모양(알파)만 — 한 가지 색으로 칠한다
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
                return half4(input.color.rgb, a);
            }
            ENDHLSL
        }
    }
}
