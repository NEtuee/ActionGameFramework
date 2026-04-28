using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public class AIDataXmlImporter : AssetPostprocessor
    {
        internal const string kAILogicXmlExtension = ".ailogic.xml";
        internal const string kAIXmlExtension = ".ai.xml";
        private static Dictionary<string, List<AILogicData>> _xmlToLogicDataCache = null;
        private static Dictionary<string, List<AIData>> _xmlToAIDataCache = null;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            // 변경된 XML 파일 찾기
            List<string> changedLogicXmlPaths = new List<string>();
            List<string> changedAIXmlPaths = new List<string>();

            foreach (string assetPath in importedAssets)
            {
                if (assetPath.EndsWith(".ailogic.xml", System.StringComparison.OrdinalIgnoreCase))
                {
                    changedLogicXmlPaths.Add(assetPath);
                }
                else if (assetPath.EndsWith(".ai.xml", System.StringComparison.OrdinalIgnoreCase))
                {
                    changedAIXmlPaths.Add(assetPath);
                }
            }

            if (changedLogicXmlPaths.Count == 0 && changedAIXmlPaths.Count == 0)
                return;

            // 캐시 갱신
            if (changedLogicXmlPaths.Count > 0)
            {
                RefreshLogicDataCache();
                foreach (string xmlPath in changedLogicXmlPaths)
                {
                    UpdateLogicDataForXml(xmlPath);
                }
            }

            if (changedAIXmlPaths.Count > 0)
            {
                RefreshAIDataCache();
                foreach (string xmlPath in changedAIXmlPaths)
                {
                    UpdateAIDataForXml(xmlPath);
                }
            }
        }

        #region AILogicData

        private static void RefreshLogicDataCache()
        {
            _xmlToLogicDataCache = new Dictionary<string, List<AILogicData>>();

            string[] guids = AssetDatabase.FindAssets("t:AILogicData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AILogicData logicData = AssetDatabase.LoadAssetAtPath<AILogicData>(assetPath);

                if (logicData == null || logicData._sourceXmlFile == null)
                    continue;

                string xmlPath = AssetDatabase.GetAssetPath(logicData._sourceXmlFile);

                if (string.IsNullOrEmpty(xmlPath))
                    continue;

                if (ValidateAILogicXmlPath(logicData, xmlPath, "자동 갱신 캐시 구성") == false)
                    continue;

                if (!_xmlToLogicDataCache.ContainsKey(xmlPath))
                {
                    _xmlToLogicDataCache[xmlPath] = new List<AILogicData>();
                }

                _xmlToLogicDataCache[xmlPath].Add(logicData);
            }
        }

        private static void UpdateLogicDataForXml(string xmlAssetPath)
        {
            if (_xmlToLogicDataCache == null || !_xmlToLogicDataCache.ContainsKey(xmlAssetPath))
                return;

            List<AILogicData> logicDataList = _xmlToLogicDataCache[xmlAssetPath];

            foreach (AILogicData logicData in logicDataList)
            {
                if (logicData == null)
                    continue;

                try
                {
                    if (HasMissingManagedReferences(logicData))
                        ForceResetAILogicData(logicData);

                    string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                    string xmlContent = System.IO.File.ReadAllText(fullPath);
                    uint currentHash = MathEx.ComputeHash(xmlContent);

                    if (logicData._lastXmlHash == currentHash && HasMissingManagedReferences(logicData) == false)
                        continue;

                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    if (AIDataXmlParser.UpdateLogicFromString(logicData, xmlContent))
                    {
                        sw.Stop();
                        logicData._lastXmlHash = currentHash;
                        Debug.Log($"[AIDataXmlImporter] AILogicData 갱신 완료: {logicData.name} (XML: {xmlAssetPath}) - 소요 시간: {sw.ElapsedMilliseconds}ms");
                        EditorUtility.SetDirty(logicData);
                        AssetDatabase.SaveAssets();
                    }
                }
                catch (System.Exception e)
                {
                    DebugUtill.Assert(false, "AILogicData 자동 갱신 실패\nAILogicData: {0}\nXML: {1}\n오류: {2}",
                        logicData.name, xmlAssetPath, e.Message);
                }
            }
        }

        public static bool RefreshLogicData(AILogicData logicData)
        {
            if (!DebugUtill.Assert(logicData != null, "AILogicData 갱신 실패: AILogicData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(logicData._sourceXmlFile != null, "AILogicData 갱신 실패: 연결된 XML 파일이 없습니다.\nAILogicData: {0}", logicData.name))
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(logicData._sourceXmlFile);

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlAssetPath), "AILogicData 갱신 실패: XML 파일 경로를 찾을 수 없습니다.\nAILogicData: {0}", logicData.name))
                return false;

            if (ValidateAILogicXmlPath(logicData, xmlAssetPath, "갱신") == false)
                return false;

            try
            {
                if (HasMissingManagedReferences(logicData))
                    ForceResetAILogicData(logicData);

                string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                string xmlContent = System.IO.File.ReadAllText(fullPath);
                uint currentHash = MathEx.ComputeHash(xmlContent);

                logicData.Clear();
                EditorUtility.SetDirty(logicData);
                AssetDatabase.SaveAssetIfDirty(logicData);

                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                if (AIDataXmlParser.UpdateLogicFromString(logicData, xmlContent))
                {
                    sw.Stop();
                    logicData._lastXmlHash = currentHash;
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[AIDataXmlImporter] AILogicData 수동 갱신 완료: {logicData.name} - 소요 시간: {sw.ElapsedMilliseconds}ms");
                    return true;
                }
            }
            catch (System.Exception e)
            {
                DebugUtill.Assert(false, "AILogicData 수동 갱신 실패\nAILogicData: {0}\n오류: {1}",
                    logicData.name, e.Message);
            }

            return false;
        }

        #endregion

        #region AIData

        private static void RefreshAIDataCache()
        {
            _xmlToAIDataCache = new Dictionary<string, List<AIData>>();

            string[] guids = AssetDatabase.FindAssets("t:AIData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AIData aiData = AssetDatabase.LoadAssetAtPath<AIData>(assetPath);

                if (aiData == null || aiData._sourceXmlFile == null)
                    continue;

                string xmlPath = AssetDatabase.GetAssetPath(aiData._sourceXmlFile);

                if (string.IsNullOrEmpty(xmlPath))
                    continue;

                if (ValidateAIXmlPath(aiData, xmlPath, "자동 갱신 캐시 구성") == false)
                    continue;

                if (!_xmlToAIDataCache.ContainsKey(xmlPath))
                {
                    _xmlToAIDataCache[xmlPath] = new List<AIData>();
                }

                _xmlToAIDataCache[xmlPath].Add(aiData);
            }
        }

        private static void UpdateAIDataForXml(string xmlAssetPath)
        {
            if (_xmlToAIDataCache == null || !_xmlToAIDataCache.ContainsKey(xmlAssetPath))
                return;

            List<AIData> aiDataList = _xmlToAIDataCache[xmlAssetPath];

            foreach (AIData aiData in aiDataList)
            {
                if (aiData == null)
                    continue;

                try
                {
                    if (HasMissingManagedReferences(aiData))
                        ForceResetAIData(aiData);

                    string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                    string xmlContent = System.IO.File.ReadAllText(fullPath);
                    uint currentHash = MathEx.ComputeHash(xmlContent);

                    if (aiData._lastXmlHash == currentHash && HasMissingManagedReferences(aiData) == false)
                        continue;

                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    if (AIDataXmlParser.UpdateFromString(aiData, xmlContent))
                    {
                        sw.Stop();
                        aiData._lastXmlHash = currentHash;
                        Debug.Log($"[AIDataXmlImporter] AIData 갱신 완료: {aiData.name} (XML: {xmlAssetPath}) - 소요 시간: {sw.ElapsedMilliseconds}ms");
                        EditorUtility.SetDirty(aiData);
                        AssetDatabase.SaveAssets();
                    }
                }
                catch (System.Exception e)
                {
                    DebugUtill.Assert(false, "AIData 자동 갱신 실패\nAIData: {0}\nXML: {1}\n오류: {2}",
                        aiData.name, xmlAssetPath, e.Message);
                }
            }
        }

        public static bool RefreshAIData(AIData aiData)
        {
            if (!DebugUtill.Assert(aiData != null, "AIData 갱신 실패: AIData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(aiData._sourceXmlFile != null, "AIData 갱신 실패: 연결된 XML 파일이 없습니다.\nAIData: {0}", aiData.name))
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(aiData._sourceXmlFile);

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlAssetPath), "AIData 갱신 실패: XML 파일 경로를 찾을 수 없습니다.\nAIData: {0}", aiData.name))
                return false;

            if (ValidateAIXmlPath(aiData, xmlAssetPath, "갱신") == false)
                return false;

            try
            {
                if (HasMissingManagedReferences(aiData))
                    ForceResetAIData(aiData);

                string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                string xmlContent = System.IO.File.ReadAllText(fullPath);
                uint currentHash = MathEx.ComputeHash(xmlContent);

                aiData.Clear();
                EditorUtility.SetDirty(aiData);
                AssetDatabase.SaveAssetIfDirty(aiData);

                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                if (AIDataXmlParser.UpdateFromString(aiData, xmlContent))
                {
                    sw.Stop();
                    aiData._lastXmlHash = currentHash;
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[AIDataXmlImporter] AIData 수동 갱신 완료: {aiData.name} - 소요 시간: {sw.ElapsedMilliseconds}ms");
                    return true;
                }
            }
            catch (System.Exception e)
            {
                DebugUtill.Assert(false, "AIData 수동 갱신 실패\nAIData: {0}\n오류: {1}",
                    aiData.name, e.Message);
            }

            return false;
        }

        #endregion

        private static bool HasMissingManagedReferences(UnityEngine.Object target)
        {
            if (target == null)
                return false;

            SerializedObject so = new SerializedObject(target);
            SerializedProperty iterator = so.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = true;

                if (iterator.propertyType == SerializedPropertyType.ManagedReference)
                {
                    if (!string.IsNullOrEmpty(iterator.managedReferenceFullTypename) && iterator.managedReferenceValue == null)
                        return true;
                }
            }

            return false;
        }

        private static void ForceResetAILogicData(AILogicData logicData)
        {
            if (logicData == null)
                return;

            TextAsset savedSourceXmlFile = logicData._sourceXmlFile;

            SerializedObject so = new SerializedObject(logicData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_logicStates");
            so.ApplyModifiedPropertiesWithoutUndo();

            logicData.Clear();
            logicData._sourceXmlFile = savedSourceXmlFile;
            logicData._lastXmlHash = 0;

            EditorUtility.SetDirty(logicData);
            AssetDatabase.SaveAssets();
        }

        private static void ForceResetAIData(AIData aiData)
        {
            if (aiData == null)
                return;

            TextAsset savedSourceXmlFile = aiData._sourceXmlFile;

            SerializedObject so = new SerializedObject(aiData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_aiStates");
            so.ApplyModifiedPropertiesWithoutUndo();

            aiData.Clear();
            aiData._sourceXmlFile = savedSourceXmlFile;
            aiData._lastXmlHash = 0;

            EditorUtility.SetDirty(aiData);
            AssetDatabase.SaveAssets();
        }

        private static void ClearAllManagedReferenceProperties(SerializedObject so)
        {
            if (so == null)
                return;

            SerializedProperty iterator = so.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = true;

                if (iterator.propertyType == SerializedPropertyType.ManagedReference)
                {
                    if (!string.IsNullOrEmpty(iterator.managedReferenceFullTypename))
                    {
                        iterator.managedReferenceValue = null;
                    }
                }
            }
        }

        private static void ClearArrayProperty(SerializedObject so, string propertyName)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null || prop.isArray == false)
                return;

            prop.arraySize = 0;
        }

        public static bool IsAILogicXmlAsset(TextAsset xmlFile)
        {
            if (xmlFile == null)
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(xmlFile);
            return IsAILogicXmlPath(xmlAssetPath);
        }

        public static bool IsAIXmlAsset(TextAsset xmlFile)
        {
            if (xmlFile == null)
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(xmlFile);
            return IsAIXmlPath(xmlAssetPath);
        }

        private static bool IsAILogicXmlPath(string xmlAssetPath)
        {
            return string.IsNullOrEmpty(xmlAssetPath) == false &&
                xmlAssetPath.EndsWith(kAILogicXmlExtension, System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAIXmlPath(string xmlAssetPath)
        {
            return string.IsNullOrEmpty(xmlAssetPath) == false &&
                xmlAssetPath.EndsWith(kAIXmlExtension, System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool ValidateAILogicXmlPath(AILogicData logicData, string xmlAssetPath, string refreshContext)
        {
            return DebugUtill.Assert(IsAILogicXmlPath(xmlAssetPath),
                "AILogicData {0} 실패: 연결된 소스 파일이 {1} 형식이 아닙니다.\nAILogicData: {2}\n연결 파일: {3}",
                refreshContext, kAILogicXmlExtension, logicData.name, xmlAssetPath);
        }

        private static bool ValidateAIXmlPath(AIData aiData, string xmlAssetPath, string refreshContext)
        {
            return DebugUtill.Assert(IsAIXmlPath(xmlAssetPath),
                "AIData {0} 실패: 연결된 소스 파일이 {1} 형식이 아닙니다.\nAIData: {2}\n연결 파일: {3}",
                refreshContext, kAIXmlExtension, aiData.name, xmlAssetPath);
        }

        #region Menu Items

        [MenuItem("Tools/GameFramework/Refresh All AILogicData from XML")]
        public static void RefreshAllLogicData()
        {
            string[] guids = AssetDatabase.FindAssets("t:AILogicData");
            int successCount = 0;
            int totalWithXml = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AILogicData logicData = AssetDatabase.LoadAssetAtPath<AILogicData>(assetPath);

                if (logicData == null || logicData._sourceXmlFile == null)
                    continue;

                totalWithXml++;

                if (RefreshLogicData(logicData))
                    successCount++;
            }

            Debug.Log($"[AIDataXmlImporter] 전체 AILogicData 갱신 완료: {successCount}/{totalWithXml}");
        }

        [MenuItem("Tools/GameFramework/Refresh All AIData from XML")]
        public static void RefreshAllAIData()
        {
            string[] guids = AssetDatabase.FindAssets("t:AIData");
            int successCount = 0;
            int totalWithXml = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AIData aiData = AssetDatabase.LoadAssetAtPath<AIData>(assetPath);

                if (aiData == null || aiData._sourceXmlFile == null)
                    continue;

                totalWithXml++;

                if (RefreshAIData(aiData))
                    successCount++;
            }

            Debug.Log($"[AIDataXmlImporter] 전체 AIData 갱신 완료: {successCount}/{totalWithXml}");
        }

        #endregion
    }
}
