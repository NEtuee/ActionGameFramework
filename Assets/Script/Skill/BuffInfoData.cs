using UnityEngine;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "BuffInfoData", menuName = "Scriptable Objects/BuffInfoData")]
    public class BuffInfoData : ScriptableObject
    {
        [SerializeReference] public BuffInfo[] _buffs = null;

        public BuffInfo FindBuffInfo(uint buffKeyHash)
        {
            if (_buffs == null)
                return null;

            for (int i = 0; i < _buffs.Length; i++)
            {
                BuffInfo buffInfo = _buffs[i];
                if (buffInfo == null)
                    continue;

                if (buffInfo._buffKeyHash == buffKeyHash)
                    return buffInfo;
            }

            return null;
        }
    }
}
