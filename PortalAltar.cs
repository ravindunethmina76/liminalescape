using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class PortalAltar : MonoBehaviour
    {
        public int level;
        public int requiredCount = 10;
        public Renderer portal;
        const float ReadyInteractionRadius = 5f;

        public static readonly string[][] CollectibleNames =
        {
            new[] { "Chalkboard Key", "Broken Bell", "Class Photo", "Principal's Seal", "Music Box",
                "Torn Timetable", "Class Ring", "Lab Specimen", "Student ID", "Caretaker's Locket" },
            new[] { "Master Keycard", "Room 217 Tag", "Lobby Bell", "Bloody Ledger", "Suite Key",
                "Elevator Token", "Lost Visitor Pass", "Faded Floor Plan", "Night Clerk's Tape", "Service Badge" },
            new[] { "Iron Chalice", "Crypt Key", "Cursed Rosary", "Bone Relic", "Soul Lantern",
                "Gravedigger's Token", "Mourning Locket", "Burial Ledger", "Ashen Candle", "Widow's Veil" }
        };

        void Start()
        {
            if (level < 1 || level > CollectibleNames.Length) return;
            var names = CollectibleNames[level - 1];
            requiredCount = names.Length;

            // Existing scenes contain five relics. Supply any missing relics at
            // runtime; scenes rebuilt by LiminalBuild already contain all ten.
            var originals = new WorldPickup[5];
            var present = new bool[names.Length];
            foreach (var pickup in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
            {
                if (pickup.kind != PickupKind.Puzzle || string.IsNullOrEmpty(pickup.itemId)) continue;
                var parts = pickup.itemId.Split(':');
                if (parts.Length != 2 || parts[0] != level.ToString() ||
                    !int.TryParse(parts[1], out int index) || index < 0 || index >= names.Length) continue;
                present[index] = true;
                if (index < originals.Length) originals[index] = pickup;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (present[i]) continue;
                var source = originals[i % originals.Length];
                if (!source)
                {
                    foreach (var candidate in originals)
                        if (candidate) { source = candidate; break; }
                }
                if (!source) { Debug.LogError("No relic artwork found for level " + level); break; }
                var copy = Instantiate(source, source.transform.parent);
                copy.name = names[i];
                copy.displayName = names[i];
                copy.itemId = level + ":" + i;
            }
        }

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

        public bool CanInteractFrom(Vector3 eyePosition)
        {
            Vector3 target = portal ? portal.bounds.center : transform.position + Vector3.up;
            Vector3 horizontal = target - eyePosition;
            horizontal.y = 0f;
            if (horizontal.sqrMagnitude > ReadyInteractionRadius * ReadyInteractionRadius || Count < requiredCount)
                return false;

            if (!Physics.Linecast(eyePosition, target, out var hit, ~0, QueryTriggerInteraction.Ignore))
                return true;
            return hit.collider.GetComponentInParent<PortalAltar>() == this ||
                (portal && hit.collider.gameObject == portal.gameObject);
        }

        public void Use()
        {
            if (Count >= requiredCount && GameState.Instance) GameState.Instance.AdvanceLevel(level);
        }
    }
}
