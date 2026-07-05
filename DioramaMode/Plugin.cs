using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.IO;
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
                // Окно управления кнопками
                DioramaState.WindowRect = GUILayout.Window(999, DioramaState.WindowRect, DrawDioramaWindow, "Diorama Mode");

                // Окно выбора файлов (рисуется только если нажали Save Load)
                if (DioramaState.IsSelectFileWindowOpen)
                {
                    DioramaState.FileWindowRect = GUILayout.Window(998, DioramaState.FileWindowRect, DrawFileSelectionWindow, "Select Diorama Scene");
                }
            }
        }

        private void DrawDioramaWindow(int windowID)
        {
            GUI.DragWindow(new Rect(0, 0, 220, 20));
            GUILayout.Space(10);

            // Кнопка 1: Запуск проекции для сохранения сцены
            if (GUILayout.Button("Scene Save", GUILayout.Height(35)))
            {
                if (DioramaController.Instance != null)
                {
                    DioramaController.Instance.StartSceneSaveMode();
                }
            }

            GUILayout.Space(8);

            // Кнопка 2: Открытие/закрытие менеджера файлов для загрузки
            string loadBtnText = DioramaState.IsSelectFileWindowOpen ? "Hide Load Menu" : "Save Load";
            if (GUILayout.Button(loadBtnText, GUILayout.Height(35)))
            {
                DioramaState.IsSelectFileWindowOpen = !DioramaState.IsSelectFileWindowOpen;
                if (DioramaState.IsSelectFileWindowOpen)
                {
                    RefreshSaveFilesList();
                }
            }
        }

        // Окно со списком файлов сохранений диорам
        private void DrawFileSelectionWindow(int windowID)
        {
            GUI.DragWindow(new Rect(0, 0, 350, 20));
            GUILayout.Space(5);

            if (GUILayout.Button("Refresh List", GUILayout.Height(25)))
            {
                RefreshSaveFilesList();
            }

            GUILayout.Space(5);

            // Включаем область прокрутки (скроллбар) для файлов
            DioramaState.ScrollPosition = GUILayout.BeginScrollView(DioramaState.ScrollPosition, GUILayout.Width(330), GUILayout.Height(320));

            if (DioramaState.AvailableFiles.Count == 0)
            {
                GUILayout.Label("No diorama scenes found in DioramaSaves/ folder.");
            }
            else
            {
                foreach (string fullPath in DioramaState.AvailableFiles)
                {
                    string fileName = Path.GetFileName(fullPath);

                    // Делаем горизонтальную строчку: Имя файла + Кнопка загрузки
                    GUILayout.BeginHorizontal(GUI.skin.box);

                    // Выводим имя файла без расширения .json
                    string displayName = fileName.Replace(".json", "");
                    GUILayout.Label(displayName, GUILayout.Width(200));

                    // Кнопка загрузки конкретного файла диорамы
                    if (GUILayout.Button("Load", GUILayout.Width(60), GUILayout.Height(22)))
                    {
                        Log.LogWarning($"[Diorama] Запрос на загрузку файла: {fileName}");

                        // Вызываем наш точечный метод загрузки, передавая ему полный путь
                        DioramaLoader.LoadSpecificScene(fullPath);
                    }

                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndScrollView();
        }

        // Функция сканирования папки на диске
        private void RefreshSaveFilesList()
        {
            DioramaState.AvailableFiles.Clear();
            string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");

            if (Directory.Exists(directoryPath))
            {
                string[] files = Directory.GetFiles(directoryPath, "*.json");
                Array.Sort(files); // Сортируем

                // Переворачиваем массив, чтобы самые свежие сохранения были СВЕРХУ списка
                Array.Reverse(files);

                DioramaState.AvailableFiles.AddRange(files);
                Log.LogInfo($"[Diorama] Обновлен список файлов. Найдено диорам: {files.Length}");
            }
        }
    }
}
