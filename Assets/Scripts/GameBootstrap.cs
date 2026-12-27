using System;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Scene entry point. Creates all game systems at runtime.</summary>
    public class GameBootstrap : MonoBehaviour
    {
        void Awake()
        {
            if (GameManager.I != null) return;

            string[] args = Environment.GetCommandLineArgs();
            bool selfTest = HasArg(args, "-selftest");
            bool autoStart = HasArg(args, "-autostart") || selfTest;
            bool continueSave = HasArg(args, "-continue");

            var managerGo = new GameObject("GameManager");
            var manager = managerGo.AddComponent<GameManager>();
            manager.SetupAll();

            if (selfTest)
            {
                var test = managerGo.AddComponent<GameSelfTest>();
                test.Begin(manager, args);
            }
            else if (autoStart)
            {
                if (continueSave && GameManager.HasSave) manager.StartFromMenu(true);
                else manager.StartNewGame();
            }
        }

        public static bool HasArg(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string ArgValue(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return fallback;
        }
    }
}
