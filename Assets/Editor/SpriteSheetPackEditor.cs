using UnityEngine;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GameFramework
{
[CustomEditor(typeof(SpriteSheetPack))]
public class SpriteSheetPackEditor : Editor
{
    private Texture2D _textureAsset;
    private TextAsset _jsonAsset;

    private string _socketNameToAdd = "NewSocket";

    public override void OnInspectorGUI()
    {
        // Draw default inspector
        DrawDefaultInspector();

        EditorGUILayout.Space(20);

        _textureAsset = (Texture2D)EditorGUILayout.ObjectField("Texture Asset", _textureAsset, typeof(Texture2D), false);
        _jsonAsset = (TextAsset)EditorGUILayout.ObjectField("JSON Asset (Aseprite)", _jsonAsset, typeof(TextAsset), false);

        EditorGUILayout.Space(5);

        GUI.enabled = _textureAsset != null && _jsonAsset != null;
        if (GUILayout.Button("Generate SpriteSheet Animations from JSON", GUILayout.Height(30)))
        {
            GenerateSpriteSheetAnimationsFromJSON();
        }
        GUI.enabled = true;

        EditorGUILayout.Space(20);

        EditorGUILayout.LabelField("Sockets", EditorStyles.boldLabel);
        _socketNameToAdd = EditorGUILayout.TextField("Socket Name", _socketNameToAdd);

        bool canAddSocket = !string.IsNullOrWhiteSpace(_socketNameToAdd) &&
                            ((SpriteSheetPack)target)?._spriteSheetAnimations != null &&
                            ((SpriteSheetPack)target)._spriteSheetAnimations.Length > 0;

        GUI.enabled = canAddSocket;
        if (GUILayout.Button("Add Socket To All Animations", GUILayout.Height(24)))
        {
            AddSocketToAllAnimations(_socketNameToAdd.Trim());
        }
        GUI.enabled = true;
    }

    private void AddSocketToAllAnimations(string socketName)
    {
        if (string.IsNullOrWhiteSpace(socketName))
            return;

        SpriteSheetPack pack = (SpriteSheetPack)target;
        if (pack == null || pack._spriteSheetAnimations == null || pack._spriteSheetAnimations.Length == 0)
        {
            Debug.LogWarning("SpriteSheetPack에 애니메이션 데이터가 없습니다.");
            return;
        }

        int addedCount = 0;
        int alreadyCount = 0;
        int resizedCount = 0;

        Undo.RecordObject(pack, "Add Socket To All Animations");

        foreach (var anim in pack._spriteSheetAnimations)
        {
            if (anim == null)
                continue;

            int frameCount = 0;
            if (anim._sprites != null)
                frameCount = anim._sprites.Length;
            else if (anim._durations != null)
                frameCount = anim._durations.Length;

            if (frameCount <= 0)
                continue;

            if (anim._sockets == null)
                anim._sockets = Array.Empty<SpriteAnimationSocketData>();

            int existingIndex = Array.FindIndex(anim._sockets, s => s != null && s._name == socketName);
            if (existingIndex >= 0)
            {
                alreadyCount++;

                // 프레임 수가 바뀌었을 수 있으므로 길이만 맞춰줌(기존 데이터는 가능한 유지)
                var existing = anim._sockets[existingIndex];
                if (existing._sockets == null || existing._sockets.Length != frameCount)
                {
                    var newFrames = new SocketFrameData[frameCount];
                    if (existing._sockets != null)
                    {
                        int copyCount = Math.Min(existing._sockets.Length, frameCount);
                        Array.Copy(existing._sockets, newFrames, copyCount);
                    }
                    existing._sockets = newFrames;
                    anim._sockets[existingIndex] = existing;
                    resizedCount++;
                }

                continue;
            }

            var socketData = new SpriteAnimationSocketData
            {
                _name = socketName,
                _sockets = new SocketFrameData[frameCount]
            };

            var newSockets = new SpriteAnimationSocketData[anim._sockets.Length + 1];
            Array.Copy(anim._sockets, newSockets, anim._sockets.Length);
            newSockets[newSockets.Length - 1] = socketData;
            anim._sockets = newSockets;
            addedCount++;
        }

        EditorUtility.SetDirty(pack);

        Debug.Log($"Socket 처리 완료: 추가 {addedCount}개, 이미 존재 {alreadyCount}개, 길이 보정 {resizedCount}개 (socketName='{socketName}')");
    }

    [System.Serializable]
    private class AsepriteJsonWrapper
    {
        public FrameDataWrapper frames;
        public MetaData meta;
    }

    [System.Serializable]
    private class FrameDataWrapper
    {
        // Dictionary는 JsonUtility에서 지원하지 않으므로 수동 파싱
    }

    [System.Serializable]
    private class FrameInfo
    {
        public string key;
        public FrameData data;
    }

    [System.Serializable]
    private class FrameData
    {
        public RectData frame;
        public int duration;
    }

    [System.Serializable]
    private class RectData
    {
        public int x;
        public int y;
        public int w;
        public int h;
    }

    [System.Serializable]
    private class MetaData
    {
        public SizeData size;
        public FrameTag[] frameTags;
    }

    [System.Serializable]
    private class SizeData
    {
        public int w;
        public int h;
    }

    [System.Serializable]
    private class FrameTag
    {
        public string name;
        public int from;
        public int to;
    }

    private void GenerateSpriteSheetAnimationsFromJSON()
    {
        if (_textureAsset == null || _jsonAsset == null)
            return;

        SpriteSheetPack pack = (SpriteSheetPack)target;

        // JSON 파싱 (수동으로 frames Dictionary 파싱)
        List<FrameInfo> framesList = new List<FrameInfo>();
        MetaData metaData = null;

        try
        {
            // JSON 텍스트에서 수동으로 파싱
            string jsonText = _jsonAsset.text;
            
            // SimpleJSON이나 MiniJSON 대신 간단한 수동 파싱
            var rootObj = MiniJSON.Json.Deserialize(jsonText) as Dictionary<string, object>;
            
            if (rootObj == null)
            {
                Debug.LogError("JSON 루트 파싱 실패");
                return;
            }

            // frames 파싱
            if (rootObj.ContainsKey("frames"))
            {
                var framesDict = rootObj["frames"] as Dictionary<string, object>;
                if (framesDict != null)
                {
                    foreach (var kvp in framesDict)
                    {
                        var frameDict = kvp.Value as Dictionary<string, object>;
                        if (frameDict != null)
                        {
                            var frameData = new FrameData();
                            
                            if (frameDict.ContainsKey("frame"))
                            {
                                var frameRectDict = frameDict["frame"] as Dictionary<string, object>;
                                if (frameRectDict != null)
                                {
                                    frameData.frame = new RectData
                                    {
                                        x = Convert.ToInt32(frameRectDict["x"]),
                                        y = Convert.ToInt32(frameRectDict["y"]),
                                        w = Convert.ToInt32(frameRectDict["w"]),
                                        h = Convert.ToInt32(frameRectDict["h"])
                                    };
                                }
                            }
                            
                            if (frameDict.ContainsKey("duration"))
                            {
                                frameData.duration = Convert.ToInt32(frameDict["duration"]);
                            }
                            
                            framesList.Add(new FrameInfo { key = kvp.Key, data = frameData });
                        }
                    }
                }
            }

            // meta 파싱
            if (rootObj.ContainsKey("meta"))
            {
                var metaDict = rootObj["meta"] as Dictionary<string, object>;
                if (metaDict != null)
                {
                    metaData = new MetaData();
                    
                    if (metaDict.ContainsKey("size"))
                    {
                        var sizeDict = metaDict["size"] as Dictionary<string, object>;
                        if (sizeDict != null)
                        {
                            metaData.size = new SizeData
                            {
                                w = Convert.ToInt32(sizeDict["w"]),
                                h = Convert.ToInt32(sizeDict["h"])
                            };
                        }
                    }
                    
                    if (metaDict.ContainsKey("frameTags"))
                    {
                        var tagsArray = metaDict["frameTags"] as List<object>;
                        if (tagsArray != null)
                        {
                            List<FrameTag> tagsList = new List<FrameTag>();
                            foreach (var tagObj in tagsArray)
                            {
                                var tagDict = tagObj as Dictionary<string, object>;
                                if (tagDict != null)
                                {
                                    tagsList.Add(new FrameTag
                                    {
                                        name = tagDict["name"] as string,
                                        from = Convert.ToInt32(tagDict["from"]),
                                        to = Convert.ToInt32(tagDict["to"])
                                    });
                                }
                            }
                            metaData.frameTags = tagsList.ToArray();
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"JSON 파싱 실패: {e.Message}\n{e.StackTrace}\nJSON 파일이 올바른 Aseprite 형식인지 확인하세요.");
            return;
        }

        if (framesList.Count == 0)
        {
            Debug.LogError("JSON 파일에 frames 데이터가 없습니다. Aseprite에서 올바르게 Export 되었는지 확인하세요.");
            return;
        }

        if (metaData == null)
        {
            Debug.LogError("JSON 파일에 meta 데이터가 없습니다.");
            return;
        }

        if (metaData.frameTags == null || metaData.frameTags.Length == 0)
        {
            Debug.LogWarning("JSON 파일에 frameTags 데이터가 없습니다. 애니메이션이 생성되지 않을 수 있습니다.");
        }

        Debug.Log($"JSON 파싱 완료: {framesList.Count}개의 프레임, {metaData.frameTags?.Length ?? 0}개의 애니메이션 태그");

        // Texture 경로 가져오기
        string texturePath = AssetDatabase.GetAssetPath(_textureAsset);
        
        if (string.IsNullOrEmpty(texturePath))
        {
            Debug.LogError("Texture Asset의 경로를 찾을 수 없습니다. Asset이 프로젝트에 올바르게 임포트되었는지 확인하세요.");
            return;
        }

        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;

        if (importer == null)
        {
            Debug.LogError($"TextureImporter를 가져올 수 없습니다. 경로: {texturePath}\n선택한 Asset이 Texture 파일인지 확인하세요.");
            return;
        }

        // Texture를 Multiple Sprite로 설정
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;

        // JSON 데이터로부터 SpriteRect 생성
        // 프레임을 숫자 순으로 정렬
        framesList.Sort((a, b) =>
        {
            int aNum = ExtractFrameNumber(a.key);
            int bNum = ExtractFrameNumber(b.key);
            return aNum.CompareTo(bNum);
        });

        int textureHeight = metaData.size.h;

        // ISpriteEditorDataProvider를 통해 스프라이트 설정
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        
        if (dataProvider == null)
        {
            Debug.LogError("SpriteEditorDataProvider를 생성할 수 없습니다.");
            return;
        }

        dataProvider.InitSpriteEditorDataProvider();

        List<SpriteRect> spriteRects = new List<SpriteRect>();

        for (int i = 0; i < framesList.Count; i++)
        {
            FrameInfo frameInfo = framesList[i];
            FrameData frameData = frameInfo.data;

            SpriteRect spriteRect = new SpriteRect
            {
                name = $"Sprite_{i}",
                rect = new Rect(
                    frameData.frame.x,
                    textureHeight - frameData.frame.y - frameData.frame.h, // Unity는 아래에서 위로 좌표 계산
                    frameData.frame.w,
                    frameData.frame.h
                ),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = GUID.Generate()
            };

            spriteRects.Add(spriteRect);
        }

        dataProvider.SetSpriteRects(spriteRects.ToArray());
        dataProvider.Apply();

        // 변경사항 적용 및 다시 임포트
        AssetDatabase.WriteImportSettingsIfDirty(texturePath);
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);

        // 스프라이트 다시 로드
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
        Sprite[] sprites = assets.OfType<Sprite>().ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogError($"Texture를 슬라이싱한 후 스프라이트를 찾을 수 없습니다.\n" +
                          $"Texture 경로: {texturePath}\n" +
                          $"총 Asset 수: {assets.Length}\n" +
                          $"Texture가 올바르게 임포트되었는지 확인하세요.");
            return;
        }

        // 스프라이트 이름 순으로 정렬 (Sprite_0, Sprite_1, ...)
        System.Array.Sort(sprites, (a, b) =>
        {
            int aNum = ExtractFrameNumber(a.name);
            int bNum = ExtractFrameNumber(b.name);
            return aNum.CompareTo(bNum);
        });

        Debug.Log($"총 {sprites.Length}개의 스프라이트를 로드했습니다.");

        // frameTags를 이용해 애니메이션 생성
        List<SpriteSheetAnimationData> animationList = new List<SpriteSheetAnimationData>();

        foreach (var tag in metaData.frameTags)
        {
            int frameCount = tag.to - tag.from + 1;
            
            if (tag.from < 0 || tag.to >= sprites.Length)
            {
                Debug.LogWarning($"애니메이션 '{tag.name}'의 프레임 범위({tag.from}~{tag.to})가 " +
                                $"스프라이트 개수({sprites.Length})를 초과합니다. 건너뜁니다.");
                continue;
            }

            SpriteSheetAnimationData animData = new SpriteSheetAnimationData
            {
                _name = tag.name,
                _sprites = new Sprite[frameCount],
                _durations = new float[frameCount],
                _playCount = 1
            };

            for (int i = 0; i < frameCount; i++)
            {
                int frameIndex = tag.from + i;
                animData._sprites[i] = sprites[frameIndex];
                
                // duration을 ms에서 초로 변환
                animData._durations[i] = framesList[frameIndex].data.duration / 1000f;
            }

            animationList.Add(animData);
        }

        if (animationList.Count == 0)
        {
            Debug.LogWarning($"생성된 애니메이션이 없습니다.\n" +
                           $"JSON의 frameTags 정보를 확인하세요.\n" +
                           $"frameTags 개수: {metaData.frameTags?.Length ?? 0}");
            return;
        }

        Undo.RecordObject(pack, "Generate SpriteSheet Animations from JSON");
        pack._spriteSheetAnimations = animationList.ToArray();
        EditorUtility.SetDirty(pack);

        string animNames = string.Join(", ", animationList.Select(a => a._name));
        Debug.Log($"<color=green>성공!</color> {animationList.Count}개의 애니메이션을 생성했습니다.\n" +
                 $"애니메이션 목록: {animNames}");
    }

    private int ExtractFrameNumber(string name)
    {
        // "Sprite_10" 또는 "사용 파츠 정리 normal size (갸루 검사) 10.aseprite" 형식에서 숫자 추출
        string[] parts = name.Split(new char[] { '_', ' ', '.' }, System.StringSplitOptions.RemoveEmptyEntries);
        
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            if (int.TryParse(parts[i], out int num))
                return num;
        }
        
        return 0;
    }
}
}
