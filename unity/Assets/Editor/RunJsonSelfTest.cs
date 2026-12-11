using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.Editor
{
    public static class RunJsonSelfTest
    {
        public static void Run()
        {
            string outputPath = ParseOutputPath(Environment.GetCommandLineArgs());
            if (string.IsNullOrEmpty(outputPath))
            {
                Debug.LogError("[RunJsonSelfTest] Missing -outputPath <path> argument.");
                UnityEditor.EditorApplication.Exit(2);
                return;
            }

            var report = new RunReport
            {
                map = 3,
                stage = 2,
                won = true,
                score = 1200,
                stars = 2,
                durationS = 45.5f,
                strokesTotal = 18,
                strokesCorrect = 15,
                mistakes = 3,
                zombiesKilled = 9,
                symbols = new Dictionary<string, (int correct, int wrong)>
                {
                    { "I", (5, 1) },
                    { "lightning", (6, 1) },
                    { "circle", (4, 1) }
                }
            };

            string json = ApiClient.BuildRunJson(report);
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(outputPath, json, new UTF8Encoding(false));
            Debug.Log("[RunJsonSelfTest] Wrote JSON to " + outputPath);
        }

        private static string ParseOutputPath(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-outputPath" || args[i] == "--output")
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
