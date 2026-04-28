using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public static class SequenceTimelineLayoutUtility
    {
        public static float TimeToPixel(double time, float pixelsPerSecond)
        {
            return (float)time * pixelsPerSecond;
        }

        public static double PixelToTime(float pixel, float pixelsPerSecond)
        {
            if (pixelsPerSecond <= 0.0001f)
                return 0d;

            return pixel / pixelsPerSecond;
        }

        public static Rect BuildClipRect(SequenceClipBase clip, int trackIndex, float trackHeight, float rulerHeight, float pixelsPerSecond, float contentWidth)
        {
            return BuildClipRect(clip.StartTime, clip.Duration, trackIndex, trackHeight, rulerHeight, pixelsPerSecond, contentWidth);
        }

        public static Rect BuildClipRect(double startTime, double duration, int trackIndex, float trackHeight, float rulerHeight, float pixelsPerSecond, float contentWidth)
        {
            float trackY = rulerHeight + (trackIndex * trackHeight);
            return BuildClipRect(startTime, duration, trackY, trackHeight, pixelsPerSecond, contentWidth);
        }

        public static Rect BuildClipRect(double startTime, double duration, float trackY, float trackHeight, float pixelsPerSecond, float contentWidth)
        {
            float x = TimeToPixel(startTime, pixelsPerSecond);
            float width = Mathf.Max(12f, TimeToPixel(duration, pixelsPerSecond));
            float y = trackY + 3f;
            float height = Mathf.Max(20f, trackHeight - 6f);

            if (x + width > contentWidth)
                width = Mathf.Max(12f, contentWidth - x);

            return new Rect(x, y, width, height);
        }

        public static double SnapTime(double time, float pixelsPerSecond, bool enableSnap)
        {
            if (!enableSnap)
                return time;

            double step = GetSnapStep(pixelsPerSecond);
            return System.Math.Round(time / step) * step;
        }

        public static double GetSnapStep(float pixelsPerSecond)
        {
            return pixelsPerSecond >= 300f ? 0.05d : pixelsPerSecond >= 120f ? 0.1d : 0.2d;
        }
    }
}