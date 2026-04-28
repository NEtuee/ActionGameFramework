using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public static class ItemSpawnUtility
    {
        private const float kDroppedItemScatterYOffset = 0.5f;
        private const float kDroppedItemShotMinAngle = 45f;
        private const float kDroppedItemShotMaxAngle = 135f;
        private const float kDroppedItemShotMinSpeed = 12f;
        private const float kDroppedItemShotMaxSpeed = 15f;

        public static GimmickActor SpawnPickupGimmick(ActorBase sourceActor, uint itemKeyHash, Vector3 position)
        {
            if (sourceActor == null || itemKeyHash == 0u)
                return null;

            ItemInfo itemInfo = ResolveItemInfo(itemKeyHash);
            return SpawnPickupGimmick(sourceActor, itemInfo, position);
        }

        public static GimmickActor SpawnPickupGimmick(ActorBase sourceActor, InventoryItemInstance itemInstance, Vector3 position)
        {
            if (sourceActor == null || itemInstance == null || !itemInstance.IsValid)
                return null;

            ItemInfo itemInfo = itemInstance.ItemInfo;
            if (itemInfo == null || itemInfo.HasPickupGimmick == false)
                return null;

            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._actorManager == null)
                return null;

            return master._actorManager.SpawnGimmickActor(
                itemInfo.PickupGimmickKeyHash,
                position,
                sourceActor._actorRoomId,
                sourceActor,
                itemInfo._keyHash,
                itemInstance);
        }

        public static GimmickActor SpawnPickupGimmick(ActorBase sourceActor, ItemInfo itemInfo, Vector3 position)
        {
            if (sourceActor == null || itemInfo == null || itemInfo.HasPickupGimmick == false)
                return null;

            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._actorManager == null)
                return null;

            InventoryItemInstance itemInstance = InventoryActorComponent.CreateItemInstance(itemInfo);

            return master._actorManager.SpawnGimmickActor(
                itemInfo.PickupGimmickKeyHash,
                position,
                sourceActor._actorRoomId,
                sourceActor,
                itemInfo._keyHash,
                itemInstance);
        }

        public static int SpawnDroppedPickupGimmicks(ActorBase sourceActor, ItemInfo itemInfo, int count, Vector3 position, float scatterRadius = 0f)
        {
            if (sourceActor == null || itemInfo == null || count <= 0)
                return 0;

            return SpawnDroppedPickupGimmicks(count, index => SpawnPickupGimmick(sourceActor, itemInfo, position + BuildScatterOffset(scatterRadius)));
        }

        public static int SpawnDroppedPickupGimmicks(ActorBase sourceActor, List<InventoryItemInstance> itemInstances, Vector3 position, float scatterRadius = 0f)
        {
            if (sourceActor == null || itemInstances == null || itemInstances.Count == 0)
                return 0;

            return SpawnDroppedPickupGimmicks(itemInstances.Count, index =>
            {
                InventoryItemInstance itemInstance = itemInstances[index];
                return itemInstance != null && itemInstance.IsValid
                    ? SpawnPickupGimmick(sourceActor, itemInstance, position + BuildScatterOffset(scatterRadius))
                    : null;
            });
        }

        private static ItemInfo ResolveItemInfo(uint itemKeyHash)
        {
            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._itemInfoData == null || itemKeyHash == 0u)
                return null;

            return master._itemInfoData.FindItemInfo(itemKeyHash);
        }

        private static int SpawnDroppedPickupGimmicks(int count, Func<int, GimmickActor> spawnFunc)
        {
            int spawnCount = 0;
            for (int i = 0; i < count; i++)
            {
                GimmickActor gimmickActor = spawnFunc != null ? spawnFunc(i) : null;
                if (gimmickActor == null)
                    continue;

                spawnCount++;
                StartDroppedPickupShot(gimmickActor);
            }

            return spawnCount;
        }

        private static Vector3 BuildScatterOffset(float scatterRadius)
        {
            Vector2 offset = scatterRadius > 0f ? UnityEngine.Random.insideUnitCircle * scatterRadius : Vector2.zero;
            offset += Vector2.up * kDroppedItemScatterYOffset;
            return new Vector3(offset.x, offset.y, 0f);
        }

        private static void StartDroppedPickupShot(GimmickActor gimmickActor)
        {
            GimmickActorComponent gimmickComponent = gimmickActor != null ? gimmickActor.GetActorComponent<GimmickActorComponent>() : null;
            if (gimmickComponent == null)
                return;

            ShotParams shotParams = ShotParams.FromAngle(
                UnityEngine.Random.Range(kDroppedItemShotMinAngle, kDroppedItemShotMaxAngle),
                UnityEngine.Random.Range(kDroppedItemShotMinSpeed, kDroppedItemShotMaxSpeed),
                false);
            gimmickComponent._movementController.StartShot(shotParams, 1);
        }
    }
}