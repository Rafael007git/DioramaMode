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
            Plugin.IsProtectionArmed = false; // Сброс триггера для новой сессии
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose открыт. Монолитная защита готова.");
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(UIFreePose __instance)
        {
            // === ОСОЗНАННЫЙ ВЫХОД ===
            DioramaState.ActiveDioramaPoses.Clear();
            DioramaState.CharacterTargetPositions.Clear();
            DioramaState.CharacterTargetRotations.Clear();

            DioramaState.IsFreePoseWindowOpen = false;
            DioramaState.IsSelectFileWindowOpen = false;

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
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose успешно закрыт через монолитное окно.");
            return true;
        }
    }

    // === КРАЖА КЛАВИШИ ESC У ИГРЫ ===
    [HarmonyPatch(typeof(Input), "GetKeyDown", new Type[] { typeof(KeyCode) })]
    public class UnityInputInterceptorPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(KeyCode key, ref bool __result)
        {
            // Если игрок жмет Escape, а защита уже взведена — просто полностью игнорируем нажатие!
            if (key == KeyCode.Escape && DioramaState.IsFreePoseWindowOpen && Plugin.IsProtectionArmed)
            {
                // Игра никогда не узнает о нажатии Esc, интерфейс не дернется, позы в абсолютной безопасности.
                __result = false;
                return false;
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

    // === ФИЧА: СПАВН КОМПАНИОНОК ПЕРЕД ВЗГЛЯДОМ СВОБОДНОЙ КАМЕРЫ ===
    [HarmonyPatch(typeof(UIFreePose), "AddCharacter")]
    public class FreePoseSpawnBeforeCameraPatch
    {
        [HarmonyPrefix]
        public static void Prefix(UIFreePose __instance, Transform character)
        {
            // Если это не главная героиня (игрок) и в конфиге активирован наш новый флаг
            if (character != Player.code.transform && Plugin.SpawnBeforeCamera.Value)
            {
                // Проверяем, существует ли свободная камера фоторежима на сцене
                if (Global.code != null && Global.code.freeCamera != null)
                {
                    Transform camTransform = Global.code.freeCamera.transform;

                    // Высчитываем точку в 3 метрах перед объективом свободной камеры
                    Vector3 viewTarget = camTransform.position + camTransform.forward * 3f;

                    // Ловушка высоты замка: чтобы девушка не заспавнилась в воздухе или под текстурами пола,
                    // мы принудительно приравниваем высоту Y к текущей высоте пола (координате игрока)
                    float floorY = Player.code.transform.position.y;
                    Vector3 safeSpawnPoint = new Vector3(viewTarget.x, floorY, viewTarget.z);

                    // ОБМАНЫВАЕМ ОРИГИНАЛЬНЫЙ МЕТОД ИГРЫ:
                    // Насильно перезаписываем поле originalPos вычисленной точкой взгляда.
                    // Игра прибавит к ней свой микро-рандом и заспавнит спутницу прямо перед вашими глазами!
                    Traverse.Create(__instance).Field("originalPos").SetValue(safeSpawnPoint);

                    Plugin.Log.LogInfo($"[Diorama Фича] Спавн перед камерой! Новая базовая точка: {safeSpawnPoint}. Игрок стоит на удалении.");
                }
            }
        }
    }

}
