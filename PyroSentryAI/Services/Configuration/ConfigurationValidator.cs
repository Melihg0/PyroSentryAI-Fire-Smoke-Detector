using System;
using System.IO;

namespace PyroSentryAI.Services.Configuration
{
    /// <summary>
    /// Validates application configuration at startup to fail fast with clear error messages.
    /// Prevents runtime surprises and guides users toward correct configuration.
    /// </summary>
    public static class ConfigurationValidator
    {
        /// <summary>
        /// Validates that essential configuration values are present and reasonable.
        /// </summary>
        /// <param name="connectionString">Database connection string</param>
        /// <param name="settings">Application settings to validate</param>
        /// <exception cref="InvalidOperationException">Thrown when configuration is invalid with a descriptive message</exception>
        public static void ValidateStartupConfiguration(string? connectionString, AppSettings? settings)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Database connection string is missing. Please provide a valid 'DefaultConnection' in appsettings.json or environment variables.");
            }

            if (settings == null)
            {
                throw new InvalidOperationException(
                    "AppSettings section is missing from configuration. Please ensure appsettings.json contains an 'AppSettings' section.");
            }

            if (string.IsNullOrWhiteSpace(settings.ModelPath))
            {
                throw new InvalidOperationException(
                    "Model path is not configured. Please specify 'ModelPath' in the AppSettings section of appsettings.json.");
            }

            if (settings.DefaultAnalysisFps < VideoConstants.MinAnalysisFps || settings.DefaultAnalysisFps > VideoConstants.MaxAnalysisFps)
            {
                throw new InvalidOperationException(
                    $"DefaultAnalysisFps must be between {VideoConstants.MinAnalysisFps} and {VideoConstants.MaxAnalysisFps} (actual: {settings.DefaultAnalysisFps}). " +
                    "Higher values increase CPU/GPU usage and may not improve detection quality.");
            }

            if (settings.DefaultConfidenceThreshold < 0.01m || settings.DefaultConfidenceThreshold > 0.99m)
            {
                throw new InvalidOperationException(
                    $"DefaultConfidenceThreshold must be between 0.01 and 0.99 (actual: {settings.DefaultConfidenceThreshold}). " +
                    "Lower values increase false positives; higher values may miss real threats.");
            }
        }

        /// <summary>
        /// Validates that the model file exists and is accessible.
        /// </summary>
        /// <param name="modelPath">Path to the ONNX model file</param>
        /// <exception cref="FileNotFoundException">Thrown when model file cannot be found</exception>
        public static void ValidateModelFile(string modelPath)
        {
            if (!File.Exists(modelPath))
            {
                throw new FileNotFoundException(
                    $"ONNX model file not found at '{modelPath}'. " +
                    "Please ensure the model file is copied to the output directory. " +
                    "Check that 'best.onnx' has CopyToOutputDirectory set to PreserveNewest in the .csproj file.",
                    modelPath);
            }
        }

        /// <summary>
        /// Validates RTSP URL format to catch configuration errors early.
        /// </summary>
        /// <param name="rtspUrl">RTSP URL to validate</param>
        /// <param name="cameraName">Camera name for error messages</param>
        /// <returns>True if valid, false otherwise</returns>
        public static bool IsValidRtspUrl(string? rtspUrl, string? cameraName = null)
        {
            if (string.IsNullOrWhiteSpace(rtspUrl))
            {
                return false;
            }

            if (!Uri.TryCreate(rtspUrl, UriKind.Absolute, out var uri))
            {
                return false;
            }

            // RTSP URLs should use rtsp:// or rtsps:// scheme
            return uri.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase) ||
                   uri.Scheme.Equals("rtsps", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gets a user-friendly error message for invalid RTSP URLs.
        /// </summary>
        public static string GetRtspValidationMessage(string? rtspUrl, string? cameraName = null)
        {
            var prefix = string.IsNullOrWhiteSpace(cameraName) ? "RTSP URL" : $"RTSP URL for camera '{cameraName}'";
            
            if (string.IsNullOrWhiteSpace(rtspUrl))
            {
                return $"{prefix} is empty. Please provide a valid RTSP address (e.g., rtsp://username:password@camera-ip:554/stream).";
            }

            return $"{prefix} is invalid: '{rtspUrl}'. " +
                   "RTSP URLs must start with 'rtsp://' or 'rtsps://' and contain a valid host address.";
        }
    }
}
