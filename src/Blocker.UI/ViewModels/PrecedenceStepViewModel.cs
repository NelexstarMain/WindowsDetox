using Blocker.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Blocker.UI.ViewModels;

/// <summary>One step of the precedence strip: a kind of rule, lit while it is the one deciding about the open app.</summary>
internal sealed partial class PrecedenceStepViewModel(AppRuleKind kind) : ObservableObject
{
    [ObservableProperty]
    private bool _isLit;

    [ObservableProperty]
    private bool _showsArrow;

    /// <summary>Gets the kind of rule the step stands for.</summary>
    public AppRuleKind Kind { get; } = kind;

    /// <summary>Gets the tooltip of the step.</summary>
    public string Hint => $"{Name}. Drag to change which rule decides first.";

    private string Name => Kind switch
    {
        AppRuleKind.Session => "Session",
        AppRuleKind.ScheduledBlock => "Scheduled block",
        _ => "Time pool",
    };
}
