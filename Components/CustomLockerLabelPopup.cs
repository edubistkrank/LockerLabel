using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UWE;

namespace LockerLabel.Components;

internal sealed class CustomLockerLabelPopup : uGUI_InputGroup, uGUI_IButtonReceiver
{
    private static CustomLockerLabelPopup instance;

    private LockerLabelController activeController;
    private Action<string> onSubmit;
    private TMP_InputField inputField;
    private string originalText = string.Empty;
    private bool isOpen;
    private bool closing;

    protected override void Update()
    {
        base.Update();

        if (!isOpen || closing || !selected)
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
        rootRt.sizeDelta = new Vector2(545f, 340f);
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
            menuContentRt.offsetMin = new Vector2(12f, 12f);
            menuContentRt.offsetMax = new Vector2(-12f, -12f);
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
            vlg.spacing = 28f;
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
        }

        CustomLockerLabelPopup popup = menuGO.AddComponent<CustomLockerLabelPopup>();
        popup.BuildContent(menuContent.transform as RectTransform, initialText, maxChars, submit, controller, template);
        popup.Select(true);
        instance = popup;
    }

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

        isOpen = true;
        closing = false;
    }

    private void CreateInputRow(RectTransform parent, string initialText, int maxChars)
    {
        GameObject row = new("InputRow", typeof(RectTransform), typeof(LayoutElement));
        RectTransform rowRt = (RectTransform)row.transform;
        rowRt.SetParent(parent, false);

        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.preferredHeight = 48f;
        rowLayout.minHeight = 48f;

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
            textRt.offsetMin = new Vector2(5f, 4f);
            textRt.offsetMax = new Vector2(-5f, -4f);

            TextMeshProUGUI text = textGO.GetComponent<TextMeshProUGUI>();
            text.color = Color.white;
            text.fontSize = 20f;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            inputField.textComponent = text;
            inputField.textViewport = textRt;
        }
    }

    private void CreateOkRow(RectTransform parent, IngameMenuTopLevel template)
    {
        GameObject row = new("OkRow", typeof(RectTransform), typeof(LayoutElement));
        RectTransform rowRt = (RectTransform)row.transform;
        rowRt.SetParent(parent, false);

        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.preferredHeight = 80f;
        rowLayout.minHeight = 80f;

        GameObject buttonsContainer = new("ButtonsContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        RectTransform containerRt = (RectTransform)buttonsContainer.transform;
        containerRt.SetParent(rowRt, false);
        containerRt.anchorMin = new Vector2(0.5f, 0.5f);
        containerRt.anchorMax = new Vector2(0.5f, 0.5f);
        containerRt.pivot = new Vector2(0.5f, 0.5f);
        containerRt.anchoredPosition = Vector2.zero;

        HorizontalLayoutGroup hlg = buttonsContainer.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = buttonsContainer.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject cancelButton = CreateMenuButton(template, buttonsContainer.transform, "CancelButton", "Cancelar");
        HookButton(cancelButton, OnCancelClicked);

        GameObject okButton = CreateMenuButton(template, buttonsContainer.transform, "OKButton", "OK");
        HookButton(okButton, OnAcceptClicked);
    }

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
            buttonRt.sizeDelta = new Vector2(190f, 52f);
        }

        LayoutElement layout = buttonGO.GetComponent<LayoutElement>();
        if (layout == null)
        {
            layout = buttonGO.AddComponent<LayoutElement>();
        }

        layout.preferredWidth = 190f;
        layout.preferredHeight = 52f;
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

    public bool OnButtonDown(GameInput.Button button)
    {
        if (!isOpen || closing)
        {
            return false;
        }

        if (button == GameInput.Button.UIMenu || button == GameInput.Button.UICancel)
        {
            closing = true;
            GameInput.ClearInput();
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
