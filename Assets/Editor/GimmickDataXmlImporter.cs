using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public class GimmickDataXmlImporter : AssetPostprocessor
    {
        internal const string kGimmickXmlExtension = ".gimmick.xml";
        private static Dictionary<string, List<GimmickData>> _xmlToGimmickDataCache = null;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            List<string> changedXmlPaths = new List<string>();

            foreach (string assetPath in importedAssets)
            {
                if (assetPath.EndsWith(".gimmick.xml", System.StringComparison.OrdinalIgnoreCase))
                {
                    changedXmlPaths.Add(assetPath);
                }
            }

            if (changedXmlPaths.Count == 0)
                return;

            RefreshXmlToGimmickDataCache();

            foreach (string xmlPath in changedXmlPaths)
            {
                UpdateGimmickDataForXml(xmlPath);
            }
        }

        private static void RefreshXmlToGimmickDataCache()
        {
            _xmlToGimmickDataCache = new Dictionary<string, List<GimmickData>>();

            string[] guids = AssetDatabase.FindAssets("t:GimmickData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                GimmickData gimmickData = AssetDatabase.LoadAssetAtPath<GimmickData>(assetPath);

                if (gimmickData == null || gimmickData._sourceXmlFile == null)
                    continue;

                string xmlPath = AssetDatabase.GetAssetPath(gimmickData._sourceXmlFile);
                if (string.IsNullOrEmpty(xmlPath))
                    continue;

                if (ValidateGimmickXmlPath(gimmickData, xmlPath, "자동 갱신 캐시 구성") == false)
                    continue;

                if (!_xmlToGimmickDataCache.ContainsKey(xmlPath))
                    _xmlToGimmickDataCache[xmlPath] = new List<GimmickData>();

                _xmlToGimmickDataCache[xmlPath].Add(gimmickData);
            }
        }

        private static void UpdateGimmickDataForXml(string xmlAssetPath)
        {
            if (_xmlToGimmickDataCache == null || !_xmlToGimmickDataCache.ContainsKey(xmlAssetPath))
                return;

            List<GimmickData> gimmickDataList = _xmlToGimmickDataCache[xmlAssetPath];

            foreach (GimmickData gimmickData in gimmickDataList)
            {
                if (gimmickData == null)
                    continue;

                try
                {
                    string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);

                    string xmlContent = System.IO.File.ReadAllText(fullPath);
                    uint currentHash = MathEx.ComputeHash(xmlContent);

                    if (gimmickData._lastXmlHash == currentHash)
                        continue;

                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    if (GimmickDataXmlParser.UpdateFromString(gimmickData, xmlContent))
                    {
                        sw.Stop();
                        gimmickData._lastXmlHash = currentHash;
                        Debug.Log($"[GimmickDataXmlImporter] GimmickData 갱신 완료: {gimmickData.name} (XML: {xmlAssetPath}) - 소요 시간: {sw.ElapsedMilliseconds}ms");
                        EditorUtility.SetDirty(gimmickData);
                        AssetDatabase.SaveAssets();
                    }
                }
                catch (System.Exception e)
                {
                    DebugUtill.Assert(false, "GimmickData 자동 갱신 실패\nGimmickData: {0}\nXML: {1}\n오류: {2}",
                        gimmickData.name, xmlAssetPath, e.Message);
                }
            }
        }

        public static bool RefreshGimmickData(GimmickData gimmickData)
        {
            if (!DebugUtill.Assert(gimmickData != null, "GimmickData 갱신 실패: GimmickData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(gimmickData._sourceXmlFile != null, "GimmickData 갱신 실패: 연결된 XML 파일이 없습니다.\nGimmickData: {0}", gimmickData.name))
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(gimmickData._sourceXmlFile);

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlAssetPath), "GimmickData 갱신 실패: XML 파일 경로를 찾을 수 없습니다.\nGimmickData: {0}", gimmickData.name))
                return false;

            if (ValidateGimmickXmlPath(gimmickData, xmlAssetPath, "갱신") == false)
                return false;

            try
            {
                string fullPath = System.IO.Path.GetFullPath(xmlAssetPath);
                string xmlContent = System.IO.File.ReadAllText(fullPath);
                uint currentHash = MathEx.ComputeHash(xmlContent);

                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                if (GimmickDataXmlParser.UpdateFromString(gimmickData, xmlContent))
                {
                    sw.Stop();
                    gimmickData._lastXmlHash = currentHash;
                    EditorUtility.SetDirty(gimmickData);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[GimmickDataXmlImporter] GimmickData 수동 갱신 완료: {gimmickData.name} - 소요 시간: {sw.ElapsedMilliseconds}ms");
                    return true;
                }
            }
            catch (System.Exception e)
            {
                DebugUtill.Assert(false, "GimmickData 수동 갱신 실패\nGimmickData: {0}\n오류: {1}",
                    gimmickData.name, e.Message);
            }

            return false;
        }

        public static bool IsGimmickXmlAsset(TextAsset xmlFile)
        {
            if (xmlFile == null)
                return false;

            string xmlAssetPath = AssetDatabase.GetAssetPath(xmlFile);
            return IsGimmickXmlPath(xmlAssetPath);
        }

        private static bool IsGimmickXmlPath(string xmlAssetPath)
        {
            return string.IsNullOrEmpty(xmlAssetPath) == false &&
                xmlAssetPath.EndsWith(kGimmickXmlExtension, System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool ValidateGimmickXmlPath(GimmickData gimmickData, string xmlAssetPath, string refreshContext)
        {
            return DebugUtill.Assert(IsGimmickXmlPath(xmlAssetPath),
                "GimmickData {0} 실패: 연결된 소스 파일이 {1} 형식이 아닙니다.\nGimmickData: {2}\n연결 파일: {3}",
                refreshContext, kGimmickXmlExtension, gimmickData.name, xmlAssetPath);
        }

        [MenuItem("Tools/GameFramework/Refresh All GimmickData from XML")]
        public static void RefreshAllGimmickData()
        {
            string[] guids = AssetDatabase.FindAssets("t:GimmickData");
            int successCount = 0;
            int totalWithXml = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                GimmickData gimmickData = AssetDatabase.LoadAssetAtPath<GimmickData>(assetPath);

                if (gimmickData == null || gimmickData._sourceXmlFile == null)
                    continue;

                totalWithXml++;

                if (RefreshGimmickData(gimmickData))
                    successCount++;
            }

            Debug.Log($"[GimmickDataXmlImporter] 전체 GimmickData 갱신 완료: {successCount}/{totalWithXml}");
        }
    }
}
