using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    // === СТРУКТУРЫ ДАННЫХ ДЛЯ JSON-СЕРИАЛИЗАЦИИ ===
    [Serializable]
    public class DioramaSceneData
    {
        public string sceneName;
        public string saveTime;
        public List<FurnitureSaveData> furnitures = new List<FurnitureSaveData>();
        public List<CharacterSaveData> characters = new List<CharacterSaveData>();
    }

    [Serializable]
    public class FurnitureSaveData
    {
        public string assetName;
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
    }

    [Serializable]
    public class BoneSaveData
    {
        public string boneName;
        public float localPosX, localPosY, localPosZ;
        public float localRotX, localRotY, localRotZ, localRotW;
    }

    [Serializable]
    public class CharacterSaveData
    {
        public string characterName;
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
        public List<BoneSaveData> bones = new List<BoneSaveData>();
    }

    // === ГЛАВНЫЙ КЛАСС СКАНИРОВАНИЯ И ЗАПИСИ ===
    public class DioramaSerializer
    {
        public static void CaptureAndSaveScene(Vector3 centerPoint, float radius)
        {
            Plugin.Log.LogWarning($"[Diorama] Начало сканирования области. Центр: {centerPoint}, Радиус: {radius} м.");

            DioramaSceneData sceneData = new DioramaSceneData();
            sceneData.sceneName = $"Diorama_{DateTime.Now:yyyyMMdd_HHmmss}";
            sceneData.saveTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            // Находим все объекты на сцене хаба
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject obj in allObjects)
            {
                if (obj == null) continue;

                // Проверяем, попадает ли объект в радиус нашего зеленого круга
                float distance = Vector3.Distance(centerPoint, obj.transform.position);
                if (distance > radius) continue;

                // === АКТУАЛЬНЫЙ СБОР МЕБЕЛИ И ДЕКОРА ===
                // Сканируем строго официальную папку расставленных предметов игры
                bool isPlayerPlacedItem = (Global.code != null && Global.code.furnituresFolder != null) &&
                                          (obj.transform.parent == Global.code.furnituresFolder);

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

                // === АКТУАЛЬНЫЙ СБОР ПЕРСОНАЖЕЙ (СУККУБОВ) ===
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

                    // Запускаем рекурсивный анатомический обход костей
                    GetBonesRecursively(obj.transform, cData.bones);

                    sceneData.characters.Add(cData);
                    Plugin.Log.LogWarning($"[Diorama] В диораму добавлен персонаж: {obj.name} (Записано биологических костей: {cData.bones.Count})");
                }
            }
            // === КОРРЕКТНОЕ ТЕКСТОВОЕ СОХРАНЕНИЕ НА ДИСК ===
            try
            {
                string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                string filePath = Path.Combine(directoryPath, $"{sceneData.sceneName}.json");

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"sceneName\": \"{sceneData.sceneName}\",");
                sb.AppendLine($"  \"saveTime\": \"{sceneData.saveTime}\",");

                // Запись мебели и декора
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

                // Запись персонажей и их костей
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

                File.WriteAllText(filePath, sb.ToString());
                Plugin.Log.LogWarning($"[Diorama] ЖЕЛЕЗНОЕ СОХРАНЕНИЕ УСПЕШНО! Файл записан: {filePath}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА записи файла сцены: {ex.Message}");
            }
        } // Конец метода CaptureAndSaveScene
        /// <summary>
        /// Сверхчистый анатомический сканер по жесткому эталонному словарю костей
        /// </summary>
        private static void GetBonesRecursively(Transform currentTransform, List<BoneSaveData> boneList)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            // Сверяемся с внешним файлом констант DioramaConstants.cs
            // Корни компаньонок пропускаем по вхождению ключевого слова Companion
            bool isAnatomyBone = DioramaConstants.AnatomyBoneRegistry.Contains(name) || name.Contains("Companion");

            if (isAnatomyBone)
            {
                BoneSaveData bData = new BoneSaveData
                {
                    boneName = name,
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

            // Бескомпромиссно спускаемся по иерархии Unity к дочерним объектам
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                GetBonesRecursively(currentTransform.GetChild(i), boneList);
            }
        }
    } // Конец класса DioramaSerializer
} // Конец namespace
