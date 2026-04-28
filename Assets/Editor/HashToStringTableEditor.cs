#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using UnityEditor;

namespace GameFramework
{
    [InitializeOnLoad]
    public static class HashToStringTableEditor
    {
        private const string kOutputAssetPath = "Assets/Resources/Debug/HashToStringTable.xml";
        private const string kMenuPath = "Tools/GameFramework/Refresh Hash To String Table";
        private const double kSaveDelaySeconds = 1.0d;

        private static bool _saveQueued = false;
        private static double _saveTime = 0.0d;

        static HashToStringTableEditor()
        {
            EditorApplication.update += Update;
            EditorApplication.quitting += SaveNow;
            AssemblyReloadEvents.beforeAssemblyReload += SaveNow;
        }

        [MenuItem(kMenuPath)]
        private static void RefreshHashToStringTable()
        {
            SaveNow(forceSave: true);
        }

        private static void Update()
        {
            if (MathEx.HasHashToStringDebugChanges() == false)
            {
                _saveQueued = false;
                return;
            }

            if (_saveQueued == false)
            {
                _saveQueued = true;
                _saveTime = EditorApplication.timeSinceStartup + kSaveDelaySeconds;
                return;
            }

            if (EditorApplication.timeSinceStartup < _saveTime)
                return;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            SaveNow();
        }

        private static void SaveNow()
        {
            SaveNow(false);
        }

        private static void SaveNow(bool forceSave)
        {
            Dictionary<uint, string> hashEntries = MathEx.GetHashToStringDebugSnapshot();
            string xmlContent = BuildXmlContent(hashEntries);

            string fullPath = Path.GetFullPath(kOutputAssetPath);
            string directoryPath = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(directoryPath) == false)
                Directory.CreateDirectory(directoryPath);

            string previousContent = File.Exists(fullPath) ? File.ReadAllText(fullPath) : string.Empty;
            if (forceSave || string.Equals(previousContent, xmlContent, StringComparison.Ordinal) == false)
            {
                File.WriteAllText(fullPath, xmlContent, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(kOutputAssetPath, ImportAssetOptions.ForceUpdate);
            }

            MathEx.ClearHashToStringDebugChanges();
            _saveQueued = false;
        }

        private static string BuildXmlContent(Dictionary<uint, string> hashEntries)
        {
            List<KeyValuePair<uint, string>> sortedEntries = new List<KeyValuePair<uint, string>>(hashEntries);
            sortedEntries.Sort(CompareEntries);

            StringBuilder builder = new StringBuilder();
            XmlWriterSettings settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = true,
                OmitXmlDeclaration = false,
                NewLineChars = "\n",
            };

            using (Utf8StringWriter stringWriter = new Utf8StringWriter(builder))
            using (XmlWriter writer = XmlWriter.Create(stringWriter, settings))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("HashToStringTable");

                foreach (KeyValuePair<uint, string> entry in sortedEntries)
                {
                    writer.WriteStartElement("Entry");
                    writer.WriteAttributeString("Hash", entry.Key.ToString());
                    writer.WriteAttributeString("Value", entry.Value);
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndDocument();
            }

            return builder.ToString();
        }

        private sealed class Utf8StringWriter : StringWriter
        {
            public Utf8StringWriter(StringBuilder builder) : base(builder)
            {
            }

            public override Encoding Encoding => new UTF8Encoding(false);
        }

        private static int CompareEntries(KeyValuePair<uint, string> left, KeyValuePair<uint, string> right)
        {
            int nameCompare = string.CompareOrdinal(left.Value, right.Value);
            if (nameCompare != 0)
                return nameCompare;

            return left.Key.CompareTo(right.Key);
        }
    }
}
#endif