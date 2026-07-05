using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaLoader
    {
        public static void LoadLatestScene()
        {
            Plugin.Log.LogWarning("[Diorama] Запуск процесса загрузки диорамы...");

            string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DioramaSaves");
            if (!Directory.Exists(directoryPath))
            {
                Plugin.Log.LogError("[Diorama] Ошибка загрузки: папка DioramaSaves не существует!");
                return;
            }

            // Находим все файлы сохранений диорам
            string[] files = Directory.GetFiles(directoryPath, "*.json");
            if (files.Length == 0)
            {
                Plugin.Log.LogError("[Diorama] Ошибка: В папке DioramaSaves нет файлов сцен .json!");
                return;
            }

            // Сортируем файлы по дате изменения и берем самый свежий
            Array.Sort(files);
            string latestFile = files[files.Length - 1];

            Plugin.Log.LogWarning($"[Diorama] Чтение самого свежего файла сцены: {Path.GetFileName(latestFile)}");

            try
            {
                string jsonString = File.ReadAllText(latestFile);
                DioramaSceneData sceneData = JsonUtility.FromJson<DioramaSceneData>(jsonString);

                if (sceneData == null)
                {
                    Plugin.Log.LogError("[Diorama] Не удалось распарсить JSON файл сохранения!");
                    return;
                }

                // === ПРИМЕНЯЕМ ДАННЫЕ К ПЕРСОНАЖАМ ===
                GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

                foreach (CharacterSaveData cData in sceneData.characters)
                {
                    // Ищем персонажа на сцене по его имени
                    GameObject targetChar = null;
                    foreach (GameObject obj in allObjects)
                    {
                        if (obj != null && obj.name == cData.characterName && obj.GetComponent<CharacterCustomization>() != null)
                        {
                            targetChar = obj;
                            break;
                        }
                    }

                    if (targetChar != null)
                    {
                        Plugin.Log.LogWarning($"[Diorama] Восстановление позы для: {targetChar.name}. Перемещение тела...");

                        // 1. Восстанавливаем позицию и ротацию самого тела в мире
                        targetChar.transform.position = new Vector3(cData.posX, cData.posY, cData.posZ);
                        targetChar.transform.rotation = new Quaternion(cData.rotX, cData.rotY, cData.rotZ, cData.rotW);

                        // Принудительно отключаем скорость аниматора, чтобы поза не сбрасывалась движком игры
                        if (targetChar.GetComponent<Animator>() != null)
                        {
                            targetChar.GetComponent<Animator>().speed = 0f;
                        }

                        // 2. Создаем быстрый словарь костей из JSON для мгновенного поиска
                        Dictionary<string, BoneSaveData> boneDict = new Dictionary<string, BoneSaveData>();
                        foreach (BoneSaveData b in cData.bones)
                        {
                            if (!boneDict.ContainsKey(b.boneName))
                            {
                                boneDict.Add(b.boneName, b);
                            }
                        }

                        // 3. Запускаем применение костей к скелету персонажа
                        ApplyBonesRecursively(targetChar.transform, boneDict);
                        Plugin.Log.LogInfo($"[Diorama] Поза персонажа {targetChar.name} успешно воссоздана по скелету!");
                    }
                    else
                    {
                        Plugin.Log.LogError($"[Diorama] Персонаж '{cData.characterName}' упомянут в сцене, но не найден сейчас в игре!");
                    }
                }

                // === СЮДА МЫ СЛЕДУЮЩИМ ШАГОМ ДОБАВИМ СПАВН МЕБЕЛИ ИЗ ДИОРАМЫ ===

                Plugin.Log.LogWarning("[Diorama] Загрузка диорамы полностью завершена!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama] КРИТИЧЕСКАЯ ОШИБКА при загрузке файла сцены: {ex.Message}");
            }
        }

        /// <summary>
        /// Рекурсивное применение координат к живым костям Unity-скелета
        /// </summary>
        private static void ApplyBonesRecursively(Transform currentTransform, Dictionary<string, BoneSaveData> boneDict)
        {
            if (currentTransform == null) return;

            string name = currentTransform.name;

            // Если у нас есть сохраненные данные для кости с таким именем:
            if (boneDict.ContainsKey(name))
            {
                BoneSaveData b = boneDict[name];

                // Принудительно выставляем локальные координаты и углы поворота
                currentTransform.localPosition = new Vector3(b.localPosX, b.localPosY, b.localPosZ);
                currentTransform.localRotation = new Quaternion(b.localRotX, b.localRotY, b.localRotZ, b.localRotW);
            }

            // Рекурсивно спускаемся вниз по иерархии костей к "детям"
            for (int i = 0; i < currentTransform.childCount; i++)
            {
                ApplyBonesRecursively(currentTransform.GetChild(i), boneDict);
            }
        }
    }
}
