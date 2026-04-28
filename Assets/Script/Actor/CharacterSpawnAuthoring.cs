using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class CharacterSpawnEntry
    {
        [HideInInspector]
        public string _spawnId = string.Empty;
        [KeySelector(KeySelectorIds.CharacterInfo)]
        public string _characterKey = string.Empty;
        public string _bindingKey = string.Empty;
        public Vector3 _localPosition = Vector3.zero;
        public bool _faceLeft = false;

        public bool HasCharacterKey => string.IsNullOrWhiteSpace(_characterKey) == false;
        public bool HasBindingKey => string.IsNullOrWhiteSpace(_bindingKey) == false;

        public void EnsureSpawnId()
        {
            if (string.IsNullOrWhiteSpace(_spawnId) == false)
                return;

            _spawnId = Guid.NewGuid().ToString("N");
        }

        public Vector2 GetFacingDirection()
        {
            return _faceLeft ? Vector2.left : Vector2.right;
        }
    }

    public static class CharacterSpawnRuntimeUtility
    {
        public static bool TryGetActorManager(out ActorManager actorManager)
        {
            actorManager = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._actorManager : null;
            return actorManager != null;
        }

        public static int SpawnCharacters(
            CharacterSpawnEntry[] spawnEntries,
            int roomId,
            Transform originTransform,
            SequenceBindingSet bindingSet = null,
            List<ActorID> spawnedActorIds = null)
        {
            if (spawnEntries == null || spawnEntries.Length == 0)
                return 0;
            if (originTransform == null)
                return 0;

            if (TryGetActorManager(out ActorManager actorManager) == false)
                return 0;

            int spawnCount = 0;
            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (TrySpawnCharacter(actorManager, spawnEntry, roomId, originTransform, bindingSet, spawnedActorIds) == false)
                    continue;

                spawnCount++;
            }

            return spawnCount;
        }

        public static bool TrySpawnCharacter(
            ActorManager actorManager,
            CharacterSpawnEntry spawnEntry,
            int roomId,
            Transform originTransform,
            SequenceBindingSet bindingSet = null,
            List<ActorID> spawnedActorIds = null)
        {
            if (actorManager == null || spawnEntry == null || spawnEntry.HasCharacterKey == false || originTransform == null)
                return false;

            Vector3 worldPosition = originTransform.TransformPoint(spawnEntry._localPosition);
            ActorBase actor = actorManager.CreateCharacterActor(spawnEntry._characterKey, roomId, worldPosition, ActorID.Invalid);
            if (actor == null)
                return false;

            spawnEntry.EnsureSpawnId();

            Vector2 facingDirection = spawnEntry.GetFacingDirection();
            if (facingDirection.sqrMagnitude > 0.0001f)
                actor.SetDirection(facingDirection);

            if (bindingSet != null)
            {
                bindingSet.SetBinding(spawnEntry._spawnId, actor);
                if (spawnEntry.HasBindingKey)
                    bindingSet.SetBinding(spawnEntry._bindingKey, actor);
            }

            if (spawnedActorIds != null)
                spawnedActorIds.Add(actor._actorId);

            return true;
        }

        public static void ReleaseSpawnedActors(List<ActorID> spawnedActorIds)
        {
            if (spawnedActorIds == null || spawnedActorIds.Count == 0)
                return;
            if (TryGetActorManager(out ActorManager actorManager) == false)
                return;

            for (int i = 0; i < spawnedActorIds.Count; i++)
                actorManager.ReleaseActorById(spawnedActorIds[i]);

            spawnedActorIds.Clear();
        }
    }
}