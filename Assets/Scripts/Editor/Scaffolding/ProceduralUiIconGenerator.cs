using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Clase heredada retirada tras la migración a iconos Phosphor Bold, skins 9-Slice
    /// y fuentes TMP SDF gestionadas por <see cref="CampusUiAssetPipeline"/>.
    /// </summary>
    [Obsolete("Retirado en favor de CampusUiAssetPipeline y CampusUiThemeAsset.")]
    public static class ProceduralUiIconGenerator
    {
        public const string IconsDirectory = "Assets/Textures/UI/Icons";
        public const string SkinsDirectory = "Assets/Textures/UI/Skins";
        public const string FontsDirectory = "Assets/Fonts";

        public static void EnsureProjectFonts(out Font displayFont, out Font bodyFont, out Font boldFont)
        {
            displayFont = null;
            bodyFont = null;
            boldFont = null;
        }

        public static Dictionary<string, Sprite> GenerateAndLoadAllIcons()
        {
            return new Dictionary<string, Sprite>(StringComparer.Ordinal);
        }

        public static Dictionary<string, Sprite> GenerateAndLoadAllSkins()
        {
            return new Dictionary<string, Sprite>(StringComparer.Ordinal);
        }

        public static Sprite LoadIcon(string iconName)
        {
            return null;
        }

        public static Sprite LoadSkin(string skinName)
        {
            return null;
        }
    }
}
