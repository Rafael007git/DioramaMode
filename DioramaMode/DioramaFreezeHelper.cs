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
            if (targetAnimator != null)
            {
                originalRootMotion = targetAnimator.applyRootMotion;
                targetAnimator.applyRootMotion = false; // Запрещаем анимации двигать модель вверх
                targetAnimator.speed = 0f;              // Полная заморозка позы
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Plugin.Log.LogInfo($"[Diorama Freeze] Аниматор {gameObject.name} успешно расслаблен (speed=0).");
        }

        public void Thaw()
        {
            if (targetAnimator != null)
            {
                targetAnimator.applyRootMotion = originalRootMotion;
                targetAnimator.speed = 1f;
            }
            UnityEngine.Object.Destroy(this);
        }
    }
}
