using System;
using System.Windows.Input;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>A simple ICommand that runs an action.</summary>
public class ActionCommand : ICommand
{
    private readonly Action<object?> _execute;

    public ActionCommand(Action<object?> execute) { _execute = execute; }

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => _execute(parameter);
}
