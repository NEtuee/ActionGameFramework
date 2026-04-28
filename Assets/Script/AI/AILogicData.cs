using UnityEngine;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "AILogicData", menuName = "Scriptable Objects/AILogicData")]
    public class AILogicData : ScriptableObject
    {
        public string _name = "New Logic";
        public AISignalData[] _globalSignalData = null;
        public AILogicStateData[] _logicStates = null;
        public int _defaultStateIndex = 0;
        public CustomValueData[] _logicValues = null;

        /// <summary>
        /// XML 자동 갱신용 소스 파일 (Editor 전용)
        /// </summary>
        public TextAsset _sourceXmlFile = null;

        [HideInInspector]
        public uint _lastXmlHash = 0;

        public void Clear()
        {
            _name = "";
            _globalSignalData = null;
            _logicStates = null;
            _defaultStateIndex = 0;
            _logicValues = null;
            _lastXmlHash = 0;
        }
    }


}