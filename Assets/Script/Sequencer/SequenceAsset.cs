using System;
using UnityEngine;

namespace GameFramework
{
    public enum SequenceType
    {
        Room,
        Narrative,
    }

    public enum SequenceOwnedPrefabLoadMode
    {
        OnDemand,
        Preload,
    }

    [CreateAssetMenu(fileName = "SequenceAsset", menuName = "Scriptable Objects/Sequencer/SequenceAsset")]
    public sealed class SequenceAsset : ScriptableObject
    {
        public string _name = "New Sequence";
        public SequenceType _sequenceType = SequenceType.Room;
        public WorldMapData _worldMapData = null;
        public int _roomId = -1;
        [Min(0.1f)]
        public float _length = 5f;
        public bool _loop = false;
        public GameObject _ownedPrefab = null;
        public SequenceOwnedPrefabLoadMode _ownedPrefabLoadMode = SequenceOwnedPrefabLoadMode.OnDemand;
        public CharacterSpawnEntry[] _characterSpawns = Array.Empty<CharacterSpawnEntry>();
        [SerializeReference]
        private SequenceTrackBase[] _tracks = null;

        public GameObject OwnedPrefab => _ownedPrefab;
        public CharacterSpawnEntry[] CharacterSpawns => _characterSpawns;
        public SequenceTrackBase[] Tracks => _tracks;

        public float GetDuration()
        {
            return Mathf.Max(0.1f, _length);
        }

        public void AssignRuntimeData(
            string sequenceName,
            SequenceType sequenceType,
            WorldMapData worldMapData,
            int roomId,
            float length,
            bool loop,
            GameObject ownedPrefab,
            SequenceOwnedPrefabLoadMode ownedPrefabLoadMode,
            CharacterSpawnEntry[] characterSpawns,
            SequenceTrackBase[] tracks)
        {
            _name = string.IsNullOrWhiteSpace(sequenceName) ? "Runtime Sequence" : sequenceName;
            _sequenceType = sequenceType;
            _worldMapData = worldMapData;
            _roomId = roomId;
            _length = Mathf.Max(0.1f, length);
            _loop = loop;
            _ownedPrefab = ownedPrefab;
            _ownedPrefabLoadMode = ownedPrefabLoadMode;
            _characterSpawns = characterSpawns ?? Array.Empty<CharacterSpawnEntry>();
            _tracks = tracks ?? Array.Empty<SequenceTrackBase>();
        }
    }
}
