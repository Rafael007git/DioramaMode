using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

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

            try
            {
                // Считываем абсолютно все строки из файла
                string[] lines = File.ReadAllLines(filePath);

                // Списки и буферы для сбора данных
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

                    // Управляем контекстом: в каком блоке JSON мы сейчас находимся
                    if (line.Contains("\"furnitures\":")) { insideFurnitureBlock = true; continue; }
                    if (line.Contains("\"characters\":")) { insideFurnitureBlock = false; continue; }

                    // === ПАРСИНГ МЕБЕЛИ И ДЕКОРА ===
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
                        continue; // Переходим к следующей строке, не заходя в парсинг костей
                    }

                    // === ПАРСИНГ ПЕРСОНАЖЕЙ И КОСТЕЙ ===
                    if (line.Contains("\"characterName\":"))
                    {
                        currentCharName = ExtractString(line);
                        currentBones.Clear(); // Очищаем буфер под нового суккуба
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
                            currentBones.Add(boneName, new BoneSaveData
                            {
                                boneName = boneName,
                                localPosX = lx,
                                localPosY = ly,
                                localPosZ = lz,
                                localRotX = rx,
                                localRotY = ry,
                                localRotZ = rz,
                                localRotW = rw
                            });
                        }
                    }
                    // Закрывающая квадратная скобка — признак окончания блока персонажа
                    else if (line.StartsWith("]") && !string.IsNullOrEmpty(currentCharName))
                    {
                        ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                        currentCharName = ""; // Сбрасываем триггер
                    }
                }

                // Страховочный вызов, если файл закрылся без явной скобки в конце
                if (!string.IsNullOrEmpty(currentCharName))
                {
                    ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                }

                // === ШАГ 2: ПРИМЕНЯЕМ МЕБЕЛЬ И ДЕКОР ПОСЛЕ ПЕРСОНАЖЕЙ ===
                ApplyFurnitureDiorama(fileFurnitures);

                Plugin.Log.LogWarning("[Diorama] Загрузка диорамы полностью завершена!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА парсинга файла сцены: {ex.Message}\n{ex.StackTrace}");
            }
        }
        private static void ApplyFurnitureDiorama(List<FurnitureSaveData> furnituresList)
        {
            if (furnituresList.Count == 0) return;

            Plugin.Log.LogWarning($"[Diorama] Обработка расстановки предметов диорамы. Всего в списке: {furnituresList.Count}");

            HashSet<string> sceneRegistry = new HashSet<string>();

            // Сканируем только официальную папку мебели игры для создания базы уникальности (Защита Горец)
            if (Global.code != null && Global.code.furnituresFolder != null)
            {
                for (int i = 0; i < Global.code.furnituresFolder.childCount; i++)
                {
                    Transform child = Global.code.furnituresFolder.GetChild(i);
                    if (child == null) continue;

                    // Округляем координаты до десятых, а углы поворота до целых градусов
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

            // Проверяем каждый предмет из файла диорамы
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

                // Генерируем два ключа на случай, если игра успела приписать к имени объекта "(Clone)"
                string key1 = $"{fData.assetName}@{fX}_{fY}_{fZ}_rot_{rX}_{rY}_{rZ}";
                string key2 = $"{fData.assetName}(Clone)@{fX}_{fY}_{fZ}_rot_{rX}_{rY}_{rZ}";

                if (sceneRegistry.Contains(key1) || sceneRegistry.Contains(key2))
                {
                    Plugin.Log.LogInfo($"[Diorama] Предмет '{fData.assetName}' уже существует в этой точке. Спавн заблокирован.");
                    continue;
                }

                // Если предмета на сцене нет — спавним его из ОФИЦИАЛЬНОЙ базы построек и декора игры RM
                if (RM.code != null && RM.code.allBuildings != null)
                {
                    Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                    if (prefab != null)
                    {
                        // Спавним префаб Unity
                        Transform newFurniture = UnityEngine.Object.Instantiate<Transform>(prefab, targetPos, targetRot);
                        newFurniture.name = fData.assetName; // Возвращаем чистое имя без приписки (Clone)

                        // Критично: привязываем к родной скрытой папке игры, которую вы раскопали!
                        if (Global.code != null && Global.code.furnituresFolder != null)
                        {
                            newFurniture.SetParent(Global.code.furnituresFolder);
                        }

                        // Регистрируем в списках построек, чтобы работал оригинальный ванильный редактор мебели
                        if (Global.code != null && Global.code.allBuildings != null)
                        {
                            Global.code.allBuildings.AddItemDifferentObject(newFurniture);
                        }

                        Plugin.Log.LogWarning($"[Diorama] Успешно восстановлен декор/мебель: {fData.assetName} в точке {targetPos}");
                    }
                    else
                    {
                        Plugin.Log.LogError($"[Diorama] Ошибка: Префаб '{fData.assetName}' не найден в RM.code.allBuildings!");
                    }
                }
            }
        }
        private static void ApplyCharacterDiorama(string charName, Vector3 pos, Quaternion rot, Dictionary<string, BoneSaveData> boneDict)
        {
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();
            GameObject targetChar = null;

            // Находим нужного персонажа на сцене по имени и наличию кастомизации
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

                // Перемещаем тело в мировом пространстве хаба
                targetChar.transform.position = pos;
                targetChar.transform.rotation = rot;

                // Замораживаем аниматор, чтобы игра не сбросила позу в следующем кадре
                Animator anim = targetChar.GetComponent<Animator>();
                if (anim != null) anim.speed = 0f;

                // Запускаем рекурсивное восстановление по 510 костям скелета
                ApplyBonesRecursively(targetChar.transform, boneDict);
                Plugin.Log.LogInfo($"[Diorama] Скелет персонажа {targetChar.name} успешно восстановлен!");
            }
        }

        // Рекурсивный обход дерева объектов Unity
        private static void ApplyBonesRecursively(Transform currentTransform, Dictionary<string, BoneSaveData> boneDict)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            // Если в JSON-буфере есть сохраненные координаты для кости с таким именем:
            if (boneDict.ContainsKey(name))
            {
                BoneSaveData b = boneDict[name];

                // Принудительно перезаписываем локальные координаты и углы поворота сустава
                currentTransform.localPosition = new Vector3(b.localPosX, b.localPosY, b.localPosZ);
                currentTransform.localRotation = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);
            }

            // Идем глубь к дочерним костям ("детям")
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                ApplyBonesRecursively(currentTransform.GetChild(i), boneDict);
            }
        }

        // Вспомогательный экстрактор строк
        private static string ExtractString(string line)
        {
            int firstQuote = line.IndexOf(':', line.IndexOf('"') + 1) + 1;
            int start = line.IndexOf('"', firstQuote);
            int end = line.LastIndexOf('"');
            if (start != -1 && end != -1 && end > start) return line.Substring(start + 1, end - start - 1);
            return "";
        }

        // Вспомогательный экстрактор чисел с плавающей точкой (поддерживает экспоненциальный формат Unity)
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
    } // Конец класса DioramaLoader
} // Конец namespace
