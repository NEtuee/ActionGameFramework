using UnityEngine;
using System;
using System.Collections.Generic;

namespace GameFramework
{
    [Serializable]
    public struct GimmickCustomValueOverride
    {
#if UNITY_EDITOR
        [HideInInspector] public string _name;
#endif
        public uint _nameHash;
        public bool _override;
        public Stat _value;
    }

    public class GimmickActor : ActorBase
    {
        public uint _gimmickActorKeyHash => _gimmickActorKeyHashValue;
        public uint ItemKeyHash => _runtimeItemInstance != null && _runtimeItemInstance.IsValid
            ? _runtimeItemInstance.ItemKeyHash
            : _runtimeItemKeyHash != 0u ? _runtimeItemKeyHash : _defaultItemKeyHash;
        public ItemInfo ItemInfo => _itemInfo;
        public InventoryItemInstance ItemInstance => _runtimeItemInstance;
        public bool IsItemGimmick => ItemKeyHash != 0u && _itemInfo != null;

        [Header("Settings")]
#if UNITY_EDITOR
        [SerializeField] private string _gimmickActorKeyString;
        [KeySelector(KeySelectorIds.ItemInfo)]
        [SerializeField] private string _defaultItemKeyString;
#endif
        public GimmickData _gimmickData = null;
        public bool _isAttackable = false;
        public bool _isSearchable = false;

        [Header("Interaction")]
    #if UNITY_EDITOR
        [SerializeField] private string[] _interactionKeyStrings = new string[0];
    #endif
        [HideInInspector] [SerializeField] private uint[] _interactionKeyHashes = new uint[0];

        public uint[] InteractionKeyHashes => _interactionKeyHashes;

        [SerializeField] private int _initialStateIndex = -1;
        [SerializeField] private int _initialTrackPointIndex = -1;
        [SerializeField] [Range(0f, 1f)] private float _initialTrackSegmentT = 0f;
        [SerializeField] private GimmickCustomValueOverride[] _customValueOverrides = new GimmickCustomValueOverride[0];

        [Header("Physics")]
        [SerializeField] private string _physicsMaterialKey = "Default";
        public string PhysicsMaterialKey => _physicsMaterialKey;

        [Header("References")]
        [SerializeField] public Collider2D _hitCollider = null;
        [SerializeField] public List<TriggerComponent> _triggers = new List<TriggerComponent>();
        [SerializeField] public List<GimmickActor> _linkedGimmickActors = new List<GimmickActor>();
        [SerializeField] public Rigidbody2D _rigidbody2D = null;
        [SerializeField] public SpriteSheetPack _spriteSheetPack = null;
        [SerializeField] public TrackComponent _trackComponent = null;

        [HideInInspector] [SerializeField] private uint _defaultItemKeyHash = 0u;
        [HideInInspector] [SerializeField] private uint _gimmickActorKeyHashValue = 0;

        [HideInInspector] public bool _isInitialized = false;
        [HideInInspector] public uint _poolKeyHash = 0;

        public bool _isDynamic => _rigidbody2D != null && _rigidbody2D.bodyType == RigidbodyType2D.Dynamic;

        public int InitialStateIndex => _initialStateIndex;
        public int InitialTrackPointIndex => _initialTrackPointIndex;
        public float InitialTrackSegmentT => _initialTrackSegmentT;

        private GimmickActorComponent _gimmickActorComponent = null;
        private uint _runtimeItemKeyHash = 0u;
        private InventoryItemInstance _runtimeItemInstance = null;
        private ItemInfo _itemInfo = null;
        private bool _hasPendingBodyMotion = false;
        private Vector2 _pendingBodyLinearVelocity = Vector2.zero;
        private float _pendingBodyAngularVelocity = 0f;

        protected void Start()
        {
            if(_isInitialized == false)
            {
                GameMaster.Instance._actorManager.ConstructGimmickActor(this, GameMaster.Instance._worldMapManager._currentRoomId, null);
                OnPostConstruct();
            }
        }

        public override void OnActorCreated(ActorID actorId)
        {
            base.OnActorCreated(actorId);

            ClearRuntimeItemGimmick();

            foreach(var item in _triggers)
            {
                item.Initialize();
                item._manualUpdate = true;
            }
        }

        public void ManualUpdateTriggers()
        {
            foreach(var item in _triggers)
            {
                if(item._manualUpdate == false)
                    continue;
                    
                item.UpdateOverlaps();
            }
        }

        public void ResetTriggers()
        {
            foreach(var item in _triggers)
            {
                item.ResetTrigger();
            }
        }

        public void OnPostConstruct()
        {
            _gimmickActorComponent = GetActorComponent<GimmickActorComponent>();

            if (_rigidbody2D != null)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
                _rigidbody2D.angularVelocity = 0f;
            }

            _hasPendingBodyMotion = false;
            _pendingBodyLinearVelocity = Vector2.zero;
            _pendingBodyAngularVelocity = 0f;

            ApplyInitialTrackPointPosition();
            ApplyCustomValueOverrides();
            ApplyItemGimmickData();
        }

        public void ConfigureItemGimmick(uint itemKeyHash)
        {
            _runtimeItemInstance = null;
            _runtimeItemKeyHash = itemKeyHash;
            ApplyItemGimmickData();
        }

        public void ConfigureItemGimmick(InventoryItemInstance itemInstance)
        {
            _runtimeItemInstance = itemInstance;
            _runtimeItemKeyHash = itemInstance != null ? itemInstance.ItemKeyHash : 0u;
            ApplyItemGimmickData(itemInstance != null ? itemInstance.ItemInfo : null);
        }

        public void ConfigureItemGimmick(ItemInfo itemInfo)
        {
            _runtimeItemInstance = null;
            _runtimeItemKeyHash = itemInfo != null ? itemInfo._keyHash : 0u;
            ApplyItemGimmickData(itemInfo);
        }

        public void BuildSerializedItemGimmick(ItemInfo itemInfo)
        {
            ApplyItemGimmickData(itemInfo);
        }

        public SocketFrameData GetCurrentSocketData(string socketName)
        {
            if (string.IsNullOrEmpty(socketName))
                return null;

            GimmickActorComponent gimmickComponent = _gimmickActorComponent != null
                ? _gimmickActorComponent
                : GetActorComponent<GimmickActorComponent>();
            if (gimmickComponent == null)
                return null;

            return gimmickComponent.GetCurrentSocketData(socketName);
        }

        public bool TryGetGimmickSocketLocalPose(string socketName, out Vector3 localPosition, out Quaternion localRotation)
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;

            SocketFrameData socketFrameData = GetCurrentSocketData(socketName);
            if (socketFrameData == null)
                return false;

            localPosition = socketFrameData._position;
            localRotation = Quaternion.Euler(0f, 0f, socketFrameData._rotation);
            return true;
        }

        private void ApplyItemGimmickData(ItemInfo itemInfo = null)
        {
            if (itemInfo != null || ItemKeyHash == 0u)
                _itemInfo = itemInfo;
            else
                RefreshItemGimmickData();

            EnsureItemHitCollider();
            SyncItemHitColliderShape();
        }

        public void ClearRuntimeItemGimmick()
        {
            _runtimeItemKeyHash = 0u;
            _runtimeItemInstance = null;
            _itemInfo = null;
            RefreshItemGimmickData();
        }

        public void ApplyCustomValueOverrides()
        {
            if (_customValueOverrides == null || _customValueOverrides.Length == 0)
                return;

            for (int i = 0; i < _customValueOverrides.Length; i++)
            {
                var item = _customValueOverrides[i];
                if (!item._override || item._nameHash == 0)
                    continue;

                SetCustomValue(EventExecutionSource.Gimmick, item._nameHash, item._value);
            }
        }

        private void ApplyInitialTrackPointPosition()
        {
            if (_trackComponent == null)
                return;

            float segmentT = Mathf.Clamp01(_initialTrackSegmentT);

            if (_trackComponent.Type == TrackType.Circular)
            {
                float angleRad = segmentT * Mathf.PI * 2f;
                Vector3 center = _trackComponent.transform.position;
                Vector3 targetPos = new Vector3(
                    center.x + Mathf.Cos(angleRad) * _trackComponent.Radius,
                    center.y + Mathf.Sin(angleRad) * _trackComponent.Radius,
                    transform.position.z
                );
                transform.position = targetPos;
                return;
            }

            if (_initialTrackPointIndex < 0)
                return;

            IReadOnlyList<Vector2> points = _trackComponent.Points;
            if (points == null || points.Count == 0)
                return;

            int pointCount = points.Count;
            if (_initialTrackPointIndex >= pointCount)
                return;

            if (_trackComponent.Loop)
            {
                int a = _initialTrackPointIndex;
                int b = (a + 1) % pointCount;
                Vector3 pa = _trackComponent.GetPointWorld(a);
                Vector3 pb = _trackComponent.GetPointWorld(b);
                Vector3 pos = Vector3.Lerp(pa, pb, segmentT);
                pos.z = transform.position.z;
                transform.position = pos;
                return;
            }

            if (pointCount < 2)
                return;

            if (_initialTrackPointIndex >= pointCount - 1)
            {
                Vector3 endPos = _trackComponent.GetPointWorld(pointCount - 1);
                endPos.z = transform.position.z;
                transform.position = endPos;
                return;
            }

            {
                int a = _initialTrackPointIndex;
                int b = a + 1;
                Vector3 pa = _trackComponent.GetPointWorld(a);
                Vector3 pb = _trackComponent.GetPointWorld(b);
                Vector3 pos = Vector3.Lerp(pa, pb, segmentT);
                pos.z = transform.position.z;
                transform.position = pos;
            }
        }

        public void ChangeBodyMotionType(RigidbodyType2D bodyType)
        {
            if (_rigidbody2D != null)
            {
                _rigidbody2D.bodyType = bodyType;

                Vector2 linearVelocity = _velocity;
                float angularVelocity = 0f;
                if (TryConsumePendingBodyMotion(out Vector2 pendingLinearVelocity, out float pendingAngularVelocity))
                {
                    linearVelocity = pendingLinearVelocity;
                    angularVelocity = pendingAngularVelocity;
                }
                else if (_gimmickActorComponent != null && _gimmickActorComponent._movementController != null)
                {
                    _gimmickActorComponent._movementController.TryGetAngularVelocity(out angularVelocity);
                }

                _rigidbody2D.linearVelocity = linearVelocity;
                _rigidbody2D.angularVelocity = angularVelocity;
                if(_rigidbody2D.IsSleeping())
                    _rigidbody2D.WakeUp();
            }
        }

        public void CachePendingBodyMotion(Vector2 linearVelocity, float angularVelocity)
        {
            _hasPendingBodyMotion = true;
            _pendingBodyLinearVelocity = linearVelocity;
            _pendingBodyAngularVelocity = angularVelocity;
        }

        private bool TryConsumePendingBodyMotion(out Vector2 linearVelocity, out float angularVelocity)
        {
            if (_hasPendingBodyMotion == false)
            {
                linearVelocity = Vector2.zero;
                angularVelocity = 0f;
                return false;
            }

            linearVelocity = _pendingBodyLinearVelocity;
            angularVelocity = _pendingBodyAngularVelocity;
            _hasPendingBodyMotion = false;
            _pendingBodyLinearVelocity = Vector2.zero;
            _pendingBodyAngularVelocity = 0f;
            return true;
        }

        // private void OnTriggerEnter2D(Collider2D collision)
        // {
        //     collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
        //     _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnTriggerEnter, GimmickEventKeyHash.Rigidbody, actorBase);
        // }

        // private void OnTriggerStay2D(Collider2D collision)
        // {
        //     collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
        //     _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnTriggerStay, GimmickEventKeyHash.Rigidbody, actorBase);
        // }

        // private void OnTriggerExit2D(Collider2D collision)
        // {
        //     collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
        //     _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnTriggerExit, GimmickEventKeyHash.Rigidbody, actorBase);
        // }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
            _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnCollisionEnter, GimmickEventKeyHash.Rigidbody, actorBase);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
            _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnCollisionStay, GimmickEventKeyHash.Rigidbody, actorBase);
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            collision.gameObject.TryGetComponent<ActorBase>(out var actorBase);
            _gimmickActorComponent.ExecuteGimmickEvent(GimmickEventHash.OnCollisionExit, GimmickEventKeyHash.Rigidbody, actorBase);
        }

        private void RefreshItemGimmickData()
        {
            if (_runtimeItemInstance != null && _runtimeItemInstance.IsValid)
            {
                _itemInfo = _runtimeItemInstance.ItemInfo;
                return;
            }

            uint itemKeyHash = ItemKeyHash;
            if (itemKeyHash == 0u)
            {
                _itemInfo = null;
                return;
            }

            if (_itemInfo != null && _itemInfo._keyHash == itemKeyHash)
                return;

            _itemInfo = ResolveItemInfo(itemKeyHash);
        }

        private static ItemInfo ResolveItemInfo(uint itemKeyHash)
        {
            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._itemInfoData == null || itemKeyHash == 0u)
                return null;

            return master._itemInfoData.FindItemInfo(itemKeyHash);
        }

        private void EnsureItemHitCollider()
        {
            if (_defaultItemKeyHash == 0u && _runtimeItemKeyHash == 0u)
                return;

            PolygonCollider2D polygonCollider = _hitCollider as PolygonCollider2D;
            if (polygonCollider == null)
            {
                polygonCollider = GetComponent<PolygonCollider2D>();
                if (polygonCollider == null)
                    polygonCollider = gameObject.AddComponent<PolygonCollider2D>();

                _hitCollider = polygonCollider;
            }

            polygonCollider.isTrigger = false;
        }

        private void SyncItemHitColliderShape()
        {
            PolygonCollider2D polygonCollider = _hitCollider as PolygonCollider2D;
            if (polygonCollider == null)
                return;

            ItemInfo itemInfo = _itemInfo;
            Sprite sprite = itemInfo != null ? itemInfo._sprite : null;
            if (sprite == null)
            {
                polygonCollider.pathCount = 0;
                return;
            }

            int shapeCount = sprite.GetPhysicsShapeCount();
            if (shapeCount <= 0)
            {
                polygonCollider.pathCount = 0;
                return;
            }

            polygonCollider.pathCount = shapeCount;
            Vector2 pivotOffset = GetSpritePhysicsShapePivotOffset(sprite);

            List<Vector2> points = new List<Vector2>();
            for (int shapeIndex = 0; shapeIndex < shapeCount; shapeIndex++)
            {
                points.Clear();
                sprite.GetPhysicsShape(shapeIndex, points);
                ApplyOffset(points, pivotOffset);
                polygonCollider.SetPath(shapeIndex, points);
            }
        }

        private static Vector2 GetSpritePhysicsShapePivotOffset(Sprite sprite)
        {
            if (sprite == null)
                return Vector2.zero;

            return sprite.bounds.center;
        }

        private static void ApplyOffset(List<Vector2> points, Vector2 offset)
        {
            if (points == null || points.Count == 0 || offset == Vector2.zero)
                return;

            for (int i = 0; i < points.Count; i++)
            {
                points[i] -= offset;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(_gimmickActorKeyString))
                _gimmickActorKeyHashValue = MathEx.ComputeHash(_gimmickActorKeyString);
            else
                _gimmickActorKeyHashValue = 0;

            if (!string.IsNullOrEmpty(_defaultItemKeyString))
                _defaultItemKeyHash = MathEx.ComputeHash(_defaultItemKeyString);
            else
                _defaultItemKeyHash = 0u;

            EnsureItemHitCollider();

            if (_interactionKeyStrings == null || _interactionKeyStrings.Length == 0)
            {
                _interactionKeyHashes = new uint[0];
                return;
            }

            _interactionKeyHashes = new uint[_interactionKeyStrings.Length];
            for (int i = 0; i < _interactionKeyStrings.Length; i++)
            {
                string key = _interactionKeyStrings[i];
                if (string.IsNullOrEmpty(key))
                {
                    _interactionKeyHashes[i] = 0u;
                    continue;
                }

                _interactionKeyHashes[i] = MathEx.ComputeHash(key);
            }
        }
#endif

    }
}
