using LibVLCSharp.Shared;
using PyroSentryAI.Services.Configuration;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Runtime.InteropServices;

namespace PyroSentryAI.Services.Video
{
    /// <summary>
    /// Captures video frames from LibVLC in memory without disk I/O.
    /// Thread-safe for frame retrieval while video is playing.
    /// Must be disposed to free pinned memory.
    /// </summary>
    public sealed class VideoFrameGrabber : IDisposable
    {
        private readonly int _width;
        private readonly int _height;
        private readonly int _pitch;
        private readonly byte[] _buffer;
        private readonly GCHandle _bufferHandle;
        private readonly IntPtr _bufferPtr;
        private readonly object _frameLock = new object();
        private byte[]? _latestFrame;
        private bool _disposed;

        public VideoFrameGrabber(int width, int height)
        {
            _width = width;
            _height = height;
            _pitch = width * VideoConstants.BytesPerPixel;
            _buffer = new byte[_pitch * _height];
            _bufferHandle = GCHandle.Alloc(_buffer, GCHandleType.Pinned);
            _bufferPtr = _bufferHandle.AddrOfPinnedObject();
        }

        /// <summary>
        /// Attaches this frame grabber to a media player.
        /// Must be called before starting playback.
        /// </summary>
        public void Attach(MediaPlayer mediaPlayer)
        {
            mediaPlayer.SetVideoFormat(VideoConstants.VideoFormat, (uint)_width, (uint)_height, (uint)_pitch);
            mediaPlayer.SetVideoCallbacks(LockCallback, null, DisplayCallback);
        }

        /// <summary>
        /// Called by LibVLC to get the buffer pointer for writing frame data.
        /// </summary>
        private IntPtr LockCallback(IntPtr opaque, ref IntPtr planes)
        {
            planes = _bufferPtr;
            return IntPtr.Zero;
        }

        /// <summary>
        /// Called by LibVLC after a frame has been written to the buffer.
        /// Copies the frame data for safe retrieval by other threads.
        /// </summary>
        private void DisplayCallback(IntPtr opaque, IntPtr picture)
        {
            lock (_frameLock)
            {
                _latestFrame ??= new byte[_buffer.Length];
                Buffer.BlockCopy(_buffer, 0, _latestFrame, 0, _buffer.Length);
            }
        }

        /// <summary>
        /// Attempts to retrieve the latest video frame.
        /// Returns false if no frame has been captured yet.
        /// </summary>
        /// <param name="image">Output RGB24 image, or null if no frame available</param>
        /// <returns>True if a frame was successfully retrieved</returns>
        public bool TryGetFrame(out Image<Rgb24>? image)
        {
            image = null;
            byte[]? frameCopy = null;
            lock (_frameLock)
            {
                if (_latestFrame != null)
                {
                    frameCopy = (byte[])_latestFrame.Clone();
                }
            }

            if (frameCopy == null)
            {
                return false;
            }

            var rgbaImage = Image.LoadPixelData<Rgba32>(frameCopy, _width, _height);
            image = rgbaImage.CloneAs<Rgb24>();
            rgbaImage.Dispose();
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _bufferHandle.Free();
            _disposed = true;
        }
    }
}
