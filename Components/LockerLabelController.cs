using System;
using System.Reflection;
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
    private string customLabel = string.Empty;

    private int borderMode;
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
    private Renderer[] labelRenderers = Array.Empty<Renderer>();

    internal int BorderMode => borderMode;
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

        if (!string.IsNullOrWhiteSpace(storageContainer.storageLabel) && !string.Equals(storageContainer.storageLabel, DefaultStorageLabelKey, StringComparison.Ordinal))
        {
            customLabel = storageContainer.storageLabel;
        }

        EnsureWorldLabel();
        ApplyWorldTextSizing();
        ApplyLabel();
        UpdateLabelVisibility();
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
        RectTransform rt = (RectTransform)segment.transform;
        rt.SetParent(parent, false);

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
        if (borderRect != null)
        {
            if (borderTop != null)
            {
                borderTop.enabled = showBorder;
                borderTop.color = textColor;
                borderTop.rectTransform.anchorMin = new Vector2(0f, 1f);
                borderTop.rectTransform.anchorMax = new Vector2(1f, 1f);
                borderTop.rectTransform.pivot = new Vector2(0.5f, 1f);
                borderTop.rectTransform.anchoredPosition = Vector2.zero;
                borderTop.rectTransform.sizeDelta = new Vector2(0f, thickness);
            }

            if (borderBottom != null)
            {
                borderBottom.enabled = showBorder;
                borderBottom.color = textColor;
                borderBottom.rectTransform.anchorMin = new Vector2(0f, 0f);
                borderBottom.rectTransform.anchorMax = new Vector2(1f, 0f);
                borderBottom.rectTransform.pivot = new Vector2(0.5f, 0f);
                borderBottom.rectTransform.anchoredPosition = Vector2.zero;
                borderBottom.rectTransform.sizeDelta = new Vector2(0f, thickness);
            }

            if (borderLeft != null)
            {
                borderLeft.enabled = showBorder;
                borderLeft.color = textColor;
                borderLeft.rectTransform.anchorMin = new Vector2(0f, 0f);
                borderLeft.rectTransform.anchorMax = new Vector2(0f, 1f);
                borderLeft.rectTransform.pivot = new Vector2(0f, 0.5f);
                borderLeft.rectTransform.anchoredPosition = Vector2.zero;
                borderLeft.rectTransform.sizeDelta = new Vector2(thickness, 0f);
            }

            if (borderRight != null)
            {
                borderRight.enabled = showBorder;
                borderRight.color = textColor;
                borderRight.rectTransform.anchorMin = new Vector2(1f, 0f);
                borderRight.rectTransform.anchorMax = new Vector2(1f, 1f);
                borderRight.rectTransform.pivot = new Vector2(1f, 0.5f);
                borderRight.rectTransform.anchoredPosition = Vector2.zero;
                borderRight.rectTransform.sizeDelta = new Vector2(thickness, 0f);
            }
        }

        if (borderImage != null)
        {
            borderImage.enabled = false;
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
        if (borderTop != null)
        {
            borderTop.enabled = showBorder;
        }

        if (borderBottom != null)
        {
            borderBottom.enabled = showBorder;
        }

        if (borderLeft != null)
        {
            borderLeft.enabled = showBorder;
        }

        if (borderRight != null)
        {
            borderRight.enabled = showBorder;
        }

        if (borderImage != null)
        {
            borderImage.enabled = false;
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
        ApplyLabel();
    }

    internal void UpdateLabelPreview(string previewText)
    {
        customLabel = previewText?.Trim() ?? string.Empty;
        ApplyLabel();
    }

    internal static void ClearActiveRenameSession()
    {
    }

    private void ApplyLabel()
    {
        if (storageContainer == null || storageContainer.container == null || ItemsContainerLabelField == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(customLabel))
        {
            storageContainer.storageLabel = DefaultStorageLabelKey;
            ItemsContainerLabelField.SetValue(storageContainer.container, DefaultStorageLabelKey);
            SetWorldLabelText(string.Empty);
            UpdateLabelVisibility();
            return;
        }

        storageContainer.storageLabel = customLabel;
        ItemsContainerLabelField.SetValue(storageContainer.container, customLabel);
        SetWorldLabelText(customLabel);
        ApplyVisualStyle();
        UpdateLabelVisibility();
    }
}

internal static class LockerLabelInput
{
    internal static bool IsRenameModifierPressed()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }
}
