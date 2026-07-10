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


        private void DrawDioramaWindow(int windowID)
        {
            // 3. Блокировка кликов сквозь главное окно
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

            if (GUILayout.Button("Save Scene", GUILayout.Height(35)))
            {
                if (DioramaController.Instance != null)
                {
                    DioramaController.Instance.StartSceneSaveMode();
                }
            }

            GUILayout.Space(8);

            // === НАША НОВАЯ ТЕСТОВАЯ КНОПКА RELAX ===
            // Показываем её только если в памяти плагина сейчас удерживается какая-то загруженная диорама
            if (DioramaState.ActiveDioramaPoses.Count > 0)
            {
                GUI.backgroundColor = Color.green; // Подсветим кнопку для наглядности
                if (GUILayout.Button("Relax Animations", GUILayout.Height(30)))
                {
                    DioramaLoader.ExecuteRelaxTest();
                }
                GUI.backgroundColor = Color.white; // Сбрасываем цвет GUI назад
                GUILayout.Space(8);
            }
            // =======================================

            string loadBtnText = DioramaState.IsSelectFileWindowOpen ? "Hide Load Menu" : "Load Scene";
            if (GUILayout.Button(loadBtnText, GUILayout.Height(35)))
            {
                DioramaState.IsSelectFileWindowOpen = !DioramaState.IsSelectFileWindowOpen;
                if (DioramaState.IsSelectFileWindowOpen)
                {
                    RefreshSaveFilesList();
                }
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

        private void DrawEscWarningWindow(int windowID)
        {
            // Текст нашей официальной фичи контроля сессии
            GUI.Label(new Rect(20, 30, 250, 45), "Diorama Session is Active.\nTo protect your poses, physical ESC is locked.");

            // ================= КНОПКА БЕЗОПАСНОГО ВЫХОДА =================
            GUI.backgroundColor = Color.red; // Красивый красный цвет для кнопки выхода
            if (GUI.Button(new Rect(20, 85, 110, 35), "Safe Exit"))
            {
                Plugin.IsEscWarningOpen = false;
                GUI.backgroundColor = Color.white; // Сбрасываем цвет обратно
                GUI.FocusWindow(-1); // Снимаем фокус с окон Unity

                // Используем быстрый глобальный синглтон игры для закрытия режима
                if (Global.code != null && Global.code.uiFreePose != null)
                {
                    // Полностью обезоруживаем защиту, чтобы наш патч ввода пропустил этот программный Close()
                    Plugin.IsProtectionArmed = false;
                    Plugin.FreePoseTimer = 0f;

                    Global.code.uiFreePose.Close();
                    Plugin.Log.LogInfo("[Diorama GUI] Игрок нажал Safe Exit. Сцена успешно разгружается.");
                }
            }

            // ================= КНОПКА ВОЗВРАТА К РЕДАКТИРОВАНИЮ =================
            GUI.backgroundColor = Color.green; // Зеленый цвет для продолжения работы
            if (GUI.Button(new Rect(150, 85, 110, 35), "Keep Editing"))
            {
                Plugin.IsEscWarningOpen = false; // Просто скрываем панель управления, триггер защиты остается активен!
                GUI.backgroundColor = Color.white;
                GUI.FocusWindow(-1);

                Plugin.Log.LogInfo("[Diorama GUI] Игрок выбрал Keep Editing. Панель скрыта, защита начеку.");
            }
            GUI.backgroundColor = Color.white; // Гарантированный сброс цвета для остальных окон мода

            // Позволяет перетаскивать окно мышкой за верхнюю панель
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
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
