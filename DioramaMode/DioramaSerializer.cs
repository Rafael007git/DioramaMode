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
            Plugin.Log.LogWarning($"[Diorama] Начало сканирования области. Центр: {centerPoint}, Радиус: {radius} м.");

            DioramaSceneData sceneData = new DioramaSceneData();
            sceneData.sceneName = $"Diorama_{DateTime.Now:yyyyMMdd_HHmmss}";
            sceneData.saveTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject obj in allObjects)
            {
                if (obj == null) continue;

                float distance = Vector3.Distance(centerPoint, obj.transform.position);
                if (distance > radius) continue;

                // Сбор мебели и декора из официальной папки игры
                bool isPlayerPlacedItem = (Global.code != null && Global.code.furnituresFolder != null) &&
                                          (obj.transform.parent == Global.code.furnituresFolder);

                if (isPlayerPlacedItem && obj.name != "All")
                {
                    sceneData.furnitures.Add(new FurnitureSaveData
                    {
                        assetName = obj.name,
                        posX = obj.transform.position.x,
                        posY = obj.transform.position.y,
                        posZ = obj.transform.position.z,
                        rotX = obj.transform.rotation.x,
                        rotY = obj.transform.rotation.y,
                        rotZ = obj.transform.rotation.z,
                        rotW = obj.transform.rotation.w
                    });
                    Plugin.Log.LogInfo($"[Diorama] В диораму добавлен предмет: {obj.name}");
                }

                // === АКТУАЛЬНЫЙ СБОР ПЕРСОНАЖЕЙ ===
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

                    // === ТОЧЕЧНЫЙ СКАНЕР ВСТРОЕННОГО СВЕТА ===
                    // Находим вообще все компоненты Light, которые разработчики спрятали внутри персонажа
                    Light[] internalLights = obj.GetComponentsInChildren<Light>(true);
                    foreach (Light light in internalLights)
                    {
                        // Выводим точное имя объекта со светом в консоль BepInEx красным/желтым цветом
                        Plugin.Log.LogError($"[Diorama Свет] Внутри скелета {obj.name} обнаружен огонек: \"{light.gameObject.name}\"");

                        // Сразу записываем его в список костей персонажа, притворяясь костью!
                        cData.bones.Add(new BoneSaveData
                        {
                            boneName = light.gameObject.name,
                            localPosX = light.transform.localPosition.x,
                            localPosY = light.transform.localPosition.y,
                            localPosZ = light.transform.localPosition.z,
                            localRotX = light.transform.localRotation.x,
                            localRotY = light.transform.localRotation.y,
                            localRotZ = light.transform.localRotation.z,
                            localRotW = light.transform.localRotation.w
                        });
                    }
                    // ========================================

                    // Создаем временный щит уникальности для текущего суккуба
                    HashSet<string> addedBonesShield = new HashSet<string>();

                    // Запускаем рекурсивный анатомический обход
                    GetBonesRecursively(obj.transform, cData.bones, addedBonesShield);

                    sceneData.characters.Add(cData);
                    Plugin.Log.LogWarning($"[Diorama] Записан персонаж: {obj.name} (Чистых биологических костей: {cData.bones.Count})");
                }
            }

            // Запись JSON на диск
            try
            {
                // Использование глобального безопасного пути
                string directoryPath = Plugin.SavesDirectory;

                string filePath = Path.Combine(directoryPath, $"{sceneData.sceneName}.json");
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"sceneName\": \"{sceneData.sceneName}\",");
                sb.AppendLine($"  \"saveTime\": \"{sceneData.saveTime}\",");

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
                Plugin.Log.LogWarning($"[Diorama] Диорама успешно сохранена в JSON: {filePath}");

                // === СОЗДАНИЕ ПРЕВЬЮ-СКРИНШОТА ИГРЫ ===
                try
                {
                    UIFreePose ui = UnityEngine.Object.FindObjectOfType<UIFreePose>();
                    if (ui != null && Global.code != null && Global.code.freeCamera != null)
                    {
                        Camera freeCam = Global.code.freeCamera.GetComponent<Camera>();
                        TakePhotos photoTaker = ui.GetComponent<TakePhotos>();
                        if (freeCam != null && photoTaker != null)
                        {
                            Texture2D screenshot = photoTaker.CameraCapture(freeCam, new Rect(0f, 0f, 300f, 300f), "");
                            if (screenshot != null)
                            {
                                byte[] bytes = screenshot.EncodeToPNG();
                                string imgPath = Path.Combine(Plugin.SavesDirectory, sceneData.sceneName + ".png");
                                File.WriteAllBytes(imgPath, bytes);
                                Plugin.Log.LogWarning($"[Diorama] Превью диорамы успешно сохранено: {imgPath}");
                                UnityEngine.Object.Destroy(screenshot);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"[Diorama Photo Error] {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama Serialize Error] Ошибка сохранения JSON: {ex.Message}");
            }
        }

        // Рекурсивный метод сбора костей персонажа
        private static void GetBonesRecursively(Transform current, List<BoneSaveData> bonesList, HashSet<string> shield)
        {
            if (current == null) return;

            // Если эта кость еще не была добавлена текущему персонажу
            if (!shield.Contains(current.name))
            {
                shield.Add(current.name);

                // Записываем её имя, локальную позицию и локальный поворот
                bonesList.Add(new BoneSaveData
                {
                    boneName = current.name,
                    localPosX = current.localPosition.x,
                    localPosY = current.localPosition.y,
                    localPosZ = current.localPosition.z,
                    localRotX = current.localRotation.x,
                    localRotY = current.localRotation.y,
                    localRotZ = current.localRotation.z,
                    localRotW = current.localRotation.w
                });
            }

            // Рекурсивно идем глубже по иерархии костей (анатомическому дереву)
            for (int i = 0; i < current.childCount; i++)
            {
                GetBonesRecursively(current.GetChild(i), bonesList, shield);
            }
        }
    } // Конец класса DioramaSerializer
} // Конец пространства имен DioramaMode
