using System.Collections.Generic;
using UnityEngine;
using GameFramework;
using Unity.Mathematics;
using Unity.VisualScripting;

namespace GameFramework
{
    public enum AttackResultType
    {
        None,
        Blocked,
        Parried,
        Success,
    }

    public enum AttackLevel
    {
        None = 0,
        Light,
        Medium,
        Heavy,
    }

    public class AttackRequest
    {
        public AttackLevel _attackLevel = AttackLevel.Light;
        public SkillInfo _skillInfo;
        public ActorBase _executor;
        public Vector2 _range;
        public Vector3 _offset;
        public Vector3 _direction;
        public Vector3 _attackPosition;
        public Vector3 _worldCenter;
        public float _duration;
        public float _elapsedTime;
        public bool _isFinished;
        public bool _hitTerrain;
        public bool _applyBounce;
        public bool _hasBounced;
        public bool _flip;
        public bool _isAttackCatch;
        public bool _applySkillOnCatch;
        public Vector3 _catchOffset;
        public float _rotationDeg;
        public readonly HashSet<ActorID> _processedTargetIds = new HashSet<ActorID>();

        public void Initialize(SkillInfo skillInfo, ActorBase executor, Vector2 range, Vector3 offset, Vector3 direction, float duration, bool hitTerrain, bool flip, bool applyBounce = false)
        {
            _skillInfo = skillInfo;
            _executor = executor;
            _range = range;
            _offset = offset;
            _direction = direction;
            _attackPosition = Vector3.zero;
            _worldCenter = Vector3.zero;
            _duration = duration;
            _elapsedTime = 0f;
            _isFinished = false;
            _hitTerrain = hitTerrain;
            _applyBounce = applyBounce;
            _flip = flip;
            _hasBounced = false;
            _isAttackCatch = false;
            _applySkillOnCatch = false;
            _catchOffset = Vector3.zero;
            _rotationDeg = 0f;
            _processedTargetIds.Clear();
        }
    }

    public class DefenceRequest
    {
        public AttackLevel _defenceLevel = AttackLevel.Light;
        public Vector2 _range;
        public Vector3 _offset;
        public Vector3 _worldCenter;
        public Vector3 _defencePosition;
        public Vector2 _direction;
        public float _defenceAngle;
        public float _parryDuration;
        public float _duration;
        public float _elapsedTime;
        public bool _isFinished;
        public float _rotationDeg;

        public void Initialize(AttackLevel defenceLevel, Vector2 range, Vector3 offset, float defenceAngle, float duration, float parryDuration)
        {
            _defenceLevel = defenceLevel;
            _range = range;
            _offset = offset;
            _defenceAngle = defenceAngle;
            _parryDuration = Mathf.Max(0f, duration > 0f ? Mathf.Min(parryDuration, duration) : parryDuration);
            _worldCenter = Vector3.zero;
            _defencePosition = Vector3.zero;
            _direction = Vector2.zero;
            _duration = duration;
            _elapsedTime = 0f;
            _isFinished = false;
            _rotationDeg = 0f;
        }
    }

    public enum DefenceResultType
    {
        None,
        Blocked,
        Parried,
    }

    public enum DefenceType
    {
        None,
        Defence,
        Parry,
    }

    public class AttackActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Attack;
        
        public AttackResultType _lastAttackResult{get; private set;} = AttackResultType.None;
        public bool _lastCriticalHit { get; private set; } = false;
        public AttackLevel _defenceAttackLevel{get; set;} = AttackLevel.None;

        private const float kDefenceHalfAngle = 75f;
        private static readonly float kDefenceHalfAngleCos = Mathf.Cos(kDefenceHalfAngle * 0.5f * Mathf.Deg2Rad);
        private const float kBlockedBounceForce = 2.5f;
        private const float kParryBounceForce = 5f;

        private SimplePool<AttackRequest> _attackRequestPool;
        private List<AttackRequest> _activeRequests = new List<AttackRequest>();
        private List<AttackRequest> _finishedRequests = new List<AttackRequest>();
        private AttackResultType _currentAttackResult = AttackResultType.None;
        private bool _currentCriticalHit = false;

        private SimplePool<DefenceRequest> _defenceRequestPool;
        private List<DefenceRequest> _activeDefenceRequests = new List<DefenceRequest>();
        private List<DefenceRequest> _finishedDefenceRequests = new List<DefenceRequest>();

        public override void OnComponentAdded()
        {
            base.OnComponentAdded();
            _attackRequestPool = new SimplePool<AttackRequest>(() => new AttackRequest());
            _defenceRequestPool = new SimplePool<DefenceRequest>(() => new DefenceRequest());
        }

        public override void OnActorCreated()
        {
            base.OnActorCreated();

            ClearAllAttackRequests();
            ClearAllDefenceRequests();
            _lastAttackResult = AttackResultType.None;
            _currentAttackResult = AttackResultType.None;
            _lastCriticalHit = false;
            _currentCriticalHit = false;
        }

        public override void OnPreUpdateFrame(float deltaTime)
        {
            base.OnPreUpdateFrame(deltaTime);

            _lastAttackResult = _currentAttackResult;
            _currentAttackResult = AttackResultType.None;
            _lastCriticalHit = _currentCriticalHit;
            _currentCriticalHit = false;
        }

        public void MarkCriticalHit()
        {
            _currentCriticalHit = true;
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            base.OnUpdateFrame(deltaTime);

            // 매 프레임 request의 월드 좌표/방향을 갱신
            UpdateRequestWorldCenters();

#if UNITY_EDITOR
            // Defence 영역 기즈모 표시
            foreach (var defReq in _activeDefenceRequests)
            {
                if (defReq._isFinished)
                    continue;

                GizmoHelper.Instance.DrawRectangle(defReq._worldCenter, defReq._range, Color.cyan, defReq._rotationDeg, 0f);
            }
#endif

            // Defence 요청 업데이트 (duration 기반 타이머)
            foreach (var defReq in _activeDefenceRequests)
            {
                if (defReq._isFinished)
                    continue;

                if (defReq._duration > 0f)
                {
                    defReq._elapsedTime += deltaTime;
                    if (defReq._elapsedTime >= defReq._duration)
                    {
                        defReq._isFinished = true;
                        _finishedDefenceRequests.Add(defReq);
                    }
                }
            }

            // Defence 종료 요청 정리 (duration 만료된 것들만)
            foreach (var defReq in _finishedDefenceRequests)
            {
                _activeDefenceRequests.Remove(defReq);
                _defenceRequestPool.Return(defReq);
            }
            _finishedDefenceRequests.Clear();

            if (ShouldClearActionEndedAttackRequests())
            {
                ClearAllAttackRequests();
                return;
            }

            foreach (var request in _activeRequests)
            {
                ProcessAttack(request, deltaTime);
            }

            // 종료된 공격 요청 정리
            foreach (var request in _finishedRequests)
            {
                _activeRequests.Remove(request);
                _attackRequestPool.Return(request);
            }
            _finishedRequests.Clear();
        }

        public override void OnAfterUpdateFrame(float deltaTime)
        {
            base.OnAfterUpdateFrame(deltaTime);
        }

        public void OnActionChanged()
        {
            ClearAllAttackRequests();
            ClearAllDefenceRequests();
        }

        public void ClearAllAttackRequests()
        {
            foreach (var request in _activeRequests)
            {
                _attackRequestPool.Return(request);
            }
            _activeRequests.Clear();
            _finishedRequests.Clear();
        }

        public void ClearAllDefenceRequests()
        {
            foreach (var request in _activeDefenceRequests)
            {
                _defenceRequestPool.Return(request);
            }
            _activeDefenceRequests.Clear();
            _finishedDefenceRequests.Clear();
        }

        private bool ShouldClearActionEndedAttackRequests()
        {
            if (_activeRequests.Count == 0)
                return false;

            if (_ownerActor._actorType != ActorType.Character)
                return false;

            CharacterActorComponent characterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterActorComponent == null)
                return false;

            return characterActorComponent._isActionEndRaw || characterActorComponent._hasPendingActionChange;
        }

        private void UpdateRequestWorldCenters()
        {
            Vector3 position = _ownerActor._transform.position;
            Vector2 direction = _ownerActor._direction;
            Quaternion rotation = _ownerActor._transform.rotation;
            float rotationDeg = _ownerActor._transform.eulerAngles.z;

            bool flipState = false;
            if(_ownerActor._actorType == ActorType.Character)
            {
                CharacterActorComponent charComp = _ownerActor.GetActorComponent<CharacterActorComponent>();
                if(charComp != null)
                    flipState = charComp._flipState;
            }

            foreach (var req in _activeRequests)
            {
                Vector3 localOffset = new Vector3(flipState ? -req._offset.x : req._offset.x, req._offset.y, 0f);
                req._worldCenter = position + rotation * localOffset;
                req._attackPosition = position;
                req._direction = direction;
                req._rotationDeg = rotationDeg;
            }

            foreach (var req in _activeDefenceRequests)
            {
                if (req._isFinished) continue;
                Vector3 localOffset = new Vector3(flipState ? -req._offset.x : req._offset.x, req._offset.y, 0f);
                req._worldCenter = position + rotation * localOffset;
                req._defencePosition = position;
                req._direction = direction;
                req._rotationDeg = rotationDeg;
            }
        }

        public void RequestDefence(AttackLevel defenceLevel, Vector2 range, Vector3 offset, float defenceAngle = 0f, float duration = 0f, float parryDuration = 0f)
        {
            DefenceRequest request = _defenceRequestPool.Get();
            request.Initialize(defenceLevel, range, offset, defenceAngle, duration, parryDuration);

            // 월드 좌표 및 방향 사전 계산
            CharacterActorComponent charComp = _ownerActor.GetActorComponent<CharacterActorComponent>();
            bool flipState = charComp != null && charComp._flipState;
            Vector3 localOffset = new Vector3(flipState ? -offset.x : offset.x, offset.y, 0f);
            request._worldCenter = _ownerActor._transform.position + _ownerActor._transform.rotation * localOffset;
            request._defencePosition = _ownerActor._transform.position;
            request._direction = _ownerActor._direction;
            request._rotationDeg = _ownerActor._transform.eulerAngles.z;

            _activeDefenceRequests.Add(request);
        }

        public void RequestAttack(SkillInfo skillInfo, Vector2 range, Vector3 offset, Vector3 direction, float duration = 0f, bool flip = false, bool hitTerrain = false, bool applyBounce = false)
        {
            if (skillInfo == null)
                return;

            AttackRequest request = _attackRequestPool.Get();
            request.Initialize(skillInfo, _ownerActor, range, offset, direction, duration, hitTerrain, flip, applyBounce);

            // 월드 좌표 사전 계산
            CharacterActorComponent charComp = _ownerActor.GetActorComponent<CharacterActorComponent>();
            bool flipState = charComp != null && charComp._flipState;
            Vector3 localOffset = new Vector3(flipState ? -offset.x : offset.x, offset.y, 0f);
            request._worldCenter = _ownerActor._transform.position + _ownerActor._transform.rotation * localOffset;
            request._attackPosition = _ownerActor._transform.position;
            request._rotationDeg = _ownerActor._transform.eulerAngles.z;
            // 즉시 1회 실행 (duration이 0이어도 최소 1회는 실행)

            if (duration > 0f)
            {
                _activeRequests.Add(request);
                ProcessAttackLogic(request);
                if (request._isFinished == false && request._elapsedTime == 0f)
                    request._elapsedTime = Mathf.Epsilon;
            }
            else
            {
                ProcessAttackLogic(request);
                _attackRequestPool.Return(request);
            }
        }

        private void ProcessAttack(AttackRequest request, float deltaTime)
        {
            if (request._isFinished)
                return;

            // 지속 시간 동안 매 프레임 공격 판정 (필요에 따라 간격 조절 가능)
            ProcessAttackLogic(request);
            request._elapsedTime += deltaTime;

            if (request._isFinished)
                return;

            if (request._elapsedTime >= request._duration)
            {
                request._isFinished = true;
                _finishedRequests.Add(request);
            }
        }

        public void ProcessAttackTarget(SkillInfo skillInfo, Vector2 offset, Vector2 range, AttackLevel attackLevel, ActorPositionType actorPositionType, ActorBase targetActor)
        {
            if (skillInfo == null || targetActor == null)
                return;

            ExecuteOnAttackEvents(skillInfo, targetActor);
            ApplyAttackToTarget(skillInfo, offset, range, attackLevel, actorPositionType, targetActor);
        }

        public void ProcessContactAttackTarget(SkillInfo skillInfo, AttackLevel attackLevel, OBB2D attackObb, Vector3 attackPosition, Vector2 attackDirection, ActorBase targetActor)
        {
            if (skillInfo == null || targetActor == null)
                return;

            // ExecuteOnAttackEvents(skillInfo, targetActor);
            ApplyContactAttackToTarget(skillInfo, attackLevel, attackObb, attackPosition, attackDirection, targetActor);
        }

        public DefenceType GetCurrentDefenceType(AttackLevel attackLevel = AttackLevel.Light)
        {
            DefenceType defenceType = DefenceType.None;

            for (int i = 0; i < _activeDefenceRequests.Count; i++)
            {
                DefenceRequest request = _activeDefenceRequests[i];
                if (request == null || request._isFinished)
                    continue;

                if ((int)request._defenceLevel < (int)attackLevel)
                    continue;

                defenceType = DefenceType.Defence;
                if (request._parryDuration > 0f && request._elapsedTime <= request._parryDuration)
                    return DefenceType.Parry;
            }

            return defenceType;
        }

        public DefenceResultType EvaluateIncomingAttack(Vector3 attackPosition, Vector3 attackCenter, Vector2 attackRange, Vector2 attackDirection, AttackLevel attackLevel = AttackLevel.Light, bool directAttack = false)
        {
            AttackRequest request = new AttackRequest();
            request._attackPosition = attackPosition;
            request._worldCenter = attackCenter;
            request._range = attackRange;
            request._direction = attackDirection;
            request._attackLevel = attackLevel;

            return CheckDefenceAgainstAttack(request, this, directAttack);
        }

        public void RequestAttackCatch(SkillInfo skillInfo, Vector2 range, Vector3 offset, Vector3 catchOffset, Vector3 direction, float duration = 0f, bool flip = false, bool hitTerrain = false, bool applyBounce = false, bool applySkillOnCatch = false)
        {
            if (applySkillOnCatch && skillInfo == null)
                return;

            AttackRequest request = _attackRequestPool.Get();
            request.Initialize(skillInfo, _ownerActor, range, offset, direction, duration, hitTerrain, flip, applyBounce);
            request._isAttackCatch = true;
            request._applySkillOnCatch = applySkillOnCatch;
            request._catchOffset = catchOffset;

            CharacterActorComponent charComp = _ownerActor.GetActorComponent<CharacterActorComponent>();
            bool flipState = charComp != null && charComp._flipState;
            Vector3 localOffset = new Vector3(flipState ? -offset.x : offset.x, offset.y, 0f);
            request._worldCenter = _ownerActor._transform.position + _ownerActor._transform.rotation * localOffset;
            request._attackPosition = _ownerActor._transform.position;
            request._rotationDeg = _ownerActor._transform.eulerAngles.z;

            if (duration > 0f)
            {
                _activeRequests.Add(request);
                ProcessAttackLogic(request);
                if (request._isFinished == false && request._elapsedTime == 0f)
                    request._elapsedTime = Mathf.Epsilon;
            }
            else
            {
                ProcessAttackLogic(request);
                _attackRequestPool.Return(request);
            }
        }

        private void ApplyAttackToTarget(SkillInfo skillInfo, Vector2 offset, Vector2 range, AttackLevel attackLevel, ActorPositionType actorPositionType, ActorBase targetActor)
        {
            if (skillInfo == null || targetActor == null)
                return;

            CharacterActorComponent targetCharacterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
            if (ShouldIgnoreCharacterTarget(targetCharacterActorComponent))
                return;

            targetActor.GetActorComponent<TargetActorComponent>().RequestSetTarget(_ownerActor._summonActorId.IsValid() ? _ownerActor._summonActorId : _ownerActor._actorId);

            if(targetActor._actorType == ActorType.Character)
            {
                // range가 설정된 경우 Defence 체크 수행
                if (range != Vector2.zero)
                {                    
                    if(_ownerActor.TryGetActorPosition(actorPositionType, out Vector3 outPosition) == false)
                    {
                        Debug.Log("Failed to get actor position for attack processing. ActorPositionType: " + actorPositionType);
                        return;
                    }

                    CharacterActorComponent ownerCharacterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
                    bool flipState = ownerCharacterActorComponent != null && ownerCharacterActorComponent._flipState;
                    Vector3 localOffset = new Vector3(flipState ? -offset.x : offset.x, offset.y, 0f);
                    Vector3 rotatedOffset = _ownerActor._transform.rotation * localOffset;
                    Vector3 attackCenter = outPosition + rotatedOffset;
                    if (TryProcessTargetDefence(skillInfo, attackLevel, targetActor, _ownerActor._transform.position,
                        _ownerActor._direction, attackCenter, range, _ownerActor._transform.eulerAngles.z, true))
                        return;
                }

                targetActor.GetActorComponent<CharacterActorComponent>().ApplyAttack(_ownerActor, attackLevel, ActorAttackType.Attack, skillInfo);
            }
            else
            {
                GimmickActor gimmickActor = targetActor as GimmickActor;
                if(gimmickActor._isAttackable)
                    gimmickActor.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(GimmickEventHash.OnHit, 0, _ownerActor);
            }

            SetCurrentAttackResult(AttackResultType.Success);
        }

        private void ApplyContactAttackToTarget(SkillInfo skillInfo, AttackLevel attackLevel, OBB2D attackObb, Vector3 attackPosition, Vector2 attackDirection, ActorBase targetActor)
        {
            if (skillInfo == null || targetActor == null)
                return;

            CharacterActorComponent targetCharacterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
            if (ShouldIgnoreCharacterTarget(targetCharacterActorComponent))
                return;

            targetActor.GetActorComponent<TargetActorComponent>().RequestSetTarget(_ownerActor._summonActorId.IsValid() ? _ownerActor._summonActorId : _ownerActor._actorId);

            if (targetActor._actorType == ActorType.Character)
            {
                // if (TryProcessTargetDefence(skillInfo, attackLevel, targetActor, attackPosition, attackDirection,
                //     attackObb.center, attackObb.halfExtents * 2f, attackObb.rotationDeg, true))
                //     return;

                targetActor.GetActorComponent<TargetActorComponent>().RequestSetTarget(_ownerActor._summonActorId.IsValid() ? _ownerActor._summonActorId : _ownerActor._actorId);
                targetCharacterActorComponent.ApplyAttack(_ownerActor, attackLevel, ActorAttackType.Attack, skillInfo);
            }
            else
            {
                GimmickActor gimmickActor = targetActor as GimmickActor;
                if (gimmickActor != null && gimmickActor._isAttackable)
                    gimmickActor.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(GimmickEventHash.OnHit, 0, _ownerActor);
            }

            SetCurrentAttackResult(AttackResultType.Success);
        }

        private bool TryProcessTargetDefence(SkillInfo skillInfo, AttackLevel attackLevel, ActorBase targetActor, Vector3 attackPosition,
            Vector2 attackDirection, Vector3 attackCenter, Vector2 attackRange, float attackRotationDeg, bool directAttack)
        {
            if (skillInfo == null || targetActor == null || targetActor._actorType != ActorType.Character)
                return false;

            if (attackRange == Vector2.zero)
                return false;

            CharacterActorComponent targetCharacterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
            if (targetCharacterActorComponent == null)
                return false;

            AttackActorComponent targetAttackComponent = targetActor.GetActorComponent<AttackActorComponent>();
            AttackRequest request = _attackRequestPool.Get();
            request.Initialize(skillInfo, _ownerActor, attackRange, Vector3.zero, attackDirection, 0f, false, false);
            request._worldCenter = attackCenter;
            request._attackPosition = attackPosition;
            request._attackLevel = attackLevel;
            request._direction = attackDirection;
            request._rotationDeg = attackRotationDeg;

            GizmoHelper.Instance.DrawRectangle(request._worldCenter, request._range, Color.red, request._rotationDeg, 5f);

            DefenceResultType defenceResult = targetAttackComponent != null ? CheckDefenceAgainstAttack(request, targetAttackComponent, directAttack) : DefenceResultType.None;
            _attackRequestPool.Return(request);
            if (defenceResult == DefenceResultType.None)
                return false;

            targetCharacterActorComponent.ApplyDefenceResult(_ownerActor, skillInfo, ConvertDefenceResult(defenceResult));
            ProcessDefenceBounce(defenceResult, targetAttackComponent, directAttack);
            SetCurrentAttackResult(defenceResult == DefenceResultType.Parried ? AttackResultType.Parried : AttackResultType.Blocked);
            return true;
        }

        private static bool ShouldIgnoreCharacterTarget(CharacterActorComponent targetCharacterActorComponent)
        {
            if (targetCharacterActorComponent == null)
                return false;

            if (targetCharacterActorComponent._isIgnoreCharacterCollision)
                return true;

            StatusActorComponent statusComponent = targetCharacterActorComponent._ownerActor != null
                ? targetCharacterActorComponent._ownerActor.GetActorComponent<StatusActorComponent>()
                : null;
            return statusComponent != null && statusComponent._isInvincible;
        }

        private void ProcessAttackLogic(AttackRequest request)
        {
            if (request._isAttackCatch)
            {
                ProcessAttackCatchLogic(request);
                return;
            }

            // 최초 한번만
            if(request._elapsedTime == 0f)
            {
                ExecuteOnAttackEvents(request._skillInfo, null);

                // else
                // {
                //     target.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(_eventRegistryID);
                // }
            }

            Vector3 center = request._worldCenter;

            List<ActorBase> actorList = GameMaster.Instance._actorManager.GetActorsInRect(center, request._range, request._rotationDeg);
            foreach (var targetActor in actorList)
            {
                if (targetActor == null)
                    continue;

                if (targetActor == _ownerActor)
                    continue;

                if(targetActor.GetActorComponent<TargetActorComponent>().IsEnemy(_ownerActor) == false)
                    continue;

                if(targetActor._actorType == ActorType.Character)
                {
                    AttackActorComponent targetAttackComponent = targetActor.GetActorComponent<AttackActorComponent>();
                    CharacterActorComponent targetCharacterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
                    if (ShouldIgnoreCharacterTarget(targetCharacterActorComponent))
                        continue;

                    ActorID targetActorId = targetActor._actorId;
                    if (targetActorId.IsValid() && request._processedTargetIds.Add(targetActorId) == false)
                        continue;

                    if(request._applyBounce && request._hasBounced == false)
                    {
                        if(GameMaster.Instance._physicsMaterialData.TryGetMaterial(targetCharacterActorComponent._characterInfo._physicsMaterialKey, out var physicsMaterial))
                        {
                            float bounce = physicsMaterial.Bounce;
                            if (bounce > 0f)
                            {
                                ApplyBounce(_ownerActor._direction, bounce);
                                request._hasBounced = true;
                            }
                        }
                    }

                    DefenceResultType defenceResult = targetAttackComponent != null ? CheckDefenceAgainstAttack(request, targetAttackComponent, false) : DefenceResultType.None;
                    if (defenceResult != DefenceResultType.None)
                    {
                        targetActor.GetActorComponent<TargetActorComponent>().RequestSetTarget(_ownerActor._summonActorId.IsValid() ? _ownerActor._summonActorId : _ownerActor._actorId);

                        targetCharacterActorComponent.ApplyDefenceResult(_ownerActor, request._skillInfo, ConvertDefenceResult(defenceResult));
                        ProcessDefenceBounce(defenceResult, targetAttackComponent, false);
                        SetCurrentAttackResult(defenceResult == DefenceResultType.Parried ? AttackResultType.Parried : AttackResultType.Blocked);

                        if (defenceResult == DefenceResultType.Parried)
                        {
                            request._isFinished = true;
                            if (request._duration > 0f)
                                _finishedRequests.Add(request);
                            return;
                        }

                        continue;
                    }

                    targetActor.GetActorComponent<TargetActorComponent>().RequestSetTarget(_ownerActor._summonActorId.IsValid() ? _ownerActor._summonActorId : _ownerActor._actorId);

                    targetCharacterActorComponent.ApplyAttack(_ownerActor, request._attackLevel, ActorAttackType.Attack, request._skillInfo);
                }
                else if(targetActor._actorType == ActorType.Gimmick)
                {
                    //ApplyAttackProcess(_ownerActor, targetActor, request._skillInfo);
                    GimmickActor gimmickActor = targetActor as GimmickActor;
                    if(gimmickActor._isAttackable == false)
                        continue;

                    ActorID targetActorId = targetActor._actorId;
                    if (targetActorId.IsValid() && request._processedTargetIds.Add(targetActorId) == false)
                        continue;

                    gimmickActor.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(GimmickEventHash.OnHit, 0, _ownerActor);

                    if(request._applyBounce && request._hasBounced == false)
                    {
                        if(GameMaster.Instance._physicsMaterialData.TryGetMaterial(gimmickActor.PhysicsMaterialKey, out var physicsMaterial))
                        {
                            float bounce = physicsMaterial.Bounce;
                            if (bounce > 0f)
                            {
                                ApplyBounce(_ownerActor._direction, bounce);
                                request._hasBounced = true;
                            }
                        }
                    }
                }

                SetCurrentAttackResult(AttackResultType.Success);
            }

            if (request._applyBounce && request._hasBounced == false)
            {
                if(_currentAttackResult != AttackResultType.Success && request._hitTerrain)
                    TryProcessTerrainBounce(request, center);
            }

#if UNITY_EDITOR
        GizmoHelper.Instance.DrawRectangle(center, request._range, Color.red, request._rotationDeg, request._duration == 0f ? 0.1f : 0f);
#endif
        }

        private void ProcessAttackCatchLogic(AttackRequest request)
        {
            Vector3 center = request._worldCenter;
            CatchActorComponent ownerCatchComponent = _ownerActor.GetActorComponent<CatchActorComponent>();
            if (ownerCatchComponent == null)
                return;

            List<ActorBase> actorList = GameMaster.Instance._actorManager.GetActorsInRect(center, request._range, request._rotationDeg);
            for (int i = 0; i < actorList.Count; i++)
            {
                ActorBase targetActor = actorList[i];
                if (targetActor == null || targetActor == _ownerActor)
                    continue;

                if (targetActor.GetActorComponent<TargetActorComponent>().IsEnemy(_ownerActor) == false)
                    continue;

                CharacterActorComponent targetCharacterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
                if (ShouldIgnoreCharacterTarget(targetCharacterActorComponent))
                    continue;

                Vector3 catchOffset = request._catchOffset;
                CharacterActorComponent charComp = _ownerActor.GetActorComponent<CharacterActorComponent>();
                if (charComp != null && charComp._flipState)
                    catchOffset.x *= -1f;

                if (ownerCatchComponent.TryStartCatch(targetActor, catchOffset) == false)
                    continue;

                if (request._applySkillOnCatch && request._skillInfo != null)
                    ApplyAttackToTarget(request._skillInfo, request._offset, request._range, request._attackLevel, ActorPositionType.Self, targetActor);

                SetCurrentAttackResult(AttackResultType.Success);

                request._isFinished = true;
                if (request._duration > 0f)
                    _finishedRequests.Add(request);
                return;
            }

            if (request._applyBounce && request._hasBounced == false)
            {
                if (_currentAttackResult != AttackResultType.Success && request._hitTerrain)
                    TryProcessTerrainBounce(request, center);
            }

#if UNITY_EDITOR
        GizmoHelper.Instance.DrawRectangle(center, request._range, Color.yellow, request._rotationDeg, request._duration == 0f ? 0.1f : 0f);
#endif
        }

        private void TryProcessTerrainBounce(AttackRequest request, Vector3 attackCenter)
        {
            int terrainLayer = LayerMask.NameToLayer("Terrain");
            int platformLayer = LayerMask.NameToLayer("Platform");
            int layerMask = 0;
            if (terrainLayer >= 0)
                layerMask |= 1 << terrainLayer;
            if (platformLayer >= 0)
                layerMask |= 1 << platformLayer;

            if (layerMask == 0)
                return;

            Vector2 direction = request._direction.sqrMagnitude > 0.0001f ? (Vector2)request._direction : _ownerActor._direction;
            if (direction.sqrMagnitude < 0.0001f)
                return;

            direction.Normalize();

            Vector2 absRange = new Vector2(Mathf.Abs(request._range.x), Mathf.Abs(request._range.y));
            Vector2 absDir = new Vector2(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            float radius = Mathf.Max(0.01f, Vector2.Dot(absRange, absDir) * 0.5f);
            float distance = radius * 2f;
            if (distance <= 0f)
                return;

            RaycastHit2D hit = new RaycastHit2D();
            bool hasHit = false;
            float bestDistance = float.MaxValue;

            Vector2 originCenter = (Vector2)attackCenter - direction * radius;
            Vector2 perpendicular = Vector2.Perpendicular(direction).normalized;
            Vector2 absPerp = new Vector2(Mathf.Abs(perpendicular.x), Mathf.Abs(perpendicular.y));
            float sideRadius = Mathf.Max(0.01f, Vector2.Dot(absRange, absPerp) * 0.5f);
            Vector2 upOffset = perpendicular * sideRadius;
            Vector2 originUp = originCenter + upOffset;
            Vector2 originDown = originCenter - upOffset;

            RaycastHit2D currentHit = Physics2D.Raycast(originCenter, direction, distance, layerMask);
            if (currentHit.collider != null)
            {
                bestDistance = currentHit.distance;
                hit = currentHit;
                hasHit = true;
            }

            currentHit = Physics2D.Raycast(originUp, direction, distance, layerMask);
            if (currentHit.collider != null && currentHit.distance < (bestDistance - 0.001f))
            {
                bestDistance = currentHit.distance;
                hit = currentHit;
                hasHit = true;
            }

            currentHit = Physics2D.Raycast(originDown, direction, distance, layerMask);
            if (currentHit.collider != null && currentHit.distance < (bestDistance - 0.001f))
            {
                bestDistance = currentHit.distance;
                hit = currentHit;
                hasHit = true;
            }

            if (hasHit == false)
                return;

            bool hasAnyTile;
            float bounce = GameMaster.Instance._worldMapManager.GetTileBounce(hit.point + (Vector2)request._direction * 0.1f, out hasAnyTile);
            if (bounce <= 0f || hasAnyTile == false)
                return;

            ApplyBounce(direction, bounce);
            request._hasBounced = true;
            SetCurrentAttackResult(AttackResultType.Success);
        }

        private DefenceResultType CheckDefenceAgainstAttack(AttackRequest attackRequest, AttackActorComponent defenderAttackComponent, bool directAttack)
        {
            if (defenderAttackComponent == null || defenderAttackComponent._activeDefenceRequests.Count == 0)
                return DefenceResultType.None;

            // 공격자의 방향 (request 데이터만 참조)
            Vector2 attackDirection = (Vector2)attackRequest._direction;
            if (attackDirection.sqrMagnitude < 0.0001f)
                return DefenceResultType.None;

            Vector3 attackCenter = attackRequest._worldCenter;
            DefenceResultType result = DefenceResultType.None;

            bool defenderFlip = false;
            ActorBase defenderActor = defenderAttackComponent._ownerActor;
            if(defenderActor._actorType == ActorType.Character)
            {
                defenderFlip = defenderActor.GetActorComponent<CharacterActorComponent>()._flipState;
            }

            foreach (var defReq in defenderAttackComponent._activeDefenceRequests)
            {
                if (defReq._isFinished)
                    continue;

                // Defence 레벨 확인: defence 레벨이 attack 레벨 이상이어야 방어 성공
                if ((int)defReq._defenceLevel < (int)attackRequest._attackLevel)
                    continue;

                if(directAttack == false)
                {
                    // 공격자→방어자 방향과 방어자의 방어 방향 사이 각도 체크
                    Vector3 toAttacker = (attackRequest._attackPosition - defReq._defencePosition).normalized;
                    float angle = defReq._defenceAngle;
                    if (defenderFlip) angle = -angle;
                    Vector3 localDefenceDirection = Quaternion.Euler(0f, 0f, angle) * (defenderFlip ? Vector3.left : Vector3.right);
                    Vector3 defenceDirection = defenderActor._transform.rotation * localDefenceDirection;
                    float dot = Vector2.Dot(toAttacker, defenceDirection);
                    if (dot < kDefenceHalfAngleCos)
                        continue;
                }

                if (BoxesOverlap(attackCenter, attackRequest._range, attackRequest._rotationDeg,
                    defReq._worldCenter, defReq._range, defReq._rotationDeg) == false)
                    continue;

                result = DefenceResultType.Blocked;
                if (defReq._parryDuration > 0f && defReq._elapsedTime <= defReq._parryDuration)
                    return DefenceResultType.Parried;
            }

            return result;
        }

        private static ActorDefenceResultType ConvertDefenceResult(DefenceResultType defenceResult)
        {
            switch (defenceResult)
            {
                case DefenceResultType.Blocked:
                    return ActorDefenceResultType.Defence;
                case DefenceResultType.Parried:
                    return ActorDefenceResultType.Parry;
                default:
                    return ActorDefenceResultType.None;
            }
        }

        private void ProcessDefenceBounce(DefenceResultType defenceResult, AttackActorComponent targetAttackComponent, bool directAttack)
        {
            if (defenceResult == DefenceResultType.Parried)
            {
                if (directAttack)
                    ApplyBounce(_ownerActor._direction, kParryBounceForce);
                else
                    AddBounce(_ownerActor._direction, kParryBounceForce);
                return;
            }

            if (directAttack)
            {
                ApplyBounce(_ownerActor._direction, kBlockedBounceForce);
                targetAttackComponent?.ApplyBounce(-_ownerActor._direction, kBlockedBounceForce);
                return;
            }

            AddBounce(_ownerActor._direction, kBlockedBounceForce);
            targetAttackComponent?.AddBounce(-_ownerActor._direction, kBlockedBounceForce);
        }

        private void SetCurrentAttackResult(AttackResultType attackResult)
        {
            _currentAttackResult = attackResult;
        }

        private void ExecuteOnAttackEvents(SkillInfo skillInfo, ActorBase attackTarget)
        {
            if (skillInfo == null || _ownerActor == null)
                return;

            if (_ownerActor._actorType != ActorType.Character)
                return;

            _ownerActor.GetActorComponent<SkillActorComponent>()?.ExecuteEventRegistry(EventRegistryID.kEventRegistryID_OnAttack);
            ApplyOnAttackProcess(_ownerActor, attackTarget, skillInfo);
        }

        private static bool BoxesOverlap(Vector3 centerA, Vector2 sizeA, float rotationA, Vector3 centerB, Vector2 sizeB, float rotationB)
        {
            OBB2D boxA = new OBB2D((Vector2)centerA, sizeA * 0.5f, rotationA);
            OBB2D boxB = new OBB2D((Vector2)centerB, sizeB * 0.5f, rotationB);
            return OBB2D.Overlaps(in boxA, in boxB);
        }

        private void ApplyBounce(Vector2 attackDirection, float bounceForce)
        {
            if (bounceForce <= 0f)
                return;

            Vector2 bounceDirection = -attackDirection;
            if (bounceDirection.sqrMagnitude < 0.0001f)
                return;

            CharacterActorComponent characterComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterComponent == null)
                return;

            characterComponent._movementController.SetVelocity(bounceDirection.normalized * bounceForce);
        }

        private void AddBounce(Vector2 attackDirection, float bounceForce)
        {
            if (bounceForce <= 0f)
                return;

            Vector2 bounceDirection = -attackDirection;
            if (bounceDirection.sqrMagnitude < 0.0001f)
                return;

            CharacterActorComponent characterComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterComponent == null)
                return;

            characterComponent._movementController.AddVelocity(bounceDirection.normalized * bounceForce);
        }

        public static bool CheckAttackSuccessLevel(AttackLevel attackLevel, AttackLevel defenceLevel)
        {
            if (defenceLevel == AttackLevel.None)
                return true;

            return (int)attackLevel > (int)defenceLevel;
        }

        public static void ApplyOnAttackProcess(ActorBase attacker, ActorBase attackTarget, SkillInfo skillInfo)
        {
            if (attacker == null || skillInfo == null || skillInfo._skillEvents == null)
                return;

            foreach(var item in skillInfo._skillEvents)
            {
                if(item._registryID == EventRegistryID.kEventRegistryID_OnAttack)
                {
                    foreach(var eventData in item._gameEventDatas)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(attacker.PrimaryEventExecutionSource, false);
                        eventData.ExecuteEventToTarget(attacker, attackTarget, in executionDesc);
                    }
                    break;
                }
            }
        }

        public static void ApplyAttackProcess(ActorBase attacker, ActorBase attackTarget, SkillInfo skillInfo)
        {
            if (attacker == null || skillInfo == null || skillInfo._skillEvents == null)
                return;

            foreach(var item in skillInfo._skillEvents)
            {
                if(item._registryID == EventRegistryID.kEventRegistryID_OnAttackSuccess)
                {
                    foreach(var eventData in item._gameEventDatas)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(attacker.PrimaryEventExecutionSource, false);
                        eventData.ExecuteEventToTarget(attacker, attackTarget, in executionDesc);
                    }
                    break;
                }
            }
        }

        public static void ApplyDefenceProcess(ActorBase attacker, ActorBase attackTarget, SkillInfo skillInfo)
        {
            if (skillInfo == null)
                return;

            foreach(var item in skillInfo._skillEvents)
            {
                if(item._registryID == EventRegistryID.kEventRegistryID_OnAttackBlocked)
                {
                    foreach(var eventData in item._gameEventDatas)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(attacker.PrimaryEventExecutionSource, false);
                        eventData.ExecuteEventToTarget(attacker, attackTarget, in executionDesc);
                    }
                    break;
                }
            }
        }

        public static void ApplyParryProcess(ActorBase attacker, ActorBase attackTarget, SkillInfo skillInfo)
        {
            if (skillInfo == null)
                return;

            foreach(var item in skillInfo._skillEvents)
            {
                if(item._registryID == EventRegistryID.kEventRegistryID_OnAttackParried)
                {
                    foreach(var eventData in item._gameEventDatas)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(attacker.PrimaryEventExecutionSource, false);
                        eventData.ExecuteEventToTarget(attacker, attackTarget, in executionDesc);
                    }
                    break;
                }
            }
        }

        public override void OnRelease()
        {
            base.OnRelease();
            _currentAttackResult = AttackResultType.None;
            _lastAttackResult = AttackResultType.None;
            _currentCriticalHit = false;
            _lastCriticalHit = false;

            foreach (var request in _activeRequests)
            {
                _attackRequestPool.Return(request);
            }
            _activeRequests.Clear();
            _finishedRequests.Clear();

            foreach (var request in _activeDefenceRequests)
            {
                _defenceRequestPool.Return(request);
            }
            _activeDefenceRequests.Clear();
            _finishedDefenceRequests.Clear();
        }
    }
}
