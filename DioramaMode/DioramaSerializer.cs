using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaSerializer
    {
        public static void CaptureAndSaveScene(Vector3 centerPoint, float radius)
        {
            Plugin.Log.LogWarning($"[Diorama] Начало сканирования области. Центр: {centerPoint}, Радиус: {radius}");

            DioramaSceneData sceneData = new DioramaSceneData();
            sceneData.sceneName = $"Diorama_{DateTime.Now:yyyyMMdd_HHmmss}";
            sceneData.saveTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            // 1. Находим все объекты на сцене
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject obj in allObjects)
            {
                if (obj == null) continue;

                // Проверяем расстояние от центра круга до объекта
                float distance = Vector3.Distance(centerPoint, obj.transform.position);
                if (distance > radius) continue; // Объект вне круга — игнорируем

                // СБОР МЕБЕЛИ
                // Проверяем наличие компонента Furniture. Также исключаем системный объект "All"
                if (obj.GetComponent<Furniture>() != null && obj.name != "All")
                {
                    FurnitureSaveData fData = new FurnitureSaveData
                    {
                        assetName = obj.name,
                        posX = obj.transform.position.x,
                        posY = obj.transform.position.y,
                        posZ = obj.transform.position.z,
                        rotX = obj.transform.rotation.x,
                        rotY = obj.transform.rotation.y,
                        rotZ = obj.transform.rotation.z,
                        rotW = obj.transform.rotation.w
                    };
                    sceneData.furnitures.Add(fData);
                    Plugin.Log.LogInfo($"[Diorama] В диораму добавлена мебель: {obj.name}");
                }

                // СБОР СУККУБОВ / ПЕРСОНАЖЕЙ
                // В She Will Punish Me на персонажах всегда висит скрипт CharacterCustomization
                if (obj.GetComponent<CharacterCustomization>() != null)
                {
                    CharacterSaveData cData = new CharacterSaveData
                    {
                        characterName = obj.name,
                        posX = obj.transform.position.x,
                        posY = obj.transform.position.y,
                        posZ = obj.transform.position.z,
                        rotX = obj.transform.rotation.x,
                        rotY = obj.transform.rotation.y,
                        rotZ = obj.transform.rotation.z,
                        rotW = obj.transform.rotation.w
                    };

                    // Запускаем рекурсивный сбор всех костей этого персонажа
                    GetBonesRecursively(obj.transform, cData.bones);

                    sceneData.characters.Add(cData);
                    Plugin.Log.LogWarning($"[Diorama] В диораму добавлен персонаж: {obj.name} (Записано костей: {cData.bones.Count})");
                }
            }

            // 2. Сохраняем собранные данные в JSON файл
            try
            {
                // Сохраняем в папку игры в отдельную подпапку DioramaSaves
                string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                string filePath = Path.Combine(directoryPath, $"{sceneData.sceneName}.json");

                // Используем встроенный в Unity JsonUtility для сериализации
                string jsonString = JsonUtility.ToJson(sceneData, true);
                File.WriteAllText(filePath, jsonString);

                Plugin.Log.LogWarning($"[Diorama] УСПЕХ! Сцена успешно сохранена в файл: {filePath}");

                // === СЮДА МЫ СЛЕДУЮЩИМ ШАГОМ ДОБАВИМ СКРИНШОТ ПРЕВЬЮ ===
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА записи файла сцены: {ex.Message}");
            }
        }

        /// <summary>
        /// Рекурсивная функция обхода дерева костей Unity
        /// </summary>
        private static void GetBonesRecursively(Transform currentTransform, List<BoneSaveData> boneList)
        {
            if (currentTransform == null) return;

            // Мы пропускаем MeshRenderer-ы и саму геометрию одежды, нам нужны только кости (Transform-ы скелета)
            // Обычно кости не содержат компонентов Renderer
            if (currentTransform.GetComponent<Renderer>() == null)
            {
                BoneSaveData bData = new BoneSaveData
                {
                    boneName = currentTransform.name,
                    localPosX = currentTransform.localPosition.x,
                    localPosY = currentTransform.localPosition.y,
                    localPosZ = currentTransform.localPosition.z,
                    localRotX = currentTransform.localRotation.x,
                    localRotY = currentTransform.localRotation.y,
                    localRotZ = currentTransform.localRotation.z,
                    localRotW = currentTransform.localRotation.w
                };
                boneList.Add(bData);
            }

            // Рекурсивно идем вглубь по всем дочерним объектам (костям-детям)
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                GetBonesRecursively(currentTransform.GetChild(i), boneList);
            }
        }
    }
}
