using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Bloom, colour grade and vignette on the main camera (switched off on low graphics).</summary>
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public float threshold = 0.82f, knee = 0.25f, intensity = 0.55f;
        public float saturation = 1.08f, contrast = 1.05f, warmth = 0f, lift = 0f;
        public Color tint = Color.white; public float tintAmount = 0f;
        public float vignette = 0.22f;
        public bool bloom = true;
        Material mat;
        readonly RenderTexture[] levels = new RenderTexture[5];

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("PostFX") ?? Shader.Find("BalloonSiege/PostFX");
                if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); enabled = false; return; }
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            mat.SetVector("_Bloom", new Vector4(threshold, knee, bloom ? intensity : 0f, 0f));
            mat.SetVector("_Grade", new Vector4(saturation, contrast, warmth, lift));
            mat.SetVector("_Tint", new Vector4(tint.r, tint.g, tint.b, tintAmount));
            mat.SetVector("_Vig", new Vector4(vignette, (float)src.height / Mathf.Max(1, src.width), 0f, 0f));
            if (bloom)
            {
                int w = src.width / 2, h = src.height / 2, n = 0;
                var fmt = RenderTextureFormat.Default;
                levels[0] = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(src, levels[0], mat, 0);
                for (n = 1; n < levels.Length; n++)
                {
                    w /= 2; h /= 2;
                    if (w < 8 || h < 8) break;
                    levels[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                    Graphics.Blit(levels[n - 1], levels[n], mat, 1);
                }
                for (int k = n - 2; k >= 0; k--) Graphics.Blit(levels[k + 1], levels[k], mat, 2);
                mat.SetTexture("_BloomTex", levels[0]);
                Graphics.Blit(src, dst, mat, 3);
                for (int k = 0; k < n; k++) { RenderTexture.ReleaseTemporary(levels[k]); levels[k] = null; }
            }
            else
            {
                mat.SetTexture("_BloomTex", Texture2D.blackTexture);
                Graphics.Blit(src, dst, mat, 3);
            }
        }
    }
}
