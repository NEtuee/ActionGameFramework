#if UNITY_EDITOR
using System.IO;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

namespace GameFramework
{
    internal enum GameFrameworkDataAssetKind
    {
        Action,
        AI,
        AILogic,
        Gimmick,
    }

    public static class GameFrameworkDataAssetCreator
    {
        private const string kMenuRoot = "Assets/Create/GameFramework/";

        [MenuItem(kMenuRoot + "ActionData", false, 1100)]
        private static void CreateActionData()
        {
            StartCreateAsset(GameFrameworkDataAssetKind.Action);
        }

        [MenuItem(kMenuRoot + "AIData", false, 1110)]
        private static void CreateAIData()
        {
            StartCreateAsset(GameFrameworkDataAssetKind.AI);
        }

        [MenuItem(kMenuRoot + "AILogicData", false, 1120)]
        private static void CreateAILogicData()
        {
            StartCreateAsset(GameFrameworkDataAssetKind.AILogic);
        }

        [MenuItem(kMenuRoot + "GimmickData", false, 1130)]
        private static void CreateGimmickData()
        {
            StartCreateAsset(GameFrameworkDataAssetKind.Gimmick);
        }

        private static void StartCreateAsset(GameFrameworkDataAssetKind assetKind)
        {
            string folderPath = GetSelectedFolderPath();
            string baseName = GetDefaultBaseName(assetKind);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(folderPath, $"{baseName}.asset"));

            GameFrameworkDataAssetCreateEndAction endAction = ScriptableObject.CreateInstance<GameFrameworkDataAssetCreateEndAction>();
            endAction.Initialize(assetKind);

            Texture2D icon = EditorGUIUtility.IconContent("ScriptableObject Icon").image as Texture2D;
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(0, endAction, assetPath, icon, null);
        }

        internal static void CreateAssetWithPreset(GameFrameworkDataAssetKind assetKind, string requestedAssetPath)
        {
            if (string.IsNullOrWhiteSpace(requestedAssetPath))
                return;

            string directoryPath = Path.GetDirectoryName(requestedAssetPath);
            if (string.IsNullOrWhiteSpace(directoryPath))
                directoryPath = "Assets";

            string requestedBaseName = Path.GetFileNameWithoutExtension(requestedAssetPath);
            string basePath = GenerateUniqueBasePath(directoryPath, requestedBaseName, GetXmlExtension(assetKind));
            string assetPath = basePath + ".asset";
            string xmlPath = basePath + GetXmlExtension(assetKind);
            string assetName = Path.GetFileNameWithoutExtension(assetPath);
            string xmlContent = BuildPresetXml(assetKind, assetName);

            WriteXmlFile(xmlPath, xmlContent);
            AssetDatabase.ImportAsset(xmlPath, ImportAssetOptions.ForceUpdate);

            TextAsset xmlAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(xmlPath);
            if (!DebugUtill.Assert(xmlAsset != null, "데이터 생성 실패: 생성한 XML 에셋을 불러올 수 없습니다.\n파일: {0}", xmlPath))
                return;

            ScriptableObject dataAsset = CreateDataAssetInstance(assetKind);
            if (dataAsset == null)
            {
                AssetDatabase.DeleteAsset(xmlPath);
                return;
            }

            if (InitializeDataAsset(dataAsset, assetKind, xmlAsset, xmlContent) == false)
            {
                Object.DestroyImmediate(dataAsset);
                AssetDatabase.DeleteAsset(xmlPath);
                return;
            }

            AssetDatabase.CreateAsset(dataAsset, assetPath);
            EditorUtility.SetDirty(dataAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ProjectWindowUtil.ShowCreatedAsset(dataAsset);
        }

        private static string GetSelectedFolderPath()
        {
            Object activeObject = Selection.activeObject;
            if (activeObject == null)
                return "Assets";

            string selectedPath = AssetDatabase.GetAssetPath(activeObject);
            if (string.IsNullOrWhiteSpace(selectedPath))
                return "Assets";

            if (AssetDatabase.IsValidFolder(selectedPath))
                return selectedPath;

            string directoryPath = Path.GetDirectoryName(selectedPath);
            return string.IsNullOrWhiteSpace(directoryPath) ? "Assets" : directoryPath.Replace('\\', '/');
        }

        private static string GenerateUniqueBasePath(string directoryPath, string requestedBaseName, string xmlExtension)
        {
            string baseName = string.IsNullOrWhiteSpace(requestedBaseName) ? "New Data" : requestedBaseName.Trim();
            string candidateBasePath = Path.Combine(directoryPath, baseName);
            if (HasPathConflict(candidateBasePath, xmlExtension) == false)
                return candidateBasePath.Replace('\\', '/');

            for (int suffix = 1; suffix < 10000; suffix++)
            {
                candidateBasePath = Path.Combine(directoryPath, $"{baseName} {suffix}");
                if (HasPathConflict(candidateBasePath, xmlExtension) == false)
                    return candidateBasePath.Replace('\\', '/');
            }

            DebugUtill.Assert(false, "데이터 생성 실패: 사용할 수 있는 파일 이름을 찾지 못했습니다.\n폴더: {0}\n기본 이름: {1}", directoryPath, baseName);
            return Path.Combine(directoryPath, baseName).Replace('\\', '/');
        }

        private static bool HasPathConflict(string basePath, string xmlExtension)
        {
            string assetPath = basePath + ".asset";
            string xmlPath = basePath + xmlExtension;
            return File.Exists(Path.GetFullPath(assetPath)) || File.Exists(Path.GetFullPath(xmlPath));
        }

        private static ScriptableObject CreateDataAssetInstance(GameFrameworkDataAssetKind assetKind)
        {
            switch (assetKind)
            {
                case GameFrameworkDataAssetKind.Action:
                    return ScriptableObject.CreateInstance<ActionData>();
                case GameFrameworkDataAssetKind.AI:
                    return ScriptableObject.CreateInstance<AIData>();
                case GameFrameworkDataAssetKind.AILogic:
                    return ScriptableObject.CreateInstance<AILogicData>();
                case GameFrameworkDataAssetKind.Gimmick:
                    return ScriptableObject.CreateInstance<GimmickData>();
                default:
                    DebugUtill.Assert(false, "데이터 생성 실패: 지원하지 않는 데이터 타입입니다. [{0}]", assetKind);
                    return null;
            }
        }

        private static bool InitializeDataAsset(ScriptableObject dataAsset, GameFrameworkDataAssetKind assetKind, TextAsset xmlAsset, string xmlContent)
        {
            uint xmlHash = MathEx.ComputeHash(xmlContent);

            switch (assetKind)
            {
                case GameFrameworkDataAssetKind.Action:
                    ActionData actionData = dataAsset as ActionData;
                    if (actionData == null)
                        return false;

                    actionData._sourceXmlFile = xmlAsset;
                    if (ActionDataXmlParser.UpdateFromString(actionData, xmlContent) == false)
                        return false;

                    actionData._lastXmlHash = xmlHash;
                    return true;

                case GameFrameworkDataAssetKind.AI:
                    AIData aiData = dataAsset as AIData;
                    if (aiData == null)
                        return false;

                    aiData._sourceXmlFile = xmlAsset;
                    if (AIDataXmlParser.UpdateFromString(aiData, xmlContent) == false)
                        return false;

                    aiData._lastXmlHash = xmlHash;
                    return true;

                case GameFrameworkDataAssetKind.AILogic:
                    AILogicData aiLogicData = dataAsset as AILogicData;
                    if (aiLogicData == null)
                        return false;

                    aiLogicData._sourceXmlFile = xmlAsset;
                    if (AIDataXmlParser.UpdateLogicFromString(aiLogicData, xmlContent) == false)
                        return false;

                    aiLogicData._lastXmlHash = xmlHash;
                    return true;

                case GameFrameworkDataAssetKind.Gimmick:
                    GimmickData gimmickData = dataAsset as GimmickData;
                    if (gimmickData == null)
                        return false;

                    gimmickData._sourceXmlFile = xmlAsset;
                    if (GimmickDataXmlParser.UpdateFromString(gimmickData, xmlContent) == false)
                        return false;

                    gimmickData._lastXmlHash = xmlHash;
                    return true;

                default:
                    DebugUtill.Assert(false, "데이터 생성 실패: 초기화를 지원하지 않는 데이터 타입입니다. [{0}]", assetKind);
                    return false;
            }
        }

        private static void WriteXmlFile(string xmlPath, string xmlContent)
        {
            string fullPath = Path.GetFullPath(xmlPath);
            File.WriteAllText(fullPath, xmlContent, new UTF8Encoding(false));
        }

        private static string GetDefaultBaseName(GameFrameworkDataAssetKind assetKind)
        {
            switch (assetKind)
            {
                case GameFrameworkDataAssetKind.Action:
                    return "New ActionData";
                case GameFrameworkDataAssetKind.AI:
                    return "New AIData";
                case GameFrameworkDataAssetKind.AILogic:
                    return "New AILogicData";
                case GameFrameworkDataAssetKind.Gimmick:
                    return "New GimmickData";
                default:
                    return "New Data";
            }
        }

        private static string GetXmlExtension(GameFrameworkDataAssetKind assetKind)
        {
            switch (assetKind)
            {
                case GameFrameworkDataAssetKind.Action:
                    return ActionDataXmlImporter.kActionXmlExtension;
                case GameFrameworkDataAssetKind.AI:
                    return AIDataXmlImporter.kAIXmlExtension;
                case GameFrameworkDataAssetKind.AILogic:
                    return AIDataXmlImporter.kAILogicXmlExtension;
                case GameFrameworkDataAssetKind.Gimmick:
                    return GimmickDataXmlImporter.kGimmickXmlExtension;
                default:
                    return ".xml";
            }
        }

        private static string BuildPresetXml(GameFrameworkDataAssetKind assetKind, string assetName)
        {
            string escapedName = SecurityElement.Escape(assetName) ?? assetName;

            switch (assetKind)
            {
                case GameFrameworkDataAssetKind.Action:
                    return
                        "<ActionData Name=\"" + escapedName + "\" DefaultState=\"Idle\">\n" +
                        "    <Idle>\n" +
                        "        <Animation Name=\"Idle\">\n" +
                        "        </Animation>\n" +
                        "    </Idle>\n" +
                        "</ActionData>\n";

                case GameFrameworkDataAssetKind.AI:
                    return
                        "<AIData Name=\"" + escapedName + "\" DefaultState=\"Idle\">\n" +
                        "    <Idle UpdateInterval=\"0.5\">\n" +
                        "    </Idle>\n" +
                        "</AIData>\n";

                case GameFrameworkDataAssetKind.AILogic:
                    return
                        "<AILogicData Name=\"" + escapedName + "\" DefaultState=\"Idle\">\n" +
                        "    <Idle UpdateInterval=\"0.5\">\n" +
                        "        <EnterState>\n" +
                        "            <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>\n" +
                        "        </EnterState>\n" +
                        "    </Idle>\n" +
                        "</AILogicData>\n";

                case GameFrameworkDataAssetKind.Gimmick:
                    return
                        "<GimmickData Name=\"" + escapedName + "\" DefaultState=\"Idle\">\n" +
                        "    <Idle>\n" +
                        "    </Idle>\n" +
                        "</GimmickData>\n";

                default:
                    return string.Empty;
            }
        }
    }

    internal sealed class GameFrameworkDataAssetCreateEndAction : EndNameEditAction
    {
        [SerializeField] private GameFrameworkDataAssetKind _assetKind;

        public void Initialize(GameFrameworkDataAssetKind assetKind)
        {
            _assetKind = assetKind;
        }

        public override void Action(int instanceId, string pathName, string resourceFile)
        {
            GameFrameworkDataAssetCreator.CreateAssetWithPreset(_assetKind, pathName);
        }
    }
}
#endif