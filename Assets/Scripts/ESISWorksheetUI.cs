using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ESISWorksheetUI : MonoBehaviour
{
    private static readonly Color Ink = new Color(.92f, .89f, .81f);
    private static readonly Color PanelColor = new Color(.075f, .078f, .079f, .98f);
    private static readonly Color ButtonColor = new Color(.23f, .24f, .23f, 1f);
    private static readonly Color SelectedColor = new Color(.55f, .40f, .20f, 1f);
    private static readonly Color RedQuestionColor = new Color(.36f, .075f, .075f, 1f);

    private RectTransform root;
    private RectTransform card;
    private RectTransform ipPanel;
    private RectTransform examPanel;
    private RectTransform cipherPanel;
    private TextMeshProUGUI headerTitle;
    private TMP_FontAsset bodyFont;
    private TMP_FontAsset cipherFont;
    private ESISWorksheetSession session;
    private Action closeAction;
    private Action<ESISKeyReward> rewardAction;
    private Action<ESISMinigameKind, int> errorAction;
    private Action<ESISMinigameKind, int> completeAction;

    private TMP_InputField floorIpInput;
    private TMP_InputField questionIpInput;
    private TextMeshProUGUI floorIpStatus;
    private TextMeshProUGUI questionIpStatus;
    private TextMeshProUGUI examResult;
    private RectTransform examContent;
    private Button submitExamButton;
    private TextMeshProUGUI cipherTitle;
    private TextMeshProUGUI cipherMessage;
    private TMP_InputField cipherInput;
    private TextMeshProUGUI cipherFeedback;
    private int activeCipherIndex;

    public bool IsVisible => root != null && root.gameObject.activeSelf;

    public void Initialize(
        RectTransform parent,
        TMP_FontAsset defaultFont,
        TMP_FontAsset masonicFont,
        ESISWorksheetSession worksheetSession,
        Action onClose,
        Action<ESISKeyReward> onRewardRequested,
        Action<ESISMinigameKind, int> onError,
        Action<ESISMinigameKind, int> onCompleted)
    {
        if (parent == null)
        {
            Debug.LogError("ESISWorksheetUI necesita el RectTransform de PanelLeerHoja.", this);
            return;
        }

        bodyFont = defaultFont != null ? defaultFont : TMP_Settings.defaultFontAsset;
        cipherFont = masonicFont;
        session = worksheetSession;
        closeAction = onClose;
        rewardAction = onRewardRequested;
        errorAction = onError;
        completeAction = onCompleted;
        if (root != null) return;
        BuildCanvasPanel(parent);
    }

    public void ShowIpPair()
    {
        if (!CanShow()) return;
        SetActivePanel(ipPanel);
        headerTitle.text = "HOJA DE DOS DIRECCIONES IP";
        floorIpInput.text = session.IsIpSolved(0) ? session.GetIpTarget(0).ToString() : string.Empty;
        questionIpInput.text = session.IsIpSolved(1) ? session.GetIpTarget(1).ToString() : string.Empty;
        floorIpInput.interactable = !session.IsIpSolved(0);
        questionIpInput.interactable = !session.IsIpSolved(1);
        floorIpStatus.text = session.IsIpSolved(0) ? "Correcta" : "";
        questionIpStatus.text = session.IsIpSolved(1) ? "Correcta" : "";
    }

    public void ShowExam()
    {
        if (!CanShow()) return;
        SetActivePanel(examPanel);
        headerTitle.text = "EXAMEN DE SELECCION MULTIPLE";
        RebuildExamQuestions();
        examResult.text = "";
    }

    public void ShowCipher(int cipherIndex)
    {
        if (!CanShow()) return;
        activeCipherIndex = cipherIndex;
        SetActivePanel(cipherPanel);
        headerTitle.text = "MENSAJE CIFRADO";
        cipherTitle.text = cipherIndex == 0 ? "PRIMER MENSAJE CIFRADO" : "SEGUNDO MENSAJE CIFRADO";
        cipherMessage.text = session.GetCipherTarget(cipherIndex);
        cipherMessage.font = cipherFont != null ? cipherFont : bodyFont;
        cipherInput.text = "";
        cipherInput.interactable = !session.IsCipherSolved(cipherIndex);
        cipherFeedback.text = session.IsCipherSolved(cipherIndex) ? "Mensaje validado." : "";
    }

    public void Hide()
    {
        if (root != null)
            root.gameObject.SetActive(false);
    }

    private bool CanShow()
    {
        if (root != null && session != null && session.IsInitialized)
            return true;
        Debug.LogError("ESISWorksheetUI no se inicializó con una sesión válida.", this);
        return false;
    }

    private void BuildCanvasPanel(RectTransform parent)
    {
        root = CreateImage(parent, "PanelHojaInteractiva", new Color(.015f, .018f, .02f, .96f));
        Stretch(root);
        root.SetAsLastSibling();

        card = CreateImage(root, "MarcoHoja", PanelColor);
        SetAnchors(card, new Vector2(.06f, .055f), new Vector2(.94f, .945f), new Vector2(.5f, .5f));

        headerTitle = CreateText(card, "TituloHoja", "", bodyFont, 25f, TextAlignmentOptions.Center);
        SetAnchors(headerTitle.rectTransform,
            new Vector2(.08f, .88f), new Vector2(.84f, .99f), new Vector2(.5f, .5f));
        headerTitle.color = Ink;

        Button close = CreateButton(card, "CerrarHoja", "CERRAR", bodyFont, closeAction);
        SetAnchors(close.GetComponent<RectTransform>(),
            new Vector2(.85f, .91f), new Vector2(.97f, .98f), new Vector2(.5f, .5f));

        ipPanel = CreatePanel("PanelIPs");
        BuildIpPanel();
        examPanel = CreatePanel("PanelExamen");
        BuildExamPanel();
        cipherPanel = CreatePanel("PanelCifrado");
        BuildCipherPanel();

        root.gameObject.SetActive(false);
    }

    private RectTransform CreatePanel(string name)
    {
        RectTransform panel = CreateRect(card, name);
        SetAnchors(panel, new Vector2(.035f, .035f), new Vector2(.965f, .87f), new Vector2(.5f, .5f));
        panel.gameObject.SetActive(false);
        return panel;
    }

    private void BuildIpPanel()
    {
        TextMeshProUGUI description = CreateText(
            ipPanel, "InstruccionesIP", "Completa el último número de cada dirección.", bodyFont, 18f,
            TextAlignmentOptions.Center);
        SetAnchors(description.rectTransform, new Vector2(.06f, .78f), new Vector2(.94f, .9f), new Vector2(.5f, .5f));

        TextMeshProUGUI floorLabel = CreateText(
            ipPanel, "EtiquetaIPExamen", "IP del piso del examen", bodyFont, 17f, TextAlignmentOptions.Left);
        SetAnchors(floorLabel.rectTransform, new Vector2(.08f, .62f), new Vector2(.49f, .71f), new Vector2(.5f, .5f));

        TextMeshProUGUI questionLabel = CreateText(
            ipPanel, "EtiquetaIPPregunta", "IP de la pregunta roja", bodyFont, 17f, TextAlignmentOptions.Left);
        SetAnchors(questionLabel.rectTransform, new Vector2(.08f, .32f), new Vector2(.49f, .41f), new Vector2(.5f, .5f));

        CreateIpRow(ipPanel, .49f, out floorIpInput, out floorIpStatus, 0);
        CreateIpRow(ipPanel, .19f, out questionIpInput, out questionIpStatus, 1);
    }

    private void CreateIpRow(
        RectTransform parent,
        float anchorY,
        out TMP_InputField input,
        out TextMeshProUGUI status,
        int index)
    {
        TextMeshProUGUI prefix = CreateText(
            parent, "PrefijoIP" + index, "192.168.0.", bodyFont, 19f, TextAlignmentOptions.Right);
        SetAnchors(prefix.rectTransform,
            new Vector2(.14f, anchorY), new Vector2(.35f, anchorY + .1f), new Vector2(.5f, .5f));

        input = CreateInputField(parent, "OctetoIP" + index, "0", bodyFont);
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit = 3;
        SetAnchors(input.GetComponent<RectTransform>(),
            new Vector2(.37f, anchorY), new Vector2(.49f, anchorY + .1f), new Vector2(.5f, .5f));

        Button validate = CreateButton(parent, "ValidarIP" + index, "VALIDAR", bodyFont,
            () => ValidateIp(index));
        SetAnchors(validate.GetComponent<RectTransform>(),
            new Vector2(.54f, anchorY), new Vector2(.69f, anchorY + .1f), new Vector2(.5f, .5f));

        status = CreateText(parent, "EstadoIP" + index, "", bodyFont, 15f, TextAlignmentOptions.Left);
        SetAnchors(status.rectTransform,
            new Vector2(.72f, anchorY), new Vector2(.95f, anchorY + .1f), new Vector2(.5f, .5f));
        status.color = new Color(.72f, .82f, .64f);
    }

    private void BuildExamPanel()
    {
        examResult = CreateText(examPanel, "ResultadoExamen", "", bodyFont, 15f, TextAlignmentOptions.Left);
        SetAnchors(examResult.rectTransform,
            new Vector2(.04f, .005f), new Vector2(.62f, .11f), new Vector2(.5f, .5f));

        submitExamButton = CreateButton(examPanel, "EnviarExamen", "ENTREGAR EXAMEN", bodyFont, SubmitExam);
        SetAnchors(submitExamButton.GetComponent<RectTransform>(),
            new Vector2(.66f, .005f), new Vector2(.96f, .11f), new Vector2(.5f, .5f));

        ScrollRect scroll = CreateScrollRect(examPanel, "PreguntasExamen", out examContent);
        SetAnchors(scroll.GetComponent<RectTransform>(),
            new Vector2(.025f, .14f), new Vector2(.975f, .98f), new Vector2(.5f, .5f));
    }

    private void BuildCipherPanel()
    {
        cipherTitle = CreateText(cipherPanel, "TituloCifrado", "", bodyFont, 19f, TextAlignmentOptions.Center);
        SetAnchors(cipherTitle.rectTransform,
            new Vector2(.08f, .77f), new Vector2(.92f, .9f), new Vector2(.5f, .5f));

        cipherMessage = CreateText(cipherPanel, "FrasePigpen", "", cipherFont != null ? cipherFont : bodyFont,
            32f, TextAlignmentOptions.Center);
        cipherMessage.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(cipherMessage.rectTransform,
            new Vector2(.1f, .47f), new Vector2(.9f, .75f), new Vector2(.5f, .5f));

        cipherInput = CreateInputField(cipherPanel, "RespuestaCifrado", "Escribe la frase descifrada", bodyFont);
        cipherInput.characterLimit = 100;
        SetAnchors(cipherInput.GetComponent<RectTransform>(),
            new Vector2(.17f, .31f), new Vector2(.83f, .41f), new Vector2(.5f, .5f));

        Button validate = CreateButton(cipherPanel, "ValidarCifrado", "VALIDAR MENSAJE", bodyFont, ValidateCipher);
        SetAnchors(validate.GetComponent<RectTransform>(),
            new Vector2(.34f, .16f), new Vector2(.66f, .27f), new Vector2(.5f, .5f));

        cipherFeedback = CreateText(cipherPanel, "EstadoCifrado", "", bodyFont, 16f, TextAlignmentOptions.Center);
        SetAnchors(cipherFeedback.rectTransform,
            new Vector2(.1f, .04f), new Vector2(.9f, .13f), new Vector2(.5f, .5f));
        cipherFeedback.color = new Color(.76f, .83f, .67f);
    }

    private void RebuildExamQuestions()
    {
        foreach (Transform child in examContent)
            Destroy(child.gameObject);

        IReadOnlyList<ESISExamQuestion> questions = session.ExamQuestions;
        for (int i = 0; i < questions.Count; i++)
            CreateQuestionRow(i, questions[i]);
    }

    private void CreateQuestionRow(int questionIndex, ESISExamQuestion question)
    {
        RectTransform row = CreateImage(examContent, "Pregunta_" + (questionIndex + 1),
            questionIndex + 1 == session.RedQuestionNumber
                ? RedQuestionColor
                : new Color(.13f, .14f, .14f, .98f));
        LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
        rowLayout.minHeight = 150f;
        rowLayout.preferredHeight = 150f;

        TextMeshProUGUI prompt = CreateText(
            row, "Enunciado", $"{questionIndex + 1}. {question.prompt}", bodyFont, 16f, TextAlignmentOptions.Left);
        prompt.color = questionIndex + 1 == session.RedQuestionNumber
            ? new Color(1f, .52f, .48f)
            : Ink;
        prompt.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(prompt.rectTransform,
            new Vector2(.02f, .43f), new Vector2(.98f, .98f), new Vector2(.5f, .5f));

        string[] options = { question.optionA, question.optionB, question.optionC };
        ESISAnswerOption[] optionIds = { ESISAnswerOption.A, ESISAnswerOption.B, ESISAnswerOption.C };
        Button[] buttons = new Button[3];
        for (int optionIndex = 0; optionIndex < options.Length; optionIndex++)
        {
            int capturedQuestion = questionIndex;
            int capturedOption = optionIndex;
            ESISAnswerOption capturedAnswer = optionIds[optionIndex];
            buttons[optionIndex] = CreateButton(
                row,
                "Opcion" + optionIds[optionIndex],
                optionIds[optionIndex] + ") " + options[optionIndex],
                bodyFont,
                () =>
                {
                    if (!session.SetAnswer(capturedQuestion, capturedAnswer))
                        return;
                    UpdateQuestionButtonColors(capturedQuestion, buttons);
                    if (capturedAnswer != session.ExamQuestions[capturedQuestion].correctAnswer)
                        errorAction?.Invoke(ESISMinigameKind.Exam, 0);
                });
            float left = .02f + optionIndex * .326f;
            SetAnchors(buttons[optionIndex].GetComponent<RectTransform>(),
                new Vector2(left, .03f), new Vector2(left + .31f, .39f), new Vector2(.5f, .5f));
        }
        UpdateQuestionButtonColors(questionIndex, buttons);
    }

    private void UpdateQuestionButtonColors(int questionIndex, Button[] buttons)
    {
        ESISAnswerOption selected = session.GetSelectedAnswer(questionIndex);
        ESISAnswerOption[] choices = { ESISAnswerOption.A, ESISAnswerOption.B, ESISAnswerOption.C };
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].image.color = choices[i] == selected ? SelectedColor : ButtonColor;
    }

    private void ValidateIp(int addressIndex)
    {
        TMP_InputField input = addressIndex == 0 ? floorIpInput : questionIpInput;
        TextMeshProUGUI status = addressIndex == 0 ? floorIpStatus : questionIpStatus;
        if (session.ValidateIp(addressIndex, input.text))
        {
            status.text = "Correcta";
            input.text = session.GetIpTarget(addressIndex).ToString();
            input.interactable = false;
        }
        else status.text = "Revisa el último número";
    }

    private void SubmitExam()
    {
        if (!session.TrySubmitExam(out int score, out bool passed))
        {
            examResult.text = "Responde las ocho preguntas antes de entregar.";
            return;
        }

        examResult.text = passed
            ? $"Aprobado: {score}/8. Se solicitó la primera llave."
            : $"Resultado: {score}/8. Puedes revisar tus respuestas y volver a entregar.";
        if (passed)
        {
            completeAction?.Invoke(ESISMinigameKind.Exam, 0);
            rewardAction?.Invoke(ESISKeyReward.First);
        }
    }

    private void ValidateCipher()
    {
        if (session.ValidateCipher(activeCipherIndex, cipherInput.text))
        {
            cipherFeedback.text = "Mensaje validado. Se solicitó la segunda llave.";
            cipherInput.interactable = false;
            completeAction?.Invoke(ESISMinigameKind.Cipher, activeCipherIndex);
            rewardAction?.Invoke(ESISKeyReward.Second);
        }
        else
        {
            cipherFeedback.text = "La frase no coincide. Inténtalo otra vez.";
            errorAction?.Invoke(ESISMinigameKind.Cipher, activeCipherIndex);
        }
    }

    private void SetActivePanel(RectTransform active)
    {
        root.gameObject.SetActive(true);
        ipPanel.gameObject.SetActive(active == ipPanel);
        examPanel.gameObject.SetActive(active == examPanel);
        cipherPanel.gameObject.SetActive(active == cipherPanel);
        root.SetAsLastSibling();
    }

    private static RectTransform CreateRect(Transform parent, string name)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = parent.gameObject.layer;
        gameObject.transform.SetParent(parent, false);
        return gameObject.GetComponent<RectTransform>();
    }

    private static RectTransform CreateImage(Transform parent, string name, Color color)
    {
        RectTransform rect = CreateRect(parent, name);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return rect;
    }

    private static TextMeshProUGUI CreateText(
        Transform parent, string name, string value, TMP_FontAsset font, float size,
        TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(parent, name);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.color = Ink;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(
        Transform parent, string name, string label, TMP_FontAsset font, Action onClick)
    {
        RectTransform rect = CreateImage(parent, name, ButtonColor);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.onClick.AddListener(() => onClick?.Invoke());

        TextMeshProUGUI text = CreateText(
            rect, "Texto", label, font, 14f, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.margin = new Vector4(8f, 4f, 8f, 4f);
        return button;
    }

    private static TMP_InputField CreateInputField(
        Transform parent, string name, string placeholderText, TMP_FontAsset font)
    {
        RectTransform rect = CreateImage(parent, name, new Color(.18f, .18f, .17f, 1f));
        TMP_InputField input = rect.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = rect.GetComponent<Image>();
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = Ink;
        input.selectionColor = new Color(.55f, .40f, .20f, .45f);

        RectTransform viewport = CreateRect(rect, "Viewport");
        Stretch(viewport, 10f, 3f, -10f, -3f);

        TextMeshProUGUI value = CreateText(
            viewport, "Texto", "", font, 17f, TextAlignmentOptions.Left);
        Stretch(value.rectTransform);
        value.margin = new Vector4(2f, 2f, 2f, 2f);

        TextMeshProUGUI placeholder = CreateText(
            viewport, "Placeholder", placeholderText, font, 15f, TextAlignmentOptions.Left);
        Stretch(placeholder.rectTransform);
        placeholder.color = new Color(.63f, .62f, .58f, .75f);

        input.textViewport = viewport;
        input.textComponent = value;
        input.placeholder = placeholder;
        return input;
    }

    private static ScrollRect CreateScrollRect(
        Transform parent, string name, out RectTransform content)
    {
        RectTransform rect = CreateImage(parent, name, new Color(.055f, .058f, .058f, .9f));
        ScrollRect scroll = rect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        RectTransform viewport = CreateRect(rect, "Viewport");
        Stretch(viewport, 8f, 8f, -8f, -8f);
        viewport.gameObject.AddComponent<RectMask2D>();

        content = CreateRect(viewport, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 9f;
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        return scroll;
    }

    private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f,
        float right = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(right, top);
    }

    private static void SetAnchors(
        RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
