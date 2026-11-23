using TreeUsage.App.Settings;

namespace TreeUsage.Tests.App;

internal sealed class MemorySettingsStore : ISettingsStore
{
    public AppSettings Settings { get; set; } = new();

    public int SaveCount { get; private set; }

    public AppSettings Load() => Settings;

    public void Save(AppSettings settings)
    {
        Settings = settings;
        SaveCount++;
    }
}
