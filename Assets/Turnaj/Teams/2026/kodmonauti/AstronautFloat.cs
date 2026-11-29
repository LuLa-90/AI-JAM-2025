using UnityEngine;

public class AstronautFloat : MonoBehaviour
{
    public float rotationSpeed = 20f;
    public float floatHeight = 0.3f;
    public float floatSpeed = 1f;

    private Vector3 startPosition;

    void Start()
    {
        startPosition = transform.position;
    }

    void Update()
    {
        // Otáčanie zľava doprava
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime);

        // Jemné vznášanie hore a dole
        float newY = startPosition.y + Mathf.Sin(Time.time * floatSpeed) * floatHeight;

        transform.position = new Vector3(
            startPosition.x,
            newY,
            startPosition.z
        );
    }
}