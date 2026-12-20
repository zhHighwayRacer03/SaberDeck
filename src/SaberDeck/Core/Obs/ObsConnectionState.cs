namespace SaberDeck.Core.Obs
{
    /// <summary>Connection state only. Live/recording state is tracked separately (see ObsSnapshot).</summary>
    public enum ObsConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        AuthenticationFailed,
        Reconnecting,
    }

    /// <summary>Capped exponential backoff: 1, 2, 4, 8, 16, 30, 30, ... seconds.</summary>
    public static class ReconnectPolicy
    {
        public const int MaxDelaySeconds = 30;

        public static int GetDelaySeconds(int attempt)
        {
            if (attempt < 0) attempt = 0;
            if (attempt >= 5) return MaxDelaySeconds;
            var seconds = 1 << attempt;
            return seconds > MaxDelaySeconds ? MaxDelaySeconds : seconds;
        }
    }

    /// <summary>Maps exceptions to localization keys for user-facing messages.</summary>
    public static class ObsErrorKeys
    {
        public static string FromException(System.Exception ex)
        {
            switch (ex)
            {
                case ObsAuthenticationException auth:
                    return auth.PasswordMissing ? "error.password_required" : "error.auth_failed";
                case ObsTimeoutException _:
                    return "error.timeout";
                case ObsProtocolException _:
                    return "error.protocol";
                case ObsRequestFailedException failed:
                    switch (failed.Code)
                    {
                        case ObsRequestStatus.OutputRunning: return "error.output_running";
                        case ObsRequestStatus.OutputNotRunning: return "error.output_not_running";
                        case ObsRequestStatus.OutputPaused: return "error.output_paused";
                        case ObsRequestStatus.OutputNotPaused: return "error.output_not_paused";
                        case ObsRequestStatus.OutputDisabled: return "error.output_disabled";
                        case ObsRequestStatus.StudioModeNotActive: return "error.studio_mode_off";
                        case ObsRequestStatus.ResourceNotFound: return "error.not_found";
                        case ObsRequestStatus.InvalidResourceState: return "error.invalid_state";
                        default: return "error.request_failed";
                    }
                case ObsNotConnectedException _:
                    return "error.not_connected";
                default:
                    return "error.obs_unreachable";
            }
        }
    }
}
