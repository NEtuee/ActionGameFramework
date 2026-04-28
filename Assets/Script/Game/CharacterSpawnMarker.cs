using GameFramework;
using UnityEngine;

[System.Obsolete("CharacterSpawnMarker is deprecated. Migrate to RoomData/SequenceAsset character spawn entries.")]
[RequireComponent(typeof(SpriteRenderer))]
public class CharacterSpawnMarker : MonoBehaviour
{
    public string _characterName = "";

#if UNITY_EDITOR
    public SpriteRenderer GetOrAddSpriteRenderer()
    {
        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer == null)
            renderer = gameObject.AddComponent<SpriteRenderer>();
        return renderer;
    }
#endif

    private void Start()
    {
        Debug.LogWarning("CharacterSpawnMarker is deprecated. Migrate this spawn to RoomData/SequenceAsset character spawn entries.", this);
        GameMaster.Instance._actorManager.CreateCharacterActor(_characterName, GameMaster.Instance._worldMapManager._currentRoomId, transform.position, ActorID.Invalid);
        Destroy(gameObject);
    }
}
