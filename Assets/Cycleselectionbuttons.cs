using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Cycleselectionbuttons : MonoBehaviour
{
    [Header("Scene Settings")]
    public string startSceneName = "GameScene";
    public string gameplayObjectName = "Player-Cycle";

    private Color normalColor = new Color(0.02f, 0.08f, 0.13f, 0.78f);
    private Color hoverColor  = new Color(0.02f, 0.22f, 0.35f, 0.95f);
    private Color borderColor = new Color(0.15f, 0.75f, 1f, 1f);
    private Color textColor   = new Color(0.80f, 0.95f, 1f, 1f);

    private RectTransform   backRect;
    private RectTransform   startRect;
    private TextMeshProUGUI backText;
    private TextMeshProUGUI startText;

    void Start()
    {
        ResumeGameplay();
        EnsureEventSystem();
        CreateBackButton();
        CreateStartButton();

        backRect  = transform.Find("BackButton") .GetComponent<RectTransform>();
        startRect = transform.Find("StartButton").GetComponent<RectTransform>();
        backText  = backRect .GetComponentInChildren<TextMeshProUGUI>();
        startText = startRect.GetComponentInChildren<TextMeshProUGUI>();

        UpdateButtonLayout();
        CreateStandardBikeCard();
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResumeEditorOnPlay()
    {
        UnityEditor.EditorApplication.isPaused = false;
    }
#endif

    void ResumeGameplay()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPaused = false;
#endif
    }

    void OnRectTransformDimensionsChange()
    {
        if (backRect != null && startRect != null)
            UpdateButtonLayout();
    }

    void EnsureEventSystem()
    {
        // Ensure GraphicRaycaster exists on this Canvas
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null && GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        // Ensure EventSystem exists in the scene
        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
        }
    }

    void UpdateButtonLayout()
    {
        RectTransform canvasRect = GetComponent<RectTransform>();
        float cw = canvasRect.rect.width;
        float ch = canvasRect.rect.height;

        float buttonHeight     = Mathf.Clamp(ch * 0.075f, 65f,  95f);
        float backButtonWidth  = Mathf.Clamp(cw * 0.16f,  230f, 320f);
        float startButtonWidth = Mathf.Clamp(cw * 0.22f,  330f, 450f);
        float sideMargin       = Mathf.Clamp(cw * 0.035f, 35f,  80f);
        float bottomMargin     = Mathf.Clamp(ch * 0.045f, 35f,  60f);

        backRect.anchorMin        = new Vector2(0f, 0f);
        backRect.anchorMax        = new Vector2(0f, 0f);
        backRect.pivot            = new Vector2(0f, 0f);
        backRect.sizeDelta        = new Vector2(backButtonWidth, buttonHeight);
        backRect.anchoredPosition = new Vector2(sideMargin, bottomMargin);

        startRect.anchorMin        = new Vector2(1f, 0f);
        startRect.anchorMax        = new Vector2(1f, 0f);
        startRect.pivot            = new Vector2(1f, 0f);
        startRect.sizeDelta        = new Vector2(startButtonWidth, buttonHeight);
        startRect.anchoredPosition = new Vector2(-sideMargin, bottomMargin);

        float fontSize = Mathf.Clamp(ch * 0.032f, 26f, 38f);
        backText .fontSize = fontSize;
        startText.fontSize = fontSize;
    }

    // ── CORE HELPER ────────────────────────────────────────────────────────────
    // Replaces ALL uses of Outline component for cards/badges.
    // Renders: [0] full-size border image → [1] inset background image.
    // Result: a clean, perfectly rectangular border — no diagonal artifacts.
    void AddBorderAndBg(Transform parent, Color border, Color bg, float thickness)
    {
        // Layer 0 — border (full rect, solid border colour)
        GameObject borderObj = new GameObject("_Border");
        borderObj.transform.SetParent(parent, false);
        RectTransform bRect = borderObj.AddComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.color = border;
        borderImg.raycastTarget = false;
        borderObj.transform.SetAsFirstSibling();

        // Layer 1 — background (inset by borderThickness, sits on top of border)
        GameObject bgObj = new GameObject("_Bg");
        bgObj.transform.SetParent(parent, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = new Vector2( thickness,  thickness);
        bgRect.offsetMax = new Vector2(-thickness, -thickness);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = bg;
        bgImg.raycastTarget = false;
        bgObj.transform.SetSiblingIndex(1);
    }

    // ── CARD ───────────────────────────────────────────────────────────────────
    void CreateStandardBikeCard()
    {
        GameObject cardObj = new GameObject("StandardBikeCard");
        cardObj.transform.SetParent(transform, false);

        RectTransform cardRect = cardObj.AddComponent<RectTransform>();
        cardRect.anchorMin        = new Vector2(0f, 0.5f);
        cardRect.anchorMax        = new Vector2(0f, 0.5f);
        cardRect.pivot            = new Vector2(0f, 0.5f);
        cardRect.anchoredPosition = new Vector2(115f, 0f);
        cardRect.sizeDelta        = new Vector2(900f, 620f);

        // ✅ FIX 1 — transparent bg + proper rectangular border (no Outline)
        AddBorderAndBg(
            cardObj.transform,
            border: new Color(0.15f, 0.75f, 1f, 0.9f),
            bg:     new Color(0f, 0f, 0f, 0f),           // fully transparent
            thickness: 2f
        );

        CreateCardText(cardObj.transform, "STANDARD BIKE",
            new Vector2(90f, -70f), 42, TextAlignmentOptions.Left, textColor);

        CreateCardText(cardObj.transform, "A reliable classic.",
            new Vector2(70f, -128f), 24, TextAlignmentOptions.Left,
            new Color(0.45f, 0.85f, 1f, 1f));

        CreateFreeBadge(cardObj.transform);

        CreateStatBar(cardObj.transform, "SPEED",    new Vector2(40f,  52f), 0.65f);
        CreateStatBar(cardObj.transform, "HANDLING", new Vector2(340f, 52f), 0.72f);
        CreateStatBar(cardObj.transform, "STYLE",    new Vector2(640f, 52f), 0.55f);
    }

    // ── TEXT ───────────────────────────────────────────────────────────────────
    void CreateCardText(Transform parent, string content, Vector2 position,
        float size, TextAlignmentOptions alignment, Color color)
    {
        GameObject textObj = new GameObject(content);
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.anchorMin        = new Vector2(0f, 1f);
        rect.anchorMax        = new Vector2(0f, 1f);
        rect.pivot            = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta        = new Vector2(600f, 70f);

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        text.text             = content;
        text.color            = color;
        text.fontSize         = size;
        text.fontStyle        = FontStyles.Bold;
        text.alignment        = alignment;
        text.characterSpacing = 4;
        text.raycastTarget    = false;
    }

    // ── FREE BADGE ─────────────────────────────────────────────────────────────
    void CreateFreeBadge(Transform parent)
    {
        GameObject badgeObj = new GameObject("FreeBadge");
        badgeObj.transform.SetParent(parent, false);

        RectTransform rect = badgeObj.AddComponent<RectTransform>();
        rect.anchorMin        = new Vector2(1f, 1f);
        rect.anchorMax        = new Vector2(1f, 1f);
        rect.pivot            = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-28f, -28f);
        rect.sizeDelta        = new Vector2(200f, 128f); // taller so both rows get clear space

        // ✅ FIX 2 — clean rectangular border, no Outline = no tilted/diagonal look
        AddBorderAndBg(
            badgeObj.transform,
            border: borderColor,
            bg:     new Color(0.02f, 0.08f, 0.16f, 0.97f),
            thickness: 1.5f
        );

        // ✅ FIX 3 — two non-overlapping rows with a gap between them (0.52 → 0.60).
        // "AVAILABLE" — top row
        AddBadgeLabel(badgeObj.transform, "AVAILABLE",
            anchorMin: new Vector2(0f, 0.60f),
            anchorMax: new Vector2(1f, 0.97f),
            padding:   new Vector4(8f, 8f, 4f, 2f),   // L, R, T, B
            fontSize:  15f,
            color:     new Color(0.15f, 0.82f, 1f, 1f)
        );

        // "FREE" — bottom row, capped so it can never spill into the top row
        AddBadgeLabel(badgeObj.transform, "FREE",
            anchorMin: new Vector2(0f, 0.06f),
            anchorMax: new Vector2(1f, 0.52f),
            padding:   new Vector4(8f, 8f, 2f, 4f),
            fontSize:  30f,
            color:     Color.white
        );
    }

    // Stretch-anchored label with explicit padding — guarantees text never touches border
    void AddBadgeLabel(Transform parent, string content,
        Vector2 anchorMin, Vector2 anchorMax,
        Vector4 padding,   // x=left, y=right, z=top, w=bottom
        float fontSize, Color color)
    {
        GameObject obj = new GameObject(content + "_Text");
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2( padding.x,  padding.w);  // left, bottom
        rect.offsetMax = new Vector2(-padding.y, -padding.z);  // right, top

        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.text             = content;
        text.color            = color;
        text.fontSize         = fontSize;
        text.enableAutoSizing = true;       // shrinks if needed, never overflows
        text.fontSizeMin      = 10f;
        text.fontSizeMax      = fontSize;
        text.fontStyle        = FontStyles.Bold;
        text.alignment        = TextAlignmentOptions.Center;
        text.characterSpacing = 2;
        text.raycastTarget    = false;
    }

    // ── STAT BAR ───────────────────────────────────────────────────────────────
    void CreateStatBar(Transform parent, string label, Vector2 position, float fillAmount)
    {
        // Label above the bar track
        GameObject labelObj = new GameObject(label + "_Label");
        labelObj.transform.SetParent(parent, false);
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin        = new Vector2(0f, 0f);
        labelRect.anchorMax        = new Vector2(0f, 0f);
        labelRect.pivot            = new Vector2(0f, 0f);
        labelRect.anchoredPosition = new Vector2(position.x, position.y + 20f);
        labelRect.sizeDelta        = new Vector2(220f, 26f);
        TextMeshProUGUI labelTxt = labelObj.AddComponent<TextMeshProUGUI>();
        labelTxt.text             = label;
        labelTxt.color            = Color.white;
        labelTxt.fontSize         = 18f;
        labelTxt.fontStyle        = FontStyles.Bold;
        labelTxt.alignment        = TextAlignmentOptions.Left;
        labelTxt.characterSpacing = 3;
        labelTxt.raycastTarget    = false;

        // Bar track
        GameObject barBgObj = new GameObject(label + "_BarBg");
        barBgObj.transform.SetParent(parent, false);
        RectTransform bgRect = barBgObj.AddComponent<RectTransform>();
        bgRect.anchorMin        = new Vector2(0f, 0f);
        bgRect.anchorMax        = new Vector2(0f, 0f);
        bgRect.pivot            = new Vector2(0f, 0.5f);
        bgRect.anchoredPosition = position;
        bgRect.sizeDelta        = new Vector2(220f, 8f);
        Image bg = barBgObj.AddComponent<Image>();
        bg.color         = new Color(1f, 1f, 1f, 0.18f);
        bg.raycastTarget = false;

        // Fill
        GameObject fillObj = new GameObject(label + "_BarFill");
        fillObj.transform.SetParent(barBgObj.transform, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        fillRect.anchorMin        = new Vector2(0f, 0f);
        fillRect.anchorMax        = new Vector2(0f, 1f);
        fillRect.pivot            = new Vector2(0f, 0.5f);
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta        = new Vector2(220f * fillAmount, 0f);
        Image fill = fillObj.AddComponent<Image>();
        fill.color         = new Color(0.1f, 0.65f, 1f, 1f);
        fill.raycastTarget = false;
    }

    // ── BUTTONS ────────────────────────────────────────────────────────────────
    void CreateBackButton()
    {
        CreateNeonButton("BackButton", "<<  BACK",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            Vector2.zero, Vector2.zero, Back);
    }

    void CreateStartButton()
    {
        CreateNeonButton("StartButton", "START  >>",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            Vector2.zero, Vector2.zero, StartGame);
    }

    void CreateNeonButton(
        string buttonName, string buttonText,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 size,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject buttonObj = new GameObject(buttonName);
        buttonObj.transform.SetParent(transform, false);

        RectTransform rect = buttonObj.AddComponent<RectTransform>();
        rect.anchorMin        = anchorMin;
        rect.anchorMax        = anchorMax;
        rect.pivot            = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta        = size;

        Image bg = buttonObj.AddComponent<Image>();
        bg.color         = normalColor;
        bg.raycastTarget = true;

        Outline outline = buttonObj.AddComponent<Outline>();
        outline.effectColor    = borderColor;
        outline.effectDistance = new Vector2(3f, 3f);

        Button button = buttonObj.AddComponent<Button>();
        button.targetGraphic = bg;
        button.onClick.AddListener(onClick);

        ColorBlock colors       = button.colors;
        colors.normalColor      = normalColor;
        colors.highlightedColor = hoverColor;
        colors.pressedColor     = new Color(0f, 0.45f, 0.75f, 1f);
        colors.selectedColor    = hoverColor;
        colors.disabledColor    = new Color(0.1f, 0.1f, 0.1f, 0.4f);
        colors.colorMultiplier  = 1f;
        colors.fadeDuration     = 0.12f;
        button.colors           = colors;

        GameObject glowObj = new GameObject("Glow");
        glowObj.transform.SetParent(buttonObj.transform, false);
        RectTransform glowRect = glowObj.AddComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.offsetMin = new Vector2(-5f, -5f);
        glowRect.offsetMax = new Vector2( 5f,  5f);
        Image glow = glowObj.AddComponent<Image>();
        glow.color         = new Color(0.05f, 0.55f, 1f, 0.18f);
        glow.raycastTarget = false;
        glowObj.transform.SetAsFirstSibling();

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        text.text             = buttonText;
        text.color            = textColor;
        text.fontStyle        = FontStyles.Bold;
        text.alignment        = TextAlignmentOptions.Center;
        text.characterSpacing = 8;
        text.raycastTarget    = false;
        Outline textOutline = textObj.AddComponent<Outline>();
        textOutline.effectColor    = new Color(0.1f, 0.7f, 1f, 0.8f);
        textOutline.effectDistance = new Vector2(1.5f, 1.5f);
    }

    public void StartGame()
    {
        Debug.Log("START clicked - entering gameplay");
        ResumeGameplay();

        if (GameObject.Find(gameplayObjectName) != null)
        {
            gameObject.SetActive(false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(startSceneName))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(startSceneName);
        }
    }

    public void Back()
    {
        Debug.Log("BACK clicked");
    }
}
