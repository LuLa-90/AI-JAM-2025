using UnityEngine;

public class AlienLaser : MonoBehaviour
{
    public Animator animator;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.X))
        {
            animator.SetTrigger("ShootLaser");
        }
    }
}