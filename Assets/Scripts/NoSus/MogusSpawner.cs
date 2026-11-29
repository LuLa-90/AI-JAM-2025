using UnityEngine;

public class MogusSpawner : MonoBehaviour
{
    private float arenaRadius = 1.9f;
    [SerializeField] private Transform arenaCenter;
    [SerializeField] private GameObject susPf;

    private void Awake()
    {
        SpawnMogus();
    }

    private void SpawnMogus()
    {
        int randomCount = Random.Range(6, 12);
        for (int i = 0; i < randomCount; i++)
        {
            Vector3 randomPosition = arenaCenter.position + Random.insideUnitSphere * arenaRadius;
            randomPosition.y = arenaCenter.position.y;
            Instantiate(susPf, randomPosition, Quaternion.identity, arenaCenter);
        }
    }
}
