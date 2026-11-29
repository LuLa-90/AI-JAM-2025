using UnityEngine;

public class konfet : MonoBehaviour
{
    public ParticleSystem confetti;

    void Update()
    {
        //tu bude ze ked dostane hit to vypusti po 10 hp cca
        if (Input.GetKeyDown(KeyCode.O))
        {
            PlayConfetti();
        }
    }

    public void PlayConfetti()
    {
        confetti.Play();
    }
}