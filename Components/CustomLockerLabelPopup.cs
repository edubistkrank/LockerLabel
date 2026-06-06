using System;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UWE;
using System.Linq;

namespace LockerLabel.Components;

internal sealed class CustomLockerLabelPopup : uGUI_InputGroup, uGUI_IButtonReceiver
{
    // --- Popup sizing ---
    private const float PopupWidth = 545f;
    private const float PopupHeight = 238f;

    // --- Main content layout ---
    private const float ContentInset = 12f;
    private const float ContentVerticalGap = 14f;

    // --- Input row ---
    private const float InputRowHeight = 48f;
    private const float InputClearButtonSize = 24f;
    private const float InputClearButtonPaddingRight = 8f;
    private const float InputClearButtonPaddingTop = 12f;
    private const float InputTextRightPaddingForClear = 34f;
    private const float FallbackInputTextInsetX = 5f;
    private const float FallbackInputTextInsetY = 4f;

    // --- Bottom area layout ---
    private const float BottomRowHeight = 180f;
    private const float BottomLayoutGap = 22f;
    private const int BottomLayoutPaddingHorizontal = 0;

    // --- Cancel / OK row ---
    private const float ActionRowHeight = 60f;
    private const float ActionButtonsGap = 12f;
    private const float ActionButtonWidth = 242f;
    private const float ActionButtonHeight = 52f;

    // --- Style buttons (left column) ---
    private const float StyleRowHeight = 110f;
    private const float StyleButtonsGap = 6f;
    private const float StyleButtonSize = 52f;
    private const float StyleColorPreviewSize = 32f;
    private const float CopyPasteIconSize = 26f;
    private const string EmbeddedCopyResourceSuffix = ".Assets.copy.png";
    private const string EmbeddedPasteResourceSuffix = ".Assets.paste.png";
    private const string EmbeddedBinResourceSuffix = ".Assets.bin.png";

    private const int SwatchPickerColumns = 8;

    private static CustomLockerLabelPopup instance;

    private LockerLabelController activeController;
    private Action<string> onSubmit;
    private TMP_InputField inputField;
    private string originalText = string.Empty;
    private bool isOpen;
    private bool closing;

    private TextMeshProUGUI textStyleModeText;
    private Image borderModeIcon;
    private Image borderPatternIcon;
    private Image backgroundColorPreview;
    private Image textColorPreview;
    private Button pasteButton;
    private Image pasteButtonIcon;
    private Color pasteButtonEnabledColor;

    private static Sprite copyStyleSprite;
    private static Sprite pasteStyleSprite;
    private static Sprite binStyleSprite;
    private static Sprite stylePreviewRoundedSprite;
    private static Sprite stylePreviewBorderSprite;
    private static bool copyPasteSpritesLoaded;

    private struct CopiedStyle
    {
        internal int BorderMode;
        internal int BorderPatternMode;
        internal int TextStyleMode;
        internal int BackgroundMode;
        internal int TextColorMode;
    }

    private static bool hasCopiedStyle;
    private static CopiedStyle copiedStyle;

    private enum PickerTarget
    {
        Text,
        Background
    }

    private SwatchColorPicker swatchColorPicker;
    private PickerTarget activePickerTarget;
    private int openingSwatchSelection = -1;

    // --- Runtime input / cancel handling ---
    protected override void Update()
    {
        base.Update();

        if (!isOpen || closing || !selected)
        {
            return;
        }

        if (swatchColorPicker != null)
        {
            return;
        }

        if (GameInput.GetButtonDown(GameInput.Button.UIMenu) || GameInput.GetButtonDown(GameInput.Button.UICancel))
        {
            closing = true;
            GameInput.ClearInput();
            Close(false);
            return;
        }

        SuppressGameplayInputWhileTyping();
    }

    // --- Popup creation entry point ---
    internal static void Show(LockerLabelController controller, string initialText, int maxChars, Action<string> submit)
    {
        if (controller == null || uGUI.main == null)
        {
            return;
        }

        if (instance != null)
        {
            instance.Close(false);
        }

        IngameMenuTopLevel template = IngameMenu.main != null ? IngameMenu.main.GetComponentInChildren<IngameMenuTopLevel>(true) : null;
        if (template == null)
        {
            return;
        }

        GameObject menuGO = new("LockerLabelCustomMenu", typeof(RectTransform), typeof(Image));
        menuGO.transform.SetParent(uGUI.main.hud.transform, false);

        RectTransform rootRt = (RectTransform)menuGO.transform;
        rootRt.anchorMin = new Vector2(0.5f, 0.5f);
        rootRt.anchorMax = new Vector2(0.5f, 0.5f);
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.sizeDelta = new Vector2(PopupWidth, PopupHeight);
        rootRt.anchoredPosition = Vector2.zero;
        rootRt.localScale = Vector3.one;

        ApplyVanillaBackgroundStyle(menuGO.GetComponent<Image>(), template);

        GameObject menuContent = UnityEngine.Object.Instantiate(template.GetComponentInChildren<VerticalLayoutGroup>(true).gameObject, menuGO.transform);
        menuContent.name = "MenuContent";
        UnityEngine.Object.DestroyImmediate(menuContent.GetComponent<IngameMenuTopLevel>());
        UnityEngine.Object.DestroyImmediate(menuContent.GetComponent<ContentSizeFitter>());

        RectTransform menuContentRt = menuContent.transform as RectTransform;
        if (menuContentRt != null)
        {
            menuContentRt.anchorMin = Vector2.zero;
            menuContentRt.anchorMax = Vector2.one;
            menuContentRt.offsetMin = new Vector2(ContentInset, ContentInset);
            menuContentRt.offsetMax = new Vector2(-ContentInset, -ContentInset);
            menuContentRt.anchoredPosition = Vector2.zero;
        }

        Image menuContentImage = menuContent.GetComponent<Image>();
        if (menuContentImage != null)
        {
            UnityEngine.Object.DestroyImmediate(menuContentImage);
        }

        VerticalLayoutGroup vlg = menuContent.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.spacing = ContentVerticalGap;
            vlg.padding = new RectOffset((int)ContentInset, (int)ContentInset, (int)ContentInset, (int)ContentInset);
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
        }

        CustomLockerLabelPopup popup = menuGO.AddComponent<CustomLockerLabelPopup>();
        popup.BuildContent(menuContent.transform as RectTransform, initialText, maxChars, submit, controller, template);
        popup.Select(true);
        instance = popup;
    }

    // --- Build popup visual hierarchy ---
    private void BuildContent(RectTransform container, string initialText, int maxChars, Action<string> submit, LockerLabelController controller, IngameMenuTopLevel template)
    {
        if (container == null)
        {
            return;
        }

        activeController = controller;
        onSubmit = submit;
        originalText = initialText ?? string.Empty;

        for (int i = container.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(container.GetChild(i).gameObject);
        }

        CreateInputRow(container, initialText, maxChars);
        CreateOkRow(container, template);
        RefreshStyleButtons();

        isOpen = true;
        closing = false;
    }

    // --- Input field row ---
    private void CreateInputRow(RectTransform parent, string initialText, int maxChars)
    {
        GameObject row = new("InputRow", typeof(RectTransform), typeof(LayoutElement));
        RectTransform rowRt = (RectTransform)row.transform;
        rowRt.SetParent(parent, false);

        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.preferredHeight = InputRowHeight;
        rowLayout.minHeight = InputRowHeight;

        TMP_InputField source = uGUI.main?.userInput?.inputField;
        GameObject fieldGO;

        if (source != null)
        {
            fieldGO = UnityEngine.Object.Instantiate(source.gameObject, rowRt);
        }
        else
        {
            fieldGO = new GameObject("InputField", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            fieldGO.transform.SetParent(rowRt, false);
        }

        fieldGO.name = "CustomInputField";

        RectTransform fieldRt = fieldGO.transform as RectTransform;
        if (fieldRt != null)
        {
            fieldRt.anchorMin = Vector2.zero;
            fieldRt.anchorMax = Vector2.one;
            fieldRt.offsetMin = Vector2.zero;
            fieldRt.offsetMax = Vector2.zero;
        }

        inputField = fieldGO.GetComponent<TMP_InputField>();
        if (inputField == null)
        {
            inputField = fieldGO.AddComponent<TMP_InputField>();
        }

        inputField.onValueChanged.RemoveAllListeners();
        inputField.onEndEdit.RemoveAllListeners();
        inputField.onSubmit.RemoveAllListeners();
        inputField.characterLimit = maxChars;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.interactable = true;
        inputField.readOnly = false;
        inputField.text = initialText ?? string.Empty;
        inputField.onValueChanged.AddListener(OnInputChanged);

        if (inputField.textComponent == null)
        {
            GameObject textGO = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform textRt = (RectTransform)textGO.transform;
            textRt.SetParent(fieldRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(FallbackInputTextInsetX, FallbackInputTextInsetY);
            textRt.offsetMax = new Vector2(-FallbackInputTextInsetX, -FallbackInputTextInsetY);

            TextMeshProUGUI text = textGO.GetComponent<TextMeshProUGUI>();
            text.color = Color.white;
            text.fontSize = 20f;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            inputField.textComponent = text;
            inputField.textViewport = textRt;
        }

        AddInputClearButton(fieldGO.transform as RectTransform);

    }

    // --- Bottom rows: actions + style controls ---
    private void CreateOkRow(RectTransform parent, IngameMenuTopLevel template)
    {
        GameObject row = new("OkRow", typeof(RectTransform), typeof(LayoutElement));
        RectTransform rowRt = (RectTransform)row.transform;
        rowRt.SetParent(parent, false);

        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.preferredHeight = BottomRowHeight;
        rowLayout.minHeight = BottomRowHeight;

        GameObject root = new("BottomLayout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.SetParent(rowRt, false);
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        VerticalLayoutGroup rootLayout = root.GetComponent<VerticalLayoutGroup>();
        rootLayout.spacing = BottomLayoutGap;
        rootLayout.padding = new RectOffset(BottomLayoutPaddingHorizontal, BottomLayoutPaddingHorizontal, 0, 0);
        rootLayout.childAlignment = TextAnchor.UpperLeft;
        rootLayout.childControlWidth = true;
        rootLayout.childControlHeight = true;
        rootLayout.childForceExpandWidth = true;
        rootLayout.childForceExpandHeight = false;

        GameObject buttonsContainer = new("ButtonsContainer", typeof(RectTransform), typeof(LayoutElement));
        RectTransform containerRt = (RectTransform)buttonsContainer.transform;
        containerRt.SetParent(rootRt, false);

        LayoutElement buttonsLayout = buttonsContainer.GetComponent<LayoutElement>();
        buttonsLayout.preferredHeight = ActionRowHeight;
        buttonsLayout.minHeight = ActionRowHeight;
        buttonsLayout.flexibleWidth = 1f;

        GameObject actionCenter = new("ActionCenter", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        RectTransform actionCenterRt = (RectTransform)actionCenter.transform;
        actionCenterRt.SetParent(containerRt, false);
        actionCenterRt.anchorMin = new Vector2(0.5f, 0.5f);
        actionCenterRt.anchorMax = new Vector2(0.5f, 0.5f);
        actionCenterRt.pivot = new Vector2(0.5f, 0.5f);
        actionCenterRt.anchoredPosition = Vector2.zero;

        HorizontalLayoutGroup hlg = actionCenter.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = ActionButtonsGap;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter actionFitter = actionCenter.GetComponent<ContentSizeFitter>();
        actionFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        actionFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject cancelButton = CreateMenuButton(template, actionCenter.transform, "CancelButton", "Cancelar");
        SetButtonSize(cancelButton, ActionButtonWidth, ActionButtonHeight);
        HookButton(cancelButton, OnCancelClicked);

        GameObject okButton = CreateMenuButton(template, actionCenter.transform, "OKButton", "OK");
        SetButtonSize(okButton, ActionButtonWidth, ActionButtonHeight);
        HookButton(okButton, OnAcceptClicked);

        GameObject styleRow = new("StyleRow", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
        RectTransform styleRowRt = (RectTransform)styleRow.transform;
        styleRowRt.SetParent(rootRt, false);

        LayoutElement styleRowLayout = styleRow.GetComponent<LayoutElement>();
        styleRowLayout.preferredHeight = StyleRowHeight;
        styleRowLayout.minHeight = StyleRowHeight;
        styleRowLayout.flexibleWidth = 1f;

        HorizontalLayoutGroup styleRowHlg = styleRow.GetComponent<HorizontalLayoutGroup>();
        styleRowHlg.spacing = 0f;
        styleRowHlg.padding = new RectOffset(0, 0, 0, 0);
        styleRowHlg.childAlignment = TextAnchor.UpperLeft;
        styleRowHlg.childControlWidth = true;
        styleRowHlg.childControlHeight = false;
        styleRowHlg.childForceExpandWidth = true;
        styleRowHlg.childForceExpandHeight = false;

        GameObject styleRowButtons = new("StyleRowButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        RectTransform styleRowButtonsRt = (RectTransform)styleRowButtons.transform;
        styleRowButtonsRt.SetParent(styleRowRt, false);

        LayoutElement styleButtonsLayout = styleRowButtons.GetComponent<LayoutElement>();
        styleButtonsLayout.preferredWidth = (StyleButtonSize * 5f) + (StyleButtonsGap * 4f);
        styleButtonsLayout.minWidth = (StyleButtonSize * 5f) + (StyleButtonsGap * 4f);
        styleButtonsLayout.preferredHeight = StyleButtonSize;
        styleButtonsLayout.minHeight = StyleButtonSize;

        HorizontalLayoutGroup styleButtonsHlg = styleRowButtons.GetComponent<HorizontalLayoutGroup>();
        styleButtonsHlg.spacing = StyleButtonsGap;
        styleButtonsHlg.padding = new RectOffset(0, 0, 0, 0);
        styleButtonsHlg.childAlignment = TextAnchor.UpperLeft;
        styleButtonsHlg.childControlWidth = false;
        styleButtonsHlg.childControlHeight = false;
        styleButtonsHlg.childForceExpandWidth = false;
        styleButtonsHlg.childForceExpandHeight = false;

        GameObject textButton = CreateSquareStyleButton(template, styleRowButtonsRt, "TextModeButton");
        HookButton(textButton, OnTextColorModeClicked);
        textColorPreview = GetOrCreateColorPreview(textButton, "TextColorPreview");

        GameObject bgButton = CreateSquareStyleButton(template, styleRowButtonsRt, "BackgroundModeButton");
        HookButton(bgButton, OnBackgroundModeClicked);
        backgroundColorPreview = GetOrCreateColorPreview(bgButton, "BackgroundColorPreview");

        GameObject borderButton = CreateSquareStyleButton(template, styleRowButtonsRt, "BorderModeButton");
        HookButton(borderButton, OnBorderModeClicked);
        GetOrCreateButtonText(borderButton, string.Empty).text = string.Empty;
        borderModeIcon = GetOrCreateLineIcon(borderButton, "BorderModeIcon");

        GameObject borderPatternButton = CreateSquareStyleButton(template, styleRowButtonsRt, "BorderPatternButton");
        HookButton(borderPatternButton, OnBorderPatternModeClicked);
        TextMeshProUGUI borderPatternLabel = GetOrCreateButtonText(borderPatternButton, string.Empty);
        borderPatternLabel.text = string.Empty;
        borderPatternIcon = GetOrCreateLineIcon(borderPatternButton, "BorderPatternIcon");

        GameObject textStyleButton = CreateSquareStyleButton(template, styleRowButtonsRt, "TextStyleButton");
        HookButton(textStyleButton, OnTextStyleModeClicked);
        textStyleModeText = GetOrCreateButtonText(textStyleButton, "A");
        textStyleModeText.alignment = TextAlignmentOptions.Center;

        GameObject styleRowRight = new("StyleRowRight", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        RectTransform styleRowRightRt = (RectTransform)styleRowRight.transform;
        styleRowRightRt.SetParent(styleRowRt, false);

        LayoutElement styleRowRightLayout = styleRowRight.GetComponent<LayoutElement>();
        styleRowRightLayout.preferredWidth = (StyleButtonSize * 3f) + (StyleButtonsGap * 2f);
        styleRowRightLayout.minWidth = (StyleButtonSize * 3f) + (StyleButtonsGap * 2f);
        styleRowRightLayout.preferredHeight = StyleButtonSize;
        styleRowRightLayout.minHeight = StyleButtonSize;
        styleRowRightLayout.flexibleWidth = 1f;

        HorizontalLayoutGroup styleRowRightHlg = styleRowRight.GetComponent<HorizontalLayoutGroup>();
        styleRowRightHlg.spacing = StyleButtonsGap;
        styleRowRightHlg.padding = new RectOffset(0, 0, 0, 0);
        styleRowRightHlg.childAlignment = TextAnchor.UpperRight;
        styleRowRightHlg.childControlWidth = false;
        styleRowRightHlg.childControlHeight = false;
        styleRowRightHlg.childForceExpandWidth = false;
        styleRowRightHlg.childForceExpandHeight = false;

        GameObject pasteButtonGO = CreateSquareStyleButton(template, styleRowRightRt, "PasteStyleButton");
        HookButton(pasteButtonGO, OnPasteStyleClicked);
        pasteButtonIcon = SetPngCopyPasteIcon(pasteButtonGO, false);
        pasteButton = pasteButtonGO.GetComponent<Button>();
        if (pasteButton != null)
        {
            pasteButton.transition = Selectable.Transition.None;
            Image pasteBg = pasteButton.GetComponent<Image>();
            pasteButtonEnabledColor = pasteBg != null ? pasteBg.color : new Color(0.35f, 0.35f, 0.35f, 1f);
        }

        GameObject copyButtonGO = CreateSquareStyleButton(template, styleRowRightRt, "CopyStyleButton");
        HookButton(copyButtonGO, OnCopyStyleClicked);
        SetPngCopyPasteIcon(copyButtonGO, true);

        GameObject clearStyleButtonGO = CreateSquareStyleButton(template, styleRowRightRt, "ClearStyleButton");
        HookButton(clearStyleButtonGO, OnClearStyleClicked);
        SetPngBinIcon(clearStyleButtonGO);

        UpdateCopyPasteButtons();
    }

    // --- Small square style buttons ---
    private static GameObject CreateSquareStyleButton(IngameMenuTopLevel template, Transform parent, string name)
    {
        GameObject buttonGO = null;
        Transform buttonLayout = template.transform.Find("ButtonLayout");
        if (buttonLayout != null && buttonLayout.childCount > 0)
        {
            buttonGO = UnityEngine.Object.Instantiate(buttonLayout.GetChild(0).gameObject, parent);
        }

        if (buttonGO == null)
        {
            buttonGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGO.transform.SetParent(parent, false);
        }

        buttonGO.name = name;

        RectTransform buttonRt = buttonGO.transform as RectTransform;
        if (buttonRt != null)
        {
            buttonRt.sizeDelta = new Vector2(StyleButtonSize, StyleButtonSize);
        }

        NormalizeButtonRect(buttonGO);

        LayoutElement layout = buttonGO.GetComponent<LayoutElement>();
        if (layout == null)
        {
            layout = buttonGO.AddComponent<LayoutElement>();
        }

        layout.preferredWidth = StyleButtonSize;
        layout.preferredHeight = StyleButtonSize;
        layout.minWidth = StyleButtonSize;
        layout.minHeight = StyleButtonSize;
        layout.flexibleWidth = 0f;
        layout.flexibleHeight = 0f;

        return buttonGO;
    }

    // --- Text and color previews on style buttons ---
    private static TextMeshProUGUI GetOrCreateButtonText(GameObject buttonGO, string defaultText)
    {
        TextMeshProUGUI label = buttonGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
        {
            GameObject textGO = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform textRt = (RectTransform)textGO.transform;
            textRt.SetParent(buttonGO.transform, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            label = textGO.GetComponent<TextMeshProUGUI>();
        }

        label.text = defaultText;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = Mathf.Max(label.fontSize, 18f);
        return label;
    }

    private static Image SetPngCopyPasteIcon(GameObject buttonGO, bool isCopy)
    {
        if (buttonGO == null)
        {
            return null;
        }

        TextMeshProUGUI label = buttonGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.text = string.Empty;
        }

        Transform oldSpriteIcon = buttonGO.transform.Find("Icon");
        if (oldSpriteIcon != null)
        {
            UnityEngine.Object.Destroy(oldSpriteIcon.gameObject);
        }

        Transform oldVectorIcon = buttonGO.transform.Find("VectorIcon");
        if (oldVectorIcon != null)
        {
            UnityEngine.Object.Destroy(oldVectorIcon.gameObject);
        }

        GameObject root = new("Icon", typeof(RectTransform), typeof(Image));
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.SetParent(buttonGO.transform, false);
        rootRt.anchorMin = new Vector2(0.5f, 0.5f);
        rootRt.anchorMax = new Vector2(0.5f, 0.5f);
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.sizeDelta = new Vector2(CopyPasteIconSize, CopyPasteIconSize);

        Image icon = root.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.color = Color.white;

        Sprite sprite = GetCopyPasteSprite(isCopy);
        if (sprite != null)
        {
            icon.sprite = sprite;
            return icon;
        }

        if (label != null)
        {
            label.text = isCopy ? "C" : "P";
            label.alignment = TextAlignmentOptions.Center;
        }

        UnityEngine.Object.Destroy(root);
        return null;
    }

    private static Sprite GetCopyPasteSprite(bool isCopy)
    {
        EnsureCopyPasteSpritesLoaded();
        return isCopy ? copyStyleSprite : pasteStyleSprite;
    }

    private static Image SetPngBinIcon(GameObject buttonGO)
    {
        if (buttonGO == null)
        {
            return null;
        }

        TextMeshProUGUI label = buttonGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.text = string.Empty;
        }

        Transform oldSpriteIcon = buttonGO.transform.Find("Icon");
        if (oldSpriteIcon != null)
        {
            UnityEngine.Object.Destroy(oldSpriteIcon.gameObject);
        }

        GameObject root = new("Icon", typeof(RectTransform), typeof(Image));
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.SetParent(buttonGO.transform, false);
        rootRt.anchorMin = new Vector2(0.5f, 0.5f);
        rootRt.anchorMax = new Vector2(0.5f, 0.5f);
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.sizeDelta = new Vector2(CopyPasteIconSize, CopyPasteIconSize);

        Image icon = root.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.color = Color.white;

        EnsureCopyPasteSpritesLoaded();
        if (binStyleSprite != null)
        {
            icon.sprite = binStyleSprite;
            return icon;
        }

        if (label != null)
        {
            label.text = "R";
            label.alignment = TextAlignmentOptions.Center;
        }

        UnityEngine.Object.Destroy(root);
        return null;
    }

    private static void EnsureCopyPasteSpritesLoaded()
    {
        if (copyPasteSpritesLoaded)
        {
            return;
        }

        copyPasteSpritesLoaded = true;

        copyStyleSprite = TryLoadEmbeddedSprite(EmbeddedCopyResourceSuffix, "copy");
        pasteStyleSprite = TryLoadEmbeddedSprite(EmbeddedPasteResourceSuffix, "paste");
        binStyleSprite = TryLoadEmbeddedSprite(EmbeddedBinResourceSuffix, "bin");
        if (copyStyleSprite != null && pasteStyleSprite != null && binStyleSprite != null)
        {
            return;
        }

        string assemblyDir = Path.GetDirectoryName(typeof(CustomLockerLabelPopup).Assembly.Location);
        if (string.IsNullOrWhiteSpace(assemblyDir))
        {
            return;
        }

        string[] roots =
        {
            assemblyDir,
            Path.Combine(assemblyDir, "Assets"),
            Path.Combine(assemblyDir, "assets"),
            Path.Combine(assemblyDir, "Icons"),
            Path.Combine(assemblyDir, "icons")
        };

        string[] copyNames = { "copy.png", "copy_icon.png", "icon_copy.png" };
        string[] pasteNames = { "paste.png", "paste_icon.png", "icon_paste.png" };
        string[] binNames = { "bin.png", "trash.png", "delete.png" };

        copyStyleSprite ??= TryLoadFirstSprite(roots, copyNames);
        pasteStyleSprite ??= TryLoadFirstSprite(roots, pasteNames);
        binStyleSprite ??= TryLoadFirstSprite(roots, binNames);
    }

    private static Sprite TryLoadEmbeddedSprite(string resourceSuffix, string fallbackName)
    {
        Assembly assembly = typeof(CustomLockerLabelPopup).Assembly;
        string resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(resource))
        {
            return null;
        }

        using Stream stream = assembly.GetManifestResourceStream(resource);
        if (stream == null)
        {
            return null;
        }

        using MemoryStream ms = new();
        stream.CopyTo(ms);
        byte[] bytes = ms.ToArray();
        if (bytes.Length == 0)
        {
            return null;
        }

        Texture2D texture = new(2, 2, TextureFormat.ARGB32, false);
        if (!TryLoadPngIntoTexture(texture, bytes))
        {
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        texture.name = fallbackName;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite TryLoadFirstSprite(string[] roots, string[] names)
    {
        for (int i = 0; i < roots.Length; i++)
        {
            for (int j = 0; j < names.Length; j++)
            {
                string path = Path.Combine(roots[i], names[j]);
                Sprite sprite = TryLoadSprite(path);
                if (sprite != null)
                {
                    return sprite;
                }
            }
        }

        return null;
    }

    private static Sprite TryLoadSprite(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch
        {
            return null;
        }

        if (bytes == null || bytes.Length == 0)
        {
            return null;
        }

        Texture2D texture = new(2, 2, TextureFormat.ARGB32, false);
        if (!TryLoadPngIntoTexture(texture, bytes))
        {
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        texture.name = Path.GetFileNameWithoutExtension(path);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    private static bool TryLoadPngIntoTexture(Texture2D texture, byte[] bytes)
    {
        if (texture == null || bytes == null || bytes.Length == 0)
        {
            return false;
        }

        Type imageConversionType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
        if (imageConversionType == null)
        {
            return false;
        }

        MethodInfo loadImageMethod = imageConversionType.GetMethod(
            "LoadImage",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) },
            null);

        if (loadImageMethod == null)
        {
            return false;
        }

        object result = loadImageMethod.Invoke(null, new object[] { texture, bytes, false });
        return result is bool loaded && loaded;
    }

    private static Image GetOrCreateColorPreview(GameObject buttonGO, string name)
    {
        Transform child = buttonGO.transform.Find(name);
        Image preview;
        if (child != null)
        {
            preview = child.GetComponent<Image>();
        }
        else
        {
            GameObject previewGO = new(name, typeof(RectTransform), typeof(Image));
            RectTransform previewRt = (RectTransform)previewGO.transform;
            previewRt.SetParent(buttonGO.transform, false);
            previewRt.anchorMin = new Vector2(0.5f, 0.5f);
            previewRt.anchorMax = new Vector2(0.5f, 0.5f);
            previewRt.pivot = new Vector2(0.5f, 0.5f);
            previewRt.sizeDelta = new Vector2(StyleColorPreviewSize, StyleColorPreviewSize);
            preview = previewGO.GetComponent<Image>();
            preview.raycastTarget = false;
        }

        TextMeshProUGUI label = buttonGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.text = string.Empty;
        }

        EnsureStylePreviewRoundedSprite();
        if (stylePreviewRoundedSprite != null)
        {
            preview.sprite = stylePreviewRoundedSprite;
            preview.type = Image.Type.Simple;
            preview.color = Color.white;
        }

        EnsureStylePreviewBorderSprite();
        if (stylePreviewBorderSprite != null)
        {
            Transform borderT = preview.transform.Find("PreviewBorder");
            Image border;
            if (borderT != null)
            {
                border = borderT.GetComponent<Image>();
            }
            else
            {
                GameObject borderGO = new("PreviewBorder", typeof(RectTransform), typeof(Image));
                RectTransform borderRt = (RectTransform)borderGO.transform;
                borderRt.SetParent(preview.transform, false);
                borderRt.anchorMin = Vector2.zero;
                borderRt.anchorMax = Vector2.one;
                borderRt.offsetMin = Vector2.zero;
                borderRt.offsetMax = Vector2.zero;
                border = borderGO.GetComponent<Image>();
                border.raycastTarget = false;
            }

            border.sprite = stylePreviewBorderSprite;
            border.type = Image.Type.Simple;
            border.color = Color.white;
        }

        return preview;
    }

    private static void EnsureStylePreviewRoundedSprite()
    {
        if (stylePreviewRoundedSprite != null)
        {
            return;
        }

        stylePreviewRoundedSprite = UiSpriteFactory.CreateRoundedSprite(
            32,
            32,
            6f,
            0f,
            Color.white,
            Color.white,
            4,
            1.1f,
            FilterMode.Bilinear);
    }

    private static void EnsureStylePreviewBorderSprite()
    {
        if (stylePreviewBorderSprite != null)
        {
            return;
        }

        stylePreviewBorderSprite = UiSpriteFactory.CreateRoundedSprite(
            32,
            32,
            6f,
            2f,
            new Color(0f, 0f, 0f, 0f),
            Color.white,
            4,
            1.1f,
            FilterMode.Bilinear);
    }

    private static Image GetOrCreateLineIcon(GameObject buttonGO, string name)
    {
        Transform existing = buttonGO.transform.Find(name);
        Image icon;
        if (existing != null)
        {
            icon = existing.GetComponent<Image>();
        }
        else
        {
            GameObject iconGO = new(name, typeof(RectTransform), typeof(Image));
            RectTransform iconRt = (RectTransform)iconGO.transform;
            iconRt.SetParent(buttonGO.transform, false);
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(StyleColorPreviewSize, StyleColorPreviewSize);
            icon = iconGO.GetComponent<Image>();
            icon.raycastTarget = false;
        }

        return icon;
    }

    private static Sprite CreateBorderModeIconSprite(int mode)
    {
        const int size = 32;
        Texture2D texture = new(size, size, TextureFormat.ARGB32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[size * size];
        int thickness = mode switch
        {
            1 => 1,
            2 => 2,
            3 => 3,
            _ => 2
        };

        if (mode == 0)
        {
            const int xThickness = 1;
            for (int i = 6; i < size - 6; i++)
            {
                DrawThickPoint(pixels, size, i, i, xThickness);
                DrawThickPoint(pixels, size, i, size - 1 - i, xThickness);
            }

            DrawFlatCap(pixels, size, 6, 6, xThickness);
            DrawFlatCap(pixels, size, size - 7, size - 7, xThickness);
            DrawFlatCap(pixels, size, 6, size - 7, xThickness);
            DrawFlatCap(pixels, size, size - 7, 6, xThickness);
        }
        else
        {
            int y = size / 2;
            for (int x = 3; x < size - 3; x++)
            {
                for (int o = -thickness; o <= thickness; o++)
                {
                    SetPixel(pixels, size, x, y + o);
                }
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateBorderPatternIconSprite(int mode)
    {
        const int size = 32;
        Texture2D texture = new(size, size, TextureFormat.ARGB32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[size * size];
        const int lineThickness = 2;
        const int y = 16;
        const int start = 4;
        const int end = 27;

        if (mode == 0)
        {
            DrawSegment(pixels, size, start, end, y, lineThickness);
        }
        else if (mode == 1)
        {
            int mid = (start + end) / 2;
            DrawSegment(pixels, size, start, mid - 5, y, lineThickness);
            DrawSegment(pixels, size, mid + 5, end, y, lineThickness);
        }
        else if (mode == 2)
        {
            DrawSegment(pixels, size, 4, 6, y, lineThickness);
            DrawSegment(pixels, size, 14, 16, y, lineThickness);
            DrawSegment(pixels, size, 24, 26, y, lineThickness);
        }
        else
        {
            int len = 10;
            int cx = 8;
            int cy = 8;
            for (int i = 0; i < len; i++)
            {
                DrawThickPoint(pixels, size, cx + i, cy, lineThickness);
                DrawThickPoint(pixels, size, cx, cy + i, lineThickness);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void DrawSegment(Color32[] pixels, int size, int xStart, int xEnd, int y, int thickness)
    {
        for (int x = xStart; x <= xEnd; x++)
        {
            DrawThickPoint(pixels, size, x, y, thickness);
        }
    }

    private static void DrawFlatCap(Color32[] pixels, int size, int x, int y, int halfThickness)
    {
        for (int ox = -halfThickness; ox <= halfThickness; ox++)
        {
            for (int oy = -halfThickness; oy <= halfThickness; oy++)
            {
                SetPixel(pixels, size, x + ox, y + oy);
            }
        }
    }

    private static void DrawThickPoint(Color32[] pixels, int size, int x, int y, int thickness)
    {
        for (int ox = -thickness; ox <= thickness; ox++)
        {
            for (int oy = -thickness; oy <= thickness; oy++)
            {
                SetPixel(pixels, size, x + ox, y + oy);
            }
        }
    }

    private static void SetPixel(Color32[] pixels, int size, int x, int y)
    {
        if (x < 0 || y < 0 || x >= size || y >= size)
        {
            return;
        }

        pixels[(y * size) + x] = Color.white;
    }

    // --- Action button factory ---
    private static GameObject CreateMenuButton(IngameMenuTopLevel template, Transform parent, string name, string text)
    {
        GameObject buttonGO = null;
        Transform buttonLayout = template.transform.Find("ButtonLayout");
        if (buttonLayout != null && buttonLayout.childCount > 0)
        {
            buttonGO = UnityEngine.Object.Instantiate(buttonLayout.GetChild(0).gameObject, parent);
        }

        if (buttonGO == null)
        {
            buttonGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGO.transform.SetParent(parent, false);
        }

        buttonGO.name = name;

        RectTransform buttonRt = buttonGO.transform as RectTransform;
        if (buttonRt != null)
        {
            buttonRt.sizeDelta = new Vector2(ActionButtonWidth, ActionButtonHeight);
        }

        NormalizeButtonRect(buttonGO);

        LayoutElement layout = buttonGO.GetComponent<LayoutElement>();
        if (layout == null)
        {
            layout = buttonGO.AddComponent<LayoutElement>();
        }

        layout.preferredWidth = ActionButtonWidth;
        layout.preferredHeight = ActionButtonHeight;
        layout.minWidth = ActionButtonWidth;
        layout.minHeight = ActionButtonHeight;
        layout.flexibleWidth = 0f;
        layout.flexibleHeight = 0f;

        TextMeshProUGUI label = buttonGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
        {
            GameObject textGO = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform textRt = (RectTransform)textGO.transform;
            textRt.SetParent(buttonGO.transform, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            label = textGO.GetComponent<TextMeshProUGUI>();
        }

        label.text = text;
        label.fontSize = Mathf.Max(label.fontSize, 18f);
        label.alignment = TextAlignmentOptions.Center;

        return buttonGO;
    }

    // --- Shared button rect normalization to avoid visual drift ---
    private static void NormalizeButtonRect(GameObject buttonGO)
    {
        if (buttonGO == null)
        {
            return;
        }

        RectTransform rt = buttonGO.transform as RectTransform;
        if (rt == null)
        {
            return;
        }

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static void SetButtonSize(GameObject buttonGO, float width, float height)
    {
        if (buttonGO == null)
        {
            return;
        }

        RectTransform rt = buttonGO.transform as RectTransform;
        if (rt != null)
        {
            rt.sizeDelta = new Vector2(width, height);
        }

        LayoutElement layout = buttonGO.GetComponent<LayoutElement>();
        if (layout == null)
        {
            layout = buttonGO.AddComponent<LayoutElement>();
        }

        layout.preferredWidth = width;
        layout.preferredHeight = height;
        layout.minWidth = width;
        layout.minHeight = height;
        layout.flexibleWidth = 0f;
        layout.flexibleHeight = 0f;

        NormalizeButtonRect(buttonGO);
    }

    // --- Button click wiring ---
    private static void HookButton(GameObject buttonGO, UnityEngine.Events.UnityAction onClick)
    {
        if (buttonGO == null)
        {
            return;
        }

        Button button = buttonGO.GetComponent<Button>();
        if (button == null)
        {
            button = buttonGO.AddComponent<Button>();
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(onClick);
    }

    private void AddInputClearButton(RectTransform inputRoot)
    {
        if (inputRoot == null)
        {
            return;
        }

        Transform existing = inputRoot.Find("ClearButton");
        if (existing != null)
        {
            UnityEngine.Object.Destroy(existing.gameObject);
        }

        GameObject clearGO = new("ClearButton", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform clearRt = (RectTransform)clearGO.transform;
        clearRt.SetParent(inputRoot, false);
        clearRt.anchorMin = new Vector2(1f, 1f);
        clearRt.anchorMax = new Vector2(1f, 1f);
        clearRt.pivot = new Vector2(1f, 1f);
        clearRt.sizeDelta = new Vector2(InputClearButtonSize, InputClearButtonSize);
        clearRt.anchoredPosition = new Vector2(-InputClearButtonPaddingRight, -InputClearButtonPaddingTop);

        Image clearBg = clearGO.GetComponent<Image>();
        clearBg.raycastTarget = true;
        clearBg.color = new Color(0.2f, 0.2f, 0.2f, 0.85f);

        Button clearBtn = clearGO.GetComponent<Button>();
        clearBtn.transition = Selectable.Transition.ColorTint;
        clearBtn.targetGraphic = clearBg;
        ColorBlock cb = clearBtn.colors;
        cb.normalColor = new Color(0.2f, 0.2f, 0.2f, 0.85f);
        cb.highlightedColor = new Color(0.26f, 0.26f, 0.26f, 0.95f);
        cb.pressedColor = new Color(0.16f, 0.16f, 0.16f, 1f);
        cb.selectedColor = cb.highlightedColor;
        cb.disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.4f);
        clearBtn.colors = cb;
        clearBtn.onClick.RemoveAllListeners();
        clearBtn.onClick.AddListener(OnClearInputClicked);

        GameObject textGO = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRt = (RectTransform)textGO.transform;
        textRt.SetParent(clearRt, false);
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textGO.GetComponent<TextMeshProUGUI>();
        text.text = "X";
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 15f;
        text.color = Color.white;
        text.raycastTarget = false;
    }

    private void OnClearInputClicked()
    {
        if (!isOpen || inputField == null)
        {
            return;
        }

        inputField.text = string.Empty;
        inputField.caretPosition = 0;
        inputField.selectionAnchorPosition = 0;
        inputField.selectionFocusPosition = 0;
        inputField.Select();
        inputField.ActivateInputField();
    }

    private void SuppressGameplayInputWhileTyping()
    {
        if (inputField == null)
        {
            return;
        }

        if (!inputField.isFocused)
        {
            return;
        }

        if (!Input.anyKeyDown)
        {
            return;
        }

        if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            return;
        }

        if (IsTypingLikeKeyPressed())
        {
            GameInput.ClearInput();
        }
    }

    private static bool IsTypingLikeKeyPressed()
    {
        if (!string.IsNullOrEmpty(Input.inputString))
        {
            return true;
        }

        if (Input.GetKeyDown(KeyCode.Backspace)
            || Input.GetKeyDown(KeyCode.Delete)
            || Input.GetKeyDown(KeyCode.Space)
            || Input.GetKeyDown(KeyCode.Tab))
        {
            return true;
        }

        for (KeyCode key = KeyCode.A; key <= KeyCode.Z; key++)
        {
            if (Input.GetKeyDown(key))
            {
                return true;
            }
        }

        for (KeyCode key = KeyCode.Alpha0; key <= KeyCode.Alpha9; key++)
        {
            if (Input.GetKeyDown(key))
            {
                return true;
            }
        }

        for (KeyCode key = KeyCode.Keypad0; key <= KeyCode.Keypad9; key++)
        {
            if (Input.GetKeyDown(key))
            {
                return true;
            }
        }

        return Input.GetKeyDown(KeyCode.Minus)
            || Input.GetKeyDown(KeyCode.Equals)
            || Input.GetKeyDown(KeyCode.LeftBracket)
            || Input.GetKeyDown(KeyCode.RightBracket)
            || Input.GetKeyDown(KeyCode.Backslash)
            || Input.GetKeyDown(KeyCode.Semicolon)
            || Input.GetKeyDown(KeyCode.Quote)
            || Input.GetKeyDown(KeyCode.Comma)
            || Input.GetKeyDown(KeyCode.Period)
            || Input.GetKeyDown(KeyCode.Slash)
            || Input.GetKeyDown(KeyCode.BackQuote)
            || Input.GetKeyDown(KeyCode.KeypadPeriod)
            || Input.GetKeyDown(KeyCode.KeypadDivide)
            || Input.GetKeyDown(KeyCode.KeypadMultiply)
            || Input.GetKeyDown(KeyCode.KeypadMinus)
            || Input.GetKeyDown(KeyCode.KeypadPlus);
    }

    // --- Style button handlers ---
    private void OnBorderModeClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        activeController.CycleBorderMode();
        RefreshStyleButtons();
    }

    private void OnBackgroundModeClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        OpenBackgroundSwatchPicker();
    }

    private void OnTextColorModeClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        OpenTextColorSwatchPicker();
    }

    private void OnCopyStyleClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        copiedStyle = new CopiedStyle
        {
            BorderMode = activeController.BorderMode,
            BorderPatternMode = activeController.BorderPatternMode,
            TextStyleMode = activeController.TextStyleMode,
            BackgroundMode = activeController.BackgroundMode,
            TextColorMode = activeController.TextColorMode
        };

        hasCopiedStyle = true;
        UpdateCopyPasteButtons();
    }

    private void OnPasteStyleClicked()
    {
        if (!isOpen || activeController == null || !hasCopiedStyle)
        {
            return;
        }

        activeController.SetBorderMode(copiedStyle.BorderMode);
        activeController.SetBorderPatternMode(copiedStyle.BorderPatternMode);
        activeController.SetTextStyleMode(copiedStyle.TextStyleMode);
        activeController.SetBackgroundMode(copiedStyle.BackgroundMode);
        activeController.SetTextColorMode(copiedStyle.TextColorMode);
        RefreshStyleButtons();
        UpdateCopyPasteButtons();
    }

    private void OnClearStyleClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        activeController.ResetStyleToDefault();
        RefreshStyleButtons();
    }

    private void OnBorderPatternModeClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        activeController.CycleBorderPatternMode();
        RefreshStyleButtons();
    }

    private void OnTextStyleModeClicked()
    {
        if (!isOpen || activeController == null)
        {
            return;
        }

        activeController.CycleTextStyleMode();
        RefreshStyleButtons();
    }

    private void RefreshStyleButtons()
    {
        if (activeController == null)
        {
            return;
        }

        if (borderModeIcon != null)
        {
            Sprite old = borderModeIcon.sprite;
            borderModeIcon.sprite = CreateBorderModeIconSprite(activeController.BorderMode);
            borderModeIcon.color = Color.white;
            if (old != null)
            {
                UnityEngine.Object.Destroy(old.texture);
                UnityEngine.Object.Destroy(old);
            }
        }

        if (textStyleModeText != null)
        {
            textStyleModeText.text = "A";
            textStyleModeText.fontStyle = activeController.TextStyleMode switch
            {
                1 => FontStyles.Bold,
                2 => FontStyles.Italic,
                3 => FontStyles.Underline,
                _ => FontStyles.Normal
            };
        }

        if (borderPatternIcon != null)
        {
            Sprite old = borderPatternIcon.sprite;
            borderPatternIcon.sprite = CreateBorderPatternIconSprite(activeController.BorderPatternMode);
            borderPatternIcon.color = Color.white;
            if (old != null)
            {
                UnityEngine.Object.Destroy(old.texture);
                UnityEngine.Object.Destroy(old);
            }
        }

        if (backgroundColorPreview != null)
        {
            if (activeController.BackgroundMode < 0)
            {
                backgroundColorPreview.color = Color.white;
                EnsureNoColorOverlay(backgroundColorPreview.transform as RectTransform);
            }
            else
            {
                backgroundColorPreview.color = activeController.CurrentBackgroundColor;
                RemoveNoColorOverlay(backgroundColorPreview.transform as RectTransform);
            }
        }

        if (textColorPreview != null)
        {
            textColorPreview.color = activeController.CurrentTextColor;
        }

        UpdateCopyPasteButtons();
    }

    private void UpdateCopyPasteButtons()
    {
        if (pasteButton == null)
        {
            return;
        }

        pasteButton.interactable = hasCopiedStyle;

        ColorBlock colors = pasteButton.colors;
        colors.normalColor = hasCopiedStyle
            ? new Color(1f, 1f, 1f, 1f)
            : new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.highlightedColor = hasCopiedStyle
            ? new Color(1f, 1f, 1f, 1f)
            : new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.pressedColor = hasCopiedStyle
            ? new Color(0.92f, 0.92f, 0.92f, 1f)
            : new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        pasteButton.colors = colors;

        Image pasteImage = pasteButton.GetComponent<Image>();
        if (pasteImage != null)
        {
            pasteImage.color = hasCopiedStyle
                ? pasteButtonEnabledColor
                : new Color(0.25f, 0.25f, 0.25f, 0.9f);
        }

        if (pasteButtonIcon != null)
        {
            pasteButtonIcon.color = hasCopiedStyle
                ? Color.white
                : new Color(0.72f, 0.72f, 0.72f, 1f);
        }

        TextMeshProUGUI pasteLabel = pasteButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (pasteLabel != null)
        {
            pasteLabel.color = hasCopiedStyle
                ? Color.white
                : new Color(0.78f, 0.78f, 0.78f, 1f);
        }
    }

    private static void EnsureNoColorOverlay(RectTransform parent)
    {
        if (parent == null)
        {
            return;
        }

        Transform existing = parent.Find("NoColorSlash");
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            return;
        }

        GameObject slash = new("NoColorSlash", typeof(RectTransform), typeof(Image));
        RectTransform slashRt = (RectTransform)slash.transform;
        slashRt.SetParent(parent, false);
        slashRt.anchorMin = new Vector2(0.5f, 0.5f);
        slashRt.anchorMax = new Vector2(0.5f, 0.5f);
        slashRt.pivot = new Vector2(0.5f, 0.5f);
        slashRt.sizeDelta = new Vector2(4f, StyleColorPreviewSize + 6f);
        slashRt.localEulerAngles = new Vector3(0f, 0f, -45f);

        Image slashImage = slash.GetComponent<Image>();
        slashImage.type = Image.Type.Simple;
        slashImage.color = new Color(0.9f, 0.1f, 0.1f, 1f);
        slashImage.raycastTarget = false;
    }

    private static void RemoveNoColorOverlay(RectTransform parent)
    {
        if (parent == null)
        {
            return;
        }

        Transform slash = parent.Find("NoColorSlash");
        if (slash != null)
        {
            UnityEngine.Object.Destroy(slash.gameObject);
        }
    }

    private void OpenTextColorSwatchPicker()
    {
        OpenSwatchPicker(
            PickerTarget.Text,
            activeController.TextColorMode,
            activeController.TextColorCount,
            activeController.GetTextColorAt);
    }

    private void OpenBackgroundSwatchPicker()
    {
        OpenSwatchPicker(
            PickerTarget.Background,
            activeController.BackgroundMode,
            activeController.BackgroundColorCount,
            activeController.GetBackgroundColorAt,
            true);
    }

    private void OpenSwatchPicker(PickerTarget target, int initialIndex, int colorCount, Func<int, Color> provider, bool includeNoColorOption = false)
    {
        if (swatchColorPicker != null || activeController == null)
        {
            return;
        }

        if (inputField != null)
        {
            inputField.DeactivateInputField();
        }

        GameInput.ClearInput();

        activePickerTarget = target;
        openingSwatchSelection = initialIndex;

        swatchColorPicker = SwatchColorPicker.Show(
            transform,
            initialIndex,
            colorCount,
            SwatchPickerColumns,
            provider,
            HandleSwatchPreview,
            AcceptSwatchSelection,
            CancelSwatchSelection,
            includeNoColorOption);
    }

    private void HandleSwatchPreview(int index)
    {
        if (activeController == null)
        {
            return;
        }

        if (activePickerTarget == PickerTarget.Text)
        {
            activeController.SetTextColorMode(index);
        }
        else
        {
            activeController.SetBackgroundMode(index);
        }

        RefreshStyleButtons();
    }

    private void AcceptSwatchSelection(int index)
    {
        if (activeController != null)
        {
            if (activePickerTarget == PickerTarget.Text)
            {
                activeController.SetTextColorMode(index);
            }
            else
            {
                activeController.SetBackgroundMode(index);
            }

            openingSwatchSelection = index;
            RefreshStyleButtons();
        }

        swatchColorPicker = null;
        if (inputField != null)
        {
            inputField.Select();
            inputField.ActivateInputField();
        }
    }

    private void CancelSwatchSelection()
    {
        if (activeController != null && openingSwatchSelection >= 0)
        {
            if (activePickerTarget == PickerTarget.Text)
            {
                activeController.SetTextColorMode(openingSwatchSelection);
            }
            else
            {
                activeController.SetBackgroundMode(openingSwatchSelection);
            }

            RefreshStyleButtons();
        }

        swatchColorPicker = null;
        if (inputField != null)
        {
            inputField.Select();
            inputField.ActivateInputField();
        }
    }

    private void CloseSwatchPicker()
    {
        if (swatchColorPicker == null)
        {
            return;
        }

        swatchColorPicker.CancelAndClose();
        swatchColorPicker = null;

        if (FPSInputModule.current != null)
        {
            FPSInputModule.current.lockPauseMenu = true;
        }

        FreezeTime.Begin(FreezeTime.Id.IngameMenu);
        UWE.Utils.lockCursor = false;
    }

    // --- Input and action handlers ---
    private void OnInputChanged(string value)
    {
        if (!isOpen)
        {
            return;
        }

        activeController?.UpdateLabelPreview(value);
    }

    private void OnAcceptClicked()
    {
        if (!isOpen)
        {
            return;
        }

        string finalText = inputField != null ? inputField.text : string.Empty;

        if (activeController != null)
        {
            activeController.SetCustomLabel(finalText);
        }
        else
        {
            onSubmit?.Invoke(finalText);
        }

        Close(true);
    }

    private void OnCancelClicked()
    {
        if (!isOpen)
        {
            return;
        }

        Close(false);
    }

    // --- uGUI input group integration ---
    public bool OnButtonDown(GameInput.Button button)
    {
        if (!isOpen || closing)
        {
            return false;
        }

        if (swatchColorPicker != null)
        {
            return false;
        }

        if (button == GameInput.Button.UIMenu || button == GameInput.Button.UICancel)
        {
            GameInput.ClearInput();

            closing = true;
            Close(false);
            return true;
        }

        return false;
    }

    private void Close(bool submit)
    {
        if (!isOpen)
        {
            return;
        }

        CloseSwatchPicker();

        GameInput.ClearInput();
        Input.ResetInputAxes();

        if (!submit)
        {
            activeController?.UpdateLabelPreview(originalText);
        }

        isOpen = false;
        closing = false;
        Deselect();

        onSubmit = null;
        activeController = null;

        if (instance == this)
        {
            instance = null;
        }

        Destroy(gameObject);
        LockerLabelController.ClearActiveRenameSession();
    }

    public override void OnSelect(bool lockMovement)
    {
        base.OnSelect(lockMovement);
        gameObject.SetActive(true);
        FreezeTime.Begin(FreezeTime.Id.IngameMenu);
        UWE.Utils.lockCursor = false;

        if (FPSInputModule.current != null)
        {
            FPSInputModule.current.lockPauseMenu = true;
        }

        if (inputField != null)
        {
            inputField.Select();
            inputField.ActivateInputField();
        }
    }

    public override void OnDeselect()
    {
        if (swatchColorPicker != null)
        {
            if (FPSInputModule.current != null)
            {
                FPSInputModule.current.lockPauseMenu = true;
            }

            FreezeTime.Begin(FreezeTime.Id.IngameMenu);
            UWE.Utils.lockCursor = false;
            return;
        }

        base.OnDeselect();
        FreezeTime.End(FreezeTime.Id.IngameMenu);

        if (FPSInputModule.current != null)
        {
            FPSInputModule.current.lockPauseMenu = false;
        }

        if (isOpen)
        {
            activeController?.UpdateLabelPreview(originalText);
        }

        isOpen = false;
        closing = false;

        if (instance == this)
        {
            instance = null;
        }

        Destroy(gameObject);
        LockerLabelController.ClearActiveRenameSession();
    }

    // --- Background style from vanilla menu ---
    private static void ApplyVanillaBackgroundStyle(Image target, IngameMenuTopLevel template)
    {
        if (target == null)
        {
            return;
        }
        Image source = FindVanillaPanelImage(template);
        if (source != null)
        {
            target.sprite = source.sprite;
            target.type = source.type;
            target.material = source.material;
            target.color = source.color;
            target.raycastTarget = true;
            return;
        }

        target.type = Image.Type.Sliced;
        target.color = new Color(0f, 0f, 0f, 0.88f);
        target.raycastTarget = true;
    }

    private static Image FindVanillaPanelImage(IngameMenuTopLevel template)
    {
        if (template == null)
        {
            return null;
        }

        // 1) Prefer image on the template object itself
        Image source = template.GetComponent<Image>();
        if (IsPanelLikeImage(source))
        {
            return source;
        }

        // 2) Walk parents first (more stable than arbitrary children)
        Transform current = template.transform.parent;
        int guard = 0;
        while (current != null && guard < 8)
        {
            source = current.GetComponent<Image>();
            if (IsPanelLikeImage(source))
            {
                return source;
            }

            current = current.parent;
            guard++;
        }

        // 3) Last fallback: any large sliced image under IngameMenu
        if (IngameMenu.main != null)
        {
            Image[] images = IngameMenu.main.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (IsPanelLikeImage(images[i]))
                {
                    return images[i];
                }
            }
        }

        return null;
    }

    private static bool IsPanelLikeImage(Image image)
    {
        if (image == null || image.sprite == null)
        {
            return false;
        }

        RectTransform rt = image.rectTransform;
        if (rt == null)
        {
            return false;
        }

        Rect rect = rt.rect;
        float width = Mathf.Abs(rect.width);
        float height = Mathf.Abs(rect.height);

        return width >= 300f && height >= 180f && image.type == Image.Type.Sliced;
    }
}
