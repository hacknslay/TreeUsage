using Avalonia;
using Avalonia.Controls;
using TreeUsage.App.Settings;

namespace TreeUsage.App.Theming;

/// <summary>Applies the user's base text size to the application resources and saves it.</summary>
public sealed class FontService
{
    private readonly ISettingsStore _store;
    private Application? _app;
    private ResourceDictionary? _applied;

    public FontService(ISettingsStore store)
    {
        _store = store;
        Sizes = new FontSizes(FontSizes.Clamp(store.Load().FontSize));
    }

    public FontSizes Sizes { get; private set; }

    /// <summary>Raised after the sizes changed (views rescale pixel widths).</summary>
    public event EventHandler? SizesChanged;

    public void Attach(Application app)
    {
        _app = app;
        Apply();
    }

    /// <summary>Sets, saves and applies a new base size (clamped to 11-18 px).</summary>
    public void SetBaseSize(double baseSize)
    {
        var value = FontSizes.Clamp(baseSize);
        if (Math.Abs(value - Sizes.Base) < 0.01)
        {
            return;
        }

        Sizes = new FontSizes(value);
        _store.Save(_store.Load() with { FontSize = value });
        Apply();
        SizesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Reset() => SetBaseSize(FontSizes.DefaultBase);

    private void Apply()
    {
        if (_app is null)
        {
            return;
        }

        var resources = Sizes.ToResources();
        var merged = _app.Resources.MergedDictionaries;

        // Replace the dictionary added at startup (App.Initialize) or by a previous call.
        var old = _applied ?? merged.OfType<ResourceDictionary>().FirstOrDefault(d => d.ContainsKey("ListRowHeight"));
        if (old is not null)
        {
            merged.Remove(old);
        }

        merged.Add(resources);
        _applied = resources;
    }
}
