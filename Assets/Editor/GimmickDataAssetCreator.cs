#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public static class GimmickDataAssetCreator
    {
        private const string kMenuPath = "Assets/Create/GameFramework/GimmickData From XML";

        [MenuItem(kMenuPath, true)]
        private static bool ValidateCreate()
        {
            foreach (var obj in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (path.EndsWith(".gimmick.xml", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        [MenuItem(kMenuPath, false, 2000)]
        private static void Create()
        {
            bool createdAny = false;

            foreach (var obj in Selection.objects)
            {
                string xmlAssetPath = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(xmlAssetPath) || !xmlAssetPath.EndsWith(".gimmick.xml", StringComparison.OrdinalIgnoreCase))
                    continue;

                TextAsset xmlAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(xmlAssetPath);
                if (xmlAsset == null)
                    continue;

                string directory = Path.GetDirectoryName(xmlAssetPath);
                string fileName = Path.GetFileNameWithoutExtension(xmlAssetPath);
                if (fileName.EndsWith(".gimmick", StringComparison.OrdinalIgnoreCase))
                    fileName = fileName.Substring(0, fileName.Length - ".gimmick".Length);

                string assetPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(directory, $"{fileName}.asset"));

                GimmickData gimmickData = ScriptableObject.CreateInstance<GimmickData>();
                gimmickData._sourceXmlFile = xmlAsset;

                if (!GimmickDataXmlParser.UpdateFromString(gimmickData, xmlAsset.text))
                {
                    UnityEngine.Object.DestroyImmediate(gimmickData);
                    continue;
                }

                gimmickData._lastXmlHash = MathEx.ComputeHash(xmlAsset.text);

                AssetDatabase.CreateAsset(gimmickData, assetPath);
                EditorUtility.SetDirty(gimmickData);
                createdAny = true;
            }

            if (createdAny)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }
    }
}
#endif
