using UnityEngine;

namespace LiminalEscape
{
    public sealed class PlayerInteraction : MonoBehaviour
    {
        public Camera view;
        public string prompt;

        void Update()
        {
            prompt = "";
            if (!view || !GameState.Instance || GameState.Instance.health <= 0f) return;

            var hits = Physics.RaycastAll(view.transform.position, view.transform.forward, 5f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            RaycastHit hit = default;
            bool found = false;
            foreach (var candidate in hits)
            {
                if (candidate.collider.isTrigger && !candidate.collider.GetComponentInParent<LockableDoor>()) continue;
                hit = candidate;
                found = true;
                break;
            }
            if (!found)
            {
                WorldPickup nearest = null;
                float best = 3.5f;
                foreach (var item in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
                {
                    float distance = Vector3.Distance(transform.position, item.transform.position);
                    if (distance < best) { best = distance; nearest = item; }
                }
                if (nearest)
                {
                    prompt = "[E] Pick up " + nearest.displayName;
                    if (Input.GetKeyDown(KeyCode.E)) nearest.Collect();
                }
                return;
            }

            var pickup = hit.collider.GetComponentInParent<WorldPickup>();
            var door = hit.collider.GetComponentInParent<LockableDoor>();
            var lightSwitch = hit.collider.GetComponentInParent<RoomLightSwitch>();
            var altar = hit.collider.GetComponentInParent<PortalAltar>();

            if (pickup)
            {
                prompt = "[E] Pick up " + pickup.displayName;
                if (Input.GetKeyDown(KeyCode.E)) pickup.Collect();
            }
            else if (lightSwitch)
            {
                prompt = lightSwitch.isOn ? "[E] Turn lights OFF" : "[E] Turn lights ON";
                if (Input.GetKeyDown(KeyCode.E)) lightSwitch.Toggle();
            }
            else if (door)
            {
                if (door.locked)
                {
                    if (door.requiresKey)
                        prompt = !string.IsNullOrEmpty(door.keyId)
                            ? (GameState.Instance.ownedKeyIds.Contains(door.keyId)
                                ? "[E] Unlock " + door.keySymbol + " room"
                                : "Locked " + door.keySymbol + " — find matching key")
                            : GameState.Instance.keys > 0 ? "[E] Unlock with Key" : "Locked — Find a Key";
                    else
                        prompt = "[E] Locked  [L] Unlock";
                }
                else
                {
                    prompt = "[E] Open / close  [L] Lock";
                }
                if (Input.GetKeyDown(KeyCode.E)) door.Toggle();
                if (Input.GetKeyDown(KeyCode.L)) door.ToggleLock();
            }
            else if (altar)
            {
                prompt = altar.Count >= altar.requiredCount
                    ? "[E] Enter Portal"
                    : $"Altar ({altar.Count}/{altar.requiredCount} Relics)";
                if (Input.GetKeyDown(KeyCode.E)) altar.Use();
            }
        }
    }
}
