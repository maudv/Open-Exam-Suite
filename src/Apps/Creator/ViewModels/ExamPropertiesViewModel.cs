using CommunityToolkit.Mvvm.ComponentModel;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Avalonia.ViewModels;

namespace OpenExamSuite.Creator.ViewModels;

public sealed partial class ExamPropertiesViewModel : ViewModelBase
{
    /// <summary>
    /// <see cref="Properties.Passmark"/> is stored on a 0-1000 scale (the Simulator, the PDF export and the
    /// default of 700 all use it), while this editor shows and accepts a percentage.
    /// </summary>
    private const double StoredPerPercent = 10d;

    private readonly ShellServices _shell;
    private bool _isSyncing;

    public ExamPropertiesViewModel(ShellServices shell)
    {
        _shell = shell;
        var props = _shell.Document.Exam.Properties;
        _title = props.Title;
        _code = props.Code;
        _instructions = props.Instructions;
        _passMark = props.Passmark / StoredPerPercent;
        _timeLimit = props.TimeLimit;
        _hideAnswers = props.HideAnswers;
        _wrongAnswerPenalty = props.WrongAnswerPenalty;
    }

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _code;
    [ObservableProperty] private string _instructions;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScaledPassMark))]
    private double _passMark;
    [ObservableProperty] private int _timeLimit;
    [ObservableProperty] private bool _hideAnswers;
    [ObservableProperty] private double _wrongAnswerPenalty;

    public int ScaledPassMark => (int)Math.Round(PassMark * StoredPerPercent);

    partial void OnTitleChanged(string value) => Commit();
    partial void OnCodeChanged(string value) => Commit();
    partial void OnInstructionsChanged(string value) => Commit();
    partial void OnPassMarkChanged(double value) => Commit();
    partial void OnTimeLimitChanged(int value) => Commit();
    partial void OnHideAnswersChanged(bool value) => Commit();
    partial void OnWrongAnswerPenaltyChanged(double value) => Commit();

    private void Commit()
    {
        if (_isSyncing)
            return;

        _shell.Document.UpdateExamProperties(new Properties
        {
            Title = Title,
            Code = Code,
            Instructions = Instructions,
            Passmark = Math.Round(PassMark * StoredPerPercent),
            TimeLimit = TimeLimit,
            HideAnswers = HideAnswers,
            WrongAnswerPenalty = Math.Max(0, WrongAnswerPenalty),
            Version = _shell.Document.Exam.Properties.Version
        });
    }

    internal void SyncFromDocument()
    {
        var props = _shell.Document.Exam.Properties;
        if (Title != props.Title
            || Code != props.Code
            || Instructions != props.Instructions
            || Math.Abs(PassMark - props.Passmark / StoredPerPercent) > 0.001
            || TimeLimit != props.TimeLimit
            || HideAnswers != props.HideAnswers
            || Math.Abs(WrongAnswerPenalty - props.WrongAnswerPenalty) > 0.00001)
        {
            _isSyncing = true;
            try
            {
                Title = props.Title;
                Code = props.Code;
                Instructions = props.Instructions;
                PassMark = props.Passmark / StoredPerPercent;
                TimeLimit = props.TimeLimit;
                HideAnswers = props.HideAnswers;
                WrongAnswerPenalty = props.WrongAnswerPenalty;
            }
            finally
            {
                _isSyncing = false;
            }
        }
    }
}
