using System;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    public class DioramaController : MonoBehaviour
    {
        public static DioramaController Instance { get; private set; }

        private bool isPlacementMode = false;
        private float circleRadius = 3.0f;
        private LineRenderer circleRenderer;
        private Vector3 currentCenterPoint;

        private GameObject previewRootObj;
        private float currentPreviewRotation = 0f;
        private Vector3 oldSceneCenter = Vector3.zero;
        private List<FurnitureSaveData> pendingFurnitureData; // Буфер для хранения данных до клика
        private List<CharacterSaveData> pendingCharacterData;

        private void Awake()
        {
            Instance = this;
            SetupLineRenderer();
        }

        private void SetupLineRenderer()
        {
            GameObject lineObj = new GameObject("Diorama_Circle_Renderer");
            lineObj.transform.SetParent(this.transform);
            circleRenderer = lineObj.AddComponent<LineRenderer>();

            circleRenderer.startWidth = 0.08f;
            circleRenderer.endWidth = 0.08f;
            circleRenderer.positionCount = 0;
            circleRenderer.useWorldSpace = true;

            Shader unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

            if (unlitShader != null)
            {
                Material lineMaterial = new Material(unlitShader);
                lineMaterial.color = new Color(0f, 1f, 0f, 0.8f); // Яркий зеленый
                circleRenderer.material = lineMaterial;
            }
            circleRenderer.sortingOrder = 999;
        }

        public void StartSceneSaveMode()
        {
            isPlacementMode = true;
            circleRadius = 3.0f;
            Plugin.Log.LogInfo("[Diorama] Режим выбора области активирован. Двигайте мышь. Колесико — радиус, ПКМ — отмена.");
        }

        private void Update()
        {
            // === РЕЖИМ 1: СОХРАНЕНИЕ СЦЕНЫ (Ваш оригинальный код) ===
            if (isPlacementMode)
            {
                if (Input.GetMouseButtonDown(1)) // Правый клик — отмена сохранения
                {
                    CancelPlacementMode();
                    return;
                }

                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    circleRadius = Mathf.Clamp(circleRadius + (scroll * 0.2f), 0.2f, 15f);
                    Plugin.Log.LogInfo($"[Diorama] Радиус круга изменен на: {circleRadius:F1} м.");
                }

                if (Camera.main != null)
                {
                    Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                    float playerHeight = 0f;
                    if (Player.code != null)
                    {
                        playerHeight = Player.code.transform.position.y;
                    }

                    Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, playerHeight, 0f));

                    float enter;
                    if (groundPlane.Raycast(ray, out enter))
                    {
                        currentCenterPoint = ray.GetPoint(enter);
                        DrawCircle(currentCenterPoint, circleRadius);

                        if (Input.GetMouseButtonDown(0)) // Левый клик — запуск сканирования
                        {
                            ExecuteDioramaCapture();
                        }
                    }
                }
                return; // Если активен режим сохранения, дальше код не идет
            }

            // === РЕЖИМ 2: СВОБОДНАЯ ЗАГРУЗКА (Новый код размещения превью) ===
            if (DioramaState.IsPlacingPreview && previewRootObj != null)
            {
                // 1. Движение за курсором мыши по коллайдерам пола
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit, 150f))
                {
                    previewRootObj.transform.position = hit.point;
                }
                else
                {
                    // Запасной вариант математического поиска пола (как у вас в сохранении), 
                    // если мышка улетела туда, где нет физических коллайдеров пола
                    float playerHeight = (Player.code != null) ? Player.code.transform.position.y : 0f;
                    Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, playerHeight, 0f));
                    if (groundPlane.Raycast(ray, out float enter))
                    {
                        previewRootObj.transform.position = ray.GetPoint(enter);
                    }
                }

                // 2. Вращение превью кнопками Q / E или стрелочками влево/вправо
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.Q)) currentPreviewRotation -= 120f * Time.deltaTime;
                if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.E)) currentPreviewRotation += 120f * Time.deltaTime;

                previewRootObj.transform.rotation = Quaternion.Euler(0f, currentPreviewRotation, 0f);

                // 3. ЛЕВЫЙ КЛИК — Подтверждение установки и реальный спавн
                if (Input.GetMouseButtonDown(0))
                {
                    ConfirmPlacement();
                }

                // 4. ПРАВЫЙ КЛИК или ESCAPE — Отмена режима размещения
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelPlacement();
                }
            }
        }


        private void DrawCircle(Vector3 center, float radius)
        {
            int segments = 64;
            circleRenderer.positionCount = segments + 1;

            for (int i = 0; i <= segments; i++)
            {
                float angle = ((float)i / segments) * Mathf.PI * 2f;
                float x = Mathf.Sin(angle) * radius;
                float z = Mathf.Cos(angle) * radius;
                circleRenderer.SetPosition(i, new Vector3(center.x + x, center.y + 0.15f, center.z + z));
            }
        }

        private void ExecuteDioramaCapture()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0;
            DioramaSerializer.CaptureAndSaveScene(currentCenterPoint, circleRadius);
        }

        private void CancelPlacementMode()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0;
            Plugin.Log.LogInfo("[Diorama] Выбор области отменен игроком.");
        }

        public void SetupPlacementPreview()
        {
            DioramaState.IsPlacingPreview = true;
            DioramaState.IsFreePoseWindowOpen = false; // Прячем UI мода, чтобы не мешал
            currentPreviewRotation = 0f;

            // 1. Вычисляем "старый центр" сохраненной сцены по мировым координатам из файла
            if (DioramaState.PendingFurnitures.Count > 0)
            {
                var firstF = DioramaState.PendingFurnitures[0];
                oldSceneCenter = new Vector3(firstF.posX, firstF.posY, firstF.posZ);
            }
            else if (DioramaState.PendingCharacters.Count > 0)
            {
                var firstC = DioramaState.PendingCharacters[0];
                oldSceneCenter = new Vector3(firstC.posX, firstC.posY, firstC.posZ);
            }
            else
            {
                oldSceneCenter = Vector3.zero; // Если файл пустой
            }

            // 2. Создаем пустой корневой объект-пустышку для призраков
            previewRootObj = new GameObject("Diorama_Placement_Preview");

            // 3. Создаем визуальный 3D-круг на земле (Цилиндр, сжатый в блин) [3]
            GameObject visualCircle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visualCircle.transform.SetParent(previewRootObj.transform);
            visualCircle.transform.localPosition = new Vector3(0, 0.02f, 0); // Чуть выше пола против мерцания textures
            visualCircle.transform.localScale = new Vector3(10f, 0.001f, 10f); // Диаметр 10 метров (радиус 5)

            if (visualCircle.GetComponent<Collider>() != null)
                visualCircle.GetComponent<Collider>().enabled = false; // Отключаем физику [3]

            Renderer circleRenderer = visualCircle.GetComponent<Renderer>();
            if (circleRenderer != null)
            {
                circleRenderer.material = new Material(Shader.Find("Sprites/Default"));
                circleRenderer.material.color = new Color(0f, 1f, 0f, 0.25f); // Полупрозрачный зеленый [3]
            }

            // 4. Спавним призраков мебели вокруг этого центра [3]
            if (DioramaState.IncludeFurniture)
            {
                foreach (var fData in DioramaState.PendingFurnitures)
                {
                    if (RM.code != null && RM.code.allBuildings != null)
                    {
                        Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                        if (prefab != null)
                        {
                            Transform ghost = UnityEngine.Object.Instantiate<Transform>(prefab, previewRootObj.transform);
                            ghost.name = fData.assetName + "_Ghost";

                            // Вычисляем смещение объекта относительно старого центра диорамы
                            Vector3 originalPos = new Vector3(fData.posX, fData.posY, fData.posZ);
                            Vector3 offset = originalPos - oldSceneCenter;

                            ghost.localPosition = offset;
                            ghost.localRotation = new Quaternion(fData.rotX, fData.rotY, fData.rotZ, fData.rotW);

                            // Важно: глушим все коллайдеры превью мебели, чтобы Raycast в них не врезался! [3]
                            foreach (var col in ghost.GetComponentsInChildren<Collider>())
                            {
                                col.enabled = false;
                            }
                        }
                    }
                }
            }
        }

        private void ConfirmPlacement()
        {
            DioramaState.IsPlacingPreview = false;
            DioramaState.IsFreePoseWindowOpen = true; // Возвращаем UI мода обратно

            Vector3 newCenter = previewRootObj.transform.position;
            Quaternion newRotation = previewRootObj.transform.rotation;

            // Удаляем временный корневой объект вместе со всеми призраками внутри него
            Destroy(previewRootObj);

            // Запускаем метод DioramaLoader со смещением координат
            DioramaLoader.SpawnSceneWithOffset(oldSceneCenter, newCenter, newRotation);
        }

        private void CancelPlacement()
        {
            DioramaState.IsPlacingPreview = false;
            DioramaState.IsFreePoseWindowOpen = true; // Возвращаем UI

            if (previewRootObj != null) Destroy(previewRootObj);
            Plugin.Log.LogInfo("[Diorama] Свободное размещение отменено игроком.");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
        private void OnDisable()
        {
            isPlacementMode = false;
            if (circleRenderer != null) circleRenderer.positionCount = 0;
        }
    }
}
