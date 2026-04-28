using UnityEngine;
using UnityEngine.Animations;

public class SimpleSineMovement : MonoBehaviour
{
    public Vector2 _scale = Vector2.one;
    public float _speed = 1f;

    Vector3 _startPosition;
    float _currentTime = 0f;
    void Start()
    {
        _startPosition = transform.localPosition;
    }

    // Update is called once per frame
    void Update()
    {
        _currentTime += Time.deltaTime * _speed;
        float x = Mathf.Cos(_currentTime) * _scale.x;
        float y = Mathf.Sin(_currentTime) * _scale.y;
        transform.localPosition = _startPosition + new Vector3(x, y, 0f);
    }
}
