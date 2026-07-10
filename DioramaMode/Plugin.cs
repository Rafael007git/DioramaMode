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
        public const string PluginVersion = "0.3.0";

        public static Plugin Instance { get; private set; }
        public static ManualLogSource Log;
        public static ConfigEntry<bool> SpawnBeforeCamera;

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

            SpawnBeforeCamera = Config.Bind<bool>(
                "General",
                "Spawn before Camera",
                false,
                "Если включено, новые компаньонки будут во Free Pose спавниться в точке взгляда свободной камеры, а не рядом с игроком."
            );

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
            DioramaState.FileWindowRect = new Rect(Screen.width - 405, startY + 190, 385, 420);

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

        void OnGUI()
        {
            // 1. Отрисовка монолитного окна Диорамы (Save/Load + Safe Exit кнопка в подвале)
            if (DioramaState.IsFreePoseWindowOpen)
            {
                // Динамически меняем высоту окна: если защита взведена — 205f под кнопку, если нет — 150f
                float windowHeight = Plugin.IsProtectionArmed ? 190f : 150f;
                DioramaState.WindowRect = new Rect(DioramaState.WindowRect.x, DioramaState.WindowRect.y, 220f, windowHeight);

                DioramaState.WindowRect = GUI.Window(888, DioramaState.WindowRect, DrawMainDioramaWindow, "Diorama Mode v0.3.0");
            }

            // 2. Отрисовка окна выбора сохраненных файлов
            if (DioramaState.IsSelectFileWindowOpen)
            {
                DioramaState.FileWindowRect = GUI.Window(889, DioramaState.FileWindowRect, DrawFileSelectionWindow, "Select Diorama File");
            }
        }


        private void DrawMainDioramaWindow(int windowID)
        {
            // 3. Блокировка кликов сквозь главное окно (Оригинальная защита 0.2.0)
            if (DioramaState.WindowRect.Contains(Event.current.mousePosition))
            {
                GUI.BringWindowToFront(windowID);
                if (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp)
                {
                    Event.current.Use();
                }
            }

            GUI.DragWindow(new Rect(0, 0, 220, 20));
            GUILayout.Space(10);

            // Оригинальная кнопка сохранения сцены
            if (GUILayout.Button("Save Scene", GUILayout.Height(35)))
            {
                if (DioramaController.Instance != null)
                {
                    DioramaController.Instance.StartSceneSaveMode();
                }
            }

            GUILayout.Space(8);

            // Оригинальная кнопка загрузки со сменой текста и обновлением списка файлов
            string loadBtnText = DioramaState.IsSelectFileWindowOpen ? "Hide Load Menu" : "Load Scene";
            if (GUILayout.Button(loadBtnText, GUILayout.Height(35)))
            {
                DioramaState.IsSelectFileWindowOpen = !DioramaState.IsSelectFileWindowOpen;
                if (DioramaState.IsSelectFileWindowOpen)
                {
                    RefreshSaveFilesList();
                }
            }

            // === ПРЕВРАЩАЕМ В ФИЧУ: Монолитная кнопка безопасного выхода в подвале окна ===
            // Если сессия длится больше 10 секунд и триггер защиты взведен в Update()
            if (Plugin.IsProtectionArmed)
            {
                GUILayout.Space(12);

                // Подсвечиваем кнопку выхода солидным красным цветом
                GUI.backgroundColor = Color.red;
                if (GUILayout.Button("Exit Free Pose Mode", GUILayout.Height(35)))
                {
                    GUI.backgroundColor = Color.white; // Сразу сбрасываем цвет обратно
                    GUI.FocusWindow(-1); // Снимаем фокус окон Unity

                    if (Global.code != null && Global.code.uiFreePose != null)
                    {
                        // Полностью обезоруживаем триггер защиты, чтобы наш патч ввода в DioramaUiPatch пропустил программный Close()
                        Plugin.IsProtectionArmed = false;
                        Plugin.FreePoseTimer = 0f;

                        Global.code.uiFreePose.Close();
                        Log.LogInfo("[Diorama Фича] Safe Exit нажат. Монолитная панель успешно закрывает режим.");
                    }
                }
                GUI.backgroundColor = Color.white; // Гарантированный дефолтный сброс цвета
            }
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
