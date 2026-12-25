// Lightless Kiss strand, v0.1.18.
// Independent implementation. Geometry is rebuilt in world space every frame from the
// mouth origin and the nearest armed VRChat Material Contact target. No lights are used
// as data carriers; world lighting is only sampled (light probes / main light colour)
// so the thread does not glow in dark worlds.
//
// Visual model (matched to the reference by measurement, not by copying):
//  * a very fine thread (default 0.12 mm radius) with small droplets at both ends that
//    taper into the thread over roughly the outer fifth of the strand;
//  * a hanging-chain (cosh) droop profile whose depth grows over the lifetime;
//  * premultiplied translucency with tiny view-space sparkle highlights and a faint rim;
//  * pixel-coverage compensation, so a sub-pixel thread renders as a steady faint line
//    instead of a broken, aliased one;
//  * a graceful end: subtle beading, thinning, a break near the middle, fade to zero.
Shader "LightlessKiss/Contact Strand"
{
    Properties
    {
        _Color ("Tint (alpha = base opacity)", Color) = (1,1,1,0.345)
        _Radius ("Thread radius (local m)", Float) = 0.00012
        _BeadRadius ("End droplet radius (local m)", Float) = 0.00065
        _Reach ("Maximum reach (local m)", Float) = 0.45
        _Sag ("Maximum droop (local m)", Float) = 0.032
        _Highlight ("Highlight strength", Range(0,8)) = 5
        _Variation ("Thickness variation", Range(0,0.5)) = 0.18
        _WorldLight ("World light influence", Range(0,1)) = 0.5
        _MinPixel ("Minimum rendered width (px)", Range(0,2)) = 0.6
        [HideInInspector] _LK_RefScale ("Installed world scale", Float) = 1
        [HideInInspector] _LK_Near ("Finger zone (local m)", Float) = 0.058
        [HideInInspector] _LK_NearMouth ("Mouth-to-mouth zone (local m)", Float) = 0.058
        [HideInInspector] _LK_NearSps ("SPS zone (local m)", Float) = 0.04
        [HideInInspector] _LK_Duration ("Lifetime after separation (s)", Float) = 6
        [HideInInspector] _LK_Cooldown ("Cooldown (s)", Float) = 1
        [HideInInspector] _LK_ArmDelay ("Hold before arming (s)", Float) = 1
        [HideInInspector] _LK_Break ("Break before fading", Float) = 1
        [HideInInspector] _LK_BreathDelay ("Breath delay after separating (s)", Float) = 1
        [HideInInspector] _LK_Preset ("Visual preset revision", Float) = 2
        _ArmMouth ("Mouth armed", Float) = 0
        _ArmFinger ("Activator armed", Float) = 0
        _ArmSps ("SPS socket armed", Float) = 0
        _ArmPlug ("SPS plug armed", Float) = 0
        [HideInInspector] _Droop ("Droop (0-1 of maximum)", Range(0,1)) = 0
        [HideInInspector] _RadiusMul ("Dynamic radius multiplier", Range(0,2)) = 1
        [HideInInspector] _AlphaMul ("Dynamic alpha multiplier", Range(0,2)) = 1
        [HideInInspector] _Break ("Break progress", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Packages/com.vrchat.base/ShaderLibrary/VRCContacts.cginc"
            VRC_CONTACT_DECLARE(LK_Mouth);
            VRC_CONTACT_DECLARE(LK_Finger);
            VRC_CONTACT_DECLARE(LK_Sps);
            VRC_CONTACT_DECLARE(LK_Plug);
            float4 _Color;
            float _Radius, _BeadRadius, _Reach, _Sag, _Highlight, _Variation, _WorldLight, _MinPixel, _LK_RefScale;
            float _ArmMouth, _ArmFinger, _ArmSps, _ArmPlug, _Droop, _RadiusMul, _AlphaMul, _Break;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;   // x: position along strand 0..1, y: angle 0..1
                float2 uv1 : TEXCOORD1;  // x: end cap -1..0 (mouth), 0 (body), 0..1 (target)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 n : TEXCOORD1;
                float alpha : TEXCOORD2;
                float3 light : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Hanging chain: a satisfies cosh(a) = 2a, giving a fuller "U" than a parabola.
            #define LK_CAT_A 2.1268
            float CatSag(float t)
            {
                float c = cosh(LK_CAT_A);
                return (c - cosh(LK_CAT_A * (2 * t - 1))) / (c - 1);
            }
            float CatSlope(float t)
            {
                return -2 * LK_CAT_A * sinh(LK_CAT_A * (2 * t - 1)) / (cosh(LK_CAT_A) - 1);
            }

            #define LK_PICK(PROP, ARM) \
                if (ARM > 0.5) { \
                    [loop] for (int i = 0; i < min(8, VRC_CONTACT_TARGETCOUNT(PROP)); ++i) { \
                        float3 target = VRC_CONTACT_WORLDPOS(PROP, i); \
                        float d = length(target - origin); \
                        if (d > 0.0002 && d < best) { best = d; end = target; valid = 1; } \
                    } \
                }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                // First-person head shrinking scales everything under the Head bone to almost
                // nothing. A Head Chop entry normally keeps this object at full size; if it is
                // missing, fall back to the scale recorded when the settings were applied.
                float refScale = max(_LK_RefScale, 0.0001);
                if (scale < refScale * 0.05) scale = refScale;
                scale = max(scale, 0.0001);

                float reach = max(0.0001, _Reach * scale);
                float best = reach;
                float3 end = origin;
                float valid = 0;
                LK_PICK(LK_Mouth, _ArmMouth)
                LK_PICK(LK_Finger, _ArmFinger)
                LK_PICK(LK_Sps, _ArmSps)
                // Native SPS3 plug contact: origin at base, scaled +Z reaches the tip.
                if (_ArmPlug > 0.5)
                {
                    [loop] for (int i = 0; i < min(8, VRC_CONTACT_TARGETCOUNT(LK_Plug)); ++i)
                    {
                        float4x4 xf = VRC_CONTACT_TRANSFORM(LK_Plug, i);
                        float3 target = mul(xf, float4(0, 0, 1, 1)).xyz;
                        float d = length(target - origin);
                        if (d > 0.0002 && d < best) { best = d; end = target; valid = 1; }
                    }
                }

                float t = saturate(v.uv.x);
                float theta = v.uv.y * 6.283185307;
                float cap = clamp(v.uv1.x, -1, 1);
                float3 delta = end - origin;
                float len = length(delta);

                // Droop: depth grows with the animated _Droop; very short strands cannot hang far.
                float droop = saturate(_Droop);
                float sagDepth = _Sag * scale * droop * (len / (len + 0.03 * scale)) * valid;

                // Break: a gap opens slightly past the middle; loose ends hang a little lower.
                float brk = saturate(_Break);
                float tb = 0.56;
                float dGap = abs(t - tb);
                float gap = brk * 0.6;
                float hang = brk * (1 - saturate(dGap / 0.6));
                float3 down = float3(0, -1, 0);
                float drop = sagDepth * (CatSag(t) + 0.7 * hang * hang);
                float3 center = origin + delta * t + down * drop;
                float3 tangent = delta + down * sagDepth * CatSlope(t);
                float3 axis = length(tangent) > 0.00001 ? normalize(tangent) : float3(0, 0, 1);
                float3 refAxis = abs(axis.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0);
                float3 side = normalize(cross(refAxis, axis));
                float3 up = cross(axis, side);
                float3 normal = side * cos(theta) + up * sin(theta);

                // Radius profile: droplets at both ends tapering into the fine thread.
                float rThread = max(0, _Radius) * scale;
                float rBead = max(rThread, _BeadRadius * scale);
                float sigma = 0.0015 * scale + 0.07 * len;
                float dA = t * len / sigma;
                float dB = (1 - t) * len / sigma;
                float bead = max(exp(-dA * dA), 0.86 * exp(-dB * dB));
                float r = lerp(rThread, rBead, bead);
                // Subtle beads-on-a-string variation, stronger as the thread ages.
                float x = t * len / scale;
                float wobble = 0.6 * sin(x * 179.5 + 1.3) + 0.4 * sin(x * 483.3 + 4.1);
                r *= 1 + _Variation * (0.35 + 0.65 * droop) * wobble * (1 - bead);
                r *= max(0, _RadiusMul);
                // Taper both loose ends of the gap to nothing.
                r *= lerp(1, saturate((dGap - gap) / 0.1), saturate(brk * 20));

                // Rounded end caps.
                if (cap != 0)
                {
                    center += axis * cap * r;
                    float ring = sqrt(saturate(1 - cap * cap));
                    normal = normalize(normal * ring + axis * cap);
                    r *= ring;
                }
                r *= valid;

                // Keep the rendered width at a fraction of a pixel or more and trade the
                // missing width for opacity, so coverage (perceived darkness) is preserved.
                float4 cpos = UnityWorldToClipPos(center);
                float pixel = 2 * max(cpos.w, 0.0001) / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                float minR = 0.5 * _MinPixel * pixel;
                float cover = 1;
                if (r > 0 && r < minR) { cover = r / minR; r = minR; }

                float fadeReach = saturate((reach - best) / (reach * 0.2));
                float fadeNear = saturate(best / (0.003 * scale));
                o.alpha = saturate(_Color.a * max(0, _AlphaMul)) * fadeReach * fadeNear * cover * valid;

                o.wp = center + normal * r;
                o.n = normal;
                o.pos = UnityWorldToClipPos(o.wp);

                float3 env = ShadeSH9(float4(0, 1, 0, 1)) + _LightColor0.rgb * 0.35;
                o.light = lerp(float3(1, 1, 1), clamp(env, 0.15, 1.0), _WorldLight);
                return o;
            }

            // Procedural matcap: dim body, two small sparkles, faint upper rim.
            float Matcap(float2 n)
            {
                float rr = length(n);
                float m = 0.06 + 0.36 * exp(-rr * rr / 0.09);
                float2 h1 = n - float2(0.08, 0.18);
                float2 h2 = n - float2(0.25, 0.47);
                m += 0.95 * exp(-dot(h1, h1) / 0.005);
                m += 0.6 * exp(-dot(h2, h2) / 0.0035);
                m += 0.35 * smoothstep(0.86, 0.95, rr) * (1 - smoothstep(0.97, 1.0, rr)) * saturate(n.y * 2 + 0.6);
                return m;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (i.alpha <= 0.0005) discard;
                float3 vn = normalize(mul((float3x3)UNITY_MATRIX_V, normalize(i.n)));
                float a = i.alpha;
                float h = saturate(_Highlight * Matcap(vn.xy) * a);
                float alpha = lerp(a, 1, h);
                float3 rgb = lerp(_Color.rgb, float3(1, 1, 1), h) * i.light;
                return fixed4(rgb * alpha, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
