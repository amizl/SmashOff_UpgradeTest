using UnityEngine;

public class GrenadeTween : MonoBehaviour
{
    Vector3 _start, _end;
    float _height, _duration, _elapsed;
    System.Action _onArrival;

    public void Init(Vector3 start, Vector3 end, float height, float time, System.Action onArrival)
    {
        _start = start; _end = end; _height = height;
        _duration = Mathf.Max(0.01f, time);
        _onArrival = onArrival;
    }

    void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);

        Vector3 pos = Vector3.Lerp(_start, _end, t);          // flat lerp
        pos.y += 4 * _height * t * (1 - t);                   // simple parabola
        transform.position = pos;

        if (t >= 1f) { _onArrival?.Invoke(); Destroy(gameObject); }
    }
}
