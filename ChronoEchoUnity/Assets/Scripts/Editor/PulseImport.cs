using UnityEditor;
using UnityEngine;
class PulseImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Resources/Pulse/")) return;
        var t=(TextureImporter)assetImporter;
        t.alphaIsTransparency=true;
        t.mipmapEnabled=false;
        t.npotScale=TextureImporterNPOTScale.None;
        t.maxTextureSize=512;
        t.textureCompression=TextureImporterCompression.CompressedHQ;
        t.filterMode=FilterMode.Bilinear;
        t.wrapMode=TextureWrapMode.Clamp;
    }
    void OnPreprocessAudio()
    {
        if(!assetPath.StartsWith("Assets/Resources/Pulse/")) return;
        var a=(AudioImporter)assetImporter;
        var settings=a.defaultSampleSettings;
        settings.compressionFormat=AudioCompressionFormat.PCM;
        settings.loadType=AudioClipLoadType.DecompressOnLoad;
        settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
        a.defaultSampleSettings=settings;
    }
}
