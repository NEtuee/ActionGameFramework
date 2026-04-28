using System;
using UnityEngine;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "GimmickData", menuName = "Scriptable Objects/GimmickData")]
    public class GimmickData : ScriptableObject
    {
        public string _name = "New Gimmick";
        public uint[] _tags = null;
        public GimmickStateData[] _states = null;
        public GimmickEventInfo[] _gimmickEvents = null;
        public ActorBranchInfo[] _branches = null;
        public int _defaultStateIndex = 0;
        public CustomValueData[] _customValues = null;

        [Tooltip("연결된 XML 파일. XML 파일이 수정되면 자동으로 GimmickData가 갱신됩니다.")]
        public TextAsset _sourceXmlFile = null;

        [HideInInspector]
        public uint _lastXmlHash = 0;

        public void Clear()
        {
            _name = "";
            _tags = null;
            _states = null;
            _gimmickEvents = null;
            _branches = null;
            _defaultStateIndex = 0;
            _customValues = null;
        }
    }
}
