using UnityEngine;
using System;
using System.Xml;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.VisualScripting;

namespace GameFramework
{
    public static class XMLHelper
    {
        private interface ISpecialFieldAttributeLoader
        {
            bool TryApplyAlias(
                IReadOnlyDictionary<string, XmlAttribute> attrMap,
                HashSet<string> excludedAttributeNames,
                object target,
                Type targetType,
                FieldInfo field,
                HashSet<string> processedAttributeNames);

            bool TryApplyDirect(
                XmlAttribute attr,
                HashSet<string> excludedAttributeNames,
                object target,
                Type targetType,
                FieldInfo field,
                HashSet<string> processedAttributeNames);
        }

        private sealed class LoadStringToHashLoader : ISpecialFieldAttributeLoader
        {
            public bool TryApplyAlias(
                IReadOnlyDictionary<string, XmlAttribute> attrMap,
                HashSet<string> excludedAttributeNames,
                object target,
                Type targetType,
                FieldInfo field,
                HashSet<string> processedAttributeNames)
            {
                var loadStringToHash = (LoadStringToHashAttribute)Attribute.GetCustomAttribute(field, typeof(LoadStringToHashAttribute));
                if (loadStringToHash == null)
                    return false;

                if (loadStringToHash._aliase == null || loadStringToHash._aliase.Length == 0)
                    return false;

                string alias = loadStringToHash._aliase;
                if (string.IsNullOrWhiteSpace(alias))
                    return false;

                if (excludedAttributeNames != null && excludedAttributeNames.Contains(alias))
                    return false;

                if (!attrMap.TryGetValue(alias, out XmlAttribute aliasAttr))
                    return false;

                if (processedAttributeNames.Contains(aliasAttr.Name))
                    return false;

                return ApplyFromStringValue(aliasAttr, loadStringToHash, target, targetType, field, processedAttributeNames);
            }

            public bool TryApplyDirect(
                XmlAttribute attr,
                HashSet<string> excludedAttributeNames,
                object target,
                Type targetType,
                FieldInfo field,
                HashSet<string> processedAttributeNames)
            {
                var loadStringToHash = (LoadStringToHashAttribute)Attribute.GetCustomAttribute(field, typeof(LoadStringToHashAttribute));
                if (loadStringToHash == null)
                    return false;

                if (excludedAttributeNames != null && excludedAttributeNames.Contains(attr.Name))
                    return true; // excluded means "handled" for this attribute

                if (processedAttributeNames.Contains(attr.Name))
                    return true;

                return ApplyFromStringValue(attr, loadStringToHash, target, targetType, field, processedAttributeNames);
            }

            private static bool ApplyFromStringValue(
                XmlAttribute sourceAttr,
                LoadStringToHashAttribute loadStringToHash,
                object target,
                Type targetType,
                FieldInfo field,
                HashSet<string> processedAttributeNames)
            {
                string key = sourceAttr.Value?.Trim();
                uint hash = 0;

                if (!string.IsNullOrEmpty(key))
                {
                    if (loadStringToHash._allowNumericFallback && uint.TryParse(key, out uint parsed))
                        hash = parsed;
                    else
                        hash = MathEx.ComputeHash(key);
                }

                if (field.FieldType == typeof(uint))
                {
                    field.SetValue(target, hash);
                    processedAttributeNames.Add(sourceAttr.Name);
                    return true;
                }

                if (field.FieldType == typeof(int))
                {
                    field.SetValue(target, unchecked((int)hash));
                    processedAttributeNames.Add(sourceAttr.Name);
                    return true;
                }

                UnityEngine.Debug.LogWarning($"[XMLHelper] LoadStringToHash는 uint/int 필드만 지원합니다. Field: {targetType.Name}.{field.Name}, Type: {field.FieldType.Name}");
                processedAttributeNames.Add(sourceAttr.Name);
                return true;
            }
        }

        private static readonly ISpecialFieldAttributeLoader[] s_specialFieldLoaders =
        {
            new LoadStringToHashLoader(),
        };

        public static ActionGameEventData ParseGameEvent(XmlNode eventNode)
        {
            ActionGameEventData actionGameEvent = new ActionGameEventData();

            // StartFrame 파싱
            string startTimeStr = GetAttributeValue(eventNode.Attributes, "StartTime");    
            if(float.TryParse(startTimeStr, out float startTime))
            {
                actionGameEvent._eventTriggerFrame = startTime;
                actionGameEvent._useTriggerTime = true;

                string endTimeStr = GetAttributeValue(eventNode.Attributes, "EndTime");
                if(float.TryParse(endTimeStr, out float endTime))
                    actionGameEvent._eventEndFrame = endTime;
            }
            else
            {
                string startFrameStr = GetAttributeValue(eventNode.Attributes, "StartFrame");
                if (float.TryParse(startFrameStr, out float startFrame))
                    actionGameEvent._eventTriggerFrame = startFrame;

                // EndFrame 파싱
                string endFrameStr = GetAttributeValue(eventNode.Attributes, "EndFrame");
                if (float.TryParse(endFrameStr, out float endFrame))
                    actionGameEvent._eventEndFrame = endFrame;
            }

            // GameEvent Type 파싱
            string eventTypeName = GetAttributeValue(eventNode.Attributes, "Type", "");
            if (!DebugUtill.Assert(!string.IsNullOrEmpty(eventTypeName), "XML 파싱 오류: GameEvent Type이 지정되지 않았습니다."))
                return null;

            // GameEventType enum 파싱
            if (!Enum.TryParse(eventTypeName, true, out GameEventType gameEventType))
            {
                DebugUtill.Assert(false, "XML 파싱 오류: 알 수 없는 GameEventType: {0}", eventTypeName);
                return null;
            }

            // GameEventDataBase 생성
            GameEventDataBase gameEventData = GameEventDataBase.CreateGameEventData(gameEventType);
            if (gameEventData == null)
                return null;

            // Optional TargetType parsing (Self/Target)
            string targetTypeName = GetAttributeValue(eventNode.Attributes, "TargetType", "");
            if (!string.IsNullOrWhiteSpace(targetTypeName))
            {
                if (Enum.TryParse(targetTypeName, true, out GameEventTargetType targetType))
                {
                    gameEventData.SetTargetType(targetType);
                }
                else
                {
                    DebugUtill.Assert(false, "XML 파싱 오류: 알 수 없는 GameEventTargetType: {0}", targetTypeName);
                }
            }

            // GameEvent 속성 파싱 (Type, StartFrame, EndFrame 제외)
            ParseAttributesToObject(eventNode.Attributes, gameEventData, new HashSet<string> { "Type", "StartFrame", "EndFrame", "TargetType" });

            actionGameEvent._gameEventData = gameEventData;
            return actionGameEvent;
        }

        public static ActorBranchInfo ParseBranch(XmlNode branchNode)
        {
            ActorBranchInfo branch = new ActorBranchInfo();

            // Execute -> BranchName
            branch._branchName = GetAttributeValue(branchNode.Attributes, "Execute", "");
            if (!string.IsNullOrWhiteSpace(branch._branchName))
            {
                if (!uint.TryParse(branch._branchName, out branch._branchNameHash))
                    branch._branchNameHash = MathEx.ComputeHash(branch._branchName);
            }

            // Condition 파싱
            string conditionStr = GetAttributeValue(branchNode.Attributes, "Condition", "");
            branch._conditionGroups = ParseConditionGroups(conditionStr);

            string keepAnimationRateStr = GetAttributeValue(branchNode.Attributes, "KeepAnimationRate", "false");
            if (bool.TryParse(keepAnimationRateStr, out bool keepAnimationRate))
                branch._keepAnimationRate = keepAnimationRate;

            string blendTimeStr = GetAttributeValue(branchNode.Attributes, "BlendTime", "0");
            if (float.TryParse(blendTimeStr, out float blendTime))
                branch._blendTime = Mathf.Max(0f, blendTime);

            string blendFrameStr = GetAttributeValue(branchNode.Attributes, "BlendFrame", "0");
            if (float.TryParse(blendFrameStr, out float blendFrame))
                branch._blendFrame = Mathf.Max(0f, blendFrame);

            return branch;
        }

        public static ActorConditionGroup[] ParseConditionGroups(string conditionStr)
        {
            if (string.IsNullOrWhiteSpace(conditionStr))
                return new ActorConditionGroup[0];

            // 조건 표현식을 트리 구조로 파싱
            ConditionNode rootNode = ParseConditionExpression(conditionStr.Trim(), false);
            
            // 트리를 ActorConditionGroup[] 구조로 변환 (CNF - Conjunctive Normal Form)
            return ConvertToConditionGroups(rootNode);
        }

        private enum ConditionNodeType
        {
            Leaf,       // 단일 조건
            And,        // AND 연산
            Or          // OR 연산
        }

        private class ConditionNode
        {
            public ConditionNodeType NodeType;
            public ActorConditionInfo LeafCondition;   // Leaf 노드일 때 사용
            public List<ConditionNode> Children;       // And/Or 노드일 때 사용
            public bool IsNegated;                     // 부정 여부

            public ConditionNode(ConditionNodeType type)
            {
                NodeType = type;
                Children = new List<ConditionNode>();
                IsNegated = false;
            }
        }

        private static ConditionNode ParseConditionExpression(string expr, bool isNegated)
        {
            expr = expr.Trim();

            // 빈 문자열 처리
            if (string.IsNullOrEmpty(expr))
                return null;

            // !(...) 처리
            if (expr.StartsWith("!") && expr.Length > 1)
            {
                if (expr[1] == '(')
                {
                    // !(expr) 형태 - 부정 플래그를 반전하여 내부 파싱
                    if (IsFullyWrappedInParentheses(expr.Substring(1)))
                    {
                        string innerExpr = expr.Substring(2, expr.Length - 3);
                        return ParseConditionExpression(innerExpr, !isNegated);
                    }
                }
            }

            // 전체가 괄호로 묶인 경우 벗기기
            while (IsFullyWrappedInParentheses(expr))
            {
                expr = expr.Substring(1, expr.Length - 2).Trim();
            }

            // 문법 검사: 같은 depth에서 && 와 || 혼용 불가
            ValidateOperatorConsistency(expr);

            // 최상위 레벨에서 || 찾기 (가장 낮은 우선순위)
            List<string> orParts = SplitByOperatorAtTopLevel(expr, "||");
            if (orParts.Count > 1)
            {
                // 부정이 적용되면 드모르간: !(A || B) = !A && !B
                ConditionNodeType nodeType = isNegated ? ConditionNodeType.And : ConditionNodeType.Or;
                ConditionNode orNode = new ConditionNode(nodeType);

                foreach (string part in orParts)
                {
                    ConditionNode child = ParseConditionExpression(part.Trim(), isNegated);
                    if (child != null)
                        orNode.Children.Add(child);
                }

                return orNode;
            }

            // 최상위 레벨에서 && 찾기
            List<string> andParts = SplitByOperatorAtTopLevel(expr, "&&");
            if (andParts.Count > 1)
            {
                // 부정이 적용되면 드모르간: !(A && B) = !A || !B
                ConditionNodeType nodeType = isNegated ? ConditionNodeType.Or : ConditionNodeType.And;
                ConditionNode andNode = new ConditionNode(nodeType);

                foreach (string part in andParts)
                {
                    ConditionNode child = ParseConditionExpression(part.Trim(), isNegated);
                    if (child != null)
                        andNode.Children.Add(child);
                }

                return andNode;
            }

            // 단일 조건 (Leaf 노드)
            ConditionNode leafNode = new ConditionNode(ConditionNodeType.Leaf);
            leafNode.LeafCondition = ParseSingleCondition(expr);
            
            // 부정 적용
            if (isNegated)
            {
                if (leafNode.LeafCondition._conditionInput == null)
                {
                    leafNode.LeafCondition._conditionInput = new ActorConditionInputBase { _isNot = true };
                }
                else
                {
                    leafNode.LeafCondition._conditionInput._isNot = !leafNode.LeafCondition._conditionInput._isNot;
                }
            }

            return leafNode;
        }

        private static void ValidateOperatorConsistency(string expr)
        {
            List<string> orParts = SplitByOperatorAtTopLevel(expr, "||");
            List<string> andParts = SplitByOperatorAtTopLevel(expr, "&&");

            bool hasOr = orParts.Count > 1;
            bool hasAnd = andParts.Count > 1;

            if (hasOr && hasAnd)
            {
                DebugUtill.Assert(false, 
                    "XML 파싱 오류: 같은 depth에서 && 와 || 를 함께 사용할 수 없습니다. {0}", expr);
            }
        }

        private static ActorConditionGroup[] ConvertToConditionGroups(ConditionNode node)
        {
            if (node == null)
                return new ActorConditionGroup[0];

            // CNF 형태로 변환
            List<List<ActorConditionInfo>> cnf = ConvertToCNF(node);

            // ActorConditionGroup[] 으로 변환
            ActorConditionGroup[] groups = new ActorConditionGroup[cnf.Count];
            for (int i = 0; i < cnf.Count; i++)
            {
                groups[i] = new ActorConditionGroup
                {
                    _orConditions = cnf[i].ToArray()
                };
            }

            return groups;
        }

        private static List<List<ActorConditionInfo>> ConvertToCNF(ConditionNode node)
        {
            if (node == null)
                return new List<List<ActorConditionInfo>>();

            switch (node.NodeType)
            {
                case ConditionNodeType.Leaf:
                    // 단일 조건 -> 하나의 OR 절에 하나의 조건
                    return new List<List<ActorConditionInfo>>
                    {
                        new List<ActorConditionInfo> { node.LeafCondition }
                    };

                case ConditionNodeType.And:
                    // AND: 각 자식의 CNF를 합침
                    List<List<ActorConditionInfo>> andResult = new List<List<ActorConditionInfo>>();
                    foreach (var child in node.Children)
                    {
                        andResult.AddRange(ConvertToCNF(child));
                    }
                    return andResult;

                case ConditionNodeType.Or:
                    // OR: 분배법칙 적용
                    // (A && B) || (C && D) = (A || C) && (A || D) && (B || C) && (B || D)
                    List<List<ActorConditionInfo>> orResult = null;

                    foreach (var child in node.Children)
                    {
                        List<List<ActorConditionInfo>> childCNF = ConvertToCNF(child);

                        if (orResult == null)
                        {
                            orResult = childCNF;
                        }
                        else
                        {
                            // 분배법칙 적용
                            orResult = DistributeCNF(orResult, childCNF);
                        }
                    }

                    return orResult ?? new List<List<ActorConditionInfo>>();

                default:
                    return new List<List<ActorConditionInfo>>();
            }
        }

        private static List<List<ActorConditionInfo>> DistributeCNF(
            List<List<ActorConditionInfo>> left,
            List<List<ActorConditionInfo>> right)
        {
            List<List<ActorConditionInfo>> result = new List<List<ActorConditionInfo>>();

            foreach (var leftClause in left)
            {
                foreach (var rightClause in right)
                {
                    // 두 OR 절을 합침
                    List<ActorConditionInfo> newClause = new List<ActorConditionInfo>();
                    newClause.AddRange(leftClause);
                    newClause.AddRange(rightClause);
                    result.Add(newClause);
                }
            }

            return result;
        }

        private static bool IsFullyWrappedInParentheses(string str)
        {
            if (!str.StartsWith("(") || !str.EndsWith(")"))
                return false;

            int depth = 0;
            for (int i = 0; i < str.Length - 1; i++)
            {
                if (str[i] == '(') depth++;
                else if (str[i] == ')') depth--;

                // 중간에 depth가 0이 되면 완전히 묶인 것이 아님
                if (depth == 0) return false;
            }

            return true;
        }

        private static List<string> SplitByOperatorAtTopLevel(string str, string op)
        {
            List<string> parts = new List<string>();
            int depth = 0;
            int lastSplit = 0;

            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];

                if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (depth == 0 && i + op.Length <= str.Length)
                {
                    if (str.Substring(i, op.Length) == op)
                    {
                        string part = str.Substring(lastSplit, i - lastSplit).Trim();
                        if (!string.IsNullOrEmpty(part))
                            parts.Add(part);

                        i += op.Length - 1;
                        lastSplit = i + 1;
                    }
                }
            }

            // 마지막 부분 추가
            string lastPart = str.Substring(lastSplit).Trim();
            if (!string.IsNullOrEmpty(lastPart))
                parts.Add(lastPart);

            return parts;
        }

        private static ActorConditionInfo ParseSingleCondition(string conditionStr)
        {
            ActorConditionInfo info = new ActorConditionInfo();
            bool isNot = false;

            // ! 처리
            if (conditionStr.StartsWith("!"))
            {
                isNot = true;
                conditionStr = conditionStr.Substring(1).Trim();
            }

            // 괄호가 있는 경우: Button(Attack, Down) 또는 ActionTime() >= 10
            if (conditionStr.Contains("("))
            {
                int openParen = conditionStr.IndexOf('(');
                int closeParen = FindMatchingCloseParen(conditionStr, openParen);

                string typeName = conditionStr.Substring(0, openParen).Trim();
                string paramsStr = "";

                if (closeParen > openParen)
                    paramsStr = conditionStr.Substring(openParen + 1, closeParen - openParen - 1);

                // 괄호 뒤에 비교 연산자가 있는지 확인: ActionTime() >= 10
                string afterParen = closeParen + 1 < conditionStr.Length 
                    ? conditionStr.Substring(closeParen + 1).Trim() 
                    : "";

                if (Enum.TryParse(typeName, true, out ActorConditionType conditionType))
                {
                    info._conditionType = conditionType;

                    if (ContainsCompareOperator(afterParen, out string operatorStr, out _, out string rightPart))
                    {
                        // ActionTime() >= 10 형태
                        info._conditionInput = CreateFloatCompareConditionInput(conditionType, paramsStr, operatorStr, rightPart.Trim(), isNot);
                    }
                    else
                    {
                        // Button(Attack, Down) 형태
                        info._conditionInput = CreateConditionInput(conditionType, paramsStr, isNot);
                    }
                }
            }
            // 비교 연산자가 있는 경우 (구버전 호환: ActionTime > 1.0)
            else if (ContainsCompareOperator(conditionStr, out string operatorStr, out string leftPart, out string rightPart))
            {
                leftPart = leftPart.Trim();
                rightPart = rightPart.Trim();

                if (Enum.TryParse(leftPart, true, out ActorConditionType conditionType))
                {
                    info._conditionType = conditionType;
                    info._conditionInput = CreateFloatCompareConditionInput(conditionType, "", operatorStr, rightPart, isNot);
                }
            }
            // 단순 조건 (ActionEnd, HasMoveInput 등)
            else
            {
                if (Enum.TryParse(conditionStr, true, out ActorConditionType conditionType))
                {
                    info._conditionType = conditionType;

                    if (isNot)
                    {
                        info._conditionInput = new ActorConditionInputBase { _isNot = true };
                    }
                }
            }

            return info;
        }

        private static int FindMatchingCloseParen(string str, int openParenIndex)
        {
            int depth = 1;
            for (int i = openParenIndex + 1; i < str.Length; i++)
            {
                if (str[i] == '(') depth++;
                else if (str[i] == ')') depth--;

                if (depth == 0) return i;
            }
            return -1;
        }

        private static bool ContainsCompareOperator(string str, out string operatorStr, out string left, out string right)
        {
            string[] operators = { ">=", "<=", "!=", "==", ">", "<" };

            foreach (string op in operators)
            {
                int idx = str.IndexOf(op);
                if (idx >= 0)
                {
                    operatorStr = op;
                    left = str.Substring(0, idx);
                    right = str.Substring(idx + op.Length);
                    return true;
                }
            }

            operatorStr = "";
            left = "";
            right = "";
            return false;
        }

        private static ActorConditionInputBase CreateConditionInput(ActorConditionType conditionType, string paramsStr, bool isNot)
        {
            switch (conditionType)
            {
                case ActorConditionType.Button:
                    {
                        var input = new ActorConditionButtonInput { _isNot = isNot };
                        string[] parts = paramsStr.Split(',');

                        if (parts.Length >= 1)
                            input._buttonName = parts[0].Trim();

                        if (parts.Length >= 2)
                        {
                            if (Enum.TryParse(parts[1].Trim(), true, out ConditionButtonType buttonType))
                                input._buttonType = buttonType;
                        }

                        if (parts.Length >= 3)
                            input._pressTime = ParseCustomFloat(parts[2].Trim());

                        return input;
                    }
                case ActorConditionType.HasMoveInput:
                    {
                        var input = new ActorConditionMoveInputInput { _isNot = isNot };
                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            string[] parts = paramsStr.Split(',');
                            if (parts.Length >= 1)
                                input._duration = ParseCustomFloat(parts[0].Trim());

                            if (parts.Length >= 2)
                                input._threshold = ParseCustomFloat(parts[1].Trim());
                        }

                        return input;
                    }
                case ActorConditionType.CheckCooltime:
                    {
                        var input = new ActorConditionCooltimeInput { _isNot = isNot };
                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            string[] parts = paramsStr.Split(',');
                            if (parts.Length >= 1)
                            {
                                string key = parts[0].Trim();
                                if (!string.IsNullOrWhiteSpace(key))
                                {
                                    if (!uint.TryParse(key, out input._keyHash))
                                        input._keyHash = MathEx.ComputeHash(key);
                                }
                            }

                            if (parts.Length >= 2 && Enum.TryParse(parts[1].Trim(), true, out CooltimeSourceType sourceType))
                                input._sourceType = sourceType;
                        }

                        return input;
                    }
                case ActorConditionType.CheckGround:
                    {
                        var input = new ActorConditionCheckGroundInput
                        {
                            _isNot = isNot,
                        };
                        
                        if (!string.IsNullOrEmpty(paramsStr))
                        {
                            if (Enum.TryParse(paramsStr.Trim(), true, out ActorDirectionGetType dirGetType))
                                input._directionGetType = dirGetType;
                            else
                                DebugUtill.Assert(false, "XML 파싱 오류: WallDistance 조건의 방향 타입 파싱 실패: {0}", paramsStr);
                        }
                        
                        return input;
                    }
                case ActorConditionType.CheckControlType:
                    {
                        var input = new ActorConditionCheckControlTypeInput
                        {
                            _isNot = isNot,
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            if (Enum.TryParse(paramsStr.Trim(), true, out ActorControlType controlType))
                                input._controlType = controlType;
                            else
                                DebugUtill.Assert(false, "XML 파싱 오류: CheckControlType 조건의 업데이트 타입 파싱 실패: {0}", paramsStr);
                        }
                        else
                        {
                            DebugUtill.Assert(false, "XML 파싱 오류: CheckControlType 조건은 파라미터가 필요합니다 (예: CheckControlType(InputControl))");
                        }

                        return input;
                    }
                case ActorConditionType.GetValue:
                    {
                        var input = new ActorConditionActionValueInput
                        {
                            _isNot = isNot,
                            _compareType = ValueCompareType.NotEqual,
                            _compareValue = new CustomFloat(0f, 0u),
                            _source = EventExecutionSource.Count
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            string[] parts = paramsStr.Split(',');
                            if (parts.Length >= 1)
                            {
                                string key = parts[0].Trim();
                                if (!string.IsNullOrWhiteSpace(key))
                                {
                                    input._valueNameHash = MathEx.ComputeHash(key);
                                }
                            }

                            if (parts.Length >= 2 && Enum.TryParse(parts[1].Trim(), true, out EventExecutionSource sourceType))
                                input._source = sourceType;
                        }

                        return input;
                    }
                case ActorConditionType.AIState:
                case ActorConditionType.AILogicState:
                    {
                        var input = new ActorConditionStateNameInput
                        {
                            _isNot = isNot,
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            string stateName = paramsStr.Trim();
                            if (!uint.TryParse(stateName, out input._stateNameHash))
                                input._stateNameHash = MathEx.ComputeHash(stateName);
                        }
                        else
                        {
                            DebugUtill.Assert(false, "XML 파싱 오류: {0} 조건은 상태 이름 파라미터가 필요합니다 (예: {0}(Dead))", conditionType);
                        }

                        return input;
                    }
                case ActorConditionType.FrameTag:
                    {
                        var input = new ActorConditionFrameTagInput
                        {
                            _isNot = isNot,
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            string tagName = paramsStr.Trim();
                            if (!uint.TryParse(tagName, out input._tagNameHash))
                                input._tagNameHash = MathEx.ComputeHash(tagName);
                        }
                        else
                        {
                            DebugUtill.Assert(false, "XML 파싱 오류: FrameTag 조건은 태그 이름 파라미터가 필요합니다 (예: FrameTag(AttackWindow))");
                        }

                        return input;
                    }
                case ActorConditionType.AIGoalDistance:
                    {
                        var input = new ActorConditionAIGoalDistanceInput
                        {
                            _isNot = isNot,
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            if (Enum.TryParse(paramsStr.Trim(), true, out ActorPositionType posType))
                                input._positionType = posType;
                            else
                                DebugUtill.Assert(false, "XML 파싱 오류: AIGoalDistance 조건의 ActorPositionType 파싱 실패: {0}", paramsStr);
                        }
                        else
                        {
                            DebugUtill.Assert(false, "XML 파싱 오류: AIGoalDistance 조건은 파라미터가 필요합니다 (예: AIGoalDistance(Target) > 2)");
                        }

                        return input;
                    }
                case ActorConditionType.LastInteractionResult:
                    {
                        var input = new ActorConditionLastInteractionResultInput
                        {
                            _isNot = isNot,
                        };

                        if (!string.IsNullOrWhiteSpace(paramsStr))
                        {
                            if (Enum.TryParse(paramsStr.Trim(), true, out InteractionSessionResult resultType))
                                input._result = resultType;
                            else
                                DebugUtill.Assert(false, "XML 파싱 오류: LastInteractionResult 조건의 결과 타입 파싱 실패: {0}", paramsStr);
                        }

                        return input;
                    }
                default:
                    return new ActorConditionInputBase { _isNot = isNot };
            }
        }

        private static ActorConditionInputBase CreateFloatCompareConditionInput(
            ActorConditionType conditionType, 
            string paramsStr, 
            string operatorStr, 
            string valueStr, 
            bool isNot)
        {
            ValueCompareType compareType = ParseCompareOperator(operatorStr);

            CustomFloat compareValue = ParseCustomFloat(valueStr);

            switch (conditionType)
            {
                case ActorConditionType.ActionTime:
                case ActorConditionType.AITime:
                case ActorConditionType.AILogicTime:
                case ActorConditionType.GimmickTime:
                case ActorConditionType.TargetDistanceHorizontal:
                case ActorConditionType.TargetDistanceVertical:
                case ActorConditionType.TargetDistance:
                case ActorConditionType.PlayerDistanceHorizontal:
                case ActorConditionType.PlayerDistanceVertical:
                case ActorConditionType.Random:
                case ActorConditionType.GroundDistance:
                case ActorConditionType.VelocityX:
                case ActorConditionType.VelocityY:
                case ActorConditionType.WallDistance:
                case ActorConditionType.GetValue:
                case ActorConditionType.SummonerDistance:
                case ActorConditionType.AIGoalDistance:
                    {
                        if (conditionType == ActorConditionType.GetValue)
                        {
                            var valueInput = CreateConditionInput(conditionType, paramsStr, isNot) as ActorConditionActionValueInput;
                            if (valueInput == null)
                                return new ActorConditionInputBase { _isNot = isNot };

                            valueInput._compareType = compareType;
                            valueInput._compareValue = compareValue;

                            return valueInput;
                        }

                        if (conditionType == ActorConditionType.AIGoalDistance)
                        {
                            var input = CreateConditionInput(conditionType, paramsStr, isNot) as ActorConditionAIGoalDistanceInput;
                            if (input == null)
                                return new ActorConditionInputBase { _isNot = isNot };

                            input._compareType = compareType;
                            input._compareValue = compareValue;
                            return input;
                        }

                        var floatInput = new ActorConditionFloatCompareInput
                        {
                            _isNot = isNot,
                            _compareType = compareType,
                            _compareValue = compareValue
                        };

                        // 향후 확장 시 여기서 paramsStr 처리
                        return floatInput;
                    }
                default:
                    DebugUtill.Assert(false, "XML 파싱 오류: Float 비교를 지원하지 않는 조건 타입: {0}", conditionType);
                    return null;
            }
        }

        public static ValueCompareType ParseCompareOperator(string operatorStr)
        {
            switch (operatorStr)
            {
                case "==": return ValueCompareType.Equal;
                case "!=": return ValueCompareType.NotEqual;
                case ">": return ValueCompareType.Grater;
                case "<": return ValueCompareType.Smaller;
                case ">=": return ValueCompareType.GraterEqual;
                case "<=": return ValueCompareType.SmallerEqual;
                default: return ValueCompareType.Equal;
            }
        }

        public static void ParseAttributesToObject(XmlAttributeCollection attributes, object target, HashSet<string> excludeAttributes = null)
        {
            if (attributes == null || target == null)
                return;

            Type targetType = target.GetType();

            var excludedAttributeNames = excludeAttributes != null
                ? new HashSet<string>(excludeAttributes, StringComparer.OrdinalIgnoreCase)
                : null;

            var processedAttributeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var attrMap = BuildAttributeMap(attributes);

            var allFields = GetAllFields(targetType);
            for (int i = 0; i < allFields.Count; i++)
            {
                FieldInfo field = allFields[i];
                for (int j = 0; j < s_specialFieldLoaders.Length; j++)
                    s_specialFieldLoaders[j].TryApplyAlias(attrMap, excludedAttributeNames, target, targetType, field, processedAttributeNames);
            }

            foreach (XmlAttribute attr in attributes)
            {
                if (excludedAttributeNames != null && excludedAttributeNames.Contains(attr.Name))
                    continue;

                if (processedAttributeNames.Contains(attr.Name))
                    continue;

                string fieldName = ConvertXmlNameToFieldName(attr.Name);
                FieldInfo field = FindField(targetType, fieldName);

                if (field != null)
                {
                    bool handled = false;
                    for (int i = 0; i < s_specialFieldLoaders.Length; i++)
                    {
                        if (s_specialFieldLoaders[i].TryApplyDirect(attr, excludedAttributeNames, target, targetType, field, processedAttributeNames))
                        {
                            handled = true;
                            break;
                        }
                    }

                    if (handled)
                        continue;

                    object value = ParseValue(attr.Value, field.FieldType);
                    if (value != null)
                        field.SetValue(target, value);
                }
            }
        }

        private static Dictionary<string, XmlAttribute> BuildAttributeMap(XmlAttributeCollection attributes)
        {
            var map = new Dictionary<string, XmlAttribute>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlAttribute attr in attributes)
                map[attr.Name] = attr;
            return map;
        }

        private static List<FieldInfo> GetAllFields(Type type)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var fields = new List<FieldInfo>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (type != null)
            {
                FieldInfo[] current = type.GetFields(flags);
                for (int i = 0; i < current.Length; i++)
                {
                    FieldInfo f = current[i];
                    if (visited.Add(f.Name))
                        fields.Add(f);
                }

                type = type.BaseType;
            }

            return fields;
        }

        public static string ConvertXmlNameToFieldName(string xmlName)
        {
            if (string.IsNullOrEmpty(xmlName))
                return xmlName;

            // 첫 글자를 소문자로 변환하고 앞에 _ 추가
            string fieldName = "_" + char.ToLower(xmlName[0]) + xmlName.Substring(1);
            return fieldName;
        }

        public static FieldInfo FindField(Type type, string fieldName)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, flags);
                if (field != null)
                    return field;

                type = type.BaseType;
            }

            return null;
        }

        public static FieldInfo FindFieldIgnoreCase(Type type, string fieldName)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase;

            while (type != null)
            {
                FieldInfo[] fields = type.GetFields(flags);
                foreach (var field in fields)
                {
                    if (string.Equals(field.Name, fieldName, StringComparison.OrdinalIgnoreCase))
                        return field;
                }

                type = type.BaseType;
            }

            return null;
        }

        public static object ParseValue(string value, Type targetType)
        {
            if (string.IsNullOrEmpty(value))
                return null;

            try
            {
                // Enum 타입
                if (targetType.IsEnum)
                {
                    return Enum.Parse(targetType, value, true);
                }

                // 기본 타입들
                if (targetType == typeof(string))
                    return value;

                if (targetType == typeof(int))
                    return int.Parse(value);

                if (targetType == typeof(float))
                    return float.Parse(value);

                if (targetType == typeof(double))
                    return double.Parse(value);

                if (targetType == typeof(bool))
                    return bool.Parse(value);

                if (targetType == typeof(long))
                    return long.Parse(value);

                if (targetType == typeof(uint))
                    return uint.Parse(value);

                if (targetType == typeof(Stat))
                {
                    if (Stat.TryParse(value, out Stat statValue))
                        return statValue;

                    return Stat.k0;
                }

                if (targetType == typeof(CustomFloat))
                {
                    return ParseCustomFloat(value);
                }

                if (targetType == typeof(CustomVector2))
                {
                    return ParseCustomVector2(value);
                }

                // Vector2
                if (targetType == typeof(Vector2))
                {
                    return ParseVector2(value);
                }

                // Vector3
                if (targetType == typeof(Vector3))
                {
                    return ParseVector3(value);
                }

                // string[]
                if (targetType == typeof(string[]))
                {
                    return value.Split(',');
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[ActionDataXmlParser] 값 파싱 실패: {value} -> {targetType.Name}, Error: {e.Message}");
            }

            return null;
        }

        public static Vector2 ParseVector2(string value)
        {
            float[] parts = ParseVectorParts(value);
            if (parts.Length >= 2)
                return new Vector2(parts[0], parts[1]);
            return Vector2.zero;
        }

        public static Vector3 ParseVector3(string value)
        {
            float[] parts = ParseVectorParts(value);
            if (parts.Length >= 3)
                return new Vector3(parts[0], parts[1], parts[2]);
            if (parts.Length == 2)
                return new Vector3(parts[0], parts[1], 0f);
            return Vector3.zero;
        }

        private static float[] ParseVectorParts(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return Array.Empty<float>();

            string trimmed = value.Trim();

            // allow forms like "Vector3(1,2,3)" or "(1 2 3)"
            trimmed = trimmed.Replace("Vector2", string.Empty);
            trimmed = trimmed.Replace("Vector3", string.Empty);
            trimmed = trimmed.Trim();
            trimmed = trimmed.Trim('(', ')', '[', ']', '{', '}', ' ');

            string[] tokens = trimmed.Split(new[] { ',', ' ', '\t', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
                return Array.Empty<float>();

            var results = new List<float>(tokens.Length);
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ||
                    float.TryParse(token, NumberStyles.Float, CultureInfo.CurrentCulture, out f))
                {
                    results.Add(f);
                }
                else
                {
                    results.Add(0f);
                }
            }

            return results.ToArray();
        }

        public static CustomFloat ParseCustomFloatValue(string value)
        {
            return ParseCustomFloat(value);
        }

        private static CustomFloat ParseCustomFloat(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new CustomFloat(0f, 0u);

            string trimmed = value.Trim();

			if (TryParseRandomCustomFloat(trimmed, out CustomFloat randomValue))
				return randomValue;

            if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ||
                float.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out f))
            {
                return new CustomFloat(f, 0u);
            }

            if (uint.TryParse(trimmed, out uint parsedHash))
                return new CustomFloat(0f, parsedHash);

            return new CustomFloat(0f, MathEx.ComputeHash(trimmed));
        }

        private static CustomVector2 ParseCustomVector2(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new CustomVector2(0f, 0f);

            string trimmed = value.Trim();
            trimmed = trimmed.Replace("Vector2", string.Empty);
            trimmed = trimmed.Trim();
            trimmed = trimmed.Trim('(', ')', '[', ']', '{', '}', ' ');

            List<string> tokens = SplitTopLevelTokens(trimmed, ',', ' ', '\t', ';', '|');
            if (tokens.Count < 2)
            {
                CustomFloat single = ParseCustomFloat(trimmed);
                return new CustomVector2(single, single);
            }

            CustomFloat x = ParseCustomFloat(tokens[0].Trim());
            CustomFloat y = ParseCustomFloat(tokens[1].Trim());
            return new CustomVector2(x, y);
        }

        private static bool TryParseRandomCustomFloat(string value, out CustomFloat result)
        {
            result = default;

            if (!value.StartsWith("Random", StringComparison.OrdinalIgnoreCase))
                return false;

            string remainder = value.Substring("Random".Length).TrimStart();
            if (!remainder.StartsWith("(") || !remainder.EndsWith(")"))
                return false;

            string inner = remainder.Substring(1, remainder.Length - 2);
            List<string> args = SplitTopLevelTokens(inner, ',');
            if (args.Count != 2)
                return false;

            if (!TryParseFloatValue(args[0].Trim(), out float min) || !TryParseFloatValue(args[1].Trim(), out float max))
                return false;

            result = CustomFloat.FromRandom(min, max);
            return true;
        }

		private static bool TryParseFloatValue(string value, out float result)
		{
			return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
				float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result);
		}

        private static List<string> SplitTopLevelTokens(string value, params char[] separators)
        {
            List<string> tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(value))
                return tokens;

            StringBuilder builder = new StringBuilder();
            int depth = 0;

            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];

                switch (ch)
                {
                    case '(':
                    case '[':
                    case '{':
                        depth++;
                        builder.Append(ch);
                        continue;
                    case ')':
                    case ']':
                    case '}':
                        depth = Math.Max(0, depth - 1);
                        builder.Append(ch);
                        continue;
                }

                if (depth == 0 && Array.IndexOf(separators, ch) >= 0)
                {
                    if (builder.Length > 0)
                    {
                        tokens.Add(builder.ToString());
                        builder.Length = 0;
                    }

                    continue;
                }

                builder.Append(ch);
            }

            if (builder.Length > 0)
                tokens.Add(builder.ToString());

            return tokens;
        }

        public static Type FindTypeByName(string typeName)
        {
            // 현재 어셈블리에서 검색
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (Type type in assembly.GetTypes())
                {
                    if (type.Name == typeName)
                        return type;
                }
            }

            return null;
        }

        public static string GetAttributeValue(XmlAttributeCollection attributes, string name, string defaultValue = "")
        {
            if (attributes == null)
                return defaultValue;

            XmlAttribute attr = attributes[name];
            return attr != null ? attr.Value : defaultValue;
        }

        public static CustomValueData[] ParseCustomValues(XmlDocument doc, string containerNodeName = "CustomValue")
        {
            if (doc == null)
                return null;

            XmlNode containerNode = doc.SelectSingleNode("//" + containerNodeName);
            return ParseCustomValuesFromNode(containerNode);
        }

        public static CustomValueData[] ParseCustomValues(XmlNode parentNode, string containerNodeName = "CustomValue")
        {
            if (parentNode == null)
                return null;

            XmlNode containerNode = parentNode.SelectSingleNode(containerNodeName);
            return ParseCustomValuesFromNode(containerNode);
        }

        private static CustomValueData[] ParseCustomValuesFromNode(XmlNode containerNode)
        {
            if (containerNode == null)
                return null;

            XmlNodeList valueNodes = containerNode.SelectNodes("Value");
            if (valueNodes == null || valueNodes.Count == 0)
                return null;

            List<CustomValueData> values = new List<CustomValueData>();
            foreach (XmlNode valueNode in valueNodes)
            {
                if (valueNode.NodeType != XmlNodeType.Element)
                    continue;

                string name = GetAttributeValue(valueNode.Attributes, "Name", "");
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                string defaultStr = GetAttributeValue(valueNode.Attributes, "Default", "0");
                CustomFloat defaultValue = ParseCustomFloat(defaultStr);

                uint nameHash = 0u;
                if (!uint.TryParse(name, out nameHash))
                    nameHash = MathEx.ComputeHash(name);

                CustomValueData data = new CustomValueData
                {
#if UNITY_EDITOR
                    _name = name,
#endif
                    _nameHash = nameHash,
					_value = defaultValue,
                };

                values.Add(data);
            }

            return values.Count > 0 ? values.ToArray() : null;
        }

        public static GameEventDataBase CreateCustomValueEventData(string nodeName)
        {
            switch (nodeName)
            {
                case "ValueSet":
                    return new GameEventData_ValueSet();
                case "ValueAdd":
                    return new GameEventData_ValueAdd();
                case "ValueStatSync":
                    return new GameEventData_ValueStatSync();
                default:
                    return null;
            }
        }
    }
}