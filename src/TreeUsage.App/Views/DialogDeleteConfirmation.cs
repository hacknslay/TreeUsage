using Avalonia.Controls;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Views;

/// <summary>Shows <see cref="ConfirmDeleteWindow"/> as modal dialog over the main window.</summary>
public sealed class DialogDeleteConfirmation : IDeleteConfirmation
{
    private readonly Func<Window?> _owner;

    public DialogDeleteConfirmation(Func<Window?> owner) => _owner = owner;

    public async Task<bool> ConfirmAsync(DeleteRequest request)
    {
        var owner = _owner();
        if (owner is null)
        {
            return false;
        }

        var dialog = new ConfirmDeleteWindow { DataContext = request };
        return await dialog.ShowDialog<bool>(owner);
    }
}
