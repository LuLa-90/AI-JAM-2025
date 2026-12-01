using UnityEngine;

public class RotCopy : MonoBehaviour
{

    [SerializeField] Transform copy;


    void Update()
    {
        transform.rotation = copy.rotation;
        
    }
}
