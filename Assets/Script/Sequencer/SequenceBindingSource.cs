using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class SequenceBindingReference
    {
        public string _bindingKey = string.Empty;
        public UnityEngine.Object _targetObject = null;
    }

    public sealed class SequenceBindingSource : MonoBehaviour
    {
        [SerializeField]
        private SequenceBindingReference[] _bindings = Array.Empty<SequenceBindingReference>();

        public SequenceBindingReference[] Bindings => _bindings;

        public SequenceBindingSet BuildBindingSet(SequenceBindingSet bindingSet = null)
        {
            SequenceBindingSet targetBindingSet = bindingSet ?? new SequenceBindingSet();
            if (_bindings == null || _bindings.Length == 0)
                return targetBindingSet;

            for (int i = 0; i < _bindings.Length; i++)
            {
                SequenceBindingReference bindingReference = _bindings[i];
                if (bindingReference == null)
                    continue;
                if (string.IsNullOrWhiteSpace(bindingReference._bindingKey))
                    continue;
                if (bindingReference._targetObject == null)
                    continue;

                if (IsSupportedBindingTarget(bindingReference._targetObject) == false)
                {
                    Debug.LogError($"SequenceBindingSource on '{name}' has unsupported target type '{bindingReference._targetObject.GetType().Name}' for key '{bindingReference._bindingKey}'. Only GameObject and ActorBase are allowed.", this);
                    continue;
                }

                targetBindingSet.SetBinding(bindingReference._bindingKey, bindingReference._targetObject);
            }

            return targetBindingSet;
        }

        private static bool IsSupportedBindingTarget(UnityEngine.Object targetObject)
        {
            return targetObject is GameObject || targetObject is ActorBase;
        }
    }
}