// Vùng tròn của skill vẽ bằng toán + 2 texture nhỏ. Mỗi kiểu là một biến thể (keyword) và một material riêng, nên mỗi pixel
// chỉ chạy đúng phần của kiểu đó (GPU di động đời cũ hay chạy cả mọi nhánh if rồi mới chọn):
//   _STYLE_ZONE      : ruột mây nhiễu cuộn (_NoiseTex) + sóng nhỏ lan ra + viền sáng (bẫy, vùng độc/lửa trên đất).
//   _STYLE_TELEGRAPH : viền đứt khúc xoay chậm + ruột lấp đầy dần theo tiến độ (báo trước đòn đánh từ trời).
//   _STYLE_SHOCKWAVE : vòng năng lượng có vệt xé (_RingTex) xoay + mép trước sáng trắng + đuôi mờ vào trong (vòng sóng).
// Mọi kiểu có viền tối mảnh ở mép ngoài (_Outline) để nổi trên nền sáng.
//
// Tối ưu (xem Docs/Architecture/Shader-Optimization.md):
// - GPU Instancing: _Color/_Params nằm trong instancing buffer, mỗi vùng đặt qua MaterialPropertyBlock mà vẫn gộp draw call.
// - Mọi phép tính tuyến tính theo vị trí (UV xoay, UV nhiễu trôi, bán kính sóng nhỏ) làm ở vertex shader (4–96 đỉnh) thay
//   vì từng pixel; fragment đọc texture bằng UV nội suy sẵn (không phải dependent read).
// - Không atan2/sin/cos ở Zone và Shockwave; atan2 chỉ còn ở Telegraph (viền đứt khúc). pow(r, 6) thay bằng phép nhân.
// - half cho màu/alpha. Mesh sát hình do SkillAreaVisual cung cấp (đa giác cho Zone/Telegraph, vành khuyên cho Shockwave)
//   nên không tô phần góc quad và phần ruột rỗng của vòng sóng.
// Mesh có tọa độ cục bộ trong [-1,1] (bán kính 1); uv = vị trí * 0.5 + 0.5.
Shader "ShooterGame/Vfx/SkillRing"
{
    Properties
    {
        [KeywordEnum(Zone, Telegraph, Shockwave)] _Style ("Style", Float) = 0
        _Color ("Color", Color) = (1, 0.85, 0.4, 0.4)
        _Params ("Unused, Progress, Thickness, Seed", Vector) = (0, 0, 0.12, 0)
        _Glow ("Glow (0 = blend thường, 1 = cộng sáng)", Range(0, 1)) = 0.45
        _Outline ("Viền tối ngoài (độ đậm)", Range(0, 1)) = 0.55
        _RingTex ("Vòng năng lượng (Shockwave), kênh R", 2D) = "black" {}
        _NoiseTex ("Mây nhiễu lặp (Zone), kênh R", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Blend One OneMinusSrcAlpha
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma shader_feature_local _STYLE_ZONE _STYLE_TELEGRAPH _STYLE_SHOCKWAVE
            #include "UnityCG.cginc"

            half _Glow;
            half _Outline;
            sampler2D _RingTex;
            sampler2D _NoiseTex;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Params)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;      // Vị trí cục bộ, bán kính 1 = mép vùng.
                float4 uv : TEXCOORD1;     // Zone: 2 UV nhiễu; Shockwave: UV xoay (xy).
                half4 color : TEXCOORD2;
                half4 misc : TEXCOORD3;    // x = tiến độ, y = độ dày viền, z = bán kính sóng nhỏ (Zone), w = thời gian (Telegraph).
            };

            v2f vert (appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float2 p = v.vertex.xy;
                o.p = p;
                float4 prm = UNITY_ACCESS_INSTANCED_PROP(Props, _Params);
                o.color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float t = _Time.y + prm.w;
                o.misc = half4(prm.y, prm.z, frac(t * 0.45), t);
                o.uv = 0;
                #if defined(_STYLE_ZONE)
                    // Hai lớp mây trôi ngược nhau.
                    o.uv.xy = p * 0.55 + float2(t * 0.06, t * 0.035);
                    o.uv.zw = p * 0.8 - float2(t * 0.045, t * 0.07);
                #elif defined(_STYLE_SHOCKWAVE)
                    // Xoay UV vòng năng lượng theo thời gian (phép xoay tuyến tính nên nội suy giữa các đỉnh vẫn đúng).
                    float s, c;
                    sincos(t * 0.9, s, c);
                    o.uv.xy = float2(p.x * c - p.y * s, p.x * s + p.y * c) * 0.5 + 0.5;
                #endif
                return o;
            }

            // Vạch mỏng quanh bán kính `at` (độ dày `width`), mềm hai mép.
            half Band(half r, half at, half width, half aa)
            {
                return 1.0 - smoothstep(width * 0.5, width * 0.5 + aa, abs(r - at));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Nội dung thu vào 95% bán kính; 5% ngoài cùng dành cho viền tối.
                float outerR = length(i.p);
                half r = outerR / 0.95;
                half aa = max(fwidth(r) * 1.5, 0.002);
                half inside = 1.0 - smoothstep(1.0 - aa, 1.0, r);
                half progress = saturate(i.misc.x);
                half thickness = i.misc.y;
                half edge = smoothstep(1.0 - thickness - 0.06, 1.0 - thickness, r) * inside;
                half3 col = i.color.rgb;
                half a;

                #if defined(_STYLE_ZONE)
                    half cloud = (tex2D(_NoiseTex, i.uv.xy).r + tex2D(_NoiseTex, i.uv.zw).r) * 0.5;
                    cloud = saturate((cloud - 0.3) * 2.4); // Kéo giãn tương phản: mảng mây rõ, khe gần trong suốt.
                    half fill = inside * (0.1 + 0.55 * cloud);
                    half ripple = Band(r, i.misc.z, 0.05, aa) * inside * 0.4;
                    a = max(edge, fill + ripple);
                #elif defined(_STYLE_TELEGRAPH)
                    half angle = atan2(i.p.y, i.p.x);
                    half dash = step(0.45, frac(angle * 0.15915494 * 24.0 + i.misc.w * 0.35));
                    half ring = edge * lerp(0.55, 1.0, dash);
                    half fill = (1.0 - smoothstep(progress - aa * 2.0, progress, r)) * inside * 0.32;
                    half front = Band(r, progress, 0.035, aa) * inside * 0.9;
                    a = max(ring, fill + front);
                #else
                    half ringTex = tex2D(_RingTex, i.uv.xy).r;
                    half lead = smoothstep(1.0 - 0.09 - aa, 1.0 - 0.02, r) * inside;
                    half r2 = r * r;
                    half trail = r2 * r2 * r2 * inside * 0.45; // pow(r, 6) bằng phép nhân.
                    a = ringTex * 1.15 + edge * 0.255 + trail + lead * 0.6;
                    col = lerp(col, half3(1, 1, 0.92), saturate(lead * 0.85 + ringTex * 0.35));
                #endif

                // Alpha của màu là "cường độ": dữ liệu dùng 0.35–0.4, nhân lên để viền đạt độ đặc.
                half strength = saturate(i.color.a * 2.5);
                half alpha = saturate(saturate(a) * strength);
                half outline = smoothstep(0.94, 0.955, outerR) * (1.0 - smoothstep(0.985, 1.0, outerR)) * strength * _Outline;
                half dark = outline * (1.0 - alpha);
                return fixed4(col * alpha, alpha * (1.0 - _Glow) + dark);
            }
            ENDCG
        }
    }
}
