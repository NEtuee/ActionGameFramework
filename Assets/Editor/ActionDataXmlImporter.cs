using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public class ActionDataXmlImporter : AssetPostprocessor
    {
        internal const string kActionXmlExtension = ".action.xml";
        private static Dictionary<string, List<ActionData>> _xmlToActionDataCache = null;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            // 변경된 XML 파일 찾기
            List<string> changedXmlPaths = new List<string>();

            foreach (string assetPath in importedAssets)
            {
                if (assetPath.EndsWith(".action.xml", System.StringComparison.OrdinalIgnoreCase))
                {
                    changedXmlPaths.Add(assetPath);
                }
            }

            if (changedXmlPaths.Count == 0)
                return;

            // 캐시 갱신
            RefreshXmlToActionDataCache();

            // 변경된 XML 파일에 연결된 ActionData 갱신
            foreach (string xmlPath in changedXmlPaths)
            {
                UpdateActionDataForXml(xmlPath);
            }
        }

        private static void RefreshXmlToActionDataCache()
        {
            _xmlToActionDataCache = new Dictionary<string, List<ActionData>>();

            // 프로젝트 내 모든 ActionData 에셋 찾기
            string[] guids = AssetDatabase.FindAssets("t:ActionData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                ActionData actionData = AssetDatabase.LoadAssetAtPath<ActionData>(assetPath);

                if (actionData == null || actionData._sourceXmlFile == null)
                    continue;

                // XML 파일 경로 가져오기
                string xmlPath = AssetDatabase.GetAssetPath(actionData._sourceXmlFile);

                if (string.IsNullOrEmpty(xmlPath))
                    continue;

                if (ValidateSourceXmlPath(actionData, xmlPath, "자동 갱신 캐시 구성") == false)
                    continue;

                // 캐시에 추가
                if (!_xmlToActionDataCache.ContainsKey(xmlPath))
                {
                    _xmlToActionDataCache[xmlPath] = new List<ActionData>();
                }

                _xmlToActionDataCache[xmlPath].Add(actionData);
            }
        }

        private static void UpdateActionDataForXml(string xmlAssetPath)
        {
            if (_xmlToActionDataCache == null || !_xmlToActionDataCache.ContainsKey(xmlAssetPath))
                return;

            List<ActionData> actionDataList = _xmlToActionDataCache[xmlAssetPath];

            foreach (ActionData actionData in actionDataList)
            {
                if (actionData == null)
                    continue;

                try
                {
                    if (HasMissingManagedReferences(actionData))
                        ForceResetActionData(actionData);

                    // XML 파일의 전체 시스템 경로 가져오기
                    string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);

                    // 해시 비교
                    string xmlContent = System.IO.File.ReadAllText(fullPath);
                    uint currentHash = MathEx.ComputeHash(xmlContent);

                    if (actionData._lastXmlHash == currentHash && HasMissingManagedReferences(actionData) == false)
                        continue;

                    // ActionData 갱신
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    if (ActionDataXmlParser.UpdateFromString(actionData, xmlContent))
                    {
                        sw.Stop();
                        actionData._lastXmlHash = currentHash;
                        Debug.Log($"[ActionDataXmlImporter] ActionData 갱신 완료: {actionData.name} (XML: {xmlAssetPath}) - 소요 시간: {sw.ElapsedMilliseconds}ms");
                        
                        // 에셋 저장
                        EditorUtility.SetDirty(actionData);
                        AssetDatabase.SaveAssets();
                    }
                }
                catch (System.Exception e)
                {
                    DebugUtill.Assert(false, "ActionData 자동 갱신 실패\nActionData: {0}\nXML: {1}\n오류: {2}",
                        actionData.name, xmlAssetPath, e.Message);
                }
            }
        }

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

        private static void ForceResetActionData(ActionData actionData)
        {
            if (actionData == null)
                return;

            SpriteSheetPack savedSpriteSheetPack = actionData._spriteSheetPack;
            TextAsset savedSourceXmlFile = actionData._sourceXmlFile;

            SerializedObject so = new SerializedObject(actionData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_actionStates");
            ClearArrayProperty(so, "_branches");
            so.ApplyModifiedPropertiesWithoutUndo();

            actionData.Clear();
            actionData._spriteSheetPack = savedSpriteSheetPack;
            actionData._sourceXmlFile = savedSourceXmlFile;
            actionData._lastXmlHash = 0;

            EditorUtility.SetDirty(actionData);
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

        public static bool IsActionXmlAsset(TextAsset xmlFile)
        {
            if (xmlFile == null)
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(xmlFile);
            return IsActionXmlPath(xmlAssetPath);
        }

        private static bool IsActionXmlPath(string xmlAssetPath)
        {
            return string.IsNullOrEmpty(xmlAssetPath) == false &&
                xmlAssetPath.EndsWith(kActionXmlExtension, System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool ValidateSourceXmlPath(ActionData actionData, string xmlAssetPath, string refreshContext)
        {
            return DebugUtill.Assert(IsActionXmlPath(xmlAssetPath),
                "ActionData {0} 실패: 연결된 소스 파일이 {1} 형식이 아닙니다.\nActionData: {2}\n연결 파일: {3}",
                refreshContext, kActionXmlExtension, actionData.name, xmlAssetPath);
        }

        public static bool RefreshActionData(ActionData actionData)
        {
            if (!DebugUtill.Assert(actionData != null, "ActionData 갱신 실패: ActionData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(actionData._sourceXmlFile != null, "ActionData 갱신 실패: 연결된 XML 파일이 없습니다.\nActionData: {0}", actionData.name))
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(actionData._sourceXmlFile);

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlAssetPath), "ActionData 갱신 실패: XML 파일 경로를 찾을 수 없습니다.\nActionData: {0}", actionData.name))
                return false;

            if (ValidateSourceXmlPath(actionData, xmlAssetPath, "갱신") == false)
                return false;

            try
            {
                if (HasMissingManagedReferences(actionData))
                    ForceResetActionData(actionData);

                string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                string xmlContent = System.IO.File.ReadAllText(fullPath);
                uint currentHash = MathEx.ComputeHash(xmlContent);

                EditorUtility.SetDirty(actionData);
                AssetDatabase.SaveAssetIfDirty(actionData);

                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                if (ActionDataXmlParser.UpdateFromString(actionData, xmlContent))
                {
                    sw.Stop();
                    actionData._lastXmlHash = currentHash;
                    EditorUtility.SetDirty(actionData);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[ActionDataXmlImporter] ActionData 수동 갱신 완료: {actionData.name} - 소요 시간: {sw.ElapsedMilliseconds}ms");
                    return true;
                }
            }
            catch (System.Exception e)
            {
                DebugUtill.Assert(false, "ActionData 수동 갱신 실패\nActionData: {0}\n오류: {1}",
                    actionData.name, e.Message);
            }

            return false;
        }

        [MenuItem("Tools/GameFramework/Refresh All ActionData from XML")]
        public static void RefreshAllActionData()
        {
            string[] guids = AssetDatabase.FindAssets("t:ActionData");
            int successCount = 0;
            int totalWithXml = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                ActionData actionData = AssetDatabase.LoadAssetAtPath<ActionData>(assetPath);

                if (actionData == null || actionData._sourceXmlFile == null)
                    continue;

                totalWithXml++;

                if (RefreshActionData(actionData))
                    successCount++;
            }

            Debug.Log($"[ActionDataXmlImporter] 전체 ActionData 갱신 완료: {successCount}/{totalWithXml}");
        }
    }
}
