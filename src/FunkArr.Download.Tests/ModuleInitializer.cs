using System.Runtime.CompilerServices;

namespace FunkArr.Download.Tests;

public static class ModuleInitializer
{
    // Every TestKit class owns an actor system, and the first scheduler use of each system blocks a pool thread
    // until a second pool work item has started. Together with the xUnit threads blocked in ExpectMsg, the
    // default pool minimum (one thread per core) is exhausted when many systems start at once, and the pool
    // grows too slowly to answer within the 3 s expect timeout.
    private const int MinWorkerThreads = 200;

    [ModuleInitializer]
    public static void RaiseThreadPoolMinimum()
    {
        ThreadPool.GetMinThreads(out var workerThreads, out var completionPortThreads);
        if (workerThreads < MinWorkerThreads)
        {
            ThreadPool.SetMinThreads(MinWorkerThreads, completionPortThreads);
        }
    }
}
