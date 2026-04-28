using UnityEngine;
using System;
using Unity.Mathematics;

namespace GameFramework
{
[Serializable]
public struct AllyInfoSet
{
    public string _name;
    public TargetType _targetType;
    public AllyInfoSet(string name, TargetType targetType)
    {
        _name = name;
        _targetType = targetType;
    }
}

[Serializable]
public class AllyInfo
{
    public string _name = "New AllyInfo";
    public AllyInfoSet[] _allyInfoSet = new AllyInfoSet[0];

    public bool IsAllyTargetType(string name, TargetType targetType)
    {
        foreach (var info in _allyInfoSet)
        {
            if(info._name == name)
                return info._targetType == targetType;
        }

        // 없으면 Neutral 처리
        return targetType == TargetType.Neutral;
    }
}

[CreateAssetMenu(fileName = "AllyInfoData", menuName = "Scriptable Objects/AllyInfoData")]
public class AllyInfoData : ScriptableObject
{
    public AllyInfo[] _allyInfo = null;

    public AllyInfo FindAllyInfo(string name)
    {
        foreach(var info in _allyInfo)
        {
            if(info._name == name)
                return info;
        }

        return null;
    }
}
}