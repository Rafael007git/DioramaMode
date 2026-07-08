using UnityEngine;

namespace DioramaMode
{
    public class DioramaFreezeHelper : MonoBehaviour
    {
        private Animator targetAnimator;
        private bool originalRootMotion = false;

        private void Awake()
        {
            targetAnimator = GetComponent<Animator>();
        }

        public void LockAnimationsOnly()
        {
            // Фиксируем высоту ДО заморозки для лога
            float currentY = transform.position.y;

            if (targetAnimator != null)
            {
                originalRootMotion = targetAnimator.applyRootMotion;
                targetAnimator.applyRootMotion = false; // Запрещаем анимации двигать модель вверх
                targetAnimator.speed = 0f;              // Полная заморозка позы
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Plugin.Log.LogWarning($"[Diorama ДИАГНОСТИКА] Нажат Relax для {gameObject.name}. Заморожен на высоте Y = {currentY:F3}. Аниматор остановлен.");
            }
            else
            {
                Plugin.Log.LogError($"[Diorama ДИАГНОСТИКА] Критическая ошибка: У {gameObject.name} не найден Animator при нажатии Relax!");
            }
        }

        public void Thaw()
        {
            if (targetAnimator != null)
            {
                targetAnimator.applyRootMotion = originalRootMotion;
                targetAnimator.speed = 1f;
            }
            Plugin.Log.LogInfo($"[Diorama ДИАГНОСТИКА] {gameObject.name} разморожен на выходе из меню.");
            UnityEngine.Object.Destroy(this);
        }
    }
}
