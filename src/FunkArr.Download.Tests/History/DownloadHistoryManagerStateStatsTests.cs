using FunkArr.Download.History;
using FunkArr.Messages.Download;
using FunkArr.Persistence;
using FunkArr.Persistence.Events.Download;
using FunkArr.Persistence.Events.Shared;
using Microsoft.Extensions.Time.Testing;

namespace FunkArr.Download.Tests.History;

public sealed class DownloadHistoryManagerStateStatsTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 8, 12, 0, 0, TimeSpan.Zero);

    private static DownloadHistoryRecorded Completed(Guid id, long size, int seconds, long completedAt = 100) =>
        new(id, new PersistedDownloadCompletion("T", PersistedMediaType.Show, size, PersistedDownloadStatus.Completed, "/a.mkv", null, seconds, completedAt));

    private static DownloadHistoryRecorded Failed(Guid id, long completedAt = 100) =>
        new(id, new PersistedDownloadCompletion("F", PersistedMediaType.Show, 50, PersistedDownloadStatus.Failed, null, "err", 77, completedAt));

    [Fact]
    public void ToHistoryStats_only_failed_has_zero_average_and_zero_success_rate()
    {
        var state = new DownloadHistoryManagerState();
        state.Apply(Failed(Guid.NewGuid()));
        state.Apply(Failed(Guid.NewGuid()));

        var result = state.ToHistoryStats();

        Assert.Equal(0, result.TotalCompleted);
        Assert.Equal(2, result.TotalFailed);
        Assert.Equal(0L, result.TotalBytes);
        Assert.Equal(0, result.AverageDownloadTimeSeconds);
        Assert.Equal(0.0, result.SuccessRate);
    }

    [Fact]
    public void ToHistoryStats_failed_downloads_do_not_add_bytes_or_time()
    {
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(Guid.NewGuid(), 1000, 40));
        state.Apply(Failed(Guid.NewGuid()));

        var result = state.ToHistoryStats();

        Assert.Equal(1000L, result.TotalBytes);
        Assert.Equal(40, result.AverageDownloadTimeSeconds);
        Assert.Equal(0.5, result.SuccessRate);
    }

    [Fact]
    public void Apply_HistoryRemoved_of_completed_subtracts_all_completed_stats()
    {
        var keep = Guid.NewGuid();
        var drop = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(keep, 1000, 10));
        state.Apply(Completed(drop, 300, 50));

        state.Apply(new HistoryRemoved(drop));

        Assert.Equal(new HistoryStats(1, 0, 1000, 10), state.Stats);
    }

    [Fact]
    public void Apply_HistoryRemoved_of_failed_only_decrements_failed()
    {
        var failed = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(Guid.NewGuid(), 1000, 10));
        state.Apply(Failed(failed));
        state.Apply(Failed(Guid.NewGuid()));

        state.Apply(new HistoryRemoved(failed));

        Assert.Equal(new HistoryStats(1, 1, 1000, 10), state.Stats);
    }

    [Fact]
    public void Apply_HistoryRemoved_unknown_id_changes_nothing()
    {
        var id = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(id, 1000, 10));

        state.Apply(new HistoryRemoved(Guid.NewGuid()));

        Assert.Single(state.Records);
        Assert.True(state.Contains(id));
        Assert.Equal(new HistoryStats(1, 0, 1000, 10), state.Stats);
    }

    [Fact]
    public void Apply_HistoryRemoved_clears_index_and_lookup()
    {
        var id = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(id, 1000, 10));

        state.Apply(new HistoryRemoved(id));

        Assert.False(state.Contains(id));
        Assert.Empty(state.Index);
        Assert.Null(state.FindById(id));
    }

    [Fact]
    public void Apply_HistoryTrimmed_removes_oldest_and_adjusts_stats()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(first, 100, 1));
        state.Apply(Failed(second));
        state.Apply(Completed(third, 400, 8));

        state.Apply(new HistoryTrimmed(2));

        Assert.Equal([third], state.Records.Select(r => r.DownloadId).ToArray());
        Assert.Equal([third], state.Index.ToArray());
        Assert.Equal(new HistoryStats(1, 0, 400, 8), state.Stats);
    }

    [Fact]
    public void Apply_HistoryTrimmed_count_larger_than_records_removes_all()
    {
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(Guid.NewGuid(), 100, 1));
        state.Apply(Failed(Guid.NewGuid()));

        state.Apply(new HistoryTrimmed(10));

        Assert.Empty(state.Records);
        Assert.Empty(state.Index);
        Assert.Equal(HistoryStats.Empty, state.Stats);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5)]
    public void Apply_HistoryTrimmed_non_positive_count_changes_nothing(int count)
    {
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(Guid.NewGuid(), 100, 1));
        state.Apply(Failed(Guid.NewGuid()));

        state.Apply(new HistoryTrimmed(count));

        Assert.Equal(2, state.Records.Count);
        Assert.Equal(2, state.Index.Count);
        Assert.Equal(new HistoryStats(1, 1, 100, 1), state.Stats);
    }

    [Fact]
    public void Apply_HistoryTrimmed_on_empty_state_is_noop()
    {
        var state = new DownloadHistoryManagerState();

        state.Apply(new HistoryTrimmed(3));

        Assert.Empty(state.Records);
        Assert.Equal(HistoryStats.Empty, state.Stats);
    }

    [Fact]
    public void TrimIfNeeded_zero_max_means_unlimited()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: 1));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: 2));

        var trimmed = state.TrimIfNeeded(0, time);

        Assert.Equal(0, trimmed);
        Assert.Equal(2, state.Records.Count);
    }

    [Fact]
    public void TrimIfNeeded_negative_max_means_unlimited()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: 1));

        Assert.Equal(0, state.TrimIfNeeded(-1, time));
        Assert.Single(state.Records);
    }

    [Fact]
    public void TrimIfNeeded_exactly_at_max_does_not_trim()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: 1));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: 2));

        Assert.Equal(0, state.TrimIfNeeded(2, time));
        Assert.Equal(2, state.Records.Count);
    }

    [Fact]
    public void TrimIfNeeded_recent_records_are_not_eligible()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        var recent = _now.AddMinutes(-5).ToUnixTimeSeconds();
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));

        var trimmed = state.TrimIfNeeded(1, time);

        Assert.Equal(0, trimmed);
        Assert.Equal(3, state.Records.Count);
        Assert.Equal(new HistoryStats(3, 0, 300, 3), state.Stats);
    }

    [Fact]
    public void TrimIfNeeded_limited_by_eligible_old_records()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        var old = _now.AddMinutes(-31).ToUnixTimeSeconds();
        var recent = _now.AddMinutes(-5).ToUnixTimeSeconds();
        var oldId = Guid.NewGuid();
        state.Apply(Completed(oldId, 100, 1, completedAt: old));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: recent));

        var trimmed = state.TrimIfNeeded(1, time);

        Assert.Equal(1, trimmed);
        Assert.Equal(3, state.Records.Count);
        Assert.False(state.Contains(oldId));
    }

    [Fact]
    public void TrimIfNeeded_limited_by_overflow_count()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        var old = _now.AddMinutes(-60).ToUnixTimeSeconds();
        for (var i = 0; i < 5; i++)
        {
            state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: old));
        }

        var trimmed = state.TrimIfNeeded(3, time);

        Assert.Equal(2, trimmed);
        Assert.Equal(3, state.Records.Count);
    }

    [Fact]
    public void TrimIfNeeded_record_exactly_at_cutoff_is_not_eligible()
    {
        var state = new DownloadHistoryManagerState();
        var time = new FakeTimeProvider(_now);
        var atCutoff = _now.AddMinutes(-30).ToUnixTimeSeconds();
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: atCutoff));
        state.Apply(Completed(Guid.NewGuid(), 100, 1, completedAt: atCutoff));

        Assert.Equal(0, state.TrimIfNeeded(1, time));
    }

    [Fact]
    public void FindById_returns_null_when_index_has_no_entry()
    {
        var id = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(id, 100, 1));
        state.Index.Remove(id);

        Assert.Null(state.FindById(id));
    }

    [Fact]
    public void FindById_returns_null_when_record_is_missing_despite_index_entry()
    {
        var id = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(id, 100, 1));
        state.Records.Clear();

        Assert.Null(state.FindById(id));
    }

    [Fact]
    public void FindById_returns_matching_record_among_several()
    {
        var wanted = Guid.NewGuid();
        var state = new DownloadHistoryManagerState();
        state.Apply(Completed(Guid.NewGuid(), 100, 1));
        state.Apply(Completed(wanted, 555, 9));
        state.Apply(Completed(Guid.NewGuid(), 300, 3));

        var item = state.FindById(wanted);

        Assert.NotNull(item);
        Assert.Equal(wanted, item.DownloadId);
        Assert.Equal(555L, item.Completion.Size);
    }
}
