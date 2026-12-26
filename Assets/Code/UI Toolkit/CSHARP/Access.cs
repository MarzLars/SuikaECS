using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>
    /// Accessibility choices. They belong to the device rather than the player, so they also apply
    /// to the boot and login screens.
    /// </summary>
    public static class Access
    {
        public enum Vision { Off, Protanopia, Deuteranopia, Tritanopia }
        public enum Particles { Full, Few, Off }

        [System.Serializable]
        sealed class Data
        {
            public int textSize;
            public bool dyslexiaFont;
            public int vision;
            public bool contrast;
            public bool noShake;
            public bool noFlash;
            public bool lessMotion;
            public int particles;
            public bool noHaptics;
        }

        const string Key = "NightVault.access";
        static readonly float[] Scales = { 1, 1.18f, 1.36f };
        static Data data;
        static Font dyslexic;
        static FilterFunctionDefinition visionFilter;

        static Data Current {
            get {
                if (data != null) return data;
                data = new Data();
                if (PlayerPrefs.HasKey(Key)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), data);
                else {
                    // Start from the system's text size.
                    float system = AccessibilitySettings.fontScale;
                    data.textSize = system >= 1.3f ? 2 : system >= 1.1f ? 1 : 0;
                }
                return data;
            }
        }

        public static int TextSize {
            get => Mathf.Clamp(Current.textSize, 0, Scales.Length - 1);
            set { Current.textSize = value % Scales.Length; Save(); }
        }
        public static bool DyslexiaFont { get => Current.dyslexiaFont; set { Current.dyslexiaFont = value; Save(); } }
        public static Vision ColorVision {
            get => (Vision)Mathf.Clamp(Current.vision, 0, 3);
            set { Current.vision = (int)value % 4; Save(); }
        }
        public static bool HighContrast { get => Current.contrast; set { Current.contrast = value; Save(); } }
        public static bool Shake { get => !Current.noShake; set { Current.noShake = !value; Save(); } }
        public static bool Flashing { get => !Current.noFlash; set { Current.noFlash = !value; Save(); } }
        public static bool Motion { get => !Current.lessMotion; set { Current.lessMotion = !value; Save(); } }
        public static Particles ParticleLevel {
            get => (Particles)Mathf.Clamp(Current.particles, 0, 2);
            set { Current.particles = (int)value % 3; Save(); }
        }
        public static bool Vibration { get => !Current.noHaptics; set { Current.noHaptics = !value; Save(); } }

        static void Save() {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        public static Font DyslexicFont =>
            dyslexic ? dyslexic : dyslexic = Resources.Load<Font>("Fonts/OpenDyslexic-Regular");

        /// <summary>
        /// Sets a font size through the player's text setting. Enlarged or dyslexia text shrinks as far as
        /// it must to stay inside its box.
        /// </summary>
        public static void Size(VisualElement text, float size) {
            float scale = Scales[TextSize];
            // Translations run longer than English, so they are fitted too.
            if (scale <= 1 && !DyslexiaFont && L.Language == "en") {
                text.style.fontSize = size;
                text.style.unityTextAutoSize = StyleKeyword.Null;
                return;
            }
            text.style.fontSize = size * scale;
            text.style.unityTextAutoSize = new TextAutoSize(TextAutoSizeMode.BestFit, size * .7f, size * scale);
        }

        /// <summary>Applies the text setting to a UXML screen, whose sizes come from its style sheet.</summary>
        public static void ScaleText(VisualElement root) {
            const string done = "access-scaled";
            if (root == null || root.ClassListContains(done) ||
                TextSize == 0 && !DyslexiaFont && L.Language == "en") return;
            root.AddToClassList(done);
            // Sizes are only known once the styles have resolved.
            root.schedule.Execute(() => root.Query<TextElement>().ForEach(text => {
                float size = text.resolvedStyle.fontSize;
                if (size > 0) Size(text, size);
            })).StartingIn(50);
        }

        /// <summary>Applies the font and the colour filters to a screen's root element.</summary>
        public static void Apply(VisualElement root) {
            if (root == null) return;
            root.style.unityFontDefinition = DyslexiaFont && DyslexicFont
                ? FontDefinition.FromFont(DyslexicFont) : new StyleFontDefinition(StyleKeyword.Null);
            var filters = new List<FilterFunction>();
            if (ColorVision != Vision.Off && VisionFilter != null) {
                var correct = new FilterFunction(VisionFilter);
                correct.AddParameter(new FilterParameter((float)ColorVision));
                filters.Add(correct);
            }
            if (HighContrast) {
                var contrast = new FilterFunction(FilterFunctionType.Contrast);
                contrast.AddParameter(new FilterParameter(1.3f));
                filters.Add(contrast);
            }
            if (filters.Count == 0) root.style.filter = StyleKeyword.Null;
            else root.style.filter = filters;
        }

        static FilterFunctionDefinition VisionFilter {
            get {
                if (visionFilter) return visionFilter;
                var shader = Resources.Load<Shader>("ColorVision");
                if (!shader || !shader.isSupported) return null;
                var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                visionFilter = ScriptableObject.CreateInstance<FilterFunctionDefinition>();
                visionFilter.hideFlags = HideFlags.HideAndDontSave;
                visionFilter.filterName = "ColorVision";
                visionFilter.parameters = new[] {
                    new FilterParameterDeclaration { name = "Mode", interpolationDefaultValue = new FilterParameter(0f) }
                };
                visionFilter.passes = new[] {
                    new PostProcessingPass {
                        material = material, passIndex = 0,
                        parameterBindings = new[] { new ParameterBinding { index = 0, name = "_Mode" } }
                    }
                };
                return visionFilter;
            }
        }
    }
}
