using TreeUsage.Core.Drives;
using TreeUsage.Core.Formatting;

namespace TreeUsage.App.ViewModels;

public sealed class DriveViewModel : ViewModelBase
{
    public DriveViewModel(DriveModel model) => Model = model;

    public DriveModel Model { get; }

    public string Name => Model.Name;

    public string RootPath => Model.RootPath;

    public double UsedPercent => Model.UsedFraction * 100;

    public string UsageText =>
        $"{ByteSizeFormatter.Format(Model.FreeSpace)} free of {ByteSizeFormatter.Format(Model.TotalSize)}";

    public string Details => $"{Model.Format}, {Model.Kind}";
}
