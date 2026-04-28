using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace GameFramework
{
    internal static class SequenceCameraOverrideService
    {
        private const int kOverridePriority = 1000;

        private sealed class SequenceCameraOverrideState
        {
            public CinemachineBrain _brain = null;
            public int _overrideId = -1;
            public ICinemachineCamera _externalCamera = null;
        }

        private static readonly Dictionary<SequencerPlayer, SequenceCameraOverrideState> s_overrideStates = new Dictionary<SequencerPlayer, SequenceCameraOverrideState>();

        public static ICinemachineCamera GetExternalCamera(SequencerPlayer player)
        {
            if (player == null)
                return null;

            return s_overrideStates.TryGetValue(player, out SequenceCameraOverrideState state)
                ? state._externalCamera
                : null;
        }

        public static ICinemachineCamera CaptureExternalCamera(SequencerPlayer player)
        {
            if (player == null)
                return null;

            ICinemachineCamera externalCamera = ResolveExternalCamera();
            if (externalCamera == null)
                return null;

            SequenceCameraOverrideState state = GetOrCreateState(player);
            CinemachineBrain brain = ResolveBrain();
            if (state._brain != brain && state._overrideId < 0)
                state._brain = brain;

            if (state._externalCamera == null)
                state._externalCamera = externalCamera;

            return state._externalCamera;
        }

        public static void ApplyOverride(SequencerPlayer player, ICinemachineCamera fromCamera, ICinemachineCamera toCamera, float toWeight)
        {
            if (player == null)
                return;

            if (fromCamera == null && toCamera == null)
            {
                ReleaseOverride(player);
                return;
            }

            CinemachineBrain brain = ResolveBrain();
            if (brain == null)
                return;

            SequenceCameraOverrideState state = GetOrCreateState(player);
            if (state._brain != brain)
            {
                ReleaseState(state);
                state._brain = brain;
                state._externalCamera = ResolveExternalCamera();
            }
            else if (state._externalCamera == null)
            {
                state._externalCamera = ResolveExternalCamera();
            }

            NormalizeOverrideCameras(fromCamera, toCamera, toWeight, out ICinemachineCamera normalizedFromCamera, out ICinemachineCamera normalizedToCamera, out float normalizedWeight);
            state._overrideId = brain.SetCameraOverride(state._overrideId, kOverridePriority, normalizedFromCamera, normalizedToCamera, normalizedWeight, -1f);
        }

        public static void ReleaseOverride(SequencerPlayer player)
        {
            if (player == null)
                return;

            if (s_overrideStates.TryGetValue(player, out SequenceCameraOverrideState state) == false)
                return;

            ReleaseState(state);
            s_overrideStates.Remove(player);
        }

        private static SequenceCameraOverrideState GetOrCreateState(SequencerPlayer player)
        {
            if (s_overrideStates.TryGetValue(player, out SequenceCameraOverrideState state))
                return state;

            state = new SequenceCameraOverrideState();
            s_overrideStates.Add(player, state);
            return state;
        }

        private static void ReleaseState(SequenceCameraOverrideState state)
        {
            if (state == null)
                return;

            if (state._brain != null && state._overrideId >= 0)
                state._brain.ReleaseCameraOverride(state._overrideId);

            state._brain = null;
            state._overrideId = -1;
            state._externalCamera = null;
        }

        private static void NormalizeOverrideCameras(ICinemachineCamera fromCamera, ICinemachineCamera toCamera, float toWeight, out ICinemachineCamera normalizedFromCamera, out ICinemachineCamera normalizedToCamera, out float normalizedWeight)
        {
            normalizedWeight = 0f;
            normalizedFromCamera = fromCamera;
            normalizedToCamera = toCamera;

            if (fromCamera == null && toCamera != null)
            {
                normalizedFromCamera = toCamera;
                normalizedToCamera = toCamera;
                normalizedWeight = 1f;
                return;
            }

            if (fromCamera != null && toCamera == null)
            {
                normalizedFromCamera = fromCamera;
                normalizedToCamera = fromCamera;
                normalizedWeight = 0f;
                return;
            }

            if (fromCamera == null && toCamera == null)
            {
                normalizedWeight = 0f;
                return;
            }

            if (ReferenceEquals(fromCamera, toCamera))
            {
                normalizedWeight = 1f;
                return;
            }

            normalizedWeight = Mathf.Clamp01(toWeight);
        }

        private static CinemachineBrain ResolveBrain()
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                CinemachineBrain brain = mainCamera.GetComponent<CinemachineBrain>();
                if (brain != null)
                    return brain;
            }

            int activeBrainCount = CinemachineBrain.ActiveBrainCount;
            if (activeBrainCount > 0)
                return CinemachineBrain.GetActiveBrain(0);

            return null;
        }

        private static ICinemachineCamera ResolveExternalCamera()
        {
            GameObject gameCameraObject = GameObject.FindGameObjectWithTag("GameCamera");
            if (gameCameraObject != null)
            {
                CinemachineCamera gameCamera = gameCameraObject.GetComponent<CinemachineCamera>();
                if (gameCamera != null)
                    return gameCamera;
            }

            CinemachineBrain brain = ResolveBrain();
            if (brain?.ActiveVirtualCamera != null)
                return brain.ActiveVirtualCamera;

            return null;
        }
    }
}