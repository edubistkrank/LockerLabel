using UnityEngine;
using UnityEngine.UI;
using UWE;

namespace LockerLabel.Components;

internal sealed class LockerLabelMenu : uGUI_InputGroup, uGUI_IButtonReceiver
{
    private static GameObject menuGO;
    private bool _closing;

    // GamepadInputModule.OnButtonDown only fires for controllers. For keyboard users
    // UIMenu must be polled here. Base Update() uses raw Input.GetKeyDown(Escape)
    // without ClearInput, so we replace it entirely.
    protected override void Update()
    {
        if (!_closing && selected && GameInput.GetButtonDown(GameInput.Button.UIMenu))
        {
            _closing = true;
            GameInput.ClearInput();
            Close();
        }
    }

    public bool OnButtonDown(GameInput.Button button)
    {
        if (button == GameInput.Button.UIMenu)
        {
            if (!_closing)
            {
                _closing = true;
                GameInput.ClearInput();
                Close();
            }
            return true;
        }
        return false;
    }

    internal void Close()
    {
        Deselect();
        Destroy(gameObject);
    }

    private void OnEnable()
    {
        uGUI_LegendBar.ClearButtons();
        uGUI_LegendBar.ChangeButton(0, GameInput.FormatButton(GameInput.Button.UICancel, false), Language.main.GetFormat("Back"));
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        uGUI_LegendBar.ClearButtons();
        Destroy(gameObject);
    }

    public override void OnSelect(bool lockMovement)
    {
        base.OnSelect(lockMovement);
        gameObject.SetActive(true);
        FreezeTime.Begin(FreezeTime.Id.IngameMenu);
        UWE.Utils.lockCursor = false;
        // Prevent AvatarInputHandler.EscapeMenu() from opening the vanilla IngameMenu
        // while our window is open. EscapeMenu() checks this flag before opening.
        if (FPSInputModule.current != null)
            FPSInputModule.current.lockPauseMenu = true;
    }

    public override void OnDeselect()
    {
        base.OnDeselect();
        FreezeTime.End(FreezeTime.Id.IngameMenu);
        if (FPSInputModule.current != null)
            FPSInputModule.current.lockPauseMenu = false;
        Destroy(gameObject);
    }

    internal static void Show()
    {
        if (menuGO != null)
            return;

        var template = IngameMenu.main?.GetComponentInChildren<IngameMenuTopLevel>();
        if (template is null)
        {
            ErrorMessage.AddWarning("Menu template not found!");
            return;
        }

        int width = 400;
        int height = 500;

        menuGO = new GameObject("LockerLabelMenu");
        menuGO.transform.SetParent(uGUI.main.hud.transform);
        var rtb = menuGO.AddComponent<RectTransform>();
        rtb.sizeDelta = new Vector2(width, height);

        var menuContent = Instantiate(template.GetComponentInChildren<VerticalLayoutGroup>().gameObject, menuGO.transform);
        DestroyImmediate(menuContent.GetComponent<IngameMenuTopLevel>());
        DestroyImmediate(menuContent.GetComponent<ContentSizeFitter>());
        DestroyImmediate(menuContent.GetComponent<VerticalLayoutGroup>());
        var headerChild = menuContent.transform.Find("Header");
        if (headerChild != null)
            DestroyImmediate(headerChild.gameObject);
        menuContent.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

        // Destroy all vanilla buttons that come with the cloned template
        foreach (var button in menuContent.GetComponentsInChildren<Button>(true))
            Destroy(button.gameObject);

        GameObject scrollObject = new GameObject("ScrollView");
        scrollObject.transform.SetParent(menuContent.transform);
        var rts = scrollObject.AddComponent<RectTransform>();
        rts.sizeDelta = new Vector2(width, height - 200);

        GameObject mask = new GameObject("Mask");
        mask.transform.SetParent(scrollObject.transform);
        var rtm = mask.AddComponent<RectTransform>();
        rtm.sizeDelta = new Vector2(rts.sizeDelta.x - 140, rts.sizeDelta.y);

        Texture2D tex = new Texture2D((int)Mathf.Ceil(rtm.rect.width), (int)Mathf.Ceil(rtm.rect.height));
        Image image = mask.AddComponent<Image>();
        image.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero);
        Mask m = mask.AddComponent<Mask>();
        m.showMaskGraphic = false;

        var buttonLayoutTransform = menuContent.transform.Find("ButtonLayout");
        GameObject gridContent;
        if (buttonLayoutTransform != null)
        {
            gridContent = Instantiate(buttonLayoutTransform.gameObject, mask.transform);
            DestroyImmediate(buttonLayoutTransform.gameObject);
        }
        else
        {
            gridContent = new GameObject("ButtonLayout");
            gridContent.transform.SetParent(mask.transform);
            gridContent.AddComponent<RectTransform>();
        }

        var sr = scrollObject.AddComponent<ScrollRect>();
        var rtg = gridContent.GetComponent<RectTransform>();
        if (rtg == null)
            rtg = gridContent.AddComponent<RectTransform>();
        DestroyImmediate(gridContent.GetComponent<ContentSizeFitter>());
        sr.content = rtg;

        var menu = menuGO.AddComponent<LockerLabelMenu>();
        menu.Select();

        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.horizontal = false;
        sr.viewport = mask.GetComponent<RectTransform>();
        sr.scrollSensitivity = 50;

        rtg.sizeDelta = new Vector2(rtm.sizeDelta.x, height);
        rtb.localScale = Vector3.one;
        rtb.anchoredPosition3D = Vector3.zero;

        var grid = menuContent.GetComponentInChildren<uGUI_INavigableIconGrid>();
        if (grid != null)
            GamepadInputModule.current.SetCurrentGrid(grid);
    }
}
