// Cartoon outlines: the back faces of a slightly bigger copy of each object, in one flat colour.
Shader "BalloonSiege/Outline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Cull Front
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _SiegeFog;
            float4 _SiegeFogRange;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float d = distance(_WorldSpaceCameraPos, wp);
                float f = saturate((d - _SiegeFogRange.x) / max(1.0, _SiegeFogRange.y - _SiegeFogRange.x)) * _SiegeFog.a;
                o.color = fixed4(lerp(v.color.rgb, _SiegeFog.rgb, f), 1);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return i.color; }
            ENDCG
        }
    }
    FallBack Off
}
