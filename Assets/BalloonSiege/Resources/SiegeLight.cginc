// Shared lighting for the 3D look: wrap/toon diffuse, adjustable gloss, rim light, emission and a distance haze.
// Every value comes from the vertex data, so a whole frame can be one batched mesh:
// COLOR = albedo (+ alpha for glass), TEXCOORD2 = (gloss, spec, rim, toon), TEXCOORD3 = (emission, rim tint, edge alpha, 0).
#ifndef SIEGE_LIGHT_INCLUDED
#define SIEGE_LIGHT_INCLUDED

float4 _SiegeFog;       // rgb haze colour, a = strongest haze
float4 _SiegeFogRange;  // x = start distance, y = full distance

struct Input
{
    float4 color : COLOR;
    float4 mat;
    float4 mat2;
    float3 worldPos;
    float3 worldNormal;
    float3 viewDir;
};

struct SurfaceOutputSiege
{
    fixed3 Albedo;
    fixed3 Normal;
    fixed3 Emission;
    half Specular;
    fixed Gloss;
    fixed Alpha;
    half Toon;
};

void vert(inout appdata_full v, out Input o)
{
    UNITY_INITIALIZE_OUTPUT(Input, o);
    o.mat = v.texcoord2;
    o.mat2 = v.texcoord3;
}

half4 LightingSiege(SurfaceOutputSiege s, half3 lightDir, half3 viewDir, half atten)
{
    half nl = dot(s.Normal, lightDir);
    half soft = saturate(nl * 0.8 + 0.2);
    half toonD = smoothstep(0.38, 0.46, saturate(nl * 0.5 + 0.5));
    half diff = lerp(soft, toonD, s.Toon);
    half3 h = normalize(lightDir + viewDir);
    half nh = saturate(dot(s.Normal, h));
    half sp = pow(nh, 6.0 + s.Specular * 160.0) * s.Gloss;
    sp = lerp(sp, smoothstep(0.3, 0.4, sp) * s.Gloss, s.Toon);
    half sh = lerp(atten, 0.35 + 0.65 * atten, s.Toon);
    half4 c;
    c.rgb = (s.Albedo * diff + sp) * _LightColor0.rgb * sh;
    c.a = s.Alpha;
    return c;
}

void SiegeSurf(Input IN, inout SurfaceOutputSiege o)
{
    o.Albedo = IN.color.rgb;
    o.Specular = IN.mat.x;
    o.Gloss = IN.mat.y;
    o.Toon = IN.mat.w;
    half rim = 1.0 - saturate(dot(normalize(IN.viewDir), normalize(IN.worldNormal)));
    half3 rimCol = lerp(half3(1, 1, 1), IN.color.rgb, IN.mat2.y);
    o.Emission = IN.color.rgb * IN.mat2.x + rimCol * pow(rim, 3.0) * IN.mat.z;
    o.Alpha = saturate(IN.color.a + pow(rim, 2.0) * IN.mat2.z);
}

void SiegeFog(Input IN, SurfaceOutputSiege o, inout fixed4 color)
{
    float d = distance(_WorldSpaceCameraPos, IN.worldPos);
    float f = saturate((d - _SiegeFogRange.x) / max(1.0, _SiegeFogRange.y - _SiegeFogRange.x)) * _SiegeFog.a;
#ifdef UNITY_PASS_FORWARDADD
    color.rgb *= 1.0 - f;
#else
    color.rgb = lerp(color.rgb, _SiegeFog.rgb, f);
#endif
}
#endif
