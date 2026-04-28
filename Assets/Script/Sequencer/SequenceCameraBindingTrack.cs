using System;
using Unity.Cinemachine;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class CameraBindingTrack : SequenceBindingTrackBase
    {
        public CameraBindingTrack()
        {
            _name = "Camera Binding";
            _bindingTargetType = SequenceBindingTargetType.GameObject;
        }

        public override bool TryResolveBinding(SequenceContext context, out object bindingValue)
        {
            bindingValue = null;
            if (context == null)
                return false;
            if (string.IsNullOrWhiteSpace(_bindingKey))
                return false;
            if (context.TryResolveRawBinding(_bindingKey, out object rawBindingValue) == false)
                return false;
            if (SequenceBindingUtility.TryConvertBinding(rawBindingValue, out GameObject targetGameObject) == false)
                return false;
            if (targetGameObject == null)
                return false;

            if (targetGameObject.GetComponent<CinemachineCamera>() == null)
            {
                if (_optional == false)
                    Debug.LogWarning($"CameraBindingTrack could not find a CinemachineCamera on '{targetGameObject.name}'.", targetGameObject);

                return false;
            }

            bindingValue = targetGameObject;
            return true;
        }
    }
}