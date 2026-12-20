using System;

namespace SaberDeck.Core.Logging
{
    /// <summary>Minimal logging abstraction so the core (OBS protocol, config, localization)
    /// stays free of Unity/BSIPA types and can be unit tested.</summary>
    public interface ILog
    {
        void Debug(string message);
        void Info(string message);
        void Warn(string message);
        void Error(string message, Exception? exception = null);
    }

    public sealed class NullLog : ILog
    {
        public static readonly NullLog Instance = new NullLog();
        public void Debug(string message) { }
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? exception = null) { }
    }
}
