using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class PortalAltar : MonoBehaviour
    {
        public int level;
        public int requiredCount = 5;
        public Renderer portal;

        public int Count
        {
            get
            {
                int n = 0;
                if (!GameState.Instance) return 0;
                foreach (var id in GameState.Instance.collected)
                    if (id.StartsWith(level + ":")) n++;
                return n;
            }
        }

        void Update()
        {
            if (portal) portal.enabled = Count >= requiredCount;
        }

        public void Use()
        {
            if (Count >= requiredCount && GameState.Instance) GameState.Instance.AdvanceLevel(level);
        }
    }
}
