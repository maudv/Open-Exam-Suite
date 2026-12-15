using OpenExamSuite.Shared.Models;
using OmniAssert;
using Xunit;

namespace OpenExamSuite.Shared.Tests;

public class GraderTests
{
    [Fact]
    public void Grade_UnansweredQuestions_DoesNotThrow()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A' },
            new() { No = 2, Answer = 'B' },
            new() { No = 3, Answer = 'C' }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var userAnswers = new object?[] { 'A', null, null };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
    }

    [Fact]
    public void Grade_AllUnanswered_DoesNotThrow()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A' },
            new() { No = 2, Answer = 'B' }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var userAnswers = new object?[] { null, null };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(0);
    }

    [Fact]
    public void Grade_AllCorrect_SingleChoice_CountsCorrectly()
    {
        var questions = new List<Question>
        {
            new() { No = 1, Answer = 'A' },
            new() { No = 2, Answer = 'B' }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var userAnswers = new object[] { 'A', 'B' };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(2);
    }

    [Fact]
    public void Grade_MultipleChoice_EmptySelection_IsIncorrect()
    {
        var questions = new List<Question>
        {
            new() { No = 1, IsMultipleChoice = true, Answers = ['A', 'B'] }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var userAnswers = new object[] { Array.Empty<char>() };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(0);
    }

    [Fact]
    public void Grade_MultipleChoice_ExactMatch_IsCorrect()
    {
        var questions = new List<Question>
        {
            new() { No = 1, IsMultipleChoice = true, Answers = ['A', 'B'] }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var userAnswers = new object[] { new[] { 'A', 'B' } };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
    }

    [Fact]
    public void Grade_PerSectionBreakdown_ComputesTotals()
    {
        var sectionA = new Section
        {
            Title = "Section A",
            Questions =
            [
                new Question { No = 1, Answer = 'A' },
                new Question { No = 2, Answer = 'B' }
            ]
        };
        var sectionB = new Section
        {
            Title = "Section B",
            Questions = [new Question { No = 3, Answer = 'C' }]
        };
        var questions = new List<Question>
        {
            sectionA.Questions[0],
            sectionA.Questions[1],
            sectionB.Questions[0]
        };
        var sections = new List<Section> { sectionA, sectionB };

        var userAnswers = new object[] { 'A', 'X', 'C' };

        var result = Grader.Grade(userAnswers, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(2);
        result.ResultSpread.Count.Must().Be(2);
        result.ResultSpread[0].Must().Be(new SectionResult("Section A", 2, 1));
        result.ResultSpread[1].Must().Be(new SectionResult("Section B", 1, 1));
    }

    private static (List<Question> Questions, List<Section> Sections) CreateQuestions(int count)
    {
        var questions = Enumerable.Range(1, count)
            .Select(i => new Question { No = i, Answer = 'A' })
            .ToList();
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };
        return (questions, sections);
    }

    [Fact]
    public void Grade_WithPenalty_DeductsOnlyForWrongAnswers()
    {
        var (questions, sections) = CreateQuestions(4);

        // correct, wrong, unanswered, correct
        var userAnswers = new object?[] { 'A', 'B', null, 'A' };

        var result = Grader.Grade(userAnswers, questions, sections, 0.33);

        result.NumberOfCorrectAnswers.Must().Be(2);
        result.NumberOfWrongAnswers.Must().Be(1);
        result.NumberOfUnanswered.Must().Be(1);
        result.Points.Must().Be(1.67);
    }

    [Fact]
    public void Grade_WithoutPenalty_WrongAnswersCostNothing()
    {
        var (questions, sections) = CreateQuestions(3);

        var result = Grader.Grade(new object?[] { 'A', 'B', null }, questions, sections);

        result.NumberOfCorrectAnswers.Must().Be(1);
        result.NumberOfWrongAnswers.Must().Be(1);
        result.NumberOfUnanswered.Must().Be(1);
        result.Points.Must().Be(1d);
    }

    [Fact]
    public void Grade_Penalty_IsExactWithoutFloatingPointError()
    {
        var (questions, sections) = CreateQuestions(7);

        var result = Grader.Grade(new object?[] { 'B', 'B', 'B', 'B', 'B', 'B', 'B' }, questions, sections, 0.33);

        result.NumberOfWrongAnswers.Must().Be(7);
        result.Points.Must().Be(-2.31);
    }

    [Fact]
    public void Grade_AllUnanswered_WithPenalty_ScoresZero()
    {
        var (questions, sections) = CreateQuestions(3);

        var result = Grader.Grade(new object?[] { null, null, null }, questions, sections, 0.33);

        result.NumberOfUnanswered.Must().Be(3);
        result.NumberOfWrongAnswers.Must().Be(0);
        result.Points.Must().Be(0d);
    }

    [Fact]
    public void Grade_MultipleChoice_EmptySelection_IsUnansweredNotPenalised()
    {
        var questions = new List<Question>
        {
            new() { No = 1, IsMultipleChoice = true, Answers = ['A', 'B'] }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var result = Grader.Grade(new object[] { Array.Empty<char>() }, questions, sections, 0.33);

        result.NumberOfUnanswered.Must().Be(1);
        result.NumberOfWrongAnswers.Must().Be(0);
        result.Points.Must().Be(0d);
    }

    [Fact]
    public void Grade_MultipleChoice_PartialSelection_IsPenalisedAsWrong()
    {
        var questions = new List<Question>
        {
            new() { No = 1, IsMultipleChoice = true, Answers = ['A', 'B'] }
        };
        var sections = new List<Section> { new() { Title = "Section A", Questions = questions } };

        var result = Grader.Grade(new object[] { new[] { 'A' } }, questions, sections, 0.5);

        result.NumberOfWrongAnswers.Must().Be(1);
        result.Points.Must().Be(-0.5);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Grade_InvalidPenalty_IsTreatedAsNoPenalty(double penalty)
    {
        var (questions, sections) = CreateQuestions(2);

        var result = Grader.Grade(new object?[] { 'A', 'B' }, questions, sections, penalty);

        result.Points.Must().Be(1d);
    }

    [Fact]
    public void Grade_WithPenalty_ReportsPointsPerSection()
    {
        var sectionA = new Section
        {
            Title = "Section A",
            Questions = [new Question { No = 1, Answer = 'A' }, new Question { No = 2, Answer = 'A' }]
        };
        var sectionB = new Section
        {
            Title = "Section B",
            Questions = [new Question { No = 3, Answer = 'C' }]
        };
        var questions = new List<Question> { sectionA.Questions[0], sectionA.Questions[1], sectionB.Questions[0] };
        var sections = new List<Section> { sectionA, sectionB };

        var result = Grader.Grade(new object[] { 'A', 'X', 'X' }, questions, sections, 0.5);

        result.ResultSpread[0].Must().Be(new SectionResult("Section A", 2, 1, 0.5));
        result.ResultSpread[0].Percent.Must().Be(25d);
        result.ResultSpread[1].Points.Must().Be(-0.5);
        result.ResultSpread[1].Percent.Must().Be(0d); // a section score never shows below 0%
    }
}
