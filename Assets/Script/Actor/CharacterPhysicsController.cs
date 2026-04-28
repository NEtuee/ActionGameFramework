using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;
using static GameFramework.PhysicsExtension;

namespace GameFramework
{
    public class CharacterPhysicsController
    {
        public struct MoveResult
        {
            public Vector3 _position;
            public float _blockRate;
            public bool _collided;
            public Vector2 _collisionNormal;
        }

        public enum PhysicsState
        {
            Ground,
            Air
        }

        public Vector3 _position { get; set; } = Vector3.zero;
        public Vector2 _velocity { get; set; } = Vector2.zero;
        public Vector3 _groundNormal { get; private set; } = Vector3.up;
        public ActorID _currentGroundActorId { get; private set; } = ActorID.Invalid;
        public Collider2D _currentGround{get; private set;} = null;

        public float _groundFriction { get; private set; } = 1f;
        public float _rotation
        {
            get => _rotationInner;
            set
            {
                _rotationInner = value;

                float rad = value * Mathf.Deg2Rad;
                _upDirection = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
                if (_upDirection.sqrMagnitude <= Mathf.Epsilon)
                    _upDirection = Vector2.up;
                else
                    _upDirection.Normalize();
            }
        }
        public float _lastMoveBlockRate { get; private set; } = 0f;
        public float _lastYAxisMoveBlockRate { get; private set; } = 0f;
        public bool _lastMoveCollided { get; private set; } = false;
        public Vector2 _lastCollisionNormal { get; private set; } = Vector2.zero;
        public float _groundDistance {get; private set;} = 0f;
        public bool _ignoreCollision {get; set;} = false;
        public bool _ignoreCeil { get; set; } = false;
        public float SkinWidth => kSkinWidth;
        public Vector2 UpDirection => _upDirection;
        public Vector2 DownDirection => -_upDirection;
        public Vector2 RightDirection => new Vector2(_upDirection.y, -_upDirection.x);

        private bool _hasTransitionFloor = false;
        private float _transitionFloorY = 0f;

        public void SetTransitionFloor(float floorY)
        {
            _hasTransitionFloor = true;
            _transitionFloorY = floorY;
        }

        public void ClearTransitionFloor()
        {
            _hasTransitionFloor = false;
        }

        private const float kMinMoveDistance = 0.001f;
        private const float kSkinWidth = 0.015f;
        private const float kMaxStepDownDistance = 0.5f;
        private const float kOneWayPlatformThreshold = 0.1f;
        private const float kCeilingSqueezeCheckDistance = 0.08f;
        private const float kCeilingApproachMinSpeed = 0.01f;
        private const float kMaxWalkAngle = 30f;
        private const float kGroundSelectionDistanceTolerance = 0.03f;
        private const float kGroundSelectionAlignmentTolerance = 0.001f;


        public LayerMask _groundLayer { get; set; } = 1 << LayerMask.NameToLayer("Terrain");
        public LayerMask _oneWayPlatformLayer { get; set; } = 1 << LayerMask.NameToLayer("Platform");
        public bool _isOnPlatform { get { return _currentGround != null && ((1 << _currentGround.gameObject.layer) & _oneWayPlatformLayer) != 0; } }

        private float _capsuleHeight = 2.0f;
        private float _capsuleRadius = 0.5f;
        private bool _debugDraw = false;
        private float _rotationInner = 0f;

        public PhysicsState _physicsState { get; private set; } = PhysicsState.Air;
        private RaycastHit2D[] _manifolds = new RaycastHit2D[10];
        private RaycastHit2D[] _checkGroundHitResult = new RaycastHit2D[10];
        private RaycastHit2D[] _checkCeilingHitResult = new RaycastHit2D[10];
        private PhysicsExtension.HitResult2D[] _overlapResults = new PhysicsExtension.HitResult2D[10];
        private Collider2D[] _overlapColliderResults = new Collider2D[10];
        private readonly HashSet<Collider2D> _ignoredCeilingColliders = new HashSet<Collider2D>();
        private readonly List<Collider2D> _ignoredCeilingRemoveBuffer = new List<Collider2D>();

        private Collider2D _ignorePlatformCollider = null;
        private ActorNavigationType _navigationType = ActorNavigationType.Ground;
        private Vector2 _upDirection = Vector2.up;

        public void SetBodyRotation(float rotationDeg)
        {
            _rotation = rotationDeg;
        }

        public void SetBodyUpDirection(Vector2 upDirection)
        {
            if (upDirection.sqrMagnitude <= Mathf.Epsilon)
                return;

            _upDirection = upDirection.normalized;
            _rotation = Vector2.SignedAngle(Vector2.up, _upDirection);
        }

        public Vector2 GetBodyCenter(Vector3 position)
        {
            return GetCapsuleCenter(position);
        }

        public void GetBodyCapsule(Vector3 position, out Vector2 center, out Vector2 size, out float rotation)
        {
            center = GetCapsuleCenter(position);
            size = new Vector2(_capsuleRadius * 2f, _capsuleHeight);
            rotation = _rotation;
        }

        public OBB2D GetBodyObb(Vector3 position)
        {
            return new OBB2D(GetCapsuleCenter(position), new Vector2(_capsuleRadius, _capsuleHeight * 0.5f), _rotation);
        }

        public void GetBodyAabb(Vector3 position, out Vector2 center, out Vector2 size)
        {
            OBB2D bodyObb = GetBodyObb(position);
            bodyObb.GetCorners(out Vector2 c0, out Vector2 c1, out Vector2 c2, out Vector2 c3);

            Vector2 min = Vector2.Min(Vector2.Min(c0, c1), Vector2.Min(c2, c3));
            Vector2 max = Vector2.Max(Vector2.Max(c0, c1), Vector2.Max(c2, c3));

            center = (min + max) * 0.5f;
            size = max - min;
        }

        public void Initialize(float capsuleHeight, float capsuleRadius, ActorNavigationType navigationType)
        {
            _capsuleRadius = Mathf.Max(0.01f, capsuleRadius);
            _capsuleHeight = Mathf.Max(Mathf.Max(0.01f, capsuleHeight), _capsuleRadius * 2f);
            _navigationType = navigationType;
            SetBodyRotation(0f);

            _physicsState = PhysicsState.Air;
            _currentGround = null;
            _lastMoveBlockRate = 0f;
            _lastYAxisMoveBlockRate = 0f;
            _lastMoveCollided = false;
            _lastCollisionNormal = Vector2.zero;
            _ignorePlatformCollider = null;
            _ignoreCeil = false;
            _debugDraw = false;
            _ignoredCeilingColliders.Clear();
            _hasTransitionFloor = false;
        }

        public void UpdateCeilingIgnoreState()
        {
            if (_ignoreCollision)
            {
                _ignoredCeilingColliders.Clear();
                return;
            }

            PruneIgnoredCeilingColliders(_position);

            if (!IsSqueezedOnGround(_position))
                return;

            if (TryGetCeilingHit(_position, out RaycastHit2D ceilingHit) == false)
                return;

            Collider2D ceilingCollider = ceilingHit.collider;
            if (ceilingCollider == null)
                return;

            if (_ignoredCeilingColliders.Contains(ceilingCollider))
                return;

            if (ShouldIgnoreCeilingCollider(ceilingCollider))
                _ignoredCeilingColliders.Add(ceilingCollider);
        }

        public void MoveDelta(Vector3 deltaPosition)
        {
            Vector2 upDirection = UpDirection;
            Vector2 rightDirection = RightDirection;

            Vector2 deltaVector = deltaPosition;
            Vector3 horizontal = rightDirection * Vector2.Dot(deltaVector, rightDirection);
            Vector3 vertical = upDirection * Vector2.Dot(deltaVector, upDirection);

            MoveResult moveResult = new MoveResult();
            moveResult._position = _position;

            Vector2 combinedNormal = Vector2.zero;

            if(vertical.sqrMagnitude > Mathf.Epsilon)
                moveResult = StepCapsule(vertical, moveResult._position, false);
            
            _lastYAxisMoveBlockRate = moveResult._blockRate;
            if (moveResult._collided)
                combinedNormal += moveResult._collisionNormal;

            bool collided = moveResult._collided;

            if(horizontal.sqrMagnitude > Mathf.Epsilon)
                moveResult = StepCapsule(horizontal, moveResult._position, false);
            
            _lastMoveBlockRate = moveResult._blockRate;
            _lastMoveCollided = collided || moveResult._collided;
            if (moveResult._collided)
                combinedNormal += moveResult._collisionNormal;

            _lastCollisionNormal = combinedNormal.sqrMagnitude > 0.0001f ? combinedNormal.normalized : Vector2.zero;
            _position = moveResult._position;
        }

        public void ApplyPlatformDelta(Vector3 deltaPosition, Collider2D platformCollider)
        {
            if (deltaPosition.sqrMagnitude < Mathf.Epsilon)
                return;

            if (_ignoreCollision)
            {
                _position += deltaPosition;
                return;
            }

            Vector3 startPosition = _position;
            Vector3 direction = deltaPosition.normalized;
            float distance = deltaPosition.magnitude;

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            Vector2 capsuleOrigin = GetCapsuleCenter(startPosition);

            Collider2D prevIgnore = _ignorePlatformCollider;
            _ignorePlatformCollider = platformCollider;

            int hitCount = Physics2D.CapsuleCast(
                capsuleOrigin,
                new Vector2(_capsuleRadius * 2f, _capsuleHeight),
                CapsuleDirection2D.Vertical,
                _rotation,
                direction,
                contactFilter,
                _manifolds,
                distance + kSkinWidth
            );

            RaycastHit2D hit = new RaycastHit2D();
            for (int i = 0; i < hitCount; ++i)
            {
                ref RaycastHit2D currentHit = ref _manifolds[i];
                if (ShouldIgnoreCollision(ref currentHit, startPosition))
                    continue;

                hit = currentHit;
                break;
            }

            _ignorePlatformCollider = prevIgnore;

            if (hit.collider == null)
            {
                _position = startPosition + deltaPosition;
                return;
            }

            float safeDistance = Mathf.Max(0f, hit.distance - kSkinWidth);
            _position = startPosition + direction * safeDistance;
        }

        public void DepenetrateCapsule()
        {
            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            _position = DepenetrateCapsule(_position, contactFilter);
        }

        public void IgnoreCurrentPlatform()
        {
            if (_currentGround != null && (1 << _currentGround.gameObject.layer & _oneWayPlatformLayer) != 0)
            {
                _ignorePlatformCollider = _currentGround;
                ChangePhysicsState(PhysicsState.Air);
            }
        }

        public void UpdatePhysicsState(float deltaTime)
        {
            MoveDelta(_velocity * deltaTime);

            if (UsesWorldTransitionFloor() && _position.y < _transitionFloorY + kSkinWidth)
            {
                _position = new Vector3(_position.x, _transitionFloorY + kSkinWidth, _position.z);
                float verticalSpeed = Vector2.Dot(_velocity, DownDirection);
                if (verticalSpeed > 0f)
                    _velocity -= DownDirection * verticalSpeed;
                if (_physicsState == PhysicsState.Air)
                    ChangePhysicsState(PhysicsState.Ground);
            }

            switch (_physicsState)
            {
                case PhysicsState.Air:
                    UpdateInAir(deltaTime);
                    break;
                case PhysicsState.Ground:
                    UpdateOnGround();
                    break;
                default:
                    break;
            }

            PruneIgnoredCeilingColliders(_position);
        }

        public void ChangePhysicsState(PhysicsState physicsState)
        {
            if (physicsState == PhysicsState.Ground && IsGroundNavigation() == false)
                return;

            switch (_physicsState)
            {
                case PhysicsState.Air:
                    _ignorePlatformCollider = null;
                    break;
                case PhysicsState.Ground:
                    _currentGround = null;
                    _currentGroundActorId = ActorID.Invalid;

                    _groundFriction = 1f;
                    _groundNormal = UpDirection;
                    break;
                default:
                    break;
            }

            _physicsState = physicsState;

            switch (_physicsState)
            {
                case PhysicsState.Air:
                    break;
                case PhysicsState.Ground:
                    _groundDistance = 0f;
                    UpdateGroundFriction();
                    break;
                default:
                    break;
            }

        }

        private bool IsGroundNavigation()
        {
            return _navigationType == ActorNavigationType.Ground;
        }

        private bool UseCenteredCapsulePivot()
        {
            return _navigationType == ActorNavigationType.Air;
        }

        private bool UsesWorldTransitionFloor()
        {
            return _hasTransitionFloor && IsWorldVerticalOrientation();
        }

        private bool IsWorldVerticalOrientation()
        {
            return Mathf.Abs(_upDirection.x) <= 0.01f && _upDirection.y >= 0.99f;
        }

        private bool IsWalkableNormal(Vector2 normal)
        {
            return Vector2.Angle(UpDirection, normal) <= kMaxWalkAngle;
        }

        private Vector2 GetCapsuleCenter(Vector3 position)
        {
            if (UseCenteredCapsulePivot())
                return position;

            return position + ((Vector3)UpDirection * _capsuleHeight * 0.5f);
        }

        private Vector2 GetGroundCheckCapsuleCenter(Vector3 position)
        {
            if (UseCenteredCapsulePivot())
                return position + ((Vector3)DownDirection * kSkinWidth);

            return position + ((Vector3)UpDirection * (_capsuleHeight * 0.5f - kSkinWidth));
        }

        private void UpdateOnGround()
        {
            _position = StepDown(_position);

            if (UpdateGround(out float groundDistance, out Vector3 groundNormal))
            {
                _groundNormal = groundNormal;
                UpdateGroundFriction();
            }
            else if (UsesWorldTransitionFloor() && _position.y <= _transitionFloorY + kSkinWidth)
            {
                _groundNormal = UpDirection;
            }
            else
            {
                ChangePhysicsState(PhysicsState.Air);
            }
        }

        private void UpdateGroundFriction()
        {
            Vector3 tileCheckPosition = _position - _groundNormal * (kSkinWidth + 0.5f);
            GizmoHelper.Instance.DrawArrow(_position, tileCheckPosition, Color.magenta, 0f);

            _groundFriction = GameMaster.Instance._worldMapManager.GetTileFriction(tileCheckPosition, out bool hasAnyTile);
            if(hasAnyTile == false && _physicsState == PhysicsState.Ground)
                _groundFriction = 1f;
        }

        private bool UpdateGround(out float groundDistance, out Vector3 groundNormal)
        {
            Collider2D collider2D = null;
            bool groundCheck = CheckGround(_position, out collider2D, out groundDistance, out groundNormal);
            if(_currentGround != collider2D)
            {
                if(collider2D != null && collider2D.TryGetComponent<GimmickActor>(out var gimmickActor))
                    _currentGroundActorId = gimmickActor._actorId;
                else
                    _currentGroundActorId = ActorID.Invalid;
            }

            _currentGround = collider2D;
            if(_currentGround == null)
                _currentGroundActorId = ActorID.Invalid;

            return groundCheck;
        }

        private bool CheckGround(Vector3 position, out Collider2D collider, out float groundDistance, out Vector3 groundNormal)
        {
            const float kMaxGroundDistance = 10f;
            return CheckGround(position, kMaxGroundDistance, out collider, out groundDistance, out groundNormal);
        }

        public bool CheckGround(Vector3 position, float maxDistance, out Collider2D collider, out float groundDistance, out Vector3 groundNormal)
        {
            groundDistance = float.MaxValue;

            Vector2 capsuleOrigin = GetGroundCheckCapsuleCenter(position);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            int hitCount = Physics2D.CapsuleCast(capsuleOrigin, new Vector2(_capsuleRadius * 2f, _capsuleHeight), CapsuleDirection2D.Vertical, _rotation, DownDirection, contactFilter, _checkGroundHitResult, maxDistance);

            collider = null;
            groundNormal = UpDirection;

            // 첫 번째 유효한 hit로 groundDistance를 기록하되,
            // steep surface(> kMaxWalkAngle)는 건너뛰고 walkable surface를 찾는다
            bool groundDistanceSet = false;
            RaycastHit2D selectedWalkableHit = new RaycastHit2D();
            if (TryGetStableWalkableHit(_checkGroundHitResult, hitCount, position, out selectedWalkableHit, out float firstValidDistance))
            {
                groundDistance = selectedWalkableHit.distance - kSkinWidth;
                groundDistanceSet = true;

                if (selectedWalkableHit.distance < kSkinWidth)
                {
                    collider = selectedWalkableHit.collider;
                    groundNormal = selectedWalkableHit.normal;
                    return true;
                }
            }
            else if (firstValidDistance < float.MaxValue)
            {
                groundDistance = firstValidDistance;
                groundDistanceSet = true;
            }

            if (!groundDistanceSet)
            {
                if (UsesWorldTransitionFloor())
                {
                    float distToFloor = position.y - (_transitionFloorY + kSkinWidth);
                    distToFloor = Mathf.Max(0f, distToFloor);

                    if (distToFloor <= maxDistance)
                        groundDistance = distToFloor - kSkinWidth;

                    if (distToFloor < kSkinWidth)
                        return true;
                }
                return false;
            }

            if (UsesWorldTransitionFloor())
            {
                float distToFloor = position.y - (_transitionFloorY + kSkinWidth);
                distToFloor = Mathf.Max(0f, distToFloor);
                
                if (distToFloor <= maxDistance)
                    groundDistance = Mathf.Min(groundDistance, distToFloor - kSkinWidth);

                if (distToFloor < kSkinWidth)
                {
                    collider = null;
                    return true;
                }
            }

            return false;
        }

        public bool TryGetSurfaceHit(Vector3 position, Vector2 direction, float distance, out RaycastHit2D surfaceHit)
        {
            surfaceHit = new RaycastHit2D();

            if (_ignoreCollision)
                return false;

            if (direction.sqrMagnitude <= Mathf.Epsilon || distance <= 0f)
                return false;

            Vector2 castDirection = direction.normalized;
            Vector2 capsuleOrigin = GetCapsuleCenter(position);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            int hitCount = Physics2D.CapsuleCast(
                capsuleOrigin,
                new Vector2(_capsuleRadius * 2f, _capsuleHeight),
                CapsuleDirection2D.Vertical,
                _rotation,
                castDirection,
                contactFilter,
                _manifolds,
                distance + kSkinWidth
            );

            for (int i = 0; i < hitCount; ++i)
            {
                ref RaycastHit2D currentHit = ref _manifolds[i];
                if (ShouldIgnoreCollision(ref currentHit, position))
                    continue;

                surfaceHit = currentHit;
                return true;
            }

            return false;
        }

        private bool TryGetStableWalkableHit(RaycastHit2D[] hits, int hitCount, Vector3 position, out RaycastHit2D selectedHit, out float firstValidDistance)
        {
            selectedHit = new RaycastHit2D();
            firstValidDistance = float.MaxValue;

            if (IsWorldVerticalOrientation())
            {
                for (int i = 0; i < hitCount; ++i)
                {
                    ref RaycastHit2D currentHit = ref hits[i];
                    if (ShouldIgnoreCollision(ref currentHit, position))
                        continue;

                    if (firstValidDistance == float.MaxValue)
                        firstValidDistance = currentHit.distance - kSkinWidth;

                    if (IsWalkableNormal(currentHit.normal) == false)
                        continue;

                    selectedHit = currentHit;
                    return true;
                }

                return false;
            }

            float bestDistance = float.MaxValue;
            float bestAlignment = -1f;
            bool bestIsCurrentGround = false;

            Vector2 referenceUp = UpDirection.sqrMagnitude <= Mathf.Epsilon ? Vector2.up : UpDirection;
            for (int i = 0; i < hitCount; ++i)
            {
                ref RaycastHit2D currentHit = ref hits[i];
                if (ShouldIgnoreCollision(ref currentHit, position))
                    continue;

                if (firstValidDistance == float.MaxValue)
                    firstValidDistance = currentHit.distance - kSkinWidth;

                if (IsWalkableNormal(currentHit.normal) == false)
                    continue;

                float currentDistance = currentHit.distance;
                float currentAlignment = Vector2.Dot(currentHit.normal.normalized, referenceUp);
                bool isCurrentGround = currentHit.collider != null && currentHit.collider == _currentGround;

                if (selectedHit.collider == null)
                {
                    selectedHit = currentHit;
                    bestDistance = currentDistance;
                    bestAlignment = currentAlignment;
                    bestIsCurrentGround = isCurrentGround;
                    continue;
                }

                bool isClearlyCloser = currentDistance + kGroundSelectionDistanceTolerance < bestDistance;
                bool isSimilarDistance = Mathf.Abs(currentDistance - bestDistance) <= kGroundSelectionDistanceTolerance;
                bool hasBetterAlignment = currentAlignment > bestAlignment + kGroundSelectionAlignmentTolerance;
                bool shouldPreferCurrentGround = isSimilarDistance && isCurrentGround && bestIsCurrentGround == false && currentAlignment >= bestAlignment - kGroundSelectionAlignmentTolerance;

                if (isClearlyCloser || (isSimilarDistance && (hasBetterAlignment || shouldPreferCurrentGround)))
                {
                    selectedHit = currentHit;
                    bestDistance = currentDistance;
                    bestAlignment = currentAlignment;
                    bestIsCurrentGround = isCurrentGround;
                }
            }

            return selectedHit.collider != null;
        }

        private void UpdateInAir(float deltaTime)
        {
            bool groundCheck = UpdateGround(out float groundDistance, out Vector3 groundNormal);

            if (groundCheck)
            {
                if(_ignoreCollision == false && Vector2.Dot(_velocity, DownDirection) >= 0f)
                {
                    _groundNormal = groundNormal;
                    ChangePhysicsState(PhysicsState.Ground);
                }
            }

            _groundDistance = groundDistance;
        }

        private MoveResult StepCapsule(in Vector2 deltaPosition, in Vector3 currentPosition, bool blockWalk)
        {
            MoveResult moveResult = new MoveResult();
            moveResult._position = currentPosition;
            moveResult._blockRate = 0f;

            if (deltaPosition.sqrMagnitude < Mathf.Epsilon)
                return moveResult;
            
            if(_ignoreCollision)
            {
                moveResult._position = currentPosition + (Vector3)deltaPosition;
                return moveResult;
            }

            Vector3 position = currentPosition;
            Vector3 remainDelta = deltaPosition;

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

#if UNITY_EDITOR
            int iteration = 0;
#endif
            int zeroProgressCount = 0;
            while (remainDelta.sqrMagnitude > kMinMoveDistance * kMinMoveDistance)
            {
#if UNITY_EDITOR
                if (iteration++ > 100)
                {
                    DebugUtill.Assert(false, "Too many iterations in StepCapsule");
                    break;
                }
#endif

                Vector3 direction = remainDelta.normalized;
                float distance = remainDelta.magnitude;

                Vector2 capsuleOrigin = GetCapsuleCenter(position);
                int hitCount = Physics2D.CapsuleCast(capsuleOrigin, new Vector2(_capsuleRadius * 2f, _capsuleHeight), CapsuleDirection2D.Vertical, _rotation, direction, contactFilter, _manifolds, distance + kSkinWidth);

#if UNITY_EDITOR
                if (_debugDraw)
                    GizmoHelper.Instance.DrawCapsuleCast2D(capsuleOrigin, new Vector2(_capsuleRadius * 2f, _capsuleHeight), CapsuleDirection2D.Vertical, _rotation, direction, distance, Color.yellow, hitCount, _manifolds);
#endif

                RaycastHit2D hit = new RaycastHit2D();
                for (int i = 0; i < hitCount; ++i)
                {
                    ref RaycastHit2D currentHit = ref _manifolds[i];
                    if (ShouldIgnoreCollision(ref currentHit, position))
                        continue;

                    hit = currentHit;
                    break;
                }

                if (hit.collider == null)
                {
                    moveResult._position = position + remainDelta;
                    return moveResult;
                }

                moveResult._collided = true;
                moveResult._collisionNormal = hit.normal;
                Vector3 hitNormal = new Vector3(hit.normal.x, hit.normal.y, 0f);

                float safeDistance = Mathf.Max(0f, hit.distance - kSkinWidth);
                Vector3 moveVector = direction * safeDistance;
                position += moveVector;

                if (safeDistance <= Mathf.Epsilon)
                    zeroProgressCount++;
                else
                    zeroProgressCount = 0;

                if (zeroProgressCount >= 3)
                {
                    moveResult._blockRate = 1f;
                    moveResult._position = position;
                    break;
                }

                float remainingDistance = distance - safeDistance;
                float normalDot = Vector3.Dot(direction, hitNormal);
                if (normalDot < -0.99f)
                {
                    moveResult._blockRate = 1f;
                    moveResult._position = position;
                    break;
                }

                if (IsWalkableNormal(hit.normal))
                {
                    if (blockWalk)
                    {
                        moveResult._blockRate = 1f;
                        break;
                    }

                    // 수직 하향 이동이 walkable slope에 부딪힌 경우, 경사면을 따라 미끄러지지 않도록 흡수
                    Vector2 direction2 = direction;
                    bool isDownwardMove = Vector2.Dot(direction2, DownDirection) > 0.9f && Mathf.Abs(Vector2.Dot(direction2, RightDirection)) < 0.1f;
                    if (isDownwardMove)
                    {
                        moveResult._position = position;
                        return moveResult;
                    }

                    Vector2 slopeDirection = new Vector2(-hit.normal.y, hit.normal.x).normalized;
                    if (Vector2.Dot(direction2, slopeDirection) < 0f)
                        slopeDirection = -slopeDirection;

                    remainDelta = slopeDirection * remainingDistance;

#if UNITY_EDITOR
                    if (_debugDraw)
                    {
                        GizmoHelper.Instance.DrawArrow(position, position + remainDelta, Color.green, 0.1f);
                        GizmoHelper.Instance.DrawArrow(hit.point, (Vector3)hit.point + hitNormal * 0.5f, Color.cyan);
                    }
#endif
                }
                else
                {
                    Vector3 remainingVelocity = direction * remainingDistance;
                    remainDelta = remainingVelocity - hitNormal * Vector3.Dot(remainingVelocity, hitNormal);

                    // 순수 수평 이동이 가파른 표면에 충돌 시, 수직 상향 성분 제거
                    // → 수평 이동으로 인한 경사면 타고 올라감 방지 (WallStick 등)
                    bool isHorizontalMove = Mathf.Abs(Vector2.Dot((Vector2)direction, UpDirection)) < 0.1f;
                    if (isHorizontalMove)
                    {
                        float remainUpComponent = Vector2.Dot((Vector2)remainDelta, UpDirection);
                        if (remainUpComponent > 0f)
                            remainDelta -= (Vector3)(UpDirection * remainUpComponent);
                    }

                    // 벽에 밀착 상태(safeDistance ≈ 0)에서 슬라이드 시,
                    // 법선 방향으로 미세 분리하여 다음 캐스트의 즉시 재히트 방지
                    if (safeDistance <= Mathf.Epsilon)
                        position += hitNormal * kSkinWidth;

#if UNITY_EDITOR
                    if (_debugDraw)
                    {
                        GizmoHelper.Instance.DrawArrow(position, position + remainDelta, Color.blue, 0.1f);
                        GizmoHelper.Instance.DrawArrow(hit.point, (Vector3)hit.point + hitNormal * 0.5f, Color.red);
                    }
#endif
                }
            }

            moveResult._position = position;
            return moveResult;
        }

        private Vector3 DepenetrateCapsule(Vector3 position, ContactFilter2D contactFilter)
        {
            if(_ignoreCollision)
                return position;

            const int maxDepenetrationIterations = 5;
            const float depenetrationOffset = 0.0f;
            Vector2 capsuleSize = new Vector2((_capsuleRadius + depenetrationOffset) * 2f, _capsuleHeight + depenetrationOffset * 2f);
            Vector2 capsuleOrigin = GetCapsuleCenter(position);
            
            for (int i = 0; i < maxDepenetrationIterations; i++)
            {
                int overlapCount = PhysicsExtension.OverlapCapsuleToRaycastHit(capsuleOrigin, capsuleSize, CapsuleDirection2D.Vertical, _rotation, contactFilter, _overlapColliderResults, _overlapResults);
                if (overlapCount == 0)
                    break;

                bool depenetrated = false;
                Vector3 totalSeparation = Vector3.zero;

                for (int j = 0; j < overlapCount; j++)
                {
                    ref PhysicsExtension.HitResult2D hitResult = ref _overlapResults[j];
                    if (hitResult._collider == null)
                        continue;

                    if (ShouldIgnoreCollisionCollider(hitResult._collider, position))
                        continue;

                    Vector2 direction;
                    float distance;

                    bool hasPenetration = CalculateCapsulePenetration(
                        capsuleOrigin,
                        capsuleSize,
                        hitResult._collider,
                        out direction,
                        out distance
                    );

                    if (hasPenetration && distance < 0f)
                    {
                        Vector3 separationVector = direction * (Mathf.Abs(distance));

                        // Ground 상태에서 walkable slope와의 겹침 해소 시,
                        // 수평 성분을 제거하여 경사면 미끄러짐 방지
                        if (_physicsState == PhysicsState.Ground)
                        {
                            if (IsWalkableNormal(separationVector.normalized))
                            {
                                float upComponent = Mathf.Abs(Vector2.Dot(separationVector, UpDirection));
                                separationVector = UpDirection * upComponent;
                            }
                        }

                        totalSeparation += separationVector;
                        depenetrated = true;

#if UNITY_EDITOR
                        if (_debugDraw)
                            GizmoHelper.Instance.DrawArrow(capsuleOrigin, (Vector3)capsuleOrigin + separationVector, Color.magenta);
#endif
                    }

                    break;
                }

                if (depenetrated)
                {
                    position += totalSeparation;
                    capsuleOrigin = GetCapsuleCenter(position);
                }
                else
                {
                    break;
                }
            }

            return position;
        }

        private Vector3 StepDown(Vector3 currentPosition)
        {
            Vector3 resultPosition = currentPosition;
            Vector2 capsuleOrigin = GetGroundCheckCapsuleCenter(currentPosition);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            int hitCount = Physics2D.CapsuleCast(
                capsuleOrigin,
                new Vector2(_capsuleRadius * 2f, _capsuleHeight),
                CapsuleDirection2D.Vertical,
                _rotation,
                DownDirection,
                contactFilter,
                _manifolds,
                kMaxStepDownDistance
            );

#if UNITY_EDITOR
            if (_debugDraw)
            {
                GizmoHelper.Instance.DrawCapsuleCast2D(
                    capsuleOrigin,
                    new Vector2(_capsuleRadius * 2f, _capsuleHeight),
                    CapsuleDirection2D.Vertical,
                    _rotation,
                    DownDirection,
                    kMaxStepDownDistance,
                    new Color(1f, 0.5f, 0f),
                    hitCount,
                    _manifolds
                );
            }
#endif

            if (hitCount > 0)
            {
                RaycastHit2D hit = new RaycastHit2D();
                TryGetStableWalkableHit(_manifolds, hitCount, currentPosition, out hit, out float _);

                if (hit.collider == null)
                    return resultPosition;

                Vector3 hitNormal = new Vector3(hit.normal.x, hit.normal.y, 0f);

                {
                    if (hit.distance > 0f)
                    {
                        float snapDistance = Mathf.Max(0f, hit.distance);
                        resultPosition = currentPosition + (Vector3)(DownDirection * snapDistance);
                        if(UsesWorldTransitionFloor())
                            resultPosition.y = Mathf.Max(resultPosition.y, _transitionFloorY + kSkinWidth);

#if UNITY_EDITOR
                        if (_debugDraw)
                        {
                            GizmoHelper.Instance.DrawArrow(
                                currentPosition,
                                resultPosition,
                                new Color(0f, 1f, 0.5f),
                                0.1f
                            );
                        }
#endif
                    }
                }
            }

            return resultPosition;
        }

        private bool CalculateCapsulePenetration(Vector2 capsuleOrigin, Vector2 capsuleSize, Collider2D collider, out Vector2 direction, out float distance)
        {
            direction = Vector2.zero;
            distance = 0f;

            float capsuleRadius = capsuleSize.x * 0.5f;
            float capsuleHeight = capsuleSize.y;
            
            float halfHeight = (capsuleHeight - capsuleSize.x) * 0.5f;
            Vector2 topPoint = capsuleOrigin + UpDirection * halfHeight;
            Vector2 bottomPoint = capsuleOrigin - UpDirection * halfHeight;

            Vector2 closestPointOnCollider = collider.ClosestPoint(capsuleOrigin);
            float minDistanceToCollider = float.MaxValue;

            const int samples = 5;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                Vector2 samplePoint = Vector2.Lerp(bottomPoint, topPoint, t);
                Vector2 closestPoint = collider.ClosestPoint(samplePoint);
                float dist = Vector2.Distance(samplePoint, closestPoint);

                if (dist < minDistanceToCollider)
                {
                    minDistanceToCollider = dist;
                    closestPointOnCollider = closestPoint;
                }
            }

            Vector2 lineDirection = topPoint - bottomPoint;
            float lineLength = lineDirection.magnitude;
            
            if (lineLength > Mathf.Epsilon)
            {
                lineDirection /= lineLength;
                Vector2 toClosest = closestPointOnCollider - bottomPoint;
                float projection = Vector2.Dot(toClosest, lineDirection);
                projection = Mathf.Clamp(projection, 0f, lineLength);
                
                Vector2 hitPosition = bottomPoint + lineDirection * projection;
                Vector2 toCenter = hitPosition - closestPointOnCollider;
                float distanceToSurface = toCenter.magnitude;

                if (distanceToSurface < capsuleRadius)
                {
                    if (distanceToSurface > Mathf.Epsilon)
                    {
                        direction = toCenter.normalized;
                        distance = distanceToSurface - capsuleRadius;

#if UNITY_EDITOR
                        if(_debugDraw)
                        {
                            GizmoHelper.Instance.DrawCircle(hitPosition, 0.05f, Color.yellow);
                            GizmoHelper.Instance.DrawCircle(closestPointOnCollider, 0.05f, Color.red);
                        }
#endif
                        return true;
                    }
                    else
                    {
                        Vector2 colliderCenter = collider.bounds.center;
                        Vector2 awayFromCenter = hitPosition - colliderCenter;
                        
                        if (awayFromCenter.sqrMagnitude > Mathf.Epsilon)
                            direction = awayFromCenter.normalized;
                        else
                            direction = UpDirection;
                        
                        distance = -capsuleRadius;
                        return true;
                    }
                }
            }
            else
            {
                Vector2 toCenter = capsuleOrigin - closestPointOnCollider;
                float distanceToSurface = toCenter.magnitude;

                if (distanceToSurface < capsuleRadius)
                {
                    if (distanceToSurface > Mathf.Epsilon)
                        direction = toCenter.normalized;
                    else
                        direction = UpDirection;
                    
                    distance = distanceToSurface - capsuleRadius;
                    return true;
                }
            }

            return false;
        }

        private bool ShouldIgnoreCollision(ref RaycastHit2D hit, Vector3 characterPosition)
        {
            if (hit.collider == null)
                return true;

            if (_ignoredCeilingColliders.Contains(hit.collider))
                return true;

            if (_ignorePlatformCollider == hit.collider)
                return true;

            if (ShouldIgnoreCeilTerrain(ref hit, characterPosition))
                return true;

            if (ShouldIgnoreOneWayPlatform(ref hit, characterPosition))
                return true;

            return false;
        }

        private bool ShouldIgnoreCollisionCollider(Collider2D collider, Vector3 characterPosition)
        {
            if (collider == null)
                return true;

            if (_ignoredCeilingColliders.Contains(collider))
                return true;

            if (_ignorePlatformCollider == collider)
                return true;

            if (ShouldIgnoreCeilTerrainCollider(collider, characterPosition))
                return true;

            if (ShouldIgnoreOneWayPlatformCollider(collider, characterPosition))
                return true;

            return false;
        }

        private bool ShouldIgnoreCeilTerrain(ref RaycastHit2D hit, Vector3 characterPosition)
        {
            if (!_ignoreCeil)
                return false;

            if (IsWorldVerticalOrientation() == false)
                return false;

            if (hit.collider == null)
                return false;

            int hitLayer = hit.collider.gameObject.layer;
            bool isGroundLayer = ((1 << hitLayer) & _groundLayer) != 0;
            if (!isGroundLayer)
                return false;

            float characterBottom = characterPosition.y;
            float terrainTop = hit.point.y;//Mathf.Max(hit.point.y, hit.collider.bounds.max.y);
            return characterBottom < terrainTop - kOneWayPlatformThreshold;
        }

        private bool ShouldIgnoreCeilTerrainCollider(Collider2D collider, Vector3 characterPosition)
        {
            if (!_ignoreCeil)
                return false;

            if (IsWorldVerticalOrientation() == false)
                return false;

            if (collider == null)
                return false;

            int hitLayer = collider.gameObject.layer;
            bool isGroundLayer = ((1 << hitLayer) & _groundLayer) != 0;
            if (!isGroundLayer)
                return false;

            float characterBottom = characterPosition.y;
            float terrainTop = collider.bounds.max.y;
            return characterBottom < terrainTop - kOneWayPlatformThreshold;
        }

        private bool IsSqueezedOnGround(Vector3 position)
        {
            if (_physicsState == PhysicsState.Ground)
                return true;

            if (CheckGround(position, kCeilingSqueezeCheckDistance, out Collider2D _, out float groundDistance, out Vector3 _))
                return groundDistance <= kCeilingSqueezeCheckDistance;

            return false;
        }

        private bool TryGetCeilingHit(Vector3 position, out RaycastHit2D ceilingHit)
        {
            ceilingHit = new RaycastHit2D();

            Vector2 capsuleOrigin = GetCapsuleCenter(position);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            int hitCount = Physics2D.CapsuleCast(
                capsuleOrigin,
                new Vector2(_capsuleRadius * 2f, _capsuleHeight),
                CapsuleDirection2D.Vertical,
                _rotation,
                UpDirection,
                contactFilter,
                _checkCeilingHitResult,
                kCeilingSqueezeCheckDistance
            );

            if (hitCount == 0)
                return false;

            for (int i = 0; i < hitCount; ++i)
            {
                ref RaycastHit2D currentHit = ref _checkCeilingHitResult[i];
                if (currentHit.collider == null)
                    continue;

                if (ShouldIgnoreCollision(ref currentHit, position))
                    continue;

                if (Vector2.Dot(currentHit.normal, UpDirection) > -0.25f)
                    continue;

                ceilingHit = currentHit;
                return true;
            }

            return false;
        }

        private bool ShouldIgnoreCeilingCollider(Collider2D collider)
        {
            if (collider == null)
                return false;

            return true;

            // Rigidbody2D rb = collider.attachedRigidbody;
            // if (rb == null)
            //     return false;

            // if (rb.bodyType == RigidbodyType2D.Static)
            //     return false;

            // return rb.linearVelocity.y <= -kCeilingApproachMinSpeed;
        }

        private void PruneIgnoredCeilingColliders(Vector3 position)
        {
            if (_ignoredCeilingColliders.Count == 0)
                return;

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(_groundLayer | _oneWayPlatformLayer);

            Vector2 capsuleOrigin = GetCapsuleCenter(position);
            Vector2 capsuleSize = new Vector2(_capsuleRadius * 2f, _capsuleHeight);

            int overlapCount = Physics2D.OverlapCapsule(
                capsuleOrigin,
                capsuleSize,
                CapsuleDirection2D.Vertical,
                _rotation,
                contactFilter,
                _overlapColliderResults
            );

            if (overlapCount == 0)
            {
                _ignoredCeilingColliders.Clear();
                return;
            }

            _ignoredCeilingRemoveBuffer.Clear();
            foreach (Collider2D ignored in _ignoredCeilingColliders)
            {
                if (ignored == null)
                {
                    _ignoredCeilingRemoveBuffer.Add(ignored);
                    continue;
                }

                bool stillOverlapping = false;
                for (int i = 0; i < overlapCount; i++)
                {
                    if (_overlapColliderResults[i] == ignored)
                    {
                        stillOverlapping = true;
                        break;
                    }
                }

                if (!stillOverlapping)
                    _ignoredCeilingRemoveBuffer.Add(ignored);
            }

            for (int i = 0; i < _ignoredCeilingRemoveBuffer.Count; i++)
            {
                Collider2D collider = _ignoredCeilingRemoveBuffer[i];
                _ignoredCeilingColliders.Remove(collider);
            }
        }

        private bool ShouldIgnoreOneWayPlatform(ref RaycastHit2D hit, Vector3 characterPosition)
        {
            if (hit.collider == null || _ignorePlatformCollider == hit.collider)
                return true;

            if (IsWorldVerticalOrientation() == false)
                return false;

            int hitLayer = hit.collider.gameObject.layer;
            bool isOneWayLayer = ((1 << hitLayer) & _oneWayPlatformLayer) != 0;

            if (!isOneWayLayer)
                return false;

            float characterBottom = characterPosition.y;
            float platformTop = hit.point.y;
            float platformBoundsTop = hit.collider.bounds.max.y;

            platformTop = Mathf.Max(platformTop, platformBoundsTop);

            bool isAbovePlatform = characterBottom >= platformTop - kOneWayPlatformThreshold;
            bool isMovingDown = _velocity.y <= 0f;

            if (isAbovePlatform)
            {
                return !isMovingDown;
            }
            else
            {
                return true;
            }
        }

        private bool ShouldIgnoreOneWayPlatformCollider(Collider2D collider, Vector3 characterPosition)
        {
            if (collider == null || _ignorePlatformCollider == collider)
                return true;

            if (IsWorldVerticalOrientation() == false)
                return false;

            int hitLayer = collider.gameObject.layer;
            bool isOneWayLayer = ((1 << hitLayer) & _oneWayPlatformLayer) != 0;
            
            if (!isOneWayLayer)
                return false;

            float characterBottom = characterPosition.y;
            float platformTop = collider.bounds.max.y;

            bool isAbovePlatform = characterBottom >= platformTop - kOneWayPlatformThreshold;

            return !isAbovePlatform;
        }

    }

}