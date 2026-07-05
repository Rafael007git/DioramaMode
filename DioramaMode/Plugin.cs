using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System;
using UnityEngine;

namespace DioramaMode
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.lorifel007.dioramamode";
        public const string PluginName = "Diorama Mode (Scene Save and Load)";
        public const string PluginVersion = "1.0.0";

        public static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();

            Log.LogInfo($"{PluginName} успешно инициализирован!");

            // Создаем глобальный контроллер проекции круга в памяти Unity
            GameObject controllerObj = new GameObject("Diorama_Global_Controller");
            controllerObj.AddComponent<DioramaController>();
            DontDestroyOnLoad(controllerObj);
        }

        // Рисуем интерфейс поверх игры
        private void OnGUI()
        {
            // Окошко рисуется ТОЛЬКО если игра зашла в режим UIFreePose
            if (DioramaState.IsFreePoseWindowOpen)
            {
                // Инициализируем стандартное GUI-окно Unity с заголовком "Diorama Mode"
                DioramaState.WindowRect = GUILayout.Window(999, DioramaState.WindowRect, DrawDioramaWindow, "Diorama Mode");
            }
        }

        // Наполнение нашего интерфейсного окошка
        private void DrawDioramaWindow(int windowID)
        {
            // Делаем окно перетаскиваемым мышкой за заголовок
            GUI.DragWindow(new Rect(0, 0, 200, 20));

            GUILayout.Space(10);

            // Кнопка 1: Запуск проекции для сохранения сцены
            if (GUILayout.Button("Scene Save", GUILayout.Height(30)))
            {
                if (DioramaController.Instance != null)
                {
                    DioramaController.Instance.StartSceneSaveMode();
                }
                else
                {
                    Log.LogError("[Diorama] Ошибка: Компонент DioramaController не найден в памяти!");
                }
            }

            GUILayout.Space(5);

            // Кнопка 2: Загрузка сцены
            if (GUILayout.Button("Save Load", GUILayout.Height(30)))
            {
                Log.LogWarning("[Diorama] Нажата кнопка загрузки сцены Save Load (Логика в разработке).");
                // Сюда мы добавим вызов UI выбора файлов сцен
            }
        }
    }
}
