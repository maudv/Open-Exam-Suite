using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Moq;
using OmniAssert;
using OpenExamSuite.Shared.Utilities;
using OpenExamSuite.Simulator.Engine.Models;
using OpenExamSuite.Simulator.Engine.States;
using OpenExamSuite.Storage.Enums;
using OpenExamSuite.Storage.Models;
using Xunit;

namespace OpenExamSuite.Simulator.Engine.Tests;

public class LibraryAndResultsTests : IClassFixture<SimulatorSessionTestFixture>, IDisposable
{
    private readonly SimulatorSessionTestFixture _fixture;
    private readonly string _directory;

    public LibraryAndResultsTests(SimulatorSessionTestFixture fixture)
    {
        _fixture = fixture;
        _fixture.DisposeSessions();
        _fixture.Library.Reset();
        _fixture.Settings.Reset();
        _fixture.AppPaths.Reset();
        _fixture.FileSystem.Reset();
        _fixture.Library.Setup(x => x.GetAttempts(It.IsAny<string>())).Returns(new List<ExamAttempt>());
        _fixture.Library.Setup(x => x.GetExams(It.IsAny<ExamCatalog>())).Returns(new List<ExamEntry>());
        _directory = Path.Combine(Path.GetTempPath(), $"oes-library-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _fixture.AppPaths.SetupGet(x => x.UserDataDirectory).Returns(_directory);
        _fixture.FileSystem
            .Setup(x => x.ExistsAsync(It.IsAny<string>(), default))
            .ReturnsAsync((string p, System.Threading.CancellationToken _) => File.Exists(p));
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public async Task Tick_WhileReviewing_StaysOnReviewAndKeepsCountingDown()
    {
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(SimulatorSessionTestFixture.CreateExam());

        await session.LoadExamAsync(examPath);
        await session.UpdatePreExamSettingsAsync(SimulatorSessionTestFixture.ExamSettings(overrideMinutes: 10));
        await session.StartAttemptAsync();
        await session.EnterReviewAndSubmitAsync();

        _fixture.TimeProvider.Advance(TimeSpan.FromSeconds(30));

        session.CurrentState.Kind.Must().Be(SessionStateKind.ReviewAndSubmit);
        var review = (ReviewAndSubmitState)session.CurrentState;
        (review.Attempt.TimeRemaining < TimeSpan.FromMinutes(10)).Must().BeTrue();
    }

    [Fact]
    public async Task PassMark_IsReportedAsPercent()
    {
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(SimulatorSessionTestFixture.CreateExam());

        var preExam = await session.LoadExamAsync(examPath);

        preExam.Exam.PassMarkPercent.Must().BeApproximately(70, 0.001);
    }

    [Fact]
    public async Task ExamProperties_ReportWrongAnswerPenaltyAndPassMark()
    {
        var exam = SimulatorSessionTestFixture.CreateExam();
        exam.Properties.WrongAnswerPenalty = 0.33;
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(exam);

        var properties = await session.GetExamPropertiesAsync(examPath);

        properties.Must().NotBeNull();
        properties!.WrongAnswerPenalty.Must().Be(0.33);
        properties.PassMarkPercent.Must().BeApproximately(70, 0.001);
    }

    [Fact]
    public async Task Initialize_AfterSeeding_DoesNotReAddRemovedSamples()
    {
        var session = _fixture.CreateSession();
        _fixture.Settings
            .Setup(x => x.Get("Simulator.SamplesSeeded", AppSettingsType.Other))
            .Returns(new AppSetting { Key = "Simulator.SamplesSeeded", Value = "1" });
        _fixture.AppPaths.SetupGet(x => x.BundledSamplesRoot).Returns("/installed/Samples");
        _fixture.FileSystem
            .Setup(x => x.GetFilesAsync("/installed/Samples", "*.oef", default))
            .ReturnsAsync(["/installed/Samples/Basic Science.oef"]);

        await session.InitializeAsync();

        _fixture.Library.Verify(
            x => x.AddExam(It.IsAny<ExamCatalog>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task AddExam_Oef_ReferencesFileInPlace()
    {
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(SimulatorSessionTestFixture.CreateExam());

        var result = await session.AddExamAsync(examPath);

        result.Success.Must().BeTrue();
        result.FilePath.Must().Be(examPath);
        _fixture.Library.Verify(
            x => x.AddExam(ExamCatalog.Simulator, examPath, Path.GetFileNameWithoutExtension(examPath)),
            Times.Once);
    }

    [Fact]
    public async Task AddExam_JsonAndXml_AreRejected()
    {
        var session = _fixture.CreateSession();
        var jsonPath = Path.Combine(_directory, "Imported Exam.json");
        var xmlPath = Path.Combine(_directory, "Imported Exam.xml");
        var writer = new Writer();
        writer.ToJson(SimulatorSessionTestFixture.CreateExam(), jsonPath);
        writer.ToXml(SimulatorSessionTestFixture.CreateExam(), xmlPath);

        var json = await session.AddExamAsync(jsonPath);
        var xml = await session.AddExamAsync(xmlPath);

        json.Status.Must().Be(LibraryActionStatus.UnsupportedFormat);
        xml.Status.Must().Be(LibraryActionStatus.UnsupportedFormat);
        _fixture.Library.Verify(
            x => x.AddExam(It.IsAny<ExamCatalog>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task AddExam_MissingFile_ReportsFileNotFound()
    {
        var session = _fixture.CreateSession();

        var result = await session.AddExamAsync(Path.Combine(_directory, "nope.oef"));

        result.Status.Must().Be(LibraryActionStatus.FileNotFound);
    }

    [Fact]
    public async Task AddExam_UnsupportedExtension_IsRejected()
    {
        var session = _fixture.CreateSession();
        var path = Path.Combine(_directory, "notes.txt");
        await File.WriteAllTextAsync(path, "hello");

        var result = await session.AddExamAsync(path);

        result.Status.Must().Be(LibraryActionStatus.UnsupportedFormat);
    }

    [Fact]
    public async Task AddExam_CorruptFile_IsRejected()
    {
        var session = _fixture.CreateSession();
        var path = Path.Combine(_directory, "broken.oef");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);

        var result = await session.AddExamAsync(path);

        result.Status.Must().Be(LibraryActionStatus.CorruptFile);
    }

    [Fact]
    public async Task RemoveExam_RemovesEntryOnly()
    {
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(SimulatorSessionTestFixture.CreateExam());

        await session.RemoveExamAsync(examPath);

        _fixture.Library.Verify(x => x.RemoveExam(ExamCatalog.Simulator, examPath), Times.Once);
        File.Exists(examPath).Must().BeTrue();
    }

    [Fact]
    public async Task ExportResultsPdf_ProducesPdfBytes()
    {
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(SimulatorSessionTestFixture.CreateExam());

        await session.LoadExamAsync(examPath);
        await session.UpdatePreExamSettingsAsync(SimulatorSessionTestFixture.PracticeSettings());
        await session.StartAttemptAsync();
        await session.AnswerQuestionAsync(AnswerSelection.Answered('A'));
        await session.SubmitAsync();

        var bytes = await session.ExportResultsPdfAsync();

        Encoding.ASCII.GetString(bytes, 0, 4).Must().Be("%PDF");
    }

    /// <summary>
    /// Takes the six-question test exam (questions 1-3 are answered 'A', 4-6 'B'). A null entry leaves
    /// that question unanswered.
    /// </summary>
    private async Task<ResultsState> TakeExamAsync(double wrongAnswerPenalty, params char?[] answers)
    {
        var exam = SimulatorSessionTestFixture.CreateExam();
        exam.Properties.WrongAnswerPenalty = wrongAnswerPenalty;
        var session = _fixture.CreateSession();
        var examPath = _fixture.SaveExam(exam);

        await session.LoadExamAsync(examPath);
        await session.UpdatePreExamSettingsAsync(SimulatorSessionTestFixture.ExamSettings());
        await session.StartAttemptAsync();
        for (var i = 0; i < answers.Length; i++)
        {
            if (answers[i] is not { } letter)
                continue;

            await session.NavigateToQuestionAsync(i);
            await session.AnswerQuestionAsync(AnswerSelection.Answered(letter));
        }

        return await session.SubmitAsync();
    }

    [Fact]
    public async Task Submit_WithWrongAnswerPenalty_DeductsPointsForWrongAnswers()
    {
        // 3 correct, 2 wrong (-0.33 each), 1 unanswered => 3 - 0.66 = 2.34 of 6.
        var results = await TakeExamAsync(0.33, 'A', 'C', 'C', 'B', 'B', null);

        results.CorrectAnswers.Must().Be(3);
        results.WrongAnswers.Must().Be(2);
        (Math.Abs(results.Points - 2.34) < 1e-9).Must().BeTrue();
        results.ScaledScore.Must().Be(390);
        (Math.Abs(results.PercentScore - 39d) < 1e-9).Must().BeTrue();
        results.Passed.Must().BeFalse();
    }

    [Fact]
    public async Task Submit_WithWrongAnswerPenalty_ClampsScoreAtZero()
    {
        // 1 correct, 5 wrong => 1 - 1.65 = -0.65, which must score 0 rather than go negative.
        var results = await TakeExamAsync(0.33, 'A', 'C', 'C', 'C', 'C', 'C');

        results.CorrectAnswers.Must().Be(1);
        results.WrongAnswers.Must().Be(5);
        results.Points.Must().Be(0d);
        results.ScaledScore.Must().Be(0);
        results.PercentScore.Must().Be(0d);
        results.Passed.Must().BeFalse();
    }

    [Fact]
    public async Task Submit_UnansweredQuestions_AreNotPenalised()
    {
        var results = await TakeExamAsync(0.33, 'A', 'A', 'A', null, null, null);

        results.WrongAnswers.Must().Be(0);
        results.ScaledScore.Must().Be(500);
    }

    [Fact]
    public async Task Submit_WithoutPenalty_ScoresLikeBefore()
    {
        var results = await TakeExamAsync(0, 'A', 'C', 'C', 'B', 'B', null);

        results.CorrectAnswers.Must().Be(3);
        results.ScaledScore.Must().Be(500);
        results.PercentScore.Must().Be(50d);
    }
}
