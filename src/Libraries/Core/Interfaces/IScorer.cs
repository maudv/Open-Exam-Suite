namespace OpenExamSuite.Shared.Interfaces;

public interface IScorer
{
    GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections);

    /// <summary>
    /// Grades with negative marking: each wrong answer loses <paramref name="wrongAnswerPenalty"/> points.
    /// </summary>
    GradingResult Grade(object?[] answers, List<Question> questions, List<Section> sections, double wrongAnswerPenalty);

    int ComputeNormalizedScore(int correct, int total);

    /// <summary>
    /// Converts points (which may be fractional or negative) to the 0-1000 scale. Points below zero
    /// are clamped, so the score never drops below 0.
    /// </summary>
    int ComputeNormalizedScore(double points, int total);

    bool IsPassed(int normalizedScore, double passmark);
}
