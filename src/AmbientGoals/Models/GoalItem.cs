using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AmbientGoals.Models;

public sealed class GoalItem : INotifyPropertyChanged
{
    private string _title = "";
    private int _progress;
    private int _stepsDone;
    private int _stepsTotal = 1;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public int Progress
    {
        get => _progress;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (SetField(ref _progress, clamped))
            {
                OnPropertyChanged(nameof(ProgressText));
            }
        }
    }

    public int StepsDone
    {
        get => _stepsDone;
        set
        {
            var clamped = Math.Clamp(value, 0, Math.Max(1, StepsTotal));
            if (SetField(ref _stepsDone, clamped))
            {
                OnPropertyChanged(nameof(StepText));
                SyncProgressFromSteps();
            }
        }
    }

    public int StepsTotal
    {
        get => _stepsTotal;
        set
        {
            var clamped = Math.Max(1, value);
            if (SetField(ref _stepsTotal, clamped))
            {
                if (StepsDone > clamped)
                {
                    StepsDone = clamped;
                }

                OnPropertyChanged(nameof(StepText));
                SyncProgressFromSteps();
            }
        }
    }

    public string ProgressText => $"{Progress}%";
    public string StepText => $"{StepsDone} of {StepsTotal} steps";

    public event PropertyChangedEventHandler? PropertyChanged;

    public GoalItem Clone()
    {
        return new GoalItem
        {
            Id = Id,
            Title = Title,
            Progress = Progress,
            StepsDone = StepsDone,
            StepsTotal = StepsTotal
        };
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void SyncProgressFromSteps()
    {
        Progress = StepsTotal <= 0 ? 0 : (int)Math.Round((double)StepsDone / StepsTotal * 100);
    }
}
