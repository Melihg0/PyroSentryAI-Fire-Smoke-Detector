using PyroSentryAI.Models;
using PyroSentryAI.ViewModels;

namespace PyroSentryAI.Services.Interfaces
{
    /// <summary>
    /// Factory for creating CameraViewModel instances with proper dependency injection.
    /// Centralizes the creation logic and reduces coupling between ViewModels.
    /// </summary>
    public interface ICameraViewModelFactory
    {
        /// <summary>
        /// Creates a fully configured CameraViewModel from a camera database model.
        /// </summary>
        /// <param name="camera">Camera information from database</param>
        /// <param name="initializePlayer">Whether to initialize the video player (default: true). Set false for settings view.</param>
        /// <returns>A new CameraViewModel instance ready for use</returns>
        CameraViewModel Create(TblCamera camera, bool initializePlayer = true);
    }
}
