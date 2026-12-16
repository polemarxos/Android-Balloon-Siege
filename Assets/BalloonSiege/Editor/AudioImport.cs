using UnityEditor;
using UnityEngine;

namespace BalloonSiege.EditorTools
{
    /// <summary>Music streams from disk (small memory use); sound effects are small and loaded whole.</summary>
    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("BalloonSiege/Resources/Audio")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            bool music = assetPath.Contains("/Music/");
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.45f : 0.6f;
            imp.defaultSampleSettings = s;
            imp.forceToMono = !music;
            imp.loadInBackground = music;
        }
    }
}
