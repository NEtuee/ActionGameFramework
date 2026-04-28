using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "NewEventTile", menuName = "Tiles/Event Tile")]
    public sealed class EventTile : Tile
    {
        [Header("Event")]
        [SerializeField] private RoomEventType _eventType = RoomEventType.RespawnPoint;

        [Header("Placement")]
        [Tooltip("Only allow painting this tile onto Tilemap GameObjects with this Tag. Leave empty for no restriction.")]
        [SerializeField] private string _allowedTilemapTag = string.Empty;

        public RoomEventType EventType => _eventType;
        public string AllowedTilemapTag => _allowedTilemapTag;
    }
}
