using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public static class AIDataXmlParser
    {
        #region AILogicData Parsing

        public static AILogicData ParseLogicFromFile(string xmlPath)
        {
            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return ParseLogicFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AILogicData XML 파일 읽기 실패: {0}\n오류: {1}", xmlPath, e.Message);
                return null;
            }
        }

        public static AILogicData ParseLogicFromString(string xmlContent)
        {
            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return ParseLogicFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AILogicData XML 문자열 파싱 실패: {0}", e.Message);
                return null;
            }
        }

        public static bool UpdateLogicFromFile(AILogicData logicData, string xmlPath)
        {
            if (!DebugUtill.Assert(logicData != null, "AILogicData 갱신 실패: AILogicData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(System.IO.File.Exists(xmlPath), "AILogicData 갱신 실패: XML 파일을 찾을 수 없습니다: {0}", xmlPath))
                return false;

            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return UpdateLogicFromString(logicData, xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AILogicData 갱신 실패: XML 파일 읽기 오류\n파일: {0}\n오류: {1}", xmlPath, e.Message);
                return false;
            }
        }

        public static bool UpdateLogicFromString(AILogicData logicData, string xmlContent)
        {
            if (!DebugUtill.Assert(logicData != null, "AILogicData 갱신 실패: AILogicData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlContent), "AILogicData 갱신 실패: XML 내용이 비어있습니다."))
                return false;

            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return UpdateLogicFromXmlDocument(logicData, doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AILogicData 갱신 실패: XML 파싱 오류\n오류: {0}", e.Message);
                return false;
            }
        }

        private static AILogicData ParseLogicFromXmlDocument(XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//AILogicData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: AILogicData 노드를 찾을 수 없습니다."))
                return null;

            AILogicData logicData = ScriptableObject.CreateInstance<AILogicData>();

            // 속성 파싱
            XMLHelper.ParseAttributesToObject(rootNode.Attributes, logicData);

            // DefaultState를 인덱스로 변환하기 위해 상태 이름 저장
            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            // LogicStates 파싱
            AISignalData[] globalSignals = null;
            List<AILogicStateData> states = new List<AILogicStateData>();
            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "CustomValue")
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    globalSignals = ParseGlobalSignalData(childNode);
                    continue;
                }

                AILogicStateData state = ParseLogicState(childNode);
                if (state != null)
                    states.Add(state);
            }

            logicData._globalSignalData = globalSignals;
            logicData._logicStates = states.ToArray();
            logicData._logicValues = XMLHelper.ParseCustomValues(doc);

            // DefaultStateIndex 설정
            logicData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    logicData._defaultStateIndex = i;
                    break;
                }
            }

            return logicData;
        }

        private static bool UpdateLogicFromXmlDocument(AILogicData logicData, XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//AILogicData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: AILogicData 노드를 찾을 수 없습니다."))
                return false;

            ClearSerializedManagedReferences(logicData);
            logicData.Clear();

            // 속성 파싱
            XMLHelper.ParseAttributesToObject(rootNode.Attributes, logicData);

            // DefaultState를 인덱스로 변환하기 위해 상태 이름 저장
            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            // LogicStates 파싱
            AISignalData[] globalSignals = null;
            List<AILogicStateData> states = new List<AILogicStateData>();
            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "CustomValue")
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    globalSignals = ParseGlobalSignalData(childNode);
                    continue;
                }

                AILogicStateData state = ParseLogicState(childNode);
                if (state != null)
                    states.Add(state);
            }

            logicData._globalSignalData = globalSignals;
            logicData._logicStates = states.ToArray();
            logicData._logicValues = XMLHelper.ParseCustomValues(doc);

            // DefaultStateIndex 설정
            logicData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    logicData._defaultStateIndex = i;
                    break;
                }
            }

            EditorUtility.SetDirty(logicData);
            return true;
        }

        private static AILogicStateData ParseLogicState(XmlNode stateNode)
        {
            AILogicStateData state = new AILogicStateData();
            state._name = stateNode.Name;

            XMLHelper.ParseAttributesToObject(stateNode.Attributes, state);

            List<AISignalData> signals = new List<AISignalData>();
            List<AICustomSignalData> customSignals = new List<AICustomSignalData>();

            foreach (XmlNode childNode in stateNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                // Signal 노드 파싱 (EnterState, ExitState, Update, Frame)
                if (Enum.TryParse(nodeName, true, out AISignalType signalType))
                {
                    AISignalData signal = ParseSignalData(childNode, signalType);
                    if (signal != null)
                        signals.Add(signal);
                }
                // CustomSignal 파싱
                else if (nodeName == "CustomSignal")
                {
                    AICustomSignalData customSignal = ParseCustomSignalData(childNode);
                    if (customSignal != null)
                        customSignals.Add(customSignal);
                }
                // LogicInput 파싱
                else if (nodeName == "LogicInput")
                {
                    state._logicInput = ParseLogicStateInput(state._logicType, childNode);
                }
            }

            if (signals.Count > 0)
                state._logicSignalData = signals.ToArray();

            if (customSignals.Count > 0)
                state._aiCustomSignalData = customSignals.ToArray();

            return state;
        }

        private static AILogicStateInputBase ParseLogicStateInput(AILogicType logicType, XmlNode node)
        {
            AILogicStateInputBase input = null;
            switch (logicType)
            {
                case AILogicType.PathFollow:
                    input = new PathFollowInput();
                    break;
                case AILogicType.Basic:
                    return null;
                default:
                    break;
            }

            if (input == null)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: LogicInput 타입을 찾을 수 없습니다: {0}", node.Name);
                return null;
            }

            XMLHelper.ParseAttributesToObject(node.Attributes, input);
            return input;
        }

        #endregion

        #region AIData Parsing

        public static AIData ParseFromFile(string xmlPath)
        {
            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return ParseFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AIData XML 파일 읽기 실패: {0}\n오류: {1}", xmlPath, e.Message);
                return null;
            }
        }

        public static AIData ParseFromString(string xmlContent)
        {
            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return ParseFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AIData XML 문자열 파싱 실패: {0}", e.Message);
                return null;
            }
        }

        public static bool UpdateFromFile(AIData aiData, string xmlPath)
        {
            if (!DebugUtill.Assert(aiData != null, "AIData 갱신 실패: AIData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(System.IO.File.Exists(xmlPath), "AIData 갱신 실패: XML 파일을 찾을 수 없습니다: {0}", xmlPath))
                return false;

            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return UpdateFromString(aiData, xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AIData 갱신 실패: XML 파일 읽기 오류\n파일: {0}\n오류: {1}", xmlPath, e.Message);
                return false;
            }
        }

        public static bool UpdateFromString(AIData aiData, string xmlContent)
        {
            if (!DebugUtill.Assert(aiData != null, "AIData 갱신 실패: AIData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlContent), "AIData 갱신 실패: XML 내용이 비어있습니다."))
                return false;

            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);
                string wrappedXml = WrapWithRootElement(escapedXml);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(wrappedXml);

                return UpdateFromXmlDocument(aiData, doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "AIData 갱신 실패: XML 파싱 오류\n오류: {0}", e.Message);
                return false;
            }
        }

        private static AIData ParseFromXmlDocument(XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//AIData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: AIData 노드를 찾을 수 없습니다."))
                return null;

            AIData aiData = ScriptableObject.CreateInstance<AIData>();

            // 속성 파싱
            XMLHelper.ParseAttributesToObject(rootNode.Attributes, aiData);

            // DefaultState를 인덱스로 변환하기 위해 상태 이름 저장
            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            // AIStates 파싱
            AISignalData[] globalSignals = null;
            List<AIStateData> states = new List<AIStateData>();
            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "CustomValue")
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    globalSignals = ParseGlobalSignalData(childNode);
                    continue;
                }

                AIStateData state = ParseAIState(childNode);
                if (state != null)
                    states.Add(state);
            }

            aiData._globalSignalData = globalSignals;
            aiData._aiStates = states.ToArray();
            aiData._aiValues = XMLHelper.ParseCustomValues(doc);

            // DefaultStateIndex 설정
            aiData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    aiData._defaultStateIndex = i;
                    break;
                }
            }

            return aiData;
        }

        private static bool UpdateFromXmlDocument(AIData aiData, XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//AIData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: AIData 노드를 찾을 수 없습니다."))
                return false;

            ClearSerializedManagedReferences(aiData);
            aiData.Clear();

            // 속성 파싱
            XMLHelper.ParseAttributesToObject(rootNode.Attributes, aiData);

            // DefaultState를 인덱스로 변환하기 위해 상태 이름 저장
            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            // AIStates 파싱
            AISignalData[] globalSignals = null;
            List<AIStateData> states = new List<AIStateData>();
            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "CustomValue")
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    globalSignals = ParseGlobalSignalData(childNode);
                    continue;
                }

                AIStateData state = ParseAIState(childNode);
                if (state != null)
                    states.Add(state);
            }

            aiData._globalSignalData = globalSignals;
            aiData._aiStates = states.ToArray();
            aiData._aiValues = XMLHelper.ParseCustomValues(doc);

            // DefaultStateIndex 설정
            aiData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    aiData._defaultStateIndex = i;
                    break;
                }
            }

            EditorUtility.SetDirty(aiData);
            return true;
        }

        private static void ClearSerializedManagedReferences(AILogicData logicData)
        {
            if (logicData == null)
                return;

            SerializedObject so = new SerializedObject(logicData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_logicStates");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ClearSerializedManagedReferences(AIData aiData)
        {
            if (aiData == null)
                return;

            SerializedObject so = new SerializedObject(aiData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_aiStates");
            so.ApplyModifiedPropertiesWithoutUndo();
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

        private static AIStateData ParseAIState(XmlNode stateNode)
        {
            AIStateData state = new AIStateData();
            state._name = stateNode.Name;

            // AILogic 속성 처리 (ScriptableObject 참조)
            string aiLogicName = XMLHelper.GetAttributeValue(stateNode.Attributes, "AILogic", "");
            if (!string.IsNullOrEmpty(aiLogicName))
            {
                // 프로젝트 내에서 AILogicData 에셋 검색
                string[] guids = AssetDatabase.FindAssets($"t:AILogicData {aiLogicName}");
                foreach (string guid in guids)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    AILogicData logicData = AssetDatabase.LoadAssetAtPath<AILogicData>(assetPath);
                    if (logicData != null && logicData._name == aiLogicName)
                    {
                        state._aiLogic = logicData;
                        break;
                    }
                }
            }

            // 나머지 속성 파싱 (AILogic 제외)
            XMLHelper.ParseAttributesToObject(stateNode.Attributes, state, new HashSet<string> { "AILogic" });

            List<AISignalData> signals = new List<AISignalData>();
            List<AICustomSignalData> customSignals = new List<AICustomSignalData>();

            foreach (XmlNode childNode in stateNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                // Signal 노드 파싱 (EnterState, ExitState, Update, Frame)
                if (Enum.TryParse(nodeName, true, out AISignalType signalType))
                {
                    AISignalData signal = ParseSignalData(childNode, signalType);
                    if (signal != null)
                        signals.Add(signal);
                }
                // CustomSignal 파싱
                else if (nodeName == "CustomSignal")
                {
                    AICustomSignalData customSignal = ParseCustomSignalData(childNode);
                    if (customSignal != null)
                        customSignals.Add(customSignal);
                }
            }

            if (signals.Count > 0)
                state._aiSignalData = signals.ToArray();

            if (customSignals.Count > 0)
                state._aiCustomSignalData = customSignals.ToArray();

            // Logic CustomValue Override 파싱 ('_' 접두사 속성)
            List<CustomValueData> overrides = new List<CustomValueData>();
            foreach (XmlAttribute attr in stateNode.Attributes)
            {
                if (!attr.Name.StartsWith("_"))
                    continue;

                string valueName = attr.Name.Substring(1);
                if (string.IsNullOrWhiteSpace(valueName))
                    continue;

                CustomFloat customFloatValue = XMLHelper.ParseCustomFloatValue(attr.Value);

                uint nameHash = 0u;
                if (!uint.TryParse(valueName, out nameHash))
                    nameHash = MathEx.ComputeHash(valueName);

                overrides.Add(new CustomValueData
                {
#if UNITY_EDITOR
                    _name = valueName,
#endif
                    _nameHash = nameHash,
					_value = customFloatValue,
                });
            }

            if (overrides.Count > 0)
                state._logicCustomValueOverrides = overrides.ToArray();

            return state;
        }

        #endregion

        #region Common Parsing Methods

        private static AISignalData[] ParseGlobalSignalData(XmlNode globalEventNode)
        {
            if (globalEventNode == null)
                return null;

            List<AISignalData> signals = new List<AISignalData>();

            foreach (XmlNode childNode in globalEventNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (Enum.TryParse(childNode.Name, true, out AISignalType signalType) == false)
                    continue;

                if (signalType != AISignalType.Frame)
                    continue;

                AISignalData signal = ParseSignalData(childNode, signalType);
                if (signal != null)
                    signals.Add(signal);
            }

            return signals.Count > 0 ? signals.ToArray() : null;
        }

        private static AISignalData ParseSignalData(XmlNode signalNode, AISignalType signalType)
        {
            AISignalData signal = new AISignalData();
            signal._signalType = signalType;

            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();
            List<GameEventDataBase> gameEvents = new List<GameEventDataBase>();

            foreach (XmlNode childNode in signalNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                if (nodeName == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    branches.Add(branch);
                }
                else if (nodeName == "GameEvent")
                {
                    ActionGameEventData actionGameEvent = XMLHelper.ParseGameEvent(childNode);
                    if (actionGameEvent != null && actionGameEvent._gameEventData != null)
                        gameEvents.Add(actionGameEvent._gameEventData);
                }
            }

            if (branches.Count > 0)
                signal._branches = branches.ToArray();

            if (gameEvents.Count > 0)
                signal._gameEvents = gameEvents.ToArray();

            return signal;
        }

        private static AICustomSignalData ParseCustomSignalData(XmlNode signalNode)
        {
            AICustomSignalData signal = new AICustomSignalData();

            XMLHelper.ParseAttributesToObject(signalNode.Attributes, signal);

            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();
            List<GameEventDataBase> gameEvents = new List<GameEventDataBase>();

            foreach (XmlNode childNode in signalNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                if (nodeName == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    branches.Add(branch);
                }
                else if (nodeName == "GameEvent")
                {
                    ActionGameEventData actionGameEvent = XMLHelper.ParseGameEvent(childNode);
                    if (actionGameEvent != null && actionGameEvent._gameEventData != null)
                        gameEvents.Add(actionGameEvent._gameEventData);
                }
            }

            if (branches.Count > 0)
                signal._branches = branches.ToArray();

            if (gameEvents.Count > 0)
                signal._gameEvents = gameEvents.ToArray();

            return signal;
        }

        #endregion

        #region XML Escape Helper

        private static string WrapWithRootElement(string xmlContent)
        {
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
                            {
                                result.Append(valueChar);
                            }
                            else
                            {
                                result.Append("&amp;");
                            }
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
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
