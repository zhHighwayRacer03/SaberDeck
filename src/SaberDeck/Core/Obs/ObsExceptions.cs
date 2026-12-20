using System;

namespace SaberDeck.Core.Obs
{
    /// <summary>OBS answered a request with requestStatus.result == false.</summary>
    public sealed class ObsRequestFailedException : Exception
    {
        public string RequestType { get; }
        public int Code { get; }
        public string? Comment { get; }

        public ObsRequestFailedException(string requestType, int code, string? comment)
            : base($"OBS request '{requestType}' failed with code {code}: {comment ?? "(no comment)"}")
        {
            RequestType = requestType;
            Code = code;
            Comment = comment;
        }
    }

    /// <summary>The request could not complete because the connection is gone or never existed.</summary>
    public sealed class ObsNotConnectedException : Exception
    {
        public ObsNotConnectedException(string message) : base(message) { }
    }

    /// <summary>OBS did not answer in time.</summary>
    public sealed class ObsTimeoutException : TimeoutException
    {
        public ObsTimeoutException(string message) : base(message) { }
    }

    /// <summary>Authentication was rejected or a password is required but missing.</summary>
    public sealed class ObsAuthenticationException : Exception
    {
        public bool PasswordMissing { get; }
        public ObsAuthenticationException(string message, bool passwordMissing) : base(message)
        {
            PasswordMissing = passwordMissing;
        }
    }

    /// <summary>The remote side is not a compatible obs-websocket 5 server.</summary>
    public sealed class ObsProtocolException : Exception
    {
        public ObsProtocolException(string message) : base(message) { }
    }
}
