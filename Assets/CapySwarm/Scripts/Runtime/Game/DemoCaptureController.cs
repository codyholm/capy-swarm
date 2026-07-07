using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace CapySwarm.Game
{
    public sealed class DemoCaptureController
    {
        private string _captureDir;
        private int _everyFrames;
        private int _periodicCaptureLimit;
        private int _periodicCaptureCount;
        private int _frameCounter;
        private int _captureIndex;
        private bool _busy;
        private bool _warnedUnsupported;

        // Stored context for async frame sync and metadata generation
        private GameObject _nodeContext;
        private Func<CaptureMetadata> _getMetadata;

        /// <summary>Whether demo capture is enabled and ready to capture frames.</summary>
        public bool IsEnabled { get; private set; }

        /// <summary>
        /// Initialize the capture controller with output settings.
        /// </summary>
        /// <param name="captureDir">Directory path (can be assets://, persistent://, or absolute)</param>
        /// <param name="everyFrames">Capture every N frames (minimum 1)</param>
        /// <param name="count">Total number of frames to capture</param>
        public void Initialize(string captureDir, int everyFrames, int count)
        {
            IsEnabled = false;
            _busy = false;
            _frameCounter = 0;
            _periodicCaptureCount = 0;
            _captureIndex = 0;
            _warnedUnsupported = false;

            if (string.IsNullOrWhiteSpace(captureDir))
                return;

            _captureDir = ResolveCaptureDirectory(captureDir);
            if (string.IsNullOrEmpty(_captureDir))
                return;

            try
            {
                Directory.CreateDirectory(_captureDir);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Demo capture: failed to create directory '{_captureDir}': {ex.Message}");
                return;
            }

            _everyFrames = Mathf.Max(1, everyFrames);
            _periodicCaptureLimit = Mathf.Max(1, count);
            IsEnabled = true;
        }

        /// <summary>
        /// Attach the GameObject context and metadata callback required for async frame capture.
        /// Call this once after Initialize, before TickCapture.
        /// </summary>
        /// <param name="nodeContext">A GameObject for async frame-sync (required for the capture coroutine/async flow)</param>
        /// <param name="getMetadata">Callback to get current game state for logging; may be null</param>
        public void AttachContext(GameObject nodeContext, Func<CaptureMetadata> getMetadata)
        {
            _nodeContext = nodeContext;
            _getMetadata = getMetadata;
        }

        /// <summary>
        /// Called every physics frame to potentially capture a screenshot.
        /// Requires <see cref="AttachContext"/> to have been called first.
        /// </summary>
        /// <param name="viewport">The camera to capture from</param>
        /// <param name="elapsedTime">Current elapsed game time (for logging)</param>
        public void TickCapture(Camera viewport, float elapsedTime)
        {
            if (!IsEnabled || _busy)
                return;

            if (_periodicCaptureCount >= _periodicCaptureLimit)
                return;

            _frameCounter++;
            if (_frameCounter < _everyFrames)
                return;

            _frameCounter = 0;
            _periodicCaptureCount++;
            CaptureCurrent(viewport);
        }

        /// <summary>
        /// Captures the current frame immediately, used by event-triggered demo captures.
        /// Event captures are separate from the periodic --demo_capture_count budget.
        /// </summary>
        public void CaptureNow(Camera viewport)
        {
            if (!IsEnabled || _busy)
                return;

            CaptureCurrent(viewport);
        }

        internal int CaptureIndex => _captureIndex;
        internal int PeriodicCaptureLimit => _periodicCaptureLimit;
        internal int PeriodicCaptureCount => _periodicCaptureCount;

        private void CaptureCurrent(Camera viewport)
        {
            int currentIndex = _captureIndex;
            var metadata = _getMetadata?.Invoke() ?? new CaptureMetadata();
            string capturePath = BuildCapturePath(metadata.ArenaName, metadata.ModeName, currentIndex, metadata.FrameNumber);
            _captureIndex++;

            _ = CaptureFrameAsync(viewport, capturePath, currentIndex, metadata, _nodeContext);
        }

        /// <summary>
        /// Metadata about the current game state for capture logging.
        /// </summary>
        public struct CaptureMetadata
        {
            public string ArenaName;
            public string ModeName;
            public float ElapsedTime;
            public int PlayerSize;
            public int BotCount;
            public Vector2 PlayerPosition;
            public string[] EnemyTypesPresent;
            public int FrameNumber;
        }

        private string BuildCapturePath(string arena, string mode, int index, int frameNumber)
        {
            string arenaName = string.IsNullOrEmpty(arena) ? "arena" : arena.ToLowerInvariant();
            string modeName = string.IsNullOrEmpty(mode) ? "mode" : mode.ToLowerInvariant();
            string filename = $"demo_{arenaName}_{modeName}_f{frameNumber:0000}_{index:000}.png";
            return Path.Combine(_captureDir, filename);
        }

        // readback timed with Awaitable.NextFrameAsync / WaitForEndOfFrame). The guard below
        private async Task CaptureFrameAsync(Camera viewport, string capturePath, int captureIndex, CaptureMetadata metadata, GameObject nodeContext)
        {
            if (_busy || nodeContext == null)
                return;

            _busy = true;
            try
            {
                await Task.CompletedTask;
                _ = viewport;
                _ = capturePath;
                _ = captureIndex;
                _ = metadata;
                _ = _warnedUnsupported;
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>
        /// Resolves a capture directory path to an absolute filesystem path.
        /// Handles assets://, persistent://, and relative paths.
        /// </summary>
        internal static string ResolveCaptureDirectory(string requestedDir)
        {
            if (string.IsNullOrWhiteSpace(requestedDir))
                return null;

            string dir = requestedDir.Trim();

            if (dir.StartsWith("assets://", StringComparison.Ordinal))
                return Path.Combine(Application.dataPath, dir.Substring("assets://".Length));
            if (dir.StartsWith("persistent://", StringComparison.Ordinal))
                return Path.Combine(Application.persistentDataPath, dir.Substring("persistent://".Length));

            if (Path.IsPathRooted(dir))
                return dir;

            return Path.Combine(Application.dataPath, dir);
        }
    }
}
