using System;
using System.IO;
using System.Text;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for wave release conditions.
    /// Run via: -executeMethod PlantTouchZombie.Editor.WaveGateSelfTest.Run -waveGateOut path
    /// </summary>
    public static class WaveGateSelfTest
    {
        [MenuItem("PlantTouchZombie/Run WaveGate Self-Test")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                sb.AppendLine(line);
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            // Case 1: Normal wave below 20% HP after minDelay -> release
            {
                float hardCap = WaveGate.ComputeHardCap(5f, false);
                bool rel = WaveGate.ShouldRelease(aliveHp: 1, previousWaveTotalHp: 10, elapsedSinceLastWave: 5.1f, minDelay: 5f, hardCap: hardCap, isHugeWave: false, aliveCount: 1);
                Check("C1_NormalBelowThreshold", rel, $"1/10 (10%) < 20% after 5.1s -> {rel}");
            }

            // Case 2: Normal wave at/above 20% HP after minDelay before hardCap -> wait
            {
                float hardCap = WaveGate.ComputeHardCap(5f, false);
                bool relAt20 = WaveGate.ShouldRelease(aliveHp: 2, previousWaveTotalHp: 10, elapsedSinceLastWave: 6f, minDelay: 5f, hardCap: hardCap, isHugeWave: false, aliveCount: 1);
                bool relAbove = WaveGate.ShouldRelease(aliveHp: 5, previousWaveTotalHp: 10, elapsedSinceLastWave: 10f, minDelay: 5f, hardCap: hardCap, isHugeWave: false, aliveCount: 2);
                Check("C2_NormalAboveThresholdWaits", !relAt20 && !relAbove, $"20%={relAt20}, 50%={relAbove} (expected false, false)");
            }

            // Case 3: Before minDelay even with 0 alive -> wait
            {
                float hardCap = WaveGate.ComputeHardCap(5f, false);
                bool rel = WaveGate.ShouldRelease(aliveHp: 0, previousWaveTotalHp: 10, elapsedSinceLastWave: 4.9f, minDelay: 5f, hardCap: hardCap, isHugeWave: false, aliveCount: 0);
                Check("C3_BeforeMinDelayWaits", !rel, $"elapsed=4.9 < minDelay=5.0 -> {rel}");
            }

            // Case 4: Normal wave reaches hardCap (delay + 8s) -> release even with full HP
            {
                float hardCap = WaveGate.ComputeHardCap(5f, false);
                bool rel = WaveGate.ShouldRelease(aliveHp: 10, previousWaveTotalHp: 10, elapsedSinceLastWave: 13.0f, minDelay: 5f, hardCap: hardCap, isHugeWave: false, aliveCount: 4);
                Check("C4_NormalHardCapReleases", Math.Abs(hardCap - 13f) < 0.001f && rel, $"hardCap={hardCap}, elapsed=13.0 -> {rel}");
            }

            // Case 5: Huge wave waits until aliveCount == 0
            {
                float hardCap = WaveGate.ComputeHardCap(6f, true);
                bool relWith1 = WaveGate.ShouldRelease(aliveHp: 1, previousWaveTotalHp: 20, elapsedSinceLastWave: 10f, minDelay: 6f, hardCap: hardCap, isHugeWave: true, aliveCount: 1);
                bool relWith0 = WaveGate.ShouldRelease(aliveHp: 0, previousWaveTotalHp: 20, elapsedSinceLastWave: 10f, minDelay: 6f, hardCap: hardCap, isHugeWave: true, aliveCount: 0);
                Check("C5_HugeWaveWaitsForClear", !relWith1 && relWith0, $"alive1={relWith1}, alive0={relWith0}");
            }

            // Case 6: Huge wave reaches hardCap (delay + 12s) -> release even with alive zombies
            {
                float hardCap = WaveGate.ComputeHardCap(6f, true);
                bool rel = WaveGate.ShouldRelease(aliveHp: 8, previousWaveTotalHp: 20, elapsedSinceLastWave: 18.0f, minDelay: 6f, hardCap: hardCap, isHugeWave: true, aliveCount: 3);
                Check("C6_HugeWaveHardCapReleases", Math.Abs(hardCap - 18f) < 0.001f && rel, $"hardCap={hardCap}, elapsed=18.0 -> {rel}");
            }

            // Case 7: First wave and Boss wave are ungated after minDelay
            {
                bool firstRel = WaveGate.ShouldRelease(aliveHp: 99, previousWaveTotalHp: 10, elapsedSinceLastWave: 3.0f, minDelay: 3f, hardCap: 11f, isHugeWave: false, aliveCount: 5, isFirstWave: true);
                bool bossRel = WaveGate.ShouldRelease(aliveHp: 99, previousWaveTotalHp: 10, elapsedSinceLastWave: 4.0f, minDelay: 4f, hardCap: 16f, isHugeWave: true, aliveCount: 5, isBossWave: true);
                Check("C7_FirstAndBossUngated", firstRel && bossRel, $"first={firstRel}, boss={bossRel}");
            }

            var tracker = new WaveProgressTracker();
            tracker.Reset(8);
            tracker.Tick(10f);
            Check("C8_WaitForFirstSpawn", tracker.Progress == 0f, "Intro stays empty");
            tracker.Begin(0, 24f);
            tracker.Tick(12f);
            Check("C9_FirstHalf", Mathf.Approximately(tracker.Progress, .0625f), $"p={tracker.Progress}");
            tracker.Tick(30f);
            Check("C10_LateWave", Mathf.Approximately(tracker.Progress, .95f / 8f), $"p={tracker.Progress}");
            tracker.Begin(1, 12f);
            tracker.Tick(.4f);
            Check("C11_CatchUp", tracker.Progress > .125f && tracker.Progress < .14f, $"p={tracker.Progress}");
            tracker.Warn(4);
            tracker.Tick(2.5f);
            Check("C12_HoldFlag", tracker.Progress == .5f, $"p={tracker.Progress}");
            tracker.Begin(4, 15f);
            tracker.Tick(0f);
            Check("C13_Pause", tracker.Progress == .5f, $"p={tracker.Progress}");
            tracker.Begin(7, 10f);
            tracker.Tick(30f);
            Check("C14_ReserveVictory", tracker.Progress == .99f, $"p={tracker.Progress}");
            tracker.Complete();
            Check("C15_Victory", tracker.Progress == 1f, $"p={tracker.Progress}");
            tracker.Reset(6);
            bool reset = tracker.Progress == 0f;
            tracker.Warn(2);
            Check("C16_SixWaves", reset && Mathf.Approximately(tracker.Progress, 2f / 6f), $"p={tracker.Progress}");

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[WaveGateSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-waveGateOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        private static string GetArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == flag) return args[i + 1];
            }
            return null;
        }
    }
}
