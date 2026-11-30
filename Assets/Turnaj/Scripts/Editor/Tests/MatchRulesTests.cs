using NUnit.Framework;
using UnityEngine;

namespace Turnaj.Tests {
    public class MatchRulesTests {
        [TestCase(2, 0, 3)]
        [TestCase(2, 1, 2)]
        [TestCase(1, 2, 1)]
        [TestCase(0, 2, 0)]
        public void MatchRules_LeaguePoints(int won, int lost, int expected) {
            Assert.AreEqual(expected, MatchRules.LeaguePoints(won, lost));
        }

        [Test]
        public void MatchRules_BarPercent_ScalesFromDeathThreshold() {
            Assert.AreEqual(0f, MatchRules.BarPercent(0.2f), 1e-4f);
            Assert.AreEqual(0f, MatchRules.BarPercent(0.1f), 1e-4f);
            Assert.AreEqual(1f, MatchRules.BarPercent(1f), 1e-4f);
            Assert.AreEqual(0.5f, MatchRules.BarPercent(0.6f), 1e-4f);
        }

        [Test]
        public void MatchRules_IsFlawless_Above90PercentOfBar() {
            Assert.IsTrue(MatchRules.IsFlawless(1f));      // bar 100 %
            Assert.IsTrue(MatchRules.IsFlawless(0.93f));   // bar 91.25 %
            Assert.IsFalse(MatchRules.IsFlawless(0.92f));  // bar exactly 90 % is not more than 90 %
            Assert.IsFalse(MatchRules.IsFlawless(0.91f));  // raw 91 % is only 88.75 % of the bar
            Assert.IsFalse(MatchRules.IsFlawless(0.62f));  // the old 51 % limit no longer counts
        }

        [Test]
        public void RoundEnd_FlawlessWin_PlaysFlawlessAndThenRoundWon() {
            CollectionAssert.AreEqual(new[] { "flawless", "won" }, MatchRules.RoundEndClips(true, "flawless", "won"));
        }

        [Test]
        public void RoundEnd_OrdinaryWin_PlaysOnlyRoundWon() {
            CollectionAssert.AreEqual(new[] { "won" }, MatchRules.RoundEndClips(false, "flawless", "won"));
        }

        [Test]
        public void RoundEnd_MissingClipsAreSkipped() {
            CollectionAssert.AreEqual(new[] { "won" }, MatchRules.RoundEndClips<string>(true, null, "won"));
            CollectionAssert.IsEmpty(MatchRules.RoundEndClips<string>(false, "flawless", null));
        }

        [TestCase(0, 0, false)]
        [TestCase(1, 1, false)]
        [TestCase(2, 0, true)]
        [TestCase(1, 2, true)]
        public void MatchRules_IsMatchOver(int a, int b, bool expected) {
            Assert.AreEqual(expected, MatchRules.IsMatchOver(a, b));
        }

        [TestCase(0, ArenaOwner.TeamA)]
        [TestCase(1, ArenaOwner.TeamB)]
        [TestCase(2, ArenaOwner.Neutral)]
        public void MatchRules_ArenaForRound(int round, ArenaOwner expected) {
            Assert.AreEqual(expected, MatchRules.ArenaForRound(round));
        }

        [Test]
        public void MatchRules_HomeIsTeamA_ExceptRoundTwo() {
            Assert.IsTrue(MatchRules.TeamAIsHome(0));
            Assert.IsFalse(MatchRules.TeamAIsHome(1));
            Assert.IsTrue(MatchRules.TeamAIsHome(2));
        }

        [Test]
        public void MatchRules_MirrorThroughCentre_KeepsHeight() {
            var m = MatchRules.MirrorThroughCentre(new Vector3(1f, 0.05f, 2f), Vector3.zero);
            Assert.AreEqual(new Vector3(-1f, 0.05f, -2f), m);
        }

        [TestCase(0, 0.9f, 0.5f, TimeoutOutcome.TeamAWins)]
        [TestCase(1, 0.4f, 0.7f, TimeoutOutcome.TeamBWins)]
        [TestCase(2, 0.4f, 0.7f, TimeoutOutcome.TeamBWins)]
        [TestCase(0, 0.8f, 0.8f, TimeoutOutcome.Draw)]
        [TestCase(1, 1f, 1f, TimeoutOutcome.Draw)]
        [TestCase(2, 0.8f, 0.8f, TimeoutOutcome.SuddenDeath)]
        [TestCase(2, 0.8f, 0.801f, TimeoutOutcome.SuddenDeath)] // same whole % on the bar
        public void MatchRules_TimeoutOutcome(int round, float hpA, float hpB, TimeoutOutcome expected) {
            Assert.AreEqual(expected, MatchRules.ResolveTimeout(round, hpA, hpB));
        }

        [Test]
        public void DoubleTap_SecondTapWithinWindowFires() {
            var tap = new DoubleTap(0.4f);
            Assert.IsFalse(tap.Tap(10f));
            Assert.IsTrue(tap.Tap(10.3f));
        }

        [Test]
        public void DoubleTap_SlowTapsDoNotFire_AndFiringResets() {
            var tap = new DoubleTap(0.4f);
            Assert.IsFalse(tap.Tap(10f));
            Assert.IsFalse(tap.Tap(10.5f));
            Assert.IsTrue(tap.Tap(10.7f));
            Assert.IsFalse(tap.Tap(10.9f)); // a third quick tap starts a new pair
        }

        [Test]
        public void Separator_ShowsLackOfAction() {
            Assert.AreEqual("Lack of Action, Fight!", MatchRules.SeparatorText);
        }

        [Test]
        public void Separator_TextStaysWhileTheVoiceSpeaks() {
            Assert.AreEqual(2.4f, MatchRules.SeparatorTextSeconds(2.4f), 1e-4f);
        }

        [Test]
        public void Separator_WithoutASound_TextIsStillReadable() {
            Assert.AreEqual(1.5f, MatchRules.SeparatorTextSeconds(0f), 1e-4f, "no clip assigned");
            Assert.AreEqual(1.5f, MatchRules.SeparatorTextSeconds(0.3f), 1e-4f, "a very short clip");
        }

        [TestCase(2.4f, 1.4f, 1.4f, TestName = "NoCountdown_RoundAnnouncement_LastsUntilTheFightCue")]
        [TestCase(1.0f, 1.4f, 1.0f, TestName = "NoCountdown_RoundAnnouncement_IsNeverLongerThanItsClip")]
        [TestCase(0f, 1.4f, 0f, TestName = "NoCountdown_RoundAnnouncement_WithoutAClipTakesNoTime")]
        public void NoCountdown_RoundAnnouncement(float roundClip, float cue, float expected) {
            Assert.AreEqual(expected, MatchRules.RoundAnnouncementSeconds(roundClip, cue), 1e-4f);
        }

        [TestCase(0.8f, 2.4f, 1.4f, 0.8f, TestName = "NoCountdown_FightCall_LastsAsLongAsTheFightClip")]
        [TestCase(0f, 2.4f, 1.4f, 1.0f, TestName = "NoCountdown_FightCall_WithoutAFightClipIsTheRestOfTheRoundClip")]
        [TestCase(0f, 0f, 1.4f, 0f, TestName = "NoCountdown_FightCall_WithoutAnyClipTakesNoTime")]
        public void NoCountdown_FightCall(float fightClip, float roundClip, float cue, float expected) {
            Assert.AreEqual(expected, MatchRules.FightCallSeconds(fightClip, roundClip, cue), 1e-4f);
        }

        [Test]
        public void SilentBreak_SeparatesTheRobots_WithoutTouchingTheScreenText() {
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Validation/Robots/ReferenceBot.prefab");
            var a = Object.Instantiate(prefab, new Vector3(0f, 0f, -1f), Quaternion.identity);
            var b = Object.Instantiate(prefab, new Vector3(0f, 0f, 1f), Quaternion.identity);
            var go = new GameObject("Tournament");
            try {
                var tm = go.AddComponent<TournamentManager>(); // no HUD assigned: showing the text would throw
                typeof(TournamentManager).GetField("robotA", Private).SetValue(tm, a.GetComponent<RobotAgent>());
                typeof(TournamentManager).GetField("robotB", Private).SetValue(tm, b.GetComponent<RobotAgent>());
                int breaks = 0;
                tm.OnBreak.AddListener(() => breaks++);
                var separate = typeof(TournamentManager).GetMethod("Separate", Private, null, new[] { typeof(bool) }, null);
                Assert.IsNotNull(separate, "Separate(bool announce)");

                separate.Invoke(tm, new object[] { false });

                Assert.AreEqual(1, breaks, "the break really happened and OnBreak was invoked");
                Assert.AreEqual("Separator used (silent)", tm.Hint);
            } finally { Object.DestroyImmediate(go); Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        // Team A is on the left of the screen, team B on the right.
        [TestCase(true, "robotB", TestName = "RefereeWin_ForTheLeftTeam_KnocksOutTheRightRobot")]
        [TestCase(false, "robotA", TestName = "RefereeWin_ForTheRightTeam_KnocksOutTheLeftRobot")]
        public void RefereeWin(bool leftTeamWins, string expectedLoser) {
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Validation/Robots/ReferenceBot.prefab");
            var a = Object.Instantiate(prefab);
            var b = Object.Instantiate(prefab);
            var go = new GameObject("Tournament");
            try {
                var tm = go.AddComponent<TournamentManager>();
                var type = typeof(TournamentManager);
                type.GetField("robotA", Private).SetValue(tm, a.GetComponent<RobotAgent>());
                type.GetField("robotB", Private).SetValue(tm, b.GetComponent<RobotAgent>());
                var win = type.GetMethod("RefereeWin", Private);
                Assert.IsNotNull(win, "RefereeWin(bool leftTeamWins)");

                win.Invoke(tm, new object[] { leftTeamWins });

                Assert.AreSame(type.GetField(expectedLoser, Private).GetValue(tm), type.GetField("pendingLoser", Private).GetValue(tm));
            } finally { Object.DestroyImmediate(go); Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        private static void SetFrozen(RobotAgent robot, bool frozen) =>
            typeof(TournamentManager)
                .GetMethod("SetFrozen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { robot, frozen });

        [Test]
        public void Frozen_RobotCannotSpinUpItsWheels_AndStartsFromRestWhenReleased() {
            var go = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Validation/Robots/ReferenceBot.prefab"));
            try {
                var robot = go.GetComponent<RobotAgent>();
                var movement = go.GetComponent<RobotMovement>();
                var wheels = go.GetComponentsInChildren<WheelCollider>();
                Assert.Greater(wheels.Length, 0);
                foreach (var w in wheels) w.motorTorque = 25f; // the model was driving at full throttle

                SetFrozen(robot, true);
                Assert.IsTrue(movement.stationaryRobot, "the drive script takes no input while frozen");
                foreach (var w in wheels) {
                    Assert.AreEqual(0f, w.motorTorque, "no torque left on a frozen wheel");
                    Assert.Greater(w.brakeTorque, 0f, "a frozen wheel is braked so it cannot keep spinning");
                }
                movement.ApplyBothTrackInputs(1f, 1f);
                foreach (var w in wheels) Assert.AreEqual(0f, w.motorTorque, "input during the countdown is ignored");

                SetFrozen(robot, false);
                Assert.IsFalse(movement.stationaryRobot);
                foreach (var w in wheels) {
                    Assert.AreEqual(0f, w.motorTorque, "released from rest");
                    Assert.AreEqual(0f, w.brakeTorque, "brake off");
                }
                movement.ApplyBothTrackInputs(1f, 1f);
                Assert.Greater(wheels[0].motorTorque, 0f, "the robot drives again after release");
            } finally { Object.DestroyImmediate(go); }
        }

        private static GameObject WithAudio(string name, bool clip, bool loop) {
            var root = new GameObject(name);
            var child = new GameObject("Audio");
            child.transform.SetParent(root.transform);
            var source = child.AddComponent<AudioSource>();
            source.clip = clip ? AudioClip.Create("clip", 4410, 1, 44100, false) : null;
            source.loop = loop;
            return root;
        }

        [TestCase(true, true, true, TestName = "Music_ALoopingSourceWithAClip_IsMusic")]
        [TestCase(true, false, false, TestName = "Music_ASoundEffectThatDoesNotLoop_IsNotMusic")]
        [TestCase(false, true, false, TestName = "Music_ASourceWithoutAClip_IsNotMusic")]
        public void Music_Detection(bool clip, bool loop, bool expected) {
            var go = WithAudio("Arena", clip, loop);
            try { Assert.AreEqual(expected, TournamentManager.HasMusic(go)); }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Music_IsFoundInAnyOfTheObjects_AndMissingObjectsAreSkipped() {
            var arena = new GameObject("Arena");
            var robot = WithAudio("Robot", true, true);
            try {
                Assert.IsFalse(TournamentManager.HasMusic(arena, null), "nothing plays music");
                Assert.IsTrue(TournamentManager.HasMusic(arena, null, robot), "the robot has music");
            } finally { Object.DestroyImmediate(arena); Object.DestroyImmediate(robot); }
        }

        [Test]
        public void Music_OnASwitchedOffObject_StillCounts() {
            var go = WithAudio("Arena", true, true);
            go.transform.GetChild(0).gameObject.SetActive(false); // the team's script switches it on later
            try { Assert.IsTrue(TournamentManager.HasMusic(go)); }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
