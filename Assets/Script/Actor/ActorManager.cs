using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace GameFramework
{
    public class ActorManager
    {
        private static ActorID _nextActorId = ActorID.Invalid;
        private static ActorID GenerateNextActorId()
        {
            if (_nextActorId == ActorID.Invalid)
                _nextActorId = 0;

            return ++_nextActorId;
        }

        private GameObject _actorPrefab;
        public Material _characterMaterial { get; private set; } = null;
        private SimpleGameObjectPool<ActorBase> _actorPool = null;
        private Dictionary<uint, SimpleGameObjectPool<GimmickActor>> _gimmickPools = new Dictionary<uint, SimpleGameObjectPool<GimmickActor>>();

        private Dictionary<ActorID, ActorBase> _actorIdToActor = new Dictionary<ActorID, ActorBase>();

        private List<ActorBase> _activeActors = new List<ActorBase>();
        private List<ActorBase> _actorsToBeReleased = new List<ActorBase>();

        private readonly List<ActorID> _destroyedActorIdCache = new List<ActorID>(16);
        private readonly List<ActorBase> _rotatedRectQueryResults = new List<ActorBase>(16);

        private SpatialActorGrid _spatialActorGrid = new SpatialActorGrid();

        public void Initialize(GameObject actorPrefab, Material characterMaterial)
        {
            _actorPrefab = actorPrefab;
            _characterMaterial = characterMaterial;
            _actorPool = new SimpleGameObjectPool<ActorBase>(_actorPrefab);
        }

        public void OnUpdateFrame(float deltaTime)
        {
            bool hadExternallyDestroyed = SweepNullActorsFromActiveList();
            if (hadExternallyDestroyed)
                CleanupNullActorsFromIdMapAndGrid();

            for (int i = 0; i < _activeActors.Count; i++)
            {
                var actor = _activeActors[i];
                if(actor.gameObject.activeInHierarchy == false)
                    continue;

                if (actor.IsDead())
                {
                    actor.OnPreUpdateActorComponents(deltaTime);
                    continue;
                }
                else if (actor._actorType == ActorType.Character)
                {
                    CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                    _spatialActorGrid.UpdateActor(actor._actorId, actor.GetCenterPosition(), characterActorComponent._capsuleAABB);
                }
                else
                {
                    GimmickActor gimmickActor = actor as GimmickActor;
                    if(gimmickActor._isSearchable || gimmickActor._isAttackable || gimmickActor._poolKeyHash != 0)
                    {
                        if(gimmickActor._hitCollider != null)
                        {
                            Bounds bounds = gimmickActor._hitCollider.bounds;
                            _spatialActorGrid.UpdateActor(actor._actorId, bounds.center, bounds.size);
                        }
                        else
                            _spatialActorGrid.UpdateActor(actor._actorId, actor._transform.position, new Vector3(1, 1, 1));
                    }
                }

                actor.OnPreUpdateActorComponents(deltaTime);
            }

            Physics2D.SyncTransforms();

            for (int i = 0; i < _activeActors.Count; i++)
            {
                var actor = _activeActors[i];
                actor.OnUpdateActorComponents(deltaTime);
            }

            for (int i = 0; i < _activeActors.Count; i++)
            {
                var actor = _activeActors[i];
                var status = actor.GetActorComponent<StatusActorComponent>();

                bool shouldRelease = actor._released;
                if (status != null && status.isDead() == false)
                    status.ClearDeadHandled();

                if (shouldRelease == false && status != null && status.TryMarkDeadHandled())
                {
                    actor.GetActorComponent<SkillActorComponent>()?.ExecuteEventRegistry(EventRegistryID.kEventRegistryID_OnDead);
                    actor.GetActorComponent<CharacterActorComponent>()?.TryDropDeathItems();
                    _spatialActorGrid.RemoveActor(actor._actorId);
                    shouldRelease = actor._released;
                }

                if (shouldRelease)
                    _actorsToBeReleased.Add(actor);
            }

            for (int i = 0; i < _actorsToBeReleased.Count; i++)
            {
                ReleaseActor(_actorsToBeReleased[i]);
            }

            _actorsToBeReleased.Clear();

        }

#if (UNITY_EDITOR)
        public void DrawDebugGizmos(Vector3 cameraPosition)
        {
            bool hadExternallyDestroyed = SweepNullActorsFromActiveList();
            if (hadExternallyDestroyed)
                CleanupNullActorsFromIdMapAndGrid();

            //_spatialActorGrid.DrawDebugGizmos(cameraPosition);
            for (int i = 0; i < _activeActors.Count; i++)
            {
                _activeActors[i].OnDrawGizmos();
            }
        }

#endif

        private bool SweepNullActorsFromActiveList()
        {
            bool removedAny = false;
            for (int i = _activeActors.Count - 1; i >= 0; --i)
            {
                if (_activeActors[i] != null)
                    continue;

                _activeActors.RemoveAt(i);
                removedAny = true;
            }

            return removedAny;
        }

        private void CleanupNullActorsFromIdMapAndGrid()
        {
            if (_actorIdToActor.Count == 0)
                return;

            _destroyedActorIdCache.Clear();

            foreach (var kvp in _actorIdToActor)
            {
                if (kvp.Value == null)
                    _destroyedActorIdCache.Add(kvp.Key);
            }

            for (int i = 0; i < _destroyedActorIdCache.Count; i++)
            {
                ActorID id = _destroyedActorIdCache[i];
                _spatialActorGrid.RemoveActor(id);
                _actorIdToActor.Remove(id);
            }

            _destroyedActorIdCache.Clear();
        }

        public ActorBase CreateCharacterActor(string characterInfoName, int roomId, Vector3 position, ActorID summoner)
        {
            ActorID actorId = GenerateNextActorId();

            bool isCreated = false;
            ActorBase actor = _actorPool.Get(out isCreated);
            if (actor == null)
            {
                DebugUtill.Assert(false, "엑터 생성 실패. 확인 필요!!");
                return null;
            }

            CharacterInfo characterInfo = GameMaster.Instance._characterInfoData.FindCharacterInfo(characterInfoName);
            if (characterInfo == null)
            {
                DebugUtill.Assert(false, $"CharacterInfo를 찾을 수 없습니다. [name: {characterInfoName}]");
                return null;
            }

            actor.gameObject.name = characterInfo._name;
            actor._transform.position = position;
            actor._actorRoomId = roomId;
            actor._summonActorId = summoner;
            actor._controlType = ActorControlType.None;

            // 액터 컴포넌트 초기 설정 (초기화)
            if (isCreated)
                AddComponentsToCharacterActor(actor);

            // 액터 데이터 세팅
            actor.GetActorComponent<CharacterActorComponent>().SetCharacterInfo(characterInfo);
            actor.OnActorCreated(actorId);

            actor.GetActorComponent<InteractionActorComponent>()?.BuildResolvedInteractions(characterInfo._interactionKeyHashes);

            if (string.IsNullOrEmpty(characterInfo._allyInfoDataName) == false)
            {
                AllyInfo allyInfo = GameMaster.Instance._allyInfoData.FindAllyInfo(characterInfo._allyInfoDataName);
                if (allyInfo == null)
                {
                    DebugUtill.Assert(false, $"Character[{characterInfo._name}]의 AllyInfo를 찾을 수 없습니다. [name: {characterInfo._allyInfoDataName}]");
                    return null;
                }

                actor.GetActorComponent<TargetActorComponent>().SetAllyInfo(allyInfo);
            }

            // 컴포넌트 초기화
            actor.InitializeComponents();

            AddActor(actor);
            ApplyCharacterSpawnSkills(actor, characterInfo);

            foreach(var item in characterInfo._summonCharacterNames)
            {
                CreateCharacterActor(item, roomId, position, actor._actorId);
            }

            return actor;
        }

        public void ConstructGimmickActor(GimmickActor gimmickActor, int roomId, ActorBase summoner, bool addComponents = true, uint itemKeyHash = 0u, InventoryItemInstance itemInstance = null)
        {
            ActorID actorId = GenerateNextActorId();
            gimmickActor._actorRoomId = roomId;
            gimmickActor._controlType = ActorControlType.None;
            gimmickActor._actorType = ActorType.Gimmick;

            if (addComponents)
                AddComponentsToGimmick(gimmickActor);
            gimmickActor.OnActorCreated(actorId);
            if (itemInstance != null)
                gimmickActor.ConfigureItemGimmick(itemInstance);
            else
                gimmickActor.ConfigureItemGimmick(itemKeyHash);

            gimmickActor.GetActorComponent<InteractionActorComponent>().BuildResolvedInteractions(gimmickActor.InteractionKeyHashes);

            if(summoner != null)
                gimmickActor.GetActorComponent<TargetActorComponent>().SetAllyInfo(summoner.GetActorComponent<TargetActorComponent>()._allyInfo);
            else
                gimmickActor.GetActorComponent<TargetActorComponent>().SetAllyInfo(null);

            gimmickActor.InitializeComponents();

            gimmickActor._isInitialized = true;

            AddActor(gimmickActor);
        }

        static public void AddComponentsToCharacterActor(ActorBase actor)
        {
            // 실제 실행 순서는 ActorComponentType Enum 순서대로 됨
            actor.AddActorComponent<StatusActorComponent>();
            actor.AddActorComponent<CooltimeActorComponent>();
            actor.AddActorComponent<AIActorComponent>();
            actor.AddActorComponent<CharacterActorComponent>();
            actor.AddActorComponent<TargetActorComponent>();
            actor.AddActorComponent<InventoryActorComponent>();
            actor.AddActorComponent<SkillActorComponent>();
            actor.AddActorComponent<InputActorComponent>();
            actor.AddActorComponent<RenderActorComponent>();
            actor.AddActorComponent<AttackActorComponent>();
            actor.AddActorComponent<EnvironmentActorComponent>();
            actor.AddActorComponent<EffectActorComponent>();
            actor.AddActorComponent<InteractionActorComponent>();
            actor.AddActorComponent<CatchActorComponent>();
        }

        static public void AddComponentsToGimmick(ActorBase actor)
        {
            // 실제 실행 순서는 ActorComponentType Enum 순서대로 됨
            // actor.AddActorComponent<StatusActorComponent>();
            actor.AddActorComponent<GimmickActorComponent>();
            actor.AddActorComponent<TargetActorComponent>();
            //actor.AddActorComponent<SkillActorComponent>();
            actor.AddActorComponent<RenderActorComponent>();
            actor.AddActorComponent<AttackActorComponent>();
            actor.AddActorComponent<EffectActorComponent>();
            actor.AddActorComponent<InteractionActorComponent>();
            actor.AddActorComponent<CatchActorComponent>();
        }


        public GimmickActor SpawnGimmickActor(uint gimmickKeyHash, Vector3 position, int roomId, ActorBase summoner, uint itemKeyHash = 0u, InventoryItemInstance itemInstance = null)
        {
            GimmickPrefabData prefabData = GameMaster.Instance._gimmickPrefabData;
            if (prefabData == null)
            {
                DebugUtill.Assert(false, "GimmickPrefabData가 할당되지 않았습니다.");
                return null;
            }

            GimmickActor prefab = prefabData.FindPrefab(gimmickKeyHash);
            if (prefab == null)
            {
                DebugUtill.Assert(false, $"GimmickPrefab을 찾을 수 없습니다. [keyHash: {gimmickKeyHash}]");
                return null;
            }

            SimpleGameObjectPool<GimmickActor> pool = GetOrCreateGimmickPool(gimmickKeyHash, prefab);
            bool isCreated = false;
            GimmickActor instance = pool.Get(out isCreated);

            instance._transform.position = position;
            instance._transform.rotation = Quaternion.identity;
            instance._summonActorId = summoner._actorId;
            instance._poolKeyHash = gimmickKeyHash;
            instance.SetDirection(Vector2.right);
            instance.SetVelocity(Vector2.zero);

            ConstructGimmickActor(instance, roomId, summoner, isCreated, itemKeyHash, itemInstance);
            instance.OnPostConstruct();

            return instance;
        }

        private static void ApplyCharacterSpawnSkills(ActorBase actor, CharacterInfo characterInfo)
        {
            if (actor == null || characterInfo == null)
                return;

            string[] spawnSkillNames = characterInfo._spawnSkillNames;
            if (spawnSkillNames == null || spawnSkillNames.Length == 0)
                return;

            SkillActorComponent skillComponent = actor.GetActorComponent<SkillActorComponent>();
            if (skillComponent == null)
                return;

            SkillInfoData skillInfoData = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._skillInfoData : null;
            if (skillInfoData == null)
                return;

            SkillApplySource source = new SkillApplySource(SkillApplySourceType.Spawn);
            for (int i = 0; i < spawnSkillNames.Length; i++)
            {
                string skillName = spawnSkillNames[i];
                if (string.IsNullOrWhiteSpace(skillName))
                    continue;

                SkillInfo skillInfo = skillInfoData.FindSkillInfo(skillName);
                if (skillInfo == null)
                {
                    DebugUtill.Assert(false, $"Character[{characterInfo._name}]의 스폰 스킬을 찾을 수 없습니다. [name: {skillName}]");
                    continue;
                }

                skillComponent.ApplySkillFromSource(actor, skillInfo, source);
            }
        }

        private SimpleGameObjectPool<GimmickActor> GetOrCreateGimmickPool(uint keyHash, GimmickActor prefab)
        {
            if (_gimmickPools.TryGetValue(keyHash, out var pool))
                return pool;

            pool = new SimpleGameObjectPool<GimmickActor>(prefab.gameObject);
            _gimmickPools[keyHash] = pool;
            return pool;
        }

        public GimmickActor SpawnGimmickActor(string gimmickKey, Vector3 position, int roomId, ActorBase summoner, uint itemKeyHash = 0u, InventoryItemInstance itemInstance = null)
        {
            uint keyHash = MathEx.ComputeHash(gimmickKey);
            return SpawnGimmickActor(keyHash, position, roomId, summoner, itemKeyHash, itemInstance);
        }

        public List<ActorBase> GetNearActors(Vector3 position, float range)
        {
            return _spatialActorGrid.GetActorsInRange(position, range);
        }

        public List<ActorBase> GetActorsInRect(Vector3 position, Vector2 rect)
        {
            return _spatialActorGrid.GetActorsInRect(position, rect);
        }

        public List<ActorBase> GetActorsInRect(Vector3 position, Vector2 rect, float rotationDeg)
        {
            bool useRotatedFilter = Mathf.Abs(Mathf.DeltaAngle(rotationDeg, 0f)) > 0.01f;
            if (useRotatedFilter == false)
                return _spatialActorGrid.GetActorsInRect(position, rect);

            OBB2D searchObb = new OBB2D((Vector2)position, rect * 0.5f, rotationDeg);
            ComputeObbAabb(in searchObb, out Vector2 aabbCenter, out Vector2 aabbSize);

            List<ActorBase> candidates = _spatialActorGrid.GetActorsInRect(aabbCenter, aabbSize);
            _rotatedRectQueryResults.Clear();

            for (int i = 0; i < candidates.Count; i++)
            {
                ActorBase actor = candidates[i];
                if (IsActorInsideSearchObb(actor, searchObb) == false)
                    continue;

                _rotatedRectQueryResults.Add(actor);
            }

            return _rotatedRectQueryResults;
        }

        public List<ActorBase> GetActorsInSweptRect(Vector2 startCenter, Vector2 endCenter, Vector2 rectSize, Vector2 filterCenter, Vector2 filterSize)
        {
            return _spatialActorGrid.GetActorsInSweptRect(startCenter, endCenter, rectSize, filterCenter, filterSize);
        }

        private static void ComputeObbAabb(in OBB2D obb, out Vector2 center, out Vector2 size)
        {
            float rad = obb.rotationDeg * Mathf.Deg2Rad;
            float absCos = Mathf.Abs(Mathf.Cos(rad));
            float absSin = Mathf.Abs(Mathf.Sin(rad));

            float extentX = obb.halfExtents.x * absCos + obb.halfExtents.y * absSin;
            float extentY = obb.halfExtents.x * absSin + obb.halfExtents.y * absCos;

            center = obb.center;
            size = new Vector2(extentX * 2f, extentY * 2f);
        }

        private static bool IsActorInsideSearchObb(ActorBase actor, in OBB2D searchObb)
        {
            if (actor == null)
                return false;

            if (actor._actorType == ActorType.Character)
            {
                CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                if (character == null || character._characterPhysicsController == null || character._isIgnoreCollision)
                    return false;

                OBB2D actorObb = character._characterPhysicsController.GetBodyObb(actor._transform.position);
                return OBB2D.Overlaps(in searchObb, in actorObb);
            }

            if (actor._actorType == ActorType.Gimmick)
            {
                GimmickActor gimmick = actor as GimmickActor;
                if (gimmick != null && gimmick._hitCollider != null)
                {
                    if (gimmick._hitCollider.enabled == false)
                        return false;

                    OBB2D actorObb = BuildGimmickColliderObb(gimmick._transform, gimmick._hitCollider);
                    return OBB2D.Overlaps(in searchObb, in actorObb);
                }
            }

            return OBB2D.ContainsPoint(in searchObb, actor._transform.position);
        }

        private static OBB2D BuildGimmickColliderObb(Transform ownerTransform, Collider2D collider)
        {
            Vector3 lossy = ownerTransform.lossyScale;
            Vector2 absScale = new Vector2(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
            Vector3 centerWorld = ownerTransform.TransformPoint(collider.offset);
            Vector2 halfSize = Vector2.Scale(collider.bounds.size * 0.5f, absScale);
            float rotation = ownerTransform.eulerAngles.z;
            return new OBB2D(new Vector2(centerWorld.x, centerWorld.y), halfSize, rotation);
        }

        public void ReleaseAllActors()
        {
            for (int i = _activeActors.Count - 1; i >= 0; --i)
            {
                ReleaseActor(_activeActors[i]);
            }
        }

        public void ReleaseActorsInRoom(int roomId)
        {
            for (int i = _activeActors.Count - 1; i >= 0; --i)
            {
                ActorBase actor = _activeActors[i];
                if (actor == null)
                    continue;

                if (actor._actorRoomId != roomId)
                    continue;

                if (actor._controlType == ActorControlType.Input)
                    continue;

                if (actor._currentAttachType == ActorAttachType.Actor)
                {
                    ActorBase attachedActor = GetActorById(actor._attachedActorId);
                    if (attachedActor != null && attachedActor._controlType == ActorControlType.Input)
                        continue;
                }

                ReleaseActor(actor);
            }
        }

        public void ReleaseAllActorsWithoutInputControl_DEV()
        {
            for (int i = _activeActors.Count - 1; i >= 0; --i)
            {
                ActorBase actor = _activeActors[i];
                if (actor._controlType == ActorControlType.Input)
                    continue;

                ReleaseActor(actor);
            }
        }

        public ActorBase GetActorById(ActorID actorId)
        {
            if (actorId.IsValid() == false)
                return null;

            ActorBase actor = null;
            _actorIdToActor.TryGetValue(actorId, out actor);
            return actor;
        }

        public bool ReleaseActorById(ActorID actorId)
        {
            if (actorId.IsValid() == false)
                return false;

            ActorBase actor = GetActorById(actorId);
            if (actor == null)
                return false;

            ReleaseActor(actor);
            return true;
        }

        private void AddActor(ActorBase actor)
        {
            if (actor == null)
                return;

            _activeActors.Add(actor);
            _actorIdToActor.Add(actor._actorId, actor);
        }

        private void ReleaseActor(ActorBase actor)
        {
            if (actor == null)
                return;

            ActorID targetActorId = actor._actorId;

            actor.OnReleaseActorToPool();

            _spatialActorGrid.RemoveActor(targetActorId);

            ListExtension.FastRemove(_activeActors, actor);
            _actorIdToActor.Remove(targetActorId);

            if (actor._actorType == ActorType.Gimmick)
            {
                GimmickActor gimmickActor = actor as GimmickActor;
                if (gimmickActor._poolKeyHash != 0 && _gimmickPools.TryGetValue(gimmickActor._poolKeyHash, out var pool))
                    pool.Return(gimmickActor);
                else
                    GameObject.Destroy(actor.gameObject);
            }
            else
            {
                _actorPool.Return(actor);
            }
        }
    }
}