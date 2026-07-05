using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace DioramaMode
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.lorifel007.dioramamode";
        public const string PluginName = "Diorama Mode (Scene Save and Load)";
        public const string PluginVersion = "1.0.0";

        // Статическое поле для доступа к логам из любого класса мода
        public static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();

            Log.LogInfo($"{PluginName} успешно инициализирован!");

            // Автоматически создаем наш контроллер Диорамы в памяти игры при старте плагина
            GameObject controllerObj = new GameObject("Diorama_Global_Controller");
            controllerObj.AddComponent<DioramaController>();
            DontDestroyOnLoad(controllerObj); // Запрещаем Unity удалять его при сменах сцен
        }
    }
}
