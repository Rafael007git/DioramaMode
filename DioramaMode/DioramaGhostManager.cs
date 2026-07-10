using System;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    public static class DioramaGhostManager
    {
        private static List<GameObject> activeGhosts = new List<GameObject>();
        private static Material ghostMaterial;
        private static Material invisibleMaterial; // Переменная для скрытия ненужных деталей

        // Генерация материалов для голограмм
        private static Material GetGhostMaterial()
        {
            if (ghostMaterial == null)
            {
                // Ищем самый базовый шейдер игры, который гарантированно работает с цветом и прозрачностью
                Shader ghostShader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
                if (ghostShader == null) ghostShader = Shader.Find("Sprites/Default");
                if (ghostShader == null) ghostShader = Shader.Find("Standard");

                // 1. Основной полупрозрачный голубой материал
                ghostMaterial = new Material(ghostShader);
                ghostMaterial.color = new Color(0.0f, 0.6f, 1.0f, 0.50f);

                // 2. Полностью прозрачный материал-заглушка
                invisibleMaterial = new Material(ghostShader);
                invisibleMaterial.color = new Color(0.0f, 0.0f, 0.0f, 0.0f);

                if (ghostShader.name.Contains("Standard"))
                {
                    // Настройка прозрачности призрака
                    ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    ghostMaterial.SetInt("_ZWrite", 0);
                    ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
                    ghostMaterial.renderQueue = 3000;

                    // Настройка прозрачности невидимого материала
                    invisibleMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    invisibleMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    invisibleMaterial.SetInt("_ZWrite", 0);
                    invisibleMaterial.EnableKeyword("_ALPHABLEND_ON");
                    invisibleMaterial.renderQueue = 2000;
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


                // === ТОТАЛЬНЫЙ СКАНЕР МЕШЕЙ ДЛЯ ДИАГНОСТИКИ ===
                Plugin.Log.LogWarning($"[Diorama Сканер] Проверяем объект персонажа: '{cData.characterName}'");
                var diagnosticRenderers = originalObj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var renderer in diagnosticRenderers)
                {
                    if (renderer != null)
                    {
                        Plugin.Log.LogInfo($" -> Найдена сетка: '{renderer.name}' | Enabled: {renderer.enabled} | GameObject: {renderer.gameObject.name}");
                    }
                }


                // === ШАГ А: ВРЕМЕННАЯ ИНЪЕКЦИЯ БУДУЩЕЙ ПОЗЫ ДЛЯ СНИМКА ===
                Dictionary<Transform, (Vector3 pos, Quaternion rot)> transformBackup = new Dictionary<Transform, (Vector3, Quaternion)>();

                Dictionary<string, BoneSaveData> boneDict = new Dictionary<string, BoneSaveData>();
                foreach (var b in cData.bones) boneDict[b.boneName] = b;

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
                var allRenderers = originalObj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                int bakedPartsCount = 0;

                Plugin.Log.LogInfo($"[Diorama Призраки] Всего найдено SkinnedMeshRenderer для {cData.characterName}: {allRenderers.Length}");

                // ================= МЕТОД 1: СТРОГОЕ СОВПАДЕНИЕ С GENESIS8FEMALE (ДЛЯ ДЕВУШЕК) =================
                foreach (var sRenderer in allRenderers)
                {
                    if (sRenderer == null || !sRenderer.enabled) continue;
                    string rName = sRenderer.name;

                    if (rName == "Genesis8Female.Shape" || rName == "Genesis8Female")
                    {
                        Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 1 - ДЕВУШКИ] Найден точный женский меш: '{rName}'. Запекаем...");

                        GameObject subMeshObj = new GameObject($"SubPart_{sRenderer.name}");
                        subMeshObj.transform.SetParent(ghostObj.transform);

                        Mesh bakedMesh = new Mesh();
                        sRenderer.BakeMesh(bakedMesh);

                        MeshFilter filter = subMeshObj.AddComponent<MeshFilter>();
                        filter.mesh = bakedMesh;

                        MeshRenderer renderer = subMeshObj.AddComponent<MeshRenderer>();

                        int subMeshCount = bakedMesh.subMeshCount;
                        Material[] ghostMaterialsArray = new Material[subMeshCount];
                        for (int i = 0; i < subMeshCount; i++)
                        {
                            string originalMatName = "unknown";
                            if (sRenderer.sharedMaterials != null && i < sRenderer.sharedMaterials.Length && sRenderer.sharedMaterials[i] != null)
                            {
                                originalMatName = sRenderer.sharedMaterials[i].name.ToLower();
                            }

                            if (originalMatName.Contains("mouthcolor") || originalMatName.Contains("irises") || originalMatName.Contains("iris trans"))
                            {
                                ghostMaterialsArray[i] = invisibleMaterial;
                            }
                            else if (originalMatName.Contains("pussy"))
                            {
                                if (i == 18 || i == 20) ghostMaterialsArray[i] = invisibleMaterial;
                                else ghostMaterialsArray[i] = mat;
                            }
                            else
                            {
                                ghostMaterialsArray[i] = mat;
                            }
                        }
                        renderer.sharedMaterials = ghostMaterialsArray;
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        renderer.receiveShadows = false;

                        bakedPartsCount++;
                        break; // Успешно запекли девушку, выходим из цикла
                    }
                }

                // ================= МЕТОД 2: ЭВРИСТИЧЕСКИЙ ЖЕНСКИЙ ФОЛЛБЕК ПО ПРЕФИКСУ =================
                if (bakedPartsCount == 0 && allRenderers.Length > 0)
                {
                    foreach (var sRenderer in allRenderers)
                    {
                        if (sRenderer == null || !sRenderer.enabled) continue;
                        string rName = sRenderer.name.ToLower();

                        if (rName.StartsWith("genesis8female") || rName == "body")
                        {
                            Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 2 - ДЕВУШКИ] Меш найден через префикс: '{sRenderer.name}'. Запекаем...");

                            GameObject subMeshObj = new GameObject($"SubPart_Fallback_{sRenderer.name}");
                            subMeshObj.transform.SetParent(ghostObj.transform);

                            Mesh bakedMesh = new Mesh();
                            sRenderer.BakeMesh(bakedMesh);

                            subMeshObj.AddComponent<MeshFilter>().mesh = bakedMesh;
                            MeshRenderer renderer = subMeshObj.AddComponent<MeshRenderer>();

                            int subMeshCount = bakedMesh.subMeshCount;
                            Material[] ghostMaterialsArray = new Material[subMeshCount];
                            for (int i = 0; i < subMeshCount; i++)
                            {
                                string originalMatName = "unknown";
                                if (sRenderer.sharedMaterials != null && i < sRenderer.sharedMaterials.Length && sRenderer.sharedMaterials[i] != null)
                                {
                                    originalMatName = sRenderer.sharedMaterials[i].name.ToLower();
                                }

                                if (originalMatName.Contains("mouthcolor") || originalMatName.Contains("irises") || originalMatName.Contains("iris trans"))
                                {
                                    ghostMaterialsArray[i] = invisibleMaterial;
                                }
                                else if (originalMatName.Contains("pussy"))
                                {
                                    if (i == 18 || i == 20) ghostMaterialsArray[i] = invisibleMaterial;
                                    else ghostMaterialsArray[i] = mat;
                                }
                                else
                                {
                                    ghostMaterialsArray[i] = mat;
                                }
                            }
                            renderer.sharedMaterials = ghostMaterialsArray;
                            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            renderer.receiveShadows = false;

                            bakedPartsCount++;
                            break; // Успешно запекли, выходим
                        }
                    }
                }

                // ================= МЕТОД 3: МУЖСКОЙ ПУТЬ / ВСЕЯДНЫЙ ФОЛЛБЕК (ДЛЯ ИНКУБА) =================
                // Если ни точный женский меш, ни префиксы не подошли — значит перед нами кастомный мужской персонаж!
                if (bakedPartsCount == 0 && allRenderers.Length > 0)
                {
                    Plugin.Log.LogWarning($"[Diorama Призраки] [МЕТОД 3 - МУЖСКОЙ ПУТЬ] Женское тело не найдено. Запускаем тотальное запекание доступных мешей для {cData.characterName}...");

                    foreach (var sRenderer in allRenderers)
                    {
                        // Для Инкуба берем даже отключенные в этом кадре рендереры, чтобы гарантированно поймать его форму
                        if (sRenderer == null) continue;
                        string rName = sRenderer.name.ToLower();

                        // Ресницы отбрасываем в любом случае
                        if (rName.Contains("eyelashes")) continue;

                        try
                        {
                            GameObject subMeshObj = new GameObject($"SubPart_Male_{sRenderer.name}");
                            subMeshObj.transform.SetParent(ghostObj.transform);

                            Mesh bakedMesh = new Mesh();
                            sRenderer.BakeMesh(bakedMesh); // Пытаемся запечь геометрию (волосы, глаза, элементы тела)

                            MeshFilter filter = subMeshObj.AddComponent<MeshFilter>();
                            filter.mesh = bakedMesh;

                            MeshRenderer renderer = subMeshObj.AddComponent<MeshRenderer>();

                            int subMeshCount = bakedMesh.subMeshCount;
                            Material[] ghostMaterialsArray = new Material[subMeshCount];
                            for (int i = 0; i < subMeshCount; i++)
                            {
                                string originalMatName = "unknown";
                                if (sRenderer.sharedMaterials != null && i < sRenderer.sharedMaterials.Length && sRenderer.sharedMaterials[i] != null)
                                {
                                    originalMatName = sRenderer.sharedMaterials[i].name.ToLower();
                                }

                                if (originalMatName.Contains("mouthcolor") || originalMatName.Contains("irises") || originalMatName.Contains("iris trans"))
                                {
                                    ghostMaterialsArray[i] = invisibleMaterial;
                                }
                                else
                                {
                                    ghostMaterialsArray[i] = mat; // Красим все части Инкуба в призрачный голубой
                                }
                            }
                            renderer.sharedMaterials = ghostMaterialsArray;
                            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            renderer.receiveShadows = false;

                            bakedPartsCount++; // Считаем каждую успешно собранную часть мужского тела
                        }
                        catch (Exception ex)
                        {
                            // Если деформированный меш тела выдаст внутренний сбой Unity, 
                            // мы не роняем мод, а спокойно идем запекать волосы 'Wild' и кастомную одежду дальше
                            Plugin.Log.LogWarning($"[Diorama Призраки] Мужской фоллбек пропустил меш '{sRenderer.name}': {ex.Message}");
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

