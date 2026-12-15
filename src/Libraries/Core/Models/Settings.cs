namespace OpenExamSuite.Shared.Models;

/// <summary>
/// Outcome for one section. <paramref name="Points"/> is the section's score after any negative
/// marking (it may be negative); when <see langword="null"/> the score is simply <paramref name="Correct"/>.
/// </summary>
public record SectionResult(string SectionTitle, int Total, int Correct, double? Points = null)
{
    /// <summary>Section score as a percentage of its questions, never below zero.</summary>
    public double Percent => Total <= 0 ? 0 : Math.Max(0, Points ?? Correct) * 100d / Total;
}

public class Settings
{
    public string CandidateName { get; set; } = string.Empty;

    public List<Section> Sections { get; set; } = [];

    public List<Question> Questions { get; set; } = [];

    public int TimeLimit { get; set; }

    public TimeSpan ElapsedTime { get; set; }

    public int NumberOfCorrectAnswers { get; set; }

    public List<SectionResult> ResultSpread { get; set; } = [];
}