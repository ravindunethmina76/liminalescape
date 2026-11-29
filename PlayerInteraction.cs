using UnityEngine;

namespace LiminalEscape
{
    public sealed class PlayerInteraction : MonoBehaviour
    {
        public Camera view;
        public string prompt;
        readonly Collider[] nearbyDoorColliders = new Collider[32];
        PortalAltar nearbyPortal;

        bool HandleReadyPortal()
        {
            if (!nearbyPortal) nearbyPortal = FindFirstObjectByType<PortalAltar>();
            if (!nearbyPortal || !nearbyPortal.CanInteractFrom(view.transform.position)) return false;
            prompt = "[E] Enter Portal";
            if (Input.GetKeyDown(KeyCode.E)) nearbyPortal.Use();
            return true;
        }

        LockableDoor FindNearbyDoor()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 2.2f,
                nearbyDoorColliders, ~0, QueryTriggerInteraction.Collide);
            LockableDoor nearest = null;
            float best = 2.2f * 2.2f;
            for (int i = 0; i < count; i++)
            {
                var door = nearbyDoorColliders[i].GetComponentInParent<LockableDoor>();
                if (!door || !door.leaf || !door.leaf.parent) continue;
                Vector3 local = door.leaf.parent.InverseTransformPoint(transform.position);
                if (Mathf.Abs(local.x) > 1.15f || Mathf.Abs(local.z) > 2f) continue;
                Vector3 toward = door.transform.position - view.transform.position;
                float distance = toward.sqrMagnitude;
                if (distance >= best || Vector3.Dot(view.transform.forward, toward.normalized) < .25f) continue;
                nearest = door;
                best = distance;
            }
            return nearest;
        }

        void HandleDoor(LockableDoor door)
        {
            if (door.locked)
            {
                if (door.requiresKey)
                    prompt = !string.IsNullOrEmpty(door.keyId)
                        ? (GameState.Instance.ownedKeyIds.Contains(door.keyId)
                            ? "[E] Unlock " + door.keySymbol + " room"
                            : "Locked " + door.keySymbol + " — find matching key")
                        : "[E] Unlock with Key";
                else prompt = "[E] Unlock and Open Door";
            }
            else prompt = door.open ? "[E] Close Door" : "[E] Open Door";
            if (Input.GetKeyDown(KeyCode.E)) door.Toggle();
            if (Input.GetKeyDown(KeyCode.L)) door.ToggleLock();
        }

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
                var nearbyDoor = FindNearbyDoor();
                if (nearbyDoor) { HandleDoor(nearbyDoor); return; }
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
                    return;
                }
                HandleReadyPortal();
                return;
            }

            var pickup = hit.collider.GetComponentInParent<WorldPickup>();
            var door = hit.collider.GetComponentInParent<LockableDoor>();
            var lightSwitch = hit.collider.GetComponentInParent<RoomLightSwitch>();
            var altar = hit.collider.GetComponentInParent<PortalAltar>();
            if (!pickup && !door && !lightSwitch && !altar) door = FindNearbyDoor();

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
                HandleDoor(door);
            }
            else if (altar)
            {
                prompt = altar.Count >= altar.requiredCount
                    ? "[E] Enter Portal"
                    : $"Altar ({altar.Count}/{altar.requiredCount} Relics)";
                if (Input.GetKeyDown(KeyCode.E)) altar.Use();
            }
            else HandleReadyPortal();
        }
    }
}
