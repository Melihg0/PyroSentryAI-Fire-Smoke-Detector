using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using LibVLCSharp.Shared;
using PyroSentryAI.Messages;
using PyroSentryAI.Models;
using PyroSentryAI.Services.Configuration;
using PyroSentryAI.Services.Interfaces;
using PyroSentryAI.Services.Video;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PyroSentryAI.ViewModels
{
    public partial class CameraViewModel : ObservableObject
    {
        public TblCamera cameraModel { get; }
        private readonly IAIAnalysisService _aiAnalysisService;
        private readonly IMessenger _messenger;
        private readonly LibVLC _vlcEngine;
        private VideoFrameGrabber? _frameGrabber;

        public int CameraId => cameraModel.CameraId;

        public string CameraName => cameraModel.CameraName;

        public MediaPlayer? MediaPlayer { get; private set; }


        [ObservableProperty]
        private bool _isAnalysisActive;

        [ObservableProperty]
        private bool _isObjectDetected;
        [ObservableProperty]
        private bool _isActive;
        [ObservableProperty]
        private bool _isInAlarmState;
        private CancellationTokenSource? _analysisCts;
        private volatile int _targetCycleTimeMs;

        public CameraViewModel(TblCamera camera, IAIAnalysisService aiAnalysisService, IMessenger messenger, LibVLC vlcEngine, bool initializePlayer = true)
        {
            cameraModel = camera;
            _isActive = cameraModel.IsActive ?? false;
            _aiAnalysisService = aiAnalysisService;
            _messenger = messenger;
            _vlcEngine = vlcEngine;

            if (initializePlayer)
            {
                InitializeAndPlay();
            }

        }
        /// <summary>
        /// Initializes and starts video playback from the RTSP stream.
        /// Returns early if RTSP URL is invalid.
        /// </summary>
        private void InitializeAndPlay()
        {
            if (!ConfigurationValidator.IsValidRtspUrl(cameraModel.Rtspurl, cameraModel.CameraName))
            {
                Debug.WriteLine(ConfigurationValidator.GetRtspValidationMessage(cameraModel.Rtspurl, cameraModel.CameraName));
                return;
            }

            // Create media player with validated RTSP stream
            var media = new Media(_vlcEngine, new Uri(cameraModel.Rtspurl));
            this.MediaPlayer = new MediaPlayer(media);
            _frameGrabber = new VideoFrameGrabber(VideoConstants.CaptureWidth, VideoConstants.CaptureHeight);
            _frameGrabber.Attach(this.MediaPlayer);

            // Start video playback immediately
            MediaPlayer.Play();
        }
        /// <summary>
        /// Cleans up all resources used by this camera view model.
        /// Must be called before removing the camera from collections.
        /// </summary>
        public void Cleanup()
        {
            StopAnalysis();

            // Stop video playback before disposing
            if (MediaPlayer != null)
            {
                MediaPlayer.Stop();
                MediaPlayer.Dispose();
                MediaPlayer = null;
            }

            // Dispose frame grabber which holds pinned memory
            if (_frameGrabber != null)
            {
                _frameGrabber.Dispose();
                _frameGrabber = null;
            }
        }

        /// <summary>
        /// Starts the continuous analysis loop for this camera.
        /// Frames are captured at the specified rate and analyzed for threats.
        /// </summary>
        /// <param name="initialFps">Target frames per second for analysis (will be clamped to valid range)</param>
        public void StartAnalysis(int initialFps)
        {
            if (IsAnalysisActive)
            {
                return;
            }
            if (MediaPlayer == null || _frameGrabber == null)
            {
                return;
            }

            // Validate FPS is within acceptable range
            if (initialFps < VideoConstants.MinAnalysisFps || initialFps > VideoConstants.MaxAnalysisFps)
            {
                Debug.WriteLine($"Camera {CameraName}: FPS {initialFps} is outside valid range [{VideoConstants.MinAnalysisFps}, {VideoConstants.MaxAnalysisFps}]. Clamping.");
                initialFps = Math.Clamp(initialFps, VideoConstants.MinAnalysisFps, VideoConstants.MaxAnalysisFps);
            }

            IsAnalysisActive = true;
            _analysisCts = new CancellationTokenSource();
            var token = _analysisCts.Token;
            _targetCycleTimeMs = 1000 / initialFps;
            Task.Run(async () =>
            {
                var stopwatch = new Stopwatch();
                
                // Continuous analysis loop until cancellation is requested
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        stopwatch.Restart();

                        if (!_frameGrabber.TryGetFrame(out var image) || image == null)
                        {
                            await Task.Delay(VideoConstants.NoFrameDelayMs, token);
                            continue;
                        }

                        using (image)
                        {
                            var detections = await _aiAnalysisService.DetectObjectsAsync(image);
                            bool isDetectedNow = detections.Any();

                            if (IsObjectDetected != isDetectedNow)
                            {
                                var labels = isDetectedNow
                                    ? detections.Select(d => d.Label).ToList()
                                    : new List<string>();

                                await Application.Current.Dispatcher.InvokeAsync(() =>
                                {
                                    IsObjectDetected = isDetectedNow;
                                    _messenger.Send(new AlarmStateChangedMessage(this.CameraId, this.CameraName, labels));
                                });
                            }
                        }

                        stopwatch.Stop();
                        long elapsedMs = stopwatch.ElapsedMilliseconds;
                        long delay = _targetCycleTimeMs - elapsedMs;

                        if (delay > 0)
                        {
                            await Task.Delay((int)delay, token);
                        }

                    }
                    catch (OperationCanceledException)
                    {
                        // Expected when cancellation is requested
                        break;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Kamera {CameraName} analiz hatası: {ex.Message}");
                    }
                }

            }, token);
        }

        /// <summary>
        /// Stops the analysis loop and clears any active alarm state.
        /// Safe to call multiple times.
        /// </summary>
        public void StopAnalysis()
        {
            if (_analysisCts != null)
            {
                _analysisCts.Cancel();
                _analysisCts.Dispose();
                _analysisCts = null;
            }

            IsAnalysisActive = false;

            // Clear alarm state if currently active
            if (IsObjectDetected)
            {
                IsObjectDetected = false;
                _messenger.Send(new AlarmStateChangedMessage(this.CameraId, this.CameraName, new List<string>()));
            }
        }
        /// <summary>
        /// Updates analysis parameters while the camera is running.
        /// Changes take effect on the next analysis cycle.
        /// </summary>
        /// <param name="newFps">New target frames per second</param>
        /// <param name="newConfidence">New confidence threshold (0-1)</param>
        public void UpdateAnalysisSettings(int newFps, decimal newConfidence)
        {
            // Validate and clamp FPS to acceptable range
            if (newFps < VideoConstants.MinAnalysisFps || newFps > VideoConstants.MaxAnalysisFps)
            {
                Debug.WriteLine($"Camera {CameraName}: Attempted to set FPS to {newFps}, clamping to valid range.");
                newFps = Math.Clamp(newFps, VideoConstants.MinAnalysisFps, VideoConstants.MaxAnalysisFps);
            }

            // Update cycle time (thread-safe via volatile field)
            _targetCycleTimeMs = 1000 / newFps;

            // Update confidence threshold in AI service
            _aiAnalysisService.SetConfidenceThreshold((float)newConfidence);
        }
    }
}
