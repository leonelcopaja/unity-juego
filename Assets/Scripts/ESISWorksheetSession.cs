using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ESISWorksheetSession : MonoBehaviour
{
    private const string QuestionBankResource = "ESIS/ESISQuestionBank";
    private const int QuestionsPerSubject = 2;
    private const int QuestionCount = 8;
    private const int PassingScore = 6;

    private static readonly string[] FloorWords = { "PRIMERO", "SEGUNDO", "TERCERO" };
    private static readonly string[] LabWords = { "PRIMERO", "SEGUNDO" };
    private static readonly string[] RowWords = { "DELANTE", "MITAD", "ATRAS" };
    private static readonly string[] ColumnWords = { "DERECHA", "IZQUIERDA", "MEDIO" };

    private readonly HashSet<string> triggeredTimedEvents = new HashSet<string>();
    private readonly HashSet<ESISKeyReward> requestedRewards = new HashSet<ESISKeyReward>();
    private List<ESISExamQuestion> examQuestions = new List<ESISExamQuestion>();
    private ESISAnswerOption[] selectedAnswers = Array.Empty<ESISAnswerOption>();
    private bool[] solvedIps = Array.Empty<bool>();
    private bool[] solvedCiphers = Array.Empty<bool>();
    private string[] cipherTargets = Array.Empty<string>();
    private ESISPCConsoleEndpoint[] consoleTargets = Array.Empty<ESISPCConsoleEndpoint>();
    private bool examPassed;

    public int ExamFloor { get; private set; }
    public int RedQuestionNumber { get; private set; }
    public bool IsInitialized { get; private set; }
    public bool IsExamPassed => examPassed;
    public bool AreBothCiphersSolved => solvedCiphers.Length == 2 && solvedCiphers[0] && solvedCiphers[1];
    public bool CanUsePCConsoles => IsInitialized && examPassed && AreBothCiphersSolved;
    public IReadOnlyList<ESISExamQuestion> ExamQuestions => examQuestions;
    public IReadOnlyList<ESISPCConsoleEndpoint> ConsoleTargets => consoleTargets;

    public bool BeginNewRun(int examFloor, int randomSeed)
    {
        return BeginNewRun(examFloor, randomSeed, null);
    }

    public bool BeginNewRun(
        int examFloor,
        int randomSeed,
        IReadOnlyList<ESISPCConsoleEndpoint> availableConsoleTargets)
    {
        IsInitialized = false;
        examPassed = false;
        consoleTargets = Array.Empty<ESISPCConsoleEndpoint>();
        if (examFloor < 1 || examFloor > 3)
        {
            Debug.LogError($"ESIS: piso de examen inválido ({examFloor}); debe estar entre 1 y 3.", this);
            return false;
        }

        ESISQuestionBank questionBank = Resources.Load<ESISQuestionBank>(QuestionBankResource);
        if (questionBank == null)
        {
            Debug.LogError($"ESIS: no se encontró el balotario Resources/{QuestionBankResource}.asset.", this);
            return false;
        }

        var random = new System.Random(randomSeed);
        var selected = new List<ESISExamQuestion>(QuestionCount);
        foreach (ESISQuestionSubject subject in Enum.GetValues(typeof(ESISQuestionSubject)))
        {
            List<ESISExamQuestion> approved = questionBank.GetApproved(subject);
            if (approved.Count < QuestionsPerSubject)
            {
                Debug.LogError(
                    $"ESIS: el balotario necesita {QuestionsPerSubject} preguntas aprobadas de {subject}; encontró {approved.Count}.",
                    questionBank);
                return false;
            }

            Shuffle(approved, random);
            selected.AddRange(approved.Take(QuestionsPerSubject));
        }

        Shuffle(selected, random);
        if (selected.Count != QuestionCount)
        {
            Debug.LogError($"ESIS: el examen requiere exactamente {QuestionCount} preguntas aprobadas.", questionBank);
            return false;
        }

        var eligibleRedNumbers = Enumerable.Range(1, QuestionCount)
            .Where(number => number != examFloor)
            .ToArray();
        if (eligibleRedNumbers.Length == 0)
        {
            Debug.LogError("ESIS: no hay número válido para la pregunta roja distinto del piso.", this);
            return false;
        }

        ESISPCConsoleEndpoint[] selectedConsoleTargets =
            SelectConsoleTargets(availableConsoleTargets, random);
        if (availableConsoleTargets != null && selectedConsoleTargets.Length != 2)
        {
            Debug.LogError(
                "ESIS: se necesitan dos puestos válidos con ubicaciones distintas en laboratorios para generar las pistas cifradas.",
                this);
            return false;
        }

        ExamFloor = examFloor;
        RedQuestionNumber = eligibleRedNumbers[random.Next(eligibleRedNumbers.Length)];
        examQuestions = selected;
        selectedAnswers = new ESISAnswerOption[QuestionCount];
        solvedIps = new bool[2];
        solvedCiphers = new bool[2];
        consoleTargets = selectedConsoleTargets;
        cipherTargets = consoleTargets.Length == 2
            ? new[] { consoleTargets[0].CipherLocation, consoleTargets[1].CipherLocation }
            : BuildCipherTargets(random);
        for (int i = 0; i < consoleTargets.Length; i++)
            consoleTargets[i].BeginRun(i, i == 0 ? ExamFloor : RedQuestionNumber);
        triggeredTimedEvents.Clear();
        requestedRewards.Clear();
        IsInitialized = true;
        return true;
    }

    public int GetIpTarget(int addressIndex)
    {
        if (!IsInitialized || addressIndex < 0 || addressIndex >= solvedIps.Length)
            throw new ArgumentOutOfRangeException(nameof(addressIndex));
        return addressIndex == 0 ? ExamFloor : RedQuestionNumber;
    }

    public bool IsIpSolved(int addressIndex)
    {
        return addressIndex >= 0 && addressIndex < solvedIps.Length && solvedIps[addressIndex];
    }

    public bool ValidateIp(int addressIndex, string lastOctet)
    {
        if (!IsInitialized || addressIndex < 0 || addressIndex >= solvedIps.Length)
            return false;
        if (!int.TryParse(lastOctet, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            return false;
        if (value != GetIpTarget(addressIndex))
            return false;
        solvedIps[addressIndex] = true;
        return true;
    }

    public ESISAnswerOption GetSelectedAnswer(int questionIndex)
    {
        if (questionIndex < 0 || questionIndex >= selectedAnswers.Length)
            return ESISAnswerOption.None;
        return selectedAnswers[questionIndex];
    }

    public bool SetAnswer(int questionIndex, ESISAnswerOption answer)
    {
        if (!IsInitialized || questionIndex < 0 || questionIndex >= selectedAnswers.Length ||
            answer == ESISAnswerOption.None)
            return false;
        selectedAnswers[questionIndex] = answer;
        return true;
    }

    public bool TrySubmitExam(out int score, out bool passed)
    {
        score = 0;
        passed = false;
        if (!IsInitialized || selectedAnswers.Any(answer => answer == ESISAnswerOption.None))
            return false;

        for (int i = 0; i < QuestionCount; i++)
            if (selectedAnswers[i] == examQuestions[i].correctAnswer)
                score++;

        passed = score >= PassingScore;
        examPassed |= passed;
        return true;
    }

    public bool IsCipherSolved(int cipherIndex)
    {
        return cipherIndex >= 0 && cipherIndex < solvedCiphers.Length && solvedCiphers[cipherIndex];
    }

    public string GetCipherTarget(int cipherIndex)
    {
        if (!IsInitialized || cipherIndex < 0 || cipherIndex >= cipherTargets.Length)
            throw new ArgumentOutOfRangeException(nameof(cipherIndex));
        return cipherTargets[cipherIndex];
    }

    public bool ValidateCipher(int cipherIndex, string answer)
    {
        if (!IsInitialized || cipherIndex < 0 || cipherIndex >= cipherTargets.Length)
            return false;
        if (!string.Equals(
                NormalizePlainText(answer),
                NormalizePlainText(cipherTargets[cipherIndex]),
                StringComparison.Ordinal))
            return false;

        solvedCiphers[cipherIndex] = true;
        return true;
    }

    public bool TryMarkTimedEventTriggered(ESISWorldSheetKind kind, int sequence)
    {
        return triggeredTimedEvents.Add($"{(int)kind}:{sequence}");
    }

    public bool TryRequestReward(ESISKeyReward reward)
    {
        return requestedRewards.Add(reward);
    }

    public static string NormalizePlainText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string decomposed = value.Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(decomposed.Length);
        bool pendingSpace = false;

        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(character))
            {
                if (pendingSpace && result.Length > 0)
                    result.Append(' ');
                result.Append(char.ToUpperInvariant(character));
                pendingSpace = false;
            }
            else pendingSpace = true;
        }

        return result.ToString();
    }

    private static string[] BuildCipherTargets(System.Random random)
    {
        var targets = new List<string>(FloorWords.Length * LabWords.Length * RowWords.Length * ColumnWords.Length);
        foreach (string floor in FloorWords)
        foreach (string lab in LabWords)
        foreach (string row in RowWords)
        foreach (string column in ColumnWords)
            targets.Add($"{floor}, {lab}, {row} {column}");

        Shuffle(targets, random);
        return targets.Take(2).ToArray();
    }

    private static ESISPCConsoleEndpoint[] SelectConsoleTargets(
        IReadOnlyList<ESISPCConsoleEndpoint> availableTargets,
        System.Random random)
    {
        if (availableTargets == null)
            return Array.Empty<ESISPCConsoleEndpoint>();

        var candidates = availableTargets
            .Where(target => target != null && target.Workstation != null)
            .ToList();
        Shuffle(candidates, random);

        var selected = new List<ESISPCConsoleEndpoint>(2);
        var locations = new HashSet<string>(StringComparer.Ordinal);
        foreach (ESISPCConsoleEndpoint candidate in candidates)
        {
            if (!locations.Add(candidate.CipherLocation))
                continue;
            selected.Add(candidate);
            if (selected.Count == 2)
                break;
        }
        return selected.ToArray();
    }

    private static void Shuffle<T>(IList<T> items, System.Random random)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
