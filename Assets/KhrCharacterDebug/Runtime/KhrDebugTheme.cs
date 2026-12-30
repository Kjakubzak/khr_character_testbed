using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Panel = KhrCharacterDebug.SemanticDebugStyle.Panel;

namespace KhrCharacterDebug
{
    /// <summary>
    /// One look for runtime uGUI panels, from the tokens' <c>panel</c> block: dark translucent rounded panels with a
    /// subtle border, a title bar, and styled buttons, toggles, dropdowns, sliders, inputs and class chips. Sprites are
    /// built procedurally because the editor's built-in UI sprites are not available in a player.
    /// </summary>
    public static class KhrDebugTheme
    {
        public static Color Background => SemanticDebugStyle.ToColor(Panel.Background, Panel.BackgroundAlpha);
        public static Color Surface => SemanticDebugStyle.ToColor(Panel.Surface);
        public static Color SurfaceRaised => SemanticDebugStyle.ToColor(Panel.SurfaceRaised);
        public static Color Border => SemanticDebugStyle.ToColor(Panel.Border);
        public static Color TextPrimary => SemanticDebugStyle.ToColor(Panel.TextPrimary);
        public static Color TextSecondary => SemanticDebugStyle.ToColor(Panel.TextSecondary);
        public static Color TextMuted => SemanticDebugStyle.ToColor(Panel.TextMuted);

        /// <summary>Help lines, notes, purpose lines and placeholders (12 px, upright): the muted grey raised a notch
        /// toward secondary text, about 6.4:1 on the section surface.</summary>
        public static Color HintText => Color.Lerp(TextMuted, TextSecondary, 0.45f);
        public static Color Hover => Color.Lerp(SurfaceRaised, TextPrimary, 0.08f);
        public static Color Pressed => Color.Lerp(SurfaceRaised, TextPrimary, 0.16f);

        // Chrome never uses a class hue: blue means only FILE and SPEC-CALC (token panel.accent is not used).

        /// <summary>Selected tabs and toggle buttons: this text colour in bold, a 2 px underline in it and the
        /// <see cref="Hover"/> fill (<see cref="SetSelected"/>).</summary>
        public static Color ChromeSelected => TextPrimary;
        /// <summary>Tabs the scene does not offer and dimmed buttons: this text colour, regular, with no fill and no
        /// outline (<see cref="SetDimmed"/>).</summary>
        public static Color ChromeDimmed => TextMuted;
        /// <summary>The 1 px outline of buttons, toggle boxes, slider tracks, fields and dropdowns: 4.8:1 on the
        /// surface and 4.2:1 on the control fill. Never on the u/v bar, where an outline means u.</summary>
        public static Color ControlOutline => TextMuted;
        /// <summary>The u/v bar track: an opaque fill with no stroke.</summary>
        public static Color UvTrack => SemanticDebugStyle.ToColor("#3A404C");
        public static Color SliderFill => TextMuted;
        public static Color SliderKnob => TextSecondary;
        public static Color ToggleCheck => TextPrimary;
        /// <summary>The fill of a Debug panel card.</summary>
        public static Color CardFill => new Color(Surface.r, Surface.g, Surface.b, 0.85f);
        /// <summary>The plate behind a 3D label.</summary>
        public static Color LabelPlate => SemanticDebugStyle.ToColor(Panel.Background, 0.78f);
        /// <summary>The FILE rule and frame colour, from the token <c>classes.file.fill</c>.</summary>
        public static Color FileRule => SemanticDebugStyle.Fill(DebugClass.File);

        // Type scale. Nothing is under 12 px except chip words.
        public const int TitleFontSize = 16;
        /// <summary>Section and card titles.</summary>
        public const int SectionTitleFontSize = 14;
        /// <summary>Data rows, controls and sample-panel button text (token <c>fontSize</c>).</summary>
        public const int BodyFontSize = Panel.FontSize;
        /// <summary>Secondary text, table cells, tabs, small buttons and 3D labels.</summary>
        public const int SmallFontSize = 12;
        /// <summary>Chip words only (token <c>fontSizeSmall</c>).</summary>
        public const int ChipFontSize = Panel.FontSizeSmall;
        /// <summary>Actions and hints at the right of a title bar.</summary>
        public const int TitleActionFontSize = SmallFontSize;
        public const string SelectedUnderlineName = "SelectedUnderline";
        public const float TitleBarHeight = 32f;
        public const float ControlHeight = 26f;
        public const float PanelSpacing = 8f;

        /// <summary>Inner padding of every panel shell: 10 left and right, 8 top and bottom.</summary>
        public static RectOffset PanelPadding() => new RectOffset(10, 10, 8, 8);

        // Canvas sort orders, lowest first: later canvases draw over earlier ones.
        public const int SortScene = 100;
        public const int SortViewBar = 200;
        public const int SortDebug = 400;
        public const int SortHelp = 900;
        public const int SortCredit = 1000;

        private static Font _font;
        private static readonly Dictionary<(int, bool), Sprite> Rounded = new Dictionary<(int, bool), Sprite>();
        private static Sprite _arrow;
        private static Sprite _grip;
        private static Sprite _check;

        /// <summary><c>LegacyRuntime.ttf</c>, or <c>Arial.ttf</c> on editors that predate it.</summary>
        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _font;
            }
        }

        /// <summary>A white 9-sliced rounded rectangle (or 1 px outline of one) to tint with <see cref="Image.color"/>.</summary>
        public static Sprite RoundedSprite(int radius, bool outline = false)
        {
            radius = Mathf.Clamp(radius, 1, 32);
            if (Rounded.TryGetValue((radius, outline), out var cached) && cached != null) return cached;
            int size = radius * 2 + 4;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    if (outline) alpha *= 1f - Mathf.Clamp01(radius - 1f - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            var sprite = MakeSprite(pixels, size, size, radius + 1);
            Rounded[(radius, outline)] = sprite;
            return sprite;
        }

        /// <summary>A small white downward triangle for dropdown arrows.</summary>
        public static Sprite ArrowSprite
        {
            get
            {
                if (_arrow != null) return _arrow;
                const int w = 12, h = 8;
                var pixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float halfWidth = (y + 0.5f) / h * (w * 0.5f);
                        float alpha = Mathf.Clamp01(halfWidth - Mathf.Abs(x + 0.5f - w * 0.5f) + 0.5f);
                        pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                return _arrow = MakeSprite(pixels, w, h, 0);
            }
        }

        /// <summary>Three diagonal ridges for a bottom-right resize grip; mirror it with a negative scale for other corners.</summary>
        public static Sprite GripSprite
        {
            get
            {
                if (_grip != null) return _grip;
                const int s = 16;
                var pixels = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        int d = (s - 1 - x) + y;
                        bool ridge = d < s && (d % 5 == 1 || d % 5 == 2);
                        pixels[y * s + x] = new Color32(255, 255, 255, (byte)(ridge ? 255 : 0));
                    }
                return _grip = MakeSprite(pixels, s, s, 0);
            }
        }

        /// <summary>A white check mark for toggle boxes.</summary>
        public static Sprite CheckSprite
        {
            get
            {
                if (_check != null) return _check;
                const int s = 16;
                var a = new Vector2(3f, 8.5f);
                var b = new Vector2(6.5f, 4.5f);
                var c = new Vector2(13f, 12f);
                var pixels = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c));
                        float alpha = Mathf.Clamp01(1.6f - d);
                        pixels[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                return _check = MakeSprite(pixels, s, s, 0);
            }
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private static Sprite MakeSprite(Color32[] pixels, int width, int height, int border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // ── Surfaces ───────────────────────────────────────────────────

        public static void Fill(Image image, Color color, int radius)
        {
            image.sprite = RoundedSprite(radius);
            image.type = Image.Type.Sliced;
            image.color = color;
        }

        /// <summary>Adds a 1 px rounded outline that draws over <paramref name="target"/> and ignores layout and clicks.</summary>
        public static Image AddOutline(RectTransform target, Color color, int radius)
        {
            var go = new GameObject("Outline", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(target, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = go.GetComponent<Image>();
            image.sprite = RoundedSprite(radius, true);
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static readonly List<RectTransform> PanelList = new List<RectTransform>();

        /// <summary>Every live panel styled with <see cref="StylePanel"/>; overlay labels keep off them.</summary>
        public static IReadOnlyList<RectTransform> Panels
        {
            get
            {
                PanelList.RemoveAll(p => p == null);
                return PanelList;
            }
        }

        /// <summary>Dark rounded panel with a subtle border: translucent, or opaque where text behind it would ghost through.</summary>
        public static void StylePanel(Image panel, bool opaque = false)
        {
            Fill(panel, opaque ? SemanticDebugStyle.ToColor(Panel.Background) : Background, Panel.Radius);
            AddOutline((RectTransform)panel.transform, Border, Panel.Radius);
            if (!PanelList.Contains(panel.rectTransform)) PanelList.Add(panel.rectTransform);
        }

        /// <summary>Title bar row, <see cref="TitleBarHeight"/> high: the bold title on a raised strip the user drags to
        /// move the panel. Actions added after the title sit at its right.</summary>
        public static RectTransform TitleBar(RectTransform panel, string title, out Text titleText)
        {
            var bar = new GameObject("TitleBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)bar.transform;
            rt.SetParent(panel, false);
            Fill(bar.GetComponent<Image>(), SurfaceRaised, Panel.Radius - 2);
            var layout = bar.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 4, 4);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var le = bar.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = TitleBarHeight;
            le.flexibleWidth = 1f;

            titleText = Label(rt, title, TitleFontSize, TextPrimary, FontStyle.Bold);
            titleText.raycastTarget = false;
            titleText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            return rt;
        }

        /// <summary>
        /// A screen-space overlay canvas on <paramref name="go"/> at sort order <paramref name="order"/> (one of the
        /// <c>Sort*</c> constants), with a constant-pixel-size scaler that follows <see cref="UiScale"/>.
        /// </summary>
        public static Canvas OverlayCanvas(GameObject go, int order, bool raycasts = true)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            UiScale.Follow(go.AddComponent<CanvasScaler>());
            if (raycasts) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>
        /// The one panel shell: a rounded panel named "Panel" under <paramref name="canvas"/>, with the shell padding, a
        /// vertical layout, a title bar that moves it and a corner grip that resizes it (both with a
        /// <typeparamref name="TDrag"/>). The caller positions it and appends its rows.
        /// </summary>
        public static RectTransform PanelShell<TDrag>(Transform canvas, string title, bool opaque, out RectTransform titleBar, out Text titleText)
            where TDrag : KhrPanelDrag
        {
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)panel.transform;
            rt.SetParent(canvas, false);
            StylePanel(panel.GetComponent<Image>(), opaque);
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = PanelPadding();
            layout.spacing = PanelSpacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            titleBar = TitleBar(rt, string.IsNullOrEmpty(title) ? "Panel" : title, out titleText);
            titleBar.gameObject.AddComponent<TDrag>().Init(rt, KhrPanelDrag.DragMode.Move);
            var grip = Grip(rt);
            grip.gameObject.AddComponent<TDrag>().Init(rt, KhrPanelDrag.DragMode.Resize);
            return rt;
        }

        /// <summary>A small 12 px label at the right of a title bar.</summary>
        public static Text TitleAction(RectTransform titleBar, string text)
        {
            var t = Label(titleBar, text, TitleActionFontSize, HintText);
            t.alignment = TextAnchor.MiddleRight;
            return t;
        }

        /// <summary>
        /// A styled dropdown under <paramref name="parent"/>: caption and item texts wired (some uGUI versions leave
        /// them null), file strings shown literally, and a long caption clipped before the arrow.
        /// </summary>
        public static Dropdown Dropdown(Transform parent, string name = "Dropdown")
        {
            var go = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var dropdown = go.GetComponent<Dropdown>();
            if (dropdown.captionText == null)
            {
                var label = go.transform.Find("Label");
                if (label != null) dropdown.captionText = label.GetComponent<Text>();
            }
            if (dropdown.itemText == null)
                foreach (var t in go.GetComponentsInChildren<Text>(true))
                    if (t.gameObject.name == "Item Label") { dropdown.itemText = t; break; }
            StyleDropdown(dropdown);
            ClipCaption(dropdown);
            return dropdown;
        }

        /// <summary>A resize grip that ignores layout; position it in a free corner.</summary>
        public static RectTransform Grip(RectTransform panel)
        {
            var grip = new GameObject("ResizeGrip", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rt = (RectTransform)grip.transform;
            rt.SetParent(panel, false);
            rt.sizeDelta = new Vector2(16f, 16f);
            grip.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = grip.GetComponent<Image>();
            image.sprite = GripSprite;
            image.color = new Color(TextMuted.r, TextMuted.g, TextMuted.b, 0.8f);
            return rt;
        }

        // ── Text ───────────────────────────────────────────────────────

        public static Text Label(Transform parent, string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text ?? string.Empty;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            // File strings are shown as plain text, so a name such as "<color=red>" cannot restyle the panel.
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A wrapping label that grows to its text height.</summary>
        public static Text WrappingLabel(Transform parent, string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var t = Label(parent, text, size, color, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            // Takes only what its row has left after fixed items such as chips, and wraps there.
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
            le.minHeight = size + 6f;
            return t;
        }

        /// <summary>The one section heading style: the title as written, 14 px bold, over a 1 px divider. With a 4 px
        /// row gap above it, the title starts 16 px below the previous row.</summary>
        public static RectTransform SectionHeader(Transform parent, string title)
        {
            var go = new GameObject("Section", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 12, 2);
            layout.spacing = 3f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var t = Label(rt, title, SectionTitleFontSize, TextPrimary, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().minHeight = SectionTitleFontSize + 4f;
            Divider(rt);
            return rt;
        }

        public static Image Divider(Transform parent)
        {
            var go = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = Border;
            image.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 1f;
            le.flexibleWidth = 1f;
            return image;
        }

        // ── Chips ──────────────────────────────────────────────────────

        /// <summary>
        /// A class badge: solid fill for most classes, outlined for SPEC-CALC and tool warnings (as the tokens' fillStyle
        /// says), with the class's text-on-fill colour.
        /// </summary>
        public static RectTransform Chip(Transform parent, DebugClass cls, string text = null)
        {
            var token = SemanticDebugStyle.For(cls);
            bool outlined = token.FillStyle == "outline";
            var fill = SemanticDebugStyle.Fill(cls);
            return Chip(parent, text ?? SemanticDebugStyle.BadgeText(cls), fill,
                outlined ? SemanticDebugStyle.TextColor(cls) : SemanticDebugStyle.TextOnFill(cls), outlined, token.Italic);
        }

        public static RectTransform Chip(Transform parent, string text, Color fill, Color textColor, bool outlined = false, bool italic = false)
        {
            var go = new GameObject("Chip", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = RoundedSprite(4, outlined);
            image.type = Image.Type.Sliced;
            image.color = fill;
            image.raycastTarget = false;
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 1, 1);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 18f;
            le.flexibleWidth = 0f;
            var t = Label(rt, text, ChipFontSize, textColor, italic ? FontStyle.BoldAndItalic : FontStyle.Bold);
            t.alignment = TextAnchor.MiddleCenter;
            SetChipText(rt, text);
            return rt;
        }

        /// <summary>Changes a chip's text; the chip's minimum width follows, so a long row never squeezes it.</summary>
        public static void SetChipText(RectTransform chip, string text)
        {
            var t = chip.GetComponentInChildren<Text>(true);
            if (t == null) return;
            t.text = text ?? string.Empty;
            var layout = chip.GetComponent<HorizontalLayoutGroup>();
            float padding = layout != null ? layout.padding.horizontal : 0f;
            chip.GetComponent<LayoutElement>().minWidth = Mathf.Ceil(t.preferredWidth) + padding;
        }

        // ── Controls ───────────────────────────────────────────────────

        public static ColorBlock Block(Color normal, Color hover, Color pressed)
        {
            var block = ColorBlock.defaultColorBlock;
            block.normalColor = normal;
            block.highlightedColor = hover;
            block.pressedColor = pressed;
            block.selectedColor = hover;
            block.disabledColor = new Color(normal.r, normal.g, normal.b, 0.45f);
            block.colorMultiplier = 1f;
            block.fadeDuration = 0.08f;
            return block;
        }

        /// <summary>A neutral button: control fill, <see cref="ControlOutline"/> and body text. It never takes a class fill.</summary>
        public static void StyleButton(Button button)
        {
            if (button == null) return;
            if (button.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, ControlOutline, 6);
            }
            button.colors = Block(SurfaceRaised, Hover, Pressed);
            foreach (var t in button.GetComponentsInChildren<Text>(true))
            {
                t.font = Font;
                t.fontSize = BodyFontSize;
                t.color = TextPrimary;
            }
        }

        /// <summary>
        /// Marks a tab or toggle button as selected (<see cref="ChromeSelected"/>: bold TextPrimary caption, 2 px
        /// underline, <see cref="Hover"/> fill) or not (regular TextSecondary caption on the control fill).
        /// </summary>
        public static void SetSelected(Button button, bool selected)
        {
            if (button == null) return;
            var underline = button.transform.Find(SelectedUnderlineName);
            if (underline == null && selected) underline = Underline(button.transform);
            if (underline != null && underline.gameObject.activeSelf != selected) underline.gameObject.SetActive(selected);
            ApplyChrome(button);
        }

        public static bool IsSelected(Button button)
        {
            var underline = button != null ? button.transform.Find(SelectedUnderlineName) : null;
            return underline != null && underline.gameObject.activeSelf;
        }

        /// <summary>
        /// Dims a button (<see cref="ChromeDimmed"/>: muted regular caption, no fill, no outline) and makes it not
        /// interactable, or gives it back. A selected button keeps its underline while dimmed.
        /// </summary>
        public static void SetDimmed(Button button, bool dimmed)
        {
            if (button == null) return;
            button.interactable = !dimmed;
            ApplyChrome(button);
        }

        private static void ApplyChrome(Button button)
        {
            bool selected = IsSelected(button);
            bool dimmed = !button.interactable;
            var block = selected ? Block(Hover, Hover, Pressed) : Block(SurfaceRaised, Hover, Pressed);
            block.disabledColor = Color.clear;
            button.colors = block;
            var outline = button.transform.Find("Outline");
            if (outline != null && outline.gameObject.activeSelf == dimmed) outline.gameObject.SetActive(!dimmed);
            var caption = button.GetComponentInChildren<Text>(true);
            if (caption == null) return;
            caption.fontStyle = selected && !dimmed ? FontStyle.Bold : FontStyle.Normal;
            caption.color = dimmed ? ChromeDimmed : selected ? ChromeSelected : TextSecondary;
        }

        private static Transform Underline(Transform button)
        {
            var go = new GameObject(SelectedUnderlineName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(button, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(4f, 0f);
            rt.offsetMax = new Vector2(-4f, 2f);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = go.GetComponent<Image>();
            image.color = ChromeSelected;
            image.raycastTarget = false;
            return rt;
        }

        public static void StyleToggle(Toggle toggle)
        {
            if (toggle == null) return;
            if (toggle.targetGraphic is Image box)
            {
                Fill(box, Color.white, 4);
                AddOutline((RectTransform)box.transform, ControlOutline, 4);
                var rt = (RectTransform)box.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(2f, 0f);
                rt.sizeDelta = new Vector2(18f, 18f);
            }
            toggle.colors = Block(SurfaceRaised, Hover, Pressed);
            if (toggle.graphic is Image check)
            {
                check.sprite = CheckSprite;
                check.type = Image.Type.Simple;
                check.color = ToggleCheck;
                var rt = (RectTransform)check.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(2f, 2f);
                rt.offsetMax = new Vector2(-2f, -2f);
            }
        }

        public static void StyleSlider(Slider slider)
        {
            if (slider == null) return;
            var root = slider.transform;
            if (root.Find("Background") is RectTransform track && track.GetComponent<Image>() is Image trackImage)
            {
                Fill(trackImage, SurfaceRaised, 3);
                AddOutline(track, ControlOutline, 3);
                track.anchorMin = new Vector2(0f, 0.36f);
                track.anchorMax = new Vector2(1f, 0.64f);
            }
            if (root.Find("Fill Area") is RectTransform fillArea)
            {
                fillArea.anchorMin = new Vector2(0f, 0.36f);
                fillArea.anchorMax = new Vector2(1f, 0.64f);
            }
            if (slider.fillRect != null && slider.fillRect.GetComponent<Image>() is Image fill) Fill(fill, SliderFill, 3);
            if (slider.handleRect != null && slider.handleRect.GetComponent<Image>() is Image handle)
            {
                Fill(handle, Color.white, 7);
                slider.handleRect.anchorMin = new Vector2(slider.handleRect.anchorMin.x, 0.5f);
                slider.handleRect.anchorMax = new Vector2(slider.handleRect.anchorMax.x, 0.5f);
                slider.handleRect.sizeDelta = new Vector2(14f, 14f);
                slider.targetGraphic = handle;
            }
            var lit = Color.Lerp(SliderKnob, TextPrimary, 0.5f);
            slider.colors = Block(SliderKnob, lit, lit);
        }

        public static void StyleInput(InputField field)
        {
            if (field == null) return;
            if (field.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, ControlOutline, 6);
            }
            field.colors = Block(Surface, SurfaceRaised, SurfaceRaised);
            field.customCaretColor = true;
            field.caretColor = TextPrimary;
            field.selectionColor = new Color(TextMuted.r, TextMuted.g, TextMuted.b, 0.45f);
            if (field.textComponent != null)
            {
                field.textComponent.font = Font;
                field.textComponent.fontSize = BodyFontSize;
                field.textComponent.color = TextPrimary;
            }
            if (field.placeholder is Text placeholder)
            {
                placeholder.font = Font;
                placeholder.fontSize = SmallFontSize;
                placeholder.color = HintText;
                placeholder.fontStyle = FontStyle.Normal;
            }
        }

        public static void StyleDropdown(Dropdown dropdown)
        {
            if (dropdown == null) return;
            if (dropdown.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, ControlOutline, 6);
            }
            dropdown.colors = Block(SurfaceRaised, Hover, Pressed);
            var root = dropdown.transform;
            if (root.Find("Arrow") is RectTransform arrow && arrow.GetComponent<Image>() is Image arrowImage)
            {
                arrowImage.sprite = ArrowSprite;
                arrowImage.type = Image.Type.Simple;
                arrowImage.color = TextSecondary;
                arrow.sizeDelta = new Vector2(10f, 6f);
                arrow.anchoredPosition = new Vector2(-12f, 0f);
            }
            if (dropdown.template != null)
            {
                if (dropdown.template.GetComponent<Image>() is Image templateImage)
                {
                    Fill(templateImage, new Color(Surface.r, Surface.g, Surface.b, 0.98f), 6);
                    AddOutline(dropdown.template, Border, 6);
                }
                var item = dropdown.template.GetComponentInChildren<Toggle>(true);
                if (item != null)
                {
                    item.colors = Block(new Color(1f, 1f, 1f, 0f), new Color(TextPrimary.r, TextPrimary.g, TextPrimary.b, 0.12f),
                        new Color(TextPrimary.r, TextPrimary.g, TextPrimary.b, 0.2f));
                    if (item.targetGraphic is Image itemBg) Fill(itemBg, Color.white, 4);
                    if (item.graphic is Image itemCheck)
                    {
                        Fill(itemCheck, ToggleCheck, 3);
                        var rt = (RectTransform)itemCheck.transform;
                        rt.sizeDelta = new Vector2(6f, 6f);
                    }
                }
                var scrollbar = dropdown.template.GetComponentInChildren<Scrollbar>(true);
                StyleScrollbar(scrollbar);
            }
            foreach (var t in dropdown.GetComponentsInChildren<Text>(true))
            {
                t.font = Font;
                t.fontSize = BodyFontSize;
                t.color = TextPrimary;
                t.supportRichText = false;
                // The default label rect is about 11 px tall in a 24 px row; truncation would draw no line at all.
                t.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        /// <summary>
        /// Cuts a long caption at the box's text area instead of letting it run under the arrow: the caption moves into
        /// a full-height RectMask2D with its left and right insets. Dropdown keeps writing captionText.
        /// </summary>
        public static void ClipCaption(Dropdown dropdown)
        {
            var caption = dropdown.captionText;
            if (caption == null || caption.transform.parent != dropdown.transform) return;
            var label = caption.rectTransform;
            var clip = new GameObject("CaptionClip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            clip.SetParent(dropdown.transform, false);
            clip.SetSiblingIndex(label.GetSiblingIndex());
            clip.anchorMin = Vector2.zero;
            clip.anchorMax = Vector2.one;
            clip.offsetMin = new Vector2(label.offsetMin.x, 0f);
            clip.offsetMax = new Vector2(label.offsetMax.x, 0f);
            float bottom = label.offsetMin.y, top = label.offsetMax.y;
            label.SetParent(clip, false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(0f, bottom);
            label.offsetMax = new Vector2(0f, top);
        }

        public static void StyleScrollbar(Scrollbar scrollbar)
        {
            if (scrollbar == null) return;
            if (scrollbar.GetComponent<Image>() is Image track) Fill(track, new Color(0f, 0f, 0f, 0.15f), 3);
            if (scrollbar.handleRect != null && scrollbar.handleRect.GetComponent<Image>() is Image handle)
            {
                Fill(handle, Color.white, 3);
                scrollbar.targetGraphic = handle;
            }
            scrollbar.colors = Block(Border, Color.Lerp(Border, TextPrimary, 0.25f), TextSecondary);
            var rt = (RectTransform)scrollbar.transform;
            if (scrollbar.direction == Scrollbar.Direction.BottomToTop || scrollbar.direction == Scrollbar.Direction.TopToBottom)
                rt.sizeDelta = new Vector2(8f, rt.sizeDelta.y);
        }

        public static void StyleScrollView(ScrollRect scroll)
        {
            if (scroll == null) return;
            if (scroll.GetComponent<Image>() is Image bg) bg.color = new Color(0f, 0f, 0f, 0f);
            StyleScrollbar(scroll.verticalScrollbar);
            if (scroll.horizontalScrollbar != null)
            {
                scroll.horizontalScrollbar.gameObject.SetActive(false);
                scroll.horizontalScrollbar = null;
            }
            scroll.verticalScrollbarSpacing = 2f;
            scroll.scrollSensitivity = 24f;
        }

        /// <summary>Adds an EventSystem with the module for the active input backend, unless any exists (even inactive).</summary>
        public static void EnsureEventSystem()
        {
            if (KhrFind.All<EventSystem>(true).Length > 0) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_LEGACY_INPUT_MANAGER
            go.AddComponent<StandaloneInputModule>();
#elif ENABLE_INPUT_SYSTEM && KHR_DEBUG_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#endif
        }
    }
}
