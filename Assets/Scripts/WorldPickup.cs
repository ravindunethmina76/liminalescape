using UnityEngine;

namespace LiminalEscape
{
    public sealed class WorldPickup : MonoBehaviour
    {
        public PickupKind kind;
        public string displayName = "Item";
        public string itemId;
        public string keyId;

        void Start()
        {
            if (kind != PickupKind.Puzzle || !GameState.Instance) return;
            int index = 0;
            if (!string.IsNullOrEmpty(itemId))
            {
                var parts = itemId.Split(':');
                if (parts.Length > 1) int.TryParse(parts[1], out index);
            }

            var choices = new[]
            {
                new Vector2Int(1, 2),
                new Vector2Int(-2, 1),
                new Vector2Int(3, -1),
                new Vector2Int(-3, -2),
                new Vector2Int(2, 4),
                new Vector2Int(-4, 3),
                new Vector2Int(4, -3),
                new Vector2Int(-1, -4)
            };

            var random = new System.Random(GameState.Instance.retrySeed + (itemId != null ? itemId.GetHashCode() : 0));
            for (int i = choices.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                var temp = choices[i];
                choices[i] = choices[j];
                choices[j] = temp;
            }

            var chunk = choices[index % choices.Length];
            transform.position = new Vector3(chunk.x * 20f + 10f, transform.position.y, chunk.y * 20f + 5f);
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
            Destroy(gameObject);
        }
    }
}
