using UnityEngine;

public class FloatingObject : MonoBehaviour
{
    public float rotationSpeed = 45f;
    public float amplitude = 0.15f;
    public float frequency = 2f;

    private Vector3 startPosition;

    void Start()
    {
        startPosition = transform.localPosition;
    }

    void Update()
    {
        transform.Rotate(
            0, rotationSpeed * Time.deltaTime, 0
        );

        transform.localPosition = startPosition
            + Vector3.up
            * Mathf.Sin(Time.time * frequency)
            * amplitude;
    }
}