using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "NewGroundTile", menuName = "Tiles/Ground Tile")]
    public sealed class GroundTile : Tile
    {
        [Header("Physics")]
        [Tooltip("Key used to resolve a PhysicsMaterialData entry (ex: 'Ice', 'Mud').")]
        [SerializeField] private string _physicsMaterialKey = string.Empty;

        public string PhysicsMaterialKey => _physicsMaterialKey;
    }
}
