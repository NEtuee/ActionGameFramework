using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GameFramework
{
    // [DisallowMultipleComponent]
    public class TriggerComponent : MonoBehaviour
    {
        public uint _triggerKey => _triggerKeyHash;

        [SerializeField] private uint _triggerKeyHash = 0;

#if UNITY_EDITOR
        [SerializeField] private string _triggerKeyString;
#endif

        [SerializeField] private bool _useUpdateTypeFilter = false;
        [SerializeField] private ActorControlType _targetUpdateType = ActorControlType.Input;

        [SerializeField] private bool _usePhysicsCast = false;
        [SerializeField] private LayerMask _physicsCastLayerMask = ~0;

        [SerializeField] private bool _useSweep = false;

        [SerializeField] private Vector2 _offset = Vector2.zero;
        [Min(0f)]
        [SerializeField] private Vector2 _size = Vector2.one;

        public event Action<ActorBase, uint, SweepContactResult2D> OnEnter;
        public event Action<ActorBase, uint, SweepContactResult2D> OnStay;
        public event Action<ActorBase, uint, SweepContactResult2D> OnExit;

        private ActorBase _ownerActor;

        private HashSet<ActorID> _overlappingActorIds = new HashSet<ActorID>();
        private HashSet<ActorID> _frameOverlappingActorIds = new HashSet<ActorID>();

        private HashSet<int> _overlappingColliderIds = new HashSet<int>();
        private HashSet<int> _frameOverlappingColliderIds = new HashSet<int>();

        public bool _manualUpdate{get; set;} = false;

        public uint TriggerKeyHash => _triggerKeyHash;
        public Vector2 Offset => _offset;
        public Vector2 Size => _size;

        public bool UseUpdateTypeFilter => _useUpdateTypeFilter;
        public ActorControlType TargetUpdateType => _targetUpdateType;
        public IReadOnlyCollection<ActorID> OverlappingActorIds => _overlappingActorIds;
        public int CurrentOverlapCount => _overlappingActorIds.Count + _overlappingColliderIds.Count;
        protected ActorBase OwnerActor => _ownerActor;

        private const int kPhysicsHitBufferSize = 4;
        private static readonly Collider2D[] _physicsHitBuffer = new Collider2D[kPhysicsHitBufferSize];
        private static readonly RaycastHit2D[] _physicsRaycastBuffer = new RaycastHit2D[kPhysicsHitBufferSize];

        private OBB2D _prevOBB;
        private bool _hasPrevOBB = false;
        private ContactFilter2D _physicsContactFilter;
        private bool _physicsFilterDirty = true;
        private AllyInfo _allyInfo = null;

        private struct TriggerHitEntry
        {
            public ActorBase actor;
            public SweepContactResult2D contactResult;
            public float sortKey; // sweep: toi, non-sweep: sqrDistance
        }

        private readonly List<TriggerHitEntry> _hitEntries = new List<TriggerHitEntry>(8);

        private static int CompareTriggerHitEntry(TriggerHitEntry a, TriggerHitEntry b)
        {
            return a.sortKey.CompareTo(b.sortKey);
        }

        public void SetOwnerActor(ActorBase ownerActor)
        {
            _ownerActor = ownerActor;
        }

        public void SetAllyInfo(AllyInfo allyInfo)
        {
            _allyInfo = allyInfo;
        }

        public void Initialize()
        {
            _overlappingActorIds.Clear();
            _frameOverlappingActorIds.Clear();
            _overlappingColliderIds.Clear();
            _frameOverlappingColliderIds.Clear();
            _hasPrevOBB = false;
            _physicsFilterDirty = true;
            _manualUpdate = false;
        }

        public Bounds GetWorldBounds()
        {
            // Axis-aligned world bounds for a potentially-rotated local rect.
            Vector3 centerWorld3 = transform.TransformPoint(new Vector3(_offset.x, _offset.y, 0f));
            Vector2 centerWorld = new Vector2(centerWorld3.x, centerWorld3.y);

            Vector3 lossy = transform.lossyScale;
            Vector2 scale = new Vector2(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
            Vector2 halfSize = Vector2.Scale(_size * 0.5f, scale);

            Vector2 right = ((Vector2)transform.right).normalized;
            Vector2 up = ((Vector2)transform.up).normalized;

            Vector2 extents = new Vector2(
                Mathf.Abs(right.x) * halfSize.x + Mathf.Abs(up.x) * halfSize.y,
                Mathf.Abs(right.y) * halfSize.x + Mathf.Abs(up.y) * halfSize.y
            );

            Vector3 sizeWorld3 = new Vector3(extents.x * 2f, extents.y * 2f, 0.001f);
            return new Bounds(new Vector3(centerWorld.x, centerWorld.y, centerWorld3.z), sizeWorld3);
        }

        private void LateUpdate()
        {
            if(_manualUpdate)
                return;

            if (!Application.isPlaying)
                return;

            if (GameMaster.Instance == null || GameMaster.Instance._actorManager == null)
                return;

            UpdateOverlaps();
        }

        public void UpdateOverlaps()
        {
            _frameOverlappingActorIds.Clear();
            _frameOverlappingColliderIds.Clear();

            OBB2D triggerOBB = GetTriggerOBB();

            // sweep 사용 + 이전 프레임 캐시 존재 + 실제 이동이 있을 때만 sweep
            bool doSweep = _useSweep && _hasPrevOBB && !IsSameOBB(in _prevOBB, in triggerOBB);

            // broad phase
            List<ActorBase> candidates;
            if (doSweep)
            {
                // 현재/이전 OBB의 AABB를 직접 계산 (GetCorners 호출 회피)
                ComputeAABBDirect(in triggerOBB, out Vector2 curMin, out Vector2 curMax);
                ComputeAABBDirect(in _prevOBB, out Vector2 prevMin, out Vector2 prevMax);

                // swept rect의 경로용 size: 두 AABB size 중 큰 쪽
                Vector2 curSize = curMax - curMin;
                Vector2 prevSize = prevMax - prevMin;
                Vector2 rectSize = new Vector2(
                    curSize.x > prevSize.x ? curSize.x : prevSize.x,
                    curSize.y > prevSize.y ? curSize.y : prevSize.y);

                // 액터 필터용 전체 swept AABB
                Vector2 filterMin = new Vector2(
                    curMin.x < prevMin.x ? curMin.x : prevMin.x,
                    curMin.y < prevMin.y ? curMin.y : prevMin.y);
                Vector2 filterMax = new Vector2(
                    curMax.x > prevMax.x ? curMax.x : prevMax.x,
                    curMax.y > prevMax.y ? curMax.y : prevMax.y);
                Vector2 filterCenter = (filterMin + filterMax) * 0.5f;
                Vector2 filterSize = filterMax - filterMin;

                candidates = GameMaster.Instance._actorManager.GetActorsInSweptRect(
                    _prevOBB.center, triggerOBB.center, rectSize, filterCenter, filterSize);
            }
            else
            {
                ComputeAABBDirect(in triggerOBB, out Vector2 aabbMin, out Vector2 aabbMax);
                Vector2 center = (aabbMin + aabbMax) * 0.5f;
                Vector2 size = aabbMax - aabbMin;
                candidates = GameMaster.Instance._actorManager.GetActorsInRect(center, size);
            }
            _hitEntries.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                ActorBase actor = candidates[i];
                if (actor == null)
                    continue;

                if (_ownerActor != null && (actor == _ownerActor))
                    continue;

                if (_useUpdateTypeFilter && actor._controlType != _targetUpdateType)
                    continue;

            if(_allyInfo != null)
                {
                    TargetActorComponent targetComponent = actor.GetActorComponent<TargetActorComponent>();
                    if (targetComponent != null)
                    {
                        if (_allyInfo.IsAllyTargetType(targetComponent._allyInfoName, TargetType.Ally))
                            continue;
                    }
                }

                OBB2D actorOBB = BuildActorOBB(actor);
                SweepContactResult2D contactResult = doSweep
                    ? OBB2D.Sweep(in _prevOBB, in triggerOBB, in actorOBB)
                    : OBB2D.OverlapContact(in triggerOBB, in actorOBB);

                if (!contactResult.hit)
                    continue;

                contactResult.hitActorId = actor._actorId;
                contactResult.localPoint = actor._transform.InverseTransformPoint(contactResult.point);

                float sortKey = doSweep
                    ? contactResult.toi
                    : ((Vector2)actor._transform.position - triggerOBB.center).sqrMagnitude;

                _hitEntries.Add(new TriggerHitEntry
                {
                    actor = actor,
                    contactResult = contactResult,
                    sortKey = sortKey
                });
            }

            _hitEntries.Sort(CompareTriggerHitEntry);

            for (int i = 0; i < _hitEntries.Count; i++)
            {
                ActorBase actor = _hitEntries[i].actor;
                SweepContactResult2D contactResult = _hitEntries[i].contactResult;

                _frameOverlappingActorIds.Add(actor._actorId);

                if (_overlappingActorIds.Contains(actor._actorId) == false)
                    OnEnter?.Invoke(actor, _triggerKeyHash, contactResult);

                OnStay?.Invoke(actor, _triggerKeyHash, contactResult);
            }

            if (_usePhysicsCast)
            {
                if (_physicsFilterDirty)
                {
                    _physicsContactFilter = new ContactFilter2D();
                    _physicsContactFilter.SetLayerMask(_physicsCastLayerMask);
                    _physicsContactFilter.useLayerMask = true;
                    _physicsContactFilter.useTriggers = true;
                    _physicsFilterDirty = false;
                }

                Vector2 obbSize = triggerOBB.halfExtents * 2f;
                float angle = triggerOBB.rotationDeg;

                if (doSweep)
                {
                    Vector2 direction = triggerOBB.center - _prevOBB.center;
                    float castDistance = direction.magnitude;
                    if (castDistance > 0.0001f)
                        direction /= castDistance;
                    else
                    {
                        direction = Vector2.right;
                        castDistance = 0f;
                    }

                    int hitCount = Physics2D.BoxCast(
                        _prevOBB.center,
                        obbSize,
                        angle,
                        direction,
                        _physicsContactFilter,
                        _physicsRaycastBuffer,
                        castDistance
                    );

                    for (int i = 0; i < hitCount; i++)
                    {
                        RaycastHit2D hit = _physicsRaycastBuffer[i];
                        if (hit.collider == null)
                            continue;

                        if (hit.collider.gameObject == this.gameObject)
                            continue;

                        int colliderId = hit.collider.GetInstanceID();
                        _frameOverlappingColliderIds.Add(colliderId);

                        SweepContactResult2D contactResult;
                        contactResult.hit = true;
                        contactResult.toi = castDistance > 0f ? hit.distance / castDistance : 0f;
                        contactResult.point = hit.point;
                        contactResult.normal = hit.normal;
                        contactResult.penetration = 0f;
                        contactResult.hitActorId = ActorID.Invalid;
                        contactResult.localPoint = hit.collider.transform.InverseTransformPoint(contactResult.point);

                        if (_overlappingColliderIds.Contains(colliderId) == false)
                            OnEnter?.Invoke(null, _triggerKeyHash, contactResult);

                        OnStay?.Invoke(null, _triggerKeyHash, contactResult);
                    }
                }
                else
                {
                    int hitCount = Physics2D.OverlapBox(
                        triggerOBB.center,
                        obbSize,
                        angle,
                        _physicsContactFilter,
                        _physicsHitBuffer
                    );

                    for (int i = 0; i < hitCount; i++)
                    {
                        Collider2D collider = _physicsHitBuffer[i];
                        if (collider == null)
                            continue;

                        if (collider.gameObject == this.gameObject)
                            continue;

                        int colliderId = collider.GetInstanceID();
                        _frameOverlappingColliderIds.Add(colliderId);

                        SweepContactResult2D contactResult = ComputePhysicsContactResult(triggerOBB.center, collider);

                        if (_overlappingColliderIds.Contains(colliderId) == false)
                            OnEnter?.Invoke(null, _triggerKeyHash, contactResult);

                        OnStay?.Invoke(null, _triggerKeyHash, contactResult);
                    }
                }
            }

            foreach (var colliderId in _overlappingColliderIds)
            {
                if (_frameOverlappingColliderIds.Contains(colliderId))
                    continue;

                OnExit?.Invoke(null, _triggerKeyHash, SweepContactResult2D.None);
            }

            foreach (var actorId in _overlappingActorIds)
            {
                if (_frameOverlappingActorIds.Contains(actorId))
                    continue;

                ActorBase actor = GameMaster.Instance._actorManager.GetActorById(actorId);
                if (actor == null)
                    continue;

                if (_ownerActor != null && actor == _ownerActor)
                    continue;

                OnExit?.Invoke(actor, _triggerKeyHash, SweepContactResult2D.None);
            }

            var temp = _overlappingActorIds;
            _overlappingActorIds = _frameOverlappingActorIds;
            _frameOverlappingActorIds = temp;

            var colliderTemp = _overlappingColliderIds;
            _overlappingColliderIds = _frameOverlappingColliderIds;
            _frameOverlappingColliderIds = colliderTemp;

            // 이전 프레임 OBB 캐시 갱신
            _prevOBB = triggerOBB;
            _hasPrevOBB = true;
        }

        public void ResetTrigger()
        {
            _hasPrevOBB = false;
        }

        public void SetActiveTrigger(bool active)
        {
            if (active == false)
                NotifyAndClearOverlaps();

            this.enabled = active;
            ResetTrigger();
        }

        private void NotifyAndClearOverlaps()
        {
            foreach (var colliderId in _overlappingColliderIds)
            {
                OnExit?.Invoke(null, _triggerKeyHash, SweepContactResult2D.None);
            }

            foreach (var actorId in _overlappingActorIds)
            {
                ActorBase actor = GameMaster.Instance != null && GameMaster.Instance._actorManager != null
                    ? GameMaster.Instance._actorManager.GetActorById(actorId)
                    : null;

                if (actor == null)
                    continue;

                if (_ownerActor != null && actor == _ownerActor)
                    continue;

                OnExit?.Invoke(actor, _triggerKeyHash, SweepContactResult2D.None);
            }

            _overlappingActorIds.Clear();
            _frameOverlappingActorIds.Clear();
            _overlappingColliderIds.Clear();
            _frameOverlappingColliderIds.Clear();
        }

        /// <summary>
        /// 트리거의 OBB를 월드 좌표계로 반환.
        /// </summary>
        public OBB2D GetTriggerOBB()
        {
            Vector3 centerWorld3 = transform.TransformPoint(new Vector3(_offset.x, _offset.y, 0f));
            Vector3 lossy = transform.lossyScale;
            Vector2 halfExtents = new Vector2(
                _size.x * 0.5f * Mathf.Abs(lossy.x),
                _size.y * 0.5f * Mathf.Abs(lossy.y)
            );
            float rotation = transform.eulerAngles.z;
            return new OBB2D(new Vector2(centerWorld3.x, centerWorld3.y), halfExtents, rotation);
        }

        /// <summary>
        /// 액터의 OBB를 구축.
        /// </summary>
        private OBB2D BuildActorOBB(ActorBase actor)
        {
            if (actor._actorType == ActorType.Character)
            {
                CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                if (character != null && character._characterPhysicsController != null)
                    return character._characterPhysicsController.GetBodyObb(actor._transform.position);
            }
            else if (actor._actorType == ActorType.Gimmick)
            {
                GimmickActor gimmick = actor as GimmickActor;
                if (gimmick != null && gimmick._hitCollider != null)
                {
                    Vector3 lossy = gimmick._transform.lossyScale;
                    Vector2 absScale = new Vector2(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
                    Vector3 centerWorld = gimmick._transform.TransformPoint(gimmick._hitCollider.offset);
                    Vector2 halfSize = Vector2.Scale(gimmick._hitCollider.bounds.size * 0.5f, absScale);
                    float rotation = gimmick._transform.eulerAngles.z;
                    return new OBB2D(new Vector2(centerWorld.x, centerWorld.y), halfSize, rotation);
                }
            }

            return new OBB2D((Vector2)actor._transform.position, Vector2.zero, 0f);
        }

        private static SweepContactResult2D ComputePhysicsContactResult(Vector2 triggerCenter, Collider2D collider)
        {
            Vector2 closestPoint = collider.ClosestPoint(triggerCenter);
            Vector2 diff = triggerCenter - closestPoint;
            float distance = diff.magnitude;
            Vector2 normal = distance > 0.0001f ? diff / distance : Vector2.up;

            SweepContactResult2D result;
            result.hit = true;
            result.toi = 0f;
            result.point = closestPoint;
            result.normal = normal;
            result.penetration = distance;
            result.hitActorId = ActorID.Invalid;
            result.localPoint = collider.transform.InverseTransformPoint(closestPoint);

            return result;
        }

        private static bool IsSameOBB(in OBB2D a, in OBB2D b)
        {
            const float kPosThr = 0.001f;
            return (a.center - b.center).sqrMagnitude < kPosThr * kPosThr
                && Mathf.Abs(Mathf.DeltaAngle(a.rotationDeg, b.rotationDeg)) < 0.01f;
        }

        /// <summary>
        /// OBB의 AABB를 sin/cos로 직접 계산합니다.
        /// GetCorners(4점 → Min/Max)보다 연산이 적습니다.
        /// </summary>
        private static void ComputeAABBDirect(in OBB2D obb, out Vector2 aabbMin, out Vector2 aabbMax)
        {
            float rad = obb.rotationDeg * Mathf.Deg2Rad;
            float absCos = Mathf.Abs(Mathf.Cos(rad));
            float absSin = Mathf.Abs(Mathf.Sin(rad));

            float extentX = obb.halfExtents.x * absCos + obb.halfExtents.y * absSin;
            float extentY = obb.halfExtents.x * absSin + obb.halfExtents.y * absCos;

            aabbMin = new Vector2(obb.center.x - extentX, obb.center.y - extentY);
            aabbMax = new Vector2(obb.center.x + extentX, obb.center.y + extentY);
        }

        private static Bounds ComputeAABBFromOBB(in OBB2D obb)
        {
            ComputeAABBDirect(in obb, out Vector2 aabbMin, out Vector2 aabbMax);
            Vector3 center = new Vector3((aabbMin.x + aabbMax.x) * 0.5f, (aabbMin.y + aabbMax.y) * 0.5f, 0f);
            Vector3 size = new Vector3(aabbMax.x - aabbMin.x, aabbMax.y - aabbMin.y, 0.001f);
            return new Bounds(center, size);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(_triggerKeyString))
                _triggerKeyHash = MathEx.ComputeHash(_triggerKeyString);
            else
                _triggerKeyHash = 0;

            _size.x = Mathf.Max(0f, _size.x);
            _size.y = Mathf.Max(0f, _size.y);
        }
#endif

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.9f);

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;

            Vector3 center = new Vector3(_offset.x, _offset.y, 0f);
            Vector3 size = new Vector3(_size.x, _size.y, 0f);
            Gizmos.DrawWireCube(center, size);

#if UNITY_EDITOR
            if (_triggerKeyHash != 0)
            {
                Vector3 labelLocal = new Vector3(_offset.x - (_size.x * 0.5f), _offset.y + (_size.y * 0.5f), 0f);
                Vector3 labelWorld = transform.TransformPoint(labelLocal);
                GUIStyle style = new GUIStyle(EditorStyles.label);
                style.normal.textColor = Color.green;
                Handles.Label(labelWorld, _triggerKeyString, style);
            }
#endif

            Gizmos.matrix = prev;
        }

#if UNITY_EDITOR
        // Editor-only setters used by the custom handle editor.
        internal void EditorSetRect(Vector2 offset, Vector2 size)
        {
            _offset = offset;
            _size = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
        }
#endif
    }
}
