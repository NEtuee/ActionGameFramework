using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public static class GimmickDataXmlParser
    {
        public static GimmickData ParseFromFile(string xmlPath)
        {
            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return ParseFromString(xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "GimmickData XML 파일 읽기 실패: {0}\nError: {1}", xmlPath, e.Message);
                return null;
            }
        }

        public static GimmickData ParseFromString(string xmlContent)
        {
            try
            {
                xmlContent = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(xmlContent));
                return ParseFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "GimmickData XML 파싱 실패\nError: {0}", e.Message);
                return null;
            }
        }

        public static bool UpdateFromFile(GimmickData gimmickData, string xmlPath)
        {
            if (!DebugUtill.Assert(gimmickData != null, "GimmickData 갱신 실패: GimmickData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(System.IO.File.Exists(xmlPath), "GimmickData 갱신 실패: XML 파일을 찾을 수 없습니다: {0}", xmlPath))
                return false;

            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return UpdateFromString(gimmickData, xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "GimmickData XML 파일 읽기 실패: {0}\nError: {1}", xmlPath, e.Message);
                return false;
            }
        }

        public static bool UpdateFromString(GimmickData gimmickData, string xmlContent)
        {
            if (!DebugUtill.Assert(gimmickData != null, "GimmickData 갱신 실패: GimmickData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlContent), "GimmickData 갱신 실패: XML 내용이 비어있습니다."))
                return false;

            try
            {
                xmlContent = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(xmlContent));
                return UpdateFromXmlDocument(gimmickData, doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "GimmickData XML 갱신 실패\nGimmickData: {0}\n오류: {1}", gimmickData.name, e.Message);
                return false;
            }
        }

        private static bool UpdateFromXmlDocument(GimmickData gimmickData, XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//GimmickData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: GimmickData 노드를 찾을 수 없습니다."))
                return false;

            // 기존 참조 보존
            TextAsset savedSourceXmlFile = gimmickData._sourceXmlFile;

            ClearSerializedManagedReferences(gimmickData);
            gimmickData.Clear();

            // 속성 파싱 (Name 등)
            XMLHelper.ParseAttributesToObject(rootNode.Attributes, gimmickData);

            // Tag 파싱 ("one, two, three" → uint[] 해시 배열)
            string tagStr = XMLHelper.GetAttributeValue(rootNode.Attributes, "Tag", "");
            gimmickData._tags = ParseTagsToHashArray(tagStr);

            // 보존된 참조 복원
            gimmickData._sourceXmlFile = savedSourceXmlFile;

            // DefaultState를 인덱스로 변환하기 위해 상태 이름 저장
            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            // GlobalEvent + States 파싱
            List<GimmickEventInfo> globalEvents = new List<GimmickEventInfo>();
            List<ActorBranchInfo> globalBranches = new List<ActorBranchInfo>();
            List<GimmickStateData> states = new List<GimmickStateData>();

            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    ParseGlobalEventContainer(childNode, globalEvents, globalBranches);
                }
                else if (childNode.Name == "Branch")
                {
                    // 루트 레벨 Branch도 허용 (실수/확장 대비)
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    globalBranches.Add(branch);
                }
                else
                {
                    // 나머지는 모두 State 노드로 취급 (노드 이름 == StateName)
                    GimmickStateData state = ParseGimmickState(childNode);
                    if (state != null)
                        states.Add(state);
                }
            }

            if (globalEvents.Count > 0)
                gimmickData._gimmickEvents = globalEvents.ToArray();

            if (globalBranches.Count > 0)
                gimmickData._branches = globalBranches.ToArray();

            gimmickData._states = states.ToArray();
            gimmickData._customValues = XMLHelper.ParseCustomValues(doc, "CustomValue");

            // DefaultStateIndex 설정
            gimmickData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    gimmickData._defaultStateIndex = i;
                    break;
                }
            }

            EditorUtility.SetDirty(gimmickData);
            return true;
        }

        private static void ClearSerializedManagedReferences(GimmickData gimmickData)
        {
            if (gimmickData == null)
                return;

            SerializedObject so = new SerializedObject(gimmickData);
            so.Update();
            ClearAllManagedReferenceProperties(so);
            ClearArrayProperty(so, "_states");
            ClearArrayProperty(so, "_gimmickEvents");
            ClearArrayProperty(so, "_branches");
            ClearArrayProperty(so, "_customValues");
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

        private static void ParseGlobalEventContainer(XmlNode globalEventNode, List<GimmickEventInfo> outEvents, List<ActorBranchInfo> outBranches)
        {
            foreach (XmlNode childNode in globalEventNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "Event")
                {
                    GimmickEventInfo evt = ParseGimmickEvent(childNode);
                    outEvents.Add(evt);
                }
                else if (childNode.Name == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    outBranches.Add(branch);
                }
            }
        }

        private static GimmickStateData ParseGimmickState(XmlNode stateNode)
        {
            GimmickStateData state = new GimmickStateData();
            state._name = stateNode.Name;

            // 혹시 확장될 속성 대비
            XMLHelper.ParseAttributesToObject(stateNode.Attributes, state);

            List<GimmickEventInfo> events = new List<GimmickEventInfo>();
            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();

            foreach (XmlNode childNode in stateNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "Event")
                {
                    GimmickEventInfo evt = ParseGimmickEvent(childNode);
                    events.Add(evt);
                }
                else if (childNode.Name == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    branches.Add(branch);
                }
                else if (childNode.Name == "MovementInput")
                {
                    state._movementInput = ParseMovementInput(state._movementType, childNode);
                }
            }

            if (events.Count > 0)
                state._gimmickEvents = events.ToArray();

            if (branches.Count > 0)
                state._branches = branches.ToArray();

            return state;
        }

        private static MovementInputBase ParseMovementInput(ActorMovementType movementType, XmlNode node)
        {
            MovementInputBase movementInput = null;
            switch (movementType)
            {
                case ActorMovementType.FrameMove:
                    movementInput = new FrameMovementInput();
                    break;
                case ActorMovementType.RootMotion:
                    movementInput = new RootMotionMovementInput();
                    break;
                case ActorMovementType.RopeSwing:
                    movementInput = new RopeSwingMovementInput();
                    break;
                case ActorMovementType.Track:
                    movementInput = new TrackMovementInput();
                    break;
                default:
                    break;
            }

            if (movementInput == null)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: MovementInput 타입을 찾을 수 없습니다: {0}", node.Name);
                return null;
            }

            XMLHelper.ParseAttributesToObject(node.Attributes, movementInput);

            return movementInput;
        }

        private static GimmickEventInfo ParseGimmickEvent(XmlNode eventNode)
        {
            string eventName = XMLHelper.GetAttributeValue(eventNode.Attributes, "Name", "");
            string keyName = XMLHelper.GetAttributeValue(eventNode.Attributes, "Key", "");

            GimmickEventInfo evt = new GimmickEventInfo();
            evt._eventNameHash = MathEx.ComputeHash(eventName);
            evt._eventKeyHash = string.IsNullOrEmpty(keyName) ? 0 : MathEx.ComputeHash(keyName);

            List<GimmickEventConditionalGroup> conditionalGroups = new List<GimmickEventConditionalGroup>();
            List<GameEventDataBase> gameEvents = new List<GameEventDataBase>();
            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();

            XmlNodeList nodes = eventNode.ChildNodes;
            for (int idx = 0; idx < nodes.Count; idx++)
            {
                XmlNode childNode = nodes[idx];
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "If")
                {
                    // Group consecutive If + ElseIf* + Else? as a single chain.
                    List<GimmickEventConditionalBlock> groupBlocks = new List<GimmickEventConditionalBlock>();

                    // Start with current block
                    groupBlocks.Add(ParseConditionalBlock(childNode));

                    // Consume following ElseIf/Else
                    int j = idx + 1;
                    bool hadElse = false;
                    for (; j < nodes.Count; j++)
                    {
                        XmlNode n = nodes[j];
                        if (n.NodeType != XmlNodeType.Element)
                            continue;

                        if (n.Name != "ElseIf" && n.Name != "Else")
                            break;

                        if (hadElse)
                        {
                            DebugUtill.Assert(false, "GimmickData XML 파싱 오류: <Else> 뒤에는 <ElseIf>/<Else>를 둘 수 없습니다. [Event: {0}]", eventName);
                            throw new InvalidOperationException("Invalid conditional chain: Else followed by ElseIf/Else");
                        }

                        groupBlocks.Add(ParseConditionalBlock(n));

                        if (n.Name == "Else")
                        {
                            hadElse = true;
                            // Else terminates this chain.
                            j++;
                            break;
                        }
                    }

                    // Move outer index to the last consumed node (j points to next candidate)
                    idx = j - 1;

                    GimmickEventConditionalGroup group = new GimmickEventConditionalGroup();
                    group._blocks = groupBlocks.ToArray();
                    conditionalGroups.Add(group);
                }
                else if (childNode.Name == "ElseIf" || childNode.Name == "Else")
                {
                    DebugUtill.Assert(false, "GimmickData XML 파싱 오류: <ElseIf>/<Else>는 반드시 <If> 뒤에 와야 합니다. [Event: {0}]", eventName);
                    throw new InvalidOperationException("Invalid conditional chain: ElseIf/Else without If");
                }
                else if (childNode.Name == "GameEvent")
                {
                    // 기존 GameEvent 파서 재사용 (ActionGameEventData -> _gameEventData)
                    ActionGameEventData actionGameEvent = XMLHelper.ParseGameEvent(childNode);
                    if (actionGameEvent != null && actionGameEvent._gameEventData != null)
                        gameEvents.Add(actionGameEvent._gameEventData);
                }
                else if (childNode.Name == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    branches.Add(branch);
                }
                else
                {
                    // ValueSet, ValueAdd, ValueStatSync 축약어 지원
                    GameEventDataBase eventData = XMLHelper.CreateCustomValueEventData(childNode.Name);
                    if (eventData != null)
                    {
                        XMLHelper.ParseAttributesToObject(childNode.Attributes, eventData);
                        gameEvents.Add(eventData);
                    }
                }
            }

            if (conditionalGroups.Count > 0)
                evt._conditionalGroups = conditionalGroups.ToArray();

            if (gameEvents.Count > 0)
                evt._gameEventData = gameEvents.ToArray();

            if (branches.Count > 0)
                evt._branches = branches.ToArray();

            return evt;
        }

        private static GimmickEventConditionalBlock ParseConditionalBlock(XmlNode ifNode)
        {
            string conditionStr = "";
            string targetConditionStr = "";
            bool isElse = false;

            if (ifNode.Name == "Else")
            {
                isElse = true;
            }
            else
            {
                conditionStr = XMLHelper.GetAttributeValue(ifNode.Attributes, "Condition", "");
                targetConditionStr = XMLHelper.GetAttributeValue(ifNode.Attributes, "TargetCondition", "");
            }

            List<GameEventDataBase> gameEvents = new List<GameEventDataBase>();
            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();

            foreach (XmlNode childNode in ifNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "GameEvent")
                {
                    ActionGameEventData actionGameEvent = XMLHelper.ParseGameEvent(childNode);
                    if (actionGameEvent != null && actionGameEvent._gameEventData != null)
                        gameEvents.Add(actionGameEvent._gameEventData);
                }
                else if (childNode.Name == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    branches.Add(branch);
                }
                else
                {
                    // ValueSet, ValueAdd, ValueStatSync 축약어 지원
                    GameEventDataBase eventData = XMLHelper.CreateCustomValueEventData(childNode.Name);
                    if (eventData != null)
                    {
                        XMLHelper.ParseAttributesToObject(childNode.Attributes, eventData);
                        gameEvents.Add(eventData);
                    }
                }
            }

            GimmickEventConditionalBlock block = new GimmickEventConditionalBlock();
            block._isElse = isElse;
            block._conditionGroups = isElse ? new ActorConditionGroup[0] : XMLHelper.ParseConditionGroups(conditionStr);
            block._targetConditionGroups = isElse ? new ActorConditionGroup[0] : XMLHelper.ParseConditionGroups(targetConditionStr);

            if (gameEvents.Count > 0)
                block._gameEventData = gameEvents.ToArray();

            if (branches.Count > 0)
                block._branches = branches.ToArray();

            return block;
        }

        private static uint[] ParseTagsToHashArray(string tagStr)
        {
            if (string.IsNullOrWhiteSpace(tagStr))
                return null;

            string[] parts = tagStr.Split(',');
            List<uint> hashes = new List<uint>(parts.Length);
            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;

                if (uint.TryParse(trimmed, out uint parsed))
                    hashes.Add(parsed);
                else
                    hashes.Add(MathEx.ComputeHash(trimmed));
            }

            return hashes.Count > 0 ? hashes.ToArray() : null;
        }

        private static GimmickData ParseFromXmlDocument(XmlDocument doc)
        {
            XmlNode rootNode = doc.SelectSingleNode("//GimmickData");
            if (!DebugUtill.Assert(rootNode != null, "XML 파싱 오류: GimmickData 노드를 찾을 수 없습니다."))
                return null;

            GimmickData gimmickData = ScriptableObject.CreateInstance<GimmickData>();

            XMLHelper.ParseAttributesToObject(rootNode.Attributes, gimmickData);

            // Tag 파싱 ("one, two, three" → uint[] 해시 배열)
            string tagStr = XMLHelper.GetAttributeValue(rootNode.Attributes, "Tag", "");
            gimmickData._tags = ParseTagsToHashArray(tagStr);

            string defaultStateName = XMLHelper.GetAttributeValue(rootNode.Attributes, "DefaultState", "");

            List<GimmickEventInfo> globalEvents = new List<GimmickEventInfo>();
            List<ActorBranchInfo> globalBranches = new List<ActorBranchInfo>();
            List<GimmickStateData> states = new List<GimmickStateData>();

            foreach (XmlNode childNode in rootNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "GlobalEvent")
                {
                    ParseGlobalEventContainer(childNode, globalEvents, globalBranches);
                }
                else if (childNode.Name == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    globalBranches.Add(branch);
                }
                else
                {
                    GimmickStateData state = ParseGimmickState(childNode);
                    if (state != null)
                        states.Add(state);
                }
            }

            if (globalEvents.Count > 0)
                gimmickData._gimmickEvents = globalEvents.ToArray();

            if (globalBranches.Count > 0)
                gimmickData._branches = globalBranches.ToArray();

            gimmickData._states = states.ToArray();
            gimmickData._customValues = XMLHelper.ParseCustomValues(doc);

            gimmickData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i]._name == defaultStateName)
                {
                    gimmickData._defaultStateIndex = i;
                    break;
                }
            }

            return gimmickData;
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
