using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaLoader
    {
        // Метод принимает конкретный путь к файлу, выбранному в UI кнопкой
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
                // Читаем абсолютно все строки из файла
                string[] lines = File.ReadAllLines(filePath);

                string currentCharName = "";
                Vector3 charPos = Vector3.zero;
                Quaternion charRot = Quaternion.identity;
                Dictionary<string, BoneSaveData> currentBones = new Dictionary<string, BoneSaveData>();

                // Временные переменные для сборки отдельной кости
                string boneName = "";
                float lx = 0, ly = 0, lz = 0;
                float rx = 0, ry = 0, rz = 0, rw = 1;

                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    // Ловим старт блока персонажа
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

                    // Парсим внутренности структуры кости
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

                        // Кость распарсена полностью (тег localRotW закрывает её структуру)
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
                            if (!currentBones.ContainsKey(boneName)) currentBones.Add(boneName, bData);
                        }
                    }

                    // Конец блока костей текущего персонажа — отправляем на сцену
                    else if (line.StartsWith("]") && !string.IsNullOrEmpty(currentCharName))
                    {
                        ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                        currentCharName = ""; // Сбрасываем триггер, ждем следующего персонажа
                    }
                }

                // Страховочный вызов на случай, если файл завершился без явного закрытия скобки
                if (!string.IsNullOrEmpty(currentCharName))
                {
                    ApplyCharacterDiorama(currentCharName, charPos, charRot, currentBones);
                }

                Plugin.Log.LogWarning("[Diorama] Загрузка диорамы полностью завершена!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА парсинга файла сцены: {ex.Message}\n{ex.StackTrace}");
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

                // Перемещаем корневой объект суккуба в мировые координаты
                targetChar.transform.position = pos;
                targetChar.transform.rotation = rot;

                // Важнейший шаг: останавливаем скорость аниматора в 0, чтобы игра не сбрасывала позу каждую секунду
                Animator anim = targetChar.GetComponent<Animator>();
                if (anim != null) anim.speed = 0f;

                // Запускаем рекурсивное восстановление по костям скелета
                ApplyBonesRecursively(targetChar.transform, boneDict);
                Plugin.Log.LogInfo($"[Diorama] Скелет персонажа {targetChar.name} успешно восстановлен!");
            }
        }

        private static void ApplyBonesRecursively(Transform currentTransform, Dictionary<string, BoneSaveData> boneDict)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            // Если в JSON-базе есть сохраненные координаты для кости с таким именем:
            if (boneDict.ContainsKey(name))
            {
                BoneSaveData b = boneDict[name];

                // Жестко перезаписываем локальные координаты и поворот в Unity
                currentTransform.localPosition = new Vector3(b.localPosX, b.localPosY, b.localPosZ);
                currentTransform.localRotation = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);
            }

            // Рекурсивно спускаемся к дочерним костям скелета
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                ApplyBonesRecursively(currentTransform.GetChild(i), boneDict);
            }
        }

        // Парсеры строк для вычленения значений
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
