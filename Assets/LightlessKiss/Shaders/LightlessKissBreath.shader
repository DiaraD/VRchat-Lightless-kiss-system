// Lightless Kiss breath puffs, v0.1.18. Independent implementation.
// Soft additive flipbook particles with a near-camera fade (so puffs never fill the
// viewer's eyes) and gentle world-light scaling (so they do not glow in dark worlds).
Shader "LightlessKiss/Breath"
{
    Properties
    {
        _MainTex ("Puff flipbook (alpha = density)", 2D) = "white" {}
        _Color ("Tint (alpha = opacity)", Color) = (1,1,1,0.22)
        _NearFade ("Near fade start, length (m)", Vector) = (0.04,0.08,0,0)
        _WorldLight ("World light influence", Range(0,1)) = 0.6
        // Animated visibility (1 = visible). A single float so animating it never touches _Color.
        _Fade ("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _NearFade;
            float _WorldLight;
            float _Fade;
            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 wp = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                o.pos = UnityWorldToClipPos(wp);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                float dist = length(_WorldSpaceCameraPos - wp);
                float fade = saturate((dist - _NearFade.x) / max(_NearFade.y, 0.0001));
                float3 env = ShadeSH9(float4(0, 1, 0, 1)) + _LightColor0.rgb * 0.35;
                float3 light = lerp(float3(1, 1, 1), clamp(env, 0.12, 1.0), _WorldLight);
                o.color = v.color * _Color;
                o.color.rgb *= light;
                o.color.a *= fade * saturate(_Fade);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float density = tex2D(_MainTex, i.uv).a;
                return fixed4(i.color.rgb, saturate(i.color.a * density));
            }
            ENDCG
        }
    }
    Fallback Off
}
