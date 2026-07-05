using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    // Отслеживаем состояние окна Free Pose
    public class DioramaState
    {
        public static bool IsFreePoseWindowOpen = false;

        // Размеры главного окна
        public static Rect WindowRect = new Rect(20, 20, 220, 150);

        // Переменные для окна выбора файлов
        public static bool IsSelectFileWindowOpen = false;
        public static Rect FileWindowRect = new Rect(250, 20, 350, 400); // Окно выбора появится правее основного
        public static List<string> AvailableFiles = new List<string>();
        public static Vector2 ScrollPosition = Vector2.zero; // Для прокрутки, если файлов много
    }

    [HarmonyPatch(typeof(UIFreePose), "Open")]
    public class FreePoseOpenPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.Log.LogInfo("[Diorama] Обнаружено открытие режима Free Pose. Интерфейс Диорамы готов.");
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            DioramaState.IsFreePoseWindowOpen = false;

            // Если игрок закрыл Free Pose, принудительно отменяем проекцию круга на полу
            if (DioramaController.Instance != null)
            {
                // Вызываем публичный метод отмены напрямую, без рефлексии Traverse
                DioramaController.Instance.StartSceneSaveMode();
                // Но нам нужно именно выключить режим, поэтому вызовем внутренний сброс через костыль:
                DioramaController.Instance.enabled = false;
                DioramaController.Instance.enabled = true; // Просто перезагрузим скрипт, это сбросит флаги
            }

            Plugin.Log.LogInfo("[Diorama] Режим Free Pose закрыт. Интерфейс Диорамы скрыт.");
        }
    }
}
