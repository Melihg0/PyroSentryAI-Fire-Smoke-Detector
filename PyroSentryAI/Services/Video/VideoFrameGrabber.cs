using LibVLCSharp.Shared;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Runtime.InteropServices;

namespace PyroSentryAI.Services.Video
{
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

        public void Attach(MediaPlayer mediaPlayer)
        {
            mediaPlayer.SetVideoFormat(VideoConstants.VideoFormat, (uint)_width, (uint)_height, (uint)_pitch);
            mediaPlayer.SetVideoCallbacks(LockCallback, null, DisplayCallback);
        }

        private IntPtr LockCallback(IntPtr opaque, ref IntPtr planes)
        {
            planes = _bufferPtr;
            return IntPtr.Zero;
        }

        private void DisplayCallback(IntPtr opaque, IntPtr picture)
        {
            lock (_frameLock)
            {
                _latestFrame ??= new byte[_buffer.Length];
                Buffer.BlockCopy(_buffer, 0, _latestFrame, 0, _buffer.Length);
            }
        }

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
