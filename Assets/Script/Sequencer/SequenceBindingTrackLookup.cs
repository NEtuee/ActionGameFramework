using System.Collections.Generic;

namespace GameFramework
{
    public static class SequenceBindingTrackLookup
    {
        public static string GetBindingIdentifier(SequenceBindingTrackBase bindingTrack)
        {
            if (bindingTrack == null)
                return string.Empty;

            if (string.IsNullOrWhiteSpace(bindingTrack._bindingId) == false)
                return bindingTrack._bindingId;

            return bindingTrack._bindingKey ?? string.Empty;
        }

        public static bool TryFindCameraBindingTrack(SequenceAsset sequenceAsset, string bindingId, out CameraBindingTrack bindingTrack)
        {
            bindingTrack = null;
            if (sequenceAsset == null || string.IsNullOrWhiteSpace(bindingId))
                return false;

            SequenceTrackBase[] tracks = sequenceAsset.Tracks;
            if (tracks == null || tracks.Length == 0)
                return false;

            return TryFindCameraBindingTrack(tracks, bindingId, out bindingTrack);
        }

        public static void CollectCameraBindingIds(SequenceAsset sequenceAsset, List<string> bindingIds)
        {
            if (bindingIds == null)
                return;

            bindingIds.Clear();
            if (sequenceAsset == null)
                return;

            SequenceTrackBase[] tracks = sequenceAsset.Tracks;
            if (tracks == null || tracks.Length == 0)
                return;

            CollectCameraBindingIds(tracks, bindingIds);
        }

        private static bool TryFindCameraBindingTrack(SequenceTrackBase[] tracks, string bindingId, out CameraBindingTrack bindingTrack)
        {
            bindingTrack = null;
            if (tracks == null || tracks.Length == 0)
                return false;

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (track == null)
                    continue;

                if (track is CameraBindingTrack cameraBindingTrack)
                {
                    if (string.Equals(GetBindingIdentifier(cameraBindingTrack), bindingId, System.StringComparison.Ordinal))
                    {
                        bindingTrack = cameraBindingTrack;
                        return true;
                    }
                }

                if (track is SequenceBindingTrackBase bindingTrackBase)
                {
                    if (TryFindCameraBindingTrack(bindingTrackBase.ChildTracks, bindingId, out bindingTrack))
                        return true;
                }
            }

            return false;
        }

        private static void CollectCameraBindingIds(SequenceTrackBase[] tracks, List<string> bindingIds)
        {
            if (tracks == null || tracks.Length == 0)
                return;

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (track == null)
                    continue;

                if (track is CameraBindingTrack cameraBindingTrack)
                {
                    string bindingId = GetBindingIdentifier(cameraBindingTrack);
                    if (string.IsNullOrWhiteSpace(bindingId) == false && bindingIds.Contains(bindingId) == false)
                        bindingIds.Add(bindingId);
                }

                if (track is SequenceBindingTrackBase bindingTrackBase)
                    CollectCameraBindingIds(bindingTrackBase.ChildTracks, bindingIds);
            }
        }
    }
}