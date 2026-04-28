using System;
using System.Collections.Generic;

namespace GameFramework
{
    public readonly struct CharacterSpawnBindingDescriptor
    {
        public readonly CharacterSpawnEntry _spawnEntry;
        public readonly string _bindingId;
        public readonly string _bindingKey;
        public readonly string _characterKey;
        public readonly bool _isSequenceOwned;
        public readonly int _roomId;

        public CharacterSpawnBindingDescriptor(CharacterSpawnEntry spawnEntry, bool isSequenceOwned, int roomId)
        {
            _spawnEntry = spawnEntry;
            _bindingId = spawnEntry != null ? spawnEntry._spawnId : string.Empty;
            _bindingKey = spawnEntry != null ? spawnEntry._bindingKey : string.Empty;
            _characterKey = spawnEntry != null ? spawnEntry._characterKey : string.Empty;
            _isSequenceOwned = isSequenceOwned;
            _roomId = roomId;
        }
    }

    public static class CharacterSpawnBindingUtility
    {
        public static void CollectDescriptors(SequenceAsset sequenceAsset, List<CharacterSpawnBindingDescriptor> descriptors)
        {
            if (descriptors == null)
                return;

            descriptors.Clear();
            if (sequenceAsset == null)
                return;

            CollectDescriptors(sequenceAsset._characterSpawns, descriptors, isSequenceOwned: true, roomId: sequenceAsset._roomId);

            RoomData roomData = GetRoomData(sequenceAsset);
            if (roomData != null)
                CollectDescriptors(roomData._characterSpawns, descriptors, isSequenceOwned: false, roomId: roomData._roomId);
        }

        public static bool TryFindDescriptor(SequenceAsset sequenceAsset, string bindingId, string bindingKey, out CharacterSpawnBindingDescriptor descriptor)
        {
            descriptor = default;
            if (sequenceAsset == null)
                return false;

            if (TryFindDescriptor(sequenceAsset._characterSpawns, bindingId, bindingKey, isSequenceOwned: true, roomId: sequenceAsset._roomId, out descriptor))
                return true;

            RoomData roomData = GetRoomData(sequenceAsset);
            return roomData != null
                && TryFindDescriptor(roomData._characterSpawns, bindingId, bindingKey, isSequenceOwned: false, roomId: roomData._roomId, out descriptor);
        }

        public static bool TryResolveRuntimeActorBinding(SequenceContext context, string bindingId, string bindingKey, out ActorBase actor)
        {
            actor = null;
            if (context == null)
                return false;

            if (TryResolveBindingKey(context._sequenceAsset, bindingId, bindingKey, out string resolvedBindingKey))
            {
                if (TryResolveActorByKey(context, resolvedBindingKey, out actor))
                    return true;
            }

            return TryResolveActorByKey(context, bindingKey, out actor);
        }

        public static bool TryResolveBindingKey(SequenceAsset sequenceAsset, string bindingId, string bindingKey, out string resolvedBindingKey)
        {
            resolvedBindingKey = string.Empty;
            if (TryFindDescriptor(sequenceAsset, bindingId, bindingKey, out CharacterSpawnBindingDescriptor descriptor) == false)
                return false;
            if (descriptor._spawnEntry == null || descriptor._spawnEntry.HasBindingKey == false)
                return false;

            resolvedBindingKey = descriptor._spawnEntry._bindingKey;
            return true;
        }

        public static bool TryResolveCharacterName(SequenceAsset sequenceAsset, string bindingId, string bindingKey, out string characterName)
        {
            characterName = string.Empty;
            if (TryFindDescriptor(sequenceAsset, bindingId, bindingKey, out CharacterSpawnBindingDescriptor descriptor) == false)
                return false;
            if (string.IsNullOrWhiteSpace(descriptor._characterKey))
                return false;

            characterName = descriptor._characterKey;
            return true;
        }

        private static void CollectDescriptors(CharacterSpawnEntry[] spawnEntries, List<CharacterSpawnBindingDescriptor> descriptors, bool isSequenceOwned, int roomId)
        {
            if (spawnEntries == null || spawnEntries.Length == 0)
                return;

            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null)
                    continue;

                spawnEntry.EnsureSpawnId();
                descriptors.Add(new CharacterSpawnBindingDescriptor(spawnEntry, isSequenceOwned, roomId));
            }
        }

        private static bool TryFindDescriptor(
            CharacterSpawnEntry[] spawnEntries,
            string bindingId,
            string bindingKey,
            bool isSequenceOwned,
            int roomId,
            out CharacterSpawnBindingDescriptor descriptor)
        {
            descriptor = default;
            if (spawnEntries == null || spawnEntries.Length == 0)
                return false;

            bool hasBindingId = string.IsNullOrWhiteSpace(bindingId) == false;
            bool hasBindingKey = string.IsNullOrWhiteSpace(bindingKey) == false;
            if (hasBindingId == false && hasBindingKey == false)
                return false;

            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null)
                    continue;

                spawnEntry.EnsureSpawnId();
                if (MatchesBinding(spawnEntry, bindingId, bindingKey, hasBindingId, hasBindingKey) == false)
                    continue;

                descriptor = new CharacterSpawnBindingDescriptor(spawnEntry, isSequenceOwned, roomId);
                return true;
            }

            return false;
        }

        private static bool TryResolveActorByKey(SequenceContext context, string bindingKey, out ActorBase actor)
        {
            actor = null;
            if (context == null || string.IsNullOrWhiteSpace(bindingKey))
                return false;

            if (context.TryResolveRawBinding(bindingKey, out object rawBinding) == false)
                return false;

            actor = rawBinding as ActorBase;
            return actor != null;
        }

        private static bool MatchesBinding(CharacterSpawnEntry spawnEntry, string bindingId, string bindingKey, bool hasBindingId, bool hasBindingKey)
        {
            if (spawnEntry == null)
                return false;

            if (hasBindingId && string.Equals(spawnEntry._spawnId, bindingId, StringComparison.Ordinal))
                return true;
            if (hasBindingKey && string.Equals(spawnEntry._bindingKey, bindingKey, StringComparison.Ordinal))
                return true;

            return false;
        }

        private static RoomData GetRoomData(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null || sequenceAsset._worldMapData == null || sequenceAsset._worldMapData._rooms == null)
                return null;

            RoomData[] rooms = sequenceAsset._worldMapData._rooms;
            for (int i = 0; i < rooms.Length; i++)
            {
                RoomData roomData = rooms[i];
                if (roomData == null)
                    continue;
                if (roomData._roomId != sequenceAsset._roomId)
                    continue;

                return roomData;
            }

            return null;
        }
    }
}