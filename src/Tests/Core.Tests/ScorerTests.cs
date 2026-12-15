using OmniAssert;
using Xunit;

namespace OpenExamSuite.Core.Tests;

public class ScorerTests
{
    private readonly Scorer _scorer = new();

    [Fact]
    public void ComputeNormalizedScore_Basic()
    {
        _scorer.ComputeNormalizedScore(7, 10).Must().Be(700);
    }

    [Fact]
    public void ComputeNormalizedScore_ZeroTotal_ReturnsZero()
    {
        _scorer.ComputeNormalizedScore(5, 0).Must().Be(0);
    }

    [Fact]
    public void ComputeNormalizedScore_NegativeTotal_ReturnsZero()
    {
        _scorer.ComputeNormalizedScore(5, -1).Must().Be(0);
    }

    [Fact]
    public void IsPassed_ExactPassmark_ReturnsTrue()
    {
        _scorer.IsPassed(650, 650).Must().BeTrue();
    }

    [Fact]
    public void IsPassed_BelowPassmark_ReturnsFalse()
    {
        _scorer.IsPassed(649, 650).Must().BeFalse();
    }

    [Fact]
    public void Grade_DelegatesToGrader()
    {
        var questions = new List<Question> { new() { No = 1, Answer = 'A' } };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade(new object?[] { 'A' }, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
    }

    [Fact]
    public void ComputeNormalizedScore_Points_ScalesToThousand()
    {
        _scorer.ComputeNormalizedScore(7.0, 10).Must().Be(700);
    }

    [Fact]
    public void ComputeNormalizedScore_FractionalPoints_AreFlooredExactly()
    {
        // 9.01 / 15 * 1000 = 600.67; must not wobble from binary floating-point error.
        _scorer.ComputeNormalizedScore(9.01, 15).Must().Be(600);
        _scorer.ComputeNormalizedScore(2.34, 6).Must().Be(390);
    }

    [Fact]
    public void ComputeNormalizedScore_NegativePoints_ClampToZero()
    {
        _scorer.ComputeNormalizedScore(-0.65, 6).Must().Be(0);
    }

    [Fact]
    public void ComputeNormalizedScore_Points_ZeroTotal_ReturnsZero()
    {
        _scorer.ComputeNormalizedScore(3.5, 0).Must().Be(0);
    }

    [Fact]
    public void Grade_WithPenalty_DelegatesToGrader()
    {
        var questions = new List<Question> { new() { No = 1, Answer = 'A' }, new() { No = 2, Answer = 'A' } };
        var sections = new List<Section> { new() { Title = "S", Questions = questions } };

        var result = _scorer.Grade(new object?[] { 'A', 'B' }, questions, sections, 0.33);

        result.NumberOfCorrectAnswers.Must().Be(1);
        result.NumberOfWrongAnswers.Must().Be(1);
        result.Points.Must().Be(0.67);
    }
}
