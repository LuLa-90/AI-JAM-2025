using System.Collections.Generic;
using UnityEngine;

public class BonusSpawner : MonoBehaviour
{
    private const float EpisodeRewardLimit = 0.25f;

    [SerializeField] private GameObject[] prefabs;
    [SerializeField] private float spawnRadius = 1.2f;
    [SerializeField] private float spawnInterval = 5f;
    [SerializeField] private int maxObjects = 5;

    [SerializeField] private float minDistance = 0.65f;
    [SerializeField] private int maxAttempts = 30;

    [Tooltip("-1 = unlimited lifetime")]
    [SerializeField] private float objectLifetime = 15f;

    private float timer = 0f;
    private readonly Dictionary<RobotAgent, (int Episode, float Total)> trainingRewards = new();

    public void AddTrainingReward(RobotAgent robot, float reward)
    {
        int episode = robot.CompletedEpisodes;
        float previousTotal = trainingRewards.TryGetValue(robot, out var previous) && previous.Episode == episode
            ? previous.Total : 0f;
        float total = Mathf.Clamp(previousTotal + reward, -EpisodeRewardLimit, EpisodeRewardLimit);
        trainingRewards[robot] = (episode, total);
        robot.AddReward(total - previousTotal);
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (timer >= spawnInterval)
        {
            timer = 0f;

            if (transform.childCount < maxObjects)
            {
                SpawnObject();
            }
        }
    }

    private void SpawnObject()
    {
        if (prefabs == null || prefabs.Length == 0)
            return;

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 point = Random.insideUnitCircle
                            * spawnRadius;

            Vector3 position =
                new Vector3(point.x, 0, point.y);

            if (!IsPositionFree(position))
                continue;

            int index = Random.Range(0, prefabs.Length);

            if (prefabs[index] == null)
                return;

            GameObject obj = Instantiate(
                prefabs[index],
                transform.TransformPoint(position),
                transform.rotation,
                transform
            );

            // Odstránenie iba pri nezápornej životnosti
            if (objectLifetime >= 0f)
            {
                Destroy(obj, objectLifetime);
            }

            return;
        }
    }

    private bool IsPositionFree(Vector3 position)
    {
        foreach (Transform child in transform)
        {
            float distance = Vector3.Distance(
                child.localPosition, position
            );

            if (distance < minDistance)
                return false;
        }

        Vector3 center = transform.TransformPoint(
            position + Vector3.up * 0.2f
        );

        Collider[] hits = Physics.OverlapBox(
            center,
            new Vector3(0.3f, 0.3f, 0.3f),
            transform.rotation
        );

        foreach (Collider hit in hits)
        {
            if (hit.GetComponentInParent<RobotAgent>() != null)
                return false;
        }

        return true;
    }
}
