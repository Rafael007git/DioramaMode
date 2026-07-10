using HarmonyLib;
using RuntimeGizmos;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaState
    {
        public static bool IsFreePoseWindowOpen = false;
        public static Rect WindowRect = new Rect(20, 20, 220, 170);
        public static bool IsSelectFileWindowOpen = false;
        public static Rect FileWindowRect = new Rect(250, 20, 390, 420);
        public static Rect EscWarningRect = new Rect(300, 200, 280, 140);
        public static List<string> AvailableFiles = new List<string>();
        public static Vector2 ScrollPosition = Vector2.zero;
        public static Dictionary<string, Texture2D> LoadedPreviews = new Dictionary<string, Texture2D>();
        public static bool IncludeFurniture = true;
        public static bool FreePlacement = false;

        public static Dictionary<string, Dictionary<string, BoneSaveData>> ActiveDioramaPoses = new Dictionary<string, Dictionary<string, BoneSaveData>>();
        public static Dictionary<string, Vector3> CharacterTargetPositions = new Dictionary<string, Vector3>();
        public static Dictionary<string, Quaternion> CharacterTargetRotations = new Dictionary<string, Quaternion>();

        public static bool IsPlacingPreview = false;
        public static List<FurnitureSaveData> PendingFurnitures = new List<FurnitureSaveData>();
        public static List<CharacterSaveData> PendingCharacters = new List<CharacterSaveData>();
    }

    // === ХАРМОНИ ПАТЧИ ДЛЯ ОТСЛЕЖИВАНИЯ СОСТОЯНИЯ ИГРЫ ===

    [HarmonyPatch(typeof(UIFreePose), "Open")]
    public class FreePoseOpenPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.FreePoseTimer = 0f;
            Plugin.IsEscWarningOpen = false;
            Plugin.IsProtectionArmed = false; // Сброс триггера защиты для новой сессии

            // СЮДА БОЛЬШЕ НЕ ДОБАВЛЯЕМ создание DioramaUiManager! 
            // Родной интерфейс подхватится сам из Plugin.cs через OnGUI()

            Plugin.Log.LogInfo("[Diorama] Режим Free Pose открыт. Защита перезапущена.");
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(UIFreePose __instance)
        {
            // Если окно предупреждения открыто и игрок принимает решение в GUI — блокируем Close() игры
            if (Plugin.IsEscWarningOpen)
            {
                return false;
            }

            // === ОСОЗНАННЫЙ ВЫХОД ===
            // СЮДА БОЛЬШЕ НЕ ДОБАВЛЯЕМ уничтожение DioramaUiManager!

            // Чистая финализация буферов из стабильной версии 0.2.0
            DioramaState.ActiveDioramaPoses.Clear();
            DioramaState.CharacterTargetPositions.Clear();
            DioramaState.CharacterTargetRotations.Clear();
            Plugin.Log.LogInfo("[Diorama] Оперативная память LateUpdate-буферов успешно очищена при выходе.");

            DioramaState.IsFreePoseWindowOpen = false;
            DioramaState.IsSelectFileWindowOpen = false;

            // Разморозка персонажей через Хелпер
            CharacterCustomization[] allChars = UnityEngine.Object.FindObjectsOfType<CharacterCustomization>();
            foreach (var character in allChars)
            {
                if (character != null)
                {
                    DioramaFreezeHelper helper = character.GetComponent<DioramaFreezeHelper>();
                    if (helper != null) helper.Thaw();
                }
            }

            Plugin.FreePoseTimer = 0f;

            if (DioramaController.Instance != null)
            {
                DioramaController.Instance.enabled = false;
                DioramaController.Instance.enabled = true;
            }
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose успешно закрыт.");

            return true; // Разрешаем оригинальному Close() игры выполниться штатно
        }
    }

    // === АБСОЛЮТНЫЙ РУБЕЖ: КРАЖА КЛАВИШИ ESC У ДВИЖКА GAME ===
    [HarmonyPatch(typeof(Input), "GetKeyDown", new Type[] { typeof(KeyCode) })]
    public class UnityInputInterceptorPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(KeyCode key, ref bool __result)
        {
            // Если игрок жмет Escape, режим активен и защита была взведена в Update()
            if (key == KeyCode.Escape && DioramaState.IsFreePoseWindowOpen && Plugin.IsProtectionArmed)
            {
                if (!Plugin.IsEscWarningOpen)
                {
                    Plugin.IsEscWarningOpen = true;
                    Plugin.Log.LogWarning($"[Diorama Защита] Клавиша Esc успешно перехвачена! Открываем окно.");
                }

                // ОБМАНЫВАЕМ ИГРУ: Говорим оригинальному коду игры, что Esc не нажимался
                __result = false;
                return false; // Полностью блокируем стандартную обработку GetKeyDown в Unity для этого кадра
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "ToggleSelectors")]
    public class DioramaToggleSelectorsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(UIFreePose __instance)
        {
            if (__instance.selectedCharacter != null)
            {
                Animator anim = __instance.selectedCharacter.GetComponent<Animator>();
                if (DioramaState.ActiveDioramaPoses.Count == 0)
                {
                    if (anim != null && anim.speed > 0f)
                    {
                        anim.speed = 0f;
                        anim.applyRootMotion = false;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(TransformGizmo), "LateUpdate")]
    public class DioramaGizmoLateUpdatePatch
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        public static void Postfix()
        {
            return;
        }
    }
}
