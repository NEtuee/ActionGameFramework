using UnityEngine;

public enum RoomEventType
{
    RespawnPoint,
}

// public abstract class RoomEventBase
// {
//     public abstract RoomEventType _eventType { get; }
// }

// public class RoomEventRespawnPoint : RoomEventBase
// {
//     public override RoomEventType _eventType => RoomEventType.RespawnPoint;
//     public Vector3 _respawnPosition;
// }