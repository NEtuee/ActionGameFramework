using UnityEngine;
using System;

namespace GameFramework
{
    public enum ActorNavigationType
    {
        Ground,
        Air,
    }

    [Serializable]
    public class CharacterInfo
    {
        public string _name = "New Character";
        public ActionData _actionData = null;
        public AIData _aiData = null;
        public ActorNavigationType _navigationType = ActorNavigationType.Ground;
        public StatusDataEntry[] _statusDatas = null;
        [KeySelector(KeySelectorIds.AllyInfo)] public string _allyInfoDataName = "";
        [KeySelector(KeySelectorIds.PhysicsMaterial)] public string _physicsMaterialKey = "Default";
        public Vector2 _capsuleSize = new Vector2(0.5f, 2f);
        public GameObject _renderPrefab = null;
        [KeySelector(KeySelectorIds.EquipmentSlotProfile)] public string _equipmentSlotProfileKey = "";
        [HideInInspector] public uint _equipmentSlotProfileKeyHash = 0u;
        [KeySelector(KeySelectorIds.ItemDropTable)] public string _dropTableKey = "";
        [HideInInspector] public uint _dropTableKeyHash = 0u;
        [KeySelector(KeySelectorIds.SkillInfo)] public string[] _spawnSkillNames = new string[0];
        [KeySelector(KeySelectorIds.SkillInfo)] public string _contactAttackSkillName = "";

        public string[] _summonCharacterNames = new string[0];

    #if UNITY_EDITOR
        public string[] _interactionKeyStrings = new string[0];
    #endif
        [HideInInspector] public uint[] _interactionKeyHashes = new uint[0];

        public void NormalizeCapsuleSize()
        {
            float radius = Mathf.Max(0.01f, _capsuleSize.x);
            float height = Mathf.Max(0.01f, _capsuleSize.y);

            _capsuleSize = new Vector2(radius, Mathf.Max(height, radius * 2f));
        }
    }

    [CreateAssetMenu(fileName = "CharacterInfoData", menuName = "Scriptable Objects/CharacterInfoData")]
    public class CharacterInfoData : ScriptableObject
    {
        public CharacterInfo[] _characterInfos = null;

        public CharacterInfo FindCharacterInfo(string name)
        {
            foreach (var info in _characterInfos)
            {
                if (info._name == name)
                    return info;
            }
            return null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_characterInfos == null)
                return;

            foreach (var info in _characterInfos)
            {
                if (info == null)
                    continue;

                info.NormalizeCapsuleSize();

                info._equipmentSlotProfileKeyHash = string.IsNullOrWhiteSpace(info._equipmentSlotProfileKey)
                    ? 0u
                    : MathEx.ComputeHash(info._equipmentSlotProfileKey);

                info._dropTableKeyHash = string.IsNullOrWhiteSpace(info._dropTableKey)
                    ? 0u
                    : MathEx.ComputeHash(info._dropTableKey);

                var keys = info._interactionKeyStrings;
                if (keys == null || keys.Length == 0)
                {
                    info._interactionKeyHashes = new uint[0];
                    continue;
                }

                uint[] hashes = new uint[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    string key = keys[i];
                    if (string.IsNullOrEmpty(key))
                    {
                        hashes[i] = 0u;
                        continue;
                    }

                    if (!uint.TryParse(key, out hashes[i]))
                        hashes[i] = MathEx.ComputeHash(key);
                }

                info._interactionKeyHashes = hashes;
            }
        }
#endif
    }
}