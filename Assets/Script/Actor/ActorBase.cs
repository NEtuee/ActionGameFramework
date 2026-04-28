using System;
using System.Collections.Generic;
using Unity.IO.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Timeline;
using static GameFramework.SimpleTimeProgressor;

namespace GameFramework
{
    public enum ActorControlType
    {
        None,
        Input,
        AI,
        Sequence,
    }

    public enum ActorControlOverridePriority
    {
        None,
        AILogic,
        SequencePlayback,
        UIMode,
        WorldMapTransition,
    }

    public enum ActorType
    {
        Character,
        Gimmick
    }

    public enum ActorAttachType
    {
        None,
        Actor,
        Transform,
        WorldPoint,
    }

    public class ActorBase : MonoBehaviour
    {
        private struct ActorControlOverrideEntry
        {
            public ActorControlType _controlType;
            public ActorControlOverridePriority _priority;
        }

        private ActorComponentBase[] _actorComponents;

        public ActorID _actorId { get; private set; } = ActorID.Invalid;
        public int _actorRoomId { get; set; } = -1;
        public bool _released { get; private set; } = false;
        public float _actorTimeScale{ get; set; } = 1.0f;
        public ActorID _summonActorId { get; set; } = ActorID.Invalid;

        private ActorControlType _controlTypeInner = ActorControlType.None;
        public ActorControlType _controlType
        {
            get => _controlTypeInner;
            set
            {
                _controlTypeInner = value;
                RefreshEffectiveControlType();
            }
        }
        public ActorType _actorType { get; set; } = ActorType.Character;

        private List<ActorControlOverrideEntry> _controlTypeOverrides = new List<ActorControlOverrideEntry>();
        private ActorControlType _effectiveControlTypeInner = ActorControlType.None;
        public ActorControlType _effectiveControlType => _effectiveControlTypeInner;

        public Vector2 _direction { get; private set; } = Vector2.right;
        public Vector2 _velocity { get; protected set; } = Vector2.zero;

        public bool _isAttached => _attachContext.IsAttached;
        public ActorAttachType _currentAttachType => _attachContext.CurrentAttachType;
        public ActorID _attachedActorId => _attachContext.CurrentAttachActorId;

        public Transform _transform { get; private set; } = null;
        private Vector3 _waypointPosition = Vector3.zero;
        private bool _hasWaypointPosition = false;

        public bool TryGetCurrentSocketLocalPose(string socketName, out Vector3 localPosition, out Quaternion localRotation)
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;

            if (string.IsNullOrEmpty(socketName))
                return false;

            switch (_actorType)
            {
                case ActorType.Character:
                    {
                        CharacterActorComponent characterComponent = GetActorComponent<CharacterActorComponent>();
                        if (characterComponent == null)
                            return false;

                        return characterComponent.TryGetCurrentSocketLocalPose(socketName, out localPosition, out localRotation);
                    }
                case ActorType.Gimmick:
                    {
                        GimmickActor gimmickActor = this as GimmickActor;
                        if (gimmickActor == null)
                            return false;

                        return gimmickActor.TryGetGimmickSocketLocalPose(socketName, out localPosition, out localRotation);
                    }
                default:
                    return false;
            }
        }

        protected readonly Dictionary<uint, Stat>[] _customValues = CreateCustomValueDictionaries();
        private SimpleTimeProgressor _timeScaleProgressor = new SimpleTimeProgressor();
        private readonly ActorAttachContext _attachContext = new ActorAttachContext();

        private static Dictionary<uint, Stat>[] CreateCustomValueDictionaries()
        {
            var arr = new Dictionary<uint, Stat>[(int)EventExecutionSource.Count];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = new Dictionary<uint, Stat>();
            return arr;
        }

        public EventExecutionSource PrimaryEventExecutionSource =>
            _actorType == ActorType.Gimmick ? EventExecutionSource.Gimmick : EventExecutionSource.Action;

        private sealed class ActorAttachContext
        {
            private ActorBase _owner = null;

            private ActorAttachType _attachType = ActorAttachType.None;
            private ActorID _attachActorId = ActorID.Invalid;
            private Transform _attachTransform = null;
            private Vector3 _attachWorldPoint = Vector3.zero;
            private Vector3 _attachLocalOffset = Vector3.zero;
            private Quaternion _attachLocalRotation = Quaternion.identity;
            private Quaternion _attachWorldRotation = Quaternion.identity;
            private string _attachOwnerSocketName = string.Empty;
            private string _attachTargetSocketName = string.Empty;

            public bool IsAttached => _attachType != ActorAttachType.None;
            public ActorAttachType CurrentAttachType => _attachType;
            public ActorID CurrentAttachActorId => _attachType == ActorAttachType.Actor ? _attachActorId : ActorID.Invalid;

            public void Initialize(ActorBase owner)
            {
                _owner = owner;
                Detach();
            }

            public bool AttachToActor(ActorID actorId, Vector3 localOffset)
            {
                return AttachToActor(actorId, localOffset, string.Empty, string.Empty);
            }

            public bool AttachToActor(ActorID actorId, Vector3 localOffset, string ownerSocketName, string targetSocketName)
            {
                if (actorId.IsValid() == false)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 유효하지 않은 ActorID [name: {_owner.name}]");
                    return false;
                }

                ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorId);
                if (targetActor == null || targetActor._released)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 대상 Actor가 없음 [targetId: {actorId}] [name: {_owner.name}]");
                    return false;
                }

                _attachType = ActorAttachType.Actor;
                _attachActorId = actorId;
                _attachTransform = null;
                _attachWorldPoint = Vector3.zero;
                _attachLocalOffset = localOffset;
                _attachLocalRotation = Quaternion.Inverse(targetActor._transform.rotation) * _owner._transform.rotation;
                _attachWorldRotation = _owner._transform.rotation;
                _attachOwnerSocketName = ownerSocketName ?? string.Empty;
                _attachTargetSocketName = targetSocketName ?? string.Empty;

                ApplyAttachment();
                ProcessAttachEvent();
                
                return true;
            }

            public bool AttachToActor(ActorID actorId)
            {
                return AttachToActor(actorId, string.Empty, string.Empty);
            }

            public bool AttachToActor(ActorID actorId, string ownerSocketName, string targetSocketName)
            {
                if (actorId.IsValid() == false)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 유효하지 않은 ActorID [name: {_owner.name}]");
                    return false;
                }

                ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorId);
                if (targetActor == null || targetActor._released)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 대상 Actor가 없음 [targetId: {actorId}] [name: {_owner.name}]");
                    return false;
                }

                Vector3 localOffset = Quaternion.Inverse(targetActor._transform.rotation) * (_owner._transform.position - targetActor._transform.position);
                return AttachToActor(actorId, localOffset, ownerSocketName, targetSocketName);
            }

            public bool AttachToTransform(Transform targetTransform, Vector3 localOffset)
            {
                return AttachToTransform(targetTransform, localOffset, string.Empty);
            }

            public bool AttachToTransform(Transform targetTransform, Vector3 localOffset, string ownerSocketName)
            {
                if (targetTransform == null)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 대상 Transform이 null [name: {_owner.name}]");
                    return false;
                }

                _attachType = ActorAttachType.Transform;
                _attachActorId = ActorID.Invalid;
                _attachTransform = targetTransform;
                _attachWorldPoint = Vector3.zero;
                _attachLocalOffset = localOffset;
                _attachLocalRotation = Quaternion.Inverse(targetTransform.rotation) * _owner._transform.rotation;
                _attachWorldRotation = _owner._transform.rotation;
                _attachOwnerSocketName = ownerSocketName ?? string.Empty;
                _attachTargetSocketName = string.Empty;

                ApplyAttachment();
                ProcessAttachEvent();
                
                return true;
            }

            public bool AttachToTransform(Transform targetTransform)
            {
                return AttachToTransform(targetTransform, string.Empty);
            }

            public bool AttachToTransform(Transform targetTransform, string ownerSocketName)
            {
                if (targetTransform == null)
                {
                    DebugUtill.Assert(false, $"Attach 실패. 대상 Transform이 null [name: {_owner.name}]");
                    return false;
                }

                Vector3 localOffset = Quaternion.Inverse(targetTransform.rotation) * (_owner._transform.position - targetTransform.position);
                return AttachToTransform(targetTransform, localOffset, ownerSocketName);
            }

            public void AttachToWorldPoint(Vector3 worldPoint, Vector3 offset)
            {
                AttachToWorldPoint(worldPoint, offset, string.Empty);
            }

            public void AttachToWorldPoint(Vector3 worldPoint, Vector3 offset, string ownerSocketName)
            {
                _attachType = ActorAttachType.WorldPoint;
                _attachActorId = ActorID.Invalid;
                _attachTransform = null;
                _attachWorldPoint = worldPoint;
                _attachLocalOffset = offset;
                _attachLocalRotation = Quaternion.identity;
                _attachWorldRotation = _owner._transform.rotation;
                _attachOwnerSocketName = ownerSocketName ?? string.Empty;
                _attachTargetSocketName = string.Empty;

                ApplyAttachment();
                ProcessAttachEvent();
            }

            public void Detach()
            {
                if(_attachType == ActorAttachType.None)
                    return;
                    
                _attachType = ActorAttachType.None;
                _attachActorId = ActorID.Invalid;
                _attachTransform = null;
                _attachWorldPoint = Vector3.zero;
                _attachLocalOffset = Vector3.zero;
                _attachLocalRotation = Quaternion.identity;
                _attachWorldRotation = Quaternion.identity;
                _attachOwnerSocketName = string.Empty;
                _attachTargetSocketName = string.Empty;

                if(_owner._actorType == ActorType.Gimmick)
                {
                    GimmickActorComponent gimmickComponent = _owner.GetActorComponent<GimmickActorComponent>();
                    gimmickComponent.ExecuteGimmickEvent(EventRegistryID.kEventRegistryID_OnDetach, 0, null);
                }
            }

            private bool TryGetAttachedTargetTransform(out Transform targetTransform)
            {
                targetTransform = null;

                switch (_attachType)
                {
                    case ActorAttachType.Actor:
                        {
                            ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(_attachActorId);
                            if (targetActor == null || targetActor._released)
                                return false;

                            targetTransform = targetActor._transform;
                            return targetTransform != null;
                        }
                    case ActorAttachType.Transform:
                        if (_attachTransform == null)
                            return false;

                        targetTransform = _attachTransform;
                        return true;
                    default:
                        return false;
                }
            }

            private void ProcessAttachEvent()
            {
                if(_owner._actorType == ActorType.Gimmick)
                {
                    GimmickActorComponent gimmickComponent = _owner.GetActorComponent<GimmickActorComponent>();
                    gimmickComponent.ExecuteGimmickEvent(EventRegistryID.kEventRegistryID_OnAttach, 0, null);
                }
            }

            public void ApplyAttachment()
            {
                if (IsAttached == false)
                    return;

                Vector3 targetAnchorPosition;
                Quaternion targetAnchorRotation;

                switch (_attachType)
                {
                    case ActorAttachType.Actor:
                        {
                            ActorBase targetActor = GameMaster.Instance != null ? GameMaster.Instance._actorManager.GetActorById(_attachActorId) : null;
                            if (targetActor == null || targetActor._released)
                            {
                                Detach();
                                return;
                            }

                            targetAnchorPosition = targetActor._transform.position;
                            targetAnchorRotation = targetActor._transform.rotation;

                            if (TryGetSocketAnchorPose(targetActor, _attachTargetSocketName, ref targetAnchorPosition, ref targetAnchorRotation) == false)
                            {
                                Detach();
                                return;
                            }
                        }
                        break;
                    case ActorAttachType.Transform:
                        {
                            if (TryGetAttachedTargetTransform(out Transform targetTransform) == false)
                            {
                                Detach();
                                return;
                            }

                            targetAnchorPosition = targetTransform.position;
                            targetAnchorRotation = targetTransform.rotation;
                        }
                        break;
                    case ActorAttachType.WorldPoint:
                        targetAnchorPosition = _attachWorldPoint;
                        targetAnchorRotation = _attachWorldRotation;
                        break;
                    default:
                        return;
                }

                Vector3 desiredOwnerSocketPosition = targetAnchorPosition + targetAnchorRotation * _attachLocalOffset;
                Quaternion desiredOwnerSocketRotation = targetAnchorRotation * _attachLocalRotation;

                Vector3 ownerSocketLocalPosition = Vector3.zero;
                Quaternion ownerSocketLocalRotation = Quaternion.identity;
                _owner.TryGetCurrentSocketLocalPose(_attachOwnerSocketName, out ownerSocketLocalPosition, out ownerSocketLocalRotation);

                Quaternion ownerRotation = desiredOwnerSocketRotation * Quaternion.Inverse(ownerSocketLocalRotation);
                Vector3 ownerPosition = desiredOwnerSocketPosition - ownerRotation * ownerSocketLocalPosition;

                _owner._transform.position = ownerPosition;
                _owner._transform.rotation = ownerRotation;
                _owner._velocity = Vector2.zero;

            }

            private static bool TryGetSocketAnchorPose(ActorBase targetActor, string socketName, ref Vector3 anchorPosition, ref Quaternion anchorRotation)
            {
                if (string.IsNullOrEmpty(socketName))
                    return true;

                if (targetActor.TryGetCurrentSocketLocalPose(socketName, out Vector3 socketLocalPosition, out Quaternion socketLocalRotation) == false)
                    return false;

                anchorPosition = targetActor._transform.position + targetActor._transform.rotation * socketLocalPosition;
                anchorRotation = targetActor._transform.rotation * socketLocalRotation;
                return true;
            }
        }


        private static class ActorComponentTypeCache<T> where T : ActorComponentBase, new()
        {
            public static readonly int Index = (int)new T().GetActorComponentType();
        }

        protected virtual void Awake()
        {
            _transform = transform;
            _actorComponents = new ActorComponentBase[Enum.GetValues(typeof(ActorComponentType)).Length];
            _timeScaleProgressor.Start(1f,1f,0f, ValueMode.Discrete);
            _attachContext.Initialize(this);
            RefreshEffectiveControlType();
        }

        private void RefreshEffectiveControlType()
        {
            if (_controlTypeOverrides.Count == 0)
            {
                _effectiveControlTypeInner = _controlType;
                return;
            }

            ActorControlOverrideEntry selectedEntry = default;
            bool hasSelectedEntry = false;

            for (int i = _controlTypeOverrides.Count - 1; i >= 0; --i)
            {
                ActorControlOverrideEntry entry = _controlTypeOverrides[i];
                if (hasSelectedEntry == false || entry._priority > selectedEntry._priority)
                {
                    selectedEntry = entry;
                    hasSelectedEntry = true;
                }
            }

            _effectiveControlTypeInner = hasSelectedEntry ? selectedEntry._controlType : _controlType;
        }

        public void SetDirection(Vector2 direction)
        {
            _direction = direction.normalized;
        }

        public void SetVelocity(Vector2 velocity)
        {
            _velocity = velocity;
        }

        public virtual Vector3 GetCenterPosition()
        {
            if (_actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = GetActorComponent<CharacterActorComponent>();
                if (characterComponent._characterInfo == null)
                    return _transform.position;

                if (characterComponent._characterPhysicsController != null)
                    return characterComponent._characterPhysicsController.GetBodyCenter(_transform.position);

                if (characterComponent._characterInfo._navigationType == ActorNavigationType.Air)
                    return _transform.position;

                return _transform.position + (Vector3.up * characterComponent._characterInfo._capsuleSize.y * 0.5f);
            }

            return _transform.position;
        }

        public bool AttachToActor(ActorID actorId, Vector3 localOffset)
        {
            return _attachContext.AttachToActor(actorId, localOffset);
        }

        public bool AttachToActor(ActorID actorId, Vector3 localOffset, string ownerSocketName, string targetSocketName)
        {
            return _attachContext.AttachToActor(actorId, localOffset, ownerSocketName, targetSocketName);
        }

        public bool AttachToActor(ActorID actorId)
        {
            return _attachContext.AttachToActor(actorId);
        }

        public bool AttachToActor(ActorID actorId, string ownerSocketName, string targetSocketName)
        {
            return _attachContext.AttachToActor(actorId, ownerSocketName, targetSocketName);
        }

        public bool AttachToTransform(Transform targetTransform, Vector3 localOffset)
        {
            return _attachContext.AttachToTransform(targetTransform, localOffset);
        }

        public bool AttachToTransform(Transform targetTransform, Vector3 localOffset, string ownerSocketName)
        {
            return _attachContext.AttachToTransform(targetTransform, localOffset, ownerSocketName);
        }

        public bool AttachToTransform(Transform targetTransform)
        {
            return _attachContext.AttachToTransform(targetTransform);
        }

        public bool AttachToTransform(Transform targetTransform, string ownerSocketName)
        {
            return _attachContext.AttachToTransform(targetTransform, ownerSocketName);
        }

        public void AttachToWorldPoint(Vector3 worldPoint, Vector3 offset)
        {
            _attachContext.AttachToWorldPoint(worldPoint, offset);
        }

        public void AttachToWorldPoint(Vector3 worldPoint, Vector3 offset, string ownerSocketName)
        {
            _attachContext.AttachToWorldPoint(worldPoint, offset, ownerSocketName);
        }

        public void Detach()
        {
            _attachContext.Detach();
        }

        public void SetWaypointPosition(Vector3 waypointPosition)
        {
            _waypointPosition = waypointPosition;
            _hasWaypointPosition = true;
        }

        public bool TryGetWaypointPosition(out Vector3 waypointPosition)
        {
            waypointPosition = _transform != null ? _transform.position : Vector3.zero;

            if (_hasWaypointPosition == false)
                return false;

            waypointPosition = _waypointPosition;
            return true;
        }

        public void ClearWaypointPosition()
        {
            _waypointPosition = Vector3.zero;
            _hasWaypointPosition = false;
        }

        public bool TryGetActorPosition(ActorPositionType positionType, out Vector3 outPosition)
        {
            outPosition = Vector3.zero;

            switch(positionType)
            {
                case ActorPositionType.Self:
                    outPosition = _transform.position;
                    return true;
                case ActorPositionType.Target:
                    {
                        TargetActorComponent targetComponent = GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return false;

                        outPosition = targetActor._transform.position;
                        return true;
                    }
                case ActorPositionType.CachedTarget:
                    {
                        TargetActorComponent targetComponent = GetActorComponent<TargetActorComponent>();
                        return targetComponent != null && targetComponent.TryGetCachedTargetPosition(out outPosition);
                    }
                case ActorPositionType.Summoner:
                    {
                        ActorID actorID = _summonActorId;
                        ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorID);
                        if (targetActor == null)
                            return false;

                        outPosition = targetActor._transform.position;
                        return true;
                    }
                case ActorPositionType.ContactPoint:
                    {
                        if(_actorType != ActorType.Gimmick)
                            return false;

                        GimmickActorComponent gimmickComponent = GetActorComponent<GimmickActorComponent>();
                        if(gimmickComponent._cachedContactResult.hit)
                        {
                            outPosition = gimmickComponent._cachedContactResult.point;
                            return true;
                        }

                        return false;
                    }
                case ActorPositionType.Waypoint:
                    return TryGetWaypointPosition(out outPosition);
                case ActorPositionType.SelfCenter:
                    outPosition = GetCenterPosition();
                    return true;
                case ActorPositionType.TargetCenter:
                    {
                        TargetActorComponent targetComponent = GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return false;

                        outPosition = targetActor.GetCenterPosition();
                        return true;
                    }
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 위치 타입!! [type: {positionType}]");
                    return false;
            }
        }

        public Vector2 UpdateActorDirection(ref Vector2 cachedDirection, float offsetAngle, ActorDirectionType actorDirectionType)
        {
            if (actorDirectionType == ActorDirectionType.None)
                return cachedDirection;

            Vector2 direction = cachedDirection;
            switch (actorDirectionType)
            {
                case ActorDirectionType.Left:
                    direction = Vector2.left;
                    break;
                case ActorDirectionType.Right:
                    direction = Vector2.right;
                    break;
                case ActorDirectionType.Up:
                    direction = Vector2.up;
                    break;
                case ActorDirectionType.Down:
                    direction = Vector2.down;
                    break;
                case ActorDirectionType.Keep:
                    direction = cachedDirection;
                    break;
                case ActorDirectionType.StickInput:
                    if(_effectiveControlType != ActorControlType.Input)
                    {
                        direction = cachedDirection;
                        break;
                    }
                    
                    InputActorComponent inputActorComponent = GetActorComponent<InputActorComponent>();
                    if(inputActorComponent != null)
                    {
                        direction = new Vector2(inputActorComponent.GetInputAxis().x, 0f);
                        direction.Normalize();
                    }

                    if (direction.sqrMagnitude == 0f)
                        direction = cachedDirection;
                    break;
                case ActorDirectionType.TargetHorizontal:
                    {
                        TargetActorComponent targetComponent = GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                        {
                            direction = cachedDirection;
                            break;
                        }

                        direction = targetActor._transform.position - _transform.position;
                        direction.y = 0.0f;
                        direction.Normalize();
                        if (direction == Vector2.zero)
                            direction = cachedDirection;
                    }
                    break;
                case ActorDirectionType.Summoner:
                    {
                        ActorID actorID = _summonActorId;
                        ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorID);
                        if (targetActor == null)
                        {
                            direction = cachedDirection;
                            break;
                        }

                        direction = targetActor._transform.position - _transform.position;
                        direction.y = 0.0f;
                        direction.Normalize();
                        if (direction == Vector2.zero)
                            direction = cachedDirection;
                    }
                    break;
                case ActorDirectionType.MoveDirection:
                    if(_velocity.sqrMagnitude > 0.0001f)
                    {
                        direction = _velocity.normalized;
                    }
                    break;
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 방향 타입!! [type: {actorDirectionType}]");
                    return cachedDirection;
            }

            Debug.Assert(direction.sqrMagnitude > 0f, "방향 벡터의 크기가 0인 경우가 있으면 안됨.");

            cachedDirection = direction;

            float angle = cachedDirection.x < 0f ? -offsetAngle : offsetAngle;
            Vector2 finalDirection = Quaternion.Euler(0f, 0f, angle) * direction;
            SetDirection(finalDirection);

            return finalDirection;
        }

        public float UpdateActorRotation(float cachedAngle, ActorRotationType actorRotationType)
        {
            float finalAngle = cachedAngle;
            switch(actorRotationType)
            {
                case ActorRotationType.None:
                    break;
                case ActorRotationType.Direction:
                    float angle = MathEx.GetAngleFromDirection(_direction);
                    finalAngle = angle;
                    break;
                case ActorRotationType.MoveDirection:
                    if(_velocity.sqrMagnitude > 0.0001f)
                    {
                        float moveAngle = MathEx.GetAngleFromDirection(_velocity.normalized);
                        finalAngle = moveAngle;
                    }
                    break;
            }

            return finalAngle;
        }

        public void PushControlOverride(ActorControlType overrideType, ActorControlOverridePriority priority)
        {
            _controlTypeOverrides.Add(new ActorControlOverrideEntry
            {
                _controlType = overrideType,
                _priority = priority,
            });
            RefreshEffectiveControlType();
        }

        public void PopControlOverride()
        {
            DebugUtill.Assert(_controlTypeOverrides.Count > 0, $"컨트롤 오버라이드가 비어있음!! [name: {name}]");
            if (_controlTypeOverrides.Count > 0)
            {
                _controlTypeOverrides.RemoveAt(_controlTypeOverrides.Count - 1);
                RefreshEffectiveControlType();
            }
        }

        public void PopControlOverride(ActorControlOverridePriority priority)
        {
            bool removed = RemoveControlOverride(priority);
            DebugUtill.Assert(removed, $"해당 우선순위의 컨트롤 오버라이드가 없음!! [priority: {priority}] [name: {name}]");
        }

        private bool RemoveControlOverride(ActorControlOverridePriority priority)
        {
            if (_controlTypeOverrides.Count == 0)
                return false;

            for (int i = _controlTypeOverrides.Count - 1; i >= 0; --i)
            {
                if (_controlTypeOverrides[i]._priority == priority)
                {
                    _controlTypeOverrides.RemoveAt(i);
                    RefreshEffectiveControlType();
                    return true;
                }
            }

            return false;
        }

        public void ClearControlOverride()
        {
            _controlTypeOverrides.Clear();
            RefreshEffectiveControlType();
        }

        public void InitializeCustomValues(EventExecutionSource source, CustomValueData[] customValueData)
        {
            var dict = _customValues[(int)source];
            dict.Clear();

            if (customValueData == null)
                return;

            for (int i = 0; i < customValueData.Length; i++)
            {
                var valueData = customValueData[i];
                if (valueData._nameHash == 0)
                    continue;

				dict[valueData._nameHash] = valueData.ResolveValue(this, source);
            }
        }

        public Stat GetCustomValue(EventExecutionSource source, uint valueNameHash)
        {
            if (valueNameHash == 0)
                return Stat.k0;

            return _customValues[(int)source].TryGetValue(valueNameHash, out Stat value) ? value : Stat.k0;
        }

        public void SetCustomValue(EventExecutionSource source, uint valueNameHash, Stat value)
        {
            if (valueNameHash == 0)
                return;

            _customValues[(int)source][valueNameHash] = value;
        }

        public void AddCustomValue(EventExecutionSource source, uint valueNameHash, Stat delta)
        {
            if (valueNameHash == 0)
                return;

            Stat current = GetCustomValue(source, valueNameHash);
            _customValues[(int)source][valueNameHash] = current + delta;
        }

        public void SetTimeScale(float timeScale, float duration, bool continuous = false)
        {
            DebugUtill.Assert(duration > 0f, $"액터 타임스케일은 duration이 0보다 커야함!! [name: {name}]");
            
            _actorTimeScale = timeScale;
            ValueMode valueMode = continuous ? ValueMode.Continuous : ValueMode.Discrete;
            _timeScaleProgressor.Start(1f, timeScale, duration, valueMode);
        }

        public T AddActorComponent<T>() where T : ActorComponentBase, new()
        {
            int index = ActorComponentTypeCache<T>.Index;
            if (_actorComponents[index] != null)
            {
                DebugUtill.Assert(false, $"엑터 컴포넌트는 하나씩만 존재할 수 있음!! [type: {typeof(T)}] [name: {name}]");
                return null;
            }

            T component = new T();
            component._ownerActor = this;

            _actorComponents[index] = component;
            component.OnComponentAdded();

            return component;
        }

        public T GetActorComponent<T>() where T : ActorComponentBase, new()
        {
            int index = ActorComponentTypeCache<T>.Index;
            return _actorComponents[index] as T;
        }

        public bool IsDead()
        {
            StatusActorComponent statusActorComponent = GetActorComponent<StatusActorComponent>();
            return statusActorComponent != null && statusActorComponent.isDead();
        }

        public void RequestRelease()
        {
            _released = true;
        }

        public virtual void OnActorCreated(ActorID actorId)
        {
            _actorId = actorId;
            _released = false;
            Detach();
            ClearWaypointPosition();

            foreach (var component in _actorComponents)
            {
                component?.OnActorCreated();
            }
        }

        public void TeleportActor(Vector3 position)
        {
            _transform.position = position;

            foreach (var component in _actorComponents)
            {
                component?.OnTeleport(position);
            }
        }

        public void InitializeComponents()
        {
            _timeScaleProgressor.Start(1f,1f,0f, ValueMode.Discrete);
            
            foreach (var component in _actorComponents)
            {
                component?.OnInitialize();
            }
        }

        public void OnPreUpdateActorComponents(float deltaTime)
        {
            _timeScaleProgressor.Update(deltaTime);
            _actorTimeScale = _timeScaleProgressor._currentValue;

            float scaledDeltaTime = deltaTime * _actorTimeScale;

            foreach (var component in _actorComponents)
            {
                component?.OnPreUpdateFrame(scaledDeltaTime);
            }
        }

        public void OnUpdateActorComponents(float deltaTime)
        {
            float scaledDeltaTime = deltaTime * _actorTimeScale;

            foreach (var component in _actorComponents)
            {
                component?.OnUpdateFrame(scaledDeltaTime);
            }

            foreach (var component in _actorComponents)
            {
                component?.OnAfterUpdateFrame(scaledDeltaTime);
            }

            _attachContext.ApplyAttachment();
        }

        public void OnReleaseActorToPool()
        {
            Detach();
            ClearWaypointPosition();

            foreach (var component in _actorComponents)
            {
                component?.OnRelease();
            }

            _controlTypeOverrides.Clear();
            RefreshEffectiveControlType();

            _actorId = ActorID.Invalid;
        }

#if UNITY_EDITOR
        public void OnDrawGizmos()
        {
            if(_actorComponents == null)
                return;

            foreach (var component in _actorComponents)
            {
                component?.OnDrawGizmos();
            }
        }
#endif
    }
}