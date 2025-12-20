using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PyroSentryAI.Models;

namespace PyroSentryAI.Services.Interfaces
{
    /// <summary>
    /// Database service for managing application settings and cameras.
    /// Abstracts database operations using the repository pattern.
    /// </summary>
    public interface IDatabaseService
    {
        /// <summary>
        /// Retrieves application-wide settings (FPS, confidence threshold).
        /// </summary>
        /// <returns>Settings object, or null if not configured</returns>
        Task<TblSetting> GetSettingsAsync();

        /// <summary>
        /// Updates application-wide settings.
        /// </summary>
        /// <param name="settings">Updated settings to persist</param>
        Task UpdateSettingsAsync(TblSetting settings);

        /// <summary>
        /// Retrieves all visible cameras (excludes archived cameras when feature is implemented).
        /// </summary>
        /// <returns>List of all cameras in the system</returns>
        Task<List<TblCamera>> GetAllVisibleCamerasAsync();

        /// <summary>
        /// Retrieves only active cameras for live monitoring.
        /// Used by HomeView to display active camera feeds.
        /// </summary>
        /// <returns>List of active cameras</returns>
        Task<List<TblCamera>> GetActiveCamerasAsync();

        /// <summary>
        /// Adds a new camera to the system.
        /// </summary>
        /// <param name="newCamera">Camera configuration to add</param>
        /// <returns>The added camera with database-generated ID</returns>
        Task<TblCamera> AddCameraAsync(TblCamera newCamera);

        /// <summary>
        /// Updates camera configuration (currently active/inactive status).
        /// </summary>
        /// <param name="cameraToUpdate">Camera with updated properties</param>
        Task UpdateCameraAsync(TblCamera cameraToUpdate);
    }
}
