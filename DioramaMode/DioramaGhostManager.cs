using UnityEngine;
using System.Collections.Generic;

namespace DioramaMode
{
    public static class DioramaGhostManager
    {
        private static List<GameObject> activeGhosts = new List<GameObject>();
        private static Material ghostMaterial;

        // Генерация полупрозрачного голубого материала
        private static Material GetGhostMaterial()
        {
            if (ghostMaterial == null)
            {
                Shader standardShader = Shader.Find("Standard");
                ghostMaterial = new Material(standardShader);

                // Перевод материала в режим Transparent (Прозрачность)
                ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                ghostMaterial.SetInt("_ZWrite", 0);
                ghostMaterial.DisableKeyword("_ALPHATEST_ON");
                ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
                ghostMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                ghostMaterial.renderQueue = 3000;

                // Красивый неоново-голубой цвет с альфа-прозрачностью 40%
                ghostMaterial.SetColor("_Color", new Color(0.0f, 0.5f, 1.0f, 0.40f));

                // Легкое свечение (Emission)
                ghostMaterial.EnableKeyword("_EMISSION");
                ghostMaterial.SetColor("_EmissionColor", new Color(0.0f, 0.2f, 0.4f));
            }
            return ghostMaterial;
        }

        // Спавн призраков при активации режима Free Placing
        public static void CreateGhosts(Vector3 centerPos, Quaternion centerRot, Vector3 oldCenterPoint)
        {
            ClearGhosts();
            Material mat = GetGhostMaterial();

            Plugin.Log.LogWarning($"[Diorama Призраки] Создание голограмм для {DioramaState.PendingCharacters.Count} персонажей...");

            foreach (var cData in DioramaState.PendingCharacters)
            {
                GameObject originalObj = GameObject.Find(cData.characterName);
                if (originalObj == null) continue;

                SkinnedMeshRenderer bodyRenderer = null;
                var allRenderers = originalObj.GetComponentsInChildren<SkinnedMeshRenderer>();

                foreach (var r in allRenderers)
                {
                    string rName = r.name.ToLower();
                    if ((rName.Contains("body") || rName.Contains("nude") || rName.Contains("skin") || rName.Contains("base"))
                        && !rName.Contains("cloth") && !rName.Contains("hair") && !rName.Contains("armor") && !rName.Contains("pant"))
                    {
                        bodyRenderer = r;
                        break;
                    }
                }

                if (bodyRenderer == null && allRenderers.Length > 0) bodyRenderer = allRenderers[0];
                if (bodyRenderer == null) continue;

                GameObject ghostObj = new GameObject($"GhostPreview_{cData.characterName}");

                Mesh bakedMesh = new Mesh();
                bodyRenderer.BakeMesh(bakedMesh);

                MeshFilter filter = ghostObj.AddComponent<MeshFilter>();
                filter.mesh = bakedMesh;

                MeshRenderer renderer = ghostObj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var tracker = ghostObj.AddComponent<DioramaGhostTracker>();
                // Передаем старый центр напрямую сюда!
                tracker.Setup(cData.posX, cData.posY, cData.posZ, cData.rotX, cData.rotY, cData.rotZ, cData.rotW, oldCenterPoint);

                tracker.UpdatePosition(centerPos, centerRot);
                activeGhosts.Add(ghostObj);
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
