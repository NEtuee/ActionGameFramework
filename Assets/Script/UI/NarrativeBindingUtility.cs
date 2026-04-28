using UnityEngine;

namespace GameFramework
{
	public static class NarrativeBindingUtility
	{
		public static bool TryResolveOwnerBindingValue(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings, string ownerSpawnId, out object bindingValue)
		{
			bindingValue = null;
			if (narrativeAsset == null || string.IsNullOrWhiteSpace(ownerSpawnId))
				return false;

			if (TryGetOwnerBindings(narrativeAsset, ownerBindings, out SequenceBindingSet resolvedOwnerBindings)
				&& resolvedOwnerBindings != null)
			{
				if (resolvedOwnerBindings.TryGetRawBinding(ownerSpawnId, out bindingValue) && bindingValue != null)
					return true;
			}

			if (TryResolveBuiltInBinding(ownerSpawnId, out bindingValue))
				return true;

			if (narrativeAsset.TryGetOwnerCharacterSpawn(ownerSpawnId, out CharacterSpawnEntry spawnEntry) == false)
				return false;
			if (spawnEntry.HasBindingKey == false)
				return false;

			if (resolvedOwnerBindings != null && resolvedOwnerBindings.TryGetRawBinding(spawnEntry._bindingKey, out bindingValue) && bindingValue != null)
				return true;

			return TryResolveBuiltInBinding(spawnEntry._bindingKey, out bindingValue);
		}

		public static bool TryGetOwnerBindings(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings, out SequenceBindingSet resolvedOwnerBindings)
		{
			resolvedOwnerBindings = ownerBindings;
			if (resolvedOwnerBindings != null)
				return true;
			if (narrativeAsset == null)
				return false;

			switch (narrativeAsset._ownerType)
			{
				case NarrativeOwnerType.Room:
					WorldMapManager worldMapManager = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._worldMapManager : null;
					if (worldMapManager == null)
						return false;
					if (worldMapManager.CurrentWorldMapData != narrativeAsset._ownerWorldMapData)
						return false;
					if (worldMapManager._currentRoomData == null || worldMapManager._currentRoomData._roomId != narrativeAsset._ownerRoomId)
						return false;

					resolvedOwnerBindings = worldMapManager._currentRoomSequenceBindings;
					return resolvedOwnerBindings != null;
				default:
					return false;
			}
		}

		public static bool TryResolveOwnerCharacterLabel(NarrativeAsset narrativeAsset, string ownerSpawnId, out string label)
		{
			label = string.Empty;
			if (TryGetBuiltInBindingLabel(ownerSpawnId, out label))
				return true;
			if (narrativeAsset == null || string.IsNullOrWhiteSpace(ownerSpawnId))
				return false;
			if (narrativeAsset.TryGetOwnerCharacterSpawn(ownerSpawnId, out CharacterSpawnEntry spawnEntry) == false)
				return false;

			label = BuildCharacterSpawnLabel(spawnEntry);
			return string.IsNullOrWhiteSpace(label) == false;
		}

		public static bool TryResolveOwnerCharacterName(NarrativeAsset narrativeAsset, string ownerSpawnId, out string characterName)
		{
			characterName = string.Empty;
			if (TryGetBuiltInBindingLabel(ownerSpawnId, out characterName))
				return true;
			if (narrativeAsset == null || string.IsNullOrWhiteSpace(ownerSpawnId))
				return false;
			if (narrativeAsset.TryGetOwnerCharacterSpawn(ownerSpawnId, out CharacterSpawnEntry spawnEntry) == false)
				return false;
			if (string.IsNullOrWhiteSpace(spawnEntry._characterKey))
				return false;

			characterName = spawnEntry._characterKey;
			return true;
		}

		public static string ResolveSpeakerName(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings, string ownerSpawnId, string fallbackName)
		{
			if (TryResolveOwnerBindingValue(narrativeAsset, ownerBindings, ownerSpawnId, out object bindingValue)
				&& TryResolveDisplayName(bindingValue, out string displayName))
				return displayName;
			if (TryResolveOwnerCharacterName(narrativeAsset, ownerSpawnId, out string characterName))
				return characterName;

			return string.IsNullOrWhiteSpace(fallbackName) ? string.Empty : fallbackName;
		}

		public static bool TryResolveDisplayName(object bindingValue, out string displayName)
		{
			displayName = string.Empty;
			if (bindingValue == null)
				return false;

			switch (bindingValue)
			{
				case string stringValue when string.IsNullOrWhiteSpace(stringValue) == false:
					displayName = stringValue;
					return true;
				case ActorBase actor:
					displayName = actor.gameObject.name;
					return string.IsNullOrWhiteSpace(displayName) == false;
				case GameObject gameObject:
					displayName = gameObject.name;
					return string.IsNullOrWhiteSpace(displayName) == false;
				case Component component:
					displayName = component.gameObject.name;
					return string.IsNullOrWhiteSpace(displayName) == false;
				default:
					return false;
			}
		}

		public static bool TryResolveTransform(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings, string ownerSpawnId, out Transform targetTransform)
		{
			targetTransform = null;
			if (TryResolveOwnerBindingValue(narrativeAsset, ownerBindings, ownerSpawnId, out object bindingValue) == false)
				return false;

			switch (bindingValue)
			{
				case ActorBase actor:
					targetTransform = actor.transform;
					return targetTransform != null;
				case GameObject gameObject:
					targetTransform = gameObject.transform;
					return targetTransform != null;
				case Component component:
					targetTransform = component.transform;
					return targetTransform != null;
				default:
					return false;
			}
		}

		public static bool TryResolveActor(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings, string ownerSpawnId, out ActorBase actor)
		{
			actor = null;
			if (TryResolveOwnerBindingValue(narrativeAsset, ownerBindings, ownerSpawnId, out object bindingValue) == false)
				return false;

			switch (bindingValue)
			{
				case ActorBase actorValue:
					actor = actorValue;
					return actor != null;
				case GameObject gameObject:
					actor = gameObject.GetComponent<ActorBase>();
					return actor != null;
				case Component component:
					actor = component.GetComponent<ActorBase>();
					return actor != null;
				default:
					return false;
			}
		}

		public static SequenceBindingSet BuildSequenceInvocationBindings(NarrativeAsset narrativeAsset, NarrativePlaySequenceNode sequenceNode, SequenceBindingSet ownerBindings)
		{
			if (narrativeAsset == null || sequenceNode == null)
				return null;

			NarrativeSequenceBindingDefinition[] bindingDefinitions = sequenceNode.BindingDefinitions;
			if (bindingDefinitions == null || bindingDefinitions.Length == 0)
				return null;

			SequenceBindingSet invocationBindings = new SequenceBindingSet();
			for (int i = 0; i < bindingDefinitions.Length; i++)
			{
				NarrativeSequenceBindingDefinition bindingDefinition = bindingDefinitions[i];
				if (bindingDefinition == null)
					continue;
				if (TryResolveOwnerBindingValue(narrativeAsset, ownerBindings, bindingDefinition._ownerSpawnId, out object bindingValue) == false)
					continue;
				if (string.IsNullOrWhiteSpace(bindingDefinition._targetBindingId) == false)
					invocationBindings.SetBinding(bindingDefinition._targetBindingId, bindingValue);
				if (string.IsNullOrWhiteSpace(bindingDefinition._targetBindingKey) == false)
					invocationBindings.SetBinding(bindingDefinition._targetBindingKey, bindingValue);
			}

			return invocationBindings.Count > 0 ? invocationBindings : null;
		}

		public static string BuildCharacterSpawnLabel(CharacterSpawnEntry spawnEntry)
		{
			if (spawnEntry == null)
				return string.Empty;

			spawnEntry.EnsureSpawnId();
			if (string.IsNullOrWhiteSpace(spawnEntry._bindingKey))
				return spawnEntry._characterKey;

			return $"{spawnEntry._characterKey} [{spawnEntry._bindingKey}]";
		}

		public static bool TryGetBuiltInBindingLabel(string bindingKey, out string label)
		{
			label = string.Empty;
			if (string.IsNullOrWhiteSpace(bindingKey))
				return false;

			switch (bindingKey)
			{
				case SequenceBindingKeys.kPlayer:
					label = "Player";
					return true;
				default:
					return false;
			}
		}

		private static bool TryResolveBuiltInBinding(string bindingKey, out object bindingValue)
		{
			bindingValue = null;
			if (string.IsNullOrWhiteSpace(bindingKey))
				return false;

			switch (bindingKey)
			{
				case SequenceBindingKeys.kPlayer:
					bindingValue = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._playerActor : null;
					return bindingValue != null;
				default:
					return false;
			}
		}
	}
}