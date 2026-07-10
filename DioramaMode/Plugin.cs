using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.IO;
using UnityEngine;
using BepInEx.Configuration;

namespace DioramaMode
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {  
        public const string PluginGuid = "com.lorifel007.dioramamode";
        public const string PluginName = "Diorama Mode (Scene Save and Load)";
        public const string PluginVersion = "0.2.0";

        public static Plugin Instance { get; private set; }
        public static ManualLogSource Log;

        // Переменные для защиты от случайного выхода из Free Pose Mode
        public static ConfigEntry<float> TimeBeforeProtection;
        public static float FreePoseTimer = 0f;
        public static bool IsEscWarningOpen = false;
        public static bool IsProtectionArmed = false;
        private Rect escWarningRect = new Rect(Screen.width / 2 - 150, Screen.height / 2 - 75, 300, 150);

        // 1. Глобальная переменная для безопасного пути к сохранениям
        public static string SavesDirectory { get; private set; }

        private void Awake()
        {
            Instance = this; // Запоминаем ссылку при старте игры
            Log = Logger;
            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();

            // Инициализируем безопасный путь в BepInEx/config/ и создаем папку
            SavesDirectory = Path.Combine(Paths.ConfigPath, "DioramaSaves");
            if (!Directory.Exists(SavesDirectory))
            {
                Directory.CreateDirectory(SavesDirectory);
            }

            // Автоматически биндим переменную в конфиг-файл BepInEx
            TimeBeforeProtection = Config.Bind<float>(
                "Protection",                       // Имя секции в файле конфигурации [Protection]
                "Time Before Protection",           // Название параметра внутри секции
                60f,                                // Время по умолчанию (60 секунд / 1 минута)
                "Время в секундах, после которого включается защита от случайного нажатия Esc в режиме Free Pose" // Комментарий-подсказка
            );

            // 2. Установка начальных координат окон (вертикальный стек у правого края)
            float startY = (Screen.height - 580) / 2f; // Начальная точка по вертикали для всей группы окон

            // Главное окошко (220х150) — сверху
            DioramaState.WindowRect = new Rect(Screen.width - 240, startY, 220, 150);

            // Окно выбора файлов (385х420) — открывается строго под главным с небольшим отступом влево (так как оно шире)
            DioramaState.FileWindowRect = new Rect(Screen.width - 405, startY + 150 + 10, 385, 420);

            Log.LogInfo($"{PluginName} успешно инициализирован!");

            GameObject controllerObj = new GameObject("Diorama_Global_Controller");
            controllerObj.AddComponent<DioramaController>();
            DontDestroyOnLoad(controllerObj);

            Plugin.Log.LogInfo("[Diorama] Конфигурация защиты успешно зарегистрирована в BepInEx.");
        }

        private void Update()
        {
            if (DioramaState.IsFreePoseWindowOpen)
            {
                Plugin.FreePoseTimer += Time.deltaTime;
                if (Plugin.FreePoseTimer > Plugin.TimeBeforeProtection.Value)
                {
                    Plugin.IsProtectionArmed = true;
                }
            }
        }

        private void OnGUI()
        {
            if (DioramaState.IsFreePoseWindowOpen)
            {
                // Заменили GUILayout.Window на GUI.Window для корректного перетаскивания и фиксированных размеров Rect
                DioramaState.WindowRect = GUI.Window(999, DioramaState.WindowRect, DrawDioramaWindow, "Diorama Mode");

                if (DioramaState.IsSelectFileWindowOpen)
                {
                    DioramaState.FileWindowRect = GUI.Window(998, DioramaState.FileWindowRect, DrawFileSelectionWindow, "Select Diorama Scene");
                }
            }

            if (Plugin.IsEscWarningOpen)
            {
                DioramaState.EscWarningRect = GUI.Window(999, DioramaState.EscWarningRect, DrawEscWarningWindow, "Diorama Session Controller");
            }

        }


        private void DrawMainDioramaWindow(int windowID)
        {
            // 1. Стандартные кнопки сохранения и загрузки сцены из версии 0.2.0
            if (GUI.Button(new Rect(10, 25, 200, 30), "Save Current Scene"))
            {
                if (DioramaController.Instance != null) DioramaController.Instance.SaveCurrentScene();
            }

            if (GUI.Button(new Rect(10, 60, 200, 30), "Load Scene..."))
            {
                DioramaState.AvailableFiles.Clear();
                string saveDir = Path.Combine(BepInEx.Paths.GameRootPath, "DioramaSaves");
                if (Directory.Exists(saveDir))
                {
                    string[] files = Directory.GetFiles(saveDir, "*.json");
                    foreach (var file in files) DioramaState.AvailableFiles.Add(Path.GetFileNameWithoutExtension(file));
                }
                DioramaState.IsSelectFileWindowOpen = !DioramaState.IsSelectFileWindowOpen;
            }

            // 2. Галочки настроек спавна
            DioramaState.IncludeFurniture = GUI.Toggle(new Rect(15, 100, 190, 20), DioramaState.IncludeFurniture, " Include Furniture");
            DioramaState.FreePlacement = GUI.Toggle(new Rect(15, 125, 190, 20), DioramaState.FreePlacement, " Free Placement (Ghost)");

            // 3. ПРЕВРАЩАЕМ В ФИЧУ: Кнопка безопасного выхода внутри этого же окна!
            // Если прошло 10 секунд и защита взведена — выводим кнопку Safe Exit прямо в подвал окна
            if (Plugin.IsProtectionArmed)
            {
                // Слегка подсвечиваем кнопку красным для стиля
                GUI.backgroundColor = Color.red;
                if (GUI.Button(new Rect(10, 155, 200, 35), "Safe Exit to Game"))
                {
                    GUI.backgroundColor = Color.white;
                    GUI.FocusWindow(-1);

                    if (Global.code != null && Global.code.uiFreePose != null)
                    {
                        // Полностью обезоруживаем триггер защиты, чтобы патч ввода пропустил программный Close()
                        Plugin.IsProtectionArmed = false;
                        Plugin.FreePoseTimer = 0f;

                        Global.code.uiFreePose.Close();
                        Plugin.Log.LogInfo("[Diorama Фича] Safe Exit нажат. Режим Free Pose успешно закрывается.");
                    }
                }
                GUI.backgroundColor = Color.white; // Сброс цвета
            }

            // Позволяет перетаскивать окно мышкой
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        private void DrawFileSelectionWindow(int windowID)
        {
            // Блокировка кликов сквозь окно
            if (DioramaState.FileWindowRect.Contains(Event.current.mousePosition))
            {
                GUI.BringWindowToFront(windowID);
                if (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp)
                {
                    Event.current.Use();
                }
            }

            GUI.DragWindow(new Rect(0, 0, 380, 20));
            GUILayout.Space(5);

            if (GUILayout.Button("Refresh List", GUILayout.Height(25)))
            {
                RefreshSaveFilesList();
            }

            GUILayout.Space(5);

            // === НОВЫЙ БЛОК НАСТРОЕК ЗАГРУЗКИ ===
            GUILayout.BeginHorizontal(GUI.skin.box);
            DioramaState.IncludeFurniture = GUILayout.Toggle(DioramaState.IncludeFurniture, " Include Furniture");
            DioramaState.FreePlacement = GUILayout.Toggle(DioramaState.FreePlacement, " Free Placement");
            GUILayout.EndHorizontal();
            // ===================================

            GUILayout.Space(5);

            DioramaState.ScrollPosition = GUILayout.BeginScrollView(DioramaState.ScrollPosition, GUILayout.Width(365), GUILayout.Height(290)); // Немного уменьшили высоту скролла (с 320 до 290), чтобы чекбокс влез в Rect окна

            if (DioramaState.AvailableFiles.Count == 0)
            {
                GUILayout.Label("No diorama scenes found in config folder.");
            }
            else
            {
                foreach (string fullPath in DioramaState.AvailableFiles)
                {
                    string fileName = Path.GetFileName(fullPath);
                    string displayName = Path.GetFileNameWithoutExtension(fullPath);

                    GUILayout.BeginHorizontal(GUI.skin.box);

                    if (DioramaState.LoadedPreviews.TryGetValue(fileName, out Texture2D previewTex) && previewTex != null)
                    {
                        GUILayout.Label(previewTex, GUILayout.Width(90), GUILayout.Height(90));
                    }
                    else
                    {
                        GUILayout.Box("No Pic", GUILayout.Width(90), GUILayout.Height(40));
                    }

                    GUILayout.Space(10);

                    GUILayout.BeginVertical();
                    GUILayout.Label(displayName, GUILayout.Width(200));
                    GUILayout.Space(5);

                    // ИСПРАВЛЕННАЯ КНОПКА ЗАГРУЗКИ (Сохранили оригинальные размеры 80х25)
                    if (GUILayout.Button("Load Scene", GUILayout.Width(80), GUILayout.Height(25)))
                    {
                        Log.LogWarning($"[Diorama] Запрос на загрузку файла: {fileName}");

                        // 1. Сначала просто парсим файл в память (данные осядут в буферах DioramaState)
                        DioramaLoader.ParseJsonFile(fullPath);

                        // 2. Проверяем режим размещения
                        if (DioramaState.FreePlacement)
                        {
                            // Находим контроллер в сцене и запускаем режим превью мышкой
                            if (DioramaController.Instance != null)
                            {
                                DioramaController.Instance.SetupPlacementPreview();
                            }
                            else
                            {
                                Log.LogError("[Diorama] Ошибка: Глобальный контроллер сцены DioramaController не найден!");
                            }
                        }
                        else
                        {
                            // Обычная загрузка по старым мировым координатам из файла
                            DioramaLoader.SpawnSceneInstantly();
                        }
                    }
                    GUILayout.EndVertical();

                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndScrollView();
        }


        private void RefreshSaveFilesList()
        {
            DioramaState.AvailableFiles.Clear();

            foreach (var tex in DioramaState.LoadedPreviews.Values)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            DioramaState.LoadedPreviews.Clear();

            // 4. Используем новую общую переменную пути к папке
            string directoryPath = Plugin.SavesDirectory;

            if (Directory.Exists(directoryPath))
            {
                string[] files = Directory.GetFiles(directoryPath, "*.json");
                Array.Sort(files);
                Array.Reverse(files);
                DioramaState.AvailableFiles.AddRange(files);

                foreach (string jsonPath in files)
                {
                    string fileName = Path.GetFileName(jsonPath);
                    // Заменили .Replace на безопасный ChangeExtension
                    string pngPath = Path.ChangeExtension(jsonPath, ".png");

                    if (File.Exists(pngPath))
                    {
                        try
                        {
                            byte[] imgBytes = File.ReadAllBytes(pngPath);
                            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                            tex.LoadImage(imgBytes);
                            DioramaState.LoadedPreviews[fileName] = tex;
                        }
                        catch (Exception ex)
                        {
                            Log.LogError($"[Diorama UI] Ошибка чтения превью {Path.GetFileName(pngPath)}: {ex.Message}");
                        }
                    }
                }
                Log.LogInfo($"[Diorama] Список обновлен. Найдено диорам: {files.Length} (С превью: {DioramaState.LoadedPreviews.Count})");
            }
        }
    }
}
