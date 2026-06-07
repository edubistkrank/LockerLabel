using System;
using System.Collections;
using System.Reflection;
using LockerLabel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LockerLabel.Components;

internal sealed class LockerLabelController : MonoBehaviour
{
    private static readonly string[] TextPaletteHex =
    {
        "#FFFFFF", "#F5F5F5", "#E0E0E0", "#BDBDBD", "#9E9E9E", "#757575", "#616161", "#424242", "#212121", "#000000",
        "#FFEBEE", "#FFCDD2", "#EF9A9A", "#E57373", "#EF5350", "#F44336", "#E53935", "#D32F2F", "#C62828", "#B71C1C",
        "#FCE4EC", "#F8BBD0", "#F48FB1", "#F06292", "#EC407A", "#E91E63", "#D81B60", "#C2185B", "#AD1457", "#880E4F",
        "#F3E5F5", "#E1BEE7", "#CE93D8", "#BA68C8", "#AB47BC", "#9C27B0", "#8E24AA", "#7B1FA2", "#6A1B9A", "#4A148C",
        "#EDE7F6", "#D1C4E9", "#B39DDB", "#9575CD", "#7E57C2", "#673AB7", "#5E35B1", "#512DA8", "#4527A0", "#311B92",
        "#E3F2FD", "#BBDEFB", "#90CAF9", "#64B5F6", "#42A5F5", "#2196F3", "#1E88E5", "#1976D2", "#1565C0", "#0D47A1",
        "#E0F7FA", "#B2EBF2", "#80DEEA", "#4DD0E1", "#26C6DA", "#00BCD4", "#00ACC1", "#0097A7", "#00838F", "#006064",
        "#E8F5E9", "#C8E6C9", "#A5D6A7", "#81C784", "#66BB6A", "#4CAF50", "#43A047", "#388E3C", "#2E7D32", "#1B5E20",
        "#FFFDE7", "#FFF9C4", "#FFF59D", "#FFF176", "#FFEE58", "#FFEB3B", "#FDD835", "#FBC02D", "#F9A825", "#F57F17",
        "#FFF3E0", "#FFE0B2", "#FFCC80", "#FFB74D", "#FFA726", "#FF9800", "#FB8C00", "#F57C00", "#EF6C00", "#E65100"
    };

    private static readonly Color[] TextPalette = BuildTextPalette();

    private static Color[] BuildTextPalette()
    {
        Color[] full = new Color[TextPaletteHex.Length];
        for (int i = 0; i < TextPaletteHex.Length; i++)
        {
            Color parsed;
            if (!ColorUtility.TryParseHtmlString(TextPaletteHex[i], out parsed))
            {
                parsed = Color.white;
            }

            full[i] = parsed;
        }

        Color[] reduced = new Color[80];
        int dst = 0;
        for (int row = 0; row < 10; row++)
        {
            int baseIndex = row * 10;
            for (int col = 2; col < 10; col++)
            {
                reduced[dst++] = full[baseIndex + col];
            }
        }

        return reduced;
    }

    private const string DefaultStorageLabelKey = "StorageLabel";

    private const string RuntimeLabelRootName = "LockerLabelVanilla";
    private const float LabelSizeScale = 0.20f;

    private static readonly Vector3 WorldLabelLocalPosition = new(0f, 1.8f, 0.265f);
    private static readonly Vector3 WorldLabelLocalEuler = new(0f, 180f, 0f);
    private static readonly Vector3 WorldLabelLocalScale = Vector3.one * 0.01f;

    private static readonly FieldInfo ItemsContainerLabelField = typeof(ItemsContainer).GetField("_label", BindingFlags.Instance | BindingFlags.NonPublic);

    private const float OcclusionCheckInterval = 0.1f;

    private StorageContainer storageContainer;
    private string saveId;
    private string customLabel = string.Empty;

    private int borderMode;
    private int borderPatternMode;
    private int textStyleMode;
    private int backgroundMode = -1;
    private int textColorMode;

    private float nextOcclusionCheckTime;

    private Transform runtimeLabelRoot;
    private RectTransform panelRect;
    private TMP_Text worldLabel;
    private Image backgroundImage;
    private Image borderImage;
    private RectTransform borderRect;
    private Image borderTop;
    private Image borderBottom;
    private Image borderLeft;
    private Image borderRight;
    private Outline borderOutline;
    private Sprite generatedBorderSprite;
    private Renderer[] labelRenderers = Array.Empty<Renderer>();

    internal int BorderMode => borderMode;
    internal int BorderPatternMode => borderPatternMode;
    internal int TextStyleMode => textStyleMode;
    internal int BackgroundMode => backgroundMode;
    internal int TextColorMode => textColorMode;
    internal Color CurrentTextColor => TextPalette[Mathf.Clamp(textColorMode, 0, TextPalette.Length - 1)];
    internal Color CurrentBackgroundColor => backgroundMode < 0
        ? new Color(0f, 0f, 0f, 0f)
        : TextPalette[Mathf.Clamp(backgroundMode, 0, TextPalette.Length - 1)];

    internal void Initialize(StorageContainer container)
    {
        if (container == null)
        {
            throw new ArgumentNullException(nameof(container));
        }

        storageContainer = container;

        bool loadedFromStore = TryLoadFromStore(out LockerLabelStateEntry entry);
        if (loadedFromStore)
        {
            customLabel = entry.Label ?? string.Empty;
            borderMode = Mathf.Clamp(entry.BorderMode, 0, 3);
            borderPatternMode = Mathf.Clamp(entry.BorderPatternMode, 0, 3);
            textStyleMode = Mathf.Clamp(entry.TextStyleMode, 0, 3);
            backgroundMode = entry.BackgroundMode;
            textColorMode = Mathf.Clamp(entry.TextColorMode, 0, Mathf.Max(0, TextPalette.Length - 1));
        }
        else
        {
            SyncLabelFromContainer();
        }

        EnsureWorldLabel();
        ApplyWorldTextSizing();
        ApplyLabel(false);
        UpdateLabelVisibility();
    }

    internal void HandleContainerDeserialized()
    {
        string recomputed = ComputeSaveId();
        if (!string.Equals(saveId, recomputed, StringComparison.Ordinal))
        {
            saveId = recomputed;
        }

        StartCoroutine(ApplyAfterDeserializeDeferred());
    }

    private IEnumerator ApplyAfterDeserializeDeferred()
    {
        yield return null;

        bool loadedFromStore = TryLoadFromStore(out LockerLabelStateEntry entry);
        if (loadedFromStore)
        {
            customLabel = entry.Label ?? string.Empty;
            borderMode = Mathf.Clamp(entry.BorderMode, 0, 3);
            borderPatternMode = Mathf.Clamp(entry.BorderPatternMode, 0, 3);
            textStyleMode = Mathf.Clamp(entry.TextStyleMode, 0, 3);
            backgroundMode = entry.BackgroundMode;
            textColorMode = Mathf.Clamp(entry.TextColorMode, 0, Mathf.Max(0, TextPalette.Length - 1));
            ApplyLabel(false);
            yield break;
        }

        SyncLabelFromContainer();
        ApplyLabel(false);
    }

    private bool TryLoadFromStore(out LockerLabelStateEntry entry)
    {
        saveId = ComputeSaveId();
        if (!string.IsNullOrWhiteSpace(saveId) && LockerLabelStateStore.TryGet(saveId, out entry) && entry != null)
        {
            return true;
        }

        entry = null;
        return false;
    }

    private void SyncLabelFromContainer()
    {
        if (storageContainer == null)
        {
            return;
        }

        string raw = storageContainer.storageLabel;
        if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw, DefaultStorageLabelKey, StringComparison.Ordinal))
        {
            customLabel = string.Empty;
            return;
        }

        customLabel = raw;
    }

    private void Update()
    {
        if (Time.time < nextOcclusionCheckTime)
        {
            return;
        }

        nextOcclusionCheckTime = Time.time + OcclusionCheckInterval;
        UpdateLabelVisibility();
    }

    internal string GetDisplayLabel()
    {
        return string.IsNullOrWhiteSpace(customLabel) ? string.Empty : customLabel;
    }

    internal string GetRenameHoverText()
    {
        Language language = Language.main;
        if (language != null)
        {
            string lockerEdit = language.Get("SmallLockerEditLabel");
            if (!string.IsNullOrWhiteSpace(lockerEdit) && !string.Equals(lockerEdit, "SmallLockerEditLabel", StringComparison.Ordinal))
                return lockerEdit;
        }
        return "Edit locker label";
    }

    internal void CycleBorderMode()
    {
        borderMode = (borderMode + 1) % 4;
        ApplyVisualStyle();
        SaveState();
    }

    internal void SetBorderMode(int index)
    {
        int normalized = index % 4;
        if (normalized < 0)
        {
            normalized += 4;
        }

        borderMode = normalized;
        ApplyVisualStyle();
        SaveState();
    }

    internal void CycleBorderPatternMode()
    {
        borderPatternMode = (borderPatternMode + 1) % 4;
        ApplyVisualStyle();
        SaveState();
    }

    internal void SetBorderPatternMode(int index)
    {
        int normalized = index % 4;
        if (normalized < 0)
        {
            normalized += 4;
        }

        borderPatternMode = normalized;
        ApplyVisualStyle();
        SaveState();
    }

    internal void CycleTextStyleMode()
    {
        textStyleMode = (textStyleMode + 1) % 4;
        ApplyVisualStyle();
        SaveState();
    }

    internal void SetTextStyleMode(int index)
    {
        int normalized = index % 4;
        if (normalized < 0)
        {
            normalized += 4;
        }

        textStyleMode = normalized;
        ApplyVisualStyle();
        SaveState();
    }

    internal int BackgroundColorCount => TextPalette.Length;

    internal Color GetBackgroundColorAt(int index)
    {
        if (index < 0 || index >= TextPalette.Length)
        {
            return TextPalette[0];
        }

        return TextPalette[index];
    }

    internal void SetBackgroundMode(int index)
    {
        if (index < 0)
        {
            backgroundMode = -1;
            ApplyVisualStyle();
            SaveState();
            return;
        }

        if (TextPalette.Length == 0)
        {
            return;
        }

        int normalized = index % TextPalette.Length;
        if (normalized < 0)
        {
            normalized += TextPalette.Length;
        }

        backgroundMode = normalized;
        ApplyVisualStyle();
        SaveState();
    }

    internal int TextColorCount => TextPalette.Length;

    internal Color GetTextColorAt(int index)
    {
        if (index < 0 || index >= TextPalette.Length)
        {
            return TextPalette[0];
        }

        return TextPalette[index];
    }

    internal void SetTextColorMode(int index)
    {
        if (TextPalette.Length == 0)
        {
            return;
        }

        int normalized = index % TextPalette.Length;
        if (normalized < 0)
        {
            normalized += TextPalette.Length;
        }

        textColorMode = normalized;
        ApplyVisualStyle();
        SaveState();
    }

    private void EnsureWorldLabel()
    {
        if (runtimeLabelRoot != null)
        {
            return;
        }

        Transform existing = transform.Find(RuntimeLabelRootName);
        if (existing != null)
        {
            runtimeLabelRoot = existing;
            panelRect = existing.GetComponentInChildren<RectTransform>(true);
            worldLabel = existing.GetComponentInChildren<TMP_Text>(true);
            backgroundImage = existing.Find("Panel/Background")?.GetComponent<Image>();
            Transform existingBorder = existing.Find("Panel/Border");
            borderRect = existingBorder as RectTransform;
            borderImage = existingBorder?.GetComponent<Image>();
            borderTop = existing.Find("Panel/Border/Top")?.GetComponent<Image>();
            borderBottom = existing.Find("Panel/Border/Bottom")?.GetComponent<Image>();
            borderLeft = existing.Find("Panel/Border/Left")?.GetComponent<Image>();
            borderRight = existing.Find("Panel/Border/Right")?.GetComponent<Image>();
            if (borderRect != null && borderImage == null)
            {
                borderImage = borderRect.gameObject.AddComponent<Image>();
                borderImage.raycastTarget = false;
            }
            borderOutline = borderImage != null ? borderImage.GetComponent<Outline>() : null;
            CacheRenderers(existing.gameObject);
            return;
        }

        GameObject root = new(RuntimeLabelRootName);
        runtimeLabelRoot = root.transform;
        runtimeLabelRoot.SetParent(transform, false);
        runtimeLabelRoot.localPosition = WorldLabelLocalPosition;
        runtimeLabelRoot.localEulerAngles = WorldLabelLocalEuler;
        runtimeLabelRoot.localScale = WorldLabelLocalScale;

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;

        root.AddComponent<CanvasScaler>();

        panelRect = root.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(220f, 56f);

        GameObject panel = new("Panel", typeof(RectTransform));
        RectTransform panelRt = (RectTransform)panel.transform;
        panelRt.SetParent(panelRect, false);
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        GameObject bg = new("Background", typeof(RectTransform), typeof(Image));
        RectTransform bgRt = (RectTransform)bg.transform;
        bgRt.SetParent(panelRt, false);
        bgRt.anchorMin = new Vector2(0.5f, 0.5f);
        bgRt.anchorMax = new Vector2(0.5f, 0.5f);
        bgRt.pivot = new Vector2(0.5f, 0.5f);
        bgRt.sizeDelta = new Vector2(180f, 34f);
        backgroundImage = bg.GetComponent<Image>();
        backgroundImage.raycastTarget = false;

        GameObject border = new("Border", typeof(RectTransform));
        borderRect = (RectTransform)border.transform;
        borderRect.SetParent(panelRt, false);
        borderRect.anchorMin = new Vector2(0.5f, 0.5f);
        borderRect.anchorMax = new Vector2(0.5f, 0.5f);
        borderRect.pivot = new Vector2(0.5f, 0.5f);
        borderRect.sizeDelta = new Vector2(180f, 34f);
        borderImage = border.AddComponent<Image>();
        borderImage.raycastTarget = false;

        borderTop = CreateBorderSegment(borderRect, "Top");
        borderBottom = CreateBorderSegment(borderRect, "Bottom");
        borderLeft = CreateBorderSegment(borderRect, "Left");
        borderRight = CreateBorderSegment(borderRect, "Right");

        GameObject textGo = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRt = (RectTransform)textGo.transform;
        textRt.SetParent(panelRt, false);
        textRt.anchorMin = new Vector2(0.5f, 0.5f);
        textRt.anchorMax = new Vector2(0.5f, 0.5f);
        textRt.pivot = new Vector2(0.5f, 0.5f);
        textRt.sizeDelta = new Vector2(172f, 30f);

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.raycastTarget = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.fontSize = 14f;
        tmp.text = string.Empty;

        CopyVanillaFontStyle(tmp);

        worldLabel = tmp;
        CacheRenderers(root);
        ApplyVisualStyle();
    }

    private static Image CreateBorderSegment(RectTransform parent, string name)
    {
        GameObject segment = new(name, typeof(RectTransform), typeof(Image));
        segment.transform.SetParent(parent, false);

        Image image = segment.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = Color.white;
        return image;
    }

    private void CopyVanillaFontStyle(TextMeshProUGUI target)
    {
        if (target == null)
        {
            return;
        }

        SmallStorage wallLocker = FindObjectOfType<SmallStorage>();
        if (wallLocker == null)
        {
            return;
        }

        TextMeshProUGUI source = wallLocker.GetComponentInChildren<TextMeshProUGUI>(true);
        if (source == null)
        {
            return;
        }

        target.font = source.font;
        target.fontSharedMaterial = source.fontSharedMaterial;
        target.fontStyle = source.fontStyle;
        target.characterSpacing = source.characterSpacing;
        target.wordSpacing = source.wordSpacing;
        target.lineSpacing = source.lineSpacing;
        target.enableAutoSizing = false;
        target.fontSizeMin = source.fontSizeMin * LabelSizeScale;
        target.fontSizeMax = source.fontSizeMax * LabelSizeScale;
        target.fontSize = source.fontSize * LabelSizeScale;
    }

    private void ApplyWorldTextSizing()
    {
        if (worldLabel == null)
        {
            return;
        }

        worldLabel.enableAutoSizing = false;
        worldLabel.fontSize = Mathf.Min(worldLabel.fontSize, 5.2f);
    }

    private void CacheRenderers(GameObject root)
    {
        labelRenderers = root != null ? root.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
    }

    private void UpdatePanelSizeFromText()
    {
        if (worldLabel == null || backgroundImage == null || borderRect == null)
        {
            return;
        }

        Vector2 preferred = worldLabel.GetPreferredValues(worldLabel.text ?? string.Empty);
        float width = Mathf.Clamp(preferred.x + 4f, 8f, 180f);
        float height = Mathf.Clamp(preferred.y + 1f, 8f, 24f);

        backgroundImage.rectTransform.sizeDelta = new Vector2(width, height);
        borderRect.sizeDelta = new Vector2(width, height);
    }

    private void SetWorldLabelText(string text)
    {
        if (worldLabel != null)
        {
            worldLabel.text = text;
        }

        ApplyWorldTextSizing();
        UpdatePanelSizeFromText();
    }

    private void ApplyVisualStyle()
    {
        if (worldLabel == null)
        {
            return;
        }

        Color textColor = CurrentTextColor;
        worldLabel.color = textColor;
        worldLabel.fontStyle = textStyleMode switch
        {
            1 => FontStyles.Bold,
            2 => FontStyles.Italic,
            3 => FontStyles.Underline,
            _ => FontStyles.Normal
        };

        UpdatePanelSizeFromText();

        if (backgroundImage != null)
        {
            bool showBackground = backgroundMode >= 0;
            backgroundImage.color = showBackground ? CurrentBackgroundColor : new Color(0f, 0f, 0f, 0f);
            backgroundImage.enabled = showBackground;
        }

        float thickness = borderMode switch
        {
            1 => 0.6f,
            2 => 0.9f,
            3 => 1.2f,
            _ => 0f
        };

        bool showBorder = thickness > 0f;
        bool useSegmentBorder = borderPatternMode == 0;

        ConfigureSegment(borderTop, showBorder && useSegmentBorder, textColor, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, thickness));
        ConfigureSegment(borderBottom, showBorder && useSegmentBorder, textColor, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, thickness));
        ConfigureSegment(borderLeft, showBorder && useSegmentBorder, textColor, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(thickness, 0f));
        ConfigureSegment(borderRight, showBorder && useSegmentBorder, textColor, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(thickness, 0f));

        if (borderImage != null)
        {
            borderImage.enabled = showBorder && !useSegmentBorder;
            borderImage.color = textColor;
            borderImage.sprite = borderImage.enabled
                ? BuildBorderSprite(
                    Mathf.CeilToInt(borderRect != null ? borderRect.sizeDelta.x : 180f),
                    Mathf.CeilToInt(borderRect != null ? borderRect.sizeDelta.y : 34f),
                    thickness,
                    borderPatternMode)
                : null;
            borderImage.type = Image.Type.Simple;
        }

        if (borderOutline != null)
        {
            borderOutline.enabled = false;
        }
    }

    private void UpdateLabelVisibility()
    {
        if (runtimeLabelRoot == null)
        {
            return;
        }

        bool hasCustomLabel = !string.IsNullOrWhiteSpace(customLabel);
        bool isVisible = hasCustomLabel && !IsOccludedByPhysics();

        runtimeLabelRoot.gameObject.SetActive(isVisible);

        if (backgroundImage != null)
        {
            backgroundImage.enabled = isVisible && backgroundMode >= 0;
        }

        bool showBorder = isVisible && borderMode > 0;
        bool useSegmentBorder = borderPatternMode == 0;
        if (borderTop != null)
        {
            borderTop.enabled = showBorder && useSegmentBorder;
        }

        if (borderBottom != null)
        {
            borderBottom.enabled = showBorder && useSegmentBorder;
        }

        if (borderLeft != null)
        {
            borderLeft.enabled = showBorder && useSegmentBorder;
        }

        if (borderRight != null)
        {
            borderRight.enabled = showBorder && useSegmentBorder;
        }

        if (borderImage != null)
        {
            borderImage.enabled = showBorder && !useSegmentBorder;
        }
    }

    private static void ConfigureSegment(Image segment, bool enabled, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta)
    {
        if (segment == null)
        {
            return;
        }

        segment.enabled = enabled;
        segment.color = color;
        RectTransform rt = segment.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = sizeDelta;
    }

    private Sprite BuildBorderSprite(int width, int height, float thickness, int patternMode)
    {
        const int scale = 12;
        int w = Mathf.Max(8, width) * scale;
        int h = Mathf.Max(8, height) * scale;
        int t = Mathf.Max(1, Mathf.RoundToInt(thickness * scale));

        if (generatedBorderSprite != null)
        {
            Texture2D previous = generatedBorderSprite.texture;
            Destroy(generatedBorderSprite);
            if (previous != null)
            {
                Destroy(previous);
            }
        }

        Texture2D texture = new Texture2D(w, h, TextureFormat.ARGB32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool edgePixel = x < t || x >= w - t || y < t || y >= h - t;
                if (!edgePixel)
                {
                    continue;
                }

                bool draw = patternMode switch
                {
                    0 => true,
                    1 => IsDashedPixel(x, y, w, h, t, t * 6, t * 4),
                    2 => IsDashedPixel(x, y, w, h, t, t * 2, t * 2),
                    _ => IsCornerArrow(x, y, w, h, t)
                };

                if (draw)
                {
                    pixels[(y * w) + x] = Color.white;
                }
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        generatedBorderSprite = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f * scale);
        return generatedBorderSprite;
    }

    private static bool IsDashedPixel(int x, int y, int w, int h, int t, int dashLen, int gapLen)
    {
        int period = Mathf.Max(1, dashLen + gapLen);

        if (y >= h - t || y < t)
        {
            return ShouldDrawDash(x, w, dashLen, period);
        }

        return ShouldDrawDash(y, h, dashLen, period);
    }

    private static bool ShouldDrawDash(int pos, int length, int dashLen, int period)
    {
        if (pos < dashLen || (length - 1 - pos) < dashLen)
        {
            return true;
        }

        return (pos % period) < dashLen;
    }

    private static bool IsCornerArrow(int x, int y, int w, int h, int t)
    {
        int arm = Mathf.Max(t * 3, Mathf.Min(w, h) / 7);

        bool topBand = y >= h - t;
        bool bottomBand = y < t;
        bool leftBand = x < t;
        bool rightBand = x >= w - t;

        bool topLeft = (leftBand && y >= h - arm) || (topBand && x < arm);
        bool topRight = (rightBand && y >= h - arm) || (topBand && x >= w - arm);
        bool bottomLeft = (leftBand && y < arm) || (bottomBand && x < arm);
        bool bottomRight = (rightBand && y < arm) || (bottomBand && x >= w - arm);

        return topLeft || topRight || bottomLeft || bottomRight;
    }

    private void OnDestroy()
    {
        if (generatedBorderSprite != null)
        {
            Texture2D previous = generatedBorderSprite.texture;
            Destroy(generatedBorderSprite);
            if (previous != null)
            {
                Destroy(previous);
            }

            generatedBorderSprite = null;
        }

        if (borderImage != null)
        {
            borderImage.sprite = null;
        }
    }

    private bool IsOccludedByPhysics()
    {
        Camera camera = MainCamera.camera;
        if (camera == null)
        {
            return false;
        }

        Vector3 origin = camera.transform.position;
        Vector3 target = runtimeLabelRoot.position;
        Vector3 delta = target - origin;
        float distance = delta.magnitude;

        if (distance <= 0.01f)
        {
            return false;
        }

        Vector3 direction = delta / distance;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            return false;
        }

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        Transform playerTransform = Player.main != null ? Player.main.transform : null;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null)
            {
                continue;
            }

            Transform hitTransform = collider.transform;
            if (runtimeLabelRoot != null && hitTransform.IsChildOf(runtimeLabelRoot))
            {
                continue;
            }

            if (playerTransform != null && hitTransform.IsChildOf(playerTransform))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    internal void SetCustomLabel(string newLabel)
    {
        customLabel = newLabel?.Trim() ?? string.Empty;
        ApplyLabel(true);
        SaveState();
    }

    internal void UpdateLabelPreview(string previewText)
    {
        customLabel = previewText?.Trim() ?? string.Empty;
        ApplyLabel(false);
    }

    private void SaveState()
    {
        if (storageContainer == null)
        {
            return;
        }

        ApplyContainerLabel();

        string currentId = ComputeSaveId();
        if (!string.Equals(saveId, currentId, StringComparison.Ordinal))
        {
            saveId = currentId;
        }

        if (string.IsNullOrWhiteSpace(saveId))
        {
            return;
        }

        bool isDefault = string.IsNullOrWhiteSpace(customLabel)
            && borderMode == 0
            && borderPatternMode == 0
            && textStyleMode == 0
            && backgroundMode < 0
            && textColorMode == 0;

        if (isDefault)
        {
            LockerLabelStateStore.Remove(saveId);
            return;
        }

        LockerLabelStateStore.Upsert(saveId, new LockerLabelStateEntry
        {
            Id = saveId,
            Label = customLabel ?? string.Empty,
            BorderMode = borderMode,
            BorderPatternMode = borderPatternMode,
            TextStyleMode = textStyleMode,
            BackgroundMode = backgroundMode,
            TextColorMode = textColorMode
        });
    }

    internal static void ClearActiveRenameSession()
    {
    }

    private void ApplyLabel(bool persist)
    {
        if (storageContainer == null || storageContainer.container == null || ItemsContainerLabelField == null)
        {
            return;
        }

        ApplyContainerLabel();

        if (persist)
        {
            SaveState();
        }

        SetWorldLabelText(customLabel);
        ApplyVisualStyle();
        UpdateLabelVisibility();
    }

    private void ApplyContainerLabel()
    {
        if (storageContainer == null)
        {
            return;
        }

        bool syncContainerTitle = Plugin.SyncContainerTitleWithLabel;
        string effectiveLabel = syncContainerTitle && !string.IsNullOrWhiteSpace(customLabel)
            ? customLabel
            : DefaultStorageLabelKey;
        storageContainer.storageLabel = effectiveLabel;

        if (ItemsContainerLabelField != null && storageContainer.container != null)
        {
            ItemsContainerLabelField.SetValue(storageContainer.container, effectiveLabel);
        }
    }

    internal void PersistCurrentStyle()
    {
        SaveState();
    }

    internal void ResetStyleToDefault()
    {
        borderMode = 0;
        borderPatternMode = 0;
        textStyleMode = 0;
        backgroundMode = -1;
        textColorMode = 0;
        ApplyVisualStyle();
        SaveState();
    }

    private string ComputeSaveId()
    {
        if (storageContainer == null)
        {
            return null;
        }

        PrefabIdentifier prefabIdentifier = storageContainer.GetComponent<PrefabIdentifier>()
            ?? storageContainer.GetComponentInParent<PrefabIdentifier>();
        if (prefabIdentifier != null && !string.IsNullOrWhiteSpace(prefabIdentifier.Id))
        {
            return prefabIdentifier.Id;
        }

        Vector3 p = storageContainer.transform.position;
        return $"fallback:{storageContainer.gameObject.scene.name}:{Mathf.RoundToInt(p.x * 100f)}:{Mathf.RoundToInt(p.y * 100f)}:{Mathf.RoundToInt(p.z * 100f)}";
    }

}

internal static class LockerLabelInput
{
    internal static bool IsRenameModifierPressed()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }
}
