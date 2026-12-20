using System;
using SaberDeck.Core.Logging;

namespace SaberDeck.Platform
{
    /// <summary>Routes core logging to BSIPA's logger (Logs/SaberDeck/*.log). Everything is redacted.</summary>
    internal sealed class IpaLog : ILog
    {
        private readonly IPA.Logging.Logger _logger;
        public IpaLog(IPA.Logging.Logger logger) { _logger = logger; }

        public void Debug(string message) => _logger.Debug(Redactor.Redact(message));
        public void Info(string message) => _logger.Info(Redactor.Redact(message));
        public void Warn(string message) => _logger.Warn(Redactor.Redact(message));

        public void Error(string message, Exception? exception = null)
        {
            _logger.Error(Redactor.Redact(message));
            if (exception != null)
                _logger.Error(Redactor.Redact(exception.GetType().FullName + ": " + exception.Message + Environment.NewLine + exception.StackTrace));
        }
    }
}
