using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "NewPhysicsMaterialData", menuName = "Scriptable Objects/Physics Material Data")]
    public sealed class PhysicsMaterialData : ScriptableObject
    {
        [Serializable]
        public sealed class PhysicsMaterial
        {
            [Tooltip("Unique key used by tiles (ex: 'Ice', 'Mud').")]
            [SerializeField] private string _key = string.Empty;

            [Header("Options")]
            [Min(0f)]
            [SerializeField] private float _friction = 0.5f;
            [Min(0f)]
            [SerializeField] private float _bounce = 0.0f;

            public string Key => _key;
            public float Friction => _friction;
            public float Bounce => _bounce;
        }

        [Header("Materials")]
        [SerializeField] private List<PhysicsMaterial> _materials = new List<PhysicsMaterial>();

        public static readonly string _defaultMaterialKey = "Default";

        public IReadOnlyList<PhysicsMaterial> Materials => _materials;

        public PhysicsMaterial GetDefaultMaterial()
        {
            PhysicsMaterial material;
            if (TryGetMaterial(_defaultMaterialKey, out material))
                return material;

            return null;
        }

        public bool TryGetMaterial(string key, out PhysicsMaterial material)
        {
            material = null;
            if (string.IsNullOrEmpty(key))
                return false;

            if (_materials == null)
                return false;

            for (int i = 0; i < _materials.Count; i++)
            {
                var mat = _materials[i];
                if (mat == null)
                    continue;

                if (string.Equals(mat.Key, key, StringComparison.Ordinal))
                {
                    material = mat;
                    return true;
                }
            }

            return false;
        }
    }
}
