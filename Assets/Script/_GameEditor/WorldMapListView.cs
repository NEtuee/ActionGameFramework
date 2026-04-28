using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using System.Collections.Generic;
using TMPro;

namespace GameFramework
{
    public class WorldMapListView : MonoBehaviour
    {
        [SerializeField] private GameObject _buttonOrigin;
        [SerializeField] private RectTransform _placeHolder;

        private List<WorldMapData> _worldMapDataList = new List<WorldMapData>();

        private const float kButtonMargin = 5f;

        void Start()
        {
            CollectAllWorldMapData();
            CreateWorldMapButtons();
        }

        private void CollectAllWorldMapData()
        {
            _worldMapDataList.Clear();
            string[] guids = AssetDatabase.FindAssets("t:WorldMapData");

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                WorldMapData worldMapData = AssetDatabase.LoadAssetAtPath<WorldMapData>(assetPath);
                if(worldMapData == null)
                {
                    DebugUtill.Assert(false, $"WorldMapData 로드 실패. 이런 경우가 있을 수 있나? [Path: {assetPath}]");
                    continue;
                }

                _worldMapDataList.Add(worldMapData);
            }
        }

        private void CreateWorldMapButtons()
        {
            float buttonHeight = _buttonOrigin.GetComponent<RectTransform>().rect.height;
            float placeHolderHeight = _placeHolder.rect.height;
            float currentY = placeHolderHeight * 0.5f - kButtonMargin;

            for(int i = 0; i < _worldMapDataList.Count; i++)
            {
                WorldMapData worldMapData = _worldMapDataList[i];

                GameObject buttonObject = Instantiate(_buttonOrigin, _placeHolder);
                buttonObject.SetActive(true);
                buttonObject.transform.SetParent(_placeHolder, false);

                RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
                buttonRect.anchoredPosition = new Vector2(0f, currentY - buttonHeight * 0.5f);

                TextMeshProUGUI buttonText = buttonObject.GetComponentInChildren<TextMeshProUGUI>();
                buttonText.text = worldMapData._worldName;

                int index = i; // 클로저 문제 해결용 임시 변수
                Button button = buttonObject.GetComponent<Button>();
                button.onClick.AddListener(() => RunWorld(index));

                currentY -= (buttonHeight + kButtonMargin);
            }
        }

        private void RunWorld(int index)
        {
            WorldMapData worldMapData = _worldMapDataList[index];

            // todo: 월드 실행 로직
            GameMaster.Instance._worldMapManager.RunWorld(worldMapData);

#if UNITY_EDITOR
            if (worldMapData != null && worldMapData._rooms != null && worldMapData._rooms.Length > 0)
            {
                bool hasBounds = false;
                float minX = 0f;
                float minY = 0f;
                float maxX = 0f;
                float maxY = 0f;

                for (int i = 0; i < worldMapData._rooms.Length; i++)
                {
                    RoomData room = worldMapData._rooms[i];
                    if (room == null)
                        continue;

                    var bound = room._bound;

                    if (!hasBounds)
                    {
                        hasBounds = true;
                        minX = bound.Min.x;
                        minY = bound.Min.y;
                        maxX = bound.Max.x;
                        maxY = bound.Max.y;
                    }
                    else
                    {
                        minX = Mathf.Min(minX, bound.Min.x);
                        minY = Mathf.Min(minY, bound.Min.y);
                        maxX = Mathf.Max(maxX, bound.Max.x);
                        maxY = Mathf.Max(maxY, bound.Max.y);
                    }
                }

                if (hasBounds)
                {
                    float centerX = (minX + maxX) * 0.5f;
                    float centerY = (minY + maxY) * 0.5f;

                    float width = Mathf.Max(0.0001f, maxX - minX);
                    float height = Mathf.Max(0.0001f, maxY - minY);

                    float aspect = (Screen.height > 0) ? (float)Screen.width / Screen.height : (16f / 9f);
                    float requiredOrthoSize = Mathf.Max(height * 0.5f, (width * 0.5f) / Mathf.Max(0.0001f, aspect));
                    requiredOrthoSize *= 1.1f;
                    requiredOrthoSize = Mathf.Clamp(requiredOrthoSize, 5f, 100f);

                    float z = -10f;
                    if (GameMaster.Instance._editorCamera != null)
                        z = GameMaster.Instance._editorCamera.transform.position.z;

                    GameMaster.Instance.ActiveEditorCameraControl(new Vector3(centerX, centerY, z));
                    GameMaster.Instance.SetEditorCameraSize(requiredOrthoSize);
                }
            }
#endif

            gameObject.SetActive(false);
        }

        void Update()
        {

        }
    }
}