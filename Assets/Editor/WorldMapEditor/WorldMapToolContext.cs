using UnityEditor;
using UnityEngine;
using GameFramework;
using System;
using Unity.Mathematics;
using Unity.Mathematics.Geometry;

namespace GameFramework.EditorTools
{
    internal static class WorldMapToolContext
    {
        public static readonly Color kSelectedBoundColor = new Color(1f, 0.8f, 0.2f, 1f);
        public static readonly Color kBoundColor = new Color(0.2f, 0.8f, 1f, 0.35f);
        public static readonly Color kMisalignedBoundColor = new Color(1f, 0.2f, 0.2f, 1f);

        private const string kPrefKeyRoomIndex = "GameFramework.WorldMapTool.SelectedRoomIndex";
        private const string kPrefKeyShowNavBake = "GameFramework.WorldMapTool.ShowNavBake";
        private const string kPrefKeyShowGroundNavBake = "GameFramework.WorldMapTool.ShowGroundNavBake";
        private const string kPrefKeyShowAirNavBake = "GameFramework.WorldMapTool.ShowAirNavBake";
        private const string kPrefKeyShowAllDeco = "GameFramework.WorldMapTool.ShowAllDeco";
        private const string kPrefKeyShowCameraBounds = "GameFramework.WorldMapTool.ShowCameraBounds";
        private const string kPrefKeyValidateTileBounds = "GameFramework.WorldMapTool.ValidateTileBounds";
        private const string kPrefKeyShowBoundsAssert = "GameFramework.WorldMapTool.ShowBoundsAssert";
        private const string kPrefKeyCancelTileOutOfBounds = "GameFramework.WorldMapTool.CancelTileOutOfBounds";

        internal static event Action Changed;
        internal static event Action BoundsChanged;
        internal static event Action TileSizeChanged;

        internal static bool IsOverlayVisible { get; set; } = true;
        private static WorldMapData _currentData;
        private static bool _isSelectionLocked;
        private static WorldMapData _lockedWorldMapData;
        private static int _lockedRoomId = -1;

        internal static bool IsSelectionLocked => _isSelectionLocked;
        internal static WorldMapData LockedWorldMapData => _lockedWorldMapData;
        internal static int LockedRoomId => _lockedRoomId;

        internal static WorldMapData CurrentData
        {
            get => _currentData;
            set
            {
                if (_isSelectionLocked && value != _lockedWorldMapData)
                    return;

                if (_currentData == value) return;
                _currentData = value;
                ClampSelectedRoomIndex();
                Changed?.Invoke();
            }
        }

        internal static int SelectedRoomIndex
        {
            get => EditorPrefs.GetInt(kPrefKeyRoomIndex, 0);
            set
            {
                int v = Mathf.Max(0, value);
                if (_isSelectionLocked && IsLockedRoomIndex(_currentData, v) == false)
                    return;
                if (SelectedRoomIndex == v) return;

                EditorPrefs.SetInt(kPrefKeyRoomIndex, v);
                ClampSelectedRoomIndex();
                Changed?.Invoke();
            }
        }

        internal static bool ShowGroundNavBake
        {
            get
            {
                if (EditorPrefs.HasKey(kPrefKeyShowGroundNavBake))
                    return EditorPrefs.GetBool(kPrefKeyShowGroundNavBake, false);

                return EditorPrefs.GetBool(kPrefKeyShowNavBake, false);
            }
            set
            {
                if (ShowGroundNavBake == value) return;
                EditorPrefs.SetBool(kPrefKeyShowGroundNavBake, value);
                Changed?.Invoke();
            }
        }

        internal static bool ShowAirNavBake
        {
            get
            {
                if (EditorPrefs.HasKey(kPrefKeyShowAirNavBake))
                    return EditorPrefs.GetBool(kPrefKeyShowAirNavBake, false);

                return EditorPrefs.GetBool(kPrefKeyShowNavBake, false);
            }
            set
            {
                if (ShowAirNavBake == value) return;
                EditorPrefs.SetBool(kPrefKeyShowAirNavBake, value);
                Changed?.Invoke();
            }
        }

        internal static bool ShowAllDeco
        {
            get => EditorPrefs.GetBool(kPrefKeyShowAllDeco, true);
            set
            {
                if (ShowAllDeco == value) return;
                EditorPrefs.SetBool(kPrefKeyShowAllDeco, value);
                Changed?.Invoke();
            }
        }

        internal static bool ShowCameraBounds
        {
            get => EditorPrefs.GetBool(kPrefKeyShowCameraBounds, false);
            set
            {
                if (ShowCameraBounds == value) return;
                EditorPrefs.SetBool(kPrefKeyShowCameraBounds, value);
                Changed?.Invoke();
            }
        }

        internal static bool ValidateTileBounds
        {
            get => EditorPrefs.GetBool(kPrefKeyValidateTileBounds, true);
            set
            {
                if (ValidateTileBounds == value) return;
                EditorPrefs.SetBool(kPrefKeyValidateTileBounds, value);
                Changed?.Invoke();
            }
        }

        internal static bool ShowBoundsAssert
        {
            get => EditorPrefs.GetBool(kPrefKeyShowBoundsAssert, true);
            set
            {
                if (ShowBoundsAssert == value) return;
                EditorPrefs.SetBool(kPrefKeyShowBoundsAssert, value);
                Changed?.Invoke();
            }
        }

        internal static bool CancelTileOutOfBounds
        {
            get => EditorPrefs.GetBool(kPrefKeyCancelTileOutOfBounds, true);
            set
            {
                if (CancelTileOutOfBounds == value) return;
                EditorPrefs.SetBool(kPrefKeyCancelTileOutOfBounds, value);
                Changed?.Invoke();
            }
        }


        internal static bool TryGetSelectedRoom(out RoomData room)
        {
            room = null;

            if (_currentData == null || _currentData._rooms == null || _currentData._rooms.Length == 0)
                return false;

            int idx = Mathf.Clamp(SelectedRoomIndex, 0, _currentData._rooms.Length - 1);
            room = _currentData._rooms[idx];
            return room != null;
        }

        internal static void ClampSelectedRoomIndex()
        {
            if (_currentData == null || _currentData._rooms == null || _currentData._rooms.Length == 0)
                return;

            int idx = Mathf.Clamp(SelectedRoomIndex, 0, _currentData._rooms.Length - 1);
            EditorPrefs.SetInt(kPrefKeyRoomIndex, idx);
        }

        internal static void NotifyChanged()
        {
            ClampSelectedRoomIndex();
            Changed?.Invoke();
        }

        internal static void LockSelection(WorldMapData worldMapData, int roomId)
        {
            _isSelectionLocked = true;
            _lockedWorldMapData = worldMapData;
            _lockedRoomId = roomId;
            ForceSelection(worldMapData, roomId);
        }

        internal static void UnlockSelection()
        {
            if (_isSelectionLocked == false && _lockedWorldMapData == null && _lockedRoomId < 0)
                return;

            _isSelectionLocked = false;
            _lockedWorldMapData = null;
            _lockedRoomId = -1;
            Changed?.Invoke();
        }

        internal static bool IsRoomSelectionAllowed(WorldMapData worldMapData, int roomIndex)
        {
            if (_isSelectionLocked == false)
                return true;

            return IsLockedRoomIndex(worldMapData, roomIndex);
        }

        internal static void NotifyBoundsChanged()
        {
            BoundsChanged?.Invoke();
        }

        internal static void NotifyTileSizeChanged()
        {
            TileSizeChanged?.Invoke();
            Changed?.Invoke();
        }
        
        public static bool OverlapsStrict2D(WorldMapData data, int selectedIdx, in MinMaxAABB candidate)
        {
            for (int i = 0; i < data._rooms.Length; i++)
            {
                if (i == selectedIdx) continue;
                var other = data._rooms[i];
                if (other == null) continue;

                if (OverlapsStrict2D(candidate, other._bound))
                    return true;
            }
            return false;
        }

        private static bool OverlapsStrict2D(in MinMaxAABB a, in MinMaxAABB b)
        {
            return (a.Max.x > b.Min.x) && (a.Min.x < b.Max.x) &&
                   (a.Max.y > b.Min.y) && (a.Min.y < b.Max.y);
        }

        private static void ForceSelection(WorldMapData worldMapData, int roomId)
        {
            _currentData = worldMapData;
            EditorPrefs.SetInt(kPrefKeyRoomIndex, FindRoomIndex(worldMapData, roomId));
            ClampSelectedRoomIndex();
            Changed?.Invoke();
        }

        private static bool IsLockedRoomIndex(WorldMapData worldMapData, int roomIndex)
        {
            if (worldMapData == null || worldMapData != _lockedWorldMapData)
                return false;
            if (worldMapData._rooms == null || roomIndex < 0 || roomIndex >= worldMapData._rooms.Length)
                return _lockedRoomId < 0;

            RoomData room = worldMapData._rooms[roomIndex];
            if (room == null)
                return _lockedRoomId < 0;

            return room._roomId == _lockedRoomId;
        }

        private static int FindRoomIndex(WorldMapData worldMapData, int roomId)
        {
            if (worldMapData == null || worldMapData._rooms == null || worldMapData._rooms.Length == 0)
                return 0;

            for (int i = 0; i < worldMapData._rooms.Length; i++)
            {
                RoomData room = worldMapData._rooms[i];
                if (room != null && room._roomId == roomId)
                    return i;
            }

            return 0;
        }
    }
}
