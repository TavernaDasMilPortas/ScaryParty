using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

namespace ScaryParty.UI.Piaria.Core
{
    // Presentation only. Reuses the approved intermission sprites and the original UI catalog.
    // Never owns input, network state, timers, or modal visibility.
    public static class PiariaGallerySkin
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private const string Art = "NightIntermissionArt/";
        public static readonly Color DarkInk = new Color32(53, 23, 13, 255);
        private static readonly Color Cream = new Color32(255, 239, 215, 255);
        private static readonly Color GreenInk = new Color32(60, 96, 31, 255);
        private static readonly Color RedInk = new Color32(153, 43, 31, 255);
        private static readonly Color OrangeInk = new Color32(135, 65, 23, 255);
        private static readonly Color BlueInk = new Color32(32, 82, 120, 255);

        public static Sprite Load(string name)
        {
            if (!Sprites.TryGetValue(name, out var sprite))
            {
                sprite = Resources.Load<Sprite>(Art + name);
                Sprites[name] = sprite;
            }
            return sprite;
        }

        private static void ArtOn(VisualElement element, Sprite sprite, int slice, Color tint)
        {
            if (element == null || sprite == null) return;
            var s = element.style;
            s.backgroundImage = new StyleBackground(sprite);
            s.backgroundColor = Color.clear;
            s.unityBackgroundImageTintColor = tint;
            s.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            s.unitySliceLeft = slice;
            s.unitySliceRight = slice;
            s.unitySliceTop = slice;
            s.unitySliceBottom = slice;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 0;
        }

        public static void Font(VisualElement element, bool title = false)
        {
            if (element == null) return;
            var catalog = PiariaUIAssetCatalog.Instance;
            var font = title ? catalog?.fontCastleChunk : (catalog?.fontMunstar ?? catalog?.fontLostTumbler);
            if (font != null) element.style.unityFont = font;
        }

        // Convert light-on-dark legacy statuses to readable ink without losing the status hue.
        public static Color Ink(Color original)
        {
            float max = Mathf.Max(original.r, Mathf.Max(original.g, original.b));
            float min = Mathf.Min(original.r, Mathf.Min(original.g, original.b));
            if (max - min < .19f) return DarkInk;
            if (original.g > original.r * 1.14f && original.g > original.b * 1.12f) return GreenInk;
            if (original.r > original.g * 1.35f && original.r > original.b * 1.25f) return RedInk;
            if (original.b > original.r * 1.1f && original.b > original.g * 1.06f) return BlueInk;
            if (original.r > original.b * 1.2f) return OrangeInk;
            return DarkInk;
        }

        public static void Text(VisualElement element, Color oldColor, bool title = false)
        {
            if (element == null) return;
            Font(element, title);
            element.style.color = element is Button ? Cream : Ink(oldColor);
        }

        public static void Panel(VisualElement element, bool compact = false)
        {
            if (element == null) return;
            element.style.backgroundColor = (Color)new Color32(249, 210, 176, 255);
            ArtOn(element, Load("GalleryPanel") ?? Load("Ticket"), 18, Color.white);
            element.style.color = DarkInk;
            Font(element);
        }

        public static void Card(VisualElement element, bool selected = false)
        {
            if (element == null) return;
            string stateClass = selected ? "gallery-card-selected" : "gallery-card-normal";
            if (element.ClassListContains(stateClass)) return;
            element.EnableInClassList("gallery-card-selected", selected);
            element.EnableInClassList("gallery-card-normal", !selected);
            element.style.backgroundColor = (Color)new Color32(249, 210, 176, 255);
            ArtOn(element, Load(selected ? "GallerySelected" : "GalleryCard") ?? Load("Ticket"), 18, Color.white);
            element.style.color = DarkInk;
            Font(element);
        }

        public static void Button(VisualElement element, Color oldColor)
        {
            if (element == null) return;
            string key = "Orange";
            Color tint = Color.white;
            if (oldColor.g > oldColor.r * 1.12f && oldColor.g > oldColor.b * 1.1f) key = "Green";
            else if (oldColor.b > oldColor.r * 1.1f && oldColor.b > oldColor.g * 1.04f) key = "Blue";
            else if (oldColor.r > oldColor.g * 1.45f && oldColor.r > oldColor.b * 1.3f)
                tint = new Color32(255, 135, 155, 255);
            else if (Mathf.Max(oldColor.r, Mathf.Max(oldColor.g, oldColor.b)) - Mathf.Min(oldColor.r, Mathf.Min(oldColor.g, oldColor.b)) < .10f)
            { key = "Tab"; tint = new Color32(211, 190, 171, 255); }
            element.style.backgroundColor = oldColor;
            ArtOn(element, Load(key), key == "Tab" ? 22 : 18, tint);
            element.style.color = Cream;
            Font(element, true);
            element.style.whiteSpace = WhiteSpace.Normal;
            if (!element.ClassListContains("gallery-feedback-bound"))
            {
                element.AddToClassList("gallery-feedback-bound");
                if (element is Button button && UIFeedbackService.Instance != null) UIFeedbackService.Instance.BindButton(button);
                else UIToolkitTweenService.BindInteractiveFeedback(element, 1.025f, .97f);
            }
        }

        public static void Tab(VisualElement element, bool selected)
        {
            if (element == null) return;
            ArtOn(element, Load(selected ? "TabActive" : "Tab"), 22, Color.white);
            element.style.color = selected ? DarkInk : Cream;
            Font(element, true);
        }

        public static void Track(VisualElement element)
        {
            if (element == null) return;
            var sprite = PiariaUIAssetCatalog.Instance?.progressBarFrame;
            if (sprite != null) ArtOn(element, sprite, 0, Color.white);
            else Card(element);
        }

        public static void Fill(VisualElement element, Color color)
        {
            if (element == null) return;
            element.style.backgroundColor = color;
            var sprite = ProgressSprite(color);
            if (sprite != null) ArtOn(element, sprite, 0, Color.white);
        }

        public static Sprite ProgressSprite(Color color)
        {
            string name = color.g > color.r * 1.08f && color.g > color.b * 1.08f ? "GalleryFillGreen"
                : color.b > color.r * 1.1f && color.b > color.g * 1.04f ? "GalleryFillBlue"
                : color.r > color.g * 1.45f ? "GalleryFillRed" : "GalleryFillOrange";
            return Load(name);
        }

        public static void Check(Toggle toggle, bool value)
        {
            if (toggle == null) return;
            var check = toggle.Q<VisualElement>(className: "unity-toggle__checkmark");
            if (check != null)
                ArtOn(check, Load(value ? "Green" : "GalleryCard"), 8, Color.white);
        }

        public static void Open(VisualElement element)
        {
            if (element != null) UIToolkitTweenService.PopIn(element, .22f, .96f);
        }
    }
}
