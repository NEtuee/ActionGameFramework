using System;
using Unity.Cinemachine;
using UnityEngine;

namespace GameFramework
{
    public enum SequenceCameraSourceType
    {
        SequenceBinding,
        ExternalBinding,
        ActiveExternal,
    }

    [Serializable]
    public sealed class CameraControlClip : SequenceClipBase
    {
        public SequenceCameraSourceType _cameraSourceType = SequenceCameraSourceType.SequenceBinding;
        public string _cameraBindingId = string.Empty;
        public string _externalBindingKey = string.Empty;

        public bool UsesExternalCamera => _cameraSourceType == SequenceCameraSourceType.ActiveExternal || _cameraSourceType == SequenceCameraSourceType.ExternalBinding;

        public string GetDisplayLabel()
        {
            if (UsesExternalCamera)
                return "External Camera";

            return string.IsNullOrWhiteSpace(_cameraBindingId) ? "Sequence Camera" : _cameraBindingId;
        }
    }

    [Serializable]
    public sealed class CameraControlTrack : SequenceTrackBase
    {
        private const double kBlendTimeEpsilon = 0.000001d;

        [SerializeField]
        private CameraControlClip[] _clips = null;

        public CameraControlClip[] Clips => _clips;

        public CameraControlTrack()
        {
            _name = "Camera Control";
        }

        public override float GetTrackEndTime()
        {
            CameraControlClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return 0f;

            double endTime = 0d;
            for (int i = 0; i < clips.Length; i++)
            {
                CameraControlClip clip = clips[i];
                if (clip == null)
                    continue;

                endTime = Math.Max(endTime, clip.EndTime);
            }

            return (float)endTime;
        }

        public override void Evaluate(SequenceContext context, double previousTime, double currentTime)
        {
            if (context?._player == null)
                return;

            if (TryBuildOverrideState(context, currentTime, out ICinemachineCamera fromCamera, out ICinemachineCamera toCamera, out float toWeight) == false)
            {
                SequenceCameraOverrideService.ReleaseOverride(context._player);
                return;
            }

            SequenceCameraOverrideService.ApplyOverride(context._player, fromCamera, toCamera, toWeight);
        }

        public override void Complete(SequenceContext context, double sequenceTime, SequencePlaybackDirection direction)
        {
            ReleaseOverride(context);
        }

        public override void Stop(SequenceContext context, double currentTime)
        {
            ReleaseOverride(context);
        }

        private static void ReleaseOverride(SequenceContext context)
        {
            if (context?._player == null)
                return;

            SequenceCameraOverrideService.ReleaseOverride(context._player);
        }

        private bool TryBuildOverrideState(SequenceContext context, double currentTime, out ICinemachineCamera fromCamera, out ICinemachineCamera toCamera, out float toWeight)
        {
            fromCamera = null;
            toCamera = null;
            toWeight = 0f;
            bool excludeForwardClipStartsAtCurrentTime = context != null && context._excludeForwardClipStartsAtCurrentTime;

            CameraControlClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return false;

            CameraControlClip incomingClip = null;
            CameraControlClip outgoingClip = null;
            for (int i = 0; i < clips.Length; i++)
            {
                CameraControlClip clip = clips[i];
                if (clip == null || clip.HasDuration == false || clip.IsTimeInRange(currentTime, excludeForwardClipStartsAtCurrentTime) == false)
                    continue;

                if (incomingClip == null || clip.StartTime > incomingClip.StartTime)
                {
                    outgoingClip = incomingClip;
                    incomingClip = clip;
                    continue;
                }

                if (outgoingClip == null || clip.StartTime > outgoingClip.StartTime)
                    outgoingClip = clip;
            }

            if (incomingClip == null)
                return false;
            if (TryResolveClipCamera(context, incomingClip, out ICinemachineCamera incomingCamera) == false)
                return false;

            if (outgoingClip == null || TryResolveClipCamera(context, outgoingClip, out ICinemachineCamera outgoingCamera) == false)
            {
                fromCamera = incomingCamera;
                toCamera = incomingCamera;
                toWeight = 1f;
                return true;
            }

            double blendStartTime = incomingClip.StartTime;
            double blendEndTime = Math.Min(incomingClip.EndTime, outgoingClip.EndTime);
            if (blendEndTime <= blendStartTime + kBlendTimeEpsilon)
            {
                fromCamera = incomingCamera;
                toCamera = incomingCamera;
                toWeight = 1f;
                return true;
            }

            float blendWeight = Mathf.InverseLerp((float)blendStartTime, (float)blendEndTime, (float)currentTime);
            fromCamera = outgoingCamera;
            toCamera = incomingCamera;
            toWeight = blendWeight;
            return true;
        }

        private bool TryResolveClipCamera(SequenceContext context, CameraControlClip clip, out ICinemachineCamera camera)
        {
            camera = null;
            if (context == null || clip == null)
                return false;

            switch (clip._cameraSourceType)
            {
                case SequenceCameraSourceType.SequenceBinding:
                    return TryResolveSequenceBoundCamera(context, clip._cameraBindingId, out camera);
                case SequenceCameraSourceType.ExternalBinding:
                case SequenceCameraSourceType.ActiveExternal:
                    camera = SequenceCameraOverrideService.CaptureExternalCamera(context._player);
                    return camera != null;
                default:
                    return false;
            }
        }

        private static bool TryResolveSequenceBoundCamera(SequenceContext context, string bindingId, out ICinemachineCamera camera)
        {
            camera = null;
            if (context?._sequenceAsset == null)
                return false;
            if (string.IsNullOrWhiteSpace(bindingId))
                return false;
            if (SequenceBindingTrackLookup.TryFindCameraBindingTrack(context._sequenceAsset, bindingId, out CameraBindingTrack bindingTrack) == false)
                return false;
            if (bindingTrack.TryResolveBinding(context, out object bindingValue) == false)
                return false;

            return TryConvertToCinemachineCamera(bindingValue, out camera);
        }

        private static bool TryConvertToCinemachineCamera(object bindingValue, out ICinemachineCamera camera)
        {
            camera = null;
            if (bindingValue == null)
                return false;

            if (bindingValue is ICinemachineCamera cinemachineCamera)
            {
                camera = cinemachineCamera;
                return true;
            }

            if (bindingValue is GameObject gameObject)
            {
                camera = gameObject.GetComponent<CinemachineCamera>();
                return camera != null;
            }

            return false;
        }
    }
}