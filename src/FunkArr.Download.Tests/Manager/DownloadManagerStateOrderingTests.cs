using FunkArr.Download.Manager;
using FunkArr.Messages;
using FunkArr.Messages.Download;
using FunkArr.Persistence;
using FunkArr.Persistence.Events.Download;

namespace FunkArr.Download.Tests.Manager;

public sealed class DownloadManagerStateOrderingTests
{
    private static DownloadEnqueued Enqueue(Guid id, PersistedDownloadPriority priority = PersistedDownloadPriority.Normal, PersistedMediaType category = PersistedMediaType.Show)
        => new(id, priority, category);

    private static (DownloadManagerState State, Guid[] Ids) QueueOf(int count)
    {
        var state = new DownloadManagerState();
        var ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids)
        {
            state.Apply(Enqueue(id));
        }

        return (state, ids);
    }

    [Fact]
    public void Apply_Dispatched_unknown_id_throws()
    {
        var state = new DownloadManagerState();
        state.Apply(Enqueue(Guid.NewGuid()));

        Assert.Throws<InvalidOperationException>(() => state.Apply(new DownloadDispatched(Guid.NewGuid())));
    }

    [Fact]
    public void Apply_Dispatched_keeps_category()
    {
        var id = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(id, category: PersistedMediaType.Movie));

        state.Apply(new DownloadDispatched(id));

        Assert.Equal(MediaType.Movie, state.Dispatched[id].Category);
    }

    [Fact]
    public void ResetDispatched_sorts_by_priority_descending()
    {
        var lowDispatched = Guid.NewGuid();
        var highQueued = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(lowDispatched, PersistedDownloadPriority.Low));
        state.Apply(new DownloadDispatched(lowDispatched));
        state.Apply(Enqueue(highQueued, PersistedDownloadPriority.High));

        state.ResetDispatched();

        Assert.Equal([highQueued, lowDispatched], state.Queued.Select(e => e.Id).ToArray());
        Assert.Empty(state.Dispatched);
    }

    [Fact]
    public void Move_to_position_zero_within_first_bucket()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadMoved(ids[2], 0));

        Assert.Equal([ids[2], ids[0], ids[1]], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Move_to_end_of_bucket()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadMoved(ids[0], 99));

        Assert.Equal([ids[1], ids[2], ids[0]], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Move_of_only_entry_in_its_priority_bucket_stays_between_neighbours()
    {
        var high = Guid.NewGuid();
        var normal = Guid.NewGuid();
        var low = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(high, PersistedDownloadPriority.High));
        state.Apply(Enqueue(normal));
        state.Apply(Enqueue(low, PersistedDownloadPriority.Low));

        state.Apply(new DownloadMoved(normal, 0));

        Assert.Equal([high, normal, low], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Move_of_only_entry_in_its_bucket_with_far_position_stays_between_neighbours()
    {
        var high = Guid.NewGuid();
        var normal = Guid.NewGuid();
        var low = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(high, PersistedDownloadPriority.High));
        state.Apply(Enqueue(normal));
        state.Apply(Enqueue(low, PersistedDownloadPriority.Low));

        state.Apply(new DownloadMoved(normal, 50));

        Assert.Equal([high, normal, low], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Move_unknown_id_changes_nothing()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadMoved(Guid.NewGuid(), 1));

        Assert.Equal(ids, state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Swap_adjacent_entries_not_at_front()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadSwapped(ids[1], ids[2]));

        Assert.Equal([ids[0], ids[2], ids[1]], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Swap_with_first_entry_as_second_argument()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadSwapped(ids[2], ids[0]));

        Assert.Equal([ids[2], ids[1], ids[0]], state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Swap_with_unknown_first_id_changes_nothing()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadSwapped(Guid.NewGuid(), ids[1]));

        Assert.Equal(ids, state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Swap_with_unknown_second_id_changes_nothing()
    {
        var (state, ids) = QueueOf(3);

        state.Apply(new DownloadSwapped(ids[1], Guid.NewGuid()));

        Assert.Equal(ids, state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Swap_with_both_unknown_ids_changes_nothing()
    {
        var (state, ids) = QueueOf(2);

        state.Apply(new DownloadSwapped(Guid.NewGuid(), Guid.NewGuid()));

        Assert.Equal(ids, state.Queued.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void PriorityChanged_first_entry_gets_new_priority()
    {
        var first = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(first, category: PersistedMediaType.Movie));

        state.Apply(new DownloadPriorityChanged(first, PersistedDownloadPriority.High));

        var entry = Assert.Single(state.Queued);
        Assert.Equal(first, entry.Id);
        Assert.Equal(DownloadPriority.High, entry.Priority);
        Assert.Equal(MediaType.Movie, entry.Category);
    }

    [Fact]
    public void PriorityChanged_unknown_id_changes_nothing()
    {
        var (state, ids) = QueueOf(2);

        state.Apply(new DownloadPriorityChanged(Guid.NewGuid(), PersistedDownloadPriority.High));

        Assert.Equal(ids, state.Queued.Select(e => e.Id).ToArray());
        Assert.All(state.Queued, e => Assert.Equal(DownloadPriority.Normal, e.Priority));
    }

    [Fact]
    public void ScheduleChange_enabled_clears_next_window()
    {
        var state = new DownloadManagerState();
        state.Apply(new ScheduleChange(false, new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero)));

        state.Apply(new ScheduleChange(true, new DateTimeOffset(2026, 1, 2, 8, 0, 0, TimeSpan.Zero)));

        Assert.True(state.ScheduleEnabled);
        Assert.Null(state.NextWindow);
    }

    [Fact]
    public void ScheduleChange_disabled_keeps_next_window()
    {
        var window = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var state = new DownloadManagerState();

        state.Apply(new ScheduleChange(false, window));

        Assert.False(state.ScheduleEnabled);
        Assert.Equal(window, state.NextWindow);
    }

    [Fact]
    public void ConcurrencyLimit_sets_max_concurrent()
    {
        var state = new DownloadManagerState();

        state.Apply(new ConcurrencyLimit(4));

        Assert.Equal(4, state.MaxConcurrent);
    }

    [Fact]
    public void GetPage_category_filter_applies_to_dispatched_entries()
    {
        var dispatchedShow = Guid.NewGuid();
        var dispatchedMovie = Guid.NewGuid();
        var queuedShow = Guid.NewGuid();
        var queuedMovie = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(dispatchedShow, category: PersistedMediaType.Show));
        state.Apply(Enqueue(dispatchedMovie, category: PersistedMediaType.Movie));
        state.Apply(Enqueue(queuedShow, category: PersistedMediaType.Show));
        state.Apply(Enqueue(queuedMovie, category: PersistedMediaType.Movie));
        state.Apply(new DownloadDispatched(dispatchedShow));
        state.Apply(new DownloadDispatched(dispatchedMovie));

        var (movieIds, movieTotal) = state.GetPage(new QueryQueue(Category: MediaType.Movie));
        var (showIds, showTotal) = state.GetPage(new QueryQueue(Category: MediaType.Show));

        Assert.Equal([dispatchedMovie, queuedMovie], movieIds);
        Assert.Equal(2, movieTotal);
        Assert.Equal([dispatchedShow, queuedShow], showIds);
        Assert.Equal(2, showTotal);
    }

    [Fact]
    public void Persistence_roundtrip_preserves_queue_dispatched_and_pause()
    {
        var queued = Guid.NewGuid();
        var dispatched = Guid.NewGuid();
        var state = new DownloadManagerState();
        state.Apply(Enqueue(queued, PersistedDownloadPriority.Low, PersistedMediaType.Movie));
        state.Apply(Enqueue(dispatched, PersistedDownloadPriority.High));
        state.Apply(new DownloadDispatched(dispatched));
        state.Apply(new DownloadsPaused());

        var restored = DownloadManagerState.FromPersistence(state.GetPersistenceState());

        var q = Assert.Single(restored.Queued);
        Assert.Equal(new QueueEntry(queued, DownloadPriority.Low, MediaType.Movie), q);
        Assert.Equal(new DispatchedEntry(DownloadPriority.High, MediaType.Show), restored.Dispatched[dispatched]);
        Assert.True(restored.Paused);
    }
}
