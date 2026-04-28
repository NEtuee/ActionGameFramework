using UnityEngine;

[ExecuteAlways]
public class MaterialColorSetter : MonoBehaviour, ColorSetterInterface
{
    [SerializeField] MaterialColorSet[] materialColorSets = null;
    
    // 현재 적용 중인 타임 값을 저장하여 에디터 갱신 시 유지되도록 합니다.
    [Range(0f, 1f)]
    [SerializeField] private float lastAppliedTime = 0f;

    [System.Serializable]
    public class MaterialColorSet
    {
        public Material _targetMaterial = null;
        public MaterialColorData[] _colorData = null;
    }

    [System.Serializable]
    public class MaterialColorData
    {
        [GradientUsage(true)]
        public Gradient _gradient = null;
        public bool _enable = true;
        public string colorName = null;
        [HideInInspector] public int propertyID;
    }

    private void OnValidate()
    {
        InitializePropertyIDs();
        // 0으로 돌아가는 것을 방지하기 위해 마지막으로 적용했던 타임 값을 사용합니다.
        SetColor(lastAppliedTime);
    }

    private void InitializePropertyIDs()
    {
        if (materialColorSets == null) return;
        foreach (var set in materialColorSets)
        {
            if (set._colorData == null) continue;
            foreach (var data in set._colorData)
            {
                if (!string.IsNullOrEmpty(data.colorName))
                    data.propertyID = Shader.PropertyToID(data.colorName);
            }
        }
    }

    public void Refresh()
    {
        SetColor(lastAppliedTime);
    }

    public void SetColor(float time)
    {
        // 입력받은 타임 값을 저장하여 OnValidate 등에서 참조할 수 있게 합니다.
        lastAppliedTime = time;

        if (materialColorSets == null) return;

        foreach (var materialColorSet in materialColorSets)
        {
            if (materialColorSet._targetMaterial == null) continue;

            foreach (var materialColorData in materialColorSet._colorData)
            {
                if (materialColorData.propertyID == 0 || !materialColorData._enable || materialColorData._gradient == null)
                    continue;

                // 실시간성 확보를 위해 PropertyBlock 대신 직접 할당을 사용하거나 
                // 인스턴스 머테리얼 관리를 명확히 합니다.
                materialColorSet._targetMaterial.SetColor(
                    materialColorData.propertyID, 
                    materialColorData._gradient.Evaluate(time)
                );
            }
        }
    }
}