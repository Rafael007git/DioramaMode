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

                // ИДЕАЛЬНЫЙ СБОР МЕБЕЛИ И ДЕКОРА
                // Проверяем, принадлежит ли объект официальной папке расставленных предметов
                bool isPlayerPlacedItem = obj.transform.parent == Global.code.furnituresFolder;

                if (isPlayerPlacedItem && obj.name != "All")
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
                    Plugin.Log.LogInfo($"[Diorama] В диораму добавлен объект обстановки: {obj.name}");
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

            // 2. Сохраняем собранные данные (Ручная отказоустойчивая сборка JSON)
            try
            {
                string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                string filePath = Path.Combine(directoryPath, $"{sceneData.sceneName}.json");

                // Генерируем JSON-текст вручную, чтобы обойти баги JsonUtility с List<>
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"sceneName\": \"{sceneData.sceneName}\",");
                sb.AppendLine($"  \"saveTime\": \"{sceneData.saveTime}\",");

                // Записываем мебель
                sb.AppendLine("  \"furnitures\": [");
                for (int i = 0; i < sceneData.furnitures.Count; i++)
                {
                    var f = sceneData.furnitures[i];
                    sb.AppendLine("    {");
                    sb.AppendLine($"      \"assetName\": \"{f.assetName}\",");
                    sb.AppendLine($"      \"posX\": {f.posX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"posY\": {f.posY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"posZ\": {f.posZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotX\": {f.rotX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotY\": {f.rotY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotZ\": {f.rotZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotW\": {f.rotW.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                    sb.Append("    }" + (i < sceneData.furnitures.Count - 1 ? "," : "") + "\r\n");
                }
                sb.AppendLine("  ],");

                // Записываем персонажей и кости
                sb.AppendLine("  \"characters\": [");
                for (int i = 0; i < sceneData.characters.Count; i++)
                {
                    var c = sceneData.characters[i];
                    sb.AppendLine("    {");
                    sb.AppendLine($"      \"characterName\": \"{c.characterName}\",");
                    sb.AppendLine($"      \"posX\": {c.posX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"posY\": {c.posY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"posZ\": {c.posZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotX\": {c.rotX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotY\": {c.rotY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotZ\": {c.rotZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.AppendLine($"      \"rotW\": {c.rotW.ToString(System.Globalization.CultureInfo.InvariantCulture)},");

                    sb.AppendLine("      \"bones\": [");
                    for (int j = 0; j < c.bones.Count; j++)
                    {
                        var b = c.bones[j];
                        sb.AppendLine("        {");
                        sb.AppendLine($"          \"boneName\": \"{b.boneName}\",");
                        sb.AppendLine($"          \"localPosX\": {b.localPosX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localPosY\": {b.localPosY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localPosZ\": {b.localPosZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localRotX\": {b.localRotX.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localRotY\": {b.localRotY.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localRotZ\": {b.localRotZ.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                        sb.AppendLine($"          \"localRotW\": {b.localRotW.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                        sb.Append("        }" + (j < c.bones.Count - 1 ? "," : "") + "\r\n");
                    }
                    sb.AppendLine("      ]");
                    sb.Append("    }" + (i < sceneData.characters.Count - 1 ? "," : "") + "\r\n");
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");

                // Записываем готовую строку на диск
                File.WriteAllText(filePath, sb.ToString());
                Plugin.Log.LogWarning($"[Diorama] ЖЕЛЕЗНОЕ СОХРАНЕНИЕ УСПЕШНО! Файл записан: {filePath}");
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
