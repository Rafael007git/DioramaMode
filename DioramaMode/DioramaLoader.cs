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
        // Главный метод: принимает путь к файлу, выбранному игроком в UI
        public static void LoadSpecificScene(string filePath)
        {
            Plugin.Log.LogWarning($"[Diorama] Запуск процесса загрузки диорамы: {Path.GetFileName(filePath)}");

            if (!File.Exists(filePath))
            {
                Plugin.Log.LogError($"[Diorama] Ошибка: Указанный файл не существует на диске! {filePath}");
                return;
            }

            // Мягко сбрасываем стандартное выделение гизмо игры, чтобы очистить экран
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

            // === ГЛАВНЫЙ ТЕКСТОВЫЙ ПАРСЕР С ДИАГНОСТИКОЙ ===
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

                    // ==========================================
                    // БЛОК 1: ПАРСЕР МЕБЕЛИ И ДЕКОРА
                    // ==========================================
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
                        continue; // Переходим к следующей строчке мебели
                    }

                    // ==========================================
                    // БЛОК 2: ДИАГНОСТИЧЕСКИЙ ПАРСЕР ПЕРСОНАЖЕЙ И КОСТЕЙ
                    // ==========================================
                    if (!insideFurnitureBlock)
                    {
                        if (line.Contains("\"characterName\":"))
                        {
                            currentCharName = ExtractString(line);
                            currentBones.Clear(); // Чистим буфер под нового персонажа
                            Plugin.Log.LogInfo($"[DioramaParser] Начат разбор персонажа: {currentCharName}");
                        }
                        else if (line.Contains("\"posX\":") && !line.Contains("localPos")) charPos.x = ExtractFloat(line);
                        else if (line.Contains("\"posY\":") && !line.Contains("localPos")) charPos.y = ExtractFloat(line);
                        else if (line.Contains("\"posZ\":") && !line.Contains("localPos")) charPos.z = ExtractFloat(line);
                        else if (line.Contains("\"rotX\":") && !line.Contains("localRot")) charRot.x = ExtractFloat(line);
                        else if (line.Contains("\"rotY\":") && !line.Contains("localRot")) charRot.y = ExtractFloat(line);
                        else if (line.Contains("\"rotZ\":") && !line.Contains("localRot")) charRot.z = ExtractFloat(line);
                        else if (line.Contains("\"rotW\":") && !line.Contains("localRot")) charRot.w = ExtractFloat(line);

                        else if (line.Contains("\"boneName\":"))
                        {
                            boneName = ExtractString(line);

                            // ДИАГНОСТИКА: Следим, как сплиттер вырезает имя правого плеча
                            if (boneName == "rShldrBend" || line.Contains("rShldrBend"))
                            {
                                Plugin.Log.LogWarning($"[DioramaParser] СЫРАЯ СТРОКА: {line} | ВЫДЕЛЕННОЕ ИМЯ КОСТИ: '{boneName}'");
                            }
                        }
                        else if (line.Contains("\"localPosX\":")) lx = ExtractFloat(line);
                        else if (line.Contains("\"localPosY\":")) ly = ExtractFloat(line);
                        else if (line.Contains("\"localPosZ\":")) lz = ExtractFloat(line);
                        else if (line.Contains("\"localRotX\":")) rx = AccessTools.Field(typeof(DioramaLoader), "insideFurnitureBlock") != null ? ExtractFloat(line) : ExtractFloat(line); // Страховочный вызов
                        else if (line.Contains("\"localRotY\":")) ry = ExtractFloat(line);
                        else if (line.Contains("\"localRotZ\":")) rz = ExtractFloat(line);
                        else if (line.Contains("\"localRotW\":"))
                        {
                            rw = ExtractFloat(line);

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

                                // Записываем в буфер
                                currentBones[boneName] = bData;
                            }
                            else if (line.Contains("rShldrBend"))
                            {
                                Plugin.Log.LogError("[DioramaParser] КРИТИЧЕСКАЯ ОШИБКА: Структура плеча пропущена, имя кости вырезалось пустым!");
                            }
                        }
                        else if (line.StartsWith("]") && !string.IsNullOrEmpty(currentCharName))
                        {
                            // Выводим диагностический срез перед отправкой в буфер LateUpdate
                            Plugin.Log.LogWarning($"[DioramaParser] Цикл чтения завершен. Всего костей в буфере персонажа {currentCharName}: {currentBones.Count}");

                            int debugCount = 0;
                            foreach (string key in currentBones.Keys)
                            {
                                if (debugCount < 5)
                                {
                                    Plugin.Log.LogInfo($"[DioramaParser] Успешно сидит в словаре кость: '{key}'");
                                    debugCount++;
                                }
                            }

                            // Отправляем персонажа в оперативную память LateUpdate
                            ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                            currentCharName = ""; // Сброс
                        }
                    }
                }

                // Страховочный вызов на случай, если файл завершился без явного закрытия скобки
                if (!string.IsNullOrEmpty(currentCharName))
                {
                    ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                }

                // === ШАГ 3: ВОССТАНАВЛИВАЕМ ОБСТАНОВКУ (МЕБЕЛЬ И ДЕКОР) ===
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
            Plugin.Log.LogWarning($"[Diorama] Загрузка позы для {charName} в буфер LateUpdate... (Костей в буфере: {boneDict.Count})");

            UIFreePose freePoseUI = UnityEngine.Object.FindObjectOfType<UIFreePose>();
            if (freePoseUI != null)
            {
                // Синхронизируем оригинальную позицию свободной камеры игры
                Traverse.Create(freePoseUI).Field("originalPos").SetValue(pos);

                // Усыпляем гизмо-стрелочки мода поз
                freePoseUI.LetRuntimeTransformSleep();
            }

            // Записываем мировые координаты тела суккуба в буфер LateUpdate
            DioramaState.CharacterTargetPositions[charName] = pos;
            DioramaState.CharacterTargetRotations[charName] = rot;

            // Копируем все распознанные кости в глобальное хранилище LateUpdate-патча
            DioramaState.ActiveDioramaPoses[charName] = new Dictionary<string, BoneSaveData>(boneDict);

            Plugin.Log.LogInfo($"[Diorama] Буфер LateUpdate для {charName} успешно сформирован!");
        }

        private static void ApplyFurnitureDiorama(List<FurnitureSaveData> furnituresList)
        {
            if (furnituresList.Count == 0) return;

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

            // Проверяем и спавним недостающее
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

                // Спавн из официальной базы игры allBuildings
                if (RM.code != null && RM.code.allBuildings != null)
                {
                    Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                    if (prefab != null)
                    {
                        Transform newFurniture = UnityEngine.Object.Instantiate<Transform>(prefab, targetPos, targetRot);
                        newFurniture.name = fData.assetName; // Убираем (Clone)

                        // Жестко привязываем к родной папке мебели игры!
                        if (Global.code != null && Global.code.furnituresFolder != null)
                        {
                            newFurniture.SetParent(Global.code.furnituresFolder);
                        }

                        // Регистрируем в списках игры, чтобы работал ванильный редактор мебели
                        if (Global.code != null && Global.code.allBuildings != null)
                        {
                            Global.code.allBuildings.AddItemDifferentObject(newFurniture);
                        }

                        Plugin.Log.LogWarning($"[Diorama] Воссоздан декор/мебель: {fData.assetName}");
                    }
                    else
                    {
                        Plugin.Log.LogError($"[Diorama] Ошибка: Префаб '{fData.assetName}' не найден в RM.code.allBuildings!");
                    }
                }
            }
        }

        // =======================================================
        // БЛОК 4: ЖЕЛЕЗНЫЕ ТЕКСТОВЫЕ ЭКСТРАКТОРЫ СТРОК И ЧИСЕЛ
        // =======================================================
        private static string ExtractString(string line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex == -1) return "";

            // Ищем первую кавычку после двоеточия (значение свойства)
            int firstQuote = line.IndexOf('"', colonIndex);
            if (firstQuote == -1) return "";

            int secondQuote = line.IndexOf('"', firstQuote + 1);
            if (secondQuote == -1) return "";

            // Вырезаем чистое имя кости без кавычек и пробелов по краям
            return line.Substring(firstQuote + 1, secondQuote - firstQuote - 1).Trim();
        }

        private static float ExtractFloat(string line)
        {
            int colonIndex = line.IndexOf(':');
            if (colonIndex == -1) return 0f;

            // Забираем всё, что идет после двоеточия, очищая от кавычек и запятых
            string valStr = line.Substring(colonIndex + 1).Replace(",", "").Replace("\"", "").Trim();

            float result;
            // Идеально переваривает и обычные дроби (0.071), и экспоненциальный формат движка Unity (-1.45E-05)
            if (float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            {
                return result;
            }
            return 0f;
        }
    } // Конец класса DioramaLoader
} // Конец namespace DioramaMode
