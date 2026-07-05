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
            // Создаем игровой объект для отрисовки круга на полу
            GameObject lineObj = new GameObject("Diorama_Circle_Renderer");
            lineObj.transform.SetParent(this.transform);
            circleRenderer = lineObj.AddComponent<LineRenderer>();

            // Настраиваем толщину линии зеленого круга
            circleRenderer.startWidth = 0.05f;
            circleRenderer.endWidth = 0.05f;
            circleRenderer.positionCount = 0;
            circleRenderer.useWorldSpace = true;

            // Используем стандартный спрайтовый шейдер Unity, чтобы не зависеть от материалов игры
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                Material lineMaterial = new Material(spriteShader);
                lineMaterial.color = new Color(0f, 1f, 0f, 0.5f); // Зеленый, полупрозрачный
                circleRenderer.material = lineMaterial;
            }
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

            // 2. Изменение диаметра круга колесиком мыши
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                circleRadius = Mathf.Clamp(circleRadius + (scroll * 5f), 0.5f, 20f);
                Plugin.Log.LogInfo($"[Diorama] Радиус круга изменен на: {circleRadius} м.");
            }

            // 3. Математика луча (Рейкастинг) из камеры через курсор мыши
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                // Создаем виртуальную горизонтальную плоскость на уровне пола (высота Y = 0)
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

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

                // Приподнимаем линию на 5 см над полом, чтобы она не мерцала в текстурах земли
                circleRenderer.SetPosition(i, new Vector3(center.x + x, center.y + 0.05f, center.z + z));
            }
        }

        private void ExecuteDioramaCapture()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0; // Скрываем круг линии
            Plugin.Log.LogWarning($"[Diorama] Область зафиксирована! Точка центра: {currentCenterPoint}, Радиус: {circleRadius} м. Начинаем сбор костей и мебели...");

            // Сюда в будущем прикрутим вызов сериализатора:
            // DioramaSerializer.SaveScene(currentCenterPoint, circleRadius);
        }

        private void CancelPlacementMode()
        {
            isPlacementMode = false;
            circleRenderer.positionCount = 0;
            Plugin.Log.LogInfo("[Diorama] Выбор области отменен игроком.");
        }
    }
}
