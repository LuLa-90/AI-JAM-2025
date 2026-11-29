// Training-only statistics for OUR robot (TensorBoard group "Eval").
// The organisers' Fight/* stats are written by both robots and averaged together, so they can't show who won.
// This script only reads public state (BehaviorParameters, CompletedEpisodes, weightedAverageHealth, enemyRobot,
// OnRobotDie); it changes nothing in robots, arenas or bonuses, and does nothing unless a trainer is connected.
using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEngine;

public class TrainingStats : MonoBehaviour {
    public enum Result { Win, Loss, Draw }

    /// <summary>Same draw margin as RobotAgent.TimeoutReward.</summary>
    public const float DrawMargin = 0.01f;

    /// <summary>
    /// Result of one episode for the learner. <paramref name="knockout"/>: +1 the enemy was knocked out,
    /// -1 we were knocked out, 0 time ran out (then more HP wins).
    /// </summary>
    public static Result Decide(int knockout, float ourHp, float enemyHp) {
        if (knockout > 0) return Result.Win;
        if (knockout < 0) return Result.Loss;
        if (Mathf.Abs(ourHp - enemyHp) < DrawMargin) return Result.Draw;
        return ourHp > enemyHp ? Result.Win : Result.Loss;
    }

    /// <summary>Opponent name usable in a TensorBoard tag ("Eval/Win vs X").</summary>
    public static string TagName(string robotName) {
        if (string.IsNullOrEmpty(robotName)) return "unknown";
        var s = robotName.Replace("(Clone)", "").Trim();
        foreach (var c in new[] { '/', '\\', ' ' }) s = s.Replace(c, '_');
        return s;
    }

    public enum Respawn { None, Flip, Fall }

    /// <summary>
    /// What an OnRobotRespawn was, from how much the robot's mean zone HP dropped since the last frame:
    /// RobotAgent.Update takes 0.3 from every zone for a fall and 0.2 for a flip before raising it; the same event at
    /// the start of an episode takes nothing. (Its position can't be used: AIJamManager has already moved it back.)
    /// </summary>
    public static Respawn ClassifyRespawn(float meanHpDrop) =>
        meanHpDrop >= 0.25f ? Respawn.Fall : meanHpDrop >= 0.1f ? Respawn.Flip : Respawn.None;

    private static float MeanZoneHp(RobotAgent a) {
        if (a == null || a.zoneComponents == null || a.zoneComponents.Length == 0) return 0f;
        float sum = 0f; int n = 0;
        foreach (var z in a.zoneComponents) if (z != null) { sum += z.CurrentHealth; n++; }
        return n > 0 ? sum / n : 0f;
    }

    private static readonly Dictionary<string, int> zoneCount = new Dictionary<string, int>(); // reused every frame

    /// <summary>Mean HP per zone type ("body", "wheel", "bumper", "arm"), written into <paramref name="into"/>.</summary>
    public static void ZoneMeans(CollisionZoneBehaviour[] zones, Dictionary<string, float> into) {
        into.Clear();
        if (zones == null) return;
        var count = zoneCount; count.Clear();
        foreach (var z in zones) {
            if (z == null) continue;
            var type = string.IsNullOrEmpty(z.GetZoneType()) ? "other" : z.GetZoneType();
            into[type] = (into.TryGetValue(type, out var sum) ? sum : 0f) + z.CurrentHealth;
            count[type] = (count.TryGetValue(type, out var n) ? n : 0) + 1;
        }
        foreach (var kv in count) into[kv.Key] /= kv.Value;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot() {
        if (FindAnyObjectByType<TrainingStats>() != null) return;
        var go = new GameObject("[TrainingStats]") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<TrainingStats>();
    }

    private class Track {
        public int episodes;          // CompletedEpisodes last seen
        public int knockout;          // set by OnRobotDie during the current episode
        public float ourHp = 1f, enemyHp = 1f; // last frame's HP (the frame an episode ends may already be reset)
        public string enemyName = "unknown";
        public float startTime;
        public int ourFalls, ourFlips, enemyFalls, enemyFlips;  // OnRobotRespawn during the current episode
        public readonly Dictionary<string, float> ourZones = new Dictionary<string, float>();   // last frame, per zone type
        public readonly Dictionary<string, float> enemyZones = new Dictionary<string, float>();

        public void Reset(float now) {
            knockout = 0; startTime = now;
            ourFalls = ourFlips = enemyFalls = enemyFlips = 0;
        }
    }

    private readonly Dictionary<RobotAgent, Track> learners = new Dictionary<RobotAgent, Track>();
    private readonly HashSet<RobotAgent> subscribed = new HashSet<RobotAgent>();
    private readonly Dictionary<RobotAgent, float> lastZoneHp = new Dictionary<RobotAgent, float>(); // learners + enemies
    private float nextScan;

    private static bool Training => Academy.IsInitialized && Academy.Instance.IsCommunicatorOn;

    private static bool IsLearner(RobotAgent a) {
        var bp = a != null ? a.GetComponent<BehaviorParameters>() : null;
        return bp != null && bp.BehaviorType != BehaviorType.InferenceOnly && bp.BehaviorType != BehaviorType.HeuristicOnly;
    }

    private void LateUpdate() {
        if (!Training) return;
        if (Time.unscaledTime >= nextScan) { Scan(); nextScan = Time.unscaledTime + 1f; }

        var gone = new List<RobotAgent>();
        foreach (var kv in learners) {
            var agent = kv.Key; var t = kv.Value;
            if (agent == null) { gone.Add(agent); continue; }

            if (agent.CompletedEpisodes > t.episodes) {
                Report(t);
                t.episodes = agent.CompletedEpisodes;
                t.Reset(Time.time);
            }
            // remember this frame's state for the frame in which the episode ends
            t.ourHp = agent.weightedAverageHealth;
            ZoneMeans(agent.zoneComponents, t.ourZones);
            lastZoneHp[agent] = MeanZoneHp(agent);
            var enemy = agent.enemyRobot;
            if (enemy != null) {
                lastZoneHp[enemy] = MeanZoneHp(enemy);
                t.enemyHp = enemy.weightedAverageHealth;
                t.enemyName = TagName(enemy.gameObject.name);
                ZoneMeans(enemy.zoneComponents, t.enemyZones);
            }
        }
        foreach (var a in gone) learners.Remove(a);
        if (lastZoneHp.Count > 64) { // opponents are replaced every episode: drop destroyed ones
            var dead = new List<RobotAgent>();
            foreach (var k in lastZoneHp.Keys) if (k == null) dead.Add(k);
            foreach (var k in dead) lastZoneHp.Remove(k);
        }
    }

    private void Scan() {
        foreach (var agent in FindObjectsByType<RobotAgent>(FindObjectsSortMode.None)) {
            if (subscribed.Add(agent)) { agent.OnRobotDie += OnRobotDie; agent.OnRobotRespawn += OnRobotRespawn; }
            if (IsLearner(agent) && !learners.ContainsKey(agent))
                learners[agent] = new Track { episodes = agent.CompletedEpisodes, startTime = Time.time };
        }
        subscribed.RemoveWhere(a => a == null);
    }

    private void OnRobotDie(object sender, System.EventArgs e) {
        var dead = sender as RobotAgent;
        if (dead == null) return;
        if (learners.TryGetValue(dead, out var own)) own.knockout = -1;
        foreach (var kv in learners)
            if (kv.Key != null && kv.Key.enemyRobot == dead) kv.Value.knockout = 1;
    }

    // RobotAgent raises OnRobotRespawn after a fall or flip, and also at the start of every episode.
    private void OnRobotRespawn(object sender, System.EventArgs e) {
        var robot = sender as RobotAgent;
        if (robot == null || !lastZoneHp.TryGetValue(robot, out var before)) return;
        var kind = ClassifyRespawn(before - MeanZoneHp(robot));
        lastZoneHp[robot] = MeanZoneHp(robot); // a second event in the same frame must not count again
        if (kind == Respawn.None) return;
        bool fall = kind == Respawn.Fall;
        if (learners.TryGetValue(robot, out var own)) { if (fall) own.ourFalls++; else own.ourFlips++; }
        foreach (var kv in learners)
            if (kv.Key != null && kv.Key.enemyRobot == robot) { if (fall) kv.Value.enemyFalls++; else kv.Value.enemyFlips++; }
    }

    private void Report(Track t) {
        var r = Decide(t.knockout, t.ourHp, t.enemyHp);
        var s = Academy.Instance.StatsRecorder;
        s.Add("Eval/Win", r == Result.Win ? 1f : 0f);
        s.Add("Eval/Loss", r == Result.Loss ? 1f : 0f);
        s.Add("Eval/Draw", r == Result.Draw ? 1f : 0f);
        s.Add("Eval/KO Win", t.knockout > 0 ? 1f : 0f);
        s.Add("Eval/KO Loss", t.knockout < 0 ? 1f : 0f);
        s.Add("Eval/Our End HP", t.knockout < 0 ? Mathf.Min(t.ourHp, 0.2f) : t.ourHp);
        s.Add("Eval/Enemy End HP", t.knockout > 0 ? Mathf.Min(t.enemyHp, 0.2f) : t.enemyHp);
        s.Add("Eval/HP Margin", t.ourHp - t.enemyHp);
        s.Add("Eval/Episode Seconds", Time.time - t.startTime);
        s.Add("Eval/Win vs " + t.enemyName, r == Result.Win ? 1f : 0f);

        // How each matchup is won or lost, one TensorBoard group per opponent ("Vs <name>/...").
        // Zone HP is from the frame before the episode ended, so a knockout shows the state just before the last hit.
        string g = "Vs " + t.enemyName + "/";
        s.Add(g + "Win", r == Result.Win ? 1f : 0f);
        s.Add(g + "KO Win", t.knockout > 0 ? 1f : 0f);
        s.Add(g + "KO Loss", t.knockout < 0 ? 1f : 0f);
        s.Add(g + "Timeout Loss", t.knockout == 0 && r == Result.Loss ? 1f : 0f);
        s.Add(g + "Draw", r == Result.Draw ? 1f : 0f);
        s.Add(g + "Episode Seconds", Time.time - t.startTime);
        s.Add(g + "Our End HP", t.ourHp);
        s.Add(g + "Enemy End HP", t.enemyHp);
        s.Add(g + "Our Falls", t.ourFalls);
        s.Add(g + "Our Flips", t.ourFlips);
        s.Add(g + "Enemy Falls", t.enemyFalls);
        s.Add(g + "Enemy Flips", t.enemyFlips);
        foreach (var kv in t.ourZones) s.Add(g + "Our " + kv.Key + " HP", kv.Value);
        foreach (var kv in t.enemyZones) s.Add(g + "Enemy " + kv.Key + " HP", kv.Value);
    }
}
