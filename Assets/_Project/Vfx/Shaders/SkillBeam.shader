// Tia sét / laser / chuỗi cho LineRenderer: lõi trắng sáng ở giữa + quầng màu có nhiễu chạy dọc tia + viền tối mảnh hai bên
// (để nổi trên nền sáng). Vẽ theo chiều ngang tia (uv.y của LineRenderer chạy 0..1 qua bề rộng, uv.x chạy dọc chiều dài).
// Màu và độ mờ lấy từ màu đỉnh (startColor/endColor), nên mọi tia dùng chung một material và được dynamic batching gộp.
// Blend premultiplied, kênh alpha giảm theo _Glow để quầng cộng sáng vào nền; viền tối thì làm tối nền.
// Tối ưu: UV nhiễu trôi tính ở vertex shader (không phải từng pixel), half cho màu/alpha, pow thay bằng phép nhân.
// Xem Docs/Architecture/Shader-Optimization.md.
Shader "ShooterGame/Vfx/SkillBeam"
{
    Properties
    {
        _Core ("Core width (0..1 của bề rộng)", Range(0.02, 0.6)) = 0.16
        _Glow ("Glow (0 = blend thường, 1 = cộng sáng)", Range(0, 1)) = 0.5
        _Outline ("Viền tối hai bên (độ đậm)", Range(0, 1)) = 0.6
        _NoiseTex ("Nhiễu chạy dọc tia, kênh R", 2D) = "gray" {}
        _NoiseScale ("Số lần lặp nhiễu dọc tia", Float) = 2
        _NoiseSpeed ("Tốc độ nhiễu chạy", Float) = 4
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
            #include "UnityCG.cginc"

            half _Core;
            half _Glow;
            half _Outline;
            sampler2D _NoiseTex;
            float _NoiseScale;
            float _NoiseSpeed;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 noiseUv : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.noiseUv = float2(v.uv.x * _NoiseScale - _Time.y * _NoiseSpeed, v.uv.y * 0.3 + _Time.y);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half d = abs(i.uv.y * 2.0 - 1.0);                      // 0 ở giữa tia, 1 ở mép.
                half core = 1.0 - smoothstep(_Core * 0.5, _Core, d);   // Lõi sắc.
                half n = tex2D(_NoiseTex, i.noiseUv).r;
                // Quầng dừng ở 0.8 bề rộng để chừa chỗ cho viền tối; nhiễu làm quầng dày mỏng như điện chảy.
                half h = saturate(1.0 - d * 1.25);
                half halo = h * sqrt(h) * lerp(0.55, 1.3, n);           // h^1.5 không dùng pow.
                half alpha = saturate(halo * 0.95 + core) * i.color.a;
                half3 col = lerp(i.color.rgb, half3(1, 1, 1), core * 0.7);
                half outline = smoothstep(0.72, 0.8, d) * (1.0 - smoothstep(0.9, 1.0, d)) * _Outline * i.color.a;
                half dark = outline * (1.0 - alpha);
                return fixed4(col * alpha, alpha * (1.0 - _Glow) + dark);
            }
            ENDCG
        }
    }
}
