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


                const int TargetWidth = 640;
                const int TargetHeight = 640;
                var xRatio = (float)image.Width / TargetWidth;
                var yRatio = (float)image.Height / TargetHeight;

                using var resizedImage = image.Clone(ctx => ctx.Resize(TargetWidth, TargetHeight));
                var inputTensor = new DenseTensor<float>(new[] { 1, 3, TargetHeight, TargetWidth });

                for (int y = 0; y < TargetHeight; y++)
                {
                    for (int x = 0; x < TargetWidth; x++)
                    {
                        Rgb24 pixel = resizedImage[x, y];
                        inputTensor[0, 0, y, x] = pixel.R / 255.0f;
                        inputTensor[0, 1, y, x] = pixel.G / 255.0f;
                        inputTensor[0, 2, y, x] = pixel.B / 255.0f;
                    }
                }

                var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("images", inputTensor)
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
                        var score = outputTensor[0, 4 + j, i];
                        if (score > maxScore)
                        {
                            maxScore = score;
                            bestClassIndex = j;
                        }
                    }

                    if (maxScore > _confidenceThreshold)
                    {
                        var x_center = outputTensor[0, 0, i];
                        var y_center = outputTensor[0, 1, i];
                        var width = outputTensor[0, 2, i];
                        var height = outputTensor[0, 3, i];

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
            _confidenceThreshold = newThreshold;
        }

        private string ResolveModelPath(string? configuredPath)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                return System.IO.Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : System.IO.Path.Combine(AppContext.BaseDirectory, configuredPath);
            }

            return System.IO.Path.Combine(AppContext.BaseDirectory, "best.onnx");
        }
    }
}
