using UnityEngine;
using System.Collections.Generic;

namespace DioramaMode
{
    public static class DioramaGhostManager
    {
        private static List<GameObject> activeGhosts = new List<GameObject>();
        private static Material ghostMaterial;

        // Генерация полупрозрачного голубого материала
        private static Material GetGhostMaterial()
        {
            if (ghostMaterial == null)
            {
                // Ищем самый базовый шейдер игры, который гарантированно работает с цветом и прозрачностью
                Shader ghostShader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
                if (ghostShader == null) ghostShader = Shader.Find("Sprites/Default");
                if (ghostShader == null) ghostShader = Shader.Find("Standard");

                ghostMaterial = new Material(ghostShader);
                // Яркий полупрозрачный голубой цвет
                ghostMaterial.color = new Color(0.0f, 0.6f, 1.0f, 0.50f);

                if (ghostShader.name.Contains("Standard"))
                {
                    ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    ghostMaterial.SetInt("_ZWrite", 0);
                    ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
                    ghostMaterial.renderQueue = 3000;
                }
            }
            return ghostMaterial;
        }


        // Спавн призраков при активации режима Free Placing
        public static void CreateGhosts(Vector3 centerPos, Quaternion centerRot, Vector3 oldCenterPoint)
        {
            ClearGhosts();
            Material mat = GetGhostMaterial();

            Plugin.Log.LogWarning($"[Diorama Призраки] Генерация анатомических голограмм для {DioramaState.PendingCharacters.Count} объектов...");

            foreach (var cData in DioramaState.PendingCharacters)
            {
                GameObject originalObj = GameObject.Find(cData.characterName);
                if (originalObj == null) continue;

                // === ШАГ А: ВРЕМЕННАЯ ИНЪЕКЦИЯ БУДУЩЕЙ ПОЗЫ ДЛЯ СНИМКА ===
                // Запоминаем текущие локальные трансформации, чтобы вернуть их назад через секунду
                Dictionary<Transform, (Vector3 pos, Quaternion rot)> transformBackup = new Dictionary<Transform, (Vector3, Quaternion)>();

                // Создаем быстрый словарь костей из JSON
                Dictionary<string, BoneSaveData> boneDict = new Dictionary<string, BoneSaveData>();
                foreach (var b in cData.bones) boneDict[b.boneName] = b;

                // Проходим по скелету и временно выставляем будущую позу из файла JSON
                Transform[] allBones = originalObj.GetComponentsInChildren<Transform>();
                foreach (Transform bone in allBones)
                {
                    if (bone == null) continue;
                    transformBackup[bone] = (bone.localPosition, bone.localRotation); // бэкап

                    if (boneDict.TryGetValue(bone.name, out BoneSaveData bData))
                    {
                        if (DioramaConstants.PositionalObjectsRegistry.Contains(bone.name))
                        {
                            bone.localPosition = new Vector3(bData.localPosX, bData.localPosY, bData.localPosZ);
                        }
                        bone.localRotation = new Quaternion(bData.localRotX, bData.localRotY, bData.localRotZ, bData.localRotW);
                    }
                }

                // === ШАГ Б: ТОТАЛЬНЫЙ СБОР ВСЕХ ЧАСТЕЙ ТЕЛА (РУКИ, НОГИ, ТОРС) ===
                GameObject ghostObj = new GameObject($"GhostPreview_{cData.characterName}");
                var allRenderers = originalObj.GetComponentsInChildren<SkinnedMeshRenderer>();

                int bakedPartsCount = 0;

                Plugin.Log.LogInfo($"[Diorama Призраки] Всего найдено SkinnedMeshRenderer для {cData.characterName}: {allRenderers.Length}");

                // МЕТОД 1: Строгое совпадение с Genesis8Female.Shape
                foreach (var sRenderer in allRenderers)
                {
                    if (sRenderer == null || !sRenderer.enabled) continue;
                    string rName = sRenderer.name;

                    if (rName == "Genesis8Female.Shape" || rName == "Genesis8Female")
                    {
                        Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 1 - УСПЕХ] Найден точный меш тела: '{rName}'. Запекаем...");

                        GameObject subMeshObj = new GameObject($"SubPart_{sRenderer.name}");
                        subMeshObj.transform.SetParent(ghostObj.transform);

                        Mesh bakedMesh = new Mesh();
                        sRenderer.BakeMesh(bakedMesh);

                        MeshFilter filter = subMeshObj.AddComponent<MeshFilter>();
                        filter.mesh = bakedMesh;

                        MeshRenderer renderer = subMeshObj.AddComponent<MeshRenderer>();

                        int subMeshCount = bakedMesh.subMeshCount;
                        Plugin.Log.LogInfo($"[Diorama Призраки] Успешно запечено саб-мешей (материалов): {subMeshCount}");

                        Material[] ghostMaterialsArray = new Material[subMeshCount];
                        for (int i = 0; i < subMeshCount; i++)
                        {
                            ghostMaterialsArray[i] = mat;
                        }
                        renderer.sharedMaterials = ghostMaterialsArray;

                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        renderer.receiveShadows = false;

                        bakedPartsCount++;
                        break; // Выходим, так как тело найдено
                    }
                }

                // МЕТОД 2: Эвристический фоллбек, если точное имя не подошло
                if (bakedPartsCount == 0 && allRenderers.Length > 0)
                {
                    Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 2 - СТАРТ] Точный меш не найден. Запуск эвристики поиска по префиксу...");

                    foreach (var sRenderer in allRenderers)
                    {
                        if (sRenderer == null || !sRenderer.enabled) continue;
                        string rName = sRenderer.name.ToLower();

                        if (rName.StartsWith("genesis8female") || rName == "body")
                        {
                            Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 2 - УСПЕХ] Меш найден через эвристику: '{sRenderer.name}'. Запекаем...");

                            GameObject subMeshObj = new GameObject($"SubPart_Fallback_{sRenderer.name}");
                            subMeshObj.transform.SetParent(ghostObj.transform);

                            Mesh bakedMesh = new Mesh();
                            sRenderer.BakeMesh(bakedMesh);

                            subMeshObj.AddComponent<MeshFilter>().mesh = bakedMesh;
                            MeshRenderer renderer = subMeshObj.AddComponent<MeshRenderer>();

                            int subMeshCount = bakedMesh.subMeshCount;
                            Plugin.Log.LogInfo($"[Diorama Призраки] Успешно запечено саб-мешей (материалов): {subMeshCount}");

                            Material[] ghostMaterialsArray = new Material[subMeshCount];
                            for (int i = 0; i < ghostMaterialsArray.Length; i++) ghostMaterialsArray[i] = mat;
                            renderer.sharedMaterials = ghostMaterialsArray;

                            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            renderer.receiveShadows = false;

                            bakedPartsCount++;
                            break;
                        }
                    }
                }

                // КРИТИЧЕСКИЙ ФОЛЛБЕК: Если вообще ничего не нашли, пишем в лог имена всех рендереров для анализа
                if (bakedPartsCount == 0)
                {
                    Plugin.Log.LogError($"[Diorama Призраки] [ОШИБКА] Не удалось обнаружить тело персонажа {cData.characterName}!");
                    Plugin.Log.LogInfo("[Diorama Призраки] Список доступных SkinnedMeshRenderer в объекте:");
                    foreach (var sRenderer in allRenderers)
                    {
                        if (sRenderer != null)
                        {
                            Plugin.Log.LogInfo($" -> Имя рендерера: '{sRenderer.name}' (Включен: {sRenderer.enabled})");
                        }
                    }
                }


                // === ШАГ Г: НАСТРОЙКА ТРЕКЕРА ПЕРЕМЕЩЕНИЯ ГОЛОГРАММЫ ===
                var tracker = ghostObj.AddComponent<DioramaGhostTracker>();
                tracker.Setup(cData.posX, cData.posY, cData.posZ, cData.rotX, cData.rotY, cData.rotZ, cData.rotW, oldCenterPoint);
                tracker.UpdatePosition(centerPos, centerRot);

                activeGhosts.Add(ghostObj);
                Plugin.Log.LogInfo($"[Diorama Призраки] Полная голограмма для {cData.characterName} собрана из {bakedPartsCount} мешей!");
            }
        }


        // Обновление координат призраков при движении зеленого круга
        public static void UpdateGhostsPosition(Vector3 newCenter, Quaternion newRotation)
        {
            foreach (var ghost in activeGhosts)
            {
                if (ghost != null)
                {
                    var tracker = ghost.GetComponent<DioramaGhostTracker>();
                    if (tracker != null) tracker.UpdatePosition(newCenter, newRotation);
                }
            }
        }

        // Уничтожение призраков при клике/установке сцены
        public static void ClearGhosts()
        {
            foreach (var ghost in activeGhosts)
            {
                if (ghost != null) UnityEngine.Object.Destroy(ghost);
            }
            activeGhosts.Clear();
        }
    }

    // Компонент-аттач для математического переноса голограммы по кругу вслед за маркером
    public class DioramaGhostTracker : MonoBehaviour
    {
        private Vector3 originalPos;
        private Quaternion originalRot;
        private Vector3 oldCenter;

        // Обновленный метод Setup с поддержкой внешнего центра
        public void Setup(float px, float py, float pz, float rx, float ry, float rz, float rw, Vector3 centerPoint)
        {
            originalPos = new Vector3(px, py, pz);
            originalRot = new Quaternion(rx, ry, rz, rw);
            oldCenter = centerPoint; // Наш чистый локальный якорь
        }

        public void UpdatePosition(Vector3 newCenter, Quaternion newRotation)
        {
            Vector3 offset = originalPos - oldCenter;
            transform.position = newCenter + (newRotation * offset);
            transform.rotation = newRotation * originalRot;
        }
    }

}
