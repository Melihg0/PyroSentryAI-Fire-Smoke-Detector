using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using PyroSentryAI.Services.Configuration;
using PyroSentryAI.Services.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PyroSentryAI.Services.Implementations
{
    /// <summary>
    /// AI-powered fire and smoke detection service using ONNX Runtime.
    /// Thread-safe for concurrent detection requests.
    /// </summary>
    public class AIAnalysisService : IAIAnalysisService, IDisposable
    {
        private readonly InferenceSession _session;
        private readonly string _modelPath;
        private readonly string[] _classLabels = new string[] { "smoke", "fire" };
        private volatile float _confidenceThreshold;
        private readonly ILogger<AIAnalysisService> _logger;

        public AIAnalysisService(IOptions<AppSettings> options, ILogger<AIAnalysisService> logger)
        {
            _logger = logger;
            var settings = options.Value ?? new AppSettings();
            _confidenceThreshold = (float)settings.DefaultConfidenceThreshold;
            _modelPath = ResolveModelPath(settings.ModelPath);

            // Validate model file exists before attempting to load
            ConfigurationValidator.ValidateModelFile(_modelPath);

            try
            {
                var sessionOptions = new SessionOptions();
                if (settings.UseGpu)
                {
                    sessionOptions.AppendExecutionProvider_CUDA(0);
                    _logger.LogInformation("AIAnalysisService initializing with GPU (CUDA) at path {ModelPath}", _modelPath);
                }
                else
                {
                    _logger.LogInformation("AIAnalysisService initializing with CPU at path {ModelPath}", _modelPath);
                }
                _session = new InferenceSession(_modelPath, sessionOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GPU başlatılamadı; CPU ile devam ediliyor. Model: {ModelPath}", _modelPath);
                var cpuSessionOptions = new SessionOptions
                {
                    IntraOpNumThreads = Environment.ProcessorCount,
                    ExecutionMode = ExecutionMode.ORT_PARALLEL,
                    GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
                };
                _session = new InferenceSession(_modelPath, cpuSessionOptions);
            }

        }
        public async Task<List<DetectionResult>> DetectObjectsAsync(Image<Rgb24> image)
        {
            List<DetectionResult> detectionResults = await Task.Run(() =>
            {
                var xRatio = (float)image.Width / AIConstants.ModelInputWidth;
                var yRatio = (float)image.Height / AIConstants.ModelInputHeight;

                using var resizedImage = image.Clone(ctx => ctx.Resize(AIConstants.ModelInputWidth, AIConstants.ModelInputHeight));
                var inputTensor = new DenseTensor<float>(new[] { 
                    AIConstants.BatchSize, 
                    AIConstants.ColorChannels, 
                    AIConstants.ModelInputHeight, 
                    AIConstants.ModelInputWidth 
                });

                for (int y = 0; y < AIConstants.ModelInputHeight; y++)
                {
                    for (int x = 0; x < AIConstants.ModelInputWidth; x++)
                    {
                        Rgb24 pixel = resizedImage[x, y];
                        inputTensor[0, 0, y, x] = pixel.R / AIConstants.RgbNormalizationFactor;
                        inputTensor[0, 1, y, x] = pixel.G / AIConstants.RgbNormalizationFactor;
                        inputTensor[0, 2, y, x] = pixel.B / AIConstants.RgbNormalizationFactor;
                    }
                }

                var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(AIConstants.ModelInputTensorName, inputTensor)
        };

                using var results = _session.Run(inputs);
                var outputTensor = results.FirstOrDefault()?.AsTensor<float>();

                if (outputTensor == null)
                {
                    return new List<DetectionResult>();
                }

                var detections = new List<DetectionResult>();
                for (int i = 0; i < outputTensor.Dimensions[2]; i++)
                {
                    float maxScore = 0;
                    int bestClassIndex = -1;
                    for (int j = 0; j < _classLabels.Length; j++)
                    {
                        var score = outputTensor[0, AIConstants.ClassScoresStartIndex + j, i];
                        if (score > maxScore)
                        {
                            maxScore = score;
                            bestClassIndex = j;
                        }
                    }

                    if (maxScore > _confidenceThreshold)
                    {
                        var x_center = outputTensor[0, AIConstants.BoundingBoxCenterXIndex, i];
                        var y_center = outputTensor[0, AIConstants.BoundingBoxCenterYIndex, i];
                        var width = outputTensor[0, AIConstants.BoundingBoxWidthIndex, i];
                        var height = outputTensor[0, AIConstants.BoundingBoxHeightIndex, i];

                        var box = new RectangleF(
                            (x_center - width / 2) * xRatio,
                            (y_center - height / 2) * yRatio,
                            width * xRatio,
                            height * yRatio);

                        detections.Add(new DetectionResult
                        {
                            Label = _classLabels[bestClassIndex],
                            Confidence = maxScore,
                            Box = box
                        });
                    }
                }
                return detections;
            });
            return detectionResults;
        }

        public void Dispose()
        {
            _session?.Dispose();
        }

        public void SetConfidenceThreshold(float newThreshold)
        {
            if (newThreshold < AIConstants.MinConfidenceThreshold || newThreshold > AIConstants.MaxConfidenceThreshold)
            {
                _logger.LogWarning(
                    "Attempted to set confidence threshold to {NewThreshold}, which is outside valid range [{Min}, {Max}]. Value will be clamped.",
                    newThreshold, AIConstants.MinConfidenceThreshold, AIConstants.MaxConfidenceThreshold);
                
                newThreshold = Math.Clamp(newThreshold, AIConstants.MinConfidenceThreshold, AIConstants.MaxConfidenceThreshold);
            }

            _confidenceThreshold = newThreshold;
        }

        /// <summary>
        /// Resolves the model path, supporting both absolute and relative paths.
        /// Relative paths are resolved from the application base directory.
        /// </summary>
        private string ResolveModelPath(string? configuredPath)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                return System.IO.Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : System.IO.Path.Combine(AppContext.BaseDirectory, configuredPath);
            }

            // Fallback to default model name in base directory
            return System.IO.Path.Combine(AppContext.BaseDirectory, "best.onnx");
        }
    }
}
