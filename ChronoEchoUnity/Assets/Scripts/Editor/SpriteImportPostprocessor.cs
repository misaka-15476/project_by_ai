using System;
using UnityEditor;
using UnityEngine;

namespace ChronoEcho.Editor
{
    /// <summary>
    /// Automatically enforces crisp pixel-art import settings on any sliced PNG
    /// dropped under Assets/Art/Sliced/ or Assets/Resources/Art/Sliced/.
    /// </summary>
    public sealed class SpriteImportPostprocessor : AssetPostprocessor
    {
        private const string SlicedFolderA = "Assets/Art/Sliced/";
        private const string SlicedFolderB = "Assets/Resources/Art/Sliced/";

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;

            string normalized = assetPath.Replace('\\', '/');
            bool isSlicedPng =
                normalized.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                (normalized.StartsWith(SlicedFolderA, StringComparison.OrdinalIgnoreCase) ||
                 normalized.StartsWith(SlicedFolderB, StringComparison.OrdinalIgnoreCase));

            if (!isSlicedPng) return;

            if (normalized.IndexOf("/_QC/", StringComparison.OrdinalIgnoreCase) >= 0) return;

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ResolvePixelsPerUnit(normalized);
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.anisoLevel = 0;
        }

        private static float ResolvePixelsPerUnit(string normalizedPath)
        {
            if (normalizedPath.IndexOf("/Tileset_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 256f;
            if (normalizedPath.IndexOf("/Hero_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 180f;
            if (normalizedPath.IndexOf("/Enemies_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 280f;
            if (normalizedPath.IndexOf("/Archon_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 256f;
            if (normalizedPath.IndexOf("/Props_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 341f;
            if (normalizedPath.IndexOf("/VFX_Master/", StringComparison.OrdinalIgnoreCase) >= 0) return 192f;
            if (normalizedPath.IndexOf("/Background_", StringComparison.OrdinalIgnoreCase) >= 0) return 100f;
            return 256f;
        }
    }
}
