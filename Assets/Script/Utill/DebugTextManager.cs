using GameFramework;
using System.Collections.Generic;
using UnityEngine;

public class DebugTextRequest
{
    public string key;
    public string text;
    public Color color;
    public float fontSize;
    public float duration;
    public float startTime;
    public GameObject targetObject;
    public bool isWorldSpace;
    public Vector3 worldOffset;

    public void Reset()
    {
        key = null;
        text = null;
        color = Color.white;
        fontSize = 20f;
        duration = 0f;
        startTime = 0f;
        targetObject = null;
        isWorldSpace = false;
        worldOffset = Vector3.zero;
    }
}

public class ObjectTextData
{
    public Dictionary<string, DebugTextRequest> textRequests = new Dictionary<string, DebugTextRequest>();
    public Dictionary<string, GameObject> textObjects = new Dictionary<string, GameObject>();

    public void Clear()
    {
        textRequests.Clear();
        textObjects.Clear();
    }
}

[DisallowMultipleComponent]
public class DebugTextManager : SingletonMonoBehaviour<DebugTextManager>
{
    private const int kDebugTextSortingOrder = 32000;
    private Dictionary<string, DebugTextRequest> _globalTexts = new Dictionary<string, DebugTextRequest>();
    private Dictionary<string, GameObject> _globalTextObjects = new Dictionary<string, GameObject>();

    private Dictionary<GameObject, ObjectTextData> _objectTexts = new Dictionary<GameObject, ObjectTextData>();

    // Pooling
    private SimplePool<DebugTextRequest> _requestPool;
    private SimplePool<GameObject> _textObjectPool;

    private GameObject _globalTextRoot;
    private Camera _mainCamera;

    private const float kGlobalTextStartY = 0.95f;
    private const float kGlobalTextLineHeight = 0.04f;
    private const float kObjectTextLineHeight = -0.2f;

    protected override void Awake()
    {
        base.Awake();

        _requestPool = new SimplePool<DebugTextRequest>(null, (req) => req.Reset());
        _textObjectPool = new SimplePool<GameObject>(CreateTextObjectInstance, OnTextObjectRelease);

        _globalTextRoot = new GameObject("GlobalDebugTexts");
        _globalTextRoot.transform.SetParent(transform);
    }

    private GameObject CreateTextObjectInstance()
    {
        GameObject textObj = new GameObject("DebugText");
        TextMesh textMesh = textObj.AddComponent<TextMesh>();
        textMesh.anchor = TextAnchor.MiddleLeft;
        textMesh.alignment = TextAlignment.Left;
        textObj.transform.localScale = Vector3.one * 0.1f;
        textObj.transform.SetParent(transform);

        ApplyTopSorting(textObj);

        return textObj;
    }

    private void OnTextObjectRelease(GameObject textObj)
    {
        if (textObj != null)
        {
            textObj.SetActive(false);
        }
    }

    private void Update()
    {
        if(GameMaster.Instance._isStopUpdate)
            return;

        if (_mainCamera == null)
            _mainCamera = Camera.main;

        float currentTime = Time.time;

        UpdateTextPositions();

        UpdateGlobalTexts(currentTime);

        UpdateObjectTexts(currentTime);

    }

    private void UpdateGlobalTexts(float currentTime)
    {
        List<string> keysToRemove = new List<string>();

        foreach (var kvp in _globalTexts)
        {
            var request = kvp.Value;

            if (request.duration >= 0f && currentTime - request.startTime > request.duration)
            {
                keysToRemove.Add(kvp.Key);
                continue;
            }


        }

        foreach (string key in keysToRemove)
        {
            RemoveGlobalText(key);
        }
    }

    List<GameObject> _objectsToRemove = new List<GameObject>();

    private void UpdateObjectTexts(float currentTime)
    {
        _objectsToRemove.Clear();
        foreach (var objKvp in _objectTexts)
        {
            GameObject targetObj = objKvp.Key;
            ObjectTextData objData = objKvp.Value;

            if (targetObj == null || !targetObj.activeInHierarchy)
            {
                _objectsToRemove.Add(targetObj);
                continue;
            }

            List<string> keysToRemove = new List<string>();

            foreach (var textKvp in objData.textRequests)
            {
                var request = textKvp.Value;

                if (request.duration >= 0f && currentTime - request.startTime > request.duration)
                {
                    keysToRemove.Add(textKvp.Key);
                    continue;
                }

                // if (request.duration == 0f)
                // {
                //     keysToRemove.Add(textKvp.Key);
                // }
            }

            foreach (string key in keysToRemove)
            {
                RemoveObjectText(targetObj, key);
            }

            if (objData.textRequests.Count == 0)
            {
                _objectsToRemove.Add(targetObj);
            }
        }

        foreach (GameObject obj in _objectsToRemove)
        {
            if (_objectTexts.ContainsKey(obj))
            {
                var objData = _objectTexts[obj];
                
                foreach (var textObj in objData.textObjects.Values)
                {
                    if (textObj != null)
                        _textObjectPool.Return(textObj);
                }

                objData.Clear();
                _objectTexts.Remove(obj);
            }
        }
    }

    public void ShowGlobalText(string key, string text, float duration = 0f, float fontSize = 20f, Color? color = null)
    {
        Color textColor = color ?? Color.white;

        if (_globalTexts.ContainsKey(key))
        {
            var request = _globalTexts[key];
            request.text = text;
            request.color = textColor;
            request.fontSize = fontSize;
            request.duration = duration;
            request.startTime = Time.time;

            UpdateTextObject(_globalTextObjects[key], request);
        }
        else
        {
            var request = _requestPool.Get();
            request.key = key;
            request.text = text;
            request.color = textColor;
            request.fontSize = fontSize;
            request.duration = duration;
            request.startTime = Time.time;
            request.targetObject = null;
            request.isWorldSpace = false;

            _globalTexts[key] = request;
            _globalTextObjects[key] = CreateTextObject(request, _globalTextRoot.transform);
        }
    }

    public void ShowObjectText(string key, GameObject targetObject, string text, float duration = 0f, Color? color = null, float fontSize = 20f, Vector3? worldOffset = null)
    {
        if (targetObject == null)
            return;

        Color textColor = color ?? Color.white;
        Vector3 resolvedWorldOffset = worldOffset ?? Vector3.zero;

        if (!_objectTexts.ContainsKey(targetObject))
        {
            _objectTexts[targetObject] = new ObjectTextData();
        }

        ObjectTextData objData = _objectTexts[targetObject];

        if (objData.textRequests.ContainsKey(key))
        {
            var request = objData.textRequests[key];
            request.text = text;
            request.color = textColor;
            request.fontSize = fontSize;
            request.duration = duration;
            request.startTime = Time.time;
            request.targetObject = targetObject;
            request.worldOffset = resolvedWorldOffset;

            UpdateTextObject(objData.textObjects[key], request);
        }
        else
        {
            var request = _requestPool.Get();
            request.key = key;
            request.text = text;
            request.color = textColor;
            request.fontSize = fontSize;
            request.duration = duration;
            request.startTime = Time.time;
            request.targetObject = targetObject;
            request.isWorldSpace = true;
            request.worldOffset = resolvedWorldOffset;

            objData.textRequests[key] = request;
            objData.textObjects[key] = CreateTextObject(request, transform);
        }
    }

    public void HideObjectText(string key, GameObject targetObject)
    {
        if (targetObject == null)
            return;

        RemoveObjectText(targetObject, key);
    }

    private GameObject CreateTextObject(DebugTextRequest request, Transform parent)
    {
        GameObject textObj = _textObjectPool.Get();
        textObj.SetActive(true);
        textObj.transform.SetParent(parent);
        
        TextMesh textMesh = textObj.GetComponent<TextMesh>();
        textMesh.text = request.text;
        textMesh.fontSize = (int)request.fontSize;
        textMesh.color = request.color;

        return textObj;
    }

    private void UpdateTextObject(GameObject textObj, DebugTextRequest request)
    {
        if (textObj == null)
            return;

        TextMesh textMesh = textObj.GetComponent<TextMesh>();

        if (textMesh != null)
        {
            textMesh.text = request.text;
            textMesh.fontSize = (int)request.fontSize;
            textMesh.color = request.color;
        }

        ApplyTopSorting(textObj);
    }

    private void ApplyTopSorting(GameObject textObj)
    {
        if (textObj == null)
            return;

        MeshRenderer renderer = textObj.GetComponent<MeshRenderer>();
        if (renderer == null)
            return;

        SortingLayer[] layers = SortingLayer.layers;
        if (layers != null && layers.Length > 0)
            renderer.sortingLayerID = layers[layers.Length - 1].id;

        renderer.sortingOrder = kDebugTextSortingOrder;
    }

    private void UpdateTextPositions()
    {
        if (_mainCamera == null)
            return;

        int globalIndex = 0;
        foreach (var kvp in _globalTexts)
        {
            if (_globalTextObjects.ContainsKey(kvp.Key))
            {
                GameObject textObj = _globalTextObjects[kvp.Key];

                float yPos = kGlobalTextStartY - (globalIndex * kGlobalTextLineHeight);
                Vector3 screenPos = new Vector3(0.02f, yPos, 10f);
                Vector3 worldPos = _mainCamera.ViewportToWorldPoint(screenPos);
                worldPos.z = 0f;

                textObj.transform.position = worldPos;
                globalIndex++;
            }
        }

        foreach (var objKvp in _objectTexts)
        {
            GameObject targetObj = objKvp.Key;
            ObjectTextData objData = objKvp.Value;

            if (targetObj == null)
                continue;

            int textIndex = 0;
            foreach (var textKvp in objData.textRequests)
            {
                if (objData.textObjects.ContainsKey(textKvp.Key))
                {
                    GameObject textObj = objData.textObjects[textKvp.Key];
                    Vector3 targetPos = targetObj.transform.position;
                    targetPos += textKvp.Value.worldOffset;
                    targetPos.y += textIndex * kObjectTextLineHeight;
                    textObj.transform.position = targetPos;
                    textIndex++;
                }
            }
        }
    }

    private void RemoveGlobalText(string key)
    {
        if (_globalTextObjects.ContainsKey(key))
        {
            GameObject textObj = _globalTextObjects[key];
            if (textObj != null)
                _textObjectPool.Return(textObj);

            _globalTextObjects.Remove(key);
        }

        if (_globalTexts.ContainsKey(key))
        {
            DebugTextRequest request = _globalTexts[key];
            _globalTexts.Remove(key);
            _requestPool.Return(request);
        }
    }

    private void RemoveObjectText(GameObject targetObject, string key)
    {
        if (!_objectTexts.ContainsKey(targetObject))
            return;

        ObjectTextData objData = _objectTexts[targetObject];

        if (objData.textObjects.ContainsKey(key))
        {
            GameObject textObj = objData.textObjects[key];
            if (textObj != null)
                _textObjectPool.Return(textObj);

            objData.textObjects.Remove(key);
        }

        if (objData.textRequests.ContainsKey(key))
        {
            DebugTextRequest request = objData.textRequests[key];
            objData.textRequests.Remove(key);
            _requestPool.Return(request);
        }
    }

    public void ClearAllTexts()
    {
        // ���� �ؽ�Ʈ ����
        foreach (var textObj in _globalTextObjects.Values)
        {
            if (textObj != null)
                _textObjectPool.Return(textObj);
        }

        foreach (var request in _globalTexts.Values)
        {
            _requestPool.Return(request);
        }

        _globalTextObjects.Clear();
        _globalTexts.Clear();

        // ������Ʈ �ؽ�Ʈ ����
        foreach (var objData in _objectTexts.Values)
        {
            foreach (var textObj in objData.textObjects.Values)
            {
                if (textObj != null)
                    _textObjectPool.Return(textObj);
            }

            foreach (var request in objData.textRequests.Values)
            {
                _requestPool.Return(request);
            }

            objData.Clear();
        }

        _objectTexts.Clear();
    }
}