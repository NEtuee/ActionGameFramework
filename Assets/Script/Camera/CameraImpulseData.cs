using UnityEngine;
using Unity.Cinemachine;
using System;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "CameraImpulseData", menuName = "Scriptable Objects/CameraImpulseData")]
public class CameraImpulseData : ScriptableObject
{
    [Serializable]
    public struct ImpulseData
    {
        public string _name;
        public CinemachineImpulseDefinition _impulseDefinition;
    }

    [Header("Impulse Definition")]
    public List<ImpulseData> _impulseDataList = new List<ImpulseData>();

    public CinemachineImpulseDefinition FindImpulseDefinition(string name)
    {
        foreach (var impulseData in _impulseDataList)
        {
            if (impulseData._name == name)
                return impulseData._impulseDefinition;
        }
        return null;
    }
}