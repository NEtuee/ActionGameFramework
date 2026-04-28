using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;
using Unity.Mathematics.Geometry;

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

namespace GameFramework
{
    public enum EasingType
    {
        Linear,
        InQuad,
        OutQuad,
        InOutQuad,
        InCubic,
        OutCubic,
        InOutCubic,
        InQuart,
        OutQuart,
        InOutQuart,
        InQuint,
        OutQuint,
        InOutQuint,
        InSine,
        OutSine,
        InOutSine,
        InExpo,
        OutExpo,
        InOutExpo,
        InCirc,
        OutCirc,
        InOutCirc,
        InElastic,
        OutElastic,
        InOutElastic,
        InBack,
        OutBack,
        InOutBack,
        InBounce,
        OutBounce,
        InOutBounce,
    }

    public static class MathEx
    {
        private const float kEpsilon = 0.0000001f;
        private const string kHashToStringTableResourcePath = "Debug/HashToStringTable";
        private const string kHashToStringTableEditorAssetPath = "Assets/Resources/Debug/HashToStringTable.xml";
        private const int kMaxHashDebugStringLength = 256;

        private static readonly Dictionary<uint, string> _hashToStringMap = new Dictionary<uint, string>();
        private static bool _isHashToStringTableLoaded = false;

    #if UNITY_EDITOR
        private static bool _isHashToStringTableDirty = false;
    #endif

        public static float Damp(float a, float b, float lambda, float deltaTime)
        {
            return Mathf.Lerp(a, b, 1.0f - Mathf.Exp(-lambda * deltaTime));
        }

        public static Vector2 Damp(Vector2 a, Vector2 b, float lambda, float deltaTime)
        {
            return Vector2.Lerp(a, b, 1.0f - Mathf.Exp(-lambda * deltaTime));
        }

        public static Vector3 Damp(Vector3 a, Vector3 b, float lambda, float deltaTime)
        {
            return Vector3.Lerp(a, b, 1.0f - Mathf.Exp(-lambda * deltaTime));
        }

        //https://andrewlock.net/why-is-string-gethashcode-different-each-time-i-run-my-program-in-net-core/
        public static uint ComputeHash(this string str)
        {
            unchecked
            {
                uint hash1 = (5381 << 16) + 5381;
                uint hash2 = hash1;

                for (int i = 0; i < str.Length; i += 2)
                {
                    hash1 = ((hash1 << 5) + hash1) ^ str[i];
                    if (i == str.Length - 1)
                        break;
                    hash2 = ((hash2 << 5) + hash2) ^ str[i + 1];
                }

                uint hash = hash1 + (hash2 * 1566083941);
                RegisterHashString(hash, str);
                return hash;
            }
        }

        public static bool TryGetStringFromHash(uint hash, out string value)
        {
            EnsureHashToStringTableLoaded();
            return _hashToStringMap.TryGetValue(hash, out value);
        }

        public static string HashToString(uint hash)
        {
            return TryGetStringFromHash(hash, out string value)
                ? value
                : hash.ToString(CultureInfo.InvariantCulture);
        }

        private static void EnsureHashToStringTableLoaded()
        {
            if (_isHashToStringTableLoaded)
                return;

            _isHashToStringTableLoaded = true;

#if UNITY_EDITOR
            if (TryLoadEditorHashToStringTable())
                return;
#endif

            TextAsset tableAsset = Resources.Load<TextAsset>(kHashToStringTableResourcePath);
            if (tableAsset == null || string.IsNullOrWhiteSpace(tableAsset.text))
                return;

            LoadHashToStringTableXml(tableAsset.text);
        }

#if UNITY_EDITOR
        private static bool TryLoadEditorHashToStringTable()
        {
            TextAsset tableAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(kHashToStringTableEditorAssetPath);
            if (tableAsset != null && string.IsNullOrWhiteSpace(tableAsset.text) == false)
            {
                LoadHashToStringTableXml(tableAsset.text);
                return true;
            }

            string fullPath = Path.GetFullPath(kHashToStringTableEditorAssetPath);
            if (File.Exists(fullPath) == false)
                return false;

            string xmlText = File.ReadAllText(fullPath);
            if (string.IsNullOrWhiteSpace(xmlText))
                return false;

            LoadHashToStringTableXml(xmlText);
            return true;
        }
#endif

        private static void LoadHashToStringTableXml(string xmlText)
        {
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xmlText);

            XmlNodeList entryNodes = doc.SelectNodes("/HashToStringTable/Entry");
            if (entryNodes == null)
                return;

            foreach (XmlNode entryNode in entryNodes)
            {
                XmlAttributeCollection attributes = entryNode.Attributes;
                if (attributes == null)
                    continue;

                string hashText = attributes["Hash"]?.Value;
                string valueText = attributes["Value"]?.Value;
                if (uint.TryParse(hashText, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint hash) == false)
                    continue;

                RegisterHashString(hash, valueText, false);
            }
        }

        private static void RegisterHashString(uint hash, string value)
        {
            if (ShouldRegisterHashString(value) == false)
                return;

            RegisterHashString(hash, value, true);
        }

        private static void RegisterHashString(uint hash, string value, bool markDirty)
        {
            if (string.IsNullOrEmpty(value))
                return;

            if (_hashToStringMap.TryGetValue(hash, out string savedValue))
            {
                if (savedValue == value)
                    return;

#if UNITY_EDITOR
                Debug.LogWarning($"[MathEx] Hash collision detected. Hash: {hash}, Existing: {savedValue}, Incoming: {value}");
#endif
                return;
            }

            _hashToStringMap.Add(hash, value);

#if UNITY_EDITOR
            if (markDirty)
                _isHashToStringTableDirty = true;
#endif
        }

        private static bool ShouldRegisterHashString(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            if (value.Length > kMaxHashDebugStringLength)
                return false;

            if (value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0)
                return false;

            if (value.IndexOf('<') >= 0 || value.IndexOf('>') >= 0)
                return false;

            return true;
        }

#if UNITY_EDITOR
        public static bool HasHashToStringDebugChanges()
        {
            return _isHashToStringTableDirty;
        }

        public static Dictionary<uint, string> GetHashToStringDebugSnapshot()
        {
            EnsureHashToStringTableLoaded();
            return new Dictionary<uint, string>(_hashToStringMap);
        }

        public static void ClearHashToStringDebugChanges()
        {
            _isHashToStringTableDirty = false;
        }
#endif

        public static float ClampAngle360(float angle)
        {
            angle = angle % 360f;
            if (angle < 0f)
                angle += 360f;
            return angle;
        }

        public static float Normalize(float value)
        {
            return value == 0.0f ? 0.0f : (value >= 0.0f ? 1f : -1f);
        }

        public static float GetAngleFromDirection(Vector2 direction)
        {
            return ClampAngle360(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        public static float Ease(float t, EasingType easingType)
        {
            switch (easingType)
            {
                case EasingType.Linear:
                    return Linear(t);
                case EasingType.InQuad:
                    return InQuad(t);
                case EasingType.OutQuad:
                    return OutQuad(t);
                case EasingType.InOutQuad:
                    return InOutQuad(t);
                case EasingType.InCubic:
                    return InCubic(t);
                case EasingType.OutCubic:
                    return OutCubic(t);
                case EasingType.InOutCubic:
                    return InOutCubic(t);
                case EasingType.InQuart:
                    return InQuart(t);
                case EasingType.OutQuart:
                    return OutQuart(t);
                case EasingType.InOutQuart:
                    return InOutQuart(t);
                case EasingType.InQuint:
                    return InQuint(t);
                case EasingType.OutQuint:
                    return OutQuint(t);
                case EasingType.InOutQuint:
                    return InOutQuint(t);
                case EasingType.InSine:
                    return InSine(t);
                case EasingType.OutSine:
                    return OutSine(t);
                case EasingType.InOutSine:
                    return InOutSine(t);
                case EasingType.InExpo:
                    return InExpo(t);
                case EasingType.OutExpo:
                    return OutExpo(t);
                case EasingType.InOutExpo:
                    return InOutExpo(t);
                case EasingType.InCirc:
                    return InCirc(t);
                case EasingType.OutCirc:
                    return OutCirc(t);
                case EasingType.InOutCirc:
                    return InOutCirc(t);
                case EasingType.InElastic:
                    return InElastic(t);
                case EasingType.OutElastic:
                    return OutElastic(t);
                case EasingType.InOutElastic:
                    return InOutElastic(t);
                case EasingType.InBack:
                    return InBack(t);
                case EasingType.OutBack:
                    return OutBack(t);
                case EasingType.InOutBack:
                    return InOutBack(t);
                case EasingType.InBounce:
                    return InBounce(t);
                case EasingType.OutBounce:
                    return OutBounce(t);
                case EasingType.InOutBounce:
                    return InOutBounce(t);
                default:
                    return t;
            }
        }

        public static float Linear(float t)
        {
            return t;
        }

        public static float InQuad(float t)
        {
            return t * t;
        }

        public static float OutQuad(float t)
        {
            return 1 - InQuad(1 - t);
        }

        public static float InOutQuad(float t)
        {
            if (t < 0.5) return InQuad(t * 2) / 2;
            return 1 - InQuad((1 - t) * 2) / 2;
        }

        public static float InCubic(float t)
        {
            return t * t * t;
        }

        public static float OutCubic(float t)
        {
            return 1 - InCubic(1 - t);
        }

        public static float InOutCubic(float t)
        {
            if (t < 0.5) return InCubic(t * 2) / 2;
            return 1 - InCubic((1 - t) * 2) / 2;
        }

        public static float InQuart(float t)
        {
            return t * t * t * t;
        }

        public static float OutQuart(float t)
        {
            return 1 - InQuart(1 - t);
        }

        public static float InOutQuart(float t)
        {
            if (t < 0.5) return InQuart(t * 2) / 2;
            return 1 - InQuart((1 - t) * 2) / 2;
        }

        public static float InQuint(float t)
        {
            return t * t * t * t * t;
        }

        public static float OutQuint(float t)
        {
            return 1 - InQuint(1 - t);
        }

        public static float InOutQuint(float t)
        {
            if (t < 0.5) return InQuint(t * 2) / 2;
            return 1 - InQuint((1 - t) * 2) / 2;
        }

        public static float InSine(float t)
        {
            return 1 - (float)Mathf.Cos(t * Mathf.PI / 2);
        }

        public static float OutSine(float t)
        {
            return (float)Mathf.Sin(t * Mathf.PI / 2);
        }

        public static float InOutSine(float t)
        {
            return (float)(Mathf.Cos(t * Mathf.PI) - 1) / -2;
        }

        public static float InExpo(float t)
        {
            return (float)Mathf.Pow(2, 10 * (t - 1));
        }

        public static float OutExpo(float t)
        {
            return 1 - InExpo(1 - t);
        }

        public static float InOutExpo(float t)
        {
            if (t < 0.5) return InExpo(t * 2) / 2;
            return 1 - InExpo((1 - t) * 2) / 2;
        }

        public static float InCirc(float t)
        {
            return -((float)Mathf.Sqrt(1 - t * t) - 1);
        }

        public static float OutCirc(float t)
        {
            return 1 - InCirc(1 - t);
        }

        public static float InOutCirc(float t)
        {
            if (t < 0.5) return InCirc(t * 2) / 2;
            return 1 - InCirc((1 - t) * 2) / 2;
        }

        public static float InElastic(float t)
        {
            return 1 - OutElastic(1 - t);
        }

        public static float OutElastic(float t)
        {
            float p = 0.3f;
            return (float)Mathf.Pow(2, -10 * t) * (float)Mathf.Sin((t - p / 4) * (2 * Mathf.PI) / p) + 1;
        }

        public static float InOutElastic(float t)
        {
            if (t < 0.5) return InElastic(t * 2) / 2;
            return 1 - InElastic((1 - t) * 2) / 2;
        }

        public static float InBack(float t)
        {
            float s = 1.70158f;
            return t * t * ((s + 1) * t - s);
        }

        public static float OutBack(float t)
        {
            return 1 - InBack(1 - t);
        }

        public static float InOutBack(float t)
        {
            if (t < 0.5) return InBack(t * 2) / 2;
            return 1 - InBack((1 - t) * 2) / 2;
        }

        public static float InBounce(float t)
        {
            return 1 - OutBounce(1 - t);
        }

        public static float OutBounce(float t)
        {
            float div = 2.75f;
            float mult = 7.5625f;

            if (t < 1 / div)
            {
                return mult * t * t;
            }
            else if (t < 2 / div)
            {
                t -= 1.5f / div;
                return mult * t * t + 0.75f;
            }
            else if (t < 2.5 / div)
            {
                t -= 2.25f / div;
                return mult * t * t + 0.9375f;
            }
            else
            {
                t -= 2.625f / div;
                return mult * t * t + 0.984375f;
            }
        }

        public static float InOutBounce(float t)
        {
            if (t < 0.5) return InBounce(t * 2) / 2;
            return 1 - InBounce((1 - t) * 2) / 2;
        }
    }
}