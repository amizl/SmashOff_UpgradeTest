// File: SpinnerRotate.cs
using UnityEngine;

public class SpinnerRotate : MonoBehaviour
{
    public float speed = 200f; // Degrees per second

    void Update()
    {
        transform.Rotate(Vector3.forward, speed * Time.deltaTime);
    }
}
