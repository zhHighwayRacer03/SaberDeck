using System;
using System.Threading;
using System.Threading.Tasks;
using IPA.Utilities.Async;

namespace SaberDeck.Platform
{
    /// <summary>Coalescing hand-off to Unity's main thread: many background notifications result in at most
    /// one queued UI refresh, so the queue can never grow without bound.</summary>
    internal sealed class CoalescedMainThreadAction
    {
        private readonly Action _action;
        private int _queued;

        public CoalescedMainThreadAction(Action action) { _action = action; }

        public void Request()
        {
            if (Interlocked.Exchange(ref _queued, 1) == 1) return;
            Task.Factory.StartNew(() =>
            {
                Interlocked.Exchange(ref _queued, 0);
                _action();
            }, CancellationToken.None, TaskCreationOptions.None, UnityMainThreadTaskScheduler.Default);
        }
    }

    internal static class MainThread
    {
        public static Task Run(Action action) =>
            Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.None, UnityMainThreadTaskScheduler.Default);
    }
}
