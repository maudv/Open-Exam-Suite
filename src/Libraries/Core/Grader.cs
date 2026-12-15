using OpenExamSuite.Shared.Models;

namespace OpenExamSuite.Shared;

/// <summary>
/// Represents the outcome of grading an exam attempt.
/// </summary>
/// <param name="NumberOfCorrectAnswers">Questions answered correctly.</param>
/// <param name="ResultSpread">Per-section outcome.</param>
/// <param name="NumberOfWrongAnswers">Questions that were answered, but incorrectly.</param>
/// <param name="NumberOfUnanswered">Questions the candidate left empty or never reached.</param>
/// <param name="Points">
/// Total points: +1 per correct answer minus the wrong-answer penalty for each wrong answer, with
/// unanswered questions worth nothing. This is the raw total and can be negative; callers clamp it
/// where a score must not drop below zero (see <c>Scorer.ComputeNormalizedScore</c>).
/// </param>
public record GradingResult(
    int NumberOfCorrectAnswers,
    List<SectionResult> ResultSpread,
    int NumberOfWrongAnswers,
    int NumberOfUnanswered,
    double Points);

/// <summary>
/// Computes exam results from a candidate's answers. Answers may be
/// <see langword="null"/> for questions the candidate never reached.
/// </summary>
public static class Grader
{
    private enum Outcome
    {
        Correct,
        Wrong,
        Unanswered
    }

    /// <summary>
    /// Grades an attempt. A correct answer scores +1, an unanswered question 0, and a wrong answer
    /// loses <paramref name="wrongAnswerPenalty"/> (a positive number, e.g. 0.33 for -0.33). A
    /// penalty of 0 (the default) gives classic scoring where only correct answers count.
    /// </summary>
    public static GradingResult Grade(
        object?[] userAnswers,
        List<Question> questions,
        List<Section> sections,
        double wrongAnswerPenalty = 0)
    {
        var penalty = NormalizePenalty(wrongAnswerPenalty);

        var outcomes = new Outcome[questions.Count];
        var numOfCorrectAnswers = 0;
        var numOfWrongAnswers = 0;
        var numOfUnanswered = 0;
        for (var i = 0; i < questions.Count; i++)
        {
            outcomes[i] = Evaluate(userAnswers[i], questions[i]);
            switch (outcomes[i])
            {
                case Outcome.Correct:
                    numOfCorrectAnswers++;
                    break;
                case Outcome.Wrong:
                    numOfWrongAnswers++;
                    break;
                default:
                    numOfUnanswered++;
                    break;
            }
        }

        var resultSpread = new List<SectionResult>();
        foreach (var section in sections)
        {
            var numOfQuestions = 0;
            var numOfCorrect = 0;
            var numOfWrong = 0;
            for (var i = 0; i < questions.Count; i++)
            {
                if (!section.Questions.Contains(questions[i]))
                    continue;

                numOfQuestions++;
                if (outcomes[i] == Outcome.Correct)
                    numOfCorrect++;
                else if (outcomes[i] == Outcome.Wrong)
                    numOfWrong++;
            }

            // Without a penalty a section's points are just its correct count, which SectionResult
            // already assumes when Points is null, so only record points when negative marking applies.
            double? sectionPoints = penalty > 0 ? CalculatePoints(numOfCorrect, numOfWrong, penalty) : null;
            resultSpread.Add(new SectionResult(section.Title, numOfQuestions, numOfCorrect, sectionPoints));
        }

        return new GradingResult(
            numOfCorrectAnswers,
            resultSpread,
            numOfWrongAnswers,
            numOfUnanswered,
            CalculatePoints(numOfCorrectAnswers, numOfWrongAnswers, penalty));
    }

    /// <summary>
    /// Points for a number of correct and wrong answers. Uses <see cref="decimal"/> so that values
    /// such as 7 x 0.33 are exact rather than accumulating binary floating-point error.
    /// </summary>
    private static double CalculatePoints(int correct, int wrong, decimal penalty) =>
        (double)(correct - wrong * penalty);

    /// <summary>
    /// A negative, NaN or infinite penalty is ignored (treated as no penalty). The cast from double is
    /// followed by a round because it can keep binary noise (0.33 becomes 0.33000000000000001554).
    /// </summary>
    private static decimal NormalizePenalty(double penalty) =>
        double.IsFinite(penalty) && penalty > 0 ? decimal.Round((decimal)Math.Min(penalty, 1000d), 6) : 0m;

    private static Outcome Evaluate(object? userAnswer, Question question)
    {
        if (userAnswer is null or char[] { Length: 0 })
            return Outcome.Unanswered;

        return IsCorrect(userAnswer, question) ? Outcome.Correct : Outcome.Wrong;
    }

    private static bool IsCorrect(object? userAnswer, Question question)
    {
        switch (userAnswer)
        {
            case null:
                return false;
            case char[] answers:
                return answers.OrderBy(c => c).SequenceEqual((question.Answers ?? []).OrderBy(c => c));
            case char answer:
                return answer == question.Answer;
            default:
                return false;
        }
    }
}
