using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public class SkillInfoDataXmlImporter : AssetPostprocessor
    {
        private const string kSkillXmlExtension = ".skill.xml";
        private const string kSkillInfoXmlExtension = ".skillinfo.xml";
        private static Dictionary<string, List<SkillInfoData>> _xmlToSkillInfoDataCache = null;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            List<string> changedXmlPaths = new List<string>();

            foreach (string assetPath in importedAssets)
            {
                if (assetPath.EndsWith(".skill.xml", System.StringComparison.OrdinalIgnoreCase) ||
                    assetPath.EndsWith(".skillinfo.xml", System.StringComparison.OrdinalIgnoreCase))
                {
                    changedXmlPaths.Add(assetPath);
                }
            }

            if (changedXmlPaths.Count == 0)
                return;

            RefreshXmlToSkillInfoDataCache();

            foreach (string xmlPath in changedXmlPaths)
            {
                UpdateSkillInfoDataForXml(xmlPath);
            }
        }

        private static void RefreshXmlToSkillInfoDataCache()
        {
            _xmlToSkillInfoDataCache = new Dictionary<string, List<SkillInfoData>>();

            string[] guids = AssetDatabase.FindAssets("t:SkillInfoData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                SkillInfoData skillInfoData = AssetDatabase.LoadAssetAtPath<SkillInfoData>(assetPath);

                if (skillInfoData == null || skillInfoData._sourceXmlFile == null)
                    continue;

                string xmlPath = AssetDatabase.GetAssetPath(skillInfoData._sourceXmlFile);

                if (string.IsNullOrEmpty(xmlPath))
                    continue;

                if (ValidateSkillInfoXmlPath(skillInfoData, xmlPath, "자동 갱신 캐시 구성") == false)
                    continue;

                if (!_xmlToSkillInfoDataCache.ContainsKey(xmlPath))
                {
                    _xmlToSkillInfoDataCache[xmlPath] = new List<SkillInfoData>();
                }

                _xmlToSkillInfoDataCache[xmlPath].Add(skillInfoData);
            }
        }

        private static void UpdateSkillInfoDataForXml(string xmlAssetPath)
        {
            if (_xmlToSkillInfoDataCache == null || !_xmlToSkillInfoDataCache.ContainsKey(xmlAssetPath))
                return;

            List<SkillInfoData> skillInfoDataList = _xmlToSkillInfoDataCache[xmlAssetPath];

            foreach (SkillInfoData skillInfoData in skillInfoDataList)
            {
                if (skillInfoData == null)
                    continue;

                try
                {
                    if (HasMissingManagedReferences(skillInfoData))
                        ForceResetSkillInfoData(skillInfoData);

                    string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);

                    string xmlContent = System.IO.File.ReadAllText(fullPath);
                    uint currentHash = MathEx.ComputeHash(xmlContent);

                    if (skillInfoData._lastXmlHash == currentHash && !HasMissingManagedReferences(skillInfoData))
                        continue;

                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    if (SkillInfoDataXmlParser.UpdateFromString(skillInfoData, xmlContent))
                    {
                        sw.Stop();
                        skillInfoData._lastXmlHash = currentHash;
                        Debug.Log($"[SkillInfoDataXmlImporter] SkillInfoData 갱신 완료: {skillInfoData.name} (XML: {xmlAssetPath}) - 소요 시간: {sw.ElapsedMilliseconds}ms");

                        EditorUtility.SetDirty(skillInfoData);
                        AssetDatabase.SaveAssets();
                    }
                }
                catch (System.Exception e)
                {
                    DebugUtill.Assert(false, "SkillInfoData 자동 갱신 실패\nSkillInfoData: {0}\nXML: {1}\n오류: {2}",
                        skillInfoData.name, xmlAssetPath, e.Message);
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

        private static void ForceResetSkillInfoData(SkillInfoData skillInfoData)
        {
            if (skillInfoData == null)
                return;

            TextAsset savedSourceXmlFile = skillInfoData._sourceXmlFile;

            SerializedObject so = new SerializedObject(skillInfoData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_skills");
            so.ApplyModifiedPropertiesWithoutUndo();

            skillInfoData.Clear();
            skillInfoData._sourceXmlFile = savedSourceXmlFile;
            skillInfoData._lastXmlHash = 0;

            EditorUtility.SetDirty(skillInfoData);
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

        public static bool IsSkillInfoXmlAsset(TextAsset xmlFile)
        {
            if (xmlFile == null)
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(xmlFile);
            return IsSkillInfoXmlPath(xmlAssetPath);
        }

        private static bool IsSkillInfoXmlPath(string xmlAssetPath)
        {
            return string.IsNullOrEmpty(xmlAssetPath) == false &&
                (xmlAssetPath.EndsWith(kSkillXmlExtension, System.StringComparison.OrdinalIgnoreCase) ||
                xmlAssetPath.EndsWith(kSkillInfoXmlExtension, System.StringComparison.OrdinalIgnoreCase));
        }

        private static bool ValidateSkillInfoXmlPath(SkillInfoData skillInfoData, string xmlAssetPath, string refreshContext)
        {
            return DebugUtill.Assert(IsSkillInfoXmlPath(xmlAssetPath),
                "SkillInfoData {0} 실패: 연결된 소스 파일이 {1} 또는 {2} 형식이 아닙니다.\nSkillInfoData: {3}\n연결 파일: {4}",
                refreshContext, kSkillXmlExtension, kSkillInfoXmlExtension, skillInfoData.name, xmlAssetPath);
        }

        public static bool RefreshSkillInfoData(SkillInfoData skillInfoData)
        {
            if (!DebugUtill.Assert(skillInfoData != null, "SkillInfoData 갱신 실패: SkillInfoData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(skillInfoData._sourceXmlFile != null, "SkillInfoData 갱신 실패: 연결된 XML 파일이 없습니다.\nSkillInfoData: {0}", skillInfoData.name))
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(skillInfoData._sourceXmlFile);

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlAssetPath), "SkillInfoData 갱신 실패: XML 파일 경로를 찾을 수 없습니다.\nSkillInfoData: {0}", skillInfoData.name))
                return false;

            if (ValidateSkillInfoXmlPath(skillInfoData, xmlAssetPath, "갱신") == false)
                return false;

            try
            {
                if (HasMissingManagedReferences(skillInfoData))
                    ForceResetSkillInfoData(skillInfoData);

                string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                string xmlContent = System.IO.File.ReadAllText(fullPath);
                uint currentHash = MathEx.ComputeHash(xmlContent);

                EditorUtility.SetDirty(skillInfoData);
                AssetDatabase.SaveAssetIfDirty(skillInfoData);

                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                if (SkillInfoDataXmlParser.UpdateFromString(skillInfoData, xmlContent))
                {
                    sw.Stop();
                    skillInfoData._lastXmlHash = currentHash;
                    EditorUtility.SetDirty(skillInfoData);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[SkillInfoDataXmlImporter] SkillInfoData 수동 갱신 완료: {skillInfoData.name} - 소요 시간: {sw.ElapsedMilliseconds}ms");
                    return true;
                }
            }
            catch (System.Exception e)
            {
                DebugUtill.Assert(false, "SkillInfoData 수동 갱신 실패\nSkillInfoData: {0}\n오류: {1}",
                    skillInfoData.name, e.Message);
            }

            return false;
        }

        [MenuItem("Tools/GameFramework/Refresh All SkillInfoData from XML")]
        public static void RefreshAllSkillInfoData()
        {
            string[] guids = AssetDatabase.FindAssets("t:SkillInfoData");
            int successCount = 0;
            int totalWithXml = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                SkillInfoData skillInfoData = AssetDatabase.LoadAssetAtPath<SkillInfoData>(assetPath);

                if (skillInfoData == null || skillInfoData._sourceXmlFile == null)
                    continue;

                totalWithXml++;

                if (RefreshSkillInfoData(skillInfoData))
                    successCount++;
            }

            Debug.Log($"[SkillInfoDataXmlImporter] 전체 SkillInfoData 갱신 완료: {successCount}/{totalWithXml}");
        }
    }
}
