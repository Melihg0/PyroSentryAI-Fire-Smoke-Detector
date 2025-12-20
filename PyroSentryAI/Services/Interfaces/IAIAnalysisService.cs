using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PyroSentryAI.Services.Interfaces
{
    /// <summary>
    /// AI-powered object detection service for fire and smoke detection.
    /// Uses ONNX model for real-time threat identification.
    /// </summary>
    public interface IAIAnalysisService
    {
        /// <summary>
        /// Analyzes an image for fire and smoke detection.
        /// </summary>
        /// <param name="image">RGB image to analyze</param>
        /// <returns>List of detected threats with confidence scores and bounding boxes</returns>
        Task<List<DetectionResult>> DetectObjectsAsync(Image<Rgb24> image);

        /// <summary>
        /// Updates the confidence threshold for detections.
        /// Lower values increase sensitivity but may produce false positives.
        /// </summary>
        /// <param name="newThreshold">Confidence threshold between 0.01 and 0.99</param>
        void SetConfidenceThreshold(float newThreshold);
    }

    /// <summary>
    /// Represents a single detection result from the AI model.
    /// </summary>
    public class DetectionResult
    {
        /// <summary>
        /// Label of the detected threat (e.g., "fire", "smoke").
        /// </summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>
        /// Confidence score between 0 and 1, where higher values indicate greater certainty.
        /// </summary>
        public float Confidence { get; set; }

        /// <summary>
        /// Bounding box coordinates and dimensions in the original image.
        /// </summary>
        public RectangleF Box { get; set; }
    }
}

