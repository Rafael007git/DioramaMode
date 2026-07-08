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
        [HarmonyPostfix]
        public static void Postfix()
        {
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose открыт. Интерфейс Диорамы готов.");
        }
    }

    [HarmonyPatch(typeof(UIFreePose), "Close")]
    public class FreePoseClosePatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            // === КРИТИЧЕСКИЙ ФИКС: Очищаем буферы Диорамы при выходе из Free Pose ===
            // Это выгрузит позу из LateUpdate памяти и вернет управление ванильной игре!
            DioramaState.ActiveDioramaPoses.Clear();
            DioramaState.CharacterTargetPositions.Clear();
            DioramaState.CharacterTargetRotations.Clear();
            Plugin.Log.LogInfo("[Diorama] Оперативная память LateUpdate-буферов успешно очищена.");

            DioramaState.IsFreePoseWindowOpen = false;
            DioramaState.IsSelectFileWindowOpen = false;

            if (DioramaController.Instance != null)
            {
                DioramaController.Instance.enabled = false;
                DioramaController.Instance.enabled = true;
            }
            Plugin.Log.LogInfo("[Diorama] Режим Free Pose закрыт. Интерфейс Диорамы скрыт.");
        }
    }


    [HarmonyPatch(typeof(TransformGizmo), "LateUpdate")]
    public class DioramaGizmoLateUpdatePatch
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (!DioramaState.IsFreePoseWindowOpen || DioramaState.ActiveDioramaPoses.Count == 0) return;

            // 1. Находим игровой интерфейс свободных поз
            UIFreePose freePoseUI = Object.FindObjectOfType<UIFreePose>();
            Transform selectedCharTransform = null;
            if (freePoseUI != null)
            {
                // Считываем, какого персонажа сейчас выделил игрок для редактирования
                selectedCharTransform = freePoseUI.selectedCharacter;
            }

            GameObject[] allObjects = Object.FindObjectsOfType<GameObject>();

            foreach (GameObject obj in allObjects)
            {
                if (obj == null || obj.GetComponent<CharacterCustomization>() == null) continue;

                string charName = obj.name;

                // === КРИТИЧЕСКИЙ ФИКС: Пропускаем удержание позы, если персонаж сейчас РЕДАКТИРУЕТСЯ ===
                if (selectedCharTransform != null && selectedCharTransform == obj.transform)
                {
                    // Игрок крутит кости этого суккуба прямо сейчас! 
                    // Не мешаем ему и пропускаем жесткое удержание позы для этого кадра.
                    continue;
                }

                // Для всех остальных (невыделенных) персонажей продолжаем удерживать диораму
                if (DioramaState.CharacterTargetPositions.TryGetValue(charName, out Vector3 targetPos))
                {
                    obj.transform.position = targetPos;
                }
                if (DioramaState.CharacterTargetRotations.TryGetValue(charName, out Quaternion targetRot))
                {
                    obj.transform.rotation = targetRot;
                }

                if (DioramaState.ActiveDioramaPoses.TryGetValue(charName, out Dictionary<string, BoneSaveData> boneDict))
                {
                    ApplyBonesRecursivelyLate(obj.transform, boneDict);
                }
            }
        }

        private static void ApplyBonesRecursivelyLate(Transform currentTransform, Dictionary<string, BoneSaveData> boneDict)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            if (boneDict.ContainsKey(name))
            {
                BoneSaveData b = boneDict[name];

                // Используем наш особый раздел из справочника костей!
                if (DioramaConstants.PositionalObjectsRegistry.Contains(name))
                {
                    // Для таза и огоньков света восстанавливаем И позицию, И поворот
                    currentTransform.localPosition = new Vector3(b.localPosX, b.localPosY, b.localPosZ);
                    currentTransform.localRotation = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);
                }
                else
                {
                    // Для всех остальных биологических костей скелета восстанавливаем только поворот
                    currentTransform.localRotation = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);
                }
            }

            for (int i = 0; i < currentTransform.childCount; i++)
            {
                ApplyBonesRecursivelyLate(currentTransform.GetChild(i), boneDict);
            }
        }

    }

}