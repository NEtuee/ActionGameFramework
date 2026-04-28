using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework;

namespace GameFramework
{
    [CustomEditor(typeof(CharacterSpawnMarker))]
    public class CharacterSpawnMarkerEditor : Editor
    {
        private CharacterInfoData _characterInfoData;
        private string[] _characterNames = Array.Empty<string>();

        private void OnEnable()
        {
            EnsureCharacterInfoData();
            EnsureSpriteRenderer();
            RefreshCharacterNames();
            ApplyPreviewSprite();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EnsureCharacterInfoData();
            RefreshCharacterNames();

            if (_characterInfoData == null)
            {
                EditorGUILayout.HelpBox("CharacterInfoData asset을 찾을 수 없습니다. 프로젝트에 에셋을 생성하거나 배치해 주세요.", MessageType.Warning);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (_characterNames.Length == 0)
            {
                EditorGUILayout.HelpBox("CharacterInfo에 등록된 캐릭터가 없습니다.", MessageType.Info);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            CharacterSpawnMarker marker = (target as CharacterSpawnMarker);
            int currentIndex = Array.IndexOf(_characterNames, marker._characterName);
            if (currentIndex < 0)
                currentIndex = 0;

            int newIndex = EditorGUILayout.Popup("Character", currentIndex, _characterNames);
            if (newIndex >= 0 && newIndex < _characterNames.Length)
            {
                if (marker._characterName != _characterNames[newIndex])
                {
                    marker._characterName = _characterNames[newIndex];
                    EditorUtility.SetDirty(marker);
                    ApplyPreviewSprite();
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void EnsureCharacterInfoData()
        {
            if (_characterInfoData != null)
                return;

            string[] guids = AssetDatabase.FindAssets("t:CharacterInfoData");
            if (guids != null && guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                _characterInfoData = AssetDatabase.LoadAssetAtPath<CharacterInfoData>(path);
            }
        }

        private void RefreshCharacterNames()
        {
            if (_characterInfoData == null || _characterInfoData._characterInfos == null)
            {
                _characterNames = Array.Empty<string>();
                return;
            }

            List<string> names = new List<string>();
            foreach (var info in _characterInfoData._characterInfos)
            {
                if (info == null || string.IsNullOrEmpty(info._name))
                    continue;

                if (names.Contains(info._name) == false)
                    names.Add(info._name);
            }

            _characterNames = names.ToArray();
        }

        private void EnsureSpriteRenderer()
        {
            foreach (var t in targets)
            {
                CharacterSpawnMarker marker = t as CharacterSpawnMarker;
                if (marker == null)
                    continue;

                marker.GetOrAddSpriteRenderer();
            }
        }

        private void ApplyPreviewSprite()
        {
            foreach (var t in targets)
            {
                CharacterSpawnMarker marker = t as CharacterSpawnMarker;
                if (marker == null)
                    continue;

                Sprite previewSprite = FindPreviewSprite(marker._characterName);
                if (previewSprite == null)
                    continue;

                SpriteRenderer renderer = marker.GetOrAddSpriteRenderer();
                renderer.sprite = previewSprite;
                EditorUtility.SetDirty(renderer);
            }
        }

        private Sprite FindPreviewSprite(string characterName)
        {
            if (_characterInfoData == null)
                return null;

            CharacterInfo info = _characterInfoData.FindCharacterInfo(characterName);
            if (info == null || info._actionData == null)
                return null;

            SpriteSheetPack pack = info._actionData._spriteSheetPack;
            if (pack == null || pack._spriteSheetAnimations == null || pack._spriteSheetAnimations.Length == 0)
                return null;

            SpriteSheetAnimationData anim = pack._spriteSheetAnimations[0];
            if (anim == null || anim._sprites == null || anim._sprites.Length == 0)
                return null;

            return anim._sprites[0];
        }
    }
}