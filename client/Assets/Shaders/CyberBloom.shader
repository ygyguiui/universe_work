Shader "Hidden/CyberForge/Bloom"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BloomTex ("Bloom", 2D) = "black" {}
        _Threshold ("Threshold", Float) = 0.82
        _Intensity ("Bloom Intensity", Float) = 0.9
        _BlurDir ("Blur Direction", Vector) = (1, 0, 0, 0)
        _BlurRadius ("Blur Radius", Float) = 1.5
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        sampler2D _BloomTex;
        float _Threshold, _Intensity, _BlurRadius;
        float4 _BlurDir;
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.texcoord;
            return o;
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float bright = max(c.r, max(c.g, c.b));
                float contribution = saturate((bright - _Threshold) / max(bright, 0.0001));
                return fixed4(c.rgb * contribution, 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target
            {
                float2 offset = _BlurDir.xy * _MainTex_TexelSize.xy * _BlurRadius;
                fixed3 c = tex2D(_MainTex, i.uv).rgb * 0.227027;
                c += (tex2D(_MainTex, i.uv + offset * 1.384615).rgb + tex2D(_MainTex, i.uv - offset * 1.384615).rgb) * 0.316216;
                c += (tex2D(_MainTex, i.uv + offset * 3.230769).rgb + tex2D(_MainTex, i.uv - offset * 3.230769).rgb) * 0.070270;
                return fixed4(c, 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.uv);
                fixed3 bloom = tex2D(_BloomTex, i.uv).rgb;
                fixed3 c = src.rgb + bloom * _Intensity;
                // Soft roll-off keeps the brightest neon cores clean and readable.
                c = c / (1.0 + max(c - 0.85, 0.0) * 0.16);
                return fixed4(c, src.a);
            }
            ENDCG
        }
    }
}
