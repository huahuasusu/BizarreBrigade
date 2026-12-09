using System;
using System.IO;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    [Serializable]
    public sealed class PlayerSaveData
    {
        public int version = 1;
        public int bestScore = 0;
        public int highestWave = 0;
        public int totalRuns = 0;
    }

    /// <summary>
    /// Fault-tolerant JSON save system with corruption fallback (GDD TC-10).
    /// </summary>
    public static class SaveManager
    {
        public const int CurrentVersion = 1;

        public static string DefaultSavePath =>
            Path.Combine(Application.persistentDataPath, "bizarre_brigade_save.json");

        public static PlayerSaveData Load(string customPath = null)
        {
            string path = string.IsNullOrEmpty(customPath) ? DefaultSavePath : customPath;
            if (!File.Exists(path)) return new PlayerSaveData();

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogWarning("[SaveManager] Empty save file, resetting to defaults.");
                    return new PlayerSaveData();
                }

                var data = JsonUtility.FromJson<PlayerSaveData>(json);
                if (data == null || data.version <= 0 || data.version > CurrentVersion)
                {
                    Debug.LogWarning("[SaveManager] Invalid save version or format, safely falling back to defaults.");
                    return new PlayerSaveData();
                }

                data.bestScore = Mathf.Max(0, data.bestScore);
                data.highestWave = Mathf.Max(0, data.highestWave);
                data.totalRuns = Mathf.Max(0, data.totalRuns);
                return data;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Corrupted save file ({ex.Message}), safely falling back to defaults.");
                return new PlayerSaveData();
            }
        }

        public static void RecordRun(int score, int wave, string customPath = null)
        {
            string path = string.IsNullOrEmpty(customPath) ? DefaultSavePath : customPath;
            PlayerSaveData data = Load(path);
            data.version = CurrentVersion;
            data.totalRuns++;
            if (score > data.bestScore) data.bestScore = score;
            if (wave > data.highestWave) data.highestWave = wave;

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonUtility.ToJson(data, prettyPrint: true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to write save file: {ex.Message}");
            }
        }
    }
}
