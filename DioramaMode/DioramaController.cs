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
        private List<FurnitureSaveData> pendingFurnitureData;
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
                lineMaterial.color = new Color(0f, 1f, 0f, 0.8f);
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
            // === РЕЖИМ 1: СОХРАНЕНИЕ СЦЕНЫ ===
            if (isPlacementMode)
            {
                if (Input.GetMouseButtonDown(1))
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
                        if (Input.GetMouseButtonDown(0))
                        {
                            ExecuteDioramaCapture();
                        }
                    }
                }
                return;
            }

            // === РЕЖИМ 2: СВОБОДНАЯ ЗАГРУЗКА (Размещение превью) ===
            if (DioramaState.IsPlacingPreview && previewRootObj != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit, 150f))
                {
                    previewRootObj.transform.position = hit.point;
                }
                else
                {
                    float playerHeight = (Player.code != null) ? Player.code.transform.position.y : 0f;
                    Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, playerHeight, 0f));
                    if (groundPlane.Raycast(ray, out float enter))
                    {
                        previewRootObj.transform.position = ray.GetPoint(enter);
                    }
                }

                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    currentPreviewRotation += scroll * 500f * Time.deltaTime;
                }
                previewRootObj.transform.rotation = Quaternion.Euler(0f, currentPreviewRotation, 0f);

                if (Input.GetMouseButtonDown(0))
                {
                    ConfirmPlacement();
                }
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelPlacement();
                }

                // Должно быть написано именно так (передаем трансформ previewRootObj):
                if (previewRootObj != null)
                {
                    DioramaGhostManager.UpdateGhostsPosition(previewRootObj.transform.position, previewRootObj.transform.rotation);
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
            DioramaState.IsFreePoseWindowOpen = false;
            currentPreviewRotation = 0f;

            if (DioramaState.PendingFurnitures.Count > 0)
            {
                var firstF = DioramaState.PendingFurnitures[0]; // Возвращаем [0]
                oldSceneCenter = new Vector3(firstF.posX, firstF.posY, firstF.posZ);
            }
            else if (DioramaState.PendingCharacters.Count > 0)
            {
                var firstC = DioramaState.PendingCharacters[0]; // Возвращаем [0]
                oldSceneCenter = new Vector3(firstC.posX, firstC.posY, firstC.posZ);
            }
            else
            {
                oldSceneCenter = Vector3.zero;
            }

            // === ВЫЧИСЛЕНИЕ ДИНАМИЧЕСКОГО РАДИУСА МАРКЕРА ===
            float maxDistance = 1.0f;

            foreach (var fData in DioramaState.PendingFurnitures)
            {
                Vector3 objPos = new Vector3(fData.posX, fData.posY, fData.posZ);
                float dist = Vector3.Distance(oldSceneCenter, objPos);
                if (dist > maxDistance) maxDistance = dist;
            }

            foreach (var cData in DioramaState.PendingCharacters)
            {
                Vector3 charPos = new Vector3(cData.posX, cData.posY, cData.posZ);
                float dist = Vector3.Distance(oldSceneCenter, charPos);
                if (dist > maxDistance) maxDistance = dist;
            }

            float markerScale = maxDistance * 2f;
            // ===============================================

            previewRootObj = new GameObject("Diorama_Placement_Preview");

            GameObject visualCircle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visualCircle.transform.SetParent(previewRootObj.transform);
            visualCircle.transform.localPosition = new Vector3(0, 0.02f, 0);
            visualCircle.transform.localScale = new Vector3(markerScale, 0.001f, markerScale);

            if (visualCircle.GetComponent<Collider>() != null)
                visualCircle.GetComponent<Collider>().enabled = false;

            // Возвращаем оригинальную расстановку контуров мебели, которая у вас была
            // (Ваш оригинальный код спавна превью мебели внутри previewRootObj)
            if (DioramaState.IncludeFurniture)
            {
                foreach (var fData in DioramaState.PendingFurnitures)
                {
                    if (RM.code != null && RM.code.allBuildings != null)
                    {
                        Transform prefab = RM.code.allBuildings.GetItemWithName(fData.assetName);
                        if (prefab != null)
                        {
                            Vector3 origPos = new Vector3(fData.posX, fData.posY, fData.posZ);
                            Quaternion origRot = new Quaternion(fData.rotX, fData.rotY, fData.rotZ, fData.rotW);

                            Vector3 offset = origPos - oldSceneCenter;
                            Transform previewChild = UnityEngine.Object.Instantiate<Transform>(prefab, previewRootObj.transform);
                            previewChild.localPosition = offset;
                            previewChild.localRotation = origRot;

                            // Отключаем коллайдеры превью мебели, чтобы мышка не спотыкалась
                            foreach (var col in previewChild.GetComponentsInChildren<Collider>()) col.enabled = false;
                        }
                    }
                }
            }

            // === ХОД ПРИЗРАКОВ: Спавним голограммы персонажей ===
            DioramaGhostManager.CreateGhosts(previewRootObj.transform.position, previewRootObj.transform.rotation, oldSceneCenter);
        }

        private void ConfirmPlacement()
        {
            DioramaState.IsPlacingPreview = false;
            Vector3 newCenter = previewRootObj.transform.position;
            Quaternion newRot = previewRootObj.transform.rotation;

            // Стираем голограммы
            DioramaGhostManager.ClearGhosts();

            if (previewRootObj != null)
            {
                UnityEngine.Object.Destroy(previewRootObj);
            }

            DioramaLoader.SpawnSceneWithOffset(oldSceneCenter, newCenter, newRot);
            DioramaState.IsFreePoseWindowOpen = true;
        }

        private void CancelPlacement()
        {
            DioramaState.IsPlacingPreview = false;

            // Стираем голограммы
            DioramaGhostManager.ClearGhosts();

            if (previewRootObj != null)
            {
                UnityEngine.Object.Destroy(previewRootObj);
            }
            DioramaState.IsFreePoseWindowOpen = true;
            Plugin.Log.LogInfo("[Diorama] Размещение диорамы отменено.");
        }


        // Обновление позиций голограмм при движении мыши (вызывается из Update)
        private void UpdateGhostsInPlacement()
        {
            if (DioramaState.IsPlacingPreview && previewRootObj != null)
            {
                DioramaGhostManager.UpdateGhostsPosition(previewRootObj.transform.position, previewRootObj.transform.rotation);
            }
        }
    }
}
