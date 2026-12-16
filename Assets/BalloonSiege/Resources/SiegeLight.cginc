// Shared lighting for the 3D look: wrap/toon diffuse, adjustable gloss, rim light, emission and a distance haze.
// Every value comes from the vertex data, so a whole frame can be one batched mesh:
// COLOR = albedo (+ alpha for glass), TEXCOORD2 = (gloss, spec, rim, toon), TEXCOORD3 = (emission, rim tint, edge alpha, special).
// special: 0..1 sways in the wind (plants), 2 = water with waves.
#ifndef SIEGE_LIGHT_INCLUDED
#define SIEGE_LIGHT_INCLUDED

float4 _SiegeFog;       // rgb haze colour, a = strongest haze
float4 _SiegeFogRange;  // x = start distance, y = full distance
float4 _SiegeWind;      // x = wind now (-1..1)
float4 _SiegeSkyTop;    // sky colours for reflections
float4 _SiegeSkyBot;
float4 _SiegeQ;         // x = reflections, y = surface detail (quality)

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
    float w = v.texcoord3.w;
    if (w > 0.00005 && w <= 1.01)
    {
        // plants sway: more at the top, more in a gust
        float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
        float t = _Time.y;
        float s = sin(t * 1.6 + wp.x * 0.45 + wp.z * 0.3) * (0.05 + 0.12 * abs(_SiegeWind.x)) + _SiegeWind.x * 0.2;
        float s2 = sin(t * 2.9 + wp.x * 1.3 + wp.y) * 0.02;
        float3 d = float3(s + s2, 0, (s - s2) * 0.4) * w;
        v.vertex.xyz += mul((float3x3)unity_WorldToObject, d);
    }
    else if (w > 1.5)
    {
        // water: two crossing swells
        float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
        float t = _Time.y;
        float a = t * 1.4 + wp.x * 0.7, b = t * 1.9 + wp.z * 1.1 + wp.x * 0.3;
        v.vertex.y += sin(a) * 0.05 + sin(b) * 0.035;
        v.normal = normalize(float3(-cos(a) * 0.035 * 0.7 * 4.0, 1.0, -cos(b) * 0.035 * 1.1 * 4.0));
    }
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

float SiegeHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float SiegeNoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(SiegeHash(i), SiegeHash(i + float3(1, 0, 0)), f.x), lerp(SiegeHash(i + float3(0, 1, 0)), SiegeHash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(SiegeHash(i + float3(0, 0, 1)), SiegeHash(i + float3(1, 0, 1)), f.x), lerp(SiegeHash(i + float3(0, 1, 1)), SiegeHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

void SiegeSurf(Input IN, inout SurfaceOutputSiege o)
{
    o.Albedo = IN.color.rgb;
    o.Specular = IN.mat.x;
    o.Gloss = IN.mat.y;
    o.Toon = IN.mat.w;
    half3 N = normalize(IN.worldNormal);
    half3 V = normalize(IN.viewDir);
    half ndv = saturate(dot(V, N));
    half rim = 1.0 - ndv;
    half3 rimCol = lerp(half3(1, 1, 1), IN.color.rgb, IN.mat2.y);
    o.Emission = IN.color.rgb * IN.mat2.x + rimCol * pow(rim, 3.0) * IN.mat.z;
    // shiny things mirror the sky (more at the edges)
    half refl = IN.mat.x * IN.mat.y * _SiegeQ.x * saturate(IN.color.a * 1.4);
    if (refl > 0.01)
    {
        half3 R = reflect(-V, N);
        half3 sky = lerp(_SiegeSkyBot.rgb, _SiegeSkyTop.rgb, saturate(R.y * 0.8 + 0.35));
        o.Emission += sky * (0.06 + 0.45 * pow(rim, 3.0)) * refl * 0.55;
        // thin rubber lets the light through when the sun is behind it
        half3 L = normalize(_WorldSpaceLightPos0.xyz);
        half back = pow(saturate(dot(V, -L)), 3.0) * saturate((IN.mat.x - 0.6) * 3.0);
        o.Emission += IN.color.rgb * back * 0.35 * _LightColor0.rgb;
    }
    // fine surface detail on matte things (grass, stone, wood)
    if (_SiegeQ.y > 0.01 && IN.mat.x < 0.5 && IN.mat2.x < 0.3)
    {
        float n = SiegeNoise(IN.worldPos * 2.3) * 0.6 + SiegeNoise(IN.worldPos * 7.1) * 0.4;
        o.Albedo *= 1.0 + (n - 0.5) * 0.12 * (1.0 - IN.mat.x * 2.0) * _SiegeQ.y;
    }
    if (IN.mat2.w > 1.5) o.Emission += pow(saturate(dot(reflect(-V, N), normalize(_WorldSpaceLightPos0.xyz))), 60.0) * 0.6 * _LightColor0.rgb;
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
