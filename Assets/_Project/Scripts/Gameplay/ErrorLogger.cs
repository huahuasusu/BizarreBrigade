using System;
using System.IO;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Captures runtime Errors and Exceptions with wave/gold context snapshot
    /// to persistentDataPath for post-mortem QA debugging.
    /// </summary>
    public sealed class ErrorLogger : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        private string _logFilePath;

        public static int SessionErrorCount { get; private set; }
        public static string LatestLogPath { get; private set; }

        private void Awake()
        {
            SessionErrorCount = 0;
            string dir = Path.Combine(Application.persistentDataPath, "QALogs");
            Directory.CreateDirectory(dir);
            _logFilePath = Path.Combine(dir, $"session_{DateTime.Now:yyyyMMdd_HHmmss}.log");
            LatestLogPath = _logFilePath;
        }

        private void OnEnable()
        {
            Application.logMessageReceived += HandleLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleLog;
        }

        private void HandleLog(string logString, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;

            SessionErrorCount++;

            string context = gameManager != null
                ? $"[Wave={gameManager.StateMachine?.CurrentWave ?? 0}, Phase={gameManager.StateMachine?.CurrentPhase.ToString() ?? "Unknown"}, Gold={gameManager.Shop?.Gold ?? 0}]"
                : "[NoGameManager]";

            string entry = $"{DateTime.Now:HH:mm:ss.fff} [{type}] {context} {logString}\n{stackTrace}\n---\n";
            try
            {
                File.AppendAllText(_logFilePath, entry);
            }
            catch
            {
                // Avoid recursive logging on disk I/O failure
            }
        }
    }
}
