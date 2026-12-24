Shader "CyberForge/Portal"
{
    Properties
    {
        _ColorA ("Outer Color", Color) = (0.05, 0.85, 1.0, 1)
        _ColorB ("Accent Color", Color) = (1.0, 0.16, 0.72, 1)
        _ColorC ("Core Color", Color) = (0.88, 0.96, 1.0, 1)
        _Intensity ("Intensity", Float) = 1.5
        _Speed ("Speed", Float) = 1
        _Aspect ("Aspect", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _ColorA, _ColorB, _ColorC;
            float _Intensity, _Speed, _Aspect;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                p.x *= _Aspect;
                float r = length(p);
                float a = atan2(p.y, p.x);
                float t = _Time.y * _Speed;
                float disk = smoothstep(1.0, 0.92, r);
                float rim = exp(-pow((r - 0.94) * 16.0, 2.0));
                float swirlA = 0.5 + 0.5 * sin(a * 5.0 + log(r + 0.09) * 10.0 - t * 2.8);
                float swirlB = 0.5 + 0.5 * sin(a * 9.0 - r * 23.0 + t * 1.6);
                float spiral = saturate(swirlA * 0.72 + swirlB * 0.38);
                float rings = 0.5 + 0.5 * sin(r * 33.0 - t * 3.0 + a * 2.0);
                float core = exp(-r * r * 10.0);
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, saturate(swirlA * 0.85 + r * 0.28));
                col += _ColorC.rgb * core * 1.15;
                float energy = (spiral * 1.65 + rings * 0.26 + 0.14) * disk;
                col = col * energy + _ColorA.rgb * rim * 2.0 + _ColorB.rgb * pow(saturate(1.0 - r), 5.0) * 0.55;
                return fixed4(col * _Intensity, 1);
            }
            ENDCG
        }
    }
}
