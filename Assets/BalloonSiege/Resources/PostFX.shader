// The finish on top of the frame: soft bloom on bright things, a colour grade per look and a light vignette.
Shader "BalloonSiege/PostFX"
{
    Properties { _MainTex ("", 2D) = "white" {} _BloomTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _BloomTex;
    float4 _MainTex_TexelSize;
    float4 _Bloom;      // x threshold, y knee, z intensity
    float4 _Grade;      // x saturation, y contrast, z warmth, w lift
    float4 _Tint;       // rgb tint, a amount
    float4 _Vig;        // x strength, y roundness

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Box4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }

    half4 fragPrefilter(v2f i) : SV_Target
    {
        half3 c = Box4(i.uv, 1.0);
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Bloom.x + _Bloom.y, 0, 2 * _Bloom.y);
        soft = soft * soft / (4 * _Bloom.y + 1e-4);
        half k = max(soft, br - _Bloom.x) / max(br, 1e-4);
        return half4(c * k, 1);
    }
    half4 fragDown(v2f i) : SV_Target { return half4(Box4(i.uv, 1.0), 1); }
    half4 fragUp(v2f i) : SV_Target { return half4(Box4(i.uv, 0.5), 1); }

    half4 fragFinal(v2f i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb;
        c += tex2D(_BloomTex, i.uv).rgb * _Bloom.z;
        // grade: warmth, tint, lift, contrast, saturation
        c *= half3(1 + _Grade.z * 0.08, 1, 1 - _Grade.z * 0.08);
        c = lerp(c, c * _Tint.rgb, _Tint.a);
        c = c + _Grade.w * (1 - c);
        c = saturate((c - 0.5) * _Grade.y + 0.5);
        half l = dot(c, half3(0.299, 0.587, 0.114));
        c = lerp(half3(l, l, l), c, _Grade.x);
        // vignette
        float2 d = (i.uv - 0.5) * float2(1.0, _Vig.y);
        c *= 1 - _Vig.x * smoothstep(0.35, 0.95, dot(d, d) * 2.2);
        return half4(c, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment fragPrefilter
        ENDCG }
        Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment fragDown
        ENDCG }
        Pass { Blend One One
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment fragUp
        ENDCG }
        Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment fragFinal
        ENDCG }
    }
    FallBack Off
}
