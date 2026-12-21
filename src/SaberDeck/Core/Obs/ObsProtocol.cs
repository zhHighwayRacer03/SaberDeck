namespace SaberDeck.Core.Obs
{
    /// <summary>OBS WebSocket 5.x protocol constants (see obs-websocket docs/generated/protocol.md).</summary>
    public static class ObsOpCode
    {
        public const int Hello = 0;
        public const int Identify = 1;
        public const int Identified = 2;
        public const int Reidentify = 3;
        public const int Event = 5;
        public const int Request = 6;
        public const int RequestResponse = 7;
        public const int RequestBatch = 8;
        public const int RequestBatchResponse = 9;
    }

    public static class ObsCloseCode
    {
        public const int UnknownReason = 4000;
        public const int MessageDecodeError = 4002;
        public const int MissingDataField = 4003;
        public const int InvalidDataFieldType = 4004;
        public const int InvalidDataFieldValue = 4005;
        public const int UnknownOpCode = 4006;
        public const int NotIdentified = 4007;
        public const int AlreadyIdentified = 4008;
        public const int AuthenticationFailed = 4009;
        public const int UnsupportedRpcVersion = 4010;
        public const int SessionInvalidated = 4011;
        public const int UnsupportedFeature = 4012;
    }

    /// <summary>Event subscription bit flags (EventSubscription enum of obs-websocket 5).</summary>
    [System.Flags]
    public enum ObsEventSubscription
    {
        None = 0,
        General = 1 << 0,
        Config = 1 << 1,
        Scenes = 1 << 2,
        Inputs = 1 << 3,
        Transitions = 1 << 4,
        Filters = 1 << 5,
        Outputs = 1 << 6,
        SceneItems = 1 << 7,
        MediaInputs = 1 << 8,
        Vendors = 1 << 9,
        Ui = 1 << 10,
        /// <summary>High-volume event: levels of all active inputs every 50 ms. Only subscribed while needed.</summary>
        InputVolumeMeters = 1 << 16,
    }

    public static class ObsRequestStatus
    {
        public const int Success = 100;
        public const int OutputRunning = 500;
        public const int OutputNotRunning = 501;
        public const int OutputPaused = 502;
        public const int OutputNotPaused = 503;
        public const int OutputDisabled = 504;
        public const int StudioModeActive = 505;
        public const int StudioModeNotActive = 506;
        public const int ResourceNotFound = 600;
        public const int InvalidResourceType = 602;
        public const int InvalidResourceState = 604;
    }

    public static class ObsProtocolInfo
    {
        public const int RpcVersion = 1;
        public const string SubProtocolJson = "obswebsocket.json";
        public const int DefaultPort = 4455;
        public const string DefaultHost = "127.0.0.1";
    }
}
