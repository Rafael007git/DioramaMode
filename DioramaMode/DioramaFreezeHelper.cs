using UnityEngine;

namespace DioramaMode
{
    // === КОМПОНЕНТ ДЛЯ РЕАЛИЗАЦИИ МЕХАНИКИ STAY THAT WAY И БОРЬБЫ С ВСПЛЫТИЕМ ===
    public class DioramaFreezeHelper : MonoBehaviour
    {
        private Animator targetAnimator;
        private CharacterController charController;
        private Rigidbody physRigidbody;

        private bool originalRootMotion = false;
        private bool physicsDisabled = false;

        private void Awake()
        {
            targetAnimator = GetComponent<Animator>();
            charController = GetComponent<CharacterController>();
            physRigidbody = GetComponent<Rigidbody>();
        }

        public void LockPhysicsAndAnimations()
        {
            // Фиксируем координаты, на которые нас поставил плагин, до того как физика движка успеет их сместить
            Vector3 currentLockedPos = transform.position;
            Quaternion currentLockedRot = transform.rotation;

            // === БАГФИКС 1: ОТКЛЮЧЕНИЕ ФИЗИЧЕСКОГО ВЫТАЛКИВАНИЯ ИЗ ПОЛА ===
            if (charController != null && charController.enabled)
            {
                charController.enabled = false;
                physicsDisabled = true;
            }
            if (physRigidbody != null)
            {
                physRigidbody.isKinematic = true; // Отключаем гравитацию и коллизии Unity
                physicsDisabled = true;
            }

            // Принудительно возвращаем на исходную точку, предотвращая микро-рывок вверх
            transform.position = currentLockedPos;
            transform.rotation = currentLockedRot;

            // Замораживаем Аниматор (speed = 0f)
            if (targetAnimator != null)
            {
                originalRootMotion = targetAnimator.applyRootMotion;

                // ОТКЛЮЧАЕМ Root Motion, чтобы игра не двигала капсулу персонажа по своей воле
                targetAnimator.applyRootMotion = false;
                targetAnimator.speed = 0f;
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Plugin.Log.LogInfo($"[Diorama Freeze Helper] Физика и RootMotion для {gameObject.name} успешно заблокированы. Персонаж зафиксирован в полу.");
        }

        // Метод для вызова при закрытии меню, чтобы вернуть ИИ-компаньонкам свободу движения
        public void Thaw()
        {
            if (targetAnimator != null)
            {
                targetAnimator.applyRootMotion = originalRootMotion;
                targetAnimator.speed = 1f;
            }

            if (physicsDisabled)
            {
                if (charController != null) charController.enabled = true;
                if (physRigidbody != null) physRigidbody.isKinematic = false;
            }

            Plugin.Log.LogInfo($"[Diorama Freeze Helper] {gameObject.name} успешно возвращен в игровой цикл физики.");
            UnityEngine.Object.Destroy(this);
        }
    }
}
