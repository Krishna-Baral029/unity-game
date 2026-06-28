using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Cycleselectionbuttons : MonoBehaviour
{
    public static bool IsLobbyActive { get; private set; }

    [Header("Scene Settings")]
    public string startSceneName = "GameScene";
    public string gameplayObjectName = "Player-Cycle";
    public GameObject previewCyclePrefab;

    private Color normalColor = new Color(0.02f, 0.08f, 0.13f, 0.78f);
    private Color hoverColor  = new Color(0.02f, 0.22f, 0.35f, 0.95f);
    private Color borderColor = new Color(0.15f, 0.75f, 1f, 1f);
    private Color textColor   = new Color(0.80f, 0.95f, 1f, 1f);

    private RectTransform   startRect;
    private TextMeshProUGUI startText;
    private RenderTexture   previewTexture;
    private GameObject      previewRenderRoot;
    private Transform       previewModel;
    private Camera          previewCamera;
    private Quaternion      previewBaseRotation;
    private const float CardWidth = 1500f;
    private const float CardHeight = 760f;
    private const float PreviewWidth = 1120f;
    private const float PreviewHeight = 520f;
    private const float PreviewAspect = PreviewWidth / PreviewHeight;
    private const float PreviewModelSize = 4.85f;
    private const float PreviewRotationDegreesPerSecond = 32f;

    void Start()
    {
        IsLobbyActive = true;
        UnlockLobbyCursor();
        ResumeGameplay();
        EnsureEventSystem();
        CreateStartButton();

        startRect = transform.Find("StartButton").GetComponent<RectTransform>();
        startText = startRect.GetComponentInChildren<TextMeshProUGUI>();

        UpdateButtonLayout();
        CreateStandardBikeCard();
    }

    void OnEnable()
    {
        IsLobbyActive = true;
        UnlockLobbyCursor();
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
        if (startRect != null)
            UpdateButtonLayout();
    }

    void Update()
    {
        if (previewModel == null) return;
        if (PreviewRotationDegreesPerSecond <= 0f) return;

        float yaw = Mathf.Repeat(Time.unscaledTime * PreviewRotationDegreesPerSecond, 360f);
        previewModel.localRotation = previewBaseRotation * Quaternion.Euler(0f, yaw, 0f);
    }

    void OnDestroy()
    {
        IsLobbyActive = false;

        if (previewTexture != null)
        {
            previewTexture.Release();
            Destroy(previewTexture);
        }

        if (previewRenderRoot != null)
        {
            Destroy(previewRenderRoot);
        }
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
        float startButtonWidth = Mathf.Clamp(cw * 0.22f,  330f, 450f);
        float sideMargin       = Mathf.Clamp(cw * 0.035f, 35f,  80f);
        float bottomMargin     = Mathf.Clamp(ch * 0.045f, 35f,  60f);

        startRect.anchorMin        = new Vector2(1f, 0f);
        startRect.anchorMax        = new Vector2(1f, 0f);
        startRect.pivot            = new Vector2(1f, 0f);
        startRect.sizeDelta        = new Vector2(startButtonWidth, buttonHeight);
        startRect.anchoredPosition = new Vector2(-sideMargin, bottomMargin);

        float fontSize = Mathf.Clamp(ch * 0.032f, 26f, 38f);
        startText.fontSize = fontSize;
    }

    // ── CORE HELPER ────────────────────────────────────────────────────────────
    // Replaces ALL uses of Outline component for cards/badges.
    // Renders: [0] full-size border image → [1] inset background image.
    // Result: a clean, perfectly rectangular border — no diagonal artifacts.
    void AddBorderAndBg(Transform parent, Color border, Color bg, float thickness)
    {
        GameObject bgObj = new GameObject("_Bg");
        bgObj.transform.SetParent(parent, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = bg;
        bgImg.raycastTarget = false;
        bgObj.transform.SetAsFirstSibling();

        AddBorderStrip(parent, "_BorderTop", border, Vector2.up, Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -thickness), Vector2.zero);
        AddBorderStrip(parent, "_BorderBottom", border, Vector2.zero, Vector2.right, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, thickness));
        AddBorderStrip(parent, "_BorderLeft", border, Vector2.zero, Vector2.up, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(thickness, 0f));
        AddBorderStrip(parent, "_BorderRight", border, Vector2.right, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-thickness, 0f), Vector2.zero);
    }

    void AddBorderStrip(Transform parent, string objectName, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject stripObj = new GameObject(objectName);
        stripObj.transform.SetParent(parent, false);

        RectTransform rect = stripObj.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        Image image = stripObj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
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
        cardRect.sizeDelta        = new Vector2(CardWidth, CardHeight);

        // ✅ FIX 1 — transparent bg + proper rectangular border (no Outline)
        AddBorderAndBg(
            cardObj.transform,
            border: new Color(0.12f, 0.58f, 0.78f, 0.75f),
            bg:     new Color(0.015f, 0.045f, 0.075f, 1f),
            thickness: 2f
        );

        CreateCardText(cardObj.transform, "STANDARD BIKE",
            new Vector2(60f, -70f), 42, TextAlignmentOptions.Left, textColor);

        CreateCardText(cardObj.transform, "A reliable classic.",
            new Vector2(60f, -128f), 24, TextAlignmentOptions.Left,
            new Color(0.45f, 0.85f, 1f, 1f));

        CreateFreeBadge(cardObj.transform);
        CreateBikePreview(cardObj.transform);

        CreateStatBar(cardObj.transform, "SPEED",    new Vector2(78f,   62f), 0.65f);
        CreateStatBar(cardObj.transform, "HANDLING", new Vector2(608f,  62f), 0.72f);
        CreateStatBar(cardObj.transform, "STYLE",    new Vector2(1138f, 62f), 0.55f);
    }

    // ── TEXT ───────────────────────────────────────────────────────────────────
    void CreateBikePreview(Transform parent)
    {
        GameObject source = FindPreviewCycleSource();
        if (source == null) return;

        Transform visual = previewCyclePrefab != null ? previewCyclePrefab.transform : source.transform.Find("Visual");
        GameObject sourceObject = visual != null ? visual.gameObject : source;

        GameObject previewObj = new GameObject("BikePreview");
        previewObj.transform.SetParent(parent, false);

        RectTransform rect = previewObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(12f, 48f);
        rect.sizeDelta = new Vector2(PreviewWidth, PreviewHeight);

        RawImage image = previewObj.AddComponent<RawImage>();
        image.color = Color.white;
        image.raycastTarget = false;

        previewTexture = new RenderTexture(1680, 780, 24, RenderTextureFormat.ARGB32);
        previewTexture.name = "CycleSelectionPreviewTexture";
        previewTexture.antiAliasing = 4;
        previewTexture.Create();
        image.texture = previewTexture;

        BuildPreviewScene(sourceObject);
    }

    GameObject FindPreviewCycleSource()
    {
        if (previewCyclePrefab != null) return previewCyclePrefab;

        GameObject activeCycle = GameObject.Find(gameplayObjectName);
        if (activeCycle != null) return activeCycle;

        GameObject[] loadedObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < loadedObjects.Length; i++)
        {
            GameObject candidate = loadedObjects[i];
            if (candidate == null || candidate.name != gameplayObjectName) continue;
            if (!candidate.scene.IsValid()) continue;

            return candidate;
        }

        return null;
    }

    void BuildPreviewScene(GameObject sourceObject)
    {
        previewRenderRoot = new GameObject("CycleSelectionPreviewRenderRoot");
        previewRenderRoot.transform.position = new Vector3(10000f, 10000f, 10000f);

        GameObject pivotObj = new GameObject("PreviewCyclePivot");
        pivotObj.transform.SetParent(previewRenderRoot.transform, false);
        pivotObj.transform.localPosition = Vector3.zero;
        previewModel = pivotObj.transform;

        Vector3 sourceWorldScale = sourceObject.transform.lossyScale;

        GameObject modelObject = Instantiate(sourceObject, pivotObj.transform);
        modelObject.name = "PreviewCycleModel";
        modelObject.SetActive(true);
        modelObject.transform.localPosition = Vector3.zero;
        modelObject.transform.localRotation = Quaternion.identity;
        modelObject.transform.localScale = sourceWorldScale;
        DisablePreviewRuntimeComponents(modelObject);

        FitPreviewModel(modelObject.transform, previewRenderRoot.transform.position, PreviewModelSize);
        previewBaseRotation = Quaternion.Euler(0f, 90f, 0f);
        previewModel.localRotation = previewBaseRotation;

        Vector3 lightTarget = previewRenderRoot.transform.position + new Vector3(0f, 0.35f, 0f);
        CreatePreviewSpotLight("PreviewKeyLight", new Vector3(-2.9f, 3.1f, -3.4f), lightTarget, 7f, 8f, 62f, Color.white);
        CreatePreviewPointLight("PreviewFillLight", new Vector3(2.7f, 1.8f, -2.5f), 3.2f, 5.5f, new Color(0.55f, 0.85f, 1f, 1f));
        CreatePreviewPointLight("PreviewRimLight", new Vector3(0.2f, 2.3f, 2.8f), 4.5f, 5.5f, new Color(0.35f, 0.7f, 1f, 1f));

        GameObject cameraObj = new GameObject("PreviewCamera");
        cameraObj.transform.SetParent(previewRenderRoot.transform, false);
        cameraObj.transform.position = previewRenderRoot.transform.position + new Vector3(0f, 0.35f, -6f);
        cameraObj.transform.LookAt(previewRenderRoot.transform.position + new Vector3(0f, 0.15f, 0f));

        previewCamera = cameraObj.AddComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        previewCamera.orthographic = true;
        previewCamera.aspect = PreviewAspect;
        previewCamera.orthographicSize = 1.82f;
        previewCamera.nearClipPlane = 0.1f;
        previewCamera.farClipPlane = 20f;
        previewCamera.targetTexture = previewTexture;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = true;
    }

    void CreatePreviewSpotLight(string lightName, Vector3 localPosition, Vector3 worldTarget, float intensity, float range, float spotAngle, Color color)
    {
        GameObject lightObj = new GameObject(lightName);
        lightObj.transform.SetParent(previewRenderRoot.transform, false);
        lightObj.transform.localPosition = localPosition;
        lightObj.transform.LookAt(worldTarget);

        Light previewLight = lightObj.AddComponent<Light>();
        previewLight.type = LightType.Spot;
        previewLight.intensity = intensity;
        previewLight.range = range;
        previewLight.spotAngle = spotAngle;
        previewLight.color = color;
        previewLight.shadows = LightShadows.Soft;
    }

    void CreatePreviewPointLight(string lightName, Vector3 localPosition, float intensity, float range, Color color)
    {
        GameObject lightObj = new GameObject(lightName);
        lightObj.transform.SetParent(previewRenderRoot.transform, false);
        lightObj.transform.localPosition = localPosition;

        Light previewLight = lightObj.AddComponent<Light>();
        previewLight.type = LightType.Point;
        previewLight.intensity = intensity;
        previewLight.range = range;
        previewLight.color = color;
        previewLight.shadows = LightShadows.None;
    }

    void DisablePreviewRuntimeComponents(GameObject modelObject)
    {
        foreach (Collider previewCollider in modelObject.GetComponentsInChildren<Collider>(true))
        {
            previewCollider.enabled = false;
        }

        foreach (Rigidbody previewBody in modelObject.GetComponentsInChildren<Rigidbody>(true))
        {
            Destroy(previewBody);
        }

        foreach (Camera childCamera in modelObject.GetComponentsInChildren<Camera>(true))
        {
            childCamera.enabled = false;
        }

        foreach (Light childLight in modelObject.GetComponentsInChildren<Light>(true))
        {
            childLight.enabled = false;
        }

        foreach (AudioListener audioListener in modelObject.GetComponentsInChildren<AudioListener>(true))
        {
            audioListener.enabled = false;
        }

        foreach (MonoBehaviour behaviour in modelObject.GetComponentsInChildren<MonoBehaviour>(true))
        {
            behaviour.enabled = false;
        }
    }

    void FitPreviewModel(Transform model, Vector3 targetCenter, float targetSize)
    {
        Bounds bounds;
        if (!TryGetRendererBounds(model, out bounds)) return;

        float largestSize = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (largestSize > 0.001f)
        {
            float scale = targetSize / largestSize;
            model.localScale *= scale;
        }

        if (!TryGetRendererBounds(model, out bounds)) return;
        model.position += targetCenter - bounds.center;
    }

    bool TryGetRendererBounds(Transform model, out Bounds bounds)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            bounds = new Bounds(model.position, Vector3.one);
            return false;
        }

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return true;
    }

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
        bgRect.sizeDelta        = new Vector2(280f, 8f);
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
        fillRect.sizeDelta        = new Vector2(280f * fillAmount, 0f);
        Image fill = fillObj.AddComponent<Image>();
        fill.color         = new Color(0.1f, 0.65f, 1f, 1f);
        fill.raycastTarget = false;
    }

    // ── BUTTONS ────────────────────────────────────────────────────────────────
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
        IsLobbyActive = false;
        ResumeGameplay();
        LockGameplayCursor();

        if (GameObject.Find(gameplayObjectName) != null)
        {
            gameObject.SetActive(false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(startSceneName))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(startSceneName);
            return;
        }

        gameObject.SetActive(false);
    }

    void LockGameplayCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void UnlockLobbyCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
