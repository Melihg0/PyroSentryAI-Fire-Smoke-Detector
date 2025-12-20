using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using LibVLCSharp.Shared;
using PyroSentryAI.Messages;
using PyroSentryAI.Models;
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
        private void InitializeAndPlay()
        {
            if (!ConfigurationValidator.IsValidRtspUrl(cameraModel.Rtspurl, cameraModel.CameraName))
            {
                Debug.WriteLine(ConfigurationValidator.GetRtspValidationMessage(cameraModel.Rtspurl, cameraModel.CameraName));
                return;
            }

            // App.xaml.cs'de oluşturacağımız ana VLC motorunu kullanarak...
            var media = new Media(_vlcEngine, new Uri(cameraModel.Rtspurl));
            this.MediaPlayer = new MediaPlayer(media);
            _frameGrabber = new VideoFrameGrabber(VideoConstants.CaptureWidth, VideoConstants.CaptureHeight);
            _frameGrabber.Attach(this.MediaPlayer);

            // Videoyu hemen oynatmaya başla.
            MediaPlayer.Play();

        }
        public void Cleanup()
        {
            StopAnalysis();
            // MediaPlayer null değilse, önce videoyu durdur.
            MediaPlayer?.Stop();
            // Sonra kullandığı tüm kaynakları hafızadan temizle.
            MediaPlayer?.Dispose();
            _frameGrabber?.Dispose();
        }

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
            var token = _analysisCts.Token; //Telsiz Mantığı
            _targetCycleTimeMs = 1000 / initialFps;
            Task.Run(async () =>
            {
                var stopwatch = new Stopwatch();
                // 5. Sonsuz Devriye Döngüsü: İptal sinyali gelene kadar devam et.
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
                        // İptal sinyali gelince bu hatayı alırız.
                        break;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Kamera {CameraName} analiz hatası: {ex.Message}");
                    }
                }

            }, token);
        }

        public void StopAnalysis()
        {
            _analysisCts?.Cancel();
            _analysisCts?.Dispose();
            IsAnalysisActive = false;

            if (IsObjectDetected)
            {
                IsObjectDetected = false;
                _messenger.Send(new AlarmStateChangedMessage(this.CameraId, this.CameraName, new List<string>()));
            }
        }
        public void UpdateAnalysisSettings(int newFps, decimal newConfidence)
        {
            // Validate and clamp FPS to acceptable range
            if (newFps < VideoConstants.MinAnalysisFps || newFps > VideoConstants.MaxAnalysisFps)
            {
                Debug.WriteLine($"Camera {CameraName}: Attempted to set FPS to {newFps}, clamping to valid range.");
                newFps = Math.Clamp(newFps, VideoConstants.MinAnalysisFps, VideoConstants.MaxAnalysisFps);
            }

            // Yeni FPS'e göre milisaniye cinsinden yeni bekleme süresini hesapla ve ayarla 
            _targetCycleTimeMs = 1000 / newFps;
            // Yeni güven eşiğini AI servisine bildir
            _aiAnalysisService.SetConfidenceThreshold((float)newConfidence);
        }
    }
}
