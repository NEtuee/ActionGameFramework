using System;
using UnityEngine;

namespace GameFramework
{
    public enum SkillProcessorType
    {
        None,
        SpinProjectile,
    }

    [Serializable]
    public class SkillInfo
    {
        [Serializable]
        public struct SkillGameEventData
        {
            public uint _registryID;
            [SerializeReference] public GameEventDataBase[] _gameEventDatas;
        }

        public string _name;
        public bool _isEquipSkill = false;
        public Sprite _skillIcon = null;
        public float _cooltimeSeconds = 0f;
        public SkillProcessorType _skillProcessorType = SkillProcessorType.None;
        public uint[] _buffKeyHashes = null;

#if UNITY_EDITOR
        [SerializeField] public string[] _buffKeys = null;
#endif

        // Key: GameEventRegistryID
        public SkillGameEventData[] _skillEvents = null;
    }

    [CreateAssetMenu(fileName = "SkillInfoData", menuName = "Scriptable Objects/SkillInfoData")]
    public class SkillInfoData : ScriptableObject
    {
        public SkillInfo[] _skills = null;

#if UNITY_EDITOR
        [Tooltip("연결된 XML 파일. XML 파일이 수정되면 자동으로 SkillInfoData가 갱신됩니다.")]
        public TextAsset _sourceXmlFile = null;

        [HideInInspector]
        public uint _lastXmlHash = 0;

        public void Clear()
        {
            _skills = null;
        }
#endif

        public SkillInfo FindSkillInfo(string name)
        {
            if (_skills == null || string.IsNullOrWhiteSpace(name))
                return null;

            for (int i = 0; i < _skills.Length; i++)
            {
                SkillInfo skillInfo = _skills[i];
                if (skillInfo == null)
                    continue;

                if (skillInfo._name == name)
                    return skillInfo;
            }

            return null;
        }
    }
}