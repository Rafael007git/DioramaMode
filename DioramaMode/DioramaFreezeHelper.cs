using UnityEngine;
using UnityEngine.AI;

namespace DioramaMode
{
    public class DioramaFreezeHelper : MonoBehaviour
    {
        private Animator targetAnimator;
        private bool originalRootMotion = false;

        // Хранилище исходных состояний физики игры для безопасного отката назад
        private bool hadThirdPersonCharacter = false;
        private bool hadNavMeshAgent = false;

        private void Awake()
        {
            targetAnimator = GetComponent<Animator>();
        }

        public void LockAnimationsOnly()
        {
            float currentY = transform.position.y;

            // 1. Усыпляем Аниматор и гасим Root Motion, чтобы кости не тянули тело к полу
            if (targetAnimator != null)
            {
                originalRootMotion = targetAnimator.applyRootMotion;
                targetAnimator.applyRootMotion = false;
                targetAnimator.speed = 0f;
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            // 2. СНИМАЕМ НАРУЧНИКИ ФИЗИКИ (Фикс для левитации по оси Y)
            // Отключаем ThirdPersonCharacter игры, который роняет модель на пол
            var tpc = GetComponent<ThirdPersonCharacter>();
            if (tpc != null && tpc.enabled)
            {
                tpc.enabled = false;
                hadThirdPersonCharacter = true;
            }

            // Отключаем навигационную сетку пола
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
                hadNavMeshAgent = true;
            }

            // Замораживаем Rigidbody, как это делает оригинальная игра
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.constraints = RigidbodyConstraints.FreezeAll;
            }

            Plugin.Log.LogWarning($"[Diorama] Персонаж {gameObject.name} РАССЛАБЛЕН на высоте Y = {currentY:F3}. Физика земли отключена.");
        }

        public void Thaw()
        {
            // Возвращаем аниматор в исходное состояние
            if (targetAnimator != null)
            {
                targetAnimator.applyRootMotion = originalRootMotion;
                targetAnimator.speed = 1f;
            }

            // Аккуратно возвращаем физику игры НАЗАД только если она была активна до диорамы
            if (hadThirdPersonCharacter)
            {
                var tpc = GetComponent<ThirdPersonCharacter>();
                if (tpc != null) tpc.enabled = true;
            }

            if (hadNavMeshAgent)
            {
                var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null) agent.enabled = true;
            }

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.constraints = RigidbodyConstraints.FreezeRotation; // Дефолтный зажим игры
            }

            Plugin.Log.LogInfo($"[Diorama] Физика персонажа {gameObject.name} успешно восстановлена при выходе.");
            UnityEngine.Object.Destroy(this);
        }
    }
}
