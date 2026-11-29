using System.Collections.Generic;
using UnityEngine;

namespace LiminalEscape
{
    public sealed class WorldPickup : MonoBehaviour
    {
        public PickupKind kind;
        public string displayName = "Item";
        public string itemId;
        public string keyId;
        Vector2Int targetChunk;
        int placementSeed;
        bool hasTargetChunk;
        bool placedSafely;

        void Awake()
        {
            // Relics and supplies are interactions, not physical obstacles. Some
            // imported prefabs contain oversized colliders that can eject the
            // CharacterController when the player approaches them.
            foreach (var oldCollider in GetComponentsInChildren<Collider>(true))
                oldCollider.enabled = false;

            var hitbox = gameObject.AddComponent<BoxCollider>();
            var renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                hitbox.center = transform.InverseTransformPoint(bounds.center);
                Vector3 scale = transform.lossyScale;
                hitbox.size = new Vector3(
                    Mathf.Max(.25f, bounds.size.x / Mathf.Max(.001f, Mathf.Abs(scale.x))),
                    Mathf.Max(.25f, bounds.size.y / Mathf.Max(.001f, Mathf.Abs(scale.y))),
                    Mathf.Max(.25f, bounds.size.z / Mathf.Max(.001f, Mathf.Abs(scale.z))));
            }
            else
            {
                hitbox.center = Vector3.up * .3f;
                hitbox.size = Vector3.one * .6f;
            }
            hitbox.isTrigger = true;
        }

        void Start()
        {
            if (kind != PickupKind.Puzzle || !GameState.Instance) return;
            var parts = string.IsNullOrEmpty(itemId) ? new string[0] : itemId.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int level) ||
                !int.TryParse(parts[1], out int index) || index < 0 || index >= 10) return;

            var choices = new List<Vector2Int>();
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 4; z++)
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 1 && Mathf.Abs(x) + Mathf.Abs(z) <= 6)
                    choices.Add(new Vector2Int(x, z));

            int layoutSeed = unchecked(GameState.Instance.retrySeed ^ (level * 73856093));
            var random = new System.Random(layoutSeed);
            for (int i = choices.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                var swap = choices[i];
                choices[i] = choices[j];
                choices[j] = swap;
            }

            var spread = new List<Vector2Int>(10);
            foreach (var choice in choices)
            {
                bool tooClose = false;
                foreach (var earlier in spread)
                    if ((choice - earlier).sqrMagnitude < 4) { tooClose = true; break; }
                if (tooClose) continue;
                spread.Add(choice);
                if (spread.Count == 10) break;
            }
            if (spread.Count < 10)
                foreach (var choice in choices)
                {
                    if (spread.Contains(choice)) continue;
                    spread.Add(choice);
                    if (spread.Count == 10) break;
                }

            targetChunk = spread[index];
            placementSeed = unchecked(layoutSeed ^ (index * 83492791));
            hasTargetChunk = true;
            transform.position = new Vector3(targetChunk.x * 20f + 10f, transform.position.y,
                targetChunk.y * 20f + 10f);
        }

        public static void PlacePuzzlePickupsInChunk(Vector2Int chunk, Transform root, Collider floor)
        {
            Physics.SyncTransforms();
            foreach (var pickup in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
            {
                if (pickup.kind != PickupKind.Puzzle || !pickup.hasTargetChunk ||
                    pickup.placedSafely || pickup.targetChunk != chunk) continue;
                pickup.PlaceSafely(root, floor);
            }
        }

        void PlaceSafely(Transform chunkRoot, Collider floor)
        {
            var random = new System.Random(placementSeed);
            for (int attempt = 0; attempt < 60; attempt++)
            {
                float x = 2.75f + (float)random.NextDouble() * 14.5f;
                float z = 2.75f + (float)random.NextDouble() * 14.5f;
                var point = chunkRoot.TransformPoint(new Vector3(x, transform.position.y, z));
                bool blocked = false;
                foreach (var hit in Physics.OverlapSphere(new Vector3(point.x, .75f, point.z), .7f,
                    ~0, QueryTriggerInteraction.Collide))
                {
                    if (hit == floor || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;
                transform.position = point;
                placedSafely = true;
                return;
            }
            Debug.LogWarning("Could not find an unobstructed relic spot in chunk " + targetChunk);
        }

        public void Collect()
        {
            var s = GameState.Instance;
            if (!s) return;
            if (kind == PickupKind.Puzzle)
            {
                if (s.collected.Contains(itemId)) return;
                s.collected.Add(itemId);
            }
            if (kind == PickupKind.Bandage) s.bandages++;
            if (kind == PickupKind.Pills) { s.pills++; }
            if (kind == PickupKind.HandgunAmmo) s.handgunAmmo += 12;
            if (kind == PickupKind.ShotgunAmmo) s.shotgunAmmo += 6;
            if (kind == PickupKind.Shotgun) s.shotgunUnlocked = true;
            if (kind == PickupKind.Battery) s.battery = Mathf.Min(100f, s.battery + 65f);
            if (kind == PickupKind.Key)
            {
                if (string.IsNullOrEmpty(keyId)) s.keys++;
                else if (s.ownedKeyIds.Add(keyId)) s.keys++;
            }
            if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.pickup, .6f);
            Destroy(gameObject);
        }
    }
}
