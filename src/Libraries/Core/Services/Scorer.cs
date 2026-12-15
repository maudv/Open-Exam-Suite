using OpenExamSuite.Shared.Interfaces;

namespace OpenExamSuite.Shared.Services;

public class Scorer : IScorer
{
    public GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections)
    {
        return Grader.Grade(answers, questions, sections);
    }

    public GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections, double wrongAnswerPenalty)
    {
        return Grader.Grade(answers, questions, sections, wrongAnswerPenalty);
    }

    public int ComputeNormalizedScore(int correct, int total)
    {
        if (total <= 0)
            return 0;

        return correct * 1000 / total;
    }

    public int ComputeNormalizedScore(double points, int total)
    {
        if (total <= 0 || !double.IsFinite(points))
            return 0;

        // Clamp at zero: negative marking can push the raw total below 0, but the score cannot.
        // decimal keeps the result exact (2.34 points of 6 is 390, not 389.99999). The round strips the
        // binary noise a double-to-decimal cast can leave behind (2.34 becomes 2.3399999999999998579).
        var clamped = decimal.Round((decimal)Math.Min(Math.Max(0d, points), 1_000_000d), 6);
        return (int)decimal.Floor(clamped * 1000m / total);
    }

    public bool IsPassed(int normalizedScore, double passmark)
    {
        return normalizedScore >= passmark;
    }
}
