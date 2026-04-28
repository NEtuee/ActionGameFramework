using UnityEngine;


namespace GameFramework
{
    [CreateAssetMenu(fileName = "AIData", menuName = "Scriptable Objects/AIData")]
    public class AIData : ScriptableObject
    {
        public string _name = "New AI";
        public AISignalData[] _globalSignalData = null;
        public AIStateData[] _aiStates = null;
        public int _defaultStateIndex = 0;
        public CustomValueData[] _aiValues = null;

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
            _aiStates = null;
            _defaultStateIndex = 0;
            _aiValues = null;
            _lastXmlHash = 0;
        }
    }


}