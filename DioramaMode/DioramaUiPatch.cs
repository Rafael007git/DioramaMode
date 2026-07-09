using HarmonyLib;
using RuntimeGizmos;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaState
    {
        public static bool IsFreePoseWindowOpen = false;
        public static Rect WindowRect = new Rect(20, 20, 220, 150);
        public static bool IsSelectFileWindowOpen = false;
        public static Rect FileWindowRect = new Rect(250, 20, 390, 400);
        public static List<string> AvailableFiles = new List<string>();
        public static Vector2 ScrollPosition = Vector2.zero;
        public static Dictionary<string, Texture2D> LoadedPreviews = new Dictionary<string, Texture2D>();
        public static bool IncludeFurniture = true; // По умолчанию включено
        public static bool FreePlacement = false; // По умолчанию выключено

        // Хранилище активной позы: ИмяПерсонажа -> (ИмяКости -> ДанныеКости)
        public static Dictionary<string, Dictionary<string, BoneSaveData>> ActiveDioramaPoses = new Dictionary<string, Dictionary<string, BoneSaveData>>();

        // Мировые координаты тел из диорамы: ИмяПерсонажа -> Позиция/Ротация
        public static Dictionary<string, Vector3> CharacterTargetPositions = new Dictionary<string, Vector3>();
        public static Dictionary<string, Quaternion> CharacterTargetRotations = new Dictionary<string, Quaternion>();

        public static bool IsPlacingPreview = false; // Активен ли режим расстановки мышкой
        public static List<FurnitureSaveData> PendingFurnitures = new List<FurnitureSaveData>();
        public static List<CharacterSaveData> PendingCharacters = new List<CharacterSaveData>();
    }

    [HarmonyPatch(typeof(UIFreePose), "Open")]
    public class FreePoseOpenPatch
    {
        [HarmonyPatch(typeof(UIFreePose), "Open")]
        [HarmonyPostfix]
        public static void Postfix()
        {
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.FreePoseTimer = 0f; // Обнуляем таймер защиты при старте сессии
            Plugin.IsEscWarningOpen = false;
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose открыт. Таймер защиты запущен.");
        }
    }


    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            // Если таймер натикал больше, чем указано в конфиге, и окно предупреждения еще не открыто
            if (Plugin.FreePoseTimer > Plugin.TimeBeforeProtection.Value)
            {
                // Если игрок нажал именно клавишу Escape (а не кликнул кнопку закрытия в GUI, если она есть)
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    // Включаем наше GUI окно предупреждения
                    Plugin.IsEscWarningOpen = true;

                    Plugin.Log.LogWarning($"[Diorama Защита] Перехвачено нажатие Esc! Время сессии: {Plugin.FreePoseTimer:F1} сек. Закрытие заблокировано.");

                    return false; // ИНТЕРЕСНЫЙ МАНЕВР: возвращаем false, полностью блокируя закрытие Free Pose игры!
                }
            }

            // === КРИТИЧЕСКИЙ ФИКС: Если проверка пройдена (или нажали "Yes"), очищаем буферы ===
            DioramaState.ActiveDioramaPoses.Clear();
            DioramaState.CharacterTargetPositions.Clear();
            DioramaState.CharacterTargetRotations.Clear();
            Plugin.Log.LogInfo("[Diorama] Оперативная память LateUpdate-буферов успешно очищена при выходе.");

            DioramaState.IsFreePoseWindowOpen = false;
            DioramaState.IsSelectFileWindowOpen = false;

            // Автоматическая разморозка при выходе
            CharacterCustomization[] allChars = UnityEngine.Object.FindObjectsOfType<CharacterCustomization>();
            foreach (var character in allChars)
            {
                if (character != null)
                {
                    DioramaFreezeHelper helper = character.GetComponent<DioramaFreezeHelper>();
                    if (helper != null) helper.Thaw();
                }
            }

            // Сбрасываем таймер сессии для следующего раза
            Plugin.FreePoseTimer = 0f;

            if (DioramaController.Instance != null)
            {
                DioramaController.Instance.enabled = false;
                DioramaController.Instance.enabled = true;
            }
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose закрыт. Интерфейс Диорамы скрыт.");

            return true; // Разрешаем игре закрыть интерфейс штатно
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "ToggleSelectors")]
    public class DioramaToggleSelectorsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(UIFreePose __instance)
        {
            // Проверяем, выбран ли персонаж
            if (__instance.selectedCharacter != null)
            {
                string charName = __instance.selectedCharacter.name;
                float currentY = __instance.selectedCharacter.position.y;

                Animator anim = __instance.selectedCharacter.GetComponent<Animator>();
                float animSpeed = anim != null ? anim.speed : -1f;

                // Логируем КАЖДОЕ переключение персонажа мышкой в интерфейсе
                Plugin.Log.LogWarning($"[Diorama ДИАГНОСТИКА КЛИКА] Выбран персонаж: {charName}. Текущая высота Y = {currentY:F3}. Скорость аниматора игры = {animSpeed:F1}");

                // Если мы уже нажали Relax (буферы пусты), защищаем персонажа от "пробуждения" игрой
                if (DioramaState.ActiveDioramaPoses.Count == 0)
                {
                    if (anim != null && anim.speed > 0f)
                    {
                        anim.speed = 0f;
                        anim.applyRootMotion = false;

                        // Фиксируем высоту ПОСЛЕ принудительного усыпления
                        float postY = __instance.selectedCharacter.position.y;

                        Plugin.Log.LogError($"[Diorama ЗАЩИТА] Игра попыталась разбудить {charName}! Аниматор принудительно усыплен (speed=0). Высота до усыпления: {currentY:F3}, после: {postY:F3}");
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
            // ВРЕМЕННАЯ ЗАГЛУШКА ДЛЯ БУДУЩИХ ФУНКЦИЙ СХРАНЕНИЯ (ВЕРСИЯ 0.2.0+)
            // Сейчас метод просто возвращает управление, не мешая левитации персонажей,
            // так как буферы позиций очищаются сразу при спавне.
            return;
        }
    }


}