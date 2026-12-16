// Opaque 3D objects (balloons, players, blocks, scenery). Casts and receives real shadows.
Shader "BalloonSiege/Lit"
{
    Properties { _SpecColor ("Spec", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Siege vertex:vert finalcolor:SiegeFog fullforwardshadows addshadow nofog nolightmap nodynlightmap nodirlightmap exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "SiegeLight.cginc"
        void surf(Input IN, inout SurfaceOutputSiege o) { SiegeSurf(IN, o); o.Alpha = 1; }
        ENDCG
    }
    FallBack Off
}
