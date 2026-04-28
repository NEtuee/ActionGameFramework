using UnityEditor;

namespace GameFramework.EditorTools
{
    internal enum WorldMapNavTestMode
    {
        Ground,
        Air,
    }

    internal static class WorldMapNavTestContext
    {
        private const string kPrefKeyMoveSpeed = "GameFramework.WorldMapTool.NavTest.MoveSpeed";
        private const string kPrefKeyJumpHeight = "GameFramework.WorldMapTool.NavTest.MaxJumpHeight";
        private const string kPrefKeyGravity = "GameFramework.WorldMapTool.NavTest.Gravity";
        private const string kPrefKeyCharacterName = "GameFramework.WorldMapTool.NavTest.CharacterName";
        private const string kPrefKeyMode = "GameFramework.WorldMapTool.NavTest.Mode";

        internal static WorldMapNavTestMode Mode
        {
            get => (WorldMapNavTestMode)EditorPrefs.GetInt(kPrefKeyMode, (int)WorldMapNavTestMode.Ground);
            set => EditorPrefs.SetInt(kPrefKeyMode, (int)value);
        }

        internal static ActorNavigationType RequiredNavigationType
        {
            get => Mode == WorldMapNavTestMode.Air ? ActorNavigationType.Air : ActorNavigationType.Ground;
        }

        internal static float MoveSpeed
        {
            get => EditorPrefs.GetFloat(kPrefKeyMoveSpeed, 4f);
            set => EditorPrefs.SetFloat(kPrefKeyMoveSpeed, value);
        }

        internal static float MaxJumpHeight
        {
            get => EditorPrefs.GetFloat(kPrefKeyJumpHeight, 0f);
            set => EditorPrefs.SetFloat(kPrefKeyJumpHeight, value);
        }

        internal static float Gravity
        {
            get => EditorPrefs.GetFloat(kPrefKeyGravity, 9.8f);
            set => EditorPrefs.SetFloat(kPrefKeyGravity, value);
        }

        internal static string SelectedCharacterName
        {
            get => EditorPrefs.GetString(kPrefKeyCharacterName, string.Empty);
            set => EditorPrefs.SetString(kPrefKeyCharacterName, value ?? string.Empty);
        }
    }
}
