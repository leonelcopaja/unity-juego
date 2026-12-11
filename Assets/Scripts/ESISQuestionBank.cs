using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class ESISExamQuestion
{
    public string id;
    public ESISQuestionSubject subject;
    [TextArea(2, 4)] public string prompt;
    [TextArea(1, 2)] public string optionA;
    [TextArea(1, 2)] public string optionB;
    [TextArea(1, 2)] public string optionC;
    public ESISAnswerOption correctAnswer = ESISAnswerOption.A;
    public ESISQuestionApproval approval = ESISQuestionApproval.Draft;
}

[CreateAssetMenu(menuName = "ESIS/Question Bank", fileName = "ESISQuestionBank")]
public sealed class ESISQuestionBank : ScriptableObject
{
    public List<ESISExamQuestion> questions = new List<ESISExamQuestion>();

    public List<ESISExamQuestion> GetApproved(ESISQuestionSubject subject)
    {
        return questions
            .Where(question => question != null &&
                               question.approval == ESISQuestionApproval.Approved &&
                               question.subject == subject)
            .ToList();
    }
}
