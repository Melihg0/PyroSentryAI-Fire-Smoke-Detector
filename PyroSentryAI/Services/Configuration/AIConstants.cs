namespace PyroSentryAI.Services.Configuration
{
    /// <summary>
    /// Constants for AI model inference and image processing.
    /// Centralizes magic numbers to improve code clarity and maintainability.
    /// </summary>
    public static class AIConstants
    {
        /// <summary>
        /// YOLO model expects 640x640 input images.
        /// </summary>
        public const int ModelInputWidth = 640;
        public const int ModelInputHeight = 640;

        /// <summary>
        /// Name of the input tensor expected by the ONNX model.
        /// </summary>
        public const string ModelInputTensorName = "images";

        /// <summary>
        /// Number of color channels (RGB).
        /// </summary>
        public const int ColorChannels = 3;

        /// <summary>
        /// Batch size for inference (single image).
        /// </summary>
        public const int BatchSize = 1;

        /// <summary>
        /// Index of the bounding box coordinates in model output.
        /// </summary>
        public const int BoundingBoxCenterXIndex = 0;
        public const int BoundingBoxCenterYIndex = 1;
        public const int BoundingBoxWidthIndex = 2;
        public const int BoundingBoxHeightIndex = 3;

        /// <summary>
        /// Index where class scores begin in model output (after bbox coords).
        /// </summary>
        public const int ClassScoresStartIndex = 4;

        /// <summary>
        /// Maximum value for RGB color normalization.
        /// </summary>
        public const float RgbNormalizationFactor = 255.0f;

        /// <summary>
        /// Minimum acceptable confidence threshold.
        /// </summary>
        public const float MinConfidenceThreshold = 0.01f;

        /// <summary>
        /// Maximum acceptable confidence threshold.
        /// </summary>
        public const float MaxConfidenceThreshold = 0.99f;
    }
}
