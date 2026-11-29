using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// A pickup box in our home arena. README 2.2/6.3: every trap and bonus is, on the RobotView layer, a 0.2 Cube with a
/// trigger Box Collider, the BrightRed/BrightGreen material and the Trap/Bonus tag, and gives a reward on entry.
/// Green (bonus): reward + heal or damage boost. Red (trap): penalty + damage. Touched boxes vanish and come back at
/// a random spot, so the robot learns "green = go, red = avoid" from its camera instead of fixed places.
/// RobotAgent.cs is not changed: only its public AddReward, zoneComponents and OnRobotRespawn are used.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ArenaPickup2 : MonoBehaviour {
    [Tooltip("On = green bonus (go for it). Off = red trap (avoid it).")]
    public bool isBonus = true;

    [Header("Training reward (a knockout win is +1)")]
    [Tooltip("Reward size on entry: added for a green box, subtracted for a red one. README: 0.02 to 0.1.")]
    [Range(0.02f, 0.1f)] public float reward = 0.05f;
    [Tooltip("Green only: how many green balls per robot and episode still pay a reward (stops ball farming).")]
    [Min(0)] public int maxRewardedPerEpisode = 5;

    [Header("Real effect (also in the tournament)")]
    [Tooltip("HP added (green Heal) or taken (red) on every damage zone. Robot HP is 0..1 and it dies at 0.2.")]
    [Range(0f, 0.2f)] public float healthChange = 0.1f;

    public enum GreenEffect { Heal, DamageBoost }
    [Tooltip("Green only: Heal = +healthChange HP (with a cooldown); DamageBoost = the robot deals more damage for a while.")]
    public GreenEffect effect = GreenEffect.Heal;
    [Tooltip("Heal only: seconds before the same robot can heal again (touches during the cooldown are ignored).")]
    [Min(0f)] public float healCooldown = 10f;
    [Tooltip("DamageBoost only: damage multiplier on all of the robot's damage zones.")]
    [Range(1f, 3f)] public float damageMultiplier = 1.5f;
    [Tooltip("DamageBoost only: how long the boost lasts (s). A second boost only extends it, never stacks.")]
    [Min(0f)] public float boostSeconds = 5f;

    [Header("Respawn")]
    [Min(0f)] public float respawnDelay = 3f;
    [Tooltip("Balls appear within this distance of the arena centre (m).")]
    [Min(0f)] public float spawnRadius = 1.5f;
    [Min(0f)] public float minDistanceFromRobots = 0.5f;
    [Min(0f)] public float minDistanceFromPickups = 0.3f;
    [Tooltip("Pick a random spot when the scene starts (off = keep the spot set in the prefab until the first touch).")]
    public bool randomizeOnStart = true;

    // Green balls rewarded per robot in its current episode, shared by all green balls.
    private static readonly Dictionary<RobotAgent, (int episode, int count)> greenTaken = new Dictionary<RobotAgent, (int, int)>();
    // Time of each robot's last heal, shared by all heal balls.
    private static readonly Dictionary<RobotAgent, float> lastHeal = new Dictionary<RobotAgent, float>();

    private BoxCollider trigger;
    private Renderer[] renderers;
    private RobotAgent[] robots = new RobotAgent[0];
    private bool available = true;
    private Coroutine respawn;

    private void Awake() {
        trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    private void Start() {
        FindRobots();
        if (randomizeOnStart) MoveToRandomSpot();
    }

    private void OnDestroy() {
        foreach (var r in robots) {
            if (r == null) continue;
            r.OnRobotRespawn -= OnRobotRespawn;
            DamageBoost.Restore(r); // the arena goes away: no robot may keep a boost
        }
    }

    // ---------------------------------------------------------------- touch

    private void OnTriggerEnter(Collider other) {
        if (!available) return;
        var agent = other.GetComponentInParent<RobotAgent>();
        if (agent == null) return;

        bool heal = isBonus && effect == GreenEffect.Heal;
        bool boost = isBonus && effect == GreenEffect.DamageBoost;
        if (heal && !HealReady(Time.time, lastHeal.TryGetValue(agent, out var last) ? last : float.NegativeInfinity, healCooldown)) {
            Stat("Pickups/Heal On Cooldown"); // the ball stays where it is
            return;
        }
        available = false; // a robot has several colliders: count the touch once

        bool capped = isBonus && !CountGreen(agent);
        float r = SignedReward(isBonus, reward, capped);
        if (r != 0f) agent.AddReward(r);

        if (agent.zoneComponents != null && !boost) {
            float hp = isBonus ? healthChange : -healthChange;
            foreach (var zone in agent.zoneComponents) if (zone != null) zone.ChangeHealth(hp);
        }
        if (heal) lastHeal[agent] = Time.time;
        if (boost) {
            DamageBoost.Apply(agent, damageMultiplier, boostSeconds, Time.time);
            StartCoroutine(EndBoostLater(agent));
        }

        if (!isBonus) Stat("Pickups/Red Touched");
        else {
            Stat(capped ? "Pickups/Green Capped" : "Pickups/Green Taken");
            Stat(heal ? "Pickups/Heal Taken" : "Pickups/Damage Boost Taken");
        }

        SetVisible(false);
        if (respawn != null) StopCoroutine(respawn);
        respawn = StartCoroutine(RespawnLater());
    }

    private static void Stat(string name) {
        if (Academy.IsInitialized && Academy.Instance.IsCommunicatorOn)
            Academy.Instance.StatsRecorder.Add(name, 1f, StatAggregationMethod.Sum);
    }

    /// <summary>True when a robot that last healed at <paramref name="lastHeal"/> may heal again at <paramref name="now"/>.</summary>
    public static bool HealReady(float now, float lastHeal, float cooldown) => now - lastHeal >= cooldown;

    private IEnumerator EndBoostLater(RobotAgent agent) {
        // A later boost moves the end time; wait until whichever end time is current has passed.
        while (agent != null && DamageBoost.IsBoosted(agent) && Time.time < DamageBoost.EndTime(agent)) yield return null;
        if (agent != null) DamageBoost.Restore(agent);
    }

    /// <summary>Counts one green ball for the robot's current episode; false when the cap is already reached.</summary>
    private bool CountGreen(RobotAgent agent) {
        int episode = agent.CompletedEpisodes;
        if (!greenTaken.TryGetValue(agent, out var entry) || entry.episode != episode) entry = (episode, 0);
        if (entry.count >= maxRewardedPerEpisode) return false;
        greenTaken[agent] = (episode, entry.count + 1);
        return true;
    }

    /// <summary>Reward for one touch: +reward for green, -reward for red, 0 for a green ball over the cap.</summary>
    public static float SignedReward(bool isBonus, float reward, bool capped) {
        if (!isBonus) return -Mathf.Abs(reward);
        return capped ? 0f : Mathf.Abs(reward);
    }

    // ---------------------------------------------------------------- respawn

    private IEnumerator RespawnLater() {
        yield return new WaitForSeconds(respawnDelay);
        MoveToRandomSpot();
        respawn = null;
    }

    private void OnRobotRespawn(object sender, System.EventArgs e) {
        // New episode (or a fall/flip): the boost ends, and the balls reshuffle so no spot can be memorised.
        if (sender is RobotAgent agent) DamageBoost.Restore(agent);
        if (respawn != null) { StopCoroutine(respawn); respawn = null; }
        MoveToRandomSpot();
    }

    private void MoveToRandomSpot() {
        // Look the robots up again if one is gone: AIJamManager's opponent pool replaces robot B every episode.
        if (robots.Length == 0 || robots.Any(r => r == null)) FindRobots();
        var space = transform.parent != null ? transform.parent : transform;
        var robotSpots = robots.Where(r => r != null).Select(r => space.InverseTransformPoint(r.transform.position)).ToList();
        var ballSpots = space.GetComponentsInChildren<ArenaPickup2>()
            .Where(p => p != this && p.available).Select(p => p.transform.localPosition).ToList();

        Vector3 spot = transform.localPosition;
        for (int i = 0; i < 20; i++) {
            spot = RandomSpot(Random.insideUnitCircle, spawnRadius, transform.localPosition.y);
            if (FarFrom(spot, robotSpots, minDistanceFromRobots) && FarFrom(spot, ballSpots, minDistanceFromPickups)) break;
        }
        transform.localPosition = spot;
        SetVisible(true);
    }

    /// <summary>Point in the arena's local space: <paramref name="unitCircle"/> (|v| ≤ 1) scaled by the radius, at height y.</summary>
    public static Vector3 RandomSpot(Vector2 unitCircle, float radius, float y) {
        var v = Vector2.ClampMagnitude(unitCircle, 1f) * radius;
        return new Vector3(v.x, y, v.y);
    }

    /// <summary>True when <paramref name="spot"/> is at least <paramref name="minDistance"/> away (on the floor plane) from every point.</summary>
    public static bool FarFrom(Vector3 spot, IEnumerable<Vector3> points, float minDistance) {
        foreach (var p in points) {
            if (new Vector2(spot.x - p.x, spot.z - p.z).magnitude < minDistance) return false;
        }
        return true;
    }

    private void SetVisible(bool on) {
        available = on;
        trigger.enabled = on;
        foreach (var r in renderers) if (r != null) r.enabled = on;
    }

    // ---------------------------------------------------------------- robots

    private void FindRobots() {
        foreach (var r in robots) if (r != null) r.OnRobotRespawn -= OnRobotRespawn;

        // The training environment (tag Environment) holds the arena and both robots; else use the arena's parent.
        Transform env = transform;
        while (env != null && !env.CompareTag("Environment")) env = env.parent;
        if (env == null) env = ArenaRoot().parent;
        robots = env != null ? env.GetComponentsInChildren<RobotAgent>() : new RobotAgent[0];

        foreach (var r in robots) r.OnRobotRespawn += OnRobotRespawn;
    }

    private Transform ArenaRoot() {
        var t = transform;
        while (t.parent != null && t.parent.parent != null && !t.parent.CompareTag("Environment")) t = t.parent;
        return t;
    }
}

/// <summary>
/// Temporary damage boost for a robot: multiplies <see cref="CollisionZoneBehaviour.damageOfZone"/> on all of its
/// damage zones (CollisionZoneBehaviour.ApplyHit deals damageOfZone / enemy resistance). The real value of every zone
/// is remembered the first time it is boosted and always restored exactly; boosts never stack, a new one only moves
/// the end time.
/// </summary>
public static class DamageBoost {
    private static readonly Dictionary<CollisionZoneBehaviour, float> baseDamage = new Dictionary<CollisionZoneBehaviour, float>();
    private static readonly Dictionary<RobotAgent, float> endTime = new Dictionary<RobotAgent, float>();

    /// <summary>Damage of a boosted zone; the multiplier never lowers damage.</summary>
    public static float Boosted(float baseValue, float multiplier) => baseValue * Mathf.Max(1f, multiplier);

    /// <summary>End time after a boost at <paramref name="now"/>: a running boost is extended, never shortened.</summary>
    public static float NewEndTime(float? currentEnd, float now, float seconds) =>
        Mathf.Max(currentEnd ?? float.NegativeInfinity, now + seconds);

    public static bool IsBoosted(RobotAgent agent) => agent != null && endTime.ContainsKey(agent);
    public static float EndTime(RobotAgent agent) => endTime.TryGetValue(agent, out var t) ? t : float.NegativeInfinity;

    public static void Apply(RobotAgent agent, float multiplier, float seconds, float now) {
        if (agent == null || agent.zoneComponents == null) return;
        bool running = endTime.TryGetValue(agent, out var end);
        if (!running) {
            foreach (var zone in agent.zoneComponents) {
                if (zone == null) continue;
                if (!baseDamage.ContainsKey(zone)) baseDamage[zone] = zone.damageOfZone;
                zone.damageOfZone = Boosted(baseDamage[zone], multiplier);
            }
        }
        endTime[agent] = NewEndTime(running ? end : (float?)null, now, seconds);
    }

    public static void Restore(RobotAgent agent) {
        if (agent == null || !endTime.Remove(agent) || agent.zoneComponents == null) return;
        foreach (var zone in agent.zoneComponents)
            if (zone != null && baseDamage.TryGetValue(zone, out var b)) zone.damageOfZone = b;
    }
}


