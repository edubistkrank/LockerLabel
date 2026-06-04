using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UWE;

namespace LockerLabel.Components;

internal sealed class CustomLockerLabelPopup : uGUI_InputGroup, uGUI_IButtonReceiver
{
    // --- Popup sizing ---
    private const float PopupWidth = 545f;
    private const float PopupHeight = 390f;

    // --- Main content layout ---
    private const float ContentInset = 12f;
    private const float ContentVerticalGap = 14f;

    // --- Input row ---
    private const float InputRowHeight = 48f;
    private const float FallbackInputTextInsetX = 5f;
    private const float FallbackInputTextInsetY = 4f;

    // --- Bottom area layout ---
    private const float BottomRowHeight = 180f;
    private const float BottomLayoutGap = 22f;
    private const int BottomLayoutPaddingHorizontal = 6;

    // --- Cancel / OK row ---
    private const float ActionRowHeight = 60f;
    private const float ActionButtonsGap = 12f;
    private const float ActionButtonWidth = 242f;
    private const float ActionButtonHeight = 52f;

    // --- Style buttons (left column) ---
    private const float StyleRowHeight = 110f;
    private const float StyleColumnWidth = 56f;
    private const float StyleButtonsGap = 6f;
    private const float StyleButtonSize = 52f;
    private const float StyleColorPreviewSize = 32f;

    private const int SwatchPickerColumns = 8;

    private static CustomLockerLabelPopup instance;

    private LockerLabelController activeController;
    private Action<string> onSubmit;
    private TMP_InputField inputField;
    private string originalText = string.Empty;
    private bool isOpen;
    private bool closing;

    private TextMeshProUGUI borderModeText;
    private Image backgroundColorPreview;
    private Image textColorPreview;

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
        }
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
        styleRowHlg.childControlWidth = false;
        styleRowHlg.childControlHeight = false;
        styleRowHlg.childForceExpandWidth = false;
        styleRowHlg.childForceExpandHeight = false;

        GameObject styleColumn = new("StyleColumn", typeof(RectTransform), typeof(LayoutElement), typeof(VerticalLayoutGroup));
        RectTransform styleColumnRt = (RectTransform)styleColumn.transform;
        styleColumnRt.SetParent(styleRowRt, false);

        LayoutElement styleLayout = styleColumn.GetComponent<LayoutElement>();
        styleLayout.preferredWidth = StyleColumnWidth;
        styleLayout.minWidth = StyleColumnWidth;

        VerticalLayoutGroup styleVlg = styleColumn.GetComponent<VerticalLayoutGroup>();
        styleVlg.spacing = StyleButtonsGap;
        styleVlg.childAlignment = TextAnchor.UpperCenter;
        styleVlg.childControlWidth = false;
        styleVlg.childControlHeight = false;
        styleVlg.childForceExpandWidth = false;
        styleVlg.childForceExpandHeight = false;

        GameObject borderButton = CreateSquareStyleButton(template, styleColumnRt, "BorderModeButton");
        HookButton(borderButton, OnBorderModeClicked);
        borderModeText = GetOrCreateButtonText(borderButton, "0");
        borderModeText.alignment = TextAlignmentOptions.Center;

        GameObject bgButton = CreateSquareStyleButton(template, styleColumnRt, "BackgroundModeButton");
        HookButton(bgButton, OnBackgroundModeClicked);
        backgroundColorPreview = GetOrCreateColorPreview(bgButton, "BackgroundColorPreview");

        GameObject textButton = CreateSquareStyleButton(template, styleColumnRt, "TextModeButton");
        HookButton(textButton, OnTextColorModeClicked);
        textColorPreview = GetOrCreateColorPreview(textButton, "TextColorPreview");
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

        return preview;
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

    private void RefreshStyleButtons()
    {
        if (activeController == null)
        {
            return;
        }

        if (borderModeText != null)
        {
            borderModeText.text = activeController.BorderMode.ToString();
        }

        if (backgroundColorPreview != null)
        {
            backgroundColorPreview.color = activeController.CurrentBackgroundColor;
        }

        if (textColorPreview != null)
        {
            textColorPreview.color = activeController.CurrentTextColor;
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
            activeController.GetBackgroundColorAt);
    }

    private void OpenSwatchPicker(PickerTarget target, int initialIndex, int colorCount, Func<int, Color> provider)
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
            CancelSwatchSelection);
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
        onSubmit?.Invoke(finalText);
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
