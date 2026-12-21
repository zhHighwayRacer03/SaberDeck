using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace SaberDeck.Tests
{
    internal sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    internal static class Assert
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new AssertionException(message);
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new AssertionException(what + ": expected <" + expected + "> but was <" + actual + ">");
        }

        public static async Task<TException> ThrowsAsync<TException>(Func<Task> action, string what) where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException ex)
            {
                return ex;
            }
            catch (Exception ex)
            {
                throw new AssertionException(what + ": expected " + typeof(TException).Name + " but got " + ex.GetType().Name + ": " + ex.Message);
            }
            throw new AssertionException(what + ": expected " + typeof(TException).Name + " but nothing was thrown");
        }

        public static async Task EventuallyAsync(Func<bool> condition, string what, int timeoutMs = 8000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (condition()) return;
                await Task.Delay(25);
            }
            throw new AssertionException("Timed out waiting for: " + what);
        }
    }

    internal static class Program
    {
        private static readonly List<(string Name, Func<Task> Body)> Tests = new List<(string, Func<Task>)>();

        public static void Add(string name, Func<Task> body) => Tests.Add((name, body));
        public static void Add(string name, Action body) => Tests.Add((name, () => { body(); return Task.CompletedTask; }));

        public static async Task<int> Main(string[] args)
        {
            UnitTests.Register();
            ConfigAndSecretTests.Register();
            LocalizationTests.Register();
            ConnectionTests.Register();
            ObsControlTests.Register();
            QuickActionTests.Register();
            AutomationTests.Register();
            ProfileAndHudTests.Register();
            StreamerBotTests.Register();
            MonitorAndStepTests.Register();

            var filter = args.Length > 0 ? args[0] : null;
            int passed = 0, failed = 0;
            foreach (var (name, body) in Tests)
            {
                if (filter != null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
                var sw = Stopwatch.StartNew();
                try
                {
                    var task = body();
                    if (await Task.WhenAny(task, Task.Delay(30000)) != task) throw new AssertionException("test timed out (30 s)");
                    await task;
                    passed++;
                    Console.WriteLine($"  PASS  {name} ({sw.ElapsedMilliseconds} ms)");
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine($"  FAIL  {name}: {ex.GetType().Name}: {ex.Message}");
                }
            }
            Console.WriteLine();
            Console.WriteLine($"{passed} passed, {failed} failed, {passed + failed} total");
            return failed == 0 ? 0 : 1;
        }
    }
}
