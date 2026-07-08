using UnityEngine;

namespace DioramaMode
{
    // === КОМПОНЕНТ ДЛЯ МЕХАНИКИ STAY THAT WAY И ИЗОЛЯЦИИ ВЫСОТЫ ===
    public class DioramaFreezeHelper : MonoBehaviour
    {
        private Animator targetAnimator;
        private CharacterController charController;
        private Rigidbody physRigidbody;

        private bool originalRootMotion = false;
        private bool physicsDisabled = false;

        // === ОБЪЯВЛЕНИЕ ПЕРЕМЕННЫХ ФИКСАЦИИ (ИСПРАВЛЕНИЕ ОШИБОК 2 и 3) ===
        private Vector3 lockedPosition;
        private Quaternion lockedRotation;
        private bool isLocked = false;

        private void Awake()
        {
            targetAnimator = GetComponent<Animator>();
            charController = GetComponent<CharacterController>();
            physRigidbody = GetComponent<Rigidbody>();
        }

        public void LockPhysicsAndAnimations(Vector3 targetPos, Quaternion targetRot)
        {
            // Принудительно возвращаем персонажа вниз на высоту из JSON
            transform.position = targetPos;
            transform.rotation = targetRot;

            // Запоминаем эту позицию для ежекадрового удержания
            lockedPosition = targetPos;
            lockedRotation = targetRot;
            isLocked = true;

            // Отключением стандартную физику
            if (charController != null && charController.enabled)
            {
                charController.enabled = false;
                physicsDisabled = true;
            }
            if (physRigidbody != null)
            {
                physRigidbody.isKinematic = true;
                physicsDisabled = true;
            }

            // Отключаем встроенные IK/Ground скрипты игры, которые могут тянуть ноги вверх
            MonoBehaviour[] allScripts = GetComponents<MonoBehaviour>();
            foreach (var script in allScripts)
            {
                if (script == null) continue;
                string scriptName = script.GetType().Name.ToLower();
                if (scriptName.Contains("ik") || scriptName.Contains("ground") || scriptName.Contains("snap"))
                {
                    script.enabled = false;
                }
            }

            // Замораживаем Аниматор
            if (targetAnimator != null)
            {
                originalRootMotion = targetAnimator.applyRootMotion;
                targetAnimator.applyRootMotion = false;
                targetAnimator.speed = 0f;
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Plugin.Log.LogInfo($"[Diorama Блокатор] Физика заблокирована для {gameObject.name}. Координаты зафиксированы.");
        }

        // ЕЖЕКАДРОВЫЙ КОНТРОЛЬ ВЫСОТЫ
        private void LateUpdate()
        {
            if (isLocked)
            {
                transform.position = lockedPosition;
                transform.rotation = lockedRotation;
            }
        }

        public void Thaw()
        {
            isLocked = false;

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

            // Включаем обратно все IK/Ground скрипты
            MonoBehaviour[] allScripts = GetComponents<MonoBehaviour>();
            foreach (var script in allScripts)
            {
                if (script == null) continue;
                string scriptName = script.GetType().Name.ToLower();
                if (scriptName.Contains("ik") || scriptName.Contains("ground") || scriptName.Contains("snap"))
                {
                    script.enabled = true;
                }
            }

            Plugin.Log.LogInfo($"[Diorama Блокатор] Фиксация снята для {gameObject.name}.");
            UnityEngine.Object.Destroy(this);
        }
    }
}
