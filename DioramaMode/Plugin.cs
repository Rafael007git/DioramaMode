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
        public const string PluginVersion = "0.0.2";

        public static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();
            Log.LogInfo($"{PluginName} успешно инициализирован!");

            GameObject controllerObj = new GameObject("Diorama_Global_Controller");
            controllerObj.AddComponent<DioramaController>();
            DontDestroyOnLoad(controllerObj);
        }

        private void OnGUI()
        {
            if (DioramaState.IsFreePoseWindowOpen)
            {
                DioramaState.WindowRect = GUILayout.Window(999, DioramaState.WindowRect, DrawDioramaWindow, "Diorama Mode");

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

            if (GUILayout.Button("Save Scene", GUILayout.Height(35)))
            {
                if (DioramaController.Instance != null)
                {
                    DioramaController.Instance.StartSceneSaveMode();
                }
            }

            GUILayout.Space(8);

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
            GUI.DragWindow(new Rect(0, 0, 380, 20));
            GUILayout.Space(5);

            if (GUILayout.Button("Refresh List", GUILayout.Height(25)))
            {
                RefreshSaveFilesList();
            }

            GUILayout.Space(5);

            DioramaState.ScrollPosition = GUILayout.BeginScrollView(DioramaState.ScrollPosition, GUILayout.Width(360), GUILayout.Height(320));

            if (DioramaState.AvailableFiles.Count == 0)
            {
                GUILayout.Label("No diorama scenes found in DioramaSaves/ folder.");
            }
            else
            {
                foreach (string fullPath in DioramaState.AvailableFiles)
                {
                    string fileName = Path.GetFileName(fullPath);
                    string displayName = fileName.Replace(".json", "");

                    GUILayout.BeginHorizontal(GUI.skin.box);

                    if (DioramaState.LoadedPreviews.TryGetValue(fileName, out Texture2D previewTex) && previewTex != null)
                    {
                        GUILayout.Label(previewTex, GUILayout.Width(60), GUILayout.Height(60));
                    }
                    else
                    {
                        GUILayout.Box("No Pic", GUILayout.Width(60), GUILayout.Height(60));
                    }

                    GUILayout.Space(10);

                    GUILayout.BeginVertical();
                    GUILayout.Label(displayName, GUILayout.Width(200));
                    GUILayout.Space(5);

                    if (GUILayout.Button("Load Scene", GUILayout.Width(80), GUILayout.Height(25)))
                    {
                        Log.LogWarning($"[Diorama] Запрос на загрузку файла: {fileName}");
                        DioramaLoader.LoadSpecificScene(fullPath);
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

            string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");
            if (Directory.Exists(directoryPath))
            {
                string[] files = Directory.GetFiles(directoryPath, "*.json");
                Array.Sort(files);
                Array.Reverse(files);
                DioramaState.AvailableFiles.AddRange(files);

                foreach (string jsonPath in files)
                {
                    string fileName = Path.GetFileName(jsonPath);
                    string pngPath = jsonPath.Replace(".json", ".png");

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
