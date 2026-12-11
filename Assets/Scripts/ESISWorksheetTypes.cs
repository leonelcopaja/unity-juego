using System;
using UnityEngine;
using UnityEngine.Events;

public enum ESISWorldSheetKind
{
    RedClue,
    IpPair,
    Exam,
    CipherMessage
}

public enum ESISKeyReward
{
    First,
    Second,
    Third
}

public enum ESISMinigameKind
{
    Exam,
    Cipher,
    Console
}

public enum ESISQuestionSubject
{
    Database,
    Programming,
    Networks,
    SoftwareEngineering
}

public enum ESISQuestionApproval
{
    Draft,
    Approved,
    Discarded
}

public enum ESISAnswerOption
{
    None,
    A,
    B,
    C
}

[Serializable]
public sealed class ESISTimedEventRequested : UnityEvent<ESISWorldSheetKind, int> { }

[Serializable]
public sealed class ESISKeyRewardRequested : UnityEvent<ESISKeyReward> { }

[DisallowMultipleComponent]
public sealed class ESISWorldSheet : MonoBehaviour
{
    public ESISWorldSheetKind Kind { get; private set; }
    public int CipherIndex { get; private set; } = -1;

    public void Configure(ESISWorldSheetKind kind, int cipherIndex = -1)
    {
        Kind = kind;
        CipherIndex = cipherIndex;
    }
}
