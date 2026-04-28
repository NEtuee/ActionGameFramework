using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public class AIPathFollowModule
    {
        public bool IsActive => _pathFollowActive;
        public bool PathCompleted => _pathCompleted;
        public Vector2 CurrentTargetWorld => _pathSegmentCurrentWorld;

        private ActorBase _ownerActor = null;
        private CharacterActorComponent _characterActorComponent = null;
        private IReadOnlyList<NavMotionSegment> _segments = null;
        private Vector3 _roomPivot = Vector3.zero;

        private int _pathSegmentIndex = -1;
        private float _pathSegmentElapsed = 0f;
        private Vector2 _pathSegmentFromWorld;
        private Vector2 _pathSegmentToWorld;
        private Vector2 _pathSegmentCurrentWorld;
        private float _pathSegmentDistance = 0f;
        private float _pathSegmentDistanceBase = 0f;
        private float _pathSegmentLength = 0f;

        private float _pathSpeedCurrent = 0f;
        private float _pathSpeedFrom = 0f;
        private float _pathSpeedTarget = 0f;
        private float _pathSpeedElapsed = 0f;
        private float _pathSpeedAccTime = 0f;
        private EasingType _pathSpeedEasing = EasingType.Linear;

        private bool _pathFollowActive = false;
        private bool _pathCompleted = false;
        private bool _pathJumpFallTriggered = false;
        private bool _skipActionThisFrame = false;
        private uint _pathCurrentActionHash = 0u;
        private float _pathCarryOverTime = 0f;
        private float _pathAirRemainingDistance = 0f;

        private struct AirPathState
        {
            public int _segmentIndex;
            public float _segmentDistance;
            public float _remainingDistance;
            public Vector2 _targetWorld;
        }

        public void Initialize(ActorBase owner)
        {
            _ownerActor = owner;
            _characterActorComponent = owner != null ? owner.GetActorComponent<CharacterActorComponent>() : null;
        }

        public void Reset()
        {
            _segments = null;
            _roomPivot = Vector3.zero;

            _pathSegmentIndex = -1;
            _pathSegmentElapsed = 0f;
            _pathSegmentFromWorld = Vector2.zero;
            _pathSegmentToWorld = Vector2.zero;
            _pathSegmentCurrentWorld = Vector2.zero;
            _pathSegmentDistance = 0f;
            _pathSegmentDistanceBase = 0f;
            _pathSegmentLength = 0f;
            _pathCarryOverTime = 0f;

            ResetPathSpeedState();
            _pathFollowActive = false;
            _pathCompleted = false;
            _pathJumpFallTriggered = false;
            _skipActionThisFrame = false;
            _pathCurrentActionHash = 0u;
            _pathAirRemainingDistance = 0f;
        }

        public void SetRoomPivot(Vector3 roomPivot)
        {
            _roomPivot = roomPivot;
        }

        public void Update(PathFollowInput input, IReadOnlyList<NavMotionSegment> segments, float deltaTime)
        {
            if (input == null)
                return;

            bool isAirNavigation = IsAirNavigation();

            if (segments == null || segments.Count == 0)
                return;

            _segments = segments;

            if (!_pathFollowActive)
                StartPathFollow(input);

            if (isAirNavigation)
            {
                UpdateAirPathMovement(input, deltaTime);

                if (!TryGetCurrentSegment(out NavMotionSegment airSegment))
                {
                    _pathFollowActive = false;
                    return;
                }

                if (_skipActionThisFrame)
                {
                    _skipActionThisFrame = false;
                }
                else
                {
                    UpdateSegmentAction(input, airSegment, true);
                }

                UpdateAirPathDirection();

                if (ShouldAdvanceAirSegment())
                    AdvancePathSegment(input, airSegment);
                return;
            }

            if (!TryGetCurrentSegment(out NavMotionSegment segment))
            {
                _pathFollowActive = false;
                return;
            }

            if (_skipActionThisFrame)
            {
                _skipActionThisFrame = false;
            }
            else
            {
                UpdateSegmentAction(input, segment, false);
            }

            UpdatePathMovement(segment, deltaTime);
            UpdatePathDirection(segment);

            if (segment._type == NavPathStepType.Walk)
            {
                if (_pathSegmentLength <= 0f || _pathSegmentDistance >= _pathSegmentLength)
                    AdvancePathSegment(input, segment);
            }
            else
            {
                if (_pathSegmentElapsed >= segment._duration)
                    AdvancePathSegment(input, segment);
            }
        }

        public bool TryGetActivePathSegment(out NavMotionSegment segment, out float elapsed, out Vector2 fromWorld, out Vector2 toWorld)
        {
            if (!_pathFollowActive || !TryGetCurrentSegment(out segment))
            {
                segment = default;
                elapsed = 0f;
                fromWorld = Vector2.zero;
                toWorld = Vector2.zero;
                return false;
            }

            elapsed = _pathSegmentElapsed;
            fromWorld = _pathSegmentFromWorld;
            toWorld = _pathSegmentToWorld;
            return true;
        }

        public bool KeepOnlyCurrentSegment(List<NavMotionSegment> segments)
        {
            if (!_pathFollowActive || segments == null)
                return false;

            if (!TryGetCurrentSegment(out NavMotionSegment segment))
                return false;

            segments.Clear();
            segments.Add(segment);
            _segments = segments;
            _pathSegmentIndex = 0;
            return true;
        }

        private bool TryGetCurrentSegment(out NavMotionSegment segment)
        {
            if (_segments == null || _pathSegmentIndex < 0 || _pathSegmentIndex >= _segments.Count)
            {
                segment = default;
                return false;
            }

            segment = _segments[_pathSegmentIndex];
            return true;
        }

        private void StartPathFollow(PathFollowInput input)
        {
            _pathFollowActive = true;
            _pathCompleted = false;
            _pathSegmentIndex = 0;
            _pathSegmentElapsed = 0f;
            _pathJumpFallTriggered = false;

            UpdateCurrentSegmentWorld();

            float initialSpeed = GetProjectedCurrentSpeed(_pathSegmentFromWorld, _pathSegmentToWorld);
            ResetPathSpeedState(initialSpeed);

            if (TryGetCurrentSegment(out NavMotionSegment segment))
                TriggerEnterAction(input, segment, NavPathStepType.Walk, true);
        }

        private void UpdateSegmentAction(PathFollowInput input, NavMotionSegment segment, bool isAirNavigation)
        {
            if (segment._type == NavPathStepType.Connection)
            {
                if (input._jumpFallActionHash != 0u && !_pathJumpFallTriggered)
                {
                    float gravity = Mathf.Max(0.0001f, segment._gravity);
                    float tApex = segment._initialVelocity.y / gravity;
                    if (_pathSegmentElapsed >= tApex)
                    {
                        SetPathAction(input._jumpFallActionHash);
                        _pathJumpFallTriggered = true;
                    }
                }
            }
            else
            {
                if (_pathCurrentActionHash == 0u || !TryGetActionSpeedParams(_pathCurrentActionHash, out _, out _, out _))
                    SetPathAction(input._moveActionHash);

                if (_pathSegmentIndex == _segments.Count - 1 &&
                    input._loop == false &&
                    input._moveStopActionHash != 0u &&
                    _pathCurrentActionHash != input._moveStopActionHash)
                {
                    float remaining = isAirNavigation
                        ? ComputeAirRemainingDistance()
                        : Mathf.Max(0f, _pathSegmentLength - _pathSegmentDistance);
                    float stopDistance = ComputeStopDistance(input);
                    if (remaining <= stopDistance)
                        SetPathAction(input._moveStopActionHash);
                }
            }
        }

        private void AdvancePathSegment(PathFollowInput input, NavMotionSegment prevSegment)
        {
            NavPathStepType prevType = prevSegment._type;
            float carryOverTime = 0f;
            bool isAirNavigation = IsAirNavigation();

            if (!isAirNavigation)
            {
                if (prevType == NavPathStepType.Walk)
                {
                    if (_pathSegmentLength > 0f)
                    {
                        float targetDistance = Mathf.Max(0f, _pathSegmentLength - _pathSegmentDistanceBase);
                        float timeAtEnd = ComputeTimeForDistance(
                            _pathSpeedFrom,
                            _pathSpeedTarget,
                            _pathSpeedAccTime,
                            _pathSpeedEasing,
                            targetDistance,
                            _pathSpeedElapsed);

                        carryOverTime = Mathf.Max(0f, _pathSpeedElapsed - timeAtEnd);
                    }
                }
                else
                {
                    carryOverTime = Mathf.Max(0f, _pathSegmentElapsed - prevSegment._duration);
                }
            }

            _pathSegmentIndex++;
            _pathSegmentElapsed = 0f;
            _pathSegmentDistance = 0f;
            _pathSegmentDistanceBase = 0f;
            _pathSegmentLength = 0f;
            _pathJumpFallTriggered = false;

            if (_segments == null || _segments.Count == 0)
            {
                _pathFollowActive = false;
                _pathCompleted = true;
                if (input._moveStopActionHash != 0u)
                    SetPathAction(input._moveStopActionHash);
                return;
            }

            if (_pathSegmentIndex >= _segments.Count)
            {
                if (input._loop == false)
                {
                    _pathFollowActive = false;
                    _pathCompleted = true;
                    if (input._moveStopActionHash != 0u)
                        SetPathAction(input._moveStopActionHash);
                    return;
                }

                _pathSegmentIndex = 0;
            }

            UpdateCurrentSegmentWorld();
            _pathCarryOverTime = isAirNavigation ? 0f : carryOverTime;

            float initialSpeed = GetProjectedCurrentSpeed(_pathSegmentFromWorld, _pathSegmentToWorld);
            ResetPathSpeedState(initialSpeed);

            if (prevType == NavPathStepType.Connection && input._landingActionHash != 0u)
            {
                SetPathAction(input._landingActionHash);
                _skipActionThisFrame = true;
                return;
            }

            if (TryGetCurrentSegment(out NavMotionSegment segment))
                TriggerEnterAction(input, segment, prevType, false);
        }

        private void TriggerEnterAction(PathFollowInput input, NavMotionSegment segment, NavPathStepType prevType, bool isFirst)
        {
            if (segment._type == NavPathStepType.Walk)
            {
                if (input._moveStartActionHash != 0u && (isFirst || prevType != NavPathStepType.Walk))
                    SetPathAction(input._moveStartActionHash);
                else
                    SetPathAction(input._moveActionHash);
            }
            else
            {
                SetPathAction(input._jumpStartActionHash);
            }
        }

        private void UpdateCurrentSegmentWorld()
        {
            if (!TryGetCurrentSegment(out NavMotionSegment segment))
                return;

            float skinWidth = 0f;
            if (_characterActorComponent != null && _characterActorComponent._characterPhysicsController != null)
                skinWidth = _characterActorComponent._characterPhysicsController.SkinWidth;

            Vector2 skinOffset = Vector2.up * skinWidth;
            _pathSegmentFromWorld = (Vector2)_roomPivot + segment._from + skinOffset;
            _pathSegmentToWorld = (Vector2)_roomPivot + segment._to + skinOffset;
            _pathSegmentCurrentWorld = _pathSegmentFromWorld;
            _pathSegmentLength = Vector2.Distance(_pathSegmentFromWorld, _pathSegmentToWorld);
            _pathSegmentDistance = 0f;
            _pathSegmentDistanceBase = 0f;
        }

        private void SetPathAction(uint actionNameHash)
        {
            if (actionNameHash == 0u)
                return;

            if (_pathCurrentActionHash == actionNameHash)
                return;

            if (_characterActorComponent != null && _characterActorComponent._currentActionNameHash == actionNameHash)
            {
                _pathCurrentActionHash = actionNameHash;
                return;
            }

            _pathCurrentActionHash = actionNameHash;
            _ownerActor.GetActorComponent<CharacterActorComponent>()?.SetAction(actionNameHash);
        }

        private void UpdatePathMovement(NavMotionSegment segment, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            float carryOver = _pathCarryOverTime;
            if (carryOver > 0f)
                _pathCarryOverTime = 0f;

            _pathSegmentElapsed += deltaTime + carryOver;

            if (segment._type == NavPathStepType.Walk)
            {
                float targetSpeed;
                float accTime;
                EasingType easing;
                if (!TryGetActionSpeedParams(_pathCurrentActionHash, out targetSpeed, out accTime, out easing))
                {
                    targetSpeed = GetSegmentSpeed(segment);
                    accTime = 0f;
                    easing = EasingType.Linear;
                }

                UpdatePathSpeedTarget(targetSpeed, accTime, easing);

                _pathSpeedElapsed += deltaTime + carryOver;

                _pathSpeedCurrent = EvaluateSpeed(_pathSpeedFrom, _pathSpeedTarget, _pathSpeedAccTime, _pathSpeedEasing, _pathSpeedElapsed);
                _pathSpeedCurrent = Mathf.Max(0f, _pathSpeedCurrent);

                _pathSegmentDistance = _pathSegmentDistanceBase + IntegrateDistance(
                    _pathSpeedFrom,
                    _pathSpeedTarget,
                    _pathSpeedAccTime,
                    _pathSpeedEasing,
                    _pathSpeedElapsed);
                if (_pathSegmentLength > 0f)
                {
                    float normalized = Mathf.Clamp01(_pathSegmentDistance / _pathSegmentLength);
                    _pathSegmentCurrentWorld = Vector2.Lerp(_pathSegmentFromWorld, _pathSegmentToWorld, normalized);
                }
                else
                {
                    _pathSegmentCurrentWorld = _pathSegmentToWorld;
                }
            }
            else
            {
                float duration = Mathf.Max(0.0001f, segment._duration);
                float t = Mathf.Clamp(_pathSegmentElapsed, 0f, duration);

                float gravity = Mathf.Max(0.0001f, segment._gravity);
                Vector2 gravityVec = new Vector2(0f, -gravity);
                _pathSegmentCurrentWorld = _pathSegmentFromWorld + segment._initialVelocity * t + 0.5f * gravityVec * t * t;
            }
        }

        private void UpdateAirPathMovement(PathFollowInput input, float deltaTime)
        {
            if (deltaTime > 0f)
                _pathSegmentElapsed += deltaTime;

            _pathCarryOverTime = 0f;

            if (TryBuildAirPathState(input, out AirPathState state) == false)
            {
                _pathAirRemainingDistance = 0f;
                _pathSegmentCurrentWorld = _pathSegmentToWorld;
                _pathSpeedCurrent = GetCurrentMovementSpeed();
                return;
            }

            if (_pathSegmentIndex != state._segmentIndex)
            {
                _pathSegmentIndex = state._segmentIndex;
                UpdateCurrentSegmentWorld();
            }

            _pathAirRemainingDistance = state._remainingDistance;
            _pathSegmentDistance = state._segmentDistance;
            _pathSegmentDistanceBase = state._segmentDistance;
            _pathSegmentCurrentWorld = state._targetWorld;
            _pathSpeedCurrent = GetCurrentMovementSpeed();
        }

        private void UpdatePathDirection(NavMotionSegment segment)
        {
            Vector2 dir = segment._to - segment._from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return;

            dir.Normalize();
            _ownerActor.SetDirection(dir);

            if (_characterActorComponent != null)
                _characterActorComponent._characterDirection = dir;
        }

        private void UpdateAirPathDirection()
        {
            Vector2 dir = _pathSegmentCurrentWorld - GetActorWorldPosition();
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return;

            dir.Normalize();
            _ownerActor.SetDirection(dir);

            if (_characterActorComponent != null)
                _characterActorComponent._characterDirection = dir;
        }

        private void ResetPathSpeedState(float initialSpeed = 0f)
        {
            _pathSpeedCurrent = Mathf.Max(0f, initialSpeed);
            _pathSpeedFrom = _pathSpeedCurrent;
            _pathSpeedTarget = _pathSpeedCurrent;
            _pathSpeedElapsed = 0f;
            _pathSpeedAccTime = 0f;
            _pathSpeedEasing = EasingType.Linear;
        }

        private void UpdatePathSpeedTarget(float targetSpeed, float accTime, EasingType easing)
        {
            if (Mathf.Approximately(_pathSpeedTarget, targetSpeed) &&
                Mathf.Approximately(_pathSpeedAccTime, accTime) &&
                _pathSpeedEasing == easing)
                return;

            _pathSegmentDistanceBase = _pathSegmentDistance;
            _pathSpeedFrom = _pathSpeedCurrent;
            _pathSpeedTarget = targetSpeed;
            _pathSpeedAccTime = Mathf.Max(0f, accTime);
            _pathSpeedEasing = easing;
            _pathSpeedElapsed = 0f;
        }

        private float ComputeStopDistance(PathFollowInput input)
        {
            if (input._moveStopActionHash == 0u)
                return 0f;

            if (!TryGetActionSpeedParams(input._moveStopActionHash, out float stopSpeed, out float accTime, out EasingType easing))
                return 0f;

            if (accTime <= 0f)
                return 0f;

            float currentSpeed = IsAirNavigation() ? GetCurrentMovementSpeed() : _pathSpeedCurrent;
            return IntegrateDistance(currentSpeed, stopSpeed, accTime, easing, accTime);
        }

        private float GetProjectedCurrentSpeed(Vector2 fromWorld, Vector2 toWorld)
        {
            Vector2 currentVelocity = _characterActorComponent != null ? _characterActorComponent._movementController._velocity : Vector2.zero;
            Vector2 dir = toWorld - fromWorld;
            if (dir.sqrMagnitude < 0.0001f)
                return 0f;

            Vector2 dirNorm = dir.normalized;
            return Mathf.Max(0f, Vector2.Dot(currentVelocity, dirNorm));
        }

        private float GetCurrentMovementSpeed()
        {
            if (_characterActorComponent == null)
                return 0f;

            return _characterActorComponent._movementController._velocity.magnitude;
        }

        private Vector2 GetActorWorldPosition()
        {
            return _ownerActor != null ? (Vector2)_ownerActor._transform.position : _pathSegmentCurrentWorld;
        }

        private bool ShouldAdvanceAirSegment()
        {
            if (_segments == null || _pathSegmentIndex < 0 || _pathSegmentIndex != _segments.Count - 1)
                return false;

            return _pathAirRemainingDistance <= GetAirCompletionDistance();
        }

        private float ComputeAirRemainingDistance()
        {
            return _pathAirRemainingDistance;
        }

        private float GetAirCompletionDistance()
        {
            float completionDistance = 0.1f;

            if (_characterActorComponent != null && _characterActorComponent._characterInfo != null)
                completionDistance = Mathf.Max(completionDistance, _characterActorComponent._characterInfo._capsuleSize.x * 0.35f);

            completionDistance = Mathf.Max(completionDistance, GetCurrentMovementSpeed() * 0.04f);
            return Mathf.Clamp(completionDistance, 0.1f, 0.35f);
        }

        private float GetAirLookAheadDistance(PathFollowInput input)
        {
            float lookAheadDistance = 0.35f;

            if (_characterActorComponent != null && _characterActorComponent._characterInfo != null)
                lookAheadDistance = Mathf.Max(lookAheadDistance, _characterActorComponent._characterInfo._capsuleSize.x);

            lookAheadDistance = Mathf.Max(lookAheadDistance, GetCurrentMovementSpeed() * 0.25f);
            lookAheadDistance = Mathf.Max(lookAheadDistance, ComputeStopDistance(input) * 0.5f);
            return Mathf.Clamp(lookAheadDistance, 0.35f, 2f);
        }

        private bool TryBuildAirPathState(PathFollowInput input, out AirPathState state)
        {
            state = default;

            if (_segments == null || _segments.Count == 0)
                return false;

            int startIndex = Mathf.Clamp(_pathSegmentIndex, 0, _segments.Count - 1);
            Vector2 actorWorldPosition = GetActorWorldPosition();

            int bestIndex = -1;
            float bestSegmentDistance = 0f;
            float bestDistanceSqr = float.MaxValue;

            for (int i = startIndex; i < _segments.Count; i++)
            {
                if (TryGetSegmentWorld(i, out Vector2 fromWorld, out Vector2 toWorld, out float segmentLength) == false)
                    continue;

                float projectedDistance = ComputeProjectedDistanceOnSegment(actorWorldPosition, fromWorld, toWorld, segmentLength);
                Vector2 projectedWorld = EvaluatePointOnSegment(fromWorld, toWorld, segmentLength, projectedDistance);
                float distanceSqr = (actorWorldPosition - projectedWorld).sqrMagnitude;

                if (distanceSqr > bestDistanceSqr + 0.0001f)
                    continue;

                if (distanceSqr < bestDistanceSqr - 0.0001f || bestIndex < 0)
                {
                    bestDistanceSqr = distanceSqr;
                    bestIndex = i;
                    bestSegmentDistance = projectedDistance;
                }
            }

            if (bestIndex < 0)
                return false;

            float remainingDistance = ComputeAirRemainingDistance(bestIndex, bestSegmentDistance);
            float lookAheadDistance = Mathf.Min(remainingDistance, GetAirLookAheadDistance(input));

            state._segmentIndex = bestIndex;
            state._segmentDistance = bestSegmentDistance;
            state._remainingDistance = remainingDistance;
            state._targetWorld = AdvanceAlongAirPath(bestIndex, bestSegmentDistance, lookAheadDistance);
            return true;
        }

        private float ComputeAirRemainingDistance(int startSegmentIndex, float startSegmentDistance)
        {
            float remainingDistance = 0f;

            for (int i = startSegmentIndex; i < _segments.Count; i++)
            {
                if (TryGetSegmentWorld(i, out Vector2 fromWorld, out Vector2 toWorld, out float segmentLength) == false)
                    continue;

                if (i == startSegmentIndex)
                    remainingDistance += Mathf.Max(0f, segmentLength - startSegmentDistance);
                else
                    remainingDistance += segmentLength;
            }

            return remainingDistance;
        }

        private Vector2 AdvanceAlongAirPath(int startSegmentIndex, float startSegmentDistance, float advanceDistance)
        {
            float remainingAdvance = Mathf.Max(0f, advanceDistance);

            for (int i = startSegmentIndex; i < _segments.Count; i++)
            {
                if (TryGetSegmentWorld(i, out Vector2 fromWorld, out Vector2 toWorld, out float segmentLength) == false)
                    continue;

                float segmentStartDistance = i == startSegmentIndex ? startSegmentDistance : 0f;
                float availableDistance = Mathf.Max(0f, segmentLength - segmentStartDistance);
                if (remainingAdvance <= availableDistance)
                    return EvaluatePointOnSegment(fromWorld, toWorld, segmentLength, segmentStartDistance + remainingAdvance);

                remainingAdvance -= availableDistance;
            }

            return _pathSegmentToWorld;
        }

        private bool TryGetSegmentWorld(int segmentIndex, out Vector2 fromWorld, out Vector2 toWorld, out float segmentLength)
        {
            fromWorld = Vector2.zero;
            toWorld = Vector2.zero;
            segmentLength = 0f;

            if (_segments == null || segmentIndex < 0 || segmentIndex >= _segments.Count)
                return false;

            NavMotionSegment segment = _segments[segmentIndex];
            float skinWidth = _characterActorComponent != null && _characterActorComponent._characterPhysicsController != null
                ? _characterActorComponent._characterPhysicsController.SkinWidth
                : 0f;

            Vector2 skinOffset = Vector2.up * skinWidth;
            fromWorld = (Vector2)_roomPivot + segment._from + skinOffset;
            toWorld = (Vector2)_roomPivot + segment._to + skinOffset;
            segmentLength = Vector2.Distance(fromWorld, toWorld);
            return true;
        }

        private static float ComputeProjectedDistanceOnSegment(Vector2 pointWorld, Vector2 fromWorld, Vector2 toWorld, float segmentLength)
        {
            if (segmentLength <= 0f)
                return 0f;

            Vector2 segmentDirection = (toWorld - fromWorld) / segmentLength;
            float projectedDistance = Vector2.Dot(pointWorld - fromWorld, segmentDirection);
            return Mathf.Clamp(projectedDistance, 0f, segmentLength);
        }

        private static Vector2 EvaluatePointOnSegment(Vector2 fromWorld, Vector2 toWorld, float segmentLength, float segmentDistance)
        {
            if (segmentLength <= 0f)
                return toWorld;

            float normalized = Mathf.Clamp01(segmentDistance / segmentLength);
            return Vector2.Lerp(fromWorld, toWorld, normalized);
        }

        private bool IsAirNavigation()
        {
            CharacterInfo characterInfo = _characterActorComponent != null ? _characterActorComponent._characterInfo : null;
            if (characterInfo == null)
                return false;

            return characterInfo._navigationType == ActorNavigationType.Air;
        }

        private float GetBaseMoveSpeed()
        {
            StatusActorComponent statusActorComponent = _ownerActor.GetActorComponent<StatusActorComponent>();
            return statusActorComponent != null ? statusActorComponent.GetStat(StatusType.MoveSpeed).ToFloat() : 1f;
        }

        private float GetSegmentSpeed(NavMotionSegment segment)
        {
            float length = Vector2.Distance(segment._from, segment._to);
            float duration = Mathf.Max(0.0001f, segment._duration);
            return length / duration;
        }

        private bool TryGetActionSpeedParams(uint actionNameHash, out float speed, out float accTime, out EasingType easing)
        {
            speed = 0f;
            accTime = 0f;
            easing = EasingType.Linear;

            if (!TryGetActionFrameInput(actionNameHash, out FrameMovementInput input))
                return false;

            if (input._mode != FrameMovementMode.AIPath)
                return false;

            float baseSpeed = GetBaseMoveSpeed();
            float targetSpeedRate = input._targetSpeedRate.Resolve(_ownerActor);
            float accTimeValue = input._accTime.Resolve(_ownerActor );

            speed = Mathf.Max(0f, baseSpeed * targetSpeedRate);
            accTime = Mathf.Max(0f, accTimeValue);
            easing = input._accEasingType;
            return true;
        }

        private bool TryGetActionFrameInput(uint actionNameHash, out FrameMovementInput frameInput)
        {
            frameInput = null;

            ActionData actionData = _characterActorComponent != null ? _characterActorComponent._characterInfo?._actionData : null;
            if (actionData == null || actionData._actionStates == null)
                return false;

            if (actionNameHash == 0u)
                return false;

            foreach (ActionStateData state in actionData._actionStates)
            {
                if (state == null || state._nameHash != actionNameHash)
                    continue;

                frameInput = state._movementInput as FrameMovementInput;
                return frameInput != null;
            }

            return false;
        }

        private static float EvaluateSpeed(float fromSpeed, float toSpeed, float accTime, EasingType easing, float elapsed)
        {
            if (accTime <= 0f)
                return toSpeed;

            float t = Mathf.Clamp01(elapsed / accTime);
            float eased = MathEx.Ease(t, easing);
            return Mathf.Lerp(fromSpeed, toSpeed, eased);
        }

        private static float IntegrateDistance(float fromSpeed, float toSpeed, float accTime, EasingType easing, float time)
        {
            if (time <= 0f)
                return 0f;

            float duration = Mathf.Min(time, accTime);
            const int kSteps = 8;
            float dt = duration / kSteps;
            float dist = 0f;

            float prevSpeed = EvaluateSpeed(fromSpeed, toSpeed, accTime, easing, 0f);
            for (int i = 1; i <= kSteps; i++)
            {
                float t = dt * i;
                float curSpeed = EvaluateSpeed(fromSpeed, toSpeed, accTime, easing, t);
                dist += (prevSpeed + curSpeed) * 0.5f * dt;
                prevSpeed = curSpeed;
            }

            if (time > accTime)
                dist += toSpeed * (time - accTime);

            return dist;
        }

        private static float ComputeTimeForDistance(float fromSpeed, float toSpeed, float accTime, EasingType easing, float distance, float maxTime)
        {
            if (distance <= 0f)
                return 0f;

            if (maxTime <= 0f)
                return 0f;

            float total = IntegrateDistance(fromSpeed, toSpeed, accTime, easing, maxTime);
            if (distance >= total)
                return maxTime;

            float low = 0f;
            float high = maxTime;
            for (int i = 0; i < 12; i++)
            {
                float mid = (low + high) * 0.5f;
                float d = IntegrateDistance(fromSpeed, toSpeed, accTime, easing, mid);
                if (d >= distance)
                    high = mid;
                else
                    low = mid;
            }

            return high;
        }
    }
}