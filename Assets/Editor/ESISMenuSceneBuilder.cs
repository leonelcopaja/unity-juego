using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ESISMenuSceneBuilder
{
    private const string MenuScenePath = "Assets/Scenes/MenuPrincipal.unity";
    private const string BackgroundPath = "Assets/Images/esis_pabellon_noche.png";
    private const string TMPFontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    private const string TitleFontSourcePath = "Assets/Fonts/InkFree.ttf";
    private const string TitleTMPFontAssetPath = "Assets/Fonts/InkFree Horror SDF.asset";
    private static TMP_FontAsset menuFont;
    private static TMP_FontAsset titleFont;

    [MenuItem("ESIS Horror/Crear menú principal")]
    public static void BuildMenuScene()
    {
        AssetDatabase.Refresh();
        ConfigureBackgroundImport();

        menuFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TMPFontAssetPath);
        if (menuFont == null)
        {
            ImportTMPResources();
            return;
        }

        titleFont = LoadOrCreateTitleFont();

        Sprite backgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        if (backgroundSprite == null)
        {
            Debug.LogError("No se encontró la imagen nocturna del pabellón: " + BackgroundPath);
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildCanvas(backgroundSprite);
        CreateEventSystem();
        CreateMenuCamera();
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SaveBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Menú nocturno creado en " + MenuScenePath);
    }

    private static void ConfigureBackgroundImport()
    {
        TextureImporter importer = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
        if (importer == null)
            return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }

        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }

        if (importer.filterMode != FilterMode.Bilinear)
        {
            importer.filterMode = FilterMode.Bilinear;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();
    }

    private static TMP_FontAsset LoadOrCreateTitleFont()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleTMPFontAssetPath);
        if (existing != null)
            return existing;

        Font source = AssetDatabase.LoadAssetAtPath<Font>(TitleFontSourcePath);
        if (source == null)
        {
            Debug.LogWarning("No se encontró la fuente Ink Free para el título; se usará la fuente habitual.");
            return menuFont;
        }

        FontEngine.InitializeFontEngine();
        TMP_FontAsset generated = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (generated == null)
        {
            Debug.LogWarning("No se pudo crear la fuente SDF de Ink Free; se usará la fuente habitual.");
            return menuFont;
        }

        generated.name = "InkFree Horror SDF";
        AssetDatabase.CreateAsset(generated, TitleTMPFontAssetPath);
        foreach (Texture2D atlas in generated.atlasTextures)
        {
            if (atlas != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(atlas)))
                AssetDatabase.AddObjectToAsset(atlas, generated);
        }
        if (generated.material != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(generated.material)))
            AssetDatabase.AddObjectToAsset(generated.material, generated);

        EditorUtility.SetDirty(generated);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleTMPFontAssetPath);
    }

    private static void ImportTMPResources()
    {
        UnityEditor.PackageManager.PackageInfo uiPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
        if (uiPackage == null)
        {
            Debug.LogError("No se encontró el paquete Unity UI para preparar TextMesh Pro.");
            return;
        }

        string packagePath = Path.Combine(uiPackage.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
        if (!File.Exists(packagePath))
        {
            Debug.LogError("No se encontró el paquete de recursos esenciales de TextMesh Pro: " + packagePath);
            return;
        }

        AssetDatabase.importPackageCompleted -= OnTMPResourcesImported;
        AssetDatabase.importPackageFailed -= OnTMPResourcesFailed;
        AssetDatabase.importPackageCompleted += OnTMPResourcesImported;
        AssetDatabase.importPackageFailed += OnTMPResourcesFailed;
        UnityEditor.AssetPackage.Package.Import(packagePath, false);
        Debug.Log("Preparando recursos de TextMesh Pro para que el texto quede nítido.");
    }

    private static void OnTMPResourcesImported(string packageName)
    {
        if (!packageName.Contains("TMP Essential Resources"))
            return;

        AssetDatabase.importPackageCompleted -= OnTMPResourcesImported;
        AssetDatabase.importPackageFailed -= OnTMPResourcesFailed;
        EditorApplication.delayCall += BuildMenuScene;
    }

    private static void OnTMPResourcesFailed(string packageName, string error)
    {
        if (!packageName.Contains("TMP Essential Resources"))
            return;

        AssetDatabase.importPackageCompleted -= OnTMPResourcesImported;
        AssetDatabase.importPackageFailed -= OnTMPResourcesFailed;
        Debug.LogError("No se pudieron importar los recursos de TextMesh Pro: " + error);
    }

    private static void BuildCanvas(Sprite backgroundSprite)
    {
        GameObject canvasObject = new GameObject("Canvas - Menú", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;
        canvas.pixelPerfect = true;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        Image background = CreateImage("Foto nocturna del pabellón", canvasObject.transform, backgroundSprite, Color.white);
        Stretch(background.rectTransform);
        AspectRatioFitter aspect = background.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        aspect.aspectRatio = backgroundSprite.rect.width / backgroundSprite.rect.height;

        Image nightTint = CreateImage("Tinte de noche", canvasObject.transform, null, new Color(0.01f, 0.015f, 0.025f, 0.16f));
        Stretch(nightTint.rectTransform);

        Image leftShade = CreateImage("Sombra para el menú", canvasObject.transform, null, new Color(0.015f, 0.012f, 0.016f, 0.42f));
        RectTransform shadeRect = leftShade.rectTransform;
        shadeRect.anchorMin = new Vector2(0, 0);
        shadeRect.anchorMax = new Vector2(0.51f, 1);
        shadeRect.offsetMin = Vector2.zero;
        shadeRect.offsetMax = Vector2.zero;

        Image accent = CreateImage("Acento rojo oscuro", canvasObject.transform, null, new Color(0.66f, 0.22f, 0.16f, 0.96f));
        SetAnchored(accent.rectTransform, new Vector2(0.055f, 0.5f), Vector2.zero, new Vector2(5, 460));

        TextMeshProUGUI title = CreateText("Título del juego", canvasObject.transform,
            "<color=#F0E5D2>FIVE NIGHTS</color>\n<color=#B9584A>TO PASS</color>",
            92, new Color32(238, 228, 211, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft,
            new Vector2(0.075f, 0.79f), Vector2.zero, new Vector2(800, 230));
        title.font = titleFont != null ? titleFont : menuFont;
        title.characterSpacing = 2.2f;
        title.lineSpacing = -4f;
        title.outlineColor = new Color32(61, 18, 15, 255);
        title.outlineWidth = 0.26f;
        Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0.58f, 0.12f, 0.09f, 0.82f);
        titleShadow.effectDistance = new Vector2(5, -5);

        Button newGame = CreateButton("Botón Nueva partida", "NUEVA PARTIDA", canvasObject.transform, new Vector2(0.075f, 0.5f), new Vector2(0, -95));
        Button options = CreateButton("Botón Opciones", "OPCIONES", canvasObject.transform, new Vector2(0.075f, 0.5f), new Vector2(0, -178));
        Button credits = CreateButton("Botón Créditos", "CRÉDITOS", canvasObject.transform, new Vector2(0.075f, 0.5f), new Vector2(0, -261));
        Button quit = CreateButton("Botón Salir", "SALIR", canvasObject.transform, new Vector2(0.075f, 0.5f), new Vector2(0, -344));

        GameObject optionsPanel = CreatePanel("Panel de opciones", canvasObject.transform, new Vector2(680, 500));
        optionsPanel.SetActive(false);
        CreateText("Título opciones", optionsPanel.transform, "OPCIONES", 42, new Color32(238, 228, 211, 255), FontStyles.Bold, TextAlignmentOptions.Midline,
            new Vector2(0.5f, 0.83f), Vector2.zero, new Vector2(540, 70));
        CreateText("Etiqueta volumen", optionsPanel.transform, "VOLUMEN", 21, new Color(0.86f, 0.48f, 0.34f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft,
            new Vector2(0.17f, 0.62f), Vector2.zero, new Vector2(420, 38));
        Slider volumeSlider = CreateSlider(optionsPanel.transform);
        CreateText("Etiqueta pantalla completa", optionsPanel.transform, "PANTALLA COMPLETA", 19, new Color32(228, 222, 214, 255), FontStyles.Normal, TextAlignmentOptions.MidlineLeft,
            new Vector2(0.17f, 0.40f), Vector2.zero, new Vector2(330, 42));
        Toggle fullscreen = CreateToggle(optionsPanel.transform);
        Button optionsBack = CreateButton("Botón Volver opciones", "VOLVER", optionsPanel.transform, new Vector2(0.5f, 0.18f), new Vector2(-150, 0), new Vector2(300, 54));

        GameObject creditsPanel = CreatePanel("Panel de créditos", canvasObject.transform, new Vector2(680, 500));
        creditsPanel.SetActive(false);
        CreateText("Título créditos", creditsPanel.transform, "CRÉDITOS", 42, new Color32(238, 228, 211, 255), FontStyles.Bold, TextAlignmentOptions.Midline,
            new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(540, 70));
        CreateText("Texto créditos", creditsPanel.transform,
            "Una experiencia de terror ambientada en el nuevo pabellón de ESIS.\n\nUNJBG · Tacna, Perú\n\nProyecto estudiantil creado en Unity.",
            21, new Color32(220, 220, 218, 255), FontStyles.Normal, TextAlignmentOptions.Midline,
            new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(530, 190));
        Button creditsBack = CreateButton("Botón Volver créditos", "VOLVER", creditsPanel.transform, new Vector2(0.5f, 0.16f), new Vector2(-150, 0), new Vector2(300, 54));

        GameObject controllerObject = new GameObject("Controlador del menú", typeof(MainMenuController));
        MainMenuController controller = controllerObject.GetComponent<MainMenuController>();
        controller.optionsPanel = optionsPanel;
        controller.creditsPanel = creditsPanel;
        controller.newGameButton = newGame;
        controller.optionsButton = options;
        controller.creditsButton = credits;
        controller.quitButton = quit;
        controller.optionsBackButton = optionsBack;
        controller.creditsBackButton = creditsBack;
        controller.volumeSlider = volumeSlider;
        controller.fullscreenToggle = fullscreen;
        controller.gameplaySceneName = "SampleScene";
    }

    private static void CreateEventSystem()
    {
        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule module = eventSystemObject.GetComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    private static void CreateMenuCamera()
    {
        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.01f, 0.015f, 0.025f, 1f);
        camera.fieldOfView = 60f;
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
    }

    private static void SaveBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true)
        };
    }

    private static GameObject CreatePanel(string name, Transform parent, Vector2 size)
    {
        Image image = CreateImage(name, parent, null, new Color(0.025f, 0.022f, 0.028f, 0.97f));
        image.raycastTarget = true;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.72f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        Outline outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.60f, 0.22f, 0.17f, 0.78f);
        outline.effectDistance = new Vector2(2, -2);
        return image.gameObject;
    }

    private static Button CreateButton(string name, string label, Transform parent, Vector2 anchor, Vector2 position, Vector2? customSize = null)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = customSize ?? new Vector2(470, 68);

        Image image = go.GetComponent<Image>();
        image.color = Color.white;
        Outline border = go.AddComponent<Outline>();
        border.effectColor = new Color(0.62f, 0.27f, 0.20f, 0.62f);
        border.effectDistance = new Vector2(1, -1);

        RectTransform accentRect = CreateRect("Acento izquierdo", go.transform);
        accentRect.anchorMin = new Vector2(0, 0.18f);
        accentRect.anchorMax = new Vector2(0, 0.82f);
        accentRect.pivot = new Vector2(0, 0.5f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(5, 0);
        Image accentImage = accentRect.gameObject.AddComponent<Image>();
        accentImage.color = new Color(0.68f, 0.23f, 0.17f, 0.92f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.035f, 0.028f, 0.033f, 0.86f);
        colors.highlightedColor = new Color(0.37f, 0.11f, 0.085f, 0.96f);
        colors.pressedColor = new Color(0.62f, 0.20f, 0.13f, 1f);
        colors.selectedColor = new Color(0.24f, 0.075f, 0.065f, 0.94f);
        colors.fadeDuration = 0.16f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.Automatic };

        TextMeshProUGUI text = CreateText("Texto", go.transform, label, 25, new Color32(238, 229, 216, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft,
            new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(rect.sizeDelta.x - 52, rect.sizeDelta.y));
        text.characterSpacing = 2.2f;
        text.outlineColor = new Color32(38, 14, 13, 255);
        text.outlineWidth = 0.08f;
        text.rectTransform.pivot = new Vector2(0, 0.5f);
        return button;
    }

    private static Slider CreateSlider(Transform parent)
    {
        GameObject go = new GameObject("Control de volumen", typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.53f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(430, 26);

        Image track = go.AddComponent<Image>();
        track.color = new Color(0.15f, 0.12f, 0.13f, 1f);
        RectTransform fillArea = CreateRect("Fill Area", go.transform);
        fillArea.anchorMin = new Vector2(0, 0.2f);
        fillArea.anchorMax = new Vector2(1, 0.8f);
        fillArea.offsetMin = new Vector2(6, 0);
        fillArea.offsetMax = new Vector2(-6, 0);
        RectTransform fill = CreateRect("Fill", fillArea);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0.75f, 1);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = new Color(0.78f, 0.30f, 0.20f, 1f);

        RectTransform handleArea = CreateRect("Handle Slide Area", go.transform);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(10, 0);
        handleArea.offsetMax = new Vector2(-10, 0);
        RectTransform handle = CreateRect("Handle", handleArea);
        handle.anchorMin = new Vector2(0.75f, 0);
        handle.anchorMax = new Vector2(0.75f, 1);
        handle.sizeDelta = new Vector2(22, 22);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(0.92f, 0.78f, 0.65f, 1f);

        Slider slider = go.GetComponent<Slider>();
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 0.75f;
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        return slider;
    }

    private static Toggle CreateToggle(Transform parent)
    {
        GameObject go = new GameObject("Control pantalla completa", typeof(RectTransform), typeof(Toggle));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.77f, 0.40f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(36, 36);
        Image background = go.AddComponent<Image>();
        background.color = new Color(0.15f, 0.12f, 0.13f, 1f);
        Image check = CreateImage("Marca", go.transform, null, new Color(0.78f, 0.30f, 0.20f, 1f));
        check.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
        check.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
        check.rectTransform.offsetMin = check.rectTransform.offsetMax = Vector2.zero;
        Toggle toggle = go.GetComponent<Toggle>();
        toggle.targetGraphic = background;
        toggle.graphic = check;
        toggle.isOn = false;
        return toggle;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string value, int fontSize, Color color, FontStyles style,
        TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = alignment == TextAlignmentOptions.Midline ? new Vector2(0.5f, 0.5f) : new Vector2(0, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = menuFont;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void SetAnchored(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}




