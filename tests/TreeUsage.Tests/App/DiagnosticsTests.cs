using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FluentAssertions;
using TreeUsage.App.Diagnostics;
using TreeUsage.App.Views;
using TreeUsage.Tests.Integration;
using Xunit;

namespace TreeUsage.Tests.App;

public class DiagnosticsTests
{
    [Fact]
    public void Log_writes_level_message_and_exception()
    {
        using var temp = new TempDirectory();
        var log = new FileLog(temp.Combine("logs", "test.log"));

        log.Info("started");
        log.Error("boom", new InvalidOperationException("broken state"));

        File.ReadAllBytes(log.FilePath)[0].Should().Be((byte)'2', "the log starts with the date, without a byte order mark");
        var text = File.ReadAllText(log.FilePath);
        text.Should().Contain("INFO started").And.Contain("ERROR boom")
            .And.Contain("System.InvalidOperationException: broken state");
    }

    [Fact]
    public void Log_rotates_when_too_large_and_keeps_one_old_file()
    {
        using var temp = new TempDirectory();
        var log = new FileLog(temp.Combine("test.log"), maxBytes: 200);

        for (var i = 0; i < 20; i++)
        {
            log.Info($"line {i} " + new string('x', 40));
        }

        new FileInfo(log.FilePath).Length.Should().BeLessThan(400);
        File.Exists(temp.Combine("test.1.log")).Should().BeTrue();
        Directory.GetFiles(temp.Path).Should().HaveCount(2);
        File.ReadAllText(log.FilePath).Should().Contain("line 19");
    }

    [Fact]
    public void Log_never_throws_when_the_file_cannot_be_written()
    {
        using var temp = new TempDirectory();
        var blocker = temp.WriteFile("blocker", 1);

        // The "directory" of the log is a file, so creating it fails.
        var log = new FileLog(Path.Combine(blocker, "sub", "test.log"));
        var act = () => log.Error("cannot be written", new InvalidOperationException());

        act.Should().NotThrow();
    }

    [Fact]
    public void Disabled_log_writes_nothing_and_is_the_default()
    {
        FileLog.Disabled.FilePath.Should().BeEmpty();
        var act = () => FileLog.Disabled.Fatal("ignored");
        act.Should().NotThrow();
    }

    [Fact]
    public void Ui_exception_is_logged_and_shows_one_dialog_at_a_time()
    {
        using var temp = new TempDirectory();
        var log = new FileLog(temp.Combine("test.log"));
        var shown = new List<Exception>();
        var handler = new CrashHandler(log, shown.Add);

        handler.HandleUiException(new InvalidOperationException("first")).Should().BeTrue();
        handler.HandleUiException(new InvalidOperationException("while open")).Should().BeFalse();
        handler.DialogClosed();
        handler.HandleUiException(new InvalidOperationException("second")).Should().BeTrue();

        shown.Select(e => e.Message).Should().Equal("first", "second");
        File.ReadAllText(log.FilePath).Should().Contain("first").And.Contain("while open").And.Contain("second");
    }

    [Fact]
    public void Dialogs_are_rate_limited_but_errors_are_still_logged()
    {
        using var temp = new TempDirectory();
        var log = new FileLog(temp.Combine("test.log"));
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var shown = 0;
        var handler = new CrashHandler(log, _ => shown++, () => now);

        for (var i = 0; i < CrashHandler.MaxDialogsPerWindow + 2; i++)
        {
            handler.HandleUiException(new InvalidOperationException($"error {i}"));
            handler.DialogClosed();
        }

        shown.Should().Be(CrashHandler.MaxDialogsPerWindow);
        File.ReadAllText(log.FilePath).Should().Contain($"error {CrashHandler.MaxDialogsPerWindow + 1}");

        now += CrashHandler.DialogWindow + TimeSpan.FromSeconds(1);
        handler.HandleUiException(new InvalidOperationException("later"));
        shown.Should().Be(CrashHandler.MaxDialogsPerWindow + 1);
    }

    [Fact]
    public void A_failing_dialog_does_not_throw()
    {
        var handler = new CrashHandler(FileLog.Disabled, _ => throw new InvalidOperationException("no window"));

        var act = () => handler.HandleUiException(new InvalidOperationException("original"));

        act.Should().NotThrow();
        handler.HandleUiException(new InvalidOperationException("next")).Should().BeFalse("the dialog still fails");
    }

    [AvaloniaFact]
    public void Exception_on_the_ui_thread_is_handled_and_reported()
    {
        using var temp = new TempDirectory();
        var log = new FileLog(temp.Combine("test.log"));
        var shown = new List<Exception>();
        var handler = new CrashHandler(log, shown.Add);
        var dispatcher = Dispatcher.UIThread;
        using var hook = handler.InstallDispatcherHandler(dispatcher);

        dispatcher.Post(() => throw new InvalidOperationException("thrown in a handler"));
        dispatcher.RunJobs();

        shown.Should().ContainSingle().Which.Message.Should().Be("thrown in a handler");
        File.ReadAllText(log.FilePath).Should().Contain("thrown in a handler");
    }

    [AvaloniaFact]
    public void Error_window_shows_message_and_log_path()
    {
        var window = new ErrorWindow(new InvalidOperationException("disk vanished"), "/tmp/treeusage.log");

        window.FindControl<SelectableTextBlock>("ErrorMessageText")!.Text
            .Should().Be("InvalidOperationException: disk vanished");
        window.FindControl<SelectableTextBlock>("LogPathText")!.Text.Should().Be("/tmp/treeusage.log");
    }
}
