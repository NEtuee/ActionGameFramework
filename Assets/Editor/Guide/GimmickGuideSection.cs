using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace GameFramework
{
    internal sealed class GimmickGuideSection : IGuideSectionExporter
    {
        public string Title => "Gimmick";

        public void AppendSection(StringBuilder sb)
        {
            sb.AppendLine("## Gimmick XML Guide");
            sb.AppendLine();
            sb.AppendLine("Gimmick XML은 게임 내 **기믹(함정, 레버, 이동 플랫폼 등)**의 상태 머신을 정의하는 데이터입니다.");
            sb.AppendLine("캐릭터의 Action XML과 유사한 상태 머신 패턴이지만, 기믹 전용 이벤트(OnTriggerEnter, OnTimer 등)와 조건 분기를 사용합니다.");
            sb.AppendLine();
            sb.AppendLine("### 관련 문서");
            sb.AppendLine();
            sb.AppendLine("- Condition 표현식: [Assets/Guide/GameFramework_Guide_ActorCondition.md](Assets/Guide/GameFramework_Guide_ActorCondition.md)");
            sb.AppendLine("- GameEvent 목록: [Assets/Guide/GameFramework_Guide_GameEventData.md](Assets/Guide/GameFramework_Guide_GameEventData.md)");
            sb.AppendLine();

            AppendFileRules(sb);
            AppendWorkflow(sb);
            AppendCoreConcept(sb);
            AppendRuntimeFlow(sb);
            AppendOverallStructure(sb);
            AppendGimmickDataRoot(sb);
            AppendGlobalEvent(sb);
            AppendStateGuide(sb);
            AppendEventGuide(sb);
            AppendConditionalBranch(sb);
            AppendMovementInputGuide(sb);
            AppendBranchGuide(sb);
            AppendGimmickSpecificGameEvents(sb);
            AppendLinkedGimmickGuide(sb);
            AppendCommonPatterns(sb);
            AppendTroubleshooting(sb);
            AppendCompleteExamples(sb);
        }

        // ──────────────────────────────────────────────
        // 파일 규칙
        // ──────────────────────────────────────────────
        private static void AppendFileRules(StringBuilder sb)
        {
            sb.AppendLine("### 파일 규칙");
            sb.AppendLine();
            sb.AppendLine("| 항목 | 값 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| 파일 위치 | `Assets/EditorData/Gimmick/` |");
            sb.AppendLine("| 파일 확장자 | `.gimmick.xml` |");
            sb.AppendLine("| 파일명 예시 | `LeverGimmick.gimmick.xml`, `FallingThornGimmick.gimmick.xml` |");
            sb.AppendLine("| ScriptableObject | `GimmickData` (.asset) |");
            sb.AppendLine();
            sb.AppendLine("> `.gimmick.xml` 파일을 저장하면 연결된 `GimmickData` ScriptableObject가 **자동으로 갱신**됩니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 워크플로우
        // ──────────────────────────────────────────────
        private static void AppendWorkflow(StringBuilder sb)
        {
            sb.AppendLine("### 작업 흐름 (처음 만드는 경우)");
            sb.AppendLine();
            sb.AppendLine("1. `Assets/EditorData/Gimmick/` 폴더에 `.gimmick.xml` 파일을 생성합니다.");
            sb.AppendLine("2. XML 파일을 작성한 뒤 저장합니다.");
            sb.AppendLine("3. Project 창에서 XML 파일을 **우클릭** → **Create → GameFramework → GimmickData From XML**을 선택합니다.");
            sb.AppendLine("4. 생성된 `.asset` 파일을 GimmickActor 프리팹의 `_gimmickData` 필드에 드래그합니다.");
            sb.AppendLine("5. 이후 XML 파일을 수정·저장할 때마다 GimmickData가 자동으로 갱신됩니다.");
            sb.AppendLine();
            sb.AppendLine("> **수동 갱신**: Inspector에서 GimmickData를 선택 → \"XML에서 갱신\" 버튼을 클릭하면 됩니다.");
            sb.AppendLine("> **전체 갱신**: 메뉴 `Tools → GameFramework → Refresh All GimmickData from XML`을 사용합니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 핵심 개념
        // ──────────────────────────────────────────────
        private static void AppendCoreConcept(StringBuilder sb)
        {
            sb.AppendLine("### 핵심 개념: 기믹 상태 머신");
            sb.AppendLine();
            sb.AppendLine("Gimmick XML은 **상태 머신** 패턴을 따릅니다:");
            sb.AppendLine();
            sb.AppendLine("1. 기믹은 항상 **하나의 상태**에 있습니다 (예: GimmickOff, Fall, Destroy 등).");
            sb.AppendLine("2. 각 상태는 **Event**를 통해 특정 상황에 반응합니다 (충돌, 타이머, 프레임 등).");
            sb.AppendLine("3. Event 안의 **Branch**가 조건을 만족하면 다른 상태로 전환합니다.");
            sb.AppendLine("4. 상태가 전환되면 이전 상태의 `OnExit` → 새 상태의 `OnEnter`가 실행됩니다.");
            sb.AppendLine("5. **GlobalEvent**는 현재 상태와 무관하게 항상 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("> Action XML과의 차이: Action은 매 프레임 Branch를 자동 검사하지만, Gimmick은 **Event가 발생했을 때만** 내부 로직이 실행됩니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 런타임 흐름
        // ──────────────────────────────────────────────
        private static void AppendRuntimeFlow(StringBuilder sb)
        {
            sb.AppendLine("### 실제 동작 흐름 (초보자용)");
            sb.AppendLine();
            sb.AppendLine("아래는 런타임에 실제로 일어나는 흐름을 단순화한 설명입니다.");
            sb.AppendLine();
            sb.AppendLine("1) **초기화**: GimmickActor가 생성되면 `GimmickData`가 로드되고 `DefaultState`로 진입합니다.");
            sb.AppendLine("2) **OnEnter 실행**: 초기 상태의 `OnEnter` 이벤트가 실행됩니다.");
            sb.AppendLine("3) **프레임 루프** (매 프레임 반복):");
            sb.AppendLine("   - **Timer 검사**: 상태에 `Timer`가 설정되어 있으면 경과 시간을 확인하고, 간격마다 `OnTimer` 이벤트를 실행합니다.");
            sb.AppendLine("   - **OnFrame 실행**: 매 프레임 `OnFrame` 이벤트를 실행합니다.");
            sb.AppendLine("   - **Branch 검사**: 상태에 직접 정의된 Branch 조건을 위에서 아래로 검사합니다.");
            sb.AppendLine("   - **이동 처리**: `MovementType`이 설정되어 있으면 이동을 수행합니다.");
            sb.AppendLine("4) **외부 이벤트**: 트리거/콜리전 발생 시 `OnTriggerEnter`, `OnCollisionEnter` 등이 실행됩니다.");
            sb.AppendLine("5) **상태 전환**: Branch의 `Execute`가 지정되면 상태가 전환되고 `OnExit` → `OnEnter`가 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine("[매 프레임]");
            sb.AppendLine("  ├─ Timer 경과 확인 → OnTimer 이벤트 실행 (설정 시)");
            sb.AppendLine("  ├─ OnFrame 이벤트 실행");
            sb.AppendLine("  ├─ Global Branch 조건 검사");
            sb.AppendLine("  ├─ State Branch 조건 검사");
            sb.AppendLine("  └─ Movement 업데이트");
            sb.AppendLine("");
            sb.AppendLine("[외부 트리거 발생 시]");
            sb.AppendLine("  ├─ GlobalEvent 매칭 → GameEvent/Branch 실행");
            sb.AppendLine("  └─ State Event 매칭 → GameEvent/Branch 실행");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 전체 구조
        // ──────────────────────────────────────────────
        private static void AppendOverallStructure(StringBuilder sb)
        {
            sb.AppendLine("### 전체 구조");
            sb.AppendLine();
            sb.AppendLine("Gimmick XML 파일은 다음과 같은 구조를 가집니다:");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"기믹이름\" DefaultState=\"초기상태이름\">");
            sb.AppendLine();
            sb.AppendLine("    <!-- 1. GlobalEvent (선택): 상태와 무관하게 항상 반응하는 이벤트 -->");
            sb.AppendLine("    <GlobalEvent>");
            sb.AppendLine("        <Event Name=\"이벤트이름\"> ... </Event>");
            sb.AppendLine("    </GlobalEvent>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 2. State 노드들 (1개 이상 필수): 노드 이름이 곧 상태 이름 -->");
            sb.AppendLine("    <상태이름 Timer=\"간격\" MovementType=\"이동타입\" DirectionType=\"방향\">");
            sb.AppendLine("        <MovementInput 속성=\"값\"/>  <!-- 이동 입력 (MovementType 필요) -->");
            sb.AppendLine("        <Event Name=\"이벤트이름\"> ... </Event>");
            sb.AppendLine("        <Branch Condition=\"조건\" Execute=\"상태이름\"/>");
            sb.AppendLine("    </상태이름>");
            sb.AppendLine();
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("| 섹션 | 필수 | 설명 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| `<GimmickData>` | **필수** | 루트 노드. `Name`과 `DefaultState` 속성을 가짐 |");
            sb.AppendLine("| `<GlobalEvent>` | 선택 | 현재 상태와 무관하게 항상 실행되는 이벤트 모음 |");
            sb.AppendLine("| `<상태이름>` | **필수** (1개 이상) | 기믹 상태 노드. 노드 이름이 상태 이름이 됨 |");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // GimmickData 루트
        // ──────────────────────────────────────────────
        private static void AppendGimmickDataRoot(StringBuilder sb)
        {
            sb.AppendLine("### GimmickData (루트 노드)");
            sb.AppendLine();
            sb.AppendLine("`<GimmickData>`는 기믹 상태 머신의 루트입니다.");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| Name | string | 기믹 이름 (식별용) |");
            sb.AppendLine("| DefaultState | string | 시작 상태 이름. 반드시 하위 상태 노드 중 하나와 일치해야 함 |");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"Lever\" DefaultState=\"LeverOff\">");
            sb.AppendLine("    <!-- 상태 노드들 -->");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **주의**: `DefaultState`에 지정한 이름이 하위 상태 노드와 일치하지 않으면, 첫 번째 상태가 기본 상태가 됩니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // GlobalEvent
        // ──────────────────────────────────────────────
        private static void AppendGlobalEvent(StringBuilder sb)
        {
            sb.AppendLine("### GlobalEvent");
            sb.AppendLine();
            sb.AppendLine("`<GlobalEvent>` 안에 정의된 이벤트는 **현재 상태에 관계없이** 항상 실행됩니다.");
            sb.AppendLine("외부 기믹으로부터 신호를 수신하거나, 모든 상태에서 공통으로 처리할 로직에 적합합니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEvent>");
            sb.AppendLine("    <!-- SendGimmickEvent로 전송된 \"GimmickOn\" 이벤트에 반응 -->");
            sb.AppendLine("    <Event Name=\"GimmickOn\">");
            sb.AppendLine("        <Branch Execute=\"LeverOn\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 모든 상태에서 트리거 진입 시 공격 -->");
            sb.AppendLine("    <Event Name=\"OnTriggerEnter\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"DefaultAttack\" TargetType=\"Target\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</GlobalEvent>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **실행 순서**: GlobalEvent의 이벤트가 먼저 실행된 후, 현재 상태의 동일 이벤트가 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("> **Key 사용**: 같은 이벤트 이름에 다른 Key를 지정하여 구분할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEvent>");
            sb.AppendLine("    <Event Name=\"GimmickOn\" Key=\"MoveForward\">");
            sb.AppendLine("        <Branch Execute=\"MoveForward\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("    <Event Name=\"GimmickOn\" Key=\"MoveBackward\">");
            sb.AppendLine("        <Branch Execute=\"MoveBackward\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</GlobalEvent>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // State
        // ──────────────────────────────────────────────
        private static void AppendStateGuide(StringBuilder sb)
        {
            sb.AppendLine("### State (상태 노드)");
            sb.AppendLine();
            sb.AppendLine("루트 아래의 각 자식 노드(`<GlobalEvent>` 제외)는 **상태 노드**로 취급됩니다.");
            sb.AppendLine("노드 이름이 곧 상태 이름이 됩니다.");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | 기본값 | Description |");
            sb.AppendLine("| --- | --- | --- | --- |");
            sb.AppendLine("| Timer | float | 0 | 반복 타이머 간격 (초). 0이면 비활성. 설정 시 간격마다 `OnTimer` 이벤트 발생 |");
            sb.AppendLine("| MovementType | enum | None | 이동 타입. `None`, `FrameMove`, `Track` 등 |");
            sb.AppendLine("| DirectionType | enum | None | 방향 결정 방식. `None`, `Left`, `Right`, `Up`, `Down`, `Keep` 등 |");
            sb.AppendLine("| DirectionOffsetAngle | float | 0 | 방향 오프셋 각도 |");
            sb.AppendLine("| DirectionUpdateOnce | bool | false | true면 상태 진입 시에만 방향 갱신 |");
            sb.AppendLine("| FlipType | enum | False | 스프라이트 반전. `True`, `False`, `Direction`, `Target`, `Keep`, `CounterDirection` |");
            sb.AppendLine("| FlipTypeUpdateOnce | bool | false | true면 상태 진입 시에만 플립 갱신 |");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 이동하지 않는 대기 상태 -->");
            sb.AppendLine("<GimmickOff>");
            sb.AppendLine("    <Event Name=\"OnEnter\">");
            sb.AppendLine("        <GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"Off\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</GimmickOff>");
            sb.AppendLine();
            sb.AppendLine("<!-- 아래로 낙하하는 상태 -->");
            sb.AppendLine("<Fall MovementType=\"FrameMove\" DirectionType=\"Down\">");
            sb.AppendLine("    <MovementInput TargetSpeedRate=\"25\" StartSpeed=\"0\" AccSpeed=\"100\" MoveInputType=\"Direction\"/>");
            sb.AppendLine("    <Event Name=\"OnTriggerEnter\" Key=\"HitArea\"> ... </Event>");
            sb.AppendLine("</Fall>");
            sb.AppendLine();
            sb.AppendLine("<!-- 트랙을 따라 이동하는 상태 -->");
            sb.AppendLine("<MoveForward MovementType=\"Track\">");
            sb.AppendLine("    <MovementInput Speed=\"5\" StopOnPoint=\"True\"/>");
            sb.AppendLine("</MoveForward>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // Event
        // ──────────────────────────────────────────────
        private static void AppendEventGuide(StringBuilder sb)
        {
            sb.AppendLine("### Event (이벤트)");
            sb.AppendLine();
            sb.AppendLine("`<Event>`는 특정 상황이 발생했을 때 실행할 GameEvent와 Branch를 정의합니다.");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| Name | string | 이벤트 이름 (아래 표 참조) |");
            sb.AppendLine("| Key | string | (선택) 이벤트 키. 트리거 이름으로 필터링할 때 사용 |");
            sb.AppendLine();
            sb.AppendLine("#### 내장 이벤트 목록");
            sb.AppendLine();
            sb.AppendLine("| 이벤트 이름 | 발생 시점 | Key 사용 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| `OnEnter` | 상태에 진입했을 때 | - |");
            sb.AppendLine("| `OnExit` | 상태에서 나갈 때 | - |");
            sb.AppendLine("| `OnFrame` | 매 프레임 | - |");
            sb.AppendLine("| `OnTimer` | Timer 간격마다 반복 실행 | - |");
            sb.AppendLine("| `OnTriggerEnter` | 트리거에 다른 오브젝트가 진입했을 때 | 트리거 이름 |");
            sb.AppendLine("| `OnTriggerStay` | 트리거 안에 오브젝트가 있는 동안 | 트리거 이름 |");
            sb.AppendLine("| `OnTriggerExit` | 트리거에서 오브젝트가 나갔을 때 | 트리거 이름 |");
            sb.AppendLine("| `OnCollisionEnter` | 콜리전 충돌 시작 | - |");
            sb.AppendLine("| `OnCollisionStay` | 콜리전 충돌 중 | - |");
            sb.AppendLine("| `OnCollisionExit` | 콜리전 충돌 종료 | - |");
            sb.AppendLine("| `OnHit` | 기믹이 피격되었을 때 (isAttackable 필요) | - |");
            sb.AppendLine();
            sb.AppendLine("#### 커스텀 이벤트");
            sb.AppendLine();
            sb.AppendLine("위 내장 이벤트 외에 **임의의 이름**을 사용할 수 있습니다.");
            sb.AppendLine("다른 기믹에서 `SendGimmickEvent`로 전송한 이벤트를 `GlobalEvent` 또는 State Event에서 수신합니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 송신 측 -->");
            sb.AppendLine("<GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 수신 측 (GlobalEvent 내부) -->");
            sb.AppendLine("<Event Name=\"GimmickOn\">");
            sb.AppendLine("    <Branch Execute=\"ActiveState\"/>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### Event 내부 실행 순서");
            sb.AppendLine();
            sb.AppendLine("하나의 Event 안에 여러 요소가 있을 때 실행 순서:");
            sb.AppendLine();
            sb.AppendLine("1. **조건 분기 (If/ElseIf/Else)** → 매칭되는 블록의 GameEvent + Branch 실행");
            sb.AppendLine("2. **GameEvent** → 순서대로 즉시 실행");
            sb.AppendLine("3. **Branch** → 조건이 true인 첫 번째 Branch의 상태로 전환 요청 (조건 분기에서 Branch가 이미 성공했으면 건너뜀)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<Event Name=\"OnTriggerEnter\" Key=\"HitArea\">");
            sb.AppendLine("    <!-- 1. 조건 분기 -->");
            sb.AppendLine("    <If TargetCondition=\"IsActor\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"Damage3Attack\" TargetType=\"Target\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("    <Else>");
            sb.AppendLine("        <GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("    </Else>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 2. GameEvent (항상 실행) -->");
            sb.AppendLine("    <GameEvent Type=\"CreateEffect\" EffectKey=\"Impact\"/>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 3. Branch (조건 분기에서 Branch 성공하지 않은 경우만) -->");
            sb.AppendLine("    <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 조건 분기 (If / ElseIf / Else)
        // ──────────────────────────────────────────────
        private static void AppendConditionalBranch(StringBuilder sb)
        {
            sb.AppendLine("### 조건 분기 (If / ElseIf / Else)");
            sb.AppendLine();
            sb.AppendLine("Event 안에서 조건에 따라 다른 GameEvent/Branch를 실행할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("| 태그 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| `<If>` | 조건 분기의 시작. `Condition` 또는 `TargetCondition` 속성 사용 |");
            sb.AppendLine("| `<ElseIf>` | 앞선 조건이 false일 때 추가 조건 검사 |");
            sb.AppendLine("| `<Else>` | 모든 앞선 조건이 false일 때 실행 (조건 없음) |");
            sb.AppendLine();
            sb.AppendLine("| Attribute | 적용 대상 | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| Condition | 자기 자신 (기믹) | 기믹 액터의 조건 검사 |");
            sb.AppendLine("| TargetCondition | 충돌 대상 | 충돌/트리거 대상 액터의 조건 검사 |");
            sb.AppendLine();
            sb.AppendLine("#### 기본 사용법");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<Event Name=\"OnTriggerEnter\" Key=\"HitArea\">");
            sb.AppendLine("    <If TargetCondition=\"IsActor\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"DefaultAttack\" TargetType=\"Target\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("    <Else>");
            sb.AppendLine("        <GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("    </Else>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### If + ElseIf + Else 체인");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<Event Name=\"OnHit\">");
            sb.AppendLine("    <If Condition=\"HP<=0\">");
            sb.AppendLine("        <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("    <ElseIf Condition=\"HP<=50\">");
            sb.AppendLine("        <GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"Damaged\"/>");
            sb.AppendLine("    </ElseIf>");
            sb.AppendLine("    <Else>");
            sb.AppendLine("        <GameEvent Type=\"CreateEffect\" EffectKey=\"Spark\"/>");
            sb.AppendLine("    </Else>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("#### 규칙 및 주의사항");
            sb.AppendLine();
            sb.AppendLine("- `<If>`는 반드시 체인의 시작이어야 합니다. 단독 사용 가능.");
            sb.AppendLine("- `<ElseIf>`, `<Else>`는 반드시 `<If>` 뒤에 와야 합니다.");
            sb.AppendLine("- `<Else>` 뒤에는 `<ElseIf>`나 `<Else>`를 둘 수 없습니다.");
            sb.AppendLine("- 하나의 Event 안에 **독립적인 If 체인을 여러 개** 둘 수 있습니다.");
            sb.AppendLine("- 각 체인에서 **첫 번째로 조건이 true인 블록만** 실행됩니다.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 두 개의 독립적인 If 체인 -->");
            sb.AppendLine("<Event Name=\"OnTriggerEnter\">");
            sb.AppendLine("    <!-- 체인 1 -->");
            sb.AppendLine("    <If TargetCondition=\"IsActor\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"DefaultAttack\" TargetType=\"Target\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine();
            sb.AppendLine("    <!-- 체인 2 (체인 1과 독립적으로 평가) -->");
            sb.AppendLine("    <If TargetCondition=\"CheckControlType(Input)\">");
            sb.AppendLine("        <GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **잘못된 예시 (파싱 오류 발생)**:");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- ❌ ElseIf가 If 없이 등장 -->");
            sb.AppendLine("<Event Name=\"OnHit\">");
            sb.AppendLine("    <ElseIf Condition=\"HP<=0\">");
            sb.AppendLine("        <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("    </ElseIf>");
            sb.AppendLine("</Event>");
            sb.AppendLine();
            sb.AppendLine("<!-- ❌ Else 뒤에 ElseIf -->");
            sb.AppendLine("<Event Name=\"OnHit\">");
            sb.AppendLine("    <If Condition=\"HP<=50\">");
            sb.AppendLine("        <GameEvent Type=\"CreateEffect\" EffectKey=\"Spark\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("    <Else>");
            sb.AppendLine("        <GameEvent Type=\"CreateEffect\" EffectKey=\"Hit\"/>");
            sb.AppendLine("    </Else>");
            sb.AppendLine("    <ElseIf Condition=\"HP<=0\">");
            sb.AppendLine("        <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("    </ElseIf>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // MovementInput
        // ──────────────────────────────────────────────
        private static void AppendMovementInputGuide(StringBuilder sb)
        {
            sb.AppendLine("### MovementInput (이동 입력)");
            sb.AppendLine();
            sb.AppendLine("상태에 `MovementType`을 지정하면, `<MovementInput>`으로 이동 파라미터를 설정합니다.");
            sb.AppendLine("MovementType에 따라 사용 가능한 속성이 달라집니다.");
            sb.AppendLine();
            sb.AppendLine("> **주의**: `MovementType`이 `None`인 상태에서는 `<MovementInput>`을 무시합니다. 반드시 `MovementType`을 먼저 지정하세요.");
            sb.AppendLine();

            // FrameMove
            sb.AppendLine("#### FrameMove");
            sb.AppendLine();
            sb.AppendLine("물리 기반이 아닌 프레임 단위 이동입니다. 낙하, 돌진 등에 사용합니다.");
            sb.AppendLine();

            var frameFields = GetMovementInputFields(typeof(FrameMovementInput));
            AppendAttributeTable(sb, frameFields);
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<Fall MovementType=\"FrameMove\" DirectionType=\"Down\">");
            sb.AppendLine("    <MovementInput TargetSpeedRate=\"25\" StartSpeed=\"0\" AccSpeed=\"100\" MoveInputType=\"Direction\"/>");
            sb.AppendLine("</Fall>");
            sb.AppendLine("```");
            sb.AppendLine();

            // Track
            sb.AppendLine("#### Track");
            sb.AppendLine();
            sb.AppendLine("미리 설정된 트랙(경로)을 따라 이동합니다. 이동 플랫폼에 주로 사용합니다.");
            sb.AppendLine();

            var trackFields = GetMovementInputFields(typeof(TrackMovementInput));
            AppendAttributeTable(sb, trackFields);
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<MoveForward MovementType=\"Track\">");
            sb.AppendLine("    <MovementInput Speed=\"5\" StopOnPoint=\"True\"/>");
            sb.AppendLine("</MoveForward>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> `Speed`가 양수면 순방향, 음수면 역방향으로 이동합니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // Branch
        // ──────────────────────────────────────────────
        private static void AppendBranchGuide(StringBuilder sb)
        {
            sb.AppendLine("### Branch (상태 전환)");
            sb.AppendLine();
            sb.AppendLine("`<Branch>`는 상태 전환을 요청합니다. 조건부 또는 무조건 전환 모두 가능합니다.");
            sb.AppendLine();
            sb.AppendLine("| Attribute | Type | Description |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| Execute | string | 전환할 상태 이름 |");
            sb.AppendLine("| Condition | string | (선택) 조건 표현식. 생략하면 무조건 전환 |");
            sb.AppendLine();
            sb.AppendLine("#### Branch가 사용 가능한 위치");
            sb.AppendLine();
            sb.AppendLine("| 위치 | 설명 |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine("| State 노드 직접 자식 | 매 프레임 상태 전환 조건 검사 (Action의 Branch와 유사) |");
            sb.AppendLine("| Event 내부 | 이벤트 발생 시 상태 전환 |");
            sb.AppendLine("| If/ElseIf/Else 내부 | 조건 분기 블록 안에서 상태 전환 |");
            sb.AppendLine("| GlobalEvent 내부 | 루트 레벨 글로벌 Branch (항상 검사) |");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 무조건 전환 -->");
            sb.AppendLine("<Branch Execute=\"NextState\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 조건부 전환 -->");
            sb.AppendLine("<Branch Condition=\"HP<=0\" Execute=\"Destroy\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **상태 전환 규칙**: `Execute`에 지정한 상태 이름이 현재 XML에 정의되어 있어야 합니다.");
            sb.AppendLine("> 존재하지 않는 상태 이름을 지정하면 전환이 무시됩니다.");
            sb.AppendLine();
            sb.AppendLine("> **동일 상태 전환**: 같은 상태로 Branch를 실행하면 상태가 유지되며 `OnExit`/`OnEnter`가 호출되지 **않습니다**.");
            sb.AppendLine("> _stateElapsedTime과 Timer도 리셋되지 않습니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 기믹 전용 GameEvent
        // ──────────────────────────────────────────────
        private static void AppendGimmickSpecificGameEvents(StringBuilder sb)
        {
            sb.AppendLine("### 기믹에서 자주 사용하는 GameEvent");
            sb.AppendLine();
            sb.AppendLine("아래는 기믹에서 특히 자주 쓰이는 GameEvent입니다. 전체 목록은 GameEvent 가이드를 참고하세요.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<!-- 기믹 애니메이션 변경 -->");
            sb.AppendLine("<GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"On\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 트리거 활성/비활성 -->");
            sb.AppendLine("<GameEvent Type=\"SetActiveTrigger\" Active=\"False\"/>");
            sb.AppendLine("<GameEvent Type=\"SetActiveTrigger\" Key=\"HitArea\" Active=\"True\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 기믹 오브젝트 활성/비활성 -->");
            sb.AppendLine("<GameEvent Type=\"SetActive\" Active=\"False\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 다른 연결 기믹에 이벤트 전송 -->");
            sb.AppendLine("<GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine("<GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\" Key=\"MoveForward\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 이펙트 생성 -->");
            sb.AppendLine("<GameEvent Type=\"CreateEffect\" EffectKey=\"FallingDust\" Offset=\"(0,1,0)\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 대상 공격 -->");
            sb.AppendLine("<GameEvent Type=\"AttackTarget\" SkillName=\"Damage3Attack\" TargetType=\"Target\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 카메라 연출 -->");
            sb.AppendLine("<GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("<GameEvent Type=\"CameraZoomPunch\" InDuration=\"0.01\" OutDuration=\"0.2\" Strength=\"0.01\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 타임 스톱 -->");
            sb.AppendLine("<GameEvent Type=\"TimeStop\" TimeScale=\"0.3\" Duration=\"0.1\" ResumeDuration=\"0.5\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 리스폰 -->");
            sb.AppendLine("<GameEvent Type=\"Respawn\" TargetType=\"Target\"/>");
            sb.AppendLine();
            sb.AppendLine("<!-- 캐릭터 소환 -->");
            sb.AppendLine("<GameEvent Type=\"SpawnCharacter\" CharacterKey=\"ImpSlave\"/>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 연결 기믹 (SendGimmickEvent)
        // ──────────────────────────────────────────────
        private static void AppendLinkedGimmickGuide(StringBuilder sb)
        {
            sb.AppendLine("### 기믹 간 연동 (SendGimmickEvent)");
            sb.AppendLine();
            sb.AppendLine("기믹끼리 이벤트를 주고받아 연동할 수 있습니다.");
            sb.AppendLine();
            sb.AppendLine("**설정 방법:**");
            sb.AppendLine();
            sb.AppendLine("1. **송신 기믹**: `SendGimmickEvent`로 이벤트를 전송합니다.");
            sb.AppendLine("2. **수신 기믹**: `GlobalEvent` 또는 State Event에서 해당 이벤트 이름으로 수신합니다.");
            sb.AppendLine("3. **Unity 에디터**: GimmickActor의 `_linkedGimmickActors` 리스트에 수신 대상을 등록합니다.");
            sb.AppendLine();
            sb.AppendLine("#### 예시: 레버 → 문 열기");
            sb.AppendLine();
            sb.AppendLine("**레버 (송신):**");
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"Lever\" DefaultState=\"LeverOff\">");
            sb.AppendLine("    <LeverOff>");
            sb.AppendLine("        <Event Name=\"OnHit\">");
            sb.AppendLine("            <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine("            <Branch Execute=\"LeverOn\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </LeverOff>");
            sb.AppendLine("    <LeverOn>");
            sb.AppendLine("        <Event Name=\"OnEnter\">");
            sb.AppendLine("            <GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"On\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </LeverOn>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("**문 (수신):**");
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"Door\" DefaultState=\"Closed\">");
            sb.AppendLine("    <GlobalEvent>");
            sb.AppendLine("        <Event Name=\"GimmickOn\">");
            sb.AppendLine("            <Branch Execute=\"Open\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </GlobalEvent>");
            sb.AppendLine("    <Closed> ... </Closed>");
            sb.AppendLine("    <Open> ... </Open>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> **Key를 이용한 구분**: 같은 이벤트 이름에 Key를 지정하면 수신 측에서 Key별로 다른 처리가 가능합니다.");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 자주 쓰는 패턴
        // ──────────────────────────────────────────────
        private static void AppendCommonPatterns(StringBuilder sb)
        {
            sb.AppendLine("### 자주 쓰는 패턴");
            sb.AppendLine();

            // 패턴 1
            sb.AppendLine("#### 1) 트리거 진입 시 이벤트 발사 → 상태 전환");
            sb.AppendLine("```xml");
            sb.AppendLine("<Wait>");
            sb.AppendLine("    <Event Name=\"OnTriggerEnter\" Key=\"DetectArea\">");
            sb.AppendLine("        <GameEvent Type=\"CreateEffect\" EffectKey=\"Warning\"/>");
            sb.AppendLine("        <Branch Execute=\"Active\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</Wait>");
            sb.AppendLine("```");
            sb.AppendLine();

            // 패턴 2
            sb.AppendLine("#### 2) 타이머로 일정 시간 후 전환");
            sb.AppendLine("```xml");
            sb.AppendLine("<FallReady Timer=\"1\">");
            sb.AppendLine("    <Event Name=\"OnTimer\">");
            sb.AppendLine("        <Branch Execute=\"Fall\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</FallReady>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("> Timer는 **반복**입니다. 1회만 실행하려면 OnTimer 안에서 반드시 다른 상태로 전환하세요.");
            sb.AppendLine();

            // 패턴 3
            sb.AppendLine("#### 3) On/Off 토글 (레버)");
            sb.AppendLine("```xml");
            sb.AppendLine("<LeverOff>");
            sb.AppendLine("    <Event Name=\"OnHit\">");
            sb.AppendLine("        <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine("        <Branch Execute=\"LeverOn\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</LeverOff>");
            sb.AppendLine("<LeverOn>");
            sb.AppendLine("    <Event Name=\"OnHit\">");
            sb.AppendLine("        <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOff\"/>");
            sb.AppendLine("        <Branch Execute=\"LeverOff\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</LeverOn>");
            sb.AppendLine("```");
            sb.AppendLine();

            // 패턴 4
            sb.AppendLine("#### 4) 밟으면 신호 전송 (버튼)");
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEvent>");
            sb.AppendLine("    <Event Name=\"OnTriggerEnter\">");
            sb.AppendLine("        <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("    <Event Name=\"OnTriggerExit\">");
            sb.AppendLine("        <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOff\"/>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</GlobalEvent>");
            sb.AppendLine("```");
            sb.AppendLine();

            // 패턴 5
            sb.AppendLine("#### 5) 접촉 시 대상에 따라 분기 처리");
            sb.AppendLine("```xml");
            sb.AppendLine("<Event Name=\"OnTriggerEnter\" Key=\"HitArea\">");
            sb.AppendLine("    <If TargetCondition=\"IsActor\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"Damage3Attack\" TargetType=\"Target\"/>");
            sb.AppendLine("        <GameEvent Type=\"TimeStop\" TimeScale=\"0.3\" Duration=\"0.1\" ResumeDuration=\"0.5\"/>");
            sb.AppendLine("    </If>");
            sb.AppendLine("    <Else>");
            sb.AppendLine("        <GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("    </Else>");
            sb.AppendLine("    <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("</Event>");
            sb.AppendLine("```");
            sb.AppendLine();

            // 패턴 6
            sb.AppendLine("#### 6) 플레이어 전용 트랩 (접촉 시 데미지 + 리스폰)");
            sb.AppendLine("```xml");
            sb.AppendLine("<GlobalEvent>");
            sb.AppendLine("    <Event Name=\"OnTriggerEnter\">");
            sb.AppendLine("        <GameEvent Type=\"AttackTarget\" SkillName=\"DefaultAttack\" TargetType=\"Target\"/>");
            sb.AppendLine("        <If TargetCondition=\"CheckControlType(Input)\">");
            sb.AppendLine("            <GameEvent Type=\"TimeStop\" TimeScale=\"0.1\" Duration=\"0.7\"/>");
            sb.AppendLine("            <GameEvent Type=\"Respawn\" TargetType=\"Target\"/>");
            sb.AppendLine("            <GameEvent Type=\"CameraZoomPunch\" InDuration=\"0.01\" OutDuration=\"0.2\" Strength=\"0.01\"/>");
            sb.AppendLine("        </If>");
            sb.AppendLine("    </Event>");
            sb.AppendLine("</GlobalEvent>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 트러블슈팅
        // ──────────────────────────────────────────────
        private static void AppendTroubleshooting(StringBuilder sb)
        {
            sb.AppendLine("### 트러블슈팅");
            sb.AppendLine();
            sb.AppendLine("| 증상 | 원인 | 해결 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| 기믹이 아무 반응 없음 | GimmickActor에 GimmickData가 연결되지 않음 | Inspector에서 `_gimmickData` 필드에 .asset 파일을 드래그 |");
            sb.AppendLine("| XML 저장해도 갱신 안 됨 | GimmickData의 `_sourceXmlFile`이 비어있음 | Inspector에서 XML TextAsset을 연결하거나, \"XML에서 갱신\" 버튼 클릭 |");
            sb.AppendLine("| OnTriggerEnter가 발동 안 됨 | 트리거 콜라이더 미설정 또는 Key 불일치 | GimmickActor의 `_triggers` 리스트에 TriggerComponent가 있는지 확인. Event의 Key와 트리거의 Key가 일치하는지 확인 |");
            sb.AppendLine("| OnHit가 발동 안 됨 | `_isAttackable`이 false | GimmickActor Inspector에서 `_isAttackable`을 체크 |");
            sb.AppendLine("| SendGimmickEvent가 도달 안 됨 | 수신 기믹이 연결되지 않음 | 송신 GimmickActor의 `_linkedGimmickActors`에 수신 대상을 추가 |");
            sb.AppendLine("| 상태 전환 시 OnEnter가 호출 안 됨 | 같은 상태로 전환함 | 동일 상태 전환 시 OnExit/OnEnter가 호출되지 않음. 다른 상태 이름을 사용하세요 |");
            sb.AppendLine("| Timer가 한 번만 발동함 | Timer 주기보다 먼저 상태 전환됨 | Timer 값과 전환 타이밍을 확인 |");
            sb.AppendLine("| DefaultState가 무시됨 | 이름 불일치 | `DefaultState` 값이 하위 상태 노드의 이름과 정확히 일치하는지 확인 (대소문자 구분) |");
            sb.AppendLine("| ElseIf/Else 파싱 오류 | If 없이 사용함 | ElseIf/Else는 반드시 If 바로 뒤에 위치해야 함 |");
            sb.AppendLine("| MovementInput이 무시됨 | MovementType이 None임 | 상태 노드에 `MovementType` 속성을 먼저 지정 |");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // 완성 예제
        // ──────────────────────────────────────────────
        private static void AppendCompleteExamples(StringBuilder sb)
        {
            sb.AppendLine("### 완성 예제");
            sb.AppendLine();

            // 예제 1: 레버
            sb.AppendLine("#### 예제 1: 레버 (On/Off 토글 + 연결 기믹 제어)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"Lever\" DefaultState=\"LeverOff\">");
            sb.AppendLine("    <GlobalEvent>");
            sb.AppendLine("        <Event Name=\"GimmickOn\">");
            sb.AppendLine("            <Branch Execute=\"LeverOn\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("        <Event Name=\"GimmickOff\">");
            sb.AppendLine("            <Branch Execute=\"LeverOff\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </GlobalEvent>");
            sb.AppendLine();
            sb.AppendLine("    <LeverOff>");
            sb.AppendLine("        <Event Name=\"OnEnter\">");
            sb.AppendLine("            <GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"Off\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("        <Event Name=\"OnHit\">");
            sb.AppendLine("            <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOn\"/>");
            sb.AppendLine("            <Branch Execute=\"LeverOn\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </LeverOff>");
            sb.AppendLine();
            sb.AppendLine("    <LeverOn>");
            sb.AppendLine("        <Event Name=\"OnEnter\">");
            sb.AppendLine("            <GameEvent Type=\"ChangeGimmickAnimation\" AnimationName=\"On\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("        <Event Name=\"OnHit\">");
            sb.AppendLine("            <GameEvent Type=\"SendGimmickEvent\" Event=\"GimmickOff\"/>");
            sb.AppendLine("            <Branch Execute=\"LeverOff\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </LeverOn>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("**동작 흐름:**");
            sb.AppendLine("```");
            sb.AppendLine("시작 → LeverOff (Off 애니메이션)");
            sb.AppendLine("  └─ 피격 → LeverOn (On 애니메이션) + 연결 기믹에 GimmickOn 전송");
            sb.AppendLine("          └─ 피격 → LeverOff + 연결 기믹에 GimmickOff 전송");
            sb.AppendLine("```");
            sb.AppendLine();

            // 예제 2: 낙하 가시
            sb.AppendLine("#### 예제 2: 낙하 가시 (감지 → 대기 → 낙하 → 파괴)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"FallingThorn\" DefaultState=\"GimmickOff\">");
            sb.AppendLine();
            sb.AppendLine("    <GimmickOff>");
            sb.AppendLine("        <Event Name=\"OnTriggerEnter\" Key=\"FallArea\">");
            sb.AppendLine("            <GameEvent Type=\"CreateEffect\" EffectKey=\"FallingDust\" Offset=\"(0,1,0)\"/>");
            sb.AppendLine("            <GameEvent Type=\"SetActiveTrigger\" Active=\"False\"/>");
            sb.AppendLine("            <Branch Execute=\"FallReady\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </GimmickOff>");
            sb.AppendLine();
            sb.AppendLine("    <FallReady Timer=\"1\">");
            sb.AppendLine("        <Event Name=\"OnTimer\">");
            sb.AppendLine("            <Branch Execute=\"Fall\"/>");
            sb.AppendLine("            <GameEvent Type=\"SetActiveTrigger\" Key=\"HitArea\" Active=\"True\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </FallReady>");
            sb.AppendLine();
            sb.AppendLine("    <Fall MovementType=\"FrameMove\" DirectionType=\"Down\">");
            sb.AppendLine("        <MovementInput TargetSpeedRate=\"25\" StartSpeed=\"0\" AccSpeed=\"100\" MoveInputType=\"Direction\"/>");
            sb.AppendLine();
            sb.AppendLine("        <Event Name=\"OnTriggerEnter\" Key=\"HitArea\">");
            sb.AppendLine("            <GameEvent Type=\"CreateEffect\" EffectKey=\"FallingImpact\" Offset=\"(0,-2,0)\"/>");
            sb.AppendLine();
            sb.AppendLine("            <If TargetCondition=\"IsActor\">");
            sb.AppendLine("                <GameEvent Type=\"AttackTarget\" SkillName=\"Damage3Attack\" TargetType=\"Target\"/>");
            sb.AppendLine("                <GameEvent Type=\"TimeStop\" TimeScale=\"0.3\" Duration=\"0.1\" ResumeDuration=\"0.5\"/>");
            sb.AppendLine("                <GameEvent Type=\"SetActive\" Active=\"False\"/>");
            sb.AppendLine("            </If>");
            sb.AppendLine("            <Else>");
            sb.AppendLine("                <GameEvent Type=\"CameraShake\" ImpulseName=\"DefaultSlash\" DirectionGetType=\"Target\"/>");
            sb.AppendLine("                <GameEvent Type=\"CameraZoomPunch\" InDuration=\"0.01\" OutDuration=\"0.2\" Strength=\"0.01\"/>");
            sb.AppendLine("            </Else>");
            sb.AppendLine();
            sb.AppendLine("            <Branch Execute=\"Destroy\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </Fall>");
            sb.AppendLine();
            sb.AppendLine("    <Destroy MovementType=\"None\" Timer=\"1\">");
            sb.AppendLine("        <Event Name=\"OnTimer\">");
            sb.AppendLine("            <!-- 타이머 후 처리 (제거, 리셋 등) -->");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </Destroy>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("**동작 흐름:**");
            sb.AppendLine("```");
            sb.AppendLine("시작 → GimmickOff (대기)");
            sb.AppendLine("  └─ FallArea 트리거 진입 → FallReady (1초 대기, 먼지 이펙트)");
            sb.AppendLine("      └─ 1초 후 → Fall (아래로 가속 낙하)");
            sb.AppendLine("          └─ HitArea 트리거 충돌");
            sb.AppendLine("              ├─ 액터 → 공격 + 타임스톱 + 비활성화");
            sb.AppendLine("              └─ 비액터(지형) → 카메라 쉐이크 + 줌 펀치");
            sb.AppendLine("              └─ Destroy (1초 후 정리)");
            sb.AppendLine("```");
            sb.AppendLine();

            // 예제 3: 이동 플랫폼
            sb.AppendLine("#### 예제 3: 이동 플랫폼 (신호로 이동 방향 제어)");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"MovingPlatform\" DefaultState=\"GimmickOff\">");
            sb.AppendLine("    <GlobalEvent>");
            sb.AppendLine("        <Event Name=\"GimmickOn\" Key=\"MoveForward\">");
            sb.AppendLine("            <Branch Execute=\"MoveForward\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("        <Event Name=\"GimmickOn\" Key=\"MoveBackward\">");
            sb.AppendLine("            <Branch Execute=\"MoveBackward\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("        <Event Name=\"GimmickOff\">");
            sb.AppendLine("            <Branch Execute=\"GimmickOff\"/>");
            sb.AppendLine("        </Event>");
            sb.AppendLine("    </GlobalEvent>");
            sb.AppendLine();
            sb.AppendLine("    <MoveForward MovementType=\"Track\">");
            sb.AppendLine("        <MovementInput Speed=\"5\" StopOnPoint=\"True\"/>");
            sb.AppendLine("    </MoveForward>");
            sb.AppendLine();
            sb.AppendLine("    <MoveBackward MovementType=\"Track\">");
            sb.AppendLine("        <MovementInput Speed=\"-5\" StopOnPoint=\"True\"/>");
            sb.AppendLine("    </MoveBackward>");
            sb.AppendLine();
            sb.AppendLine("    <GimmickOff>");
            sb.AppendLine("    </GimmickOff>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("**동작 흐름:**");
            sb.AppendLine("```");
            sb.AppendLine("시작 → GimmickOff (정지)");
            sb.AppendLine("  ├─ GimmickOn(MoveForward) 수신 → MoveForward (트랙 순방향 이동)");
            sb.AppendLine("  ├─ GimmickOn(MoveBackward) 수신 → MoveBackward (트랙 역방향 이동)");
            sb.AppendLine("  └─ GimmickOff 수신 → GimmickOff (정지)");
            sb.AppendLine("```");
            sb.AppendLine();

            // 예제 4: 최소 기믹
            sb.AppendLine("#### 예제 4: 최소 기믹 (빈 기믹 템플릿)");
            sb.AppendLine();
            sb.AppendLine("아무 동작 없이 상태만 가지는 최소 구조입니다. 새 기믹을 만들 때 이 템플릿부터 시작하세요.");
            sb.AppendLine();
            sb.AppendLine("```xml");
            sb.AppendLine("<GimmickData Name=\"MyGimmick\" DefaultState=\"Idle\">");
            sb.AppendLine("    <Idle>");
            sb.AppendLine("    </Idle>");
            sb.AppendLine("</GimmickData>");
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // ──────────────────────────────────────────────
        // Helpers
        // ──────────────────────────────────────────────
        private static List<FieldDoc> GetMovementInputFields(Type movementInputType)
        {
            List<System.Reflection.FieldInfo> fields = GuideMdUtils.GetDocumentableFields(movementInputType, includeBaseFields: true);
            var docs = new List<FieldDoc>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
            {
                System.Reflection.FieldInfo field = fields[i];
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
}
