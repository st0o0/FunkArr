using FunkArr.Tests.Shared;

namespace FunkArr.Download.Tests;

public sealed class TestFileSystemWatcherTests
{
    [Fact]
    public void SimulateRenamed_raises_Renamed_with_old_and_new_name()
    {
        using var sut = new TestFileSystemWatcher();
        RenamedEventArgs? received = null;
        sut.Renamed += (_, e) => received = e;

        sut.SimulateRenamed("/data/rulesets/old.json", "/data/rulesets/new.json");

        Assert.NotNull(received);
        Assert.Equal("new.json", received.Name);
        Assert.Equal("old.json", received.OldName);
        Assert.Equal(WatcherChangeTypes.Renamed, received.ChangeType);
    }

    [Fact]
    public void SimulateError_raises_Error_with_the_given_exception()
    {
        using var sut = new TestFileSystemWatcher();
        var exception = new InvalidOperationException("buffer overflow");
        Exception? received = null;
        sut.Error += (_, e) => received = e.GetException();

        sut.SimulateError(exception);

        Assert.Same(exception, received);
    }
}
