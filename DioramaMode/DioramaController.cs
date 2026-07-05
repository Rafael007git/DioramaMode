using System;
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

            // Делаем линию чуть потолще для лучшей видимости
            circleRenderer.startWidth = 0.08f;
            circleRenderer.endWidth = 0.08f;
            circleRenderer.positionCount = 0;
            circleRenderer.useWorldSpace = true;

            // Используем Unlit/Color — этот шейдер горит сам по себе и игнорирует темноту или тени замка
            Shader unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default"); // Резервный вариант

            if (unlitShader != null)
            {
                Material lineMaterial = new Material(unlitShader);
                lineMaterial.color = new Color(0f, 1f, 0f, 0.8f); // Яркий зеленый
                circleRenderer.material = lineMaterial;
            }

            // Принудительно заставляем линию рендериться поверх прозрачных объектов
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
            if (!isPlacementMode) return;

            // 1. Сброс режима на Праве Клик Мыши (ПКМ)
            if (Input.GetMouseButtonDown(1))
            {
                CancelPlacementMode();
                return;
            }

            // 2. Изменение диаметра круга колесиком мыши (сглаженное)
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                // Умножаем на 1f вместо 5f для плавного изменения радиуса по 10-20 см за тик
                circleRadius = Mathf.Clamp(circleRadius + (scroll * 0.5f), 0.2f, 15f);
                Plugin.Log.LogInfo($"[Diorama] Радиус круга изменен на: {circleRadius:F1} м.");
            }

            // 3. Математика луча (Рейкастинг) из камеры через курсор мыши
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);

                // Берем реальную высоту, на которой сейчас стоит игрок в замке
                float playerHeight = 0f;
                if (Player.code != null)
                {
                    playerHeight = Player.code.transform.position.y;
                }

                // Создаем плоскость строго на уровне ног суккуба игрока
                Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, playerHeight, 0f));

                float enter;
                if (groundPlane.Raycast(ray, out enter))
                {
                    currentCenterPoint = ray.GetPoint(enter);
                    DrawCircle(currentCenterPoint, circleRadius);

                    // 4. Подтверждение выбора области на Левый Клик Мыши (ЛКМ)
                    if (Input.GetMouseButtonDown(0))
                    {
                        ExecuteDioramaCapture();
                    }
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

                // Приподнимаем круг на 15 см над полом, чтобы он точно не утонул в коврах или плитах
                circleRenderer.SetPosition(i, new Vector3(center.x + x, center.y + 0.15f, center.z + z));
            }
        }

        private void ExecuteDioramaCapture()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0; // Скрываем круг линии

            // Вызываем наш новый сканер сцены!
            DioramaSerializer.CaptureAndSaveScene(currentCenterPoint, circleRadius);
        }

        private void CancelPlacementMode()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0;
            Plugin.Log.LogInfo("[Diorama] Выбор области отменен игроком.");
        }

        private void OnDisable()
        {
            isPlacementMode = false;
            if (circleRenderer != null) circleRenderer.positionCount = 0;
        }

    }
}
