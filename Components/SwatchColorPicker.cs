using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LockerLabel.Components;

internal sealed class SwatchColorPicker : MonoBehaviour
{
    private const float OverlayAlpha = 0.45f;
    private const float PanelPadding = 12f;
    private const float PanelBottomGap = 8f;
    private const float CellSize = 26f;
    private const float CellSpacing = 4f;
    private const float OkButtonWidth = 90f;
    private const float OkButtonHeight = 30f;
    private const float PanelCornerRadius = 8f;
    private const float ButtonCornerRadius = 6f;
    private const float BorderThickness = 2f;
    private const float SelectionBorderThickness = 3f;

    private Action<int> onPreview;
    private Action<int> onAccept;
    private Action onCancel;
    private Func<int, Color> colorProvider;
    private bool includeNoColorOption;

    private RectTransform swatchGridRoot;
    private GameObject noColorRing;
    private Sprite panelSprite;
    private Sprite okButtonSprite;
    private Sprite selectionRingSprite;
    private Sprite swatchRoundedSprite;
    private int selectedIndex;
    private int originalIndex;
    private int colorCount;
    private int columns;

    private bool closing;

    internal static SwatchColorPicker Show(
        Transform parent,
        int initialIndex,
        int colorCount,
        int columns,
        Func<int, Color> colorProvider,
        Action<int> onPreview,
        Action<int> onAccept,
        Action onCancel,
        bool includeNoColorOption = false)
    {
        if (parent == null)
        {
            return null;
        }

        GameObject root = new("SwatchColorPicker", typeof(RectTransform), typeof(Image), typeof(SwatchColorPicker));
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.SetParent(parent, false);
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        SwatchColorPicker picker = root.GetComponent<SwatchColorPicker>();
        picker.Initialize(initialIndex, colorCount, columns, colorProvider, onPreview, onAccept, onCancel, includeNoColorOption);
        return picker;
    }

    private void Initialize(
        int initialIndex,
        int colorCount,
        int columns,
        Func<int, Color> colorProvider,
        Action<int> onPreview,
        Action<int> onAccept,
        Action onCancel,
        bool includeNoColorOption)
    {
        this.colorCount = Mathf.Max(0, colorCount);
        this.columns = Mathf.Max(1, columns);
        this.colorProvider = colorProvider;
        this.onPreview = onPreview;
        this.onAccept = onAccept;
        this.onCancel = onCancel;
        this.includeNoColorOption = includeNoColorOption;

        originalIndex = includeNoColorOption && initialIndex < 0
            ? -1
            : Mathf.Clamp(initialIndex, 0, Mathf.Max(0, this.colorCount - 1));
        selectedIndex = originalIndex;

        Image overlayImage = GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, OverlayAlpha);
        overlayImage.raycastTarget = true;

        GameObject outsideClose = new("OutsideClose", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform outsideRt = (RectTransform)outsideClose.transform;
        outsideRt.SetParent(transform, false);
        outsideRt.anchorMin = Vector2.zero;
        outsideRt.anchorMax = Vector2.one;
        outsideRt.offsetMin = Vector2.zero;
        outsideRt.offsetMax = Vector2.zero;
        outsideRt.SetAsFirstSibling();

        Image outsideImage = outsideClose.GetComponent<Image>();
        outsideImage.color = new Color(0f, 0f, 0f, 0f);
        outsideImage.raycastTarget = true;

        Button outsideButton = outsideClose.GetComponent<Button>();
        outsideButton.onClick.RemoveAllListeners();
        outsideButton.onClick.AddListener(CancelAndClose);

        int rows = Mathf.Max(1, Mathf.CeilToInt((float)this.colorCount / this.columns));
        float gridWidth = (CellSize * this.columns) + (CellSpacing * (this.columns - 1));
        float gridHeight = (CellSize * rows) + (CellSpacing * (rows - 1));
        float panelWidth = gridWidth + (PanelPadding * 2f);
        float panelHeight = (PanelPadding * 2f) + gridHeight + PanelBottomGap + OkButtonHeight;

        GameObject panel = new("SwatchPanel", typeof(RectTransform), typeof(Image));
        RectTransform panelRt = (RectTransform)panel.transform;
        panelRt.SetParent(transform, false);
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(panelWidth, panelHeight);
        panelRt.anchoredPosition = Vector2.zero;

        Image panelImage = panel.GetComponent<Image>();
        panelSprite = CreateRoundedSprite(
            Mathf.CeilToInt(panelWidth),
            Mathf.CeilToInt(panelHeight),
            PanelCornerRadius,
            BorderThickness,
            new Color(0.12f, 0.12f, 0.12f, 0.96f),
            Color.white);
        panelImage.sprite = panelSprite;
        panelImage.type = Image.Type.Simple;
        panelImage.color = Color.white;
        panelImage.raycastTarget = true;

        GameObject gridGO = new("SwatchGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        swatchGridRoot = (RectTransform)gridGO.transform;
        swatchGridRoot.SetParent(panelRt, false);
        swatchGridRoot.anchorMin = new Vector2(0.5f, 1f);
        swatchGridRoot.anchorMax = new Vector2(0.5f, 1f);
        swatchGridRoot.pivot = new Vector2(0.5f, 1f);
        swatchGridRoot.sizeDelta = new Vector2(gridWidth, gridHeight);
        swatchGridRoot.anchoredPosition = new Vector2(0f, -PanelPadding);

        GridLayoutGroup grid = gridGO.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CellSize, CellSize);
        grid.spacing = new Vector2(CellSpacing, CellSpacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = this.columns;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;

        BuildSwatches();
        if (this.includeNoColorOption)
        {
            BuildNoColorSwatch(panelRt, gridWidth, gridHeight);
        }

        GameObject okButton = CreateOkButton(panelRt);
        RectTransform okRt = (RectTransform)okButton.transform;
        okRt.anchorMin = new Vector2(0.5f, 0f);
        okRt.anchorMax = new Vector2(0.5f, 0f);
        okRt.pivot = new Vector2(0.5f, 0f);
        okRt.anchoredPosition = new Vector2(0f, PanelPadding);

        Button ok = okButton.GetComponent<Button>();
        ok.onClick.RemoveAllListeners();
        ok.onClick.AddListener(AcceptAndClose);

        RefreshSelectionVisuals();
    }

    private GameObject CreateOkButton(Transform parent)
    {
        GameObject go = new("OkButton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(OkButtonWidth, OkButtonHeight);
        rt.localScale = Vector3.one;

        Image bg = go.GetComponent<Image>();
        okButtonSprite = CreateRoundedSprite(
            Mathf.CeilToInt(OkButtonWidth),
            Mathf.CeilToInt(OkButtonHeight),
            ButtonCornerRadius,
            BorderThickness,
            new Color(0.26f, 0.26f, 0.26f, 1f),
            Color.white);
        bg.sprite = okButtonSprite;
        bg.type = Image.Type.Simple;
        bg.color = Color.white;

        GameObject textGO = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRt = (RectTransform)textGO.transform;
        textRt.SetParent(rt, false);
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textGO.GetComponent<TextMeshProUGUI>();
        text.text = "OK";
        text.fontSize = 14f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;

        return go;
    }

    private void BuildSwatches()
    {
        for (int i = 0; i < colorCount; i++)
        {
            int index = i;
            GameObject swatch = new("Swatch_" + index, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform swatchRt = (RectTransform)swatch.transform;
            swatchRt.SetParent(swatchGridRoot, false);

            Image swatchImage = swatch.GetComponent<Image>();
            swatchImage.sprite = GetSwatchRoundedSprite();
            swatchImage.color = colorProvider != null ? colorProvider(index) : Color.white;
            swatchImage.type = Image.Type.Simple;
            swatchImage.raycastTarget = true;

            Button button = swatch.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OnSwatchClicked(index));

            GameObject ring = new("SelectedRing", typeof(RectTransform), typeof(Image));
            RectTransform ringRt = (RectTransform)ring.transform;
            ringRt.SetParent(swatchRt, false);
            ringRt.anchorMin = Vector2.zero;
            ringRt.anchorMax = Vector2.one;
            ringRt.offsetMin = new Vector2(-3f, -3f);
            ringRt.offsetMax = new Vector2(3f, 3f);

            Image ringImage = ring.GetComponent<Image>();
            ringImage.sprite = GetSelectionRingSprite();
            ringImage.type = Image.Type.Simple;
            ringImage.color = Color.white;
            ringImage.raycastTarget = false;

            ring.SetActive(index == selectedIndex);
        }
    }

    private void OnSwatchClicked(int index)
    {
        selectedIndex = index;
        onPreview?.Invoke(index);
        RefreshSelectionVisuals();
    }

    private void BuildNoColorSwatch(RectTransform panelRt, float gridWidth, float gridHeight)
    {
        GameObject noColor = new("NoColorSwatch", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform noColorRt = (RectTransform)noColor.transform;
        noColorRt.SetParent(panelRt, false);
        noColorRt.anchorMin = new Vector2(0.5f, 1f);
        noColorRt.anchorMax = new Vector2(0.5f, 1f);
        noColorRt.pivot = new Vector2(0.5f, 1f);
        noColorRt.sizeDelta = new Vector2(CellSize, CellSize);
        noColorRt.anchoredPosition = new Vector2(
            -(gridWidth * 0.5f) + (CellSize * 0.5f),
            -(PanelPadding + gridHeight + PanelBottomGap + ((OkButtonHeight - CellSize) * 0.5f)));

        Image noColorImage = noColor.GetComponent<Image>();
        noColorImage.sprite = GetSwatchRoundedSprite();
        noColorImage.type = Image.Type.Simple;
        noColorImage.color = Color.white;
        noColorImage.raycastTarget = true;

        GameObject slash = new("NoColorSlash", typeof(RectTransform), typeof(Image));
        RectTransform slashRt = (RectTransform)slash.transform;
        slashRt.SetParent(noColorRt, false);
        slashRt.anchorMin = new Vector2(0.5f, 0.5f);
        slashRt.anchorMax = new Vector2(0.5f, 0.5f);
        slashRt.pivot = new Vector2(0.5f, 0.5f);
        slashRt.sizeDelta = new Vector2(4f, CellSize + 6f);
        slashRt.localEulerAngles = new Vector3(0f, 0f, -45f);

        Image slashImage = slash.GetComponent<Image>();
        slashImage.type = Image.Type.Simple;
        slashImage.color = new Color(0.9f, 0.1f, 0.1f, 1f);
        slashImage.raycastTarget = false;

        GameObject ring = new("SelectedRing", typeof(RectTransform), typeof(Image));
        RectTransform ringRt = (RectTransform)ring.transform;
        ringRt.SetParent(noColorRt, false);
        ringRt.anchorMin = Vector2.zero;
        ringRt.anchorMax = Vector2.one;
        ringRt.offsetMin = new Vector2(-3f, -3f);
        ringRt.offsetMax = new Vector2(3f, 3f);

        Image ringImage = ring.GetComponent<Image>();
        ringImage.sprite = GetSelectionRingSprite();
        ringImage.type = Image.Type.Simple;
        ringImage.color = Color.white;
        ringImage.raycastTarget = false;

        noColorRing = ring;

        Button button = noColor.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnNoColorClicked);
    }

    private void OnNoColorClicked()
    {
        if (!includeNoColorOption)
        {
            return;
        }

        selectedIndex = -1;
        onPreview?.Invoke(-1);
        RefreshSelectionVisuals();
    }

    private void RefreshSelectionVisuals()
    {
        if (swatchGridRoot == null)
        {
            return;
        }

        for (int i = 0; i < swatchGridRoot.childCount; i++)
        {
            Transform swatch = swatchGridRoot.GetChild(i);
            Transform ring = swatch.Find("SelectedRing");
            if (ring != null)
            {
                ring.gameObject.SetActive(i == selectedIndex);
            }
        }

        if (noColorRing != null)
        {
            noColorRing.SetActive(selectedIndex < 0);
        }
    }

    internal void CancelAndClose()
    {
        if (closing)
        {
            return;
        }

        closing = true;
        onCancel?.Invoke();
        Destroy(gameObject);
    }

    private void AcceptAndClose()
    {
        if (closing)
        {
            return;
        }

        closing = true;
        onAccept?.Invoke(selectedIndex);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        DestroyGeneratedSprite(ref panelSprite);
        DestroyGeneratedSprite(ref okButtonSprite);
        DestroyGeneratedSprite(ref selectionRingSprite);
        DestroyGeneratedSprite(ref swatchRoundedSprite);
    }

    private Sprite GetSwatchRoundedSprite()
    {
        if (swatchRoundedSprite != null)
        {
            return swatchRoundedSprite;
        }

        int size = Mathf.CeilToInt(CellSize);
        swatchRoundedSprite = CreateRoundedSprite(
            size,
            size,
            3f,
            0f,
            Color.white,
            Color.white);

        return swatchRoundedSprite;
    }

    private Sprite GetSelectionRingSprite()
    {
        if (selectionRingSprite != null)
        {
            return selectionRingSprite;
        }

        int ringSize = Mathf.CeilToInt(CellSize + 6f);
        selectionRingSprite = CreateRoundedSprite(
            ringSize,
            ringSize,
            2f,
            SelectionBorderThickness,
            new Color(0f, 0f, 0f, 0f),
            Color.white);

        return selectionRingSprite;
    }

    private static void DestroyGeneratedSprite(ref Sprite sprite)
    {
        if (sprite == null)
        {
            return;
        }

        Texture2D texture = sprite.texture;
        UnityEngine.Object.Destroy(sprite);
        if (texture != null)
        {
            UnityEngine.Object.Destroy(texture);
        }

        sprite = null;
    }

    private static Sprite CreateRoundedSprite(int width, int height, float radius, float borderThickness, Color fillColor, Color borderColor)
    {
        const int scale = 1;
        int w = Mathf.Max(4, width) * scale;
        int h = Mathf.Max(4, height) * scale;
        float r = Mathf.Clamp(radius, 1f, Mathf.Min(w, h) * 0.5f);
        float border = Mathf.Clamp(borderThickness, 0f, r);
        const float aa = 0.7f;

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
                Vector2 p = new Vector2((x + 0.5f) - (w * 0.5f), (y + 0.5f) - (h * 0.5f));
                Vector2 outerHalf = new Vector2((w * 0.5f) - 0.5f, (h * 0.5f) - 0.5f);
                Vector2 innerHalf = new Vector2(Mathf.Max(1f, outerHalf.x - border), Mathf.Max(1f, outerHalf.y - border));

                float outerDist = SignedDistanceRoundedRect(p, outerHalf, r);
                float outerCoverage = Mathf.Clamp01((aa - outerDist) / aa);
                float innerCoverage;
                float borderCoverage;

                if (border <= 0f)
                {
                    innerCoverage = outerCoverage;
                    borderCoverage = 0f;
                }
                else
                {
                    float innerDist = SignedDistanceRoundedRect(p, innerHalf, Mathf.Max(1f, r - border));
                    innerCoverage = Mathf.Clamp01((aa - innerDist) / aa);
                    borderCoverage = Mathf.Clamp01(outerCoverage - innerCoverage);
                }

                Color color = Color.clear;
                if (borderCoverage > 0f)
                {
                    color = Color.Lerp(color, borderColor, borderCoverage);
                }

                if (innerCoverage > 0f)
                {
                    color = Color.Lerp(color, fillColor, innerCoverage);
                }

                pixels[(y * w) + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f * scale);
    }

    private static float SignedDistanceRoundedRect(Vector2 p, Vector2 halfExtents, float radius)
    {
        float rx = Mathf.Max(1f, halfExtents.x - radius);
        float ry = Mathf.Max(1f, halfExtents.y - radius);
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - new Vector2(rx, ry);
        Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        float outsideLen = outside.magnitude;
        float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        return outsideLen + inside - radius;
    }
}
