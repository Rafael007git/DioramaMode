using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using HarmonyLib;

namespace DioramaMode
{
    public class DioramaLoader
    {
        // Главный метод: принимает путь к файлу диорамы
        public static void LoadSpecificScene(string filePath)
        {
            Plugin.Log.LogWarning($"[Diorama] Запуск процесса загрузки диорамы: {Path.GetFileName(filePath)}");

            if (!File.Exists(filePath))
            {
                Plugin.Log.LogError($"[Diorama] Ошибка: Указанный файл не существует на диске! {filePath}");
                return;
            }

            // Мягко сбрасываем стандартное выделение гизмо игры, чтобы очистить экран от старых стрелочек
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

            // === ГЛАВНЫЙ ТЕКСТОВЫЙ ПАРСЕР JSON ===
            try
            {
                string[] lines = File.ReadAllLines(filePath);

                // Буферы для сбора данных
                List<FurnitureSaveData> fileFurnitures = new List<FurnitureSaveData>();

                string currentCharName = "";
                Vector3 charPos = Vector3.zero;
                Quaternion charRot = Quaternion.identity;
                Dictionary<string, BoneSaveData> currentBones = new Dictionary<string, BoneSaveData>();

                // Временные переменные для сборки мебели
                string fName = "";
                float fx = 0, fy = 0, fz = 0;
                float frx = 0, fry = 0, frz = 0, frw = 1;

                // Временные переменные для сборки костей скелета
                string boneName = "";
                float lx = 0, ly = 0, lz = 0;
                float rx = 0, ry = 0, rz = 0, rw = 1;

                bool insideFurnitureBlock = false;

                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    // Управляем контекстом блоков в JSON-тексте
                    if (line.Contains("\"furnitures\":")) { insideFurnitureBlock = true; continue; }
                    if (line.Contains("\"characters\":")) { insideFurnitureBlock = false; continue; }

                    // === ПАРСИНГ МЕБЕЛИ И ДЕКОРА ===
                    if (insideFurnitureBlock)
                    {
                        if (line.Contains("\"assetName\":")) fName = DioramaLoader.ExtractString(line);
                        else if (line.Contains("\"posX\":")) fx = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"posY\":")) fy = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"posZ\":")) fz = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotX\":")) frx = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotY\":")) fry = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotZ\":")) frz = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotW\":"))
                        {
                            frw = DioramaLoader.ExtractFloat(line);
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
                        continue; // Переходим к следующей строчке мебели
                    }
                    // === СТРОГО ТИПИЗИРОВАННЫЙ ПАРСЕР ПЕРСОНАЖЕЙ И КОСТЕЙ ===
                    if (!insideFurnitureBlock)
                    {
                        if (line.Contains("\"characterName\":"))
                        {
                            currentCharName = DioramaLoader.ExtractString(line);
                            currentBones.Clear(); // Чистим буфер под нового персонажа
                            Plugin.Log.LogInfo($"[DioramaParser] Начат разбор персонажа: {currentCharName}");
                        }
                        else if (line.Contains("\"posX\":") && !line.Contains("localPos")) charPos.x = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"posY\":") && !line.Contains("localPos")) charPos.y = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"posZ\":") && !line.Contains("localPos")) charPos.z = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotX\":") && !line.Contains("localRot")) charRot.x = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotY\":") && !line.Contains("localRot")) charRot.y = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotZ\":") && !line.Contains("localRot")) charRot.z = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"rotW\":") && !line.Contains("localRot")) charRot.w = DioramaLoader.ExtractFloat(line);

                        else if (line.Contains("\"boneName\":"))
                        {
                            // КЛЮЧЕВОЙ ИСПРАВЛЕННЫЙ ВЫЗОВ (Защита от CS8801)
                            boneName = DioramaLoader.ExtractString(line);

                            if (boneName == "rShldrBend" || line.Contains("rShldrBend"))
                            {
                                Plugin.Log.LogWarning($"[DioramaParser] СЫРАЯ СТРОКА: {line} | ВЫДЕЛЕННОЕ ИМЯ КОСТИ: '{boneName}'");
                            }
                        }
                        else if (line.Contains("\"localPosX\":")) lx = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"localPosY\":")) ly = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"localPosZ\":")) lz = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"localRotX\":")) rx = DioramaLoader.ExtractFloat(line); // Чистый фикс без Harmony спама!
                        else if (line.Contains("\"localRotY\":")) ry = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"localRotZ\":")) rz = DioramaLoader.ExtractFloat(line);
                        else if (line.Contains("\"localRotW\":"))
                        {
                            rw = DioramaLoader.ExtractFloat(line);

                            if (boneName == "rShldrBend")
                            {
                                Plugin.Log.LogWarning($"[DioramaParser] ДАННЫЕ ПЛЕЧА: RotW = {rw} | Сборка структуры кости...");
                            }

                            if (!string.IsNullOrEmpty(boneName))
                            {
                                BoneSaveData bData = new BoneSaveData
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

                                // Индексатор гарантирует отсутствие дубликатов в памяти
                                currentBones[boneName] = bData;
                            }
                        }
                        else if (line.StartsWith("]") && !string.IsNullOrEmpty(currentCharName))
                        {
                            Plugin.Log.LogWarning($"[DioramaParser] Цикл чтения завершен. Всего костей в буфере персонажа {currentCharName}: {currentBones.Count}");

                            int debugCount = 0;
                            foreach (string key in currentBones.Keys)
                            {
                                if (debugCount < 5)
                                {
                                    Plugin.Log.LogInfo($"[DioramaParser] УСПЕШНО прочитана кость: '{key}'");
                                    debugCount++;
                                }
                            }

                            // Буферизируем позу в LateUpdate хранилище
                            ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                            currentCharName = ""; // Сброс триггера
                        }
                    }
                }
                // Страховочный вызов на случай обрыва файла
                if (!string.IsNullOrEmpty(currentCharName))
                {
                    ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                }

                // Восстанавливаем обстановку (мебель и декор) после персонажей
                ApplyFurnitureDiorama(fileFurnitures);

                Plugin.Log.LogWarning("[Diorama] Загрузка диорамы полностью завершена!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА парсинга файла сцены: {ex.Message}\n{ex.StackTrace}");
            }
        } // Конец метода LoadSpecificScene

        private static void ApplyCharacterDiorama(string charName, Vector3 pos, Quaternion rot, Dictionary<string, BoneSaveData> boneDict)
        {
            Plugin.Log.LogWarning($"[Diorama] Автоматическая инъекция позы для {charName}... (Костей: {boneDict.Count})");

            UIFreePose freePoseUI = UnityEngine.Object.FindObjectOfType<UIFreePose>();
            if (freePoseUI != null)
            {
                // 1. Синхронизируем оригинальную позицию свободной камеры игры
                Traverse.Create(freePoseUI).Field("originalPos").SetValue(pos);

                // 2. Выбираем персонажа на сцене, чтобы игра поняла, кого мы хотим настроить
                GameObject targetObj = GameObject.Find(charName);
                if (targetObj != null)
                {
                    freePoseUI.selectedCharacter = targetObj.transform;
                }

                // 3. БРОНЕБОЙНЫЙ МАНЕВР: Сами программно вызываем метод LetRuntimeTransformRun!
                // Это заставит игру полностью освободить скелет от диктата Аниматора,
                // а наш LateUpdate-патч с Priority.Last мгновенно перехватит управление и выставит позу!
                freePoseUI.LetRuntimeTransformRun();

                // Мягко гасим видимость ванильных стрелочек, чтобы они не мозолили глаза игроку сразу после загрузки
                freePoseUI.ToggleSelectors();
            }

            // Записываем координаты и позу в глобальное хранилище нашего LateUpdate-патча
            DioramaState.CharacterTargetPositions[charName] = pos;
            DioramaState.CharacterTargetRotations[charName] = rot;
            DioramaState.ActiveDioramaPoses[charName] = new Dictionary<string, BoneSaveData>(boneDict);

            Plugin.Log.LogInfo($"[Diorama] Персонаж {charName} успешно переведен в режим диорамы!");
        }


        private static void ApplyFurnitureDiorama(List<FurnitureSaveData> furnituresList)
        {
            // Если флаг снят ИЛИ список пуст — мгновенно выходим
            if (!DioramaState.IncludeFurniture || furnituresList.Count == 0) return;

            Plugin.Log.LogWarning($"[Diorama] Расстановка предметов обстановки. Всего в списке: {furnituresList.Count}");

            HashSet<string> sceneRegistry = new HashSet<string>();

            // Сканируем только официальную папку мебели игры для создания базы уникальности ("Горец")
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

            // Проверяем и спавним недостающее из базы построек игры allBuildings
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

                if (RM.code != null && RM.code.allBuildings != null)
                {
                    Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                    if (prefab != null)
                    {
                        Transform newFurniture = UnityEngine.Object.Instantiate<Transform>(prefab, targetPos, targetRot);
                        newFurniture.name = fData.assetName; // Чистое имя без (Clone)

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

        // =======================================================
        // ЖЕЛЕЗНЫЕ ТЕКСТОВЫЕ ЭКСТРАКТОРЫ СТРОК И ЧИСЕЛ
        // =======================================================
        private static string ExtractString(string line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex == -1) return "";

            int firstQuote = line.IndexOf('"', colonIndex);
            if (firstQuote == -1) return "";

            int secondQuote = line.IndexOf('"', firstQuote + 1);
            if (secondQuote == -1) return "";

            return line.Substring(firstQuote + 1, secondQuote - firstQuote - 1).Trim();
        }

        private static float ExtractFloat(string line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex == -1) return 0f;

            string valStr = line.Substring(colonIndex + 1).Replace(",", "").Replace("\"", "").Trim();

            float result;
            if (float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            {
                return result;
            }
            return 0f;
        }
    } // Конец класса DioramaLoader
} // Конец namespace DioramaMode
