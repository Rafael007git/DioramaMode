using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaLoader
    {
        public static void LoadSpecificScene(string filePath)
        {
            Plugin.Log.LogWarning($"[Diorama] Запуск процесса загрузки диорамы: {Path.GetFileName(filePath)}");

            if (!File.Exists(filePath))
            {
                Plugin.Log.LogError($"[Diorama] Ошибка: Указанный файл не существует на диске! {filePath}");
                return;
            }

            // Мягко сбрасываем выделение гизмо игры перед загрузкой сцены
            try
            {
                var gizmoManagerType = AccessTools.TypeByName("TransformGizmo");
                var gizmoInstanceField = AccessTools.Field(gizmoManagerType, "transformGizmo_");
                var gizmoInstance = gizmoInstanceField?.GetValue(null);
                if (gizmoInstance != null)
                {
                    AccessTools.Method(gizmoManagerType, "ClearGroup")?.Invoke(gizmoInstance, null);
                }
            }
            catch { }

            try
            {
                string[] lines = File.ReadAllLines(filePath);
                List<FurnitureSaveData> fileFurnitures = new List<FurnitureSaveData>();

                string currentCharName = "";
                Vector3 charPos = Vector3.zero;
                Quaternion charRot = Quaternion.identity;
                Dictionary<string, BoneSaveData> currentBones = new Dictionary<string, BoneSaveData>();

                string fName = "";
                float fx = 0, fy = 0, fz = 0;
                float frx = 0, fry = 0, frz = 0, frw = 1;

                string boneName = "";
                float lx = 0, ly = 0, lz = 0;
                float rx = 0, ry = 0, rz = 0, rw = 1;

                bool insideFurnitureBlock = false;

                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    if (line.Contains("\"furnitures\":")) { insideFurnitureBlock = true; continue; }
                    if (line.Contains("\"characters\":")) { insideFurnitureBlock = false; continue; }

                    // === ПАРСИНГ МЕБЕЛИ ===
                    if (insideFurnitureBlock)
                    {
                        if (line.Contains("\"assetName\":")) fName = ExtractString(line);
                        else if (line.Contains("\"posX\":")) fx = ExtractFloat(line);
                        else if (line.Contains("\"posY\":")) fy = ExtractFloat(line);
                        else if (line.Contains("\"posZ\":")) fz = ExtractFloat(line);
                        else if (line.Contains("\"rotX\":")) frx = ExtractFloat(line);
                        else if (line.Contains("\"rotY\":")) fry = ExtractFloat(line);
                        else if (line.Contains("\"rotZ\":")) frz = ExtractFloat(line);
                        else if (line.Contains("\"rotW\":"))
                        {
                            frw = ExtractFloat(line);
                            if (!string.IsNullOrEmpty(fName))
                            {
                                fileFurnitures.Add(new FurnitureSaveData
                                {
                                    assetName = fName,
                                    posX = fx,
                                    posY = fy,
                                    posZ = fz,
                                    rotX = frx,
                                    rotY = fry,
                                    rotZ = frz,
                                    rotW = frw
                                });
                            }
                        }
                        continue;
                    }

                    // === ПАРСИНГ ПЕРСОНАЖЕЙ ===
                    if (line.Contains("\"characterName\":"))
                    {
                        currentCharName = ExtractString(line);
                        currentBones.Clear();
                    }
                    else if (line.Contains("\"posX\":") && !line.Contains("localPos")) charPos.x = ExtractFloat(line);
                    else if (line.Contains("\"posY\":") && !line.Contains("localPos")) charPos.y = ExtractFloat(line);
                    else if (line.Contains("\"posZ\":") && !line.Contains("localPos")) charPos.z = ExtractFloat(line);
                    else if (line.Contains("\"rotX\":") && !line.Contains("localRot")) charRot.x = ExtractFloat(line);
                    else if (line.Contains("\"rotY\":") && !line.Contains("localRot")) charRot.y = ExtractFloat(line);
                    else if (line.Contains("\"rotZ\":") && !line.Contains("localRot")) charRot.z = ExtractFloat(line);
                    else if (line.Contains("\"rotW\":") && !line.Contains("localRot")) charRot.w = ExtractFloat(line);

                    else if (line.Contains("\"boneName\":")) boneName = ExtractString(line);
                    else if (line.Contains("\"localPosX\":")) lx = ExtractFloat(line);
                    else if (line.Contains("\"localPosY\":")) ly = ExtractFloat(line);
                    else if (line.Contains("\"localPosZ\":")) lz = ExtractFloat(line);
                    else if (line.Contains("\"localRotX\":")) rx = ExtractFloat(line);
                    else if (line.Contains("\"localRotY\":")) ry = ExtractFloat(line);
                    else if (line.Contains("\"localRotZ\":")) rz = ExtractFloat(line);
                    else if (line.Contains("\"localRotW\":"))
                    {
                        rw = ExtractFloat(line);
                        if (!string.IsNullOrEmpty(boneName))
                        {
                            // Индексатор страхует от дубликатов на 100%
                            currentBones[boneName] = new BoneSaveData
                            {
                                boneName = boneName,
                                localPosX = lx,
                                localPosY = ly,
                                localPosZ = lz,
                                localRotX = rx,
                                localRotY = ry,
                                localRotZ = rz,
                                localRotW = rw
                            };
                        }
                    }
                    else if (line.StartsWith("]") && !string.IsNullOrEmpty(currentCharName))
                    {
                        ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                        currentCharName = "";
                    }
                }

                if (!string.IsNullOrEmpty(currentCharName))
                {
                    ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                }

                // Расставляем мебель и декор
                ApplyFurnitureDiorama(fileFurnitures);

                Plugin.Log.LogWarning("[Diorama] Загрузка диорамы полностью завершена!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА парсинга: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void ApplyFurnitureDiorama(List<FurnitureSaveData> furnituresList)
        {
            if (furnituresList.Count == 0) return;

            Plugin.Log.LogWarning($"[Diorama] Расстановка предметов обстановки. Всего в списке: {furnituresList.Count}");

            HashSet<string> sceneRegistry = new HashSet<string>();

            // Кэшируем стоящие на сцене объекты
            if (Global.code != null && Global.code.furnituresFolder != null)
            {
                for (int i = 0; i < Global.code.furnituresFolder.childCount; i++)
                {
                    Transform child = Global.code.furnituresFolder.GetChild(i);
                    if (child == null) continue;

                    float px = Mathf.Round(child.position.x * 10f) / 10f;
                    float py = Mathf.Round(child.position.y * 10f) / 10f;
                    float pz = Mathf.Round(child.position.z * 10f) / 10f;
                    float rx = Mathf.Round(child.eulerAngles.x);
                    float ry = Mathf.Round(child.eulerAngles.y);
                    float rz = Mathf.Round(child.eulerAngles.z);

                    string key = $"{child.gameObject.name}@{px}_{py}_{pz}_rot_{rx}_{ry}_{rz}";
                    if (!sceneRegistry.Contains(key)) sceneRegistry.Add(key);
                }
            }

            // Проверяем и спавним
            foreach (FurnitureSaveData fData in furnituresList)
            {
                Vector3 targetPos = new Vector3(fData.posX, fData.posY, fData.posZ);
                Quaternion targetRot = new Quaternion(fData.rotX, fData.rotY, fData.rotZ, fData.rotW);
                Vector3 targetAngles = targetRot.eulerAngles;

                float fX = Mathf.Round(fData.posX * 10f) / 10f;
                float fY = Mathf.Round(fData.posY * 10f) / 10f;
                float fZ = Mathf.Round(fData.posZ * 10f) / 10f;
                float rX = Mathf.Round(targetAngles.x);
                float rY = Mathf.Round(targetAngles.y);
                float rZ = Mathf.Round(targetAngles.z);

                string key1 = $"{fData.assetName}@{fX}_{fY}_{fZ}_rot_{rX}_{rY}_{rZ}";
                string key2 = $"{fData.assetName}(Clone)@{fX}_{fY}_{fZ}_rot_{rX}_{rY}_{rZ}";

                if (sceneRegistry.Contains(key1) || sceneRegistry.Contains(key2))
                {
                    Plugin.Log.LogInfo($"[Diorama] Предмет '{fData.assetName}' уже существует. Пропуск.");
                    continue;
                }

                // Официальный спавн через все здания/декор игры
                if (RM.code != null && RM.code.allBuildings != null)
                {
                    Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                    if (prefab != null)
                    {
                        Transform newFurniture = UnityEngine.Object.Instantiate<Transform>(prefab, targetPos, targetRot);
                        newFurniture.name = fData.assetName;

                        if (Global.code != null && Global.code.furnituresFolder != null)
                        {
                            newFurniture.SetParent(Global.code.furnituresFolder);
                        }

                        if (Global.code != null && Global.code.allBuildings != null)
                        {
                            Global.code.allBuildings.AddItemDifferentObject(newFurniture);
                        }

                        Plugin.Log.LogWarning($"[Diorama] Воссоздан декор/мебель: {fData.assetName}");
                    }
                }
            }
        }

        private static void ApplyCharacterDiorama(string charName, Vector3 pos, Quaternion rot, Dictionary<string, BoneSaveData> boneDict)
        {
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();
            GameObject targetChar = null;

            foreach (GameObject obj in allObjects)
            {
                if (obj != null && obj.name == charName && obj.GetComponent<CharacterCustomization>() != null)
                {
                    targetChar = obj;
                    break;
                }
            }

            if (targetChar != null)
            {
                Plugin.Log.LogWarning($"[Diorama] Восстановление позы для: {targetChar.name} (Костей в буфере: {boneDict.Count})");

                UIFreePose freePoseUI = UnityEngine.Object.FindObjectOfType<UIFreePose>();
                if (freePoseUI != null)
                {
                    Traverse.Create(freePoseUI).Field("originalPos").SetValue(pos);

                    // Усыпляем внешние гизмо-контроллеры мода поз
                    freePoseUI.LetRuntimeTransformSleep();
                }

                // Перемещаем корневой объект персонажа строго в мировые координаты диорамы
                targetChar.transform.position = pos;
                targetChar.transform.rotation = rot;

                CharacterCustomization component = targetChar.GetComponent<CharacterCustomization>();
                if (component != null && component.anim != null && RM.code != null)
                {
                    // 1. Включаем скорость Аниматора на максимум, чтобы он согласился принять команду обновления
                    component.anim.enabled = true;
                    component.anim.speed = 1f;

                    // Переключаем аватар на дефолтный статичный, как в PoseButtonClicked
                    component.anim.avatar = RM.code.genericAvatar;

                    // 2. Применяем наши 186 чистых анатомических костей (вращения суставов)
                    ApplyBonesRecursively(targetChar.transform, boneDict);

                    // 3. БРОНЕБОЙНЫЙ ПИНОК: Насильно заставляем Unity пересчитать и зафиксировать позу костей прямо сейчас!
                    component.anim.Update(0f);

                    // 4. Замораживаем скорость аниматора обратно в 0, чтобы поза не сбрасывалась игрой
                    component.anim.speed = 0f;
                }

                // Очищаем стандартную группу выделения гизмо, чтобы убрать возможные лаги выделения костей
                try
                {
                    var gizmoManagerType = HarmonyLib.AccessTools.TypeByName("TransformGizmo");
                    var gizmoInstanceField = HarmonyLib.AccessTools.Field(gizmoManagerType, "transformGizmo_");
                    var gizmoInstance = gizmoInstanceField?.GetValue(null);
                    if (gizmoInstance != null)
                    {
                        HarmonyLib.AccessTools.Method(gizmoManagerType, "ClearGroup")?.Invoke(gizmoInstance, null);
                    }
                }
                catch { }

                Plugin.Log.LogInfo($"[Diorama] Скелет персонажа {targetChar.name} успешно зафиксирован в рантайме!");
            }
        }

        private static void ApplyBonesRecursively(Transform currentTransform, Dictionary<string, BoneSaveData> boneDict)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            if (boneDict.ContainsKey(name))
            {
                BoneSaveData b = boneDict[name];
                Quaternion targetRot = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);

                // ТОЧЕЧНАЯ ДИАГНОСТИКА: Следим за правой рукой суккуба (или тазом), чтобы понять физику затыка
                bool isTrackedBone = name == "rShldrBend" || name == "hip";

                if (isTrackedBone)
                {
                    Plugin.Log.LogInfo($"[DioramaAnatomy] Кость '{name}': ДО загрузки localRotation = {currentTransform.localRotation.eulerAngles} | Из файла должно быть = {targetRot.eulerAngles}");
                }

                if (name == "hip")
                {
                    currentTransform.localPosition = Vector3.zero;
                    currentTransform.localPosition = new Vector3(b.localPosX, b.localPosY, b.localPosZ);
                    currentTransform.localRotation = targetRot;
                }
                else
                {
                    // Применяем вращение сустава из диорамы
                    currentTransform.localRotation = targetRot;
                }

                // Проверяем состояние СРАЗУ после инъекции в этом же кадре
                if (isTrackedBone)
                {
                    Plugin.Log.LogInfo($"[DioramaAnatomy] Кость '{name}': ПОСЛЕ загрузки localRotation = {currentTransform.localRotation.eulerAngles}");
                }
            }

            // Рекурсивно спускаемся вниз к пальцам и конечностям
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                ApplyBonesRecursively(currentTransform.GetChild(i), boneDict);
            }
        }

        private static string ExtractString(string line)
        {
            int firstQuote = line.IndexOf(':', line.IndexOf('"') + 1) + 1;
            int start = line.IndexOf('"', firstQuote);
            int end = line.LastIndexOf('"');
            if (start != -1 && end != -1 && end > start) return line.Substring(start + 1, end - start - 1);
            return "";
        }

        private static float ExtractFloat(string line)
        {
            int colon = line.IndexOf(':');
            if (colon == -1) return 0f;
            string valStr = line.Substring(colon + 1).Replace(",", "").Replace("\"", "").Trim();
            if (valStr.EndsWith(",")) valStr = valStr.Substring(0, valStr.Length - 1);

            float result;
            if (float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return result;
            return 0f;
        }
    }
}
