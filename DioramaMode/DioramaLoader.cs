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
        public static void LoadSpecificScene(string filePath)
        {
            // 1. Просто читаем данные из JSON в списки PendingCharacters и PendingFurnitures
            ParseJsonFile(filePath);

            // 2. Включаем режим Свободного Размещения (Free Placing)
            if (DioramaController.Instance != null)
            {
                Plugin.Log.LogWarning("[Diorama 0.1.4] Включаем режим интерактивного превью сцены...");
                DioramaController.Instance.SetupPlacementPreview();
            }
            else
            {
                Plugin.Log.LogError("[Diorama 0.1.4] Ошибка: DioramaController.Instance не инициализирован!");
                // Если контроллера нет, спавним как раньше намертво
                SpawnSceneInstantly();
            }
        }

        public static void ParseJsonFile(string filePath)
        {
            Plugin.Log.LogWarning($"[Diorama] Разбор JSON файла: {Path.GetFileName(filePath)}");
            DioramaState.PendingFurnitures.Clear();
            DioramaState.PendingCharacters.Clear();
            if (!File.Exists(filePath))
            {
                Plugin.Log.LogError($"[Diorama] Ошибка: Файл не найден! {filePath}");
                return;
            }
            try
            {
                string[] lines = File.ReadAllLines(filePath);
                CharacterSaveData currentChar = null;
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
                                DioramaState.PendingFurnitures.Add(new FurnitureSaveData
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

                    if (!insideFurnitureBlock)
                    {
                        if (line.Contains("\"characterName\":"))
                        {
                            if (currentChar != null) DioramaState.PendingCharacters.Add(currentChar);
                            currentChar = new CharacterSaveData();
                            currentChar.characterName = ExtractString(line);
                        }
                        else if (line.Contains("\"posX\":") && !line.Contains("localPos")) { if (currentChar != null) currentChar.posX = ExtractFloat(line); }
                        else if (line.Contains("\"posY\":") && !line.Contains("localPos")) { if (currentChar != null) currentChar.posY = ExtractFloat(line); }
                        else if (line.Contains("\"posZ\":") && !line.Contains("localPos")) { if (currentChar != null) currentChar.posZ = ExtractFloat(line); }
                        else if (line.Contains("\"rotX\":") && !line.Contains("localRot")) { if (currentChar != null) currentChar.rotX = ExtractFloat(line); }
                        else if (line.Contains("\"rotY\":") && !line.Contains("localRot")) { if (currentChar != null) currentChar.rotY = ExtractFloat(line); }
                        else if (line.Contains("\"rotZ\":") && !line.Contains("localRot")) { if (currentChar != null) currentChar.rotZ = ExtractFloat(line); }
                        else if (line.Contains("\"rotW\":") && !line.Contains("localRot")) { if (currentChar != null) currentChar.rotW = ExtractFloat(line); }
                        else if (line.Contains("\"boneName\":"))
                        {
                            boneName = ExtractString(line);
                        }
                        else if (line.Contains("\"localPosX\":")) lx = ExtractFloat(line);
                        else if (line.Contains("\"localPosY\":")) ly = ExtractFloat(line);
                        else if (line.Contains("\"localPosZ\":")) lz = ExtractFloat(line);
                        else if (line.Contains("\"localRotX\":")) rx = ExtractFloat(line);
                        else if (line.Contains("\"localRotY\":")) ry = ExtractFloat(line);
                        else if (line.Contains("\"localRotZ\":")) rz = ExtractFloat(line);
                        else if (line.Contains("\"localRotW\":"))
                        {
                            rw = ExtractFloat(line);
                            if (!string.IsNullOrEmpty(boneName) && currentChar != null)
                            {
                                currentChar.bones.Add(new BoneSaveData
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
                    }
                }
                if (currentChar != null) DioramaState.PendingCharacters.Add(currentChar);
                Plugin.Log.LogInfo($"[Diorama Парсер] Успешно прочитано объектов мебели: {DioramaState.PendingFurnitures.Count}, персонажей: {DioramaState.PendingCharacters.Count}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[Diorama Parser Error] {ex.Message}");
            }
        }

        public static void SpawnSceneInstantly()
        {
            ClearGameGizmos();
            ApplyFurnitureDiorama(DioramaState.PendingFurnitures);
            foreach (var cData in DioramaState.PendingCharacters)
            {
                Dictionary<string, BoneSaveData> boneDict = new Dictionary<string, BoneSaveData>();
                foreach (var bone in cData.bones)
                {
                    boneDict[bone.boneName] = bone;
                }
                Vector3 targetPos = new Vector3(cData.posX, cData.posY, cData.posZ);
                Quaternion targetRot = new Quaternion(cData.rotX, cData.rotY, cData.rotZ, cData.rotW);
                ApplyCharacterDiorama(cData.characterName, targetPos, targetRot, boneDict);
            }

            Plugin.Log.LogWarning("[Diorama 0.1.3] Загрузка завершена на старом месте, буферы старого патча превентивно очищены.");
        }

        public static void SpawnSceneWithOffset(Vector3 oldCenter, Vector3 newCenter, Quaternion newRotation)
        {
            ClearGameGizmos();

            // А. СМЕЩЕНИЕ КООРДИНАТ МЕБЕЛИ
            List<FurnitureSaveData> shiftedFurnitures = new List<FurnitureSaveData>();
            foreach (var fData in DioramaState.PendingFurnitures)
            {
                Vector3 originalPos = new Vector3(fData.posX, fData.posY, fData.posZ);
                Quaternion originalRot = new Quaternion(fData.rotX, fData.rotY, fData.rotZ, fData.rotW);

                Vector3 offset = originalPos - oldCenter;
                Vector3 finalPos = newCenter + (newRotation * offset);
                Quaternion finalRot = newRotation * originalRot;

                shiftedFurnitures.Add(new FurnitureSaveData
                {
                    assetName = fData.assetName,
                    posX = finalPos.x,
                    posY = finalPos.y,
                    posZ = finalPos.z,
                    rotX = finalRot.x,
                    rotY = finalRot.y,
                    rotZ = finalRot.z,
                    rotW = finalRot.w
                });
            }
            ApplyFurnitureDiorama(shiftedFurnitures);

            // Б. СМЕЩЕНИЕ КООРДИНАТ И ИНЖЕКЦИЯ ПОЗ ПЕРСОНАЖЕЙ
            foreach (var cData in DioramaState.PendingCharacters)
            {
                Vector3 originalPos = new Vector3(cData.posX, cData.posY, cData.posZ);

                // ЗДЕСЬ ОСТАВЛЯЕМ НАШ СТАБИЛЬНЫЙ ФИКС: правильный порядок осей кватерниона
                Quaternion originalRot = new Quaternion(cData.rotX, cData.rotY, cData.rotZ, cData.rotW);

                Vector3 offset = originalPos - oldCenter;
                Vector3 finalPos = newCenter + (newRotation * offset);
                Quaternion finalRot = newRotation * originalRot;

                Dictionary<string, BoneSaveData> boneDict = new Dictionary<string, BoneSaveData>();
                foreach (var bone in cData.bones)
                {
                    boneDict[bone.boneName] = bone;
                }

                // Спавним персонажей без корутин. Чуткое удержание вернет стабильность гизмо.
                ApplyCharacterDiorama(cData.characterName, finalPos, finalRot, boneDict);
            }

            Plugin.Log.LogWarning("[Diorama 0.1.3] Загрузка завершена на новой позиции, буферы старого патча превентивно очищены.");
        }

        private static void ClearGameGizmos()
        {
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
        }

        private static void ApplyCharacterDiorama(string charName, Vector3 pos, Quaternion rot, Dictionary<string, BoneSaveData> boneDict)
        {
            Plugin.Log.LogWarning($"[Diorama Авторегистрация] Начало инъекции для {charName}...");

            GameObject targetObj = GameObject.Find(charName);
            if (targetObj == null) return;

            // === КРИТИЧЕСКИЙ РУБЕЖ: АВТОМАТИЧЕСКАЯ РЕГИСТРАЦИЯ КОМПАНИОНКИ В СЕССИИ ИГРЫ ===
            UIFreePose freePoseUI = UnityEngine.Object.FindObjectOfType<UIFreePose>();
            if (freePoseUI != null)
            {
                // Проверяем, внесена ли уже эта девушка в официальный список сессии игры
                if (freePoseUI.characters != null && !freePoseUI.characters.items.Contains(targetObj.transform))
                {
                    Plugin.Log.LogWarning($"[Diorama Авторегистрация] Персонаж {charName} не найден в сессии. Регистрируем программно через методы игры...");

                    // Официально скармливаем компаньонку игре.
                    // Игра усыпит ИИ, выставит RigidbodyConstraints и отключит NavMesh.
                    // Да, она попытается сдвинуть её в дефолтную точку, но на следующем шаге мы это перекроем!
                    freePoseUI.AddCharacter(targetObj.transform);
                }
            }

            // === ШАГ 1: СВЕХРАННЯЯ ИНЪЕКЦИЯ КООРДИНАТ И КОСТЕЙ ===
            // Моментально перекрываем дефолтный сдвиг игры честными координатами из JSON в рамках этого же кадра!
            targetObj.transform.position = pos;
            targetObj.transform.rotation = rot;

            // Прописываем все кости из JSON напрямую в скелет Unity
            Transform[] allBones = targetObj.GetComponentsInChildren<Transform>();
            foreach (Transform bone in allBones)
            {
                if (bone != null && boneDict.TryGetValue(bone.name, out BoneSaveData bData))
                {
                    if (DioramaConstants.PositionalObjectsRegistry.Contains(bone.name))
                    {
                        bone.localPosition = new Vector3(bData.localPosX, bData.localPosY, bData.localPosZ);
                    }
                    bone.localRotation = new Quaternion(bData.localRotX, bData.localRotY, bData.localRotZ, bData.localRotW);
                }
            }
            Plugin.Log.LogInfo($"[Diorama Авторегистрация] Скелет {charName} успешно переведен в позу из JSON.");

            // === ШАГ 2: ИНИЦИАЛИЗАЦИЯ ИГРОВОГО ФОТОРЕЖИМА ===
            if (freePoseUI != null)
            {
                Traverse.Create(freePoseUI).Field("originalPos").SetValue(pos);
                freePoseUI.selectedCharacter = targetObj.transform;
                freePoseUI.LetRuntimeTransformRun();
                freePoseUI.ToggleSelectors();

                // ПРИНУДИТЕЛЬНО ОБНОВЛЯЕМ ИНТЕРФЕЙС ИГРЫ:
                // Перерисовываем панель портретов. Патч Advanced Free Pose подхватит этот вызов
                // и мгновенно выведет иконку компаньонки на экран, связав все фокусы и гизмо!
                freePoseUI.Refresh();
            }

            // === ШАГ 3: ФИКСАЦИЯ БУФЕРОВ И УСЫПЛЕНИЕ ===
            targetObj.transform.position = pos;
            targetObj.transform.rotation = rot;

            DioramaState.CharacterTargetPositions[charName] = pos;
            DioramaState.CharacterTargetRotations[charName] = rot;
            DioramaState.ActiveDioramaPoses[charName] = new Dictionary<string, BoneSaveData>(boneDict);

            DioramaFreezeHelper freezeHelper = targetObj.GetComponent<DioramaFreezeHelper>();
            if (freezeHelper == null)
            {
                freezeHelper = targetObj.AddComponent<DioramaFreezeHelper>();
            }

            freezeHelper.LockAnimationsOnly();
            Plugin.Log.LogInfo($"[Diorama Авторегистрация] Персонаж {charName} полностью стабилизирован.");
        }

        private static void ApplyFurnitureDiorama(List<FurnitureSaveData> furnituresList)
        {
            if (!DioramaState.IncludeFurniture || furnituresList.Count == 0) return;
            Plugin.Log.LogWarning($"[Diorama] Расстановка предметов обстановки. Всего в списке: {furnituresList.Count}");
            HashSet<string> sceneRegistry = new HashSet<string>();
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

        public static void ExecuteRelaxTest()
        {
            CharacterCustomization[] allCharacters = UnityEngine.Object.FindObjectsOfType<CharacterCustomization>();
            Plugin.Log.LogWarning($"[Diorama ДИАГНОСТИКА] Запуск Relax. Найдено персонажей в сцене: {allCharacters.Length}");

            foreach (var character in allCharacters)
            {
                if (character == null) continue;

                string charName = character.gameObject.name;

                // 1. Сначала ОБНОВЛЯЕМ мировые координаты в буферах Diorama Mode до их ТЕКУЩИХ значений в сцене,
                // чтобы LateUpdate-патч удерживал их именно там, где они стоят сейчас, а не там, где они были при загрузке JSON.
                DioramaState.CharacterTargetPositions[charName] = character.transform.position;
                DioramaState.CharacterTargetRotations[charName] = character.transform.rotation;

                // 2. Вешаем и запускаем наш обновленный хелпер, который снимет наручники физики ThirdPersonCharacter
                DioramaFreezeHelper freezeHelper = character.gameObject.GetComponent<DioramaFreezeHelper>();
                if (freezeHelper == null)
                {
                    freezeHelper = character.gameObject.AddComponent<DioramaFreezeHelper>();
                }

                freezeHelper.LockAnimationsOnly();
            }

            // ВАЖНО: Мы НЕ очищаем словари CharacterTargetPositions и Rotations!
            // Мы позволяем LateUpdate-патчу продолжать работать, но теперь персонажи полностью расслаблены 
            // компонентом DioramaFreezeHelper, и гизмо-стрелочки будут легко и свободно таскать их вверх-вниз.

            Plugin.Log.LogWarning("[Diorama ДИАГНОСТИКА] Анимации расслаблены. Физика земли отключена. Буферы позиций обновлены!");
        }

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

        private static System.Collections.IEnumerator TeleportPlayerDelayed(string charName, Vector3 pos, Quaternion rot, Dictionary<string, BoneSaveData> boneDict)
        {
            // Ждем ровно 1 кадр, пока игра завершит открытие интерфейса FreePose 
            // и принудительно выставит Player в качестве выделенного объекта
            yield return null;

            // Находим интерфейс FreePose и принудительно сбрасываем выделение 
            // ТЕПЕРЬ, когда игра уже закончила свои дефолтные настройки
            UIFreePose freePoseUI = UnityEngine.Object.FindObjectOfType<UIFreePose>();
            if (freePoseUI != null)
            {
                freePoseUI.selectedCharacter = null;
                freePoseUI.ToggleSelectors();
            }

            // Теперь, когда выделение гарантированно снято, записываем координаты в буфер.
            // В следующем же кадре LateUpdate увидит, что Player не выделен, и поставит его на место!
            DioramaState.CharacterTargetPositions[charName] = pos;
            DioramaState.CharacterTargetRotations[charName] = rot;
            DioramaState.ActiveDioramaPoses[charName] = new Dictionary<string, BoneSaveData>(boneDict);

            Plugin.Log.LogInfo($"[Diorama Фикс] Отложенная инициализация для {charName} успешно выполнена.");
        }

    }
}
