using UnityEngine;
using System;

namespace GameFramework
{
    [Serializable]
    public class SocketFrameData
    {
        public Vector2 _position;
        public float _rotation;
    }

    [Serializable]
    public class SpriteAnimationSocketData
    {
        public string _name;
        public SocketFrameData[] _sockets;
    }

    [Serializable]
    public class SpriteSheetAnimationData
    {
        public string _name = "New Animation";
        public Sprite[] _sprites = null;
        public float[] _durations = null;
        public SpriteAnimationSocketData[] _sockets = null;
        public int _playCount = 1; // 0이면 무한반복인데 일단 허용 안함
        public bool _flip = false;

        public SocketFrameData GetSocketFrameData(string socketName, int frameIndex)
        {
            if (_sockets == null)
                return null;

            foreach (var socket in _sockets)
            {
                if (socket._name == socketName)
                {
                    if (frameIndex >= 0 && frameIndex < socket._sockets.Length)
                        return socket._sockets[frameIndex];
                    else
                        return null;
                }
            }
            return null;
        }

        public float getTotalDuration()
        {
            float total = 0f;
            foreach (var duration in _durations)
            {
                total += duration;
            }
            return total;
        }

        public bool isValid()
        {
            return _sprites != null && _durations != null && _sprites.Length > 0 && _durations.Length > 0 && _sprites.Length == _durations.Length;
        }
    }

    [CreateAssetMenu(fileName = "SpriteSheetPack", menuName = "Scriptable Objects/SpriteSheetPack")]
    public class SpriteSheetPack : ScriptableObject
    {
        [SerializeField] public SpriteSheetAnimationData[] _spriteSheetAnimations;

        public SpriteSheetAnimationData FindAnimationData(string name)
        {
            foreach (var anim in _spriteSheetAnimations)
            {
                if (anim._name == name)
                    return anim;
            }
            return null;
        }
    }
}