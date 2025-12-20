namespace PyroSentryAI.Services.Configuration
{
    /// <summary>
    /// Constants for video capture and camera analysis.
    /// Centralizes configuration values to improve maintainability.
    /// </summary>
    public static class VideoConstants
    {
        /// <summary>
        /// Default video capture dimensions.
        /// These dimensions balance quality with processing performance.
        /// </summary>
        public const int CaptureWidth = 640;
        public const int CaptureHeight = 480;

        /// <summary>
        /// Video format for LibVLC frame capture.
        /// RV32 = RGBA, 4 bytes per pixel.
        /// </summary>
        public const string VideoFormat = "RV32";
        public const int BytesPerPixel = 4;

        /// <summary>
        /// Delay when no frame is available (milliseconds).
        /// Prevents busy-waiting while waiting for video stream.
        /// </summary>
        public const int NoFrameDelayMs = 30;

        /// <summary>
        /// Valid FPS range for analysis.
        /// Higher values increase resource usage.
        /// </summary>
        public const int MinAnalysisFps = 1;
        public const int MaxAnalysisFps = 30;

        /// <summary>
        /// Global alarm cooldown duration (seconds).
        /// Prevents alarm flapping when detections briefly disappear.
        /// </summary>
        public const int AlarmCooldownSeconds = 5;
    }
}
