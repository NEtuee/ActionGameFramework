using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public static class SkillInfoDataXmlParser
    {
        public static bool UpdateFromFile(SkillInfoData skillInfoData, string xmlPath)
        {
            if (!DebugUtill.Assert(skillInfoData != null, "SkillInfoData 갱신 실패: SkillInfoData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(System.IO.File.Exists(xmlPath), "SkillInfoData 갱신 실패: XML 파일을 찾을 수 없습니다: {0}", xmlPath))
                return false;

            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return UpdateFromString(skillInfoData, xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "SkillInfoData 갱신 실패: XML 파일 읽기 오류\n파일: {0}\n오류: {1}", xmlPath, e.Message);
                return false;
            }
        }

        public static bool UpdateFromString(SkillInfoData skillInfoData, string xmlContent)
        {
            if (!DebugUtill.Assert(skillInfoData != null, "SkillInfoData 갱신 실패: SkillInfoData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlContent), "SkillInfoData 갱신 실패: XML 내용이 비어있습니다."))
                return false;

            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(escapedXml));

                return BuildSkillInfoData(doc, skillInfoData);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "SkillInfoData 갱신 실패: XML 파싱 오류\n오류: {0}", e.Message);
                return false;
            }
        }

        private static bool BuildSkillInfoData(XmlDocument doc, SkillInfoData skillInfoData)
        {
            XmlNode skillInfoNode = GetSkillInfoNode(doc);
            if (!DebugUtill.Assert(skillInfoNode != null, "XML 파싱 오류: SkillInfo 노드를 찾을 수 없습니다."))
                return false;

            TextAsset savedSourceXmlFile = skillInfoData._sourceXmlFile;
            uint savedLastXmlHash = skillInfoData._lastXmlHash;
            Dictionary<string, SkillInfo> previousSkillMap = BuildPreviousSkillMap(skillInfoData._skills);
            skillInfoData.Clear();

            List<SkillInfo> skills = new List<SkillInfo>();

            foreach (XmlNode childNode in skillInfoNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name != "Skill")
                {
                    DebugUtill.Assert(false, "XML 파싱 오류: SkillInfo 하위에 알 수 없는 노드: {0}", childNode.Name);
                    continue;
                }

                bool hasParsedEquipSkill = false;
                bool hasParsedCooltime = false;
                SkillInfo skill = ParseSkill(childNode, out hasParsedEquipSkill, out hasParsedCooltime);
                if (skill != null)
                {
                    CopyPreservedFields(previousSkillMap, skill, hasParsedEquipSkill, hasParsedCooltime);
                    skills.Add(skill);
                }
            }

            skillInfoData._skills = skills.ToArray();
            skillInfoData._sourceXmlFile = savedSourceXmlFile;
            skillInfoData._lastXmlHash = savedLastXmlHash;

            EditorUtility.SetDirty(skillInfoData);
            return true;
        }

        private static Dictionary<string, SkillInfo> BuildPreviousSkillMap(SkillInfo[] skills)
        {
            Dictionary<string, SkillInfo> result = new Dictionary<string, SkillInfo>(StringComparer.Ordinal);
            if (skills == null)
                return result;

            for (int i = 0; i < skills.Length; i++)
            {
                SkillInfo skill = skills[i];
                if (skill == null || string.IsNullOrEmpty(skill._name) || result.ContainsKey(skill._name))
                    continue;

                result.Add(skill._name, skill);
            }

            return result;
        }

        private static void CopyPreservedFields(Dictionary<string, SkillInfo> previousSkillMap, SkillInfo newSkill, bool hasParsedEquipSkill, bool hasParsedCooltime)
        {
            if (newSkill == null || previousSkillMap == null || string.IsNullOrEmpty(newSkill._name))
                return;

            if (!previousSkillMap.TryGetValue(newSkill._name, out SkillInfo previousSkill) || previousSkill == null)
                return;

            if (!hasParsedEquipSkill)
                newSkill._isEquipSkill = previousSkill._isEquipSkill;

            if (!hasParsedCooltime)
                newSkill._cooltimeSeconds = previousSkill._cooltimeSeconds;

            newSkill._skillIcon = previousSkill._skillIcon;
        }

        private static SkillInfo ParseSkill(XmlNode skillNode, out bool hasParsedEquipSkill, out bool hasParsedCooltime)
        {
            hasParsedEquipSkill = false;
            hasParsedCooltime = false;
            SkillInfo skill = new SkillInfo();

            skill._name = XMLHelper.GetAttributeValue(skillNode.Attributes, "Name", "");

            string equipSkillStr = XMLHelper.GetAttributeValue(skillNode.Attributes, "EquipSkill", "");
            if (!string.IsNullOrWhiteSpace(equipSkillStr))
            {
                hasParsedEquipSkill = true;
                if (bool.TryParse(equipSkillStr, out bool isEquipSkill))
                    skill._isEquipSkill = isEquipSkill;
                else
                    DebugUtill.Assert(false, "XML 파싱 오류: EquipSkill 값이 bool 형식이 아닙니다: {0} (Skill: {1})", equipSkillStr, skill._name);
            }

            string cooltimeStr = XMLHelper.GetAttributeValue(skillNode.Attributes, "Cooltime", "");
            if (!string.IsNullOrWhiteSpace(cooltimeStr))
            {
                hasParsedCooltime = true;
                if (float.TryParse(cooltimeStr, out float cooltimeSeconds))
                    skill._cooltimeSeconds = Mathf.Max(0f, cooltimeSeconds);
                else
                    DebugUtill.Assert(false, "XML 파싱 오류: Cooltime 값이 float 형식이 아닙니다: {0} (Skill: {1})", cooltimeStr, skill._name);
            }

            string processorTypeStr = XMLHelper.GetAttributeValue(skillNode.Attributes, "ProcessorType", "");
            if (!string.IsNullOrWhiteSpace(processorTypeStr))
            {
                if (Enum.TryParse(processorTypeStr, true, out SkillProcessorType processorType))
                    skill._skillProcessorType = processorType;
                else
                    DebugUtill.Assert(false, "XML 파싱 오류: 알 수 없는 SkillProcessorType: {0} (Skill: {1})", processorTypeStr, skill._name);
            }

            List<uint> buffKeyHashes = new List<uint>();
            List<string> buffKeys = new List<string>();
            List<SkillInfo.SkillGameEventData> skillEvents = new List<SkillInfo.SkillGameEventData>();

            foreach (XmlNode childNode in skillNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                if (nodeName == "BuffList")
                {
                    ParseBuffList(childNode, buffKeyHashes, buffKeys, skill._name);
                }
                else if (nodeName == "Event")
                {
                    SkillInfo.SkillGameEventData eventData = ParseEventRegistry(childNode, skill._name);
                    if (eventData._gameEventDatas != null && eventData._gameEventDatas.Length > 0)
                        skillEvents.Add(eventData);
                }
            }

            skill._buffKeyHashes = buffKeyHashes.Count > 0 ? buffKeyHashes.ToArray() : null;
#if UNITY_EDITOR
            skill._buffKeys = buffKeys.Count > 0 ? buffKeys.ToArray() : null;
#endif
            skill._skillEvents = skillEvents.Count > 0 ? skillEvents.ToArray() : null;

            return skill;
        }

        private static void ParseBuffList(XmlNode buffListNode, List<uint> buffKeyHashes, List<string> buffKeys, string skillName)
        {
            foreach (XmlNode buffNode in buffListNode.ChildNodes)
            {
                if (buffNode.NodeType != XmlNodeType.Element)
                    continue;

                string buffKey = XMLHelper.GetAttributeValue(buffNode.Attributes, "Key", "");
                if (string.IsNullOrWhiteSpace(buffKey))
                    buffKey = buffNode.Name;

                if (string.IsNullOrWhiteSpace(buffKey))
                {
                    DebugUtill.Assert(false, "XML 파싱 오류: 버프 키가 비어있습니다. (Skill: {0})", skillName);
                    continue;
                }

                uint hash;
                if (!uint.TryParse(buffKey, out hash))
                    hash = MathEx.ComputeHash(buffKey);

                buffKeyHashes.Add(hash);
                buffKeys.Add(buffKey);
            }
        }

        private static SkillInfo.SkillGameEventData ParseEventRegistry(XmlNode eventNode, string skillName)
        {
            SkillInfo.SkillGameEventData eventData = new SkillInfo.SkillGameEventData();

            string registryName = XMLHelper.GetAttributeValue(eventNode.Attributes, "Name", "");
            if (string.IsNullOrWhiteSpace(registryName))
            {
                DebugUtill.Assert(false, "XML 파싱 오류: Event Name이 비어있습니다. (Skill: {0})", skillName);
                return eventData;
            }

            if (!uint.TryParse(registryName, out eventData._registryID))
                eventData._registryID = MathEx.ComputeHash(registryName);

            List<GameEventDataBase> gameEvents = new List<GameEventDataBase>();

            foreach (XmlNode childNode in eventNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                GameEventDataBase gameEventData = ParseGameEventNode(childNode, skillName);
                if (gameEventData != null)
                    gameEvents.Add(gameEventData);
            }

            eventData._gameEventDatas = gameEvents.Count > 0 ? gameEvents.ToArray() : null;
            return eventData;
        }

        private static GameEventDataBase ParseGameEventNode(XmlNode eventNode, string skillName)
        {
            if (eventNode == null)
                return null;

            string eventTypeName;
            if (eventNode.Name == "GameEvent")
            {
                eventTypeName = XMLHelper.GetAttributeValue(eventNode.Attributes, "Type", "");
            }
            else
            {
                eventTypeName = eventNode.Name;
            }

            if (string.IsNullOrWhiteSpace(eventTypeName))
            {
                DebugUtill.Assert(false, "XML 파싱 오류: GameEvent Type이 비어있습니다. (Skill: {0})", skillName);
                return null;
            }

            if (!Enum.TryParse(eventTypeName, true, out GameEventType gameEventType))
            {
                DebugUtill.Assert(false, "XML 파싱 오류: 알 수 없는 GameEventType: {0} (Skill: {1})", eventTypeName, skillName);
                return null;
            }

            GameEventDataBase gameEventData = GameEventDataBase.CreateGameEventData(gameEventType);
            if (gameEventData == null)
                return null;

            string targetTypeName = XMLHelper.GetAttributeValue(eventNode.Attributes, "TargetType", "");
            if (!string.IsNullOrWhiteSpace(targetTypeName))
            {
                if (Enum.TryParse(targetTypeName, true, out GameEventTargetType targetType))
                    gameEventData.SetTargetType(targetType);
                else
                    DebugUtill.Assert(false, "XML 파싱 오류: 알 수 없는 GameEventTargetType: {0} (Skill: {1})", targetTypeName, skillName);
            }

            string priorityStr = XMLHelper.GetAttributeValue(eventNode.Attributes, "Priority", "");
            if (!string.IsNullOrWhiteSpace(priorityStr) && int.TryParse(priorityStr, out int priority))
                gameEventData.SetEventPriority(priority);

            XMLHelper.ParseAttributesToObject(eventNode.Attributes, gameEventData,
                new HashSet<string> { "Type", "TargetType", "Priority" });

            return gameEventData;
        }

        private static XmlNode GetSkillInfoNode(XmlDocument doc)
        {
            if (doc == null)
                return null;

            XmlNode node = doc.SelectSingleNode("Root/SkillInfo");
            if (node != null)
                return node;

            node = doc.SelectSingleNode("SkillInfo");
            if (node != null)
                return node;

            return doc.SelectSingleNode("//SkillInfo");
        }

        private static string EscapeXmlAttributeValues(string xmlContent)
        {
            StringBuilder result = new StringBuilder();

            int i = 0;
            while (i < xmlContent.Length)
            {
                char c = xmlContent[i];

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    result.Append(c);
                    i++;

                    while (i < xmlContent.Length && xmlContent[i] != quote)
                    {
                        char valueChar = xmlContent[i];

                        if (valueChar == '&')
                        {
                            if (IsAlreadyEscaped(xmlContent, i))
                                result.Append(valueChar);
                            else
                                result.Append("&amp;");
                        }
                        else if (valueChar == '<')
                        {
                            result.Append("&lt;");
                        }
                        else if (valueChar == '>')
                        {
                            result.Append("&gt;");
                        }
                        else
                        {
                            result.Append(valueChar);
                        }

                        i++;
                    }

                    if (i < xmlContent.Length)
                    {
                        result.Append(xmlContent[i]);
                        i++;
                    }
                }
                else
                {
                    result.Append(c);
                    i++;
                }
            }

            return result.ToString();
        }

        private static bool IsAlreadyEscaped(string content, int ampIndex)
        {
            string[] entities = { "&amp;", "&lt;", "&gt;", "&quot;", "&apos;" };

            foreach (string entity in entities)
            {
                if (ampIndex + entity.Length <= content.Length)
                {
                    string substring = content.Substring(ampIndex, entity.Length);
                    if (substring.Equals(entity, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            if (ampIndex + 2 < content.Length && content[ampIndex + 1] == '#')
            {
                int semiColonIndex = content.IndexOf(';', ampIndex + 2);
                if (semiColonIndex > ampIndex + 2 && semiColonIndex - ampIndex < 10)
                    return true;
            }

            return false;
        }

        private static string WrapXmlForMultiRoot(string xmlContent)
        {
            if (string.IsNullOrEmpty(xmlContent))
                return "<Root></Root>";

            string trimmed = xmlContent.TrimStart();
            if (trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
            {
                int endIndex = trimmed.IndexOf("?>", StringComparison.OrdinalIgnoreCase);
                if (endIndex >= 0)
                {
                    int offset = xmlContent.IndexOf(trimmed, StringComparison.Ordinal);
                    int declarationEnd = offset + endIndex + 2;
                    string declaration = xmlContent.Substring(0, declarationEnd);
                    string rest = xmlContent.Substring(declarationEnd);
                    return declaration + "<Root>" + rest + "</Root>";
                }
            }

            return "<Root>" + xmlContent + "</Root>";
        }
    }
}
