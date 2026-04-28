using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public static class ActionDataXmlParser
    {
        public static ActionData ParseFromFile(string xmlPath)
        {
            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                string escapedXml = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(escapedXml));

                return ParseFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "XML 파일 읽기 실패: {0}\n오류: {1}", xmlPath, e.Message);
                return null;
            }
        }

        public static ActionData ParseFromString(string xmlContent)
        {
            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(escapedXml));

                return ParseFromXmlDocument(doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "XML 문자열 파싱 실패: {0}", e.Message);
                return null;
            }
        }

        public static bool UpdateFromFile(ActionData actionData, string xmlPath)
        {
            if (!DebugUtill.Assert(actionData != null, "ActionData 갱신 실패: ActionData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(System.IO.File.Exists(xmlPath), "ActionData 갱신 실패: XML 파일을 찾을 수 없습니다: {0}", xmlPath))
                return false;

            try
            {
                string xmlContent = System.IO.File.ReadAllText(xmlPath);
                return UpdateFromString(actionData, xmlContent);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "ActionData 갱신 실패: XML 파일 읽기 오류\n파일: {0}\n오류: {1}", xmlPath, e.Message);
                return false;
            }
        }

        public static bool UpdateFromString(ActionData actionData, string xmlContent)
        {
            if (!DebugUtill.Assert(actionData != null, "ActionData 갱신 실패: ActionData가 null입니다."))
                return false;

            if (!DebugUtill.Assert(!string.IsNullOrEmpty(xmlContent), "ActionData 갱신 실패: XML 내용이 비어있습니다."))
                return false;

            try
            {
                string escapedXml = EscapeXmlAttributeValues(xmlContent);

                XmlDocument doc = new XmlDocument();
                doc.LoadXml(WrapXmlForMultiRoot(escapedXml));

                return UpdateFromXmlDocument(actionData, doc);
            }
            catch (Exception e)
            {
                DebugUtill.Assert(false, "ActionData 갱신 실패: XML 파싱 오류\n오류: {0}", e.Message);
                return false;
            }
        }

        private static bool UpdateFromXmlDocument(ActionData actionData, XmlDocument doc)
        {
            return BuildActionData(doc, actionData, true, true) != null;
        }

        private static string EscapeXmlAttributeValues(string xmlContent)
        {
            StringBuilder result = new StringBuilder();

            // 속성 값을 찾아서 이스케이프 처리
            // 패턴: 속성명="값" 또는 속성명='값'
            int i = 0;
            while (i < xmlContent.Length)
            {
                char c = xmlContent[i];

                // 속성 값 시작 (따옴표 또는 작은따옴표)
                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    result.Append(c);
                    i++;

                    // 속성 값 내용 처리
                    while (i < xmlContent.Length && xmlContent[i] != quote)
                    {
                        char valueChar = xmlContent[i];

                        // 이미 이스케이프된 엔티티인지 확인
                        if (valueChar == '&')
                        {
                            // 이미 이스케이프된 엔티티인지 확인
                            if (IsAlreadyEscaped(xmlContent, i))
                            {
                                // 이미 이스케이프된 경우 그대로 복사
                                result.Append(valueChar);
                            }
                            else
                            {
                                // 이스케이프되지 않은 & -> &amp;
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

                    // 닫는 따옴표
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
            // 알려진 XML 엔티티들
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

            // 숫자 엔티티 확인 (&#123; 또는 &#x1A;)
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

        private static ActionData ParseFromXmlDocument(XmlDocument doc)
        {
            ActionData actionData = ScriptableObject.CreateInstance<ActionData>();

            return BuildActionData(doc, actionData, false, false);
        }

        private static ActionData BuildActionData(XmlDocument doc, ActionData actionData, bool preserveReferences, bool markDirty)
        {
            XmlNode actionDataNode = GetActionDataNode(doc);
            if (!DebugUtill.Assert(actionDataNode != null, "XML 파싱 오류: ActionData 노드를 찾을 수 없습니다."))
                return null;

            SpriteSheetPack savedSpriteSheetPack = null;
            TextAsset savedSourceXmlFile = null;

            if (actionData != null && preserveReferences)
            {
                savedSpriteSheetPack = actionData._spriteSheetPack;
                savedSourceXmlFile = actionData._sourceXmlFile;
                actionData.Clear();
            }

            XMLHelper.ParseAttributesToObject(actionDataNode.Attributes, actionData);

            if (preserveReferences)
            {
                actionData._spriteSheetPack = savedSpriteSheetPack;
                actionData._sourceXmlFile = savedSourceXmlFile;
            }

            string defaultStateName = XMLHelper.GetAttributeValue(actionDataNode.Attributes, "DefaultState", "");
            uint defaultStateHash = 0u;
            if (!string.IsNullOrWhiteSpace(defaultStateName))
            {
                if (!uint.TryParse(defaultStateName, out defaultStateHash))
                    defaultStateHash = MathEx.ComputeHash(defaultStateName);
            }

            List<ActionStateData> states = new List<ActionStateData>();
            List<ActorBranchInfo> branches = new List<ActorBranchInfo>();
            Dictionary<string, List<ActorBranchInfo>> branchSets = ParseBranchSets(doc);
            foreach (XmlNode childNode in actionDataNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                if (childNode.Name == "BranchSet")
                    continue;

                ActionStateData state = ParseActionState(childNode, branches, branchSets);
                if (state == null)
                    return null;

                states.Add(state);
            }

            actionData._actionStates = states.ToArray();
            actionData._branches = branches.Count > 0 ? branches.ToArray() : null;
            actionData._actionValues = XMLHelper.ParseCustomValues(doc);
            actionData._actionEventRegistries = ParseGlobalEventSubscriptions(doc);

            actionData._defaultStateIndex = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (defaultStateHash != 0u && states[i]._nameHash == defaultStateHash)
                {
                    actionData._defaultStateIndex = i;
                    break;
                }
            }

            if (markDirty)
                EditorUtility.SetDirty(actionData);

            return actionData;
        }

        private static ActionStateData ParseActionState(XmlNode stateNode, List<ActorBranchInfo> branches, Dictionary<string, List<ActorBranchInfo>> branchSets)
        {
            ActionStateData state = new ActionStateData();
#if UNITY_EDITOR
            state._name = stateNode.Name;
#endif
            if (!string.IsNullOrWhiteSpace(stateNode.Name))
            {
                if (!uint.TryParse(stateNode.Name, out state._nameHash))
                    state._nameHash = MathEx.ComputeHash(stateNode.Name);
            }

            XMLHelper.ParseAttributesToObject(stateNode.Attributes, state);

            List<string> animationNames = new List<string>();
            List<ActionAnimationInfo> animationInfos = new List<ActionAnimationInfo>();
            List<ActionGameEventData> gameEvents = new List<ActionGameEventData>();
            List<int> branchIndices = new List<int>();

            foreach (XmlNode childNode in stateNode.ChildNodes)
            {
                if (childNode.NodeType != XmlNodeType.Element)
                    continue;

                string nodeName = childNode.Name;

                if (nodeName == "Animation")
                {
                    string animName = XMLHelper.GetAttributeValue(childNode.Attributes, "Name", "");
                    ActionAnimationInfo animationInfo = new ActionAnimationInfo();
                    List<ActionAnimationFrameTagData> frameTags = new List<ActionAnimationFrameTagData>();
                    List<ActionAnimationSpeedData> animationSpeeds = new List<ActionAnimationSpeedData>();
                    List<ActionAnimationMoveSpeedData> moveSpeeds = new List<ActionAnimationMoveSpeedData>();

                    if (!string.IsNullOrEmpty(animName))
                    {
                        animationNames.Add(animName);
                        animationInfos.Add(animationInfo);
                    }

                    // Animation 내부의 GameEvent 파싱
                    foreach (XmlNode eventNode in childNode.ChildNodes)
                    {
                        if (eventNode.NodeType != XmlNodeType.Element)
                            continue;

                        if (eventNode.Name == "FrameTag")
                        {
                            ActionAnimationFrameTagData frameTag = ParseAnimationFrameTagNode(eventNode);
                            if (frameTag != null)
                                frameTags.Add(frameTag);
                            continue;
                        }

                        if (eventNode.Name == "AnimationSpeed")
                        {
                            ActionAnimationSpeedData animationSpeed = ParseAnimationSpeedNode(eventNode);
                            if (animationSpeed != null)
                                animationSpeeds.Add(animationSpeed);
                            continue;
                        }

                        if (eventNode.Name == "MoveSpeed")
                        {
                            ActionAnimationMoveSpeedData moveSpeed = ParseAnimationMoveSpeedNode(eventNode);
                            if (moveSpeed != null)
                                moveSpeeds.Add(moveSpeed);
                            continue;
                        }

                        ActionGameEventData parsedEvent = ParseAnimationEventNode(eventNode);
                        if (parsedEvent != null)
                            gameEvents.Add(parsedEvent);
                    }

                    if (frameTags.Count > 0)
                        animationInfo._frameTags = frameTags.ToArray();

                    if (animationSpeeds.Count > 0)
                        animationInfo._animationSpeeds = animationSpeeds.ToArray();

                    if (moveSpeeds.Count > 0)
                        animationInfo._moveSpeeds = moveSpeeds.ToArray();
                }
                else if (nodeName == "Branch")
                {
                    ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                    int existingIndex = FindDuplicateBranchIndex(branches, branch);
                    if (existingIndex >= 0)
                    {
                        branchIndices.Add(existingIndex);
                    }
                    else
                    {
                        branches.Add(branch);
                        branchIndices.Add(branches.Count - 1);
                    }
                }
                else if (nodeName == "UseBranchSet")
                {
                    string setName = XMLHelper.GetAttributeValue(childNode.Attributes, "Name", "");
                    if (!string.IsNullOrEmpty(setName) && branchSets != null && branchSets.TryGetValue(setName, out List<ActorBranchInfo> setBranches))
                    {
                        foreach (ActorBranchInfo setBranch in setBranches)
                        {
                            int existingIndex = FindDuplicateBranchIndex(branches, setBranch);
                            if (existingIndex >= 0)
                            {
                                branchIndices.Add(existingIndex);
                            }
                            else
                            {
                                branches.Add(setBranch);
                                branchIndices.Add(branches.Count - 1);
                            }
                        }
                    }
                    else
                    {
                        DebugUtill.Assert(false, "XML 파싱 오류: BranchSet을 찾을 수 없습니다: {0}", setName);
                    }
                }
                else if (nodeName == "MovementInput")
                {
                    state._movementInput = ParseMovementInput(state._movementType, childNode);
                }
            }

            if (animationNames.Count > 0)
                state._animationNames = animationNames.ToArray();

            if (animationInfos.Count > 0)
                state._animations = animationInfos.ToArray();

            if (gameEvents.Count > 0)
                state._gameEvents = gameEvents.ToArray();

            if (branchIndices.Count > 0)
                state._branchIndices = branchIndices.ToArray();

            if (state._actionFlow)
            {
                if (!DebugUtill.Assert(state._branchIndices != null && state._branchIndices.Length > 0,
                    "ActionFlow 상태 '{0}'에 Branch가 없습니다. ActionFlow는 반드시 하나 이상의 Branch를 포함해야 합니다.", stateNode.Name))
                {
                    return null;
                }
            }

            if (state._isActionSelection)
            {
                DebugUtill.Assert(state._branchIndices != null && state._branchIndices.Length > 0,
                    "ActionSelection 상태 '{0}'에 Branch가 하나도 없습니다. ActionSelection은 반드시 Branch를 포함해야 합니다.", stateNode.Name);

                bool hasUnconditionalBranch = false;
                if (state._branchIndices != null)
                {
                    foreach (int bi in state._branchIndices)
                    {
                        if (bi >= 0 && bi < branches.Count)
                        {
                            ActorBranchInfo b = branches[bi];
                            if (b._conditionGroups == null || b._conditionGroups.Length == 0)
                            {
                                hasUnconditionalBranch = true;
                                break;
                            }
                        }
                    }
                }
                DebugUtill.Assert(hasUnconditionalBranch,
                    "ActionSelection 상태 '{0}'에 조건 없는 Branch가 없습니다. 반드시 하나 이상의 무조건 Branch가 필요합니다.", stateNode.Name);
            }

            return state;
        }

        private static ActionAnimationFrameTagData ParseAnimationFrameTagNode(XmlNode frameTagNode)
        {
            if (frameTagNode == null || frameTagNode.Attributes == null)
                return null;

            ActionAnimationFrameTagData frameTag = new ActionAnimationFrameTagData();

            string tagName = XMLHelper.GetAttributeValue(frameTagNode.Attributes, "Name", "");
            if (string.IsNullOrWhiteSpace(tagName))
            {
                DebugUtill.Assert(false, "XML 파싱 오류: FrameTag Name이 지정되지 않았습니다.");
                return null;
            }

            if (!uint.TryParse(tagName, out frameTag._nameHash))
                frameTag._nameHash = MathEx.ComputeHash(tagName);

            if (TryParseAnimationRangeNode(frameTagNode, frameTag, $"FrameTag Name: {tagName}") == false)
                return null;

            return frameTag;
        }

        private static ActionAnimationSpeedData ParseAnimationSpeedNode(XmlNode animationSpeedNode)
        {
            if (animationSpeedNode == null || animationSpeedNode.Attributes == null)
                return null;

            string speedStr = XMLHelper.GetAttributeValue(animationSpeedNode.Attributes, "Speed", "1");
            if (float.TryParse(speedStr, out float speed) == false)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: AnimationSpeed Speed가 올바르지 않습니다. [Value: {0}]", speedStr);
                return null;
            }

            ActionAnimationSpeedData animationSpeed = new ActionAnimationSpeedData();
            animationSpeed._speed = Mathf.Max(0.01f, speed);

            if (TryParseAnimationRangeNode(animationSpeedNode, animationSpeed, $"AnimationSpeed Speed: {speedStr}") == false)
                return null;

            return animationSpeed;
        }

        private static ActionAnimationMoveSpeedData ParseAnimationMoveSpeedNode(XmlNode moveSpeedNode)
        {
            if (moveSpeedNode == null || moveSpeedNode.Attributes == null)
                return null;

            string speedRateStr = XMLHelper.GetAttributeValue(moveSpeedNode.Attributes, "Rate", "1");
            if (float.TryParse(speedRateStr, out float speedRate) == false)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: MoveSpeed Rate가 올바르지 않습니다. [Value: {0}]", speedRateStr);
                return null;
            }

            ActionAnimationMoveSpeedData moveSpeed = new ActionAnimationMoveSpeedData();
            moveSpeed._speedRate = Mathf.Max(0f, speedRate);

            if (TryParseAnimationRangeNode(moveSpeedNode, moveSpeed, $"MoveSpeed Rate: {speedRateStr}") == false)
                return null;

            return moveSpeed;
        }

        private static bool TryParseAnimationRangeNode(XmlNode rangeNode, ActionAnimationFrameRangeData rangeData, string debugContext)
        {
            if (rangeNode == null || rangeNode.Attributes == null || rangeData == null)
                return false;

            string startTimeStr = XMLHelper.GetAttributeValue(rangeNode.Attributes, "StartTime", "");
            if (float.TryParse(startTimeStr, out float startTime))
            {
                rangeData._useTime = true;
                rangeData._startFrame = Mathf.Max(0f, startTime);

                string endTimeStr = XMLHelper.GetAttributeValue(rangeNode.Attributes, "EndTime", startTimeStr);
                if (float.TryParse(endTimeStr, out float endTime))
                    rangeData._endFrame = Mathf.Max(rangeData._startFrame, endTime);
                else
                    rangeData._endFrame = rangeData._startFrame;

                return true;
            }

            string startFrameStr = XMLHelper.GetAttributeValue(rangeNode.Attributes, "StartFrame", "0");
            if (float.TryParse(startFrameStr, out float startFrame) == false)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: Animation range StartFrame이 올바르지 않습니다. [{0}]", debugContext);
                return false;
            }

            rangeData._startFrame = Mathf.Max(0f, startFrame);

            string endFrameStr = XMLHelper.GetAttributeValue(rangeNode.Attributes, "EndFrame", startFrameStr);
            if (float.TryParse(endFrameStr, out float endFrame))
                rangeData._endFrame = Mathf.Max(rangeData._startFrame, endFrame);
            else
                rangeData._endFrame = rangeData._startFrame;

            return true;
        }

        private static XmlNode GetActionDataNode(XmlDocument doc)
        {
            if (doc == null)
                return null;

            XmlNode node = doc.SelectSingleNode("Root/ActionData");
            if (node != null)
                return node;

            node = doc.SelectSingleNode("ActionData");
            if (node != null)
                return node;

            return doc.SelectSingleNode("//ActionData");
        }

        private static Dictionary<string, List<ActorBranchInfo>> ParseBranchSets(XmlDocument doc)
        {
            Dictionary<string, List<ActorBranchInfo>> branchSets = new Dictionary<string, List<ActorBranchInfo>>();
            if (doc == null)
                return branchSets;

            XmlNodeList branchSetNodes = doc.SelectNodes("//BranchSet");
            if (branchSetNodes == null)
                return branchSets;

            foreach (XmlNode branchSetNode in branchSetNodes)
            {
                if (branchSetNode.NodeType != XmlNodeType.Element)
                    continue;

                string setName = XMLHelper.GetAttributeValue(branchSetNode.Attributes, "Name", "");
                if (string.IsNullOrEmpty(setName))
                    continue;

                if (!branchSets.TryGetValue(setName, out List<ActorBranchInfo> setBranches))
                {
                    setBranches = new List<ActorBranchInfo>();
                    branchSets[setName] = setBranches;
                }

                foreach (XmlNode childNode in branchSetNode.ChildNodes)
                {
                    if (childNode.NodeType != XmlNodeType.Element)
                        continue;

                    if (childNode.Name == "Branch")
                    {
                        ActorBranchInfo branch = XMLHelper.ParseBranch(childNode);
                        setBranches.Add(branch);
                    }
                }
            }

            return branchSets;
        }

        private static ActionData.ActionEventRegistryData[] ParseGlobalEventSubscriptions(XmlDocument doc)
        {
            if (doc == null)
                return null;

            XmlNodeList registryNodes = doc.SelectNodes("//GlobalEventSubscription/EventRegistry");
            if (registryNodes == null || registryNodes.Count == 0)
                return null;

            List<ActionData.ActionEventRegistryData> registries = new List<ActionData.ActionEventRegistryData>();
            foreach (XmlNode registryNode in registryNodes)
            {
                if (registryNode.NodeType != XmlNodeType.Element)
                    continue;

                string registryName = XMLHelper.GetAttributeValue(registryNode.Attributes, "Name", "");
                if (string.IsNullOrWhiteSpace(registryName))
                    continue;

                uint registryID = 0u;
                if (!uint.TryParse(registryName, out registryID))
                    registryID = MathEx.ComputeHash(registryName);

                List<GameEventDataBase> events = new List<GameEventDataBase>();
                foreach (XmlNode eventNode in registryNode.ChildNodes)
                {
                    if (eventNode.NodeType != XmlNodeType.Element)
                        continue;

                    GameEventDataBase eventData = ParseActionEventNode(eventNode);
                    if (eventData != null)
                        events.Add(eventData);
                }

                if (events.Count == 0)
                    continue;

                registries.Add(new ActionData.ActionEventRegistryData
                {
                    _registryID = registryID,
                    _gameEventDatas = events.ToArray(),
                });
            }

            return registries.Count > 0 ? registries.ToArray() : null;
        }

        private static GameEventDataBase ParseActionEventNode(XmlNode eventNode)
        {
            if (eventNode == null)
                return null;

            if (eventNode.Name == "GameEvent")
            {
                ActionGameEventData gameEvent = XMLHelper.ParseGameEvent(eventNode);
                return gameEvent?._gameEventData;
            }

            GameEventDataBase eventData = XMLHelper.CreateCustomValueEventData(eventNode.Name);
            if (eventData == null)
                return null;

            XMLHelper.ParseAttributesToObject(eventNode.Attributes, eventData);
            return eventData;
        }

        private static ActionGameEventData ParseAnimationEventNode(XmlNode eventNode)
        {
            if (eventNode == null)
                return null;

            if (eventNode.Name == "GameEvent")
                return XMLHelper.ParseGameEvent(eventNode);

            if (eventNode.Name == "ValueSet" || eventNode.Name == "ValueAdd" || eventNode.Name == "ValueStatSync")
                return ParseActionValueEventNode(eventNode);

            return null;
        }

        private static ActionGameEventData ParseActionValueEventNode(XmlNode eventNode)
        {
            if (eventNode == null)
                return null;

            ActionGameEventData actionGameEvent = new ActionGameEventData();

            string startTimeStr = XMLHelper.GetAttributeValue(eventNode.Attributes, "StartTime");
            if (float.TryParse(startTimeStr, out float startTime))
            {
                actionGameEvent._eventTriggerFrame = startTime;
                actionGameEvent._useTriggerTime = true;

                string endTimeStr = XMLHelper.GetAttributeValue(eventNode.Attributes, "EndTime");
                if (float.TryParse(endTimeStr, out float endTime))
                    actionGameEvent._eventEndFrame = endTime;
            }
            else
            {
                string startFrameStr = XMLHelper.GetAttributeValue(eventNode.Attributes, "StartFrame");
                if (float.TryParse(startFrameStr, out float startFrame))
                    actionGameEvent._eventTriggerFrame = startFrame;

                string endFrameStr = XMLHelper.GetAttributeValue(eventNode.Attributes, "EndFrame");
                if (float.TryParse(endFrameStr, out float endFrame))
                    actionGameEvent._eventEndFrame = endFrame;
            }

            GameEventDataBase eventData = XMLHelper.CreateCustomValueEventData(eventNode.Name);
            if (eventData == null)
                return null;

            XMLHelper.ParseAttributesToObject(eventNode.Attributes, eventData, new HashSet<string>
            {
                "StartFrame",
                "EndFrame",
                "StartTime",
                "EndTime"
            });

            actionGameEvent._gameEventData = eventData;
            return actionGameEvent;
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

        private static MovementInputBase ParseMovementInput(ActorMovementType movementType, XmlNode node)
        {
            string nodeName = node.Name;

            MovementInputBase movementInput = null;
            switch(movementType)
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
                case ActorMovementType.WallUp:
                    movementInput = new WallUpMovementInput();
                    break;
                default:
                    break;
            }

            if(movementInput == null)
            {
                DebugUtill.Assert(false, "XML 파싱 오류: MovementInput 타입을 찾을 수 없습니다: {0}", nodeName);
                return null;
            }

            XMLHelper.ParseAttributesToObject(node.Attributes, movementInput);

            return movementInput;
        }

        private static int FindDuplicateBranchIndex(List<ActorBranchInfo> branches, ActorBranchInfo candidate)
        {
            if (branches == null || branches.Count == 0)
                return -1;

            for (int i = 0; i < branches.Count; i++)
            {
                if (AreBranchesEqual(branches[i], candidate))
                    return i;
            }

            return -1;
        }

        private static bool AreBranchesEqual(ActorBranchInfo a, ActorBranchInfo b)
        {
            if (a._branchNameHash != b._branchNameHash)
                return false;

            if (a._keepAnimationRate != b._keepAnimationRate)
                return false;

            if (!Mathf.Approximately(a._blendTime, b._blendTime))
                return false;

            if (!Mathf.Approximately(a._blendFrame, b._blendFrame))
                return false;

            return AreConditionGroupsEqual(a._conditionGroups, b._conditionGroups);
        }

        private static bool AreConditionGroupsEqual(ActorConditionGroup[] a, ActorConditionGroup[] b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null)
                return false;
            if (a.Length != b.Length)
                return false;

            for (int i = 0; i < a.Length; i++)
            {
                if (!AreConditionGroupEqual(a[i], b[i]))
                    return false;
            }

            return true;
        }

        private static bool AreConditionGroupEqual(ActorConditionGroup a, ActorConditionGroup b)
        {
            return AreConditionInfosEqual(a._orConditions, b._orConditions);
        }

        private static bool AreConditionInfosEqual(ActorConditionInfo[] a, ActorConditionInfo[] b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null)
                return false;
            if (a.Length != b.Length)
                return false;

            for (int i = 0; i < a.Length; i++)
            {
                if (!AreConditionInfoEqual(a[i], b[i]))
                    return false;
            }

            return true;
        }

        private static bool AreConditionInfoEqual(ActorConditionInfo a, ActorConditionInfo b)
        {
            if (a._conditionType != b._conditionType)
                return false;

            return AreConditionInputsEqual(a._conditionInput, b._conditionInput);
        }

        private static bool AreConditionInputsEqual(ActorConditionInputBase a, ActorConditionInputBase b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null)
                return false;
            if (a.GetType() != b.GetType())
                return false;

            return AreObjectsEqualByFields(a, b);
        }

        private static bool AreObjectsEqualByFields(object a, object b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null)
                return false;

            Type type = a.GetType();
            if (type != b.GetType())
                return false;

            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            foreach (FieldInfo field in fields)
            {
                object valueA = field.GetValue(a);
                object valueB = field.GetValue(b);

                if (!AreValuesEqual(valueA, valueB))
                    return false;
            }

            return true;
        }

        private static bool AreValuesEqual(object a, object b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null)
                return false;

            Type type = a.GetType();
            if (type != b.GetType())
                return false;

            if (type.IsArray)
            {
                Array arrayA = (Array)a;
                Array arrayB = (Array)b;
                if (arrayA.Length != arrayB.Length)
                    return false;

                for (int i = 0; i < arrayA.Length; i++)
                {
                    if (!AreValuesEqual(arrayA.GetValue(i), arrayB.GetValue(i)))
                        return false;
                }

                return true;
            }

            if (type.IsPrimitive || type.IsEnum || type == typeof(string))
                return a.Equals(b);

            return AreObjectsEqualByFields(a, b);
        }

    }
}
