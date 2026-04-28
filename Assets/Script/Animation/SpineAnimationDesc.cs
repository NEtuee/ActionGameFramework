using System;
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public class SpineSocketData
    {
        public string _name = "NewSocket";
        public string _boneName = string.Empty;
        public Vector2 _positionOffset = Vector2.zero;
        public bool _followBoneRotation = true;
        public float _rotationOffset = 0f;

        public float GetSkeletonRotationZ(Bone bone)
        {
            float boneRotation = (_followBoneRotation && bone != null) ? bone.WorldRotationX : 0f;
            return boneRotation + _rotationOffset;
        }

        public Vector2 GetSkeletonPosition(Bone bone)
        {
            if (bone == null)
                return _positionOffset;

            if (_followBoneRotation == false)
                return new Vector2(bone.WorldX + _positionOffset.x, bone.WorldY + _positionOffset.y);

            return new Vector2(
                bone.WorldX + (bone.A * _positionOffset.x) + (bone.B * _positionOffset.y),
                bone.WorldY + (bone.C * _positionOffset.x) + (bone.D * _positionOffset.y));
        }

        public void SetPositionOffsetFromSkeletonPosition(Bone bone, Vector2 skeletonPosition)
        {
            if (bone == null)
            {
                _positionOffset = skeletonPosition;
                return;
            }

            float deltaX = skeletonPosition.x - bone.WorldX;
            float deltaY = skeletonPosition.y - bone.WorldY;
            if (_followBoneRotation == false)
            {
                _positionOffset = new Vector2(deltaX, deltaY);
                return;
            }

            float determinant = (bone.A * bone.D) - (bone.B * bone.C);
            if (Mathf.Approximately(determinant, 0f))
            {
                _positionOffset = Vector2.zero;
                return;
            }

            float offsetX = ((bone.D * deltaX) - (bone.B * deltaY)) / determinant;
            float offsetY = ((-bone.C * deltaX) + (bone.A * deltaY)) / determinant;
            _positionOffset = new Vector2(offsetX, offsetY);
        }

        public void SetRotationOffsetFromSkeletonRotation(Bone bone, float skeletonRotationZ)
        {
            float boneRotation = (_followBoneRotation && bone != null) ? bone.WorldRotationX : 0f;
            _rotationOffset = Mathf.DeltaAngle(0f, skeletonRotationZ - boneRotation);
        }
    }

    public class SpineAnimationDesc : MonoBehaviour
    {
        public bool _defaultFlip = false;
        [SerializeField] private List<SpineSocketData> _sockets = new List<SpineSocketData>();

        public IReadOnlyList<SpineSocketData> _Sockets => _sockets;

        public SpineSocketData FindSocket(string socketName)
        {
            if (string.IsNullOrEmpty(socketName) || _sockets == null)
                return null;

            for (int i = 0; i < _sockets.Count; i++)
            {
                SpineSocketData socketData = _sockets[i];
                if (socketData == null || socketData._name != socketName)
                    continue;

                return socketData;
            }

            return null;
        }

        public bool HasSocketName(string socketName)
        {
            return FindSocket(socketName) != null;
        }

        public SkeletonAnimation FindSkeletonAnimation()
        {
            return GetComponentInChildren<SkeletonAnimation>(true);
        }

        public SkeletonData GetSkeletonData()
        {
            SkeletonAnimation skeletonAnimation = FindSkeletonAnimation();
            if (skeletonAnimation == null)
                return null;

            SkeletonDataAsset skeletonDataAsset = skeletonAnimation.SkeletonDataAsset;
            if (skeletonDataAsset != null)
                return skeletonDataAsset.GetSkeletonData(true);

            Skeleton skeleton = skeletonAnimation.Skeleton;
            if (skeleton != null && skeleton.Data != null)
                return skeleton.Data;

            return null;
        }
    }
}