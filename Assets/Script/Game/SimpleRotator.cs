using UnityEngine;

public class SimpleRotator : MonoBehaviour
{
    public float _rotationSpeed = 90f;

    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        transform.Rotate(Vector3.forward, _rotationSpeed * Time.deltaTime);
    }
}
