using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaState
    {
        public static bool IsFreePoseWindowOpen = false;
        public static Rect WindowRect = new Rect(20, 20, 220, 150);
        public static bool IsSelectFileWindowOpen = false;
        public static Rect FileWindowRect = new Rect(250, 20, 390, 400);
        public static List<string> AvailableFiles = new List<string>();
        public static Vector2 ScrollPosition = Vector2.zero;
        public static Dictionary<string, Texture2D> LoadedPreviews = new Dictionary<string, Texture2D>();
    }

    [HarmonyPatch(typeof(UIFreePose), "Open")]
    public class FreePoseOpenPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose открыт. Интерфейс Диорамы готов.");
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            DioramaState.IsFreePoseWindowOpen = false;
            DioramaState.IsSelectFileWindowOpen = false;

            if (DioramaController.Instance != null)
            {
                DioramaController.Instance.enabled = false;
                DioramaController.Instance.enabled = true;
            }
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose закрыт. Интерфейс Диорамы скрыт.");
        }
    }
}
