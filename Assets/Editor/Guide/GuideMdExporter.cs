using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public interface IGuideSectionExporter
    {
        string Title { get; }
        void AppendSection(StringBuilder sb);
    }

    internal static class GuideMdExporter
    {
        private const string OutputDirectory = "Assets/Guide";
        private const string OutputFileNamePrefix = "GameFramework_Guide_";

        [MenuItem("Tools/GameFramework/Export Guide MD")]
        public static void ExportGuide()
        {
            var sections = new List<IGuideSectionExporter>
            {
                new GameEventDataGuideSection(),
                new ActorConditionGuideSection(),
                new ActionGuideSection(),
                new AIGuideSection(),
                new GimmickGuideSection()
            };

            Directory.CreateDirectory(OutputDirectory);
            for (int i = 0; i < sections.Count; i++)
            {
                IGuideSectionExporter section = sections[i];
                var sb = new StringBuilder(4096);
                sb.AppendLine($"# GameFramework Guide - {section.Title}");
                sb.AppendLine();
                section.AppendSection(sb);
                sb.AppendLine();

                string outputPath = GetSectionOutputPath(section.Title);
                File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
                Debug.Log($"[GuideMdExporter] Exported guide to: {outputPath}");
            }

            AssetDatabase.Refresh();
        }

        private static string GetSectionOutputPath(string sectionTitle)
        {
            string safeTitle = string.IsNullOrWhiteSpace(sectionTitle)
                ? "Unknown"
                : string.Concat(sectionTitle.Where(ch => !Path.GetInvalidFileNameChars().Contains(ch)));

            return Path.Combine(OutputDirectory, $"{OutputFileNamePrefix}{safeTitle}.md");
        }
    }

    internal sealed class GameEventDataGuideSection : IGuideSectionExporter
    {
        public string Title => "GameEventData";

        public void AppendSection(StringBuilder sb)
        {
            sb.AppendLine("## GameEventData");
            sb.AppendLine();
            sb.AppendLine("GameEventData는 XML 스크립트에서 이벤트를 정의할 때 사용하는 데이터 구조입니다.");
            sb.AppendLine("각 이벤트의 인자는 해당 클래스에 선언된 필드를 기준으로 자동 문서화됩니다.");
            sb.AppendLine();
            sb.AppendLine("### 개요");
            sb.AppendLine();
            sb.AppendLine("GameEvent는 게임 내에서 특정 동작(공격, 이펙트 생성, 점프, 액션 변경 등)을 수행하는 이벤트 단위입니다.");
            sb.AppendLine("다음 위치에서 사용할 수 있습니다:");
            sb.AppendLine();
            sb.AppendLine("| 사용 위치 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| Action → Animation 내부 | 애니메이션 특정 프레임/시간에 이벤트 실행 |");
            sb.AppendLine("| AI/AILogic → 시그널 내부 (EnterState, ExitState, Update, Frame) | AI 상태 진입/퇴장/갱신 시 이벤트 실행 |");
            sb.AppendLine("| Action → GlobalEventSubscription → EventRegistry 내부 | 전역 이벤트 발생 시 이벤트 실행 |");
            sb.AppendLine("| Gimmick → Event 내부 | 기믹 이벤트 발생 시 이벤트 실행 |");
            sb.AppendLine();
            sb.AppendLine("### XML 기본 문법");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GameEvent Type=\"이벤트타입\" 속성1=\"값1\" 속성2=\"값2\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("- `Type` (필수): 아래 이벤트 타입 목록에서 선택합니다.");
            sb.AppendLine("- 나머지 속성: 각 이벤트 타입별로 정의된 필드를 XML Attribute로 지정합니다.");
            sb.AppendLine("- `TargetType` (선택): 이벤트 대상을 지정합니다. (`Self` 또는 `Target`, 기본값 `Self`)");
            sb.AppendLine();
            sb.AppendLine("### 타이밍 속성 (Action Animation 내부에서 사용 시)");
            sb.AppendLine();
            sb.AppendLine("Animation 노드 내부의 GameEvent에는 실행 타이밍을 지정할 수 있습니다.");
            sb.AppendLine("두 가지 방식 중 하나를 선택합니다 (동시 사용 불가):");
            sb.AppendLine();
            sb.AppendLine("**프레임 기반:**");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| StartFrame | float | 이벤트가 시작되는 애니메이션 프레임 (0부터 시작) |");
            sb.AppendLine("| EndFrame | float | 이벤트가 종료되는 프레임 (지속형 이벤트에 사용, 예: Attack) |");
            sb.AppendLine();
            sb.AppendLine("**시간 기반:**");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| StartTime | float | 이벤트가 시작되는 시간 (초 단위) |");
            sb.AppendLine("| EndTime | float | 이벤트가 종료되는 시간 (초 단위, 지속형 이벤트에 사용) |");
            sb.AppendLine();
            sb.AppendLine("### 사용 위치별 예시");
            sb.AppendLine();
            sb.AppendLine("#### 1) Action Animation 내부");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Attack\">");
            sb.AppendLine("    <!-- 0번 프레임에 공격 판정 시작 -->");
            sb.AppendLine("    <GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,2)\" Offset=\"(1,1)\"/>");
            sb.AppendLine("    <!-- 이펙트 생성 -->");
            sb.AppendLine("    <GameEvent Type=\"CreateEffect\" StartFrame=\"0\" EffectKey=\"FallingImpact\" Rotation=\"90\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 2) AI / AILogic 시그널 내부");
            sb.AppendLine("```xml");
            sb.AppendLine("<EnterState>");
            sb.AppendLine("    <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>");
            sb.AppendLine("    <GameEvent Type=\"SetDirection\" DirectionGetType=\"TargetHorizontal\"/>");
            sb.AppendLine("</EnterState>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 3) GlobalEventSubscription 내부");
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEventSubscription>");
            sb.AppendLine("    <EventRegistry Name=\"OnGround\">");
            sb.AppendLine("        <ValueStatSync Name=\"AirJumpCount\" Status=\"AirJumpCount\"/>");
            sb.AppendLine("        <ValueSet Name=\"AirDash\" Value=\"1\"/>");
            sb.AppendLine("    </EventRegistry>");
            sb.AppendLine("</GlobalEventSubscription>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **참고**: `ValueSet`, `ValueAdd`, `ValueStatSync`는 GameEvent의 특수 형태로, `<GameEvent Type=\"...\">` 대신 직접 태그 이름으로 사용합니다.");
            sb.AppendLine();
            sb.AppendLine("### 자주 사용하는 이벤트 예시");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 액션 변경 -->");
            sb.AppendLine("<GameEvent Type=\"SetAction\" ActionName=\"Move\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 점프 -->");
            sb.AppendLine("<GameEvent Type=\"Jump\" StartFrame=\"0\" JumpHeight=\"3.5\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 지속 점프 (버튼을 누르는 동안 높이 증가) -->");
            sb.AppendLine("<GameEvent Type=\"ContinuousJump\" StartTime=\"0\" EndTime=\"0.2\" JumpHeight=\"3.5\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 공격 판정 생성 -->");
            sb.AppendLine("<GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,2)\" Offset=\"(1,1)\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 방향 반전 -->");
            sb.AppendLine("<GameEvent Type=\"ReverseDirection\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 이펙트 생성 -->");
            sb.AppendLine("<GameEvent Type=\"CreateEffect\" EffectKey=\"FallingImpact\" Rotation=\"180\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 플랫폼 통과 -->");
            sb.AppendLine("<GameEvent Type=\"IgnorePlatform\" StartFrame=\"0\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- AI 로직 강제 종료 -->");
            sb.AppendLine("<GameEvent Type=\"TerminateLogic\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 길찾기 수행 -->");
            sb.AppendLine("<GameEvent Type=\"FindPath\" TargetPositionType=\"Summoner\" Offset=\"(-1,1.2)\" UseTargetDirection=\"true\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- ActionValue 증감 -->");
            sb.AppendLine("<ValueAdd Name=\"AirJumpCount\" Value=\"-1\"/>");
            sb.AppendLine("<ValueSet Name=\"AirDash\" Value=\"1\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("### 이벤트 타입 상세 목록");
            sb.AppendLine();

            List<GameEventDataBase> instances = GetGameEventInstances();
            instances.Sort((a, b) => string.Compare(a.GetEventType().ToString(), b.GetEventType().ToString(), StringComparison.Ordinal));

            for (int i = 0; i < instances.Count; i++)
            {
                GameEventDataBase instance = instances[i];
                if (instance == null)
                    continue;

                Type type = instance.GetType();
                string eventTypeName = instance.GetEventType().ToString();

                sb.AppendLine($"### {eventTypeName}");

#if UNITY_EDITOR
                string description = instance.GetEditorDescription();
                if (!string.IsNullOrWhiteSpace(description))
                {
                    sb.AppendLine();
                    sb.AppendLine($"> {description.Trim()}");
                }
#endif

                sb.AppendLine();
                sb.AppendLine("| Field | Type | XML Attribute |");
                sb.AppendLine("| --- | --- | --- |");

                List<FieldInfo> fields = GuideMdUtils.GetDocumentableFields(type, includeBaseFields: false);
                if (fields.Count == 0)
                {
                    sb.AppendLine("| - | - | - |");
                }
                else
                {
                    for (int f = 0; f < fields.Count; f++)
                    {
                        FieldInfo field = fields[f];
                        string fieldName = field.Name;
                        string typeName = GuideMdUtils.GetFriendlyTypeName(field);
                        string xmlName = GuideMdUtils.GetXmlAttributeName(field);

                        sb.AppendLine($"| {fieldName} | {typeName} | {xmlName} |");
                    }
                }

                sb.AppendLine();
            }
        }

        private static List<GameEventDataBase> GetGameEventInstances()
        {
            var result = new List<GameEventDataBase>();
            Assembly assembly = typeof(GameEventDataBase).Assembly;
            var types = assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(GameEventDataBase).IsAssignableFrom(t));

            foreach (Type type in types)
            {
                try
                {
                    if (Activator.CreateInstance(type) is GameEventDataBase instance)
                        result.Add(instance);
                }
                catch
                {
                    // Skip types that cannot be instantiated.
                }
            }

            return result;
        }
    }

    internal sealed class ActorConditionGuideSection : IGuideSectionExporter
    {
        public string Title => "ActorCondition";

        public void AppendSection(StringBuilder sb)
        {
            sb.AppendLine("## ActorCondition");
            sb.AppendLine();
            sb.AppendLine("ActorCondition은 Branch의 `Condition` 속성에서 사용하는 조건 표현식입니다.");
            sb.AppendLine("Action 상태의 분기, AI/AILogic의 시그널 분기 등 모든 `<Branch>` 태그에서 동일한 문법을 사용합니다.");
            sb.AppendLine();
            sb.AppendLine("### 기본 문법");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<Branch Condition=\"조건식\" Execute=\"이동할상태\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("### 조건식 작성 규칙");
            sb.AppendLine();
            sb.AppendLine("#### 1) 단순 조건 (파라미터 없음)");
            sb.AppendLine("조건 이름만 씁니다:");
            sb.AppendLine("```");
            sb.AppendLine("OnGround          → 지면에 있을 때");
            sb.AppendLine("ActionEnd         → 현재 액션이 끝났을 때");
            sb.AppendLine("HasTarget         → 타겟이 존재할 때");
            sb.AppendLine("LogicTerminated   → AI 로직이 종료되었을 때");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 2) 부정 (NOT)");
            sb.AppendLine("조건 앞에 `!`를 붙입니다:");
            sb.AppendLine("```");
            sb.AppendLine("!OnGround         → 지면에 있지 않을 때 (공중)");
            sb.AppendLine("!HasTarget        → 타겟이 없을 때");
            sb.AppendLine("!PathValid        → 경로가 유효하지 않을 때");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 3) 파라미터가 있는 조건");
            sb.AppendLine("`조건이름(파라미터1, 파라미터2)` 형태로 씁니다:");
            sb.AppendLine("```");
            sb.AppendLine("Button(Jump)                         → Jump 버튼을 이번 프레임에 눌렀는지 (Down)");
            sb.AppendLine("Button(Jump,Down)                    → 위와 동일 (Down을 명시)");
            sb.AppendLine("Button(Jump,Press)                   → Jump 버튼을 누르고 있는 상태인지");
            sb.AppendLine("Button(Jump,Release)                 → Jump 버튼을 뗐는지");
            sb.AppendLine("CheckGround(Forward)                 → 전방에 지면이 있는지");
            sb.AppendLine("HasMoveInput(0.08)                   → 0.08초 이상 이동 입력이 있는지");
            sb.AppendLine("CheckCooltime(GroundDash,Action)     → GroundDash 액션의 쿨타임이 끝났는지");
            sb.AppendLine("CheckControlType(Input)              → 컨트롤 타입이 Input인지");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 4) 비교 연산자");
            sb.AppendLine("값을 반환하는 조건은 비교 연산자와 함께 사용합니다:");
            sb.AppendLine();
            sb.AppendLine("| 연산자 | 의미 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| `>` | 초과 |");
            sb.AppendLine("| `<` | 미만 |");
            sb.AppendLine("| `>=` | 이상 |");
            sb.AppendLine("| `<=` | 이하 |");
            sb.AppendLine("| `==` | 같음 |");
            sb.AppendLine("| `!=` | 다름 |");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine("ActionTime()>=0.3                    → 액션 경과 시간이 0.3초 이상");
            sb.AppendLine("GroundDistance()>=1                  → 지면까지 거리가 1 이상");
            sb.AppendLine("WallDistance()<0.05                  → 벽까지 거리가 0.05 미만");
            sb.AppendLine("Random()>=50                         → 0~100 난수가 50 이상 (50% 확률)");
            sb.AppendLine("Random()<10                          → 10% 확률");
            sb.AppendLine("GetValue(AirJumpCount)>0             → AirJumpCount 값이 0보다 큼");
            sb.AppendLine("TargetDistanceHorizontal()<3         → 타겟과의 수평 거리가 3 미만");
            sb.AppendLine("TargetDistanceVertical()<0.5         → 타겟과의 수직 거리가 0.5 미만");
            sb.AppendLine("VelocityY<=0                         → Y축 속도가 0 이하 (하강 중)");
            sb.AppendLine("SummonerDistance()>6                 → 소환자와의 거리가 6 초과");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 5) 논리 연산자 (AND / OR)");
            sb.AppendLine("`&&`(AND)와 `||`(OR)로 여러 조건을 결합합니다:");
            sb.AppendLine("```");
            sb.AppendLine("OnGround && HasMoveInput              → 지면에 있고 이동 입력이 있을 때");
            sb.AppendLine("!OnGround && VelocityY<=0             → 공중이고 하강 중일 때");
            sb.AppendLine("Button(Jump) || Button(Attack)        → 점프 또는 공격 버튼이 눌렸을 때");
            sb.AppendLine("!CheckGround(Forward) || WallDistance()<1  → 전방 지면 없거나 벽이 가까울 때");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **주의**: 같은 깊이(depth)에서 `&&`와 `||`를 혼합할 수 없습니다. 반드시 괄호(`()`)로 구분해야 합니다.");
            sb.AppendLine();
            sb.AppendLine("#### 6) 괄호 그룹");
            sb.AppendLine("`()`로 조건을 그룹핑하여 우선순위를 지정합니다:");
            sb.AppendLine("```");
            sb.AppendLine("(!Button(Jump,Press) || VelocityY<=0) && WallDistance()<0.05");
            sb.AppendLine("→ (점프 버튼을 누르지 않거나 하강 중) 이고 벽 거리가 0.05 미만");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("괄호 전체 부정도 가능합니다 (드 모르간 법칙이 자동 적용):");
            sb.AppendLine("```");
            sb.AppendLine("!(OnGround && HasMoveInput)   → !OnGround || !HasMoveInput 와 동일");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("### 실전 예시");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 기본 상태 전환 -->");
            sb.AppendLine("<Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("<Branch Condition=\"!OnGround\" Execute=\"Jumping\"/>");
            sb.AppendLine("<Branch Condition=\"OnGround && HasMoveInput\" Execute=\"Move\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 버튼 입력 + 쿨타임 체크 -->");
            sb.AppendLine("<Branch Condition=\"Button(Dash) && CheckCooltime(GroundDash,Action)\" Execute=\"GroundDash\"/>");
            sb.AppendLine("<Branch Condition=\"Button(Jump,Down) && GetValue(AirJumpCount)>0\" Execute=\"AirJumpStart\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 복합 조건 -->");
            sb.AppendLine("<Branch Condition=\"!HasMoveInput && ActionTime()>=0.3 && IsMaxSpeed\" Execute=\"MoveStop\"/>");
            sb.AppendLine("<Branch Condition=\"HasWallVelocity && GroundDistance()>1 && (!Button(Jump,Press) || VelocityY<=0) && WallDistance()<0.05\" Execute=\"WallStickStart\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- AI 조건 -->");
            sb.AppendLine("<Branch Condition=\"HasTarget && TargetDistanceVertical()<0.5 && CheckGround(Forward) && WallDistance()>=1\" Execute=\"ChaseAttack\"/>");
            sb.AppendLine("<Branch Condition=\"!PathValid || LogicTerminated\" Execute=\"Empty\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("### 조건 타입 상세 목록");
            sb.AppendLine();

            List<ConditionDoc> docs = BuildConditionDocs();
            ValidateConditionDocs(docs);
            for (int i = 0; i < docs.Count; i++)
            {
                ConditionDoc doc = docs[i];
                sb.AppendLine($"### {doc.Type}");
                sb.AppendLine();
                sb.AppendLine($"> {doc.Description}");
                sb.AppendLine();
                sb.AppendLine($"예시: `{doc.Example}`");

                if (doc.InputType != null)
                {
                    sb.AppendLine();
                    sb.AppendLine("| Field | Type |");
                    sb.AppendLine("| --- | --- |");

                    List<FieldInfo> fields = GuideMdUtils.GetDocumentableFields(doc.InputType, includeBaseFields: true)
                        .Where(field => field.Name != "_isNot")
                        .ToList();
                    if (fields.Count == 0)
                    {
                        sb.AppendLine("| - | - |");
                    }
                    else
                    {
                        for (int f = 0; f < fields.Count; f++)
                        {
                            FieldInfo field = fields[f];
                            string fieldName = field.Name;
                            string typeName = GuideMdUtils.GetFriendlyTypeName(field);
                            sb.AppendLine($"| {fieldName} | {typeName} |");
                        }
                    }
                }

                sb.AppendLine();
            }
        }

        private static List<ConditionDoc> BuildConditionDocs()
        {
            return new List<ConditionDoc>
            {
                new ConditionDoc(ActorConditionType.None, "조건 없음(항상 false로 취급되지 않도록 사용 시 주의)", "None", null),
                new ConditionDoc(ActorConditionType.ActionEnd, "현재 액션이 종료되었는지 확인합니다.", "ActionEnd", null),
                new ConditionDoc(ActorConditionType.AnimationEnd, "현재 애니메이션이 종료되었는지 확인합니다.", "AnimationEnd", null),
                new ConditionDoc(ActorConditionType.FrameTag, "현재 애니메이션의 지난 진행 구간 또는 현재 시점이 지정한 FrameTag와 겹치는지 확인합니다. 짧은 태그도 deltaTime 때문에 건너뛰지 않도록 overlap 기준으로 검사합니다.", "FrameTag(AttackWindow)", typeof(ActorConditionFrameTagInput)),
                new ConditionDoc(ActorConditionType.InputL, "좌측 입력이 있는지 확인합니다.", "InputL", null),
                new ConditionDoc(ActorConditionType.InputR, "우측 입력이 있는지 확인합니다.", "InputR", null),
                new ConditionDoc(ActorConditionType.InputU, "상단 입력이 있는지 확인합니다.", "InputU", null),
                new ConditionDoc(ActorConditionType.InputD, "하단 입력이 있는지 확인합니다.", "InputD", null),
                new ConditionDoc(ActorConditionType.HasMoveInput, "이동 입력이 있는지(임계치/지속시간) 확인합니다.", "HasMoveInput(0.2, 0.1)", typeof(ActorConditionMoveInputInput)),
                new ConditionDoc(ActorConditionType.TargetExists, "현재 타겟이 존재하는지 확인합니다.", "TargetExists", null),
                new ConditionDoc(ActorConditionType.Button, "버튼 입력 상태(Down/Press/Release)를 확인합니다.", "Button(Jump, Down)", typeof(ActorConditionButtonInput)),
                new ConditionDoc(ActorConditionType.OnGround, "지면에 있는지 확인합니다.", "OnGround", null),
                new ConditionDoc(ActorConditionType.OnHit, "최근 방어 결과가 Hit인지 확인합니다.", "OnHit", null),
                new ConditionDoc(ActorConditionType.MoveInputOtherSide, "이동 입력이 현재 방향의 반대인지 확인합니다.", "MoveInputOtherSide", null),
                new ConditionDoc(ActorConditionType.IsMaxSpeed, "프레임 이동에서 최대 속도 상태인지 확인합니다.", "IsMaxSpeed", null),
                new ConditionDoc(ActorConditionType.ActionTime, "액션 경과 시간을 비교합니다.", "ActionTime() >= 1.5", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.OnPlatform, "플랫폼 위에 있는지 확인합니다.", "OnPlatform", null),
                new ConditionDoc(ActorConditionType.HasTarget, "현재 타겟이 존재하는지 확인합니다.", "HasTarget", null),
                new ConditionDoc(ActorConditionType.TargetDistanceHorizontal, "타겟과의 수평 거리를 비교합니다.", "TargetDistanceHorizontal() < 3", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.TargetDistanceVertical, "타겟과의 수직 거리를 비교합니다.", "TargetDistanceVertical() <= 2", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.WallDistance, "벽까지의 거리를 비교합니다.", "WallDistance() > 1", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.CheckGround, "특정 방향 기준으로 지면을 체크합니다.", "CheckGround(Forward)", typeof(ActorConditionCheckGroundInput)),
                new ConditionDoc(ActorConditionType.Random, "0~100 난수를 비교합니다.", "Random() < 50", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.LogicTerminated, "AI 로직이 종료되었는지 확인합니다.", "LogicTerminated", null),
                new ConditionDoc(ActorConditionType.OnAttackSuccess, "최근 공격 결과가 성공인지 확인합니다.", "OnAttackSuccess", null),
                new ConditionDoc(ActorConditionType.MoveBlocked, "이동이 막혔는지 확인합니다.", "MoveBlocked", null),
                new ConditionDoc(ActorConditionType.GroundDistance, "지면까지의 거리를 비교합니다.", "GroundDistance() <= 1", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.AnchorValid, "로프 앵커가 유효한지 확인합니다.", "AnchorValid", null),
                new ConditionDoc(ActorConditionType.GimmickTime, "기믹 상태 경과 시간을 비교합니다.", "GimmickTime() >= 2", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.CheckControlType, "컨트롤 타입이 일치하는지 확인합니다.", "CheckControlType(Input)", typeof(ActorConditionCheckControlTypeInput)),
                new ConditionDoc(ActorConditionType.IsActor, "Actor가 유효한지 확인합니다.", "IsActor", null),
                new ConditionDoc(ActorConditionType.CanWallUp, "벽 오르기가 가능한지 확인합니다.", "CanWallUp", null),
                new ConditionDoc(ActorConditionType.CanCoyoteJump, "코요테 점프가 가능한지 확인합니다.", "CanCoyoteJump", null),
                new ConditionDoc(ActorConditionType.HasWallInput, "벽 방향으로 입력이 있는지 확인합니다.", "HasWallInput", null),
                new ConditionDoc(ActorConditionType.VelocityX, "X 축 속도를 비교합니다.", "VelocityX() > 1", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.VelocityY, "Y 축 속도를 비교합니다.", "VelocityY() < -1", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.CheckCooltime, "쿨타임이 준비되었는지 확인합니다.", "CheckCooltime(Dash, Action)", typeof(ActorConditionCooltimeInput)),
                new ConditionDoc(ActorConditionType.HasWallVelocity, "벽 방향 속도가 있는지 확인합니다.", "HasWallVelocity", null),
                new ConditionDoc(ActorConditionType.GetValue, "ActionValue를 비교합니다.", "GetValue(HP) > 0", typeof(ActorConditionActionValueInput)),
                new ConditionDoc(ActorConditionType.PathValid, "AI 경로가 유효한지 확인합니다.", "PathValid", null),
                new ConditionDoc(ActorConditionType.SummonerDistance, "Summoner와의 거리를 비교합니다.", "SummonerDistance() > 6", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.AIGoalDistance, "AI 길찾기 목표 지점과의 거리를 비교합니다.", "AIGoalDistance() > 6", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.HasRider, "Gimmick위에 올라탄 캐릭터가 있는지 확인합니다", "HasRider",null),
                new ConditionDoc(ActorConditionType.TrackArrived, "Track Movement가 특정 point에 도착했는지 확인합니다", "TrackArrived",null),
                new ConditionDoc(ActorConditionType.PlayerDistanceHorizontal, "player와의 수평 거리를 비교합니다.", "PlayerDistanceHorizontal() > 6", typeof(ActorConditionFloatCompareInput)),
                new ConditionDoc(ActorConditionType.PlayerDistanceVertical, "player와의 수직 거리(위아래 구분)를 비교합니다.", "PlayerDistanceVertical() > 6", typeof(ActorConditionFloatCompareInput)),
            };
        }

        private static void ValidateConditionDocs(List<ConditionDoc> docs)
        {
            if (docs == null)
                throw new InvalidOperationException("ActorCondition 문서 데이터가 없습니다.");

            var map = new Dictionary<ActorConditionType, ConditionDoc>();
            for (int i = 0; i < docs.Count; i++)
            {
                ConditionDoc doc = docs[i];
                if (map.ContainsKey(doc.Type))
                    throw new InvalidOperationException($"ActorCondition 문서에 중복 타입이 있습니다: {doc.Type}");

                if (string.IsNullOrWhiteSpace(doc.Description))
                    throw new InvalidOperationException($"ActorCondition 설명이 비어있습니다: {doc.Type}");

                if (string.IsNullOrWhiteSpace(doc.Example))
                    throw new InvalidOperationException($"ActorCondition 예시가 비어있습니다: {doc.Type}");

                map.Add(doc.Type, doc);
            }

            Array values = Enum.GetValues(typeof(ActorConditionType));
            foreach (var value in values)
            {
                ActorConditionType type = (ActorConditionType)value;
                if (!map.ContainsKey(type))
                    throw new InvalidOperationException($"ActorCondition 문서가 누락되었습니다: {type}");
            }
        }

        private readonly struct ConditionDoc
        {
            public ConditionDoc(ActorConditionType type, string description, string example, Type inputType)
            {
                Type = type;
                Description = description;
                Example = example;
                InputType = inputType;
            }

            public ActorConditionType Type { get; }
            public string Description { get; }
            public string Example { get; }
            public Type InputType { get; }
        }
    }

    internal sealed class ActionGuideSection : IGuideSectionExporter
    {
        public string Title => "Action";

        public void AppendSection(StringBuilder sb)
        {
            sb.AppendLine("## Action XML Guide");
            sb.AppendLine();
            sb.AppendLine("Action XML은 캐릭터의 **상태 머신(State Machine)**을 정의하는 원본 데이터입니다.");
            sb.AppendLine("Idle, Move, Jump, Attack 등 각 상태(State)를 정의하고, 조건에 따라 상태 간 전환을 설정합니다.");
            sb.AppendLine();
            sb.AppendLine("### 관련 문서");
            sb.AppendLine();
            sb.AppendLine("- Condition 표현식: [Assets/Guide/GameFramework_Guide_ActorCondition.md](Assets/Guide/GameFramework_Guide_ActorCondition.md)");
            sb.AppendLine("- GameEvent 목록: [Assets/Guide/GameFramework_Guide_GameEventData.md](Assets/Guide/GameFramework_Guide_GameEventData.md)");
            sb.AppendLine();
            sb.AppendLine("### 파일 규칙");
            sb.AppendLine();
            sb.AppendLine("| 항목 | 값 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| 파일 위치 | `Assets/EditorData/Action/` |");
            sb.AppendLine("| 파일 확장자 | `.action.xml` |");
            sb.AppendLine("| 파일명 예시 | `MainCharacterAction.action.xml`, `ImpSlaveAction.action.xml` |");
            sb.AppendLine();
            sb.AppendLine("### 핵심 개념: 상태 머신");
            sb.AppendLine();
            sb.AppendLine("Action XML은 **상태 머신** 패턴을 따릅니다:");
            sb.AppendLine();
            sb.AppendLine("1. 캐릭터는 항상 **하나의 상태**에 있습니다 (Idle, Move, Jump 등).");
            sb.AppendLine("2. 매 프레임 현재 상태의 **Branch 조건**을 **위에서 아래 순서**로 검사합니다.");
            sb.AppendLine("3. 조건이 true인 Branch를 찾으면 해당 `Execute` 상태로 **즉시 전환**하고, 나머지 Branch는 건너뜁니다.");
            sb.AppendLine("4. 상태가 전환되면 이전 상태의 GameEvent가 정리되고, 새 상태의 설정이 적용됩니다.");
            sb.AppendLine();
            sb.AppendLine("> **Branch 순서가 중요합니다!** 위쪽 Branch가 먼저 평가되므로, 우선순위가 높은 조건을 위에 배치하세요.");
            sb.AppendLine();
            sb.AppendLine("### 동작 흐름 예시");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine("[Idle 상태]");
            sb.AppendLine("  ↓ 매 프레임 Branch 검사");
            sb.AppendLine("  ├─ !OnGround → Jumping (공중이면 Jumping으로)");
            sb.AppendLine("  ├─ Button(Jump) → JumpStart (점프 버튼 누르면 JumpStart로)");
            sb.AppendLine("  ├─ HasMoveInput → Move (이동 입력 있으면 Move로)");
            sb.AppendLine("  └─ ActionEnd → Idle (아무것도 해당 안되면 Idle 유지)");
            sb.AppendLine("```");
            sb.AppendLine();

            AppendActionStructure(sb);
            AppendActionValueGuide(sb);
            AppendGlobalEventSubscriptionGuide(sb);
            AppendBranchSetGuide(sb);
            AppendActionDataGuide(sb);
            AppendActionStateGuide(sb);
            AppendMovementInputGuide(sb);
            AppendAnimationGuide(sb);
            AppendCompleteActionExample(sb);
        }

        private static void AppendActionStructure(StringBuilder sb)
        {
            sb.AppendLine("### 전체 구조");
            sb.AppendLine();
            sb.AppendLine("Action XML 파일은 최대 4개의 섹션으로 구성됩니다.");
            sb.AppendLine("각 섹션은 선택적이며, 필요한 것만 사용하면 됩니다:");
            sb.AppendLine();
            sb.AppendLine("| 순서 | 섹션 | 필수 | 설명 |");
            sb.AppendLine("| --- | --- | --- | --- |");
            sb.AppendLine("| 1 | `<ActionValue>` | 선택 | 액션에서 사용할 수치 변수 선언 |");
            sb.AppendLine("| 2 | `<GlobalEventSubscription>` | 선택 | 전역 이벤트 발생 시 값 변경/동기화 |");
            sb.AppendLine("| 3 | `<BranchSet>` | 선택 | 재사용 가능한 Branch 모음 (0개 이상) |");
            sb.AppendLine("| 4 | `<ActionData>` | **필수** | 상태 맨신 본체 (상태 노드들 포함) |");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 1. ActionValue: 수치 변수 선언 (선택) -->");
            sb.AppendLine("<ActionValue>");
            sb.AppendLine("    <Value Name=\"AirJumpCount\" Default=\"1\"/>");
            sb.AppendLine("    <Value Name=\"AirDash\" Default=\"1\"/>");
            sb.AppendLine("</ActionValue>");
            sb.AppendLine();
            sb.AppendLine("<!-- 2. GlobalEventSubscription: 전역 이벤트 반응 (선택) -->");
            sb.AppendLine("<GlobalEventSubscription>");
            sb.AppendLine("    <EventRegistry Name=\"OnGround\">");
            sb.AppendLine("        <ValueStatSync Name=\"AirJumpCount\" Status=\"AirJumpCount\"/>");
            sb.AppendLine("        <ValueSet Name=\"AirDash\" Value=\"1\"/>");
            sb.AppendLine("    </EventRegistry>");
            sb.AppendLine("</GlobalEventSubscription>");
            sb.AppendLine();
            sb.AppendLine("<!-- 3. BranchSet: 재사용 가능한 Branch 모음 (선택, 0개 이상) -->");
            sb.AppendLine("<BranchSet Name=\"GroundDefault\">");
            sb.AppendLine("    <Branch Condition=\"!OnGround\" Execute=\"Jumping\"/>");
            sb.AppendLine("    <Branch Condition=\"Button(Jump)\" Execute=\"JumpStart\"/>");
            sb.AppendLine("</BranchSet>");
            sb.AppendLine();
            sb.AppendLine("<!-- 4. ActionData: 상태 머신 본체 (필수) -->");
            sb.AppendLine("<ActionData Name=\"PlayerAction\" DefaultState=\"Idle\">");
            sb.AppendLine("    <Idle MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\"/>");
            sb.AppendLine("        <UseBranchSet Name=\"GroundDefault\"/>");
            sb.AppendLine("        <Branch Condition=\"HasMoveInput\" Execute=\"Move\"/>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("    </Idle>");
            sb.AppendLine("    <!-- ... 다른 상태 노드들 ... -->");
            sb.AppendLine("</ActionData>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendActionValueGuide(StringBuilder sb)
        {
            sb.AppendLine("### ActionValue");
            sb.AppendLine();
            sb.AppendLine("`<ActionValue>` 아래에 `<Value>`를 선언합니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "ActionValue 이름"),
                new FieldDoc("Default", "Stat", "기본 값")
            });
            sb.AppendLine();
            sb.AppendLine("예시:");
            sb.AppendLine("```xml");
            sb.AppendLine("<ActionValue>");
            sb.AppendLine("    <Value Name=\"AirJumpCount\" Default=\"1\"/>");
            sb.AppendLine("</ActionValue>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendGlobalEventSubscriptionGuide(StringBuilder sb)
        {
            sb.AppendLine("### GlobalEventSubscription / EventRegistry");
            sb.AppendLine();
            sb.AppendLine("`<GlobalEventSubscription>` 아래에 `<EventRegistry>`를 선언합니다.");
            sb.AppendLine("EventRegistry 내부에는 GameEvent 또는 ValueSet/ValueAdd/ValueStatSync를 넣을 수 있습니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "EventRegistry 이름")
            });
            sb.AppendLine();
            sb.AppendLine("예시:");
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEventSubscription>");
            sb.AppendLine("    <EventRegistry Name=\"OnGround\">");
            sb.AppendLine("        <ValueStatSync Name=\"AirJumpCount\" Status=\"AirJumpCount\"/>");
            sb.AppendLine("        <ValueSet Name=\"AirDash\" Value=\"1\"/>");
            sb.AppendLine("    </EventRegistry>");
            sb.AppendLine("</GlobalEventSubscription>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendBranchSetGuide(StringBuilder sb)
        {
            sb.AppendLine("### BranchSet / Branch / UseBranchSet");
            sb.AppendLine();
            sb.AppendLine("`<BranchSet>`은 재사용 가능한 Branch 묶음입니다.");
            sb.AppendLine();

            sb.AppendLine("#### BranchSet");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "BranchSet 이름")
            });

            sb.AppendLine();
            sb.AppendLine("#### Branch");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Condition", "string", "ActorCondition 표현식"),
                new FieldDoc("Execute", "string", "이동할 상태 이름"),
                new FieldDoc("KeepAnimationRate", "bool", "분기 후에도 현재 애니메이션 재생 비율을 유지"),
                new FieldDoc("BlendTime", "float", "상태 전환 블렌드 시간(초)"),
                new FieldDoc("BlendFrame", "float", "상태 전환 블렌드 시간(프레임). BlendTime이 없을 때 사용")
            });

            sb.AppendLine();
            sb.AppendLine("#### UseBranchSet");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "사용할 BranchSet 이름")
            });

            sb.AppendLine();
            sb.AppendLine("예시:");
            sb.AppendLine("```xml");
            sb.AppendLine("<BranchSet Name=\"GroundDefault\">\n" +
                         "    <Branch Condition=\"!OnGround\" Execute=\"Jumping\"/>\n" +
                         "    <Branch Condition=\"Button(Jump)\" Execute=\"JumpStart\"/>\n" +
                         "    <Branch Condition=\"MoveInputOtherSide\" Execute=\"Turn\" BlendFrame=\"6\"/>\n" +
                         "</BranchSet>");
            sb.AppendLine();
            sb.AppendLine("<Idle>\n" +
                         "    <UseBranchSet Name=\"GroundDefault\"/>\n" +
                         "</Idle>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendActionDataGuide(StringBuilder sb)
        {
            sb.AppendLine("### ActionData");
            sb.AppendLine();
            sb.AppendLine("`<ActionData>`는 상태(State) 노드를 포함하는 루트입니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "Action 이름"),
                new FieldDoc("DefaultState", "string", "시작 상태 이름")
            });
            sb.AppendLine();
            sb.AppendLine("예시:");
            sb.AppendLine("```xml");
            sb.AppendLine("<ActionData Name=\"PlayerAction\" DefaultState=\"Idle\">\n" +
                         "    <Idle ...>...</Idle>\n" +
                         "</ActionData>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendActionStateGuide(StringBuilder sb)
        {
            sb.AppendLine("### ActionState (상태 노드)");
            sb.AppendLine();
            sb.AppendLine("상태 노드는 `<ActionData>` 내부의 자식 요소로, **태그 이름 자체가 상태 이름**이 됩니다.");
            sb.AppendLine("예를 들어 `<Idle ...>` 태그는 \"Idle\"라는 이름의 상태를 정의합니다.");
            sb.AppendLine();
            sb.AppendLine("#### 상태 속성");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("ActionTime", "float", "상태 지속 시간 (초). 생략하면 무제한. ActionEnd 조건이 true가 되는 시점"),
                new FieldDoc("AnimationSpeed", "float", "애니메이션 기본 재생 속도. 구간 속도 지정이 없을 때 사용"),
                new FieldDoc("Cooltime", "float", "쿨타임 (초). 상태 진입 시 자동으로 등록, CheckCooltime 조건으로 확인"),
                new FieldDoc("MovementType", GuideMdUtils.GetFriendlyTypeName(typeof(ActorMovementType)), "이동 방식. 가장 많이 사용하는 것은 FrameMove"),
                new FieldDoc("DirectionType", GuideMdUtils.GetFriendlyTypeName(typeof(ActorDirectionType)), "캐릭터 방향 결정 방식"),
                new FieldDoc("FlipType", GuideMdUtils.GetFriendlyTypeName(typeof(ActorFlipType)), "스프라이트 좌우 반전 방식"),
                new FieldDoc("DirectionUpdateOnce", "bool", "true면 상태 진입 시에만 방향 갱신 (대시, 턴 등에 사용)"),
                new FieldDoc("FlipTypeUpdateOnce", "bool", "true면 상태 진입 시에만 FlipType 갱신"),
                new FieldDoc("DirectionOffsetAngle", "float", "방향 오프셋 각도 (도). 예: -90은 아래 방향"),
                new FieldDoc("IgnoreCollision", "bool", "true면 벽/지형 충돌 무시 (AI 이동에 사용)"),
                new FieldDoc("IgnoreCeil", "bool", "true면 천장 충돌 무시"),
                new FieldDoc("FreezePosition", "bool", "true면 이동 없이 위치 고정 (글라이드 진입 등에 사용)")
            });
            sb.AppendLine();
            sb.AppendLine("#### 주요 속성 설명");
            sb.AppendLine();
            sb.AppendLine("**MovementType** - 캐릭터의 이동 방식을 결정합니다:");
            sb.AppendLine();
            sb.AppendLine("| 값 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| FrameMove | 프레임 기반 이동 (가장 일반적). 속도/가속/마찰 설정 가능 |");
            sb.AppendLine("| RopeSwing | 로프 스윙 물리 이동 |");
            sb.AppendLine("| Attach | 다른 액터에 부착하여 이동 |");
            sb.AppendLine("| WallUp | 벽 타기 이동 |");
            sb.AppendLine();
            sb.AppendLine("**DirectionType** - 캐릭터가 바라보는 방향을 결정합니다:");
            sb.AppendLine();
            sb.AppendLine("| 값 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| Keep | 현재 방향 유지 (공격, 대시 등에 사용) |");
            sb.AppendLine("| StickInput | 플레이어 입력 방향을 따름 (이동, 점프 등에 사용) |");
            sb.AppendLine("| TargetHorizontal | 타겟 방향을 따름 (AI 적에서 사용) |");
            sb.AppendLine("| Summoner | 소환자 방향을 따름 |");
            sb.AppendLine();
            sb.AppendLine("**FlipType** - 스프라이트를 좌우로 뒤집는 기준을 결정합니다:");
            sb.AppendLine();
            sb.AppendLine("| 값 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| Direction | 이동 방향에 맞춰 플립 (가장 일반적) |");
            sb.AppendLine("| Keep | 현재 플립 유지 (공중 공격 등에 사용) |");
            sb.AppendLine("| CounterDirection | 반대 방향으로 플립 (턴 동작에 사용) |");
            sb.AppendLine("| Target | 타겟 방향으로 플립 |");
            sb.AppendLine();
            sb.AppendLine("#### 상태 내부 노드");
            sb.AppendLine();
            sb.AppendLine("상태 내부에는 다음 노드를 사용할 수 있습니다:");
            sb.AppendLine();
            sb.AppendLine("| 노드 | 설명 | 개수 제한 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| `<MovementInput .../>` | 이동 입력 설정 | 1개 |");
            sb.AppendLine("| `<Animation Name=\"...\">` | 애니메이션 + 내부 GameEvent/FrameTag/AnimationSpeed | 1개 |");
            sb.AppendLine("| `<UseBranchSet Name=\"...\"/>` | BranchSet 참조 (재사용 Branch) | 여러 개 |");
            sb.AppendLine("| `<Branch Condition=\"...\" Execute=\"...\"/>` | 조건 분기 | 여러 개 |");
            sb.AppendLine();
            sb.AppendLine("> **Branch 평가 순서**: UseBranchSet의 Branch가 먼저 평가되고, 그 후 직접 작성한 Branch가 평가됩니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 간단한 적 상태 (대기 + 이동 + 공격)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 대기 상태: 멈춤, 방향 유지 -->");
            sb.AppendLine("<Idle MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("    <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("    <Animation Name=\"Idle\"/>");
            sb.AppendLine("    <Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("</Idle>");
            sb.AppendLine();
            sb.AppendLine("<!-- 이동 상태: 속도 3, 방향 유지, 스프라이트 플립 -->");
            sb.AppendLine("<Move MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("    <MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"3\" AccTime=\"0.2\"/>");
            sb.AppendLine("    <Animation Name=\"Move\"/>");
            sb.AppendLine("    <Branch Condition=\"ActionEnd\" Execute=\"Move\"/>");
            sb.AppendLine("</Move>");
            sb.AppendLine();
            sb.AppendLine("<!-- 공격 상태: 멈춤, 0번 프레임에 공격 판정 -->");
            sb.AppendLine("<Attack MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("    <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("    <Animation Name=\"Attack\">");
            sb.AppendLine("        <AnimationSpeed StartFrame=\"0\" EndFrame=\"2\" Speed=\"0.5\"/>");
            sb.AppendLine("        <GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,1)\" Offset=\"(0.5,0.5)\"/>");
            sb.AppendLine("    </Animation>");
            sb.AppendLine("</Attack>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> `AnimationSpeed`는 `Animation` 내부에서 `StartFrame/EndFrame` 또는 `StartTime/EndTime`과 함께 사용합니다. 겹치는 구간이 여러 개면 더 나중에 적은 항목이 우선합니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 대쉬 + 쿨타임 상태");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- Cooltime=0.4 → 대쉬 후 0.4초 동안 다시 사용 불가 -->");
            sb.AppendLine("<GroundDash ActionTime=\"0.2\" Cooltime=\"0.4\" MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\" DirectionUpdateOnce=\"True\">");
            sb.AppendLine("    <MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"20\" StartSpeed=\"20\"/>");
            sb.AppendLine("    <Animation Name=\"Move\">");
            sb.AppendLine("        <GameEvent Type=\"CreateEffect\" EffectKey=\"FallingImpact\" Rotation=\"90\" Flip=\"true\"/>");
            sb.AppendLine("    </Animation>");
            sb.AppendLine("    <Branch Condition=\"ActionEnd && !OnGround\" Execute=\"Jumping\"/>");
            sb.AppendLine("    <Branch Condition=\"ActionEnd && HasMoveInput\" Execute=\"Move\"/>");
            sb.AppendLine("    <Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("</GroundDash>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **Cooltime 확인 방법**: Branch에서 `CheckCooltime(상태이름,Action)` 조건을 사용합니다.");
            sb.AppendLine("> 예: `<Branch Condition=\"Button(Dash) && CheckCooltime(GroundDash,Action)\" Execute=\"GroundDash\"/>`");
            sb.AppendLine();
        }

        private static void AppendMovementInputGuide(StringBuilder sb)
        {
            sb.AppendLine("### MovementInput");
            sb.AppendLine();
            sb.AppendLine("MovementType에 따라 사용 가능한 MovementInput 속성이 달라집니다.");
            sb.AppendLine("상태의 `MovementType`과 일치하는 섹션의 속성을 참고하세요.");
            sb.AppendLine();

            sb.AppendLine("#### FrameMove (가장 일반적)");
            sb.AppendLine();
            sb.AppendLine("프레임 기반 이동입니다. 속도, 가속, 마찰 등을 세밀하게 조절할 수 있습니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, GetMovementInputFields(typeof(FrameMovementInput)));
            sb.AppendLine();
            sb.AppendLine("**FrameMove 주요 속성 설명:**");
            sb.AppendLine();
            sb.AppendLine("| 속성 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| Mode | Normal(기본), WallStick(벽 붙기), AIPath(AI 경로 이동) |");
            sb.AppendLine("| TargetSpeedRate | 목표 이동 속도 (0이면 정지) |");
            sb.AppendLine("| AccTime | 목표 속도까지 도달하는 시간 (초). 0이면 즉시 도달 |");
            sb.AppendLine("| AccSpeed | 가속도 (AccTime 대신 사용). 값이 클수록 빠르게 가속 |");
            sb.AppendLine("| StartSpeed | 상태 진입 시 초기 속도 |");
            sb.AppendLine("| Friction | 마찰력. 값이 클수록 빠르게 감속 |");
            sb.AppendLine("| YSpeed | Y축 목표 속도 (글라이드, 낙하 등) |");
            sb.AppendLine("| YStartSpeed | Y축 초기 속도 |");
            sb.AppendLine("| YAccSpeed | Y축 가속도 |");
            sb.AppendLine("| MoveInputType | Direction(방향만), Input(플레이어 입력 반영) |");
            sb.AppendLine("| IgnoreGravity | true면 중력 무시 (글라이드 등) |");
            sb.AppendLine();
            sb.AppendLine("**자주 사용하는 패턴:**");
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 기본 이동 (속도 7, 즉시 도달) -->");
            sb.AppendLine("<MovementInput TargetSpeedRate=\"7\" AccTime=\"0\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 부드러운 가속 이동 -->");
            sb.AppendLine("<MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"7\" AccTime=\"0.2\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 정지 (감속 포함) -->");
            sb.AppendLine("<MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 대쉬 (높은 초기속도, 빠른 감속) -->");
            sb.AppendLine("<MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"20\" StartSpeed=\"20\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 벽 붙기 (서서히 미끄러짐) -->");
            sb.AppendLine("<MovementInput Mode=\"WallStick\" MoveInputType=\"Input\" YSpeed=\"-15\" YAccSpeed=\"10\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- AI 경로 이동 -->");
            sb.AppendLine("<MovementInput Mode=\"AIPath\" TargetSpeedRate=\"12\" AccTime=\"0.2\"/>");
            sb.AppendLine("```");
            sb.AppendLine();

            sb.AppendLine("#### RopeSwing (로프 스윙)");
            sb.AppendLine();
            sb.AppendLine("로프에 매달린 상태에서의 물리 기반 스윙 이동입니다.");
            sb.AppendLine();

            AppendAttributeTable(sb, GetMovementInputFields(typeof(RopeSwingMovementInput)));
            sb.AppendLine();

            sb.AppendLine("#### WallUp (벽 타기)");
            sb.AppendLine();
            sb.AppendLine("벽을 타고 올라가는 이동입니다. Phase로 시작/끝을 구분합니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, GetMovementInputFields(typeof(WallUpMovementInput)));
            sb.AppendLine();
        }

        private static void AppendAnimationGuide(StringBuilder sb)
        {
            sb.AppendLine("### Animation / GameEvent / Value 조작");
            sb.AppendLine();
            sb.AppendLine("Animation 노드는 상태에서 재생할 애니메이션을 지정하고, 내부에 GameEvent 또는 Value 조작 태그를 배치합니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "애니메이션 이름 (SpriteSheetPack에 등록된 이름)")
            });
            sb.AppendLine();
            sb.AppendLine("Animation 내부에서 사용할 수 있는 노드:");
            sb.AppendLine();
            sb.AppendLine("| 노드 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| `<FrameTag Name=\"...\" StartFrame=\"...\" EndFrame=\"...\"/>` | 특정 프레임 구간에 태그를 매핑 | ");
            sb.AppendLine("| `<GameEvent Type=\"...\" .../>` | 타이밍에 맞춰 이벤트 실행 |");
            sb.AppendLine("| `<ValueSet Name=\"...\" Value=\"...\"/>` | ActionValue를 특정 값으로 설정 |");
            sb.AppendLine("| `<ValueAdd Name=\"...\" Value=\"...\"/>` | ActionValue를 증감 |");
            sb.AppendLine("| `<ValueStatSync Name=\"...\" Status=\"...\"/>` | Status 값을 ActionValue에 동기화 |");
            sb.AppendLine();
            sb.AppendLine("`FrameTag`는 `StartFrame/EndFrame` 또는 `StartTime/EndTime`을 사용해 현재 애니메이션 구간에 태그를 매핑하는 베이스 기능입니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 공격 윈도우 태그");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Attack\">");
            sb.AppendLine("    <FrameTag Name=\"AttackWindow\" StartFrame=\"5\" EndFrame=\"9\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 공격 애니메이션에 공격 판정 추가");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Attack\">");
            sb.AppendLine("    <GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,2)\" Offset=\"(1,1)\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 점프 + 이펙트 + ActionValue 감소");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Jump\">");
            sb.AppendLine("    <GameEvent Type=\"Jump\" StartFrame=\"0\" JumpHeight=\"2.5\"/>");
            sb.AppendLine("    <GameEvent Type=\"CreateEffect\" EffectKey=\"FallingImpact\" Rotation=\"180\"/>");
            sb.AppendLine("    <ValueAdd Name=\"AirJumpCount\" Value=\"-1\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 지속형 점프 (StartTime/EndTime 사용)");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Jump\">");
            sb.AppendLine("    <!-- 버튼을 누르는 동안 0~0.2초 사이에 점프력 적용 -->");
            sb.AppendLine("    <GameEvent Type=\"ContinuousJump\" StartTime=\"0\" EndTime=\"0.2\" JumpHeight=\"3.5\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 대쉬 + 이펙트 + ActionValue 감소");
            sb.AppendLine("```xml");
            sb.AppendLine("<Animation Name=\"Move\">");
            sb.AppendLine("    <ValueAdd Name=\"AirDash\" Value=\"-1\"/>");
            sb.AppendLine("    <GameEvent Type=\"CreateEffect\" EffectKey=\"FallingImpact\" Rotation=\"90\" Flip=\"true\"/>");
            sb.AppendLine("</Animation>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendCompleteActionExample(StringBuilder sb)
        {
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("### 완성된 적 Action XML 예시");
            sb.AppendLine();
            sb.AppendLine("아래는 간단한 적 캐릭터의 Action XML 전체 예시입니다.");
            sb.AppendLine("대기(Idle), 이동(Move), 턴(Turn), 공격 준비(AttackReady), 공격(Attack), 피격(OnHit) 6개 상태를 가집니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<ActionData Name=\"ImpSlaveAction\" DefaultState=\"Idle\">");
            sb.AppendLine("    <!-- 대기 상태: 멈춨, 애니메이션 끝나면 반복 -->");
            sb.AppendLine("    <Idle MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\"/>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("    </Idle>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 이동 상태: 속도 3으로 이동. AI에서 SetAction으로 전환 -->");
            sb.AppendLine("    <Move MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"3\" AccTime=\"0.2\"/>");
            sb.AppendLine("        <Animation Name=\"Move\"/>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"Move\"/>");
            sb.AppendLine("    </Move>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 턴 상태: 액션 종료 후 AI에서 방향 반전 처리 -->");
            sb.AppendLine("    <Turn MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\"/>");
            sb.AppendLine("    </Turn>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 공격 준비: 멈춤, 공격 모션 재생 -->");
            sb.AppendLine("    <AttackReady MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"AttackReady\"/>");
            sb.AppendLine("    </AttackReady>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 공격: 0번 프레임에 공격 판정, 범위 (2.5,1) -->");
            sb.AppendLine("    <Attack MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Attack\">");
            sb.AppendLine("            <GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,1)\" Offset=\"(0.5,0.5)\"/>");
            sb.AppendLine("        </Animation>");
            sb.AppendLine("    </Attack>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 피격: 0.5초 동안 경직, 작은 점프로 리액션 표현 -->");
            sb.AppendLine("    <OnHit ActionTime=\"0.5\" MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\">");
            sb.AppendLine("            <GameEvent Type=\"Jump\" StartFrame=\"0\" JumpHeight=\"0.2\"/>");
            sb.AppendLine("        </Animation>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"OnHit\"/>");
            sb.AppendLine("    </OnHit>");
            sb.AppendLine("</ActionData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **팅**: 적 캐릭터는 AI에서 `SetAction` GameEvent로 액션을 전환합니다.");
            sb.AppendLine("> 따라서 적 Action XML에는 Branch가 적고, AI에서 직접 액션을 지정하는 패턴이 많습니다.");
            sb.AppendLine();
        }

        private static List<FieldDoc> GetMovementInputFields(Type movementInputType)
        {
            List<FieldInfo> fields = GuideMdUtils.GetDocumentableFields(movementInputType, includeBaseFields: true);
            var docs = new List<FieldDoc>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
            {
                FieldInfo field = fields[i];
                string xmlName = GuideMdUtils.GetXmlAttributeName(field);
                string typeName = GuideMdUtils.GetFriendlyTypeName(field);
                docs.Add(new FieldDoc(xmlName, typeName, string.Empty));
            }
            return docs;
        }

        private static void AppendAttributeTable(StringBuilder sb, List<FieldDoc> fields)
        {
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");

            if (fields == null || fields.Count == 0)
            {
                sb.AppendLine("| - | - | - |");
                return;
            }

            for (int i = 0; i < fields.Count; i++)
            {
                FieldDoc field = fields[i];
                sb.AppendLine($"| {field.Name} | {field.TypeName} | {field.Description} |");
            }
        }

        private readonly struct FieldDoc
        {
            public FieldDoc(string name, string typeName, string description)
            {
                Name = name;
                TypeName = typeName;
                Description = description;
            }

            public string Name { get; }
            public string TypeName { get; }
            public string Description { get; }
        }
    }

    internal sealed class AIGuideSection : IGuideSectionExporter
    {
        public string Title => "AI";

        public void AppendSection(StringBuilder sb)
        {
            sb.AppendLine("## AI / AILogic Guide");
            sb.AppendLine();
            sb.AppendLine("AI 시스템은 **2계층 상태 머신** 구조입니다:");
            sb.AppendLine();
            sb.AppendLine("| 계층 | 역할 | 예시 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| **AI** (AIData) | 무엇을 언제 할지 결정 | Patrol → ChaseAttack → Hit |");
            sb.AppendLine("| **AILogic** (AILogicData) | 어떻게 할지 실행 | Chase → AttackReady → Attack → Terminate |");
            sb.AppendLine();
            sb.AppendLine("예를 들어, \"Patrol\" AI 상태에서는 \"PatrolLogic\" AILogic이 실행되고,");
            sb.AppendLine("\"피격(OnHit)\" 조건이 되면 AI가 \"Hit\" 상태로 전환하며 \"HitLogic\"이 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("### 관련 문서");
            sb.AppendLine();
            sb.AppendLine("- Condition 표현식: [Assets/Guide/GameFramework_Guide_ActorCondition.md](Assets/Guide/GameFramework_Guide_ActorCondition.md)");
            sb.AppendLine("- GameEvent 목록: [Assets/Guide/GameFramework_Guide_GameEventData.md](Assets/Guide/GameFramework_Guide_GameEventData.md)");
            sb.AppendLine();
            sb.AppendLine("### 파일 규칙");
            sb.AppendLine();
            sb.AppendLine("| 항목 | AI | AILogic |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| 파일 위치 | `Assets/EditorData/AI/` | `Assets/EditorData/AILogic/` |");
            sb.AppendLine("| 파일 확장자 | `.ai.xml` | `.ailogic.xml` |");
            sb.AppendLine("| 예시 | `ImpSlaveAI.ai.xml` | `PatrolLogic.ailogic.xml` |");
            sb.AppendLine();

            AppendAIPurpose(sb);
            AppendRuntimeFlow(sb);
            AppendAIStructure(sb);
            AppendAIDataGuide(sb);
            AppendAIStateGuide(sb);
            AppendAISignalGuide(sb);
            AppendAILogicGuide(sb);
            AppendAILogicStateGuide(sb);
            AppendAILogicInputGuide(sb);
            AppendPathFollowTips(sb);
            AppendCompleteEnemyExample(sb);
        }

        private static void AppendRuntimeFlow(StringBuilder sb)
        {
            sb.AppendLine("### 실제 동작 흐름 (초보자용)");
            sb.AppendLine();
            sb.AppendLine("아래는 런타임에서 실제로 일어나는 흐름을 단순화한 설명입니다.");
            sb.AppendLine();
            sb.AppendLine("1) **초기화**: Actor 생성 시 `AIData`가 로드되고, 기본 상태(`DefaultState`)로 진입합니다.");
            sb.AppendLine("2) **AILogic 연결**: 해당 AI 상태에 `AILogic`이 지정되어 있으면 로직 상태 머신도 같이 시작합니다.");
            sb.AppendLine("3) **프레임 루프**:");
            sb.AppendLine("   - 먼저 AILogic이 **Update**를 수행하고 (경로/타겟 탐색 포함), 조건에 따라 로직 상태가 바뀔 수 있습니다.");
            sb.AppendLine("   - 그 다음 AI가 **Update/Frame** 시그널을 처리하며 Branch 조건을 검사합니다.");
            sb.AppendLine("4) **Branch 처리**: 조건이 true이면 `Execute` 상태로 전환합니다.");
            sb.AppendLine("5) **GameEvent 처리**: 시그널 안에 있는 GameEvent는 즉시 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("초보자는 아래 순서로 작성하면 안전합니다:");
            sb.AppendLine("- 먼저 `AILogicData`를 만들고, 로직 상태에서 **SetAction** 이벤트로 액션을 지정합니다.");
            sb.AppendLine("- 그 다음 `AIData`에서 AILogic을 연결하고, AI 상태 전환 조건을 추가합니다.");
            sb.AppendLine();
        }

        private static void AppendAIPurpose(StringBuilder sb)
        {
            sb.AppendLine("### 역할 요약");
            sb.AppendLine();
            sb.AppendLine("- **AI (AIData)**: 상태 머신. 시그널(Enter/Exit/Update/Frame/Custom)마다 Branch/GameEvent 처리.");
            sb.AppendLine("- **AILogic (AILogicData)**: 로직 머신. 타겟 탐색/PathFollow 등 로직 수행, 시그널 처리.");
            sb.AppendLine();
            sb.AppendLine("AI 상태에서 `AILogic`을 지정하면 해당 로직 상태가 함께 구동됩니다.");
            sb.AppendLine();
        }

        private static void AppendAIStructure(StringBuilder sb)
        {
            sb.AppendLine("### 전체 구조 (예시)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<AILogicData Name=\"PatrolLogic\" DefaultState=\"Idle\">\n" +
                         "    <Idle UpdateInterval=\"0.5\" TargetSearchRange=\"(5,5)\" TargetSearchMode=\"Always\" Offset=\"(2,2.5)\">\n" +
                         "        <EnterState>\n" +
                         "            <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>\n" +
                         "        </EnterState>\n" +
                         "        <Update>\n" +
                         "            <Branch Condition=\"Random()>=50\" Execute=\"Move\"/>\n" +
                         "        </Update>\n" +
                         "    </Idle>\n" +
                         "</AILogicData>\n\n" +
                         "<AIData Name=\"EnemyAI\" DefaultState=\"Patrol\">\n" +
                         "    <Patrol UpdateInterval=\"1.0\" AILogic=\"PatrolLogic\">\n" +
                         "        <Frame>\n" +
                         "            <Branch Condition=\"OnHit\" Execute=\"Hit\"/>\n" +
                         "        </Frame>\n" +
                         "    </Patrol>\n" +
                         "</AIData>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static void AppendAIDataGuide(StringBuilder sb)
        {
            sb.AppendLine("### AIData");
            sb.AppendLine();
            sb.AppendLine("`<AIData>`는 AI 상태 머신의 루트입니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "AI 이름"),
                new FieldDoc("DefaultState", "string", "시작 상태 이름")
            });
            sb.AppendLine();
        }

        private static void AppendAIStateGuide(StringBuilder sb)
        {
            sb.AppendLine("### AIState (AI 상태 노드)");
            sb.AppendLine();
            sb.AppendLine("상태 노드는 `<AIData>` 내부의 자식 요소로, **태그 이름 자체가 상태 이름**이 됩니다.");
            sb.AppendLine();
            sb.AppendLine("#### 상태 속성");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("UpdateInterval", "float", "Update 시그널 주기 (초). 0이면 Update 실행 안 함"),
                new FieldDoc("AILogic", "string", "연결할 AILogicData 이름 (.ailogic.xml의 Name)")
            });
            sb.AppendLine();
            sb.AppendLine("#### 상태 내부 시그널 노드");
            sb.AppendLine();
            sb.AppendLine("| 노드 | 호출 시점 | 용도 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| `<EnterState>` | 상태 진입 시 1회 | 초기화 (SetAction 등) |");
            sb.AppendLine("| `<ExitState>` | 상태 퇴장 시 1회 | 정리 (ReverseDirection 등) |");
            sb.AppendLine("| `<Update>` | UpdateInterval 주기마다 | 주기적 판단 (Random 분기 등) |");
            sb.AppendLine("| `<Frame>` | 매 프레임 | 실시간 감시 (OnHit, 거리 체크 등) |");
            sb.AppendLine("| `<CustomSignal Name=\"...\">` | 외부 호출 시 | 특수 이벤트 처리 |");
            sb.AppendLine();
            sb.AppendLine("각 시그널 내부에는 `<Branch>`와 `<GameEvent>`를 배치할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 순찰 AI 상태");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- UpdateInterval=1.0 → 1초마다 Update, PatrolLogic 연결 -->");
            sb.AppendLine("<Patrol UpdateInterval=\"1.0\" AILogic=\"PatrolLogic\">");
            sb.AppendLine("    <Frame>");
            sb.AppendLine("        <!-- 매 프레임 피격 감시 -->");
            sb.AppendLine("        <Branch Condition=\"OnHit\" Execute=\"Hit\"/>");
            sb.AppendLine("        <!-- 타겟 발견 + 조건 충족 시 추격으로 전환 -->");
            sb.AppendLine("        <Branch Condition=\"HasTarget && TargetDistanceVertical()<0.5 && CheckGround(Forward) && WallDistance()>=1\" Execute=\"ChaseAttack\"/>");
            sb.AppendLine("    </Frame>");
            sb.AppendLine("</Patrol>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **팁**: Frame은 매 프레임 실행되므로 즉각 반응이 필요한 조건(OnHit 등)을 넣습니다.");
            sb.AppendLine("> Update는 주기적 판단(확률 분기 등)에 사용합니다.");
            sb.AppendLine();
        }

        private static void AppendAISignalGuide(StringBuilder sb)
        {
            sb.AppendLine("### Signal 노드 (AI/AILogic 공통)");
            sb.AppendLine();
            sb.AppendLine("시그널 노드 내부에는 다음을 사용할 수 있습니다:");
            sb.AppendLine("- Branch (조건 분기)");
            sb.AppendLine("- GameEvent (즉시 실행)");
            sb.AppendLine();
            sb.AppendLine("Branch 속성:");
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Condition", "string", "ActorCondition 표현식"),
                new FieldDoc("Execute", "string", "이동할 상태 이름")
            });
            sb.AppendLine();
            sb.AppendLine("CustomSignal 속성:");
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "커스텀 시그널 이름"),
                new FieldDoc("Consume", "bool", "true면 상위로 전파 중단")
            });
            sb.AppendLine();
            sb.AppendLine("**동작 팁**:");
            sb.AppendLine("- 동일 시그널 내에서 Branch는 순서대로 검사됩니다.");
            sb.AppendLine("- 조건이 true가 되면 해당 상태로 이동하고, 나머지는 건너뜁니다.");
            sb.AppendLine("- GameEvent는 조건과 무관하게 실행되므로, 필요한 경우 Branch보다 먼저 배치합니다.");
            sb.AppendLine();
        }

        private static void AppendAILogicGuide(StringBuilder sb)
        {
            sb.AppendLine("### AILogicData");
            sb.AppendLine();
            sb.AppendLine("`<AILogicData>`는 로직 상태 머신의 루트입니다.");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("Name", "string", "Logic 이름"),
                new FieldDoc("DefaultState", "string", "시작 상태 이름")
            });
            sb.AppendLine();
        }

        private static void AppendAILogicStateGuide(StringBuilder sb)
        {
            sb.AppendLine("### AILogicState (로직 상태 노드)");
            sb.AppendLine();
            sb.AppendLine("로직 상태는 `<AILogicData>` 내부의 자식 요소로, **태그 이름이 상태 이름**입니다.");
            sb.AppendLine();
            sb.AppendLine("#### 상태 속성");
            sb.AppendLine();
            AppendAttributeTable(sb, new List<FieldDoc>
            {
                new FieldDoc("UpdateInterval", "float", "Update 시그널 주기 (초)"),
                new FieldDoc("LogicType", GuideMdUtils.GetFriendlyTypeName(typeof(AILogicType)), "로직 타입. Basic(기본) 또는 PathFollow(경로 추적)"),
                new FieldDoc("TargetSearchMode", GuideMdUtils.GetFriendlyTypeName(typeof(AITargetSearchMode)), "타겟 탐색 모드"),
                new FieldDoc("TargetType", GuideMdUtils.GetFriendlyTypeName(typeof(TargetType)), "타겟 타입"),
                new FieldDoc("TargetSearchRange", "Vector2", "타겟 탐색 범위 (x:수평, y:수직)"),
                new FieldDoc("Offset", "Vector2", "탐색 영역 오프셋")
            });
            sb.AppendLine();
            sb.AppendLine("#### 타겟 탐색 모드 설명");
            sb.AppendLine();
            sb.AppendLine("| 모드 | 동작 | 사용 예 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| Always | 매 프레임 타겟 갱신 | 순찰 중 적 발견, 추격 중 타겟 위치 업데이트 |");
            sb.AppendLine("| OnUpdate | Update 시그널 때만 갱신 | 주기적 탐색이 필요한 상태 |");
            sb.AppendLine("| Never | 자동 탐색 안 함 | 로직 종료/피격 등 타겟 불필요 상태 |");
            sb.AppendLine();
            sb.AppendLine("#### 로직 상태 내부 노드");
            sb.AppendLine();
            sb.AppendLine("AI 상태와 동일하게 EnterState/ExitState/Update/Frame/CustomSignal을 사용합니다.");
            sb.AppendLine("추가로 `<LogicInput>` 노드를 사용하여 PathFollow 등의 입력을 지정할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 추격 로직 (ChaseAttackLogic)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<AILogicData Name=\"ChaseAttackLogic\" DefaultState=\"Chase\">");
            sb.AppendLine("    <!-- 추격 상태: 타겟 방향으로 이동 -->");
            sb.AppendLine("    <Chase UpdateInterval=\"0.5\" TargetSearchRange=\"(15,5)\" Offset=\"(0,2.5)\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Move\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <GameEvent Type=\"SetDirection\" DirectionGetType=\"TargetHorizontal\"/>");
            sb.AppendLine("            <Branch Condition=\"!HasTarget || !CheckGround(Forward) || WallDistance()<1\" Execute=\"Terminate\"/>");
            sb.AppendLine("            <Branch Condition=\"TargetDistanceHorizontal()<=2\" Execute=\"AttackReady\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Chase>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 공격 준비: 타겟 방향 확인 후 공격 모션 -->");
            sb.AppendLine("    <AttackReady UpdateInterval=\"999\" TargetSearchRange=\"(15,5)\" Offset=\"(0,2.5)\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetDirection\" DirectionGetType=\"TargetHorizontal\"/>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"AttackReady\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"!HasTarget\" Execute=\"Terminate\"/>");
            sb.AppendLine("            <Branch Condition=\"ActionEnd\" Execute=\"Attack\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </AttackReady>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 공격 실행: 애니메이션 끝나면 다시 추격 -->");
            sb.AppendLine("    <Attack UpdateInterval=\"999\" TargetSearchRange=\"(15,5)\" Offset=\"(0,2.5)\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Attack\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"!HasTarget\" Execute=\"Terminate\"/>");
            sb.AppendLine("            <Branch Condition=\"ActionEnd\" Execute=\"Chase\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Attack>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 종료: Idle 액션으로 전환 후 로직 종료 -->");
            sb.AppendLine("    <Terminate UpdateInterval=\"1\" TargetSearchMode=\"Never\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Update>");
            sb.AppendLine("            <GameEvent Type=\"TerminateLogic\"/>");
            sb.AppendLine("        </Update>");
            sb.AppendLine("    </Terminate>");
            sb.AppendLine("</AILogicData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **팁**: `TerminateLogic` GameEvent를 실행하면 로직이 종료되고,");
            sb.AppendLine("> AI 측의 `LogicTerminated` 조건이 true가 됩니다.");
            sb.AppendLine();
        }

        private static void AppendAILogicInputGuide(StringBuilder sb)
        {
            sb.AppendLine("### LogicInput");
            sb.AppendLine();
            sb.AppendLine("LogicType에 따라 LogicInput 속성이 달라집니다.");
            sb.AppendLine();

            sb.AppendLine("#### PathFollow");
            sb.AppendLine();
            AppendAttributeTable(sb, GetLogicInputFields(typeof(PathFollowInput)));
            sb.AppendLine();
            sb.AppendLine("**PathFollow 동작 요약**:");
            sb.AppendLine("- PathFollow는 네비게이션 경로를 따라 이동합니다.");
            sb.AppendLine("- 이동 시 사용할 액션 이름들을 LogicInput에 지정합니다 (MoveStart/Move/MoveStop/JumpStart/JumpFall/Landing).");
            sb.AppendLine("- 각 액션은 Action XML에 정의되어 있어야 하며, 이동 속도는 해당 액션의 MovementInput 설정을 사용합니다.");
            sb.AppendLine();
        }

        private static void AppendPathFollowTips(StringBuilder sb)
        {
            sb.AppendLine("### PathFind / PathFollow 팁");
            sb.AppendLine();
            sb.AppendLine("- `FindPath`는 동일 룸 기준으로만 성공합니다 (타겟/소환자 룸이 다르면 실패).");
            sb.AppendLine("- `PathValid`가 true일 때만 `PathFollow`가 동작합니다.");
            sb.AppendLine("- 기본 패턴: `FindPath` 실행 → `PathValid` 검사 → `PathFollow` 진입.");
            sb.AppendLine("- Summoner 추종 시 `FindPath`의 `TargetPositionType=Summoner`와 `Offset`, `UseTargetDirection`을 조합해 뒤쪽으로 이동할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("예시:");
            sb.AppendLine("```xml");
            sb.AppendLine("<RequestPath>\n" +
                         "    <EnterState>\n" +
                         "        <GameEvent Type=\"FindPath\" TargetPositionType=\"Summoner\" Offset=\"(-1,1.2)\" UseTargetDirection=\"true\"/>\n" +
                         "    </EnterState>\n" +
                         "    <Update>\n" +
                         "        <Branch Condition=\"PathValid\" Execute=\"PathFollow\"/>\n" +
                         "        <Branch Condition=\"!PathValid\" Execute=\"Idle\"/>\n" +
                         "    </Update>\n" +
                         "</RequestPath>");
            sb.AppendLine("```\n");
        }

        private static void AppendCompleteEnemyExample(StringBuilder sb)
        {
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("### 완성된 적 AI 예시 (3파일 세트)");
            sb.AppendLine();
            sb.AppendLine("아래는 간단한 적(임프 병사)을 처음부터 만드는 전체 예시입니다.");
            sb.AppendLine("3개 파일이 필요합니다:");
            sb.AppendLine();
            sb.AppendLine("#### Step 1: Action 정의 (`ImpSlaveAction.action.xml`)");
            sb.AppendLine();
            sb.AppendLine("적의 동작(대기, 이동, 턴, 공격 준비, 공격, 피격)을 정의합니다. AI에서 SetAction으로 전환합니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<ActionData Name=\"ImpSlaveAction\" DefaultState=\"Idle\">");
            sb.AppendLine("    <Idle MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\"/>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"Idle\"/>");
            sb.AppendLine("    </Idle>");
            sb.AppendLine("    <Move MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput AccEasingType=\"OutQuad\" TargetSpeedRate=\"3\" AccTime=\"0.2\"/>");
            sb.AppendLine("        <Animation Name=\"Move\"/>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"Move\"/>");
            sb.AppendLine("    </Move>");
            sb.AppendLine("    <Turn MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\"/>");
            sb.AppendLine("    </Turn>");
            sb.AppendLine("    <AttackReady MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"AttackReady\"/>");
            sb.AppendLine("    </AttackReady>");
            sb.AppendLine("    <Attack MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Attack\">");
            sb.AppendLine("            <GameEvent Type=\"Attack\" StartFrame=\"0\" SkillName=\"DefaultAttack\" Range=\"(2.5,1)\" Offset=\"(0.5,0.5)\"/>");
            sb.AppendLine("        </Animation>");
            sb.AppendLine("    </Attack>");
            sb.AppendLine("    <OnHit ActionTime=\"0.5\" MovementType=\"FrameMove\" DirectionType=\"Keep\" FlipType=\"Direction\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"0\" AccTime=\"0.1\"/>");
            sb.AppendLine("        <Animation Name=\"Idle\">");
            sb.AppendLine("            <GameEvent Type=\"Jump\" StartFrame=\"0\" JumpHeight=\"0.2\"/>");
            sb.AppendLine("        </Animation>");
            sb.AppendLine("        <Branch Condition=\"ActionEnd\" Execute=\"OnHit\"/>");
            sb.AppendLine("    </OnHit>");
            sb.AppendLine("</ActionData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### Step 2: AILogic 정의");
            sb.AppendLine();
            sb.AppendLine("**순찰 로직** (`PatrolLogic.ailogic.xml`) - 무작위로 이동/대기, 낝떠러지면 턴:");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<AILogicData Name=\"PatrolLogic\" DefaultState=\"Idle\">");
            sb.AppendLine("    <Idle UpdateInterval=\"0.5\" TargetSearchRange=\"(5,5)\" TargetSearchMode=\"Always\" Offset=\"(2,2.5)\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Update>");
            sb.AppendLine("            <Branch Condition=\"Random()>=50\" Execute=\"Move\"/>  <!-- 50% 확률로 이동 -->");
            sb.AppendLine("        </Update>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"!CheckGround(Forward) || WallDistance()<1\" Execute=\"Turn\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Idle>");
            sb.AppendLine("    <Turn UpdateInterval=\"0\" TargetSearchRange=\"(5,5)\" Offset=\"(2,2.5)\" TargetSearchMode=\"Always\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Turn\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <ExitState>");
            sb.AppendLine("            <GameEvent Type=\"ReverseDirection\"/>  <!-- 방향 반전 -->");
            sb.AppendLine("        </ExitState>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"ActionEnd\" Execute=\"Move\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Turn>");
            sb.AppendLine("    <Move UpdateInterval=\"1\" TargetSearchRange=\"(5,5)\" Offset=\"(2,2.5)\" TargetSearchMode=\"Always\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Move\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Update>");
            sb.AppendLine("            <Branch Condition=\"Random()<10\" Execute=\"Idle\"/>  <!-- 10% 확률로 멈춤 -->");
            sb.AppendLine("        </Update>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"!CheckGround(Forward) || WallDistance()<1\" Execute=\"Turn\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Move>");
            sb.AppendLine("</AILogicData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("**피격 로직** (`HitLogic.ailogic.xml`) - 피격 애니메이션 재생 후 종료:");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<AILogicData Name=\"HitLogic\" DefaultState=\"Hit\">");
            sb.AppendLine("    <Hit UpdateInterval=\"0.5\" TargetSearchMode=\"Never\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"OnHit\"/>");
            sb.AppendLine("            <GameEvent Type=\"SetDirection\" DirectionGetType=\"TargetHorizontal\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"OnHit\" Execute=\"Hit\"/>  <!-- 또 맞으면 다시 피격 -->");
            sb.AppendLine("            <Branch Condition=\"ActionEnd\" Execute=\"Terminate\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Hit>");
            sb.AppendLine("    <Terminate UpdateInterval=\"1\" TargetSearchMode=\"Never\">");
            sb.AppendLine("        <EnterState>");
            sb.AppendLine("            <GameEvent Type=\"SetAction\" ActionName=\"Idle\"/>");
            sb.AppendLine("            <GameEvent Type=\"TerminateLogic\"/>");
            sb.AppendLine("        </EnterState>");
            sb.AppendLine("    </Terminate>");
            sb.AppendLine("</AILogicData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### Step 3: AI 정의 (`ImpSlaveAI.ai.xml`)");
            sb.AppendLine();
            sb.AppendLine("AILogic들을 연결하고, AI 상태 전환 조건을 설정합니다:");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<AIData Name=\"EnemyAI\" DefaultState=\"Patrol\">");
            sb.AppendLine("    <!-- 순찰 상태: PatrolLogic 실행, 피격/타겟 발견 시 전환 -->");
            sb.AppendLine("    <Patrol UpdateInterval=\"1.0\" AILogic=\"PatrolLogic\">");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"OnHit\" Execute=\"Hit\"/>");
            sb.AppendLine("            <Branch Condition=\"HasTarget && TargetDistanceVertical()<0.5 && CheckGround(Forward) && WallDistance()>=1\" Execute=\"ChaseAttack\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Patrol>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 추격 상태: ChaseAttackLogic 실행, 피격/로직종료 시 전환 -->");
            sb.AppendLine("    <ChaseAttack UpdateInterval=\"0.5\" AILogic=\"ChaseAttackLogic\">");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"OnHit\" Execute=\"Hit\"/>");
            sb.AppendLine("            <Branch Condition=\"LogicTerminated\" Execute=\"Patrol\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </ChaseAttack>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 피격 상태: HitLogic 실행, 로직종료 시 다음 상태 결정 -->");
            sb.AppendLine("    <Hit UpdateInterval=\"0.5\" AILogic=\"HitLogic\">");
            sb.AppendLine("        <Frame>");
            sb.AppendLine("            <Branch Condition=\"LogicTerminated && HasTarget\" Execute=\"ChaseAttack\"/>");
            sb.AppendLine("            <Branch Condition=\"LogicTerminated\" Execute=\"Patrol\"/>");
            sb.AppendLine("        </Frame>");
            sb.AppendLine("    </Hit>");
            sb.AppendLine("</AIData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 동작 흐름 요약");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine("시작 → Patrol (PatrolLogic: Idle/Move/Turn 반복)");
            sb.AppendLine("  ├─ 피격 → Hit (HitLogic: OnHit 애니메이션 → Terminate)");
            sb.AppendLine("  │       ├─ 타겟 있음 → ChaseAttack");
            sb.AppendLine("  │       └─ 타겟 없음 → Patrol");
            sb.AppendLine("  └─ 타겟 발견 → ChaseAttack (ChaseAttackLogic: Chase → AttackReady → Attack 반복)");
            sb.AppendLine("          ├─ 피격 → Hit");
            sb.AppendLine("          └─ 타겟 잃음 → Patrol");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        private static List<FieldDoc> GetLogicInputFields(Type logicInputType)
        {
            List<FieldInfo> fields = GuideMdUtils.GetDocumentableFields(logicInputType, includeBaseFields: true);
            var docs = new List<FieldDoc>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
            {
                FieldInfo field = fields[i];
                string xmlName = GuideMdUtils.GetXmlAttributeName(field);
                string typeName = GuideMdUtils.GetFriendlyTypeName(field);
                docs.Add(new FieldDoc(xmlName, typeName, string.Empty));
            }
            return docs;
        }

        private static void AppendAttributeTable(StringBuilder sb, List<FieldDoc> fields)
        {
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");

            if (fields == null || fields.Count == 0)
            {
                sb.AppendLine("| - | - | - |");
                return;
            }

            for (int i = 0; i < fields.Count; i++)
            {
                FieldDoc field = fields[i];
                sb.AppendLine($"| {field.Name} | {field.TypeName} | {field.Description} |");
            }
        }

        private readonly struct FieldDoc
        {
            public FieldDoc(string name, string typeName, string description)
            {
                Name = name;
                TypeName = typeName;
                Description = description;
            }

            public string Name { get; }
            public string TypeName { get; }
            public string Description { get; }
        }
    }

    internal static class GuideMdUtils
    {
        public static string GetFriendlyTypeName(FieldInfo field)
        {
            if (field == null)
                return string.Empty;

            if (field.GetCustomAttribute<LoadStringToHashAttribute>() != null)
                return "string";

            return GetFriendlyTypeName(field.FieldType);
        }

        public static List<FieldInfo> GetDocumentableFields(Type type, bool includeBaseFields)
        {
            var result = new List<FieldInfo>();
            if (type == null)
                return result;

            Type current = type;
            while (current != null)
            {
                if (!includeBaseFields && current != type)
                    break;

                var fields = current.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo field = fields[i];
                    if (field.IsNotSerialized)
                        continue;

                    if (field.IsPublic || field.GetCustomAttribute<SerializeField>() != null)
                        result.Add(field);
                }

                current = current.BaseType;
            }

            return result;
        }

        public static string GetXmlAttributeName(FieldInfo field)
        {
            if (field == null)
                return string.Empty;

            var loadStringToHash = field.GetCustomAttribute<LoadStringToHashAttribute>();
            if (loadStringToHash != null && !string.IsNullOrWhiteSpace(loadStringToHash._aliase))
                return loadStringToHash._aliase;

            string fieldName = field.Name;
            if (string.IsNullOrEmpty(fieldName))
                return fieldName;

            string name = fieldName;
            if (name.StartsWith("_") && name.Length > 1)
                name = char.ToUpper(name[1]) + name.Substring(2);
            else
                name = char.ToUpper(name[0]) + name.Substring(1);

            return name;
        }

        public static string GetFriendlyTypeName(Type type)
        {
            if (type.IsArray)
                return $"{GetFriendlyTypeName(type.GetElementType())}[]";

            if (type.IsEnum)
            {
                string values = string.Join(", ", Enum.GetNames(type));
                return $"{type.Name} ({values})";
            }

            if (type == typeof(int)) return "int";
            if (type == typeof(float)) return "float";
            if (type == typeof(bool)) return "bool";
            if (type == typeof(uint)) return "uint";
            if (type == typeof(long)) return "long";
            if (type == typeof(double)) return "double";
            if (type == typeof(string)) return "string";
            if (type == typeof(Vector2)) return "Vector2";
            if (type == typeof(Vector3)) return "Vector3";

            if (type.IsGenericType)
            {
                string name = type.Name;
                int tick = name.IndexOf('`');
                if (tick > 0)
                    name = name.Substring(0, tick);

                string args = string.Join(", ", type.GetGenericArguments().Select(GetFriendlyTypeName));
                return $"{name}<{args}>";
            }

            return type.Name;
        }
    }
}
