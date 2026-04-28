using System;
using UnityEngine;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "ActionData", menuName = "Scriptable Objects/ActionData")]
    public class ActionData : ScriptableObject
    {
        [Serializable]
        public struct ActionEventRegistryData
        {
            public uint _registryID;
            [SerializeReference] public GameEventDataBase[] _gameEventDatas;
        }

        public string _name = "New Action";
        public SpriteSheetPack _spriteSheetPack = null;
        public ActionStateData[] _actionStates = null;
        public int _defaultStateIndex = 0;
        public ActorBranchInfo[] _branches = null;
        public CustomValueData[] _actionValues = null;
        public ActionEventRegistryData[] _actionEventRegistries = null;

        [Tooltip("연결된 XML 파일. XML 파일이 수정되면 자동으로 ActionData가 갱신됩니다.")]
        public TextAsset _sourceXmlFile = null;

        [HideInInspector]
        public uint _lastXmlHash = 0;

        public void Clear()
        {
            _name = "";
            _spriteSheetPack = null;
            _actionStates = null;
            _defaultStateIndex = 0;
            _branches = null;
            _actionValues = null;
            _actionEventRegistries = null;
        }
    }
}