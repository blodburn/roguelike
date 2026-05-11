using UnityEngine;

namespace UI
{
    public static class GuiScaleUtility
    {
        private const float ReferenceHeight = 844f;
        private const float DefaultGuiMaxScale = 1.45f;
        private const float DefaultFontMaxScale = 2.25f;
        private const float FontScaleMultiplier = 1.5f;

        public static float GetScale(float maxScale = DefaultGuiMaxScale)
        {
            if (Screen.height <= 0)
                return 1f;

            return Mathf.Clamp(Screen.height / ReferenceHeight, 1f, Mathf.Max(1f, maxScale));
        }

        public static float GetFontScale(float maxScale = DefaultFontMaxScale)
        {
            if (Screen.height <= 0)
                return Mathf.Clamp(FontScaleMultiplier, 1f, Mathf.Max(1f, maxScale));

            float responsiveScale = GetScale(maxScale);
            return Mathf.Clamp(responsiveScale * FontScaleMultiplier, FontScaleMultiplier, Mathf.Max(FontScaleMultiplier, maxScale));
        }

        public static float GetScaledScreenWidth(float scale)
        {
            return scale > 0f ? Screen.width / scale : Screen.width;
        }

        public static float GetScaledScreenHeight(float scale)
        {
            return scale > 0f ? Screen.height / scale : Screen.height;
        }

        public static GUISkin CreateScaledSkin(GUISkin source, float fontScale)
        {
            GUISkin skin = Object.Instantiate(source);
            ScaleStyleFont(skin.label, fontScale);
            ScaleStyleFont(skin.button, fontScale);
            ScaleStyleFont(skin.box, fontScale);
            ScaleStyleFont(skin.window, fontScale);
            ScaleStyleFont(skin.toggle, fontScale);
            ScaleStyleFont(skin.textField, fontScale);
            ScaleStyleFont(skin.textArea, fontScale);
            ScaleStyleFont(skin.horizontalSlider, fontScale);
            ScaleStyleFont(skin.horizontalSliderThumb, fontScale);
            ScaleStyleFont(skin.verticalSlider, fontScale);
            ScaleStyleFont(skin.verticalSliderThumb, fontScale);

            if (skin.customStyles != null)
            {
                for (int i = 0; i < skin.customStyles.Length; i++)
                    ScaleStyleFont(skin.customStyles[i], fontScale);
            }

            return skin;
        }

        public static int ScaleFontSize(int baseSize, float maxScale = DefaultFontMaxScale)
        {
            float scale = GetFontScale(maxScale);
            return Mathf.Max(baseSize, Mathf.RoundToInt(baseSize * scale));
        }

        private static void ScaleStyleFont(GUIStyle style, float scale)
        {
            if (style == null)
                return;

            int baseSize = style.fontSize > 0 ? style.fontSize : 13;
            style.fontSize = Mathf.Max(baseSize, Mathf.RoundToInt(baseSize * scale));
        }
    }
}
