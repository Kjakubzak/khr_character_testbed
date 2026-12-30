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

        /// <summary>The Debug panel's hint lines and italic descriptions: the muted grey raised a notch toward secondary
        /// text, since 11 px italic lines read poorly at its 4.8:1 on the section surface. Sample panels keep TextMuted.</summary>
        public static Color HintText => Color.Lerp(TextMuted, TextSecondary, 0.45f);
        public static Color Accent => SemanticDebugStyle.ToColor(Panel.Accent);
        public static Color Hover => Color.Lerp(SurfaceRaised, TextPrimary, 0.08f);
        public static Color Pressed => Color.Lerp(SurfaceRaised, Accent, 0.25f);

        public const int TitleFontSize = 16;
        /// <summary>Actions and hints at the right of a title bar.</summary>
        public const int TitleActionFontSize = 12;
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

        /// <summary>A section header: small bold accent caps over a 1 px divider.</summary>
        public static RectTransform SectionHeader(Transform parent, string title)
        {
            var go = new GameObject("Section", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 6, 2);
            layout.spacing = 3f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var t = Label(rt, (title ?? string.Empty).ToUpperInvariant(), Panel.FontSizeSmall, Accent, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().minHeight = Panel.FontSizeSmall + 4f;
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
            image.sprite = RoundedSprite(5, outlined);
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
            var t = Label(rt, text, Panel.FontSizeSmall, textColor, italic ? FontStyle.BoldAndItalic : FontStyle.Bold);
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

        public static void StyleButton(Button button, bool accent = false)
        {
            if (button == null) return;
            if (button.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, Border, 6);
            }
            button.colors = accent
                ? Block(Color.Lerp(Accent, Background, 0.35f), Accent, Color.Lerp(Accent, Color.white, 0.25f))
                : Block(SurfaceRaised, Hover, Pressed);
            foreach (var t in button.GetComponentsInChildren<Text>(true))
            {
                t.font = Font;
                t.fontSize = Panel.FontSize;
                t.color = accent ? Color.black : TextPrimary;
            }
        }

        public static void StyleToggle(Toggle toggle)
        {
            if (toggle == null) return;
            if (toggle.targetGraphic is Image box)
            {
                Fill(box, Color.white, 4);
                AddOutline((RectTransform)box.transform, Border, 4);
                var rt = (RectTransform)box.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(2f, 0f);
                rt.sizeDelta = new Vector2(18f, 18f);
            }
            toggle.colors = Block(SurfaceRaised, Hover, Pressed);
            if (toggle.graphic is Image check)
            {
                Fill(check, Accent, 3);
                var rt = (RectTransform)check.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(4f, 4f);
                rt.offsetMax = new Vector2(-4f, -4f);
            }
        }

        public static void StyleSlider(Slider slider)
        {
            if (slider == null) return;
            var root = slider.transform;
            if (root.Find("Background") is RectTransform track && track.GetComponent<Image>() is Image trackImage)
            {
                Fill(trackImage, Border, 3);
                track.anchorMin = new Vector2(0f, 0.36f);
                track.anchorMax = new Vector2(1f, 0.64f);
            }
            if (root.Find("Fill Area") is RectTransform fillArea)
            {
                fillArea.anchorMin = new Vector2(0f, 0.36f);
                fillArea.anchorMax = new Vector2(1f, 0.64f);
            }
            if (slider.fillRect != null && slider.fillRect.GetComponent<Image>() is Image fill) Fill(fill, Accent, 3);
            if (slider.handleRect != null && slider.handleRect.GetComponent<Image>() is Image handle)
            {
                Fill(handle, Color.white, 7);
                slider.handleRect.anchorMin = new Vector2(slider.handleRect.anchorMin.x, 0.5f);
                slider.handleRect.anchorMax = new Vector2(slider.handleRect.anchorMax.x, 0.5f);
                slider.handleRect.sizeDelta = new Vector2(14f, 14f);
                slider.targetGraphic = handle;
            }
            slider.colors = Block(TextPrimary, Color.white, Accent);
        }

        public static void StyleInput(InputField field)
        {
            if (field == null) return;
            if (field.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, Border, 6);
            }
            field.colors = Block(Surface, SurfaceRaised, SurfaceRaised);
            field.customCaretColor = true;
            field.caretColor = Accent;
            field.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f);
            if (field.textComponent != null)
            {
                field.textComponent.font = Font;
                field.textComponent.fontSize = Panel.FontSize;
                field.textComponent.color = TextPrimary;
            }
            if (field.placeholder is Text placeholder)
            {
                placeholder.font = Font;
                placeholder.fontSize = Panel.FontSize;
                placeholder.color = TextMuted;
                placeholder.fontStyle = FontStyle.Italic;
            }
        }

        public static void StyleDropdown(Dropdown dropdown)
        {
            if (dropdown == null) return;
            if (dropdown.targetGraphic is Image bg)
            {
                Fill(bg, Color.white, 6);
                AddOutline((RectTransform)bg.transform, Border, 6);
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
                    item.colors = Block(new Color(1f, 1f, 1f, 0f), new Color(Accent.r, Accent.g, Accent.b, 0.22f),
                        new Color(Accent.r, Accent.g, Accent.b, 0.35f));
                    if (item.targetGraphic is Image itemBg) Fill(itemBg, Color.white, 4);
                    if (item.graphic is Image itemCheck)
                    {
                        Fill(itemCheck, Accent, 3);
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
                t.fontSize = Panel.FontSize;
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
            scrollbar.colors = Block(Border, Color.Lerp(Border, TextPrimary, 0.25f), Accent);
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
