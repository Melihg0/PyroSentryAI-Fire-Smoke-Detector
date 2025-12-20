using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using PyroSentryAI.Services.Configuration;
using PyroSentryAI.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using PyroSentryAI.Messages;
using System.Windows.Threading;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;

namespace PyroSentryAI.ViewModels
{
    public partial class HomeViewModel : ObservableObject, IRecipient<CameraAddedMessage>, IRecipient<CameraStatusChangedMessage>, IRecipient<AlarmStateChangedMessage>, IRecipient<SettingsChangedMessage>
    {
        public ObservableCollection<CameraViewModel> Cameras { get; } = new();

        private readonly IDatabaseService _dbService;
        private readonly IMessenger _messenger;
        private readonly ICameraViewModelFactory _cameraFactory;
        private readonly DispatcherTimer _alarmCooldownTimer;
        private Models.TblSetting _currentSettings;
        private readonly Models.TblSetting _fallbackSettings;

        [ObservableProperty]
        private bool _isGlobalAlarmActive;
        public ObservableCollection<string> ActiveAlarmDisplayTexts { get; } = new();

        public HomeViewModel(IDatabaseService dbService, IMessenger messenger, ICameraViewModelFactory cameraFactory, IOptions<AppSettings> appSettings)
        {
            _dbService = dbService;
            _messenger = messenger;
            _cameraFactory = cameraFactory;
            var cfg = appSettings.Value ?? new AppSettings();
            _fallbackSettings = new Models.TblSetting
            {
                AnalysisFps = cfg.DefaultAnalysisFps,
                ConfidenceThreshold = cfg.DefaultConfidenceThreshold
            };
            _messenger.RegisterAll(this);
            LoadActiveCamerasAsync();

            _alarmCooldownTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(VideoConstants.AlarmCooldownSeconds)
            };
            _alarmCooldownTimer.Tick += OnAlarmCooldownFinished;
        }
        public async void Receive(CameraStatusChangedMessage message)
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    var updatedCamera = message.UpdatedCamera;
                    var existingCameraVM = Cameras.FirstOrDefault(c => c.CameraId == updatedCamera.CameraId);
                    if (updatedCamera.IsActive != true)
                    {
                        if (existingCameraVM != null)
                        {
                            existingCameraVM.Cleanup();
                            Cameras.Remove(existingCameraVM);
                        }

                    }
                    else
                    {
                        if (existingCameraVM == null)
                        {
                            if (!ConfigurationValidator.IsValidRtspUrl(updatedCamera.Rtspurl, updatedCamera.CameraName))
                            {
                                throw new ArgumentException(
                                    ConfigurationValidator.GetRtspValidationMessage(updatedCamera.Rtspurl, updatedCamera.CameraName));
                            }
                            var cameraVM = _cameraFactory.Create(updatedCamera);
                            Cameras.Add(cameraVM);
                            await EnsureSettingsAsync();
                            cameraVM.StartAnalysis(_currentSettings.AnalysisFps);
                            cameraVM.UpdateAnalysisSettings(_currentSettings.AnalysisFps, _currentSettings.ConfidenceThreshold);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Kamera aktif edilirken bir hata oluştu: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            });
        }

        public async void Receive(CameraAddedMessage message)
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    var newCamera = message.NewCamera;

                    if (Cameras.Any(c => c.CameraId == newCamera.CameraId))
                    {
                        return;
                    }
                    var cameraVM = _cameraFactory.Create(newCamera);
                    {
                        Cameras.Add(cameraVM);
                        await EnsureSettingsAsync();
                        cameraVM.StartAnalysis(_currentSettings.AnalysisFps);
                        cameraVM.UpdateAnalysisSettings(_currentSettings.AnalysisFps, _currentSettings.ConfidenceThreshold);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Kamera eklenirken bir hata oluştu: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            });
        }
        /// <summary>
        /// Handles alarm state changes from any camera.
        /// Updates UI and manages global alarm state with cooldown logic.
        /// </summary>
        public async void Receive(AlarmStateChangedMessage message)
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                // Remove old alarm entries for this camera (detection may have cleared or changed)
                var oldAlarmsForThisCamera = ActiveAlarmDisplayTexts
                    .Where(text => text.StartsWith(message.CameraName)).ToList();

                foreach (var oldAlarm in oldAlarmsForThisCamera)
                {
                    ActiveAlarmDisplayTexts.Remove(oldAlarm);
                }

                // Add new detections from this camera
                foreach (var label in message.DetectedLabels)
                {
                    string newAlarmText = $"{message.CameraName} - {label.ToUpper()}";
                    if (!ActiveAlarmDisplayTexts.Contains(newAlarmText))
                    {
                        ActiveAlarmDisplayTexts.Add(newAlarmText);
                    }
                }

                // Mark camera as in alarm state if it has active detections
                if (message.DetectedLabels.Any())
                {
                    var alarmCamera = Cameras.FirstOrDefault(c => c.CameraId == message.CameraId);
                    if (alarmCamera != null)
                    {
                        alarmCamera.IsInAlarmState = true;
                    }
                }

                bool isAnyAlarmActiveNow = ActiveAlarmDisplayTexts.Any();

                if (isAnyAlarmActiveNow)
                {
                    // Stop cooldown timer - we have active alarms
                    _alarmCooldownTimer.Stop();

                    // Activate global alarm if not already active
                    if (!IsGlobalAlarmActive)
                    {
                        IsGlobalAlarmActive = true;
                        _messenger.Send(new GlobalAlarmInfoMessage(true, ActiveAlarmDisplayTexts.ToList()));
                    }
                }
                else
                {
                    // No active alarms - start cooldown before clearing global alarm
                    // This prevents alarm flapping when detections briefly disappear
                    _alarmCooldownTimer.Start();
                }
            });
        }

        private async void LoadActiveCamerasAsync()
        {
            try
            {
                await EnsureSettingsAsync();
                var activeCamerasFromDb = await _dbService.GetActiveCamerasAsync();
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    Cameras.Clear();
                    foreach (var dbCamera in activeCamerasFromDb)
                    {
                        try
                        {
                            if (!ConfigurationValidator.IsValidRtspUrl(dbCamera.Rtspurl, dbCamera.CameraName))
                            {
                                throw new ArgumentException(
                                    ConfigurationValidator.GetRtspValidationMessage(dbCamera.Rtspurl, dbCamera.CameraName));
                            }
                            var cameraVM = _cameraFactory.Create(dbCamera);
                            Cameras.Add(cameraVM);
                            cameraVM.StartAnalysis(_currentSettings.AnalysisFps);
                            cameraVM.UpdateAnalysisSettings(_currentSettings.AnalysisFps, _currentSettings.ConfidenceThreshold);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show($"'{dbCamera.CameraName}' kamerası yüklenemedi: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Aktif kameralar yüklenemedi: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }

        }
        /// <summary>
        /// Called after cooldown period expires with no active alarms.
        /// Clears global alarm state and resets camera visual indicators.
        /// </summary>
        private void OnAlarmCooldownFinished(object? sender, EventArgs e)
        {
            _alarmCooldownTimer.Stop();

            // Double-check no alarms appeared during cooldown
            if (!ActiveAlarmDisplayTexts.Any())
            {
                IsGlobalAlarmActive = false;
                _messenger.Send(new GlobalAlarmInfoMessage(false, new List<string>()));
                
                // Clear visual alarm indicators on all cameras
                foreach (var camVM in Cameras)
                {
                    camVM.IsInAlarmState = false;
                }
            }
        }

        /// <summary>
        /// Handles settings changes broadcast by SettingsViewModel.
        /// Updates all active cameras with new analysis parameters.
        /// </summary>
        public void Receive(SettingsChangedMessage message)
        {
            foreach (var cameraVM in Cameras)
            {
                cameraVM.UpdateAnalysisSettings(message.NewAnalysisFps, message.NewConfidenceThreshold);
            }

            // Update local settings cache
            _currentSettings = new Models.TblSetting
            {
                AnalysisFps = message.NewAnalysisFps,
                ConfidenceThreshold = message.NewConfidenceThreshold
            };
        }

        /// <summary>
        /// Ensures settings are loaded before starting camera analysis.
        /// Uses fallback from appsettings.json if database is not configured.
        /// </summary>
        private async Task EnsureSettingsAsync()
        {
            if (_currentSettings != null)
            {
                return;
            }

            _currentSettings = await _dbService.GetSettingsAsync() ?? _fallbackSettings;
        }
    }
}
