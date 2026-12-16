// See-through 3D objects (ice balloons, bubbles, shields, the neon floor): more solid at the edges.
Shader "BalloonSiege/Glass"
{
    Properties { _SpecColor ("Spec", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Siege vertex:vert finalcolor:SiegeFog alpha:fade nofog nolightmap nodynlightmap nodirlightmap noshadow exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "SiegeLight.cginc"
        void surf(Input IN, inout SurfaceOutputSiege o) { SiegeSurf(IN, o); }
        ENDCG
    }
    FallBack Off
}
