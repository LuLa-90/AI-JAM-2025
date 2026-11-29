using UnityEngine;
using System.Collections;

public class HitFlash : MonoBehaviour
{
    public Renderer cylinder;
    public Color hitColor = Color.red;
    public float flashTime = 0.3f;

    private Color originalColor;

    void Start()
    {
        originalColor = cylinder.material.GetColor("_EmissionColor");
    }

    void Update()
    {
        // TODO: Neskôr spustiť pri HIT
        // Zatiaľ iba testujeme klávesnicou M

        if (Input.GetKeyDown(KeyCode.M))
        {
            FlashHit();
        }
    }

    public void FlashHit()
    {
        StartCoroutine(Flash());
    }

    IEnumerator Flash()
    {
        cylinder.material.SetColor("_EmissionColor", hitColor);

        yield return new WaitForSeconds(flashTime);

        cylinder.material.SetColor("_EmissionColor", originalColor);
    }
}