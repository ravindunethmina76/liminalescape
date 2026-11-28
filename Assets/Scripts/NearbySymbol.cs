using UnityEngine;

namespace LiminalEscape
{
    public sealed class NearbySymbol : MonoBehaviour
    {
        public float revealDistance = 2.2f;

        Renderer symbolRenderer;
        Transform player;

        void Awake()
        {
            symbolRenderer = GetComponent<Renderer>();
            if (symbolRenderer) symbolRenderer.enabled = false;
        }

        void Update()
        {
            if (!symbolRenderer) return;
            if (!player)
            {
                var controller = FindFirstObjectByType<FirstPersonController>();
                if (controller) player = controller.transform;
            }
            symbolRenderer.enabled = player &&
                (player.position - transform.position).sqrMagnitude <= revealDistance * revealDistance;
        }
    }
}
