using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class HUDController : MonoBehaviour
    {
        public FirstPersonController player;
        public PlayerInteraction interaction;
        public WeaponController weapon;
        public PortalAltar altar;

        bool mapOpen;
        bool objectivesOpen;
        bool startScreenOpen;
        bool levelChooserOpen;
        bool wasPausedBeforeChooser;
        float timeScaleBeforeChooser;
        WorldPickup[] mapPickups = Array.Empty<WorldPickup>();
        ClownWeepingStalker[] activeClowns = Array.Empty<ClownWeepingStalker>();
        float nextMapScan;

        void Start()
        {
            startScreenOpen = player && SceneManager.GetActiveScene().buildIndex < 3;
            if (startScreenOpen) player.SetPaused(true);
        }

        static Color PickupColor(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Puzzle: return Color.yellow;
                case PickupKind.Shotgun: return Color.green;
                case PickupKind.Bandage: return new Color(1f, .35f, .35f);
                case PickupKind.Pills: return new Color(1f, .55f, .88f);
                case PickupKind.HandgunAmmo:
                case PickupKind.ShotgunAmmo: return new Color(1f, .72f, .2f);
                case PickupKind.Battery: return new Color(.35f, .9f, 1f);
                case PickupKind.Key: return new Color(1f, .95f, .55f);
                default: return Color.white;
            }
        }

        void DrawMiniMap()
        {
            if (!player) return;
            const float size = 216f;
            var map = new Rect(Screen.width - size - 16, 16, size, size);
            GUI.Box(map, "MINIMAP   [M]");
            var center = new Vector2(map.center.x, map.center.y + 4f);

            GUI.color = new Color(.65f, .65f, .65f, .4f);
            for (int i = -1; i <= 1; i++)
            {
                GUI.DrawTexture(new Rect(center.x - 84, center.y + i * 40, 168, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(center.x + i * 40, center.y - 84, 1, 168), Texture2D.whiteTexture);
            }

            GUI.color = Color.white;
            WorldPickup nearest = null;
            float nearestDistance = float.MaxValue;

            foreach (var pickup in mapPickups)
            {
                if (!pickup) continue;
                Vector3 displacement = pickup.transform.position - player.transform.position;
                if (pickup.kind == PickupKind.Puzzle)
                {
                    float distance = new Vector2(displacement.x, displacement.z).magnitude;
                    if (distance < nearestDistance) { nearest = pickup; nearestDistance = distance; }
                }

                Vector3 local = Quaternion.Inverse(player.transform.rotation) * displacement;
                var marker = new Vector2(Mathf.Clamp(local.x * 2f, -82, 82), Mathf.Clamp(-local.z * 2f, -82, 82));
                float dotSize = (pickup.kind == PickupKind.Puzzle || pickup.kind == PickupKind.Shotgun || pickup.kind == PickupKind.Key) ? 8f : 6f;
                GUI.color = PickupColor(pickup.kind);
                GUI.DrawTexture(new Rect(center.x + marker.x - dotSize * .5f, center.y + marker.y - dotSize * .5f, dotSize, dotSize), Texture2D.whiteTexture);
            }

            if (altar)
            {
                Vector3 local = Quaternion.Inverse(player.transform.rotation) * (altar.transform.position - player.transform.position);
                GUI.color = Color.cyan;
                GUI.DrawTexture(new Rect(center.x + Mathf.Clamp(local.x * 2f, -82, 82) - 5,
                    center.y + Mathf.Clamp(-local.z * 2f, -82, 82) - 5, 10, 10), Texture2D.whiteTexture);
            }

            GUI.color = Color.cyan;
            GUI.Label(new Rect(center.x - 6, center.y - 12, 24, 24), "▲");
            GUI.color = Color.white;

            if (nearest)
            {
                Vector3 local = Quaternion.Inverse(player.transform.rotation) * (nearest.transform.position - player.transform.position);
                string bearing = Mathf.Abs(local.x) < Mathf.Abs(local.z) * .4f
                    ? (local.z >= 0 ? "ahead" : "behind") : (local.x >= 0 ? "right" : "left");
                GUI.Label(new Rect(map.x + 8, map.yMax - 22, size - 12, 20),
                    nearest.displayName + "  " + nearestDistance.ToString("0") + "m " + bearing);
            }
            GUI.Label(new Rect(map.x + 6, map.yMax - 40, size - 10, 20), "Yel:Relic Cyn:Exit Med:Red/Pnk Bat:Blu Key/Ammo:Org");
        }

        void DrawObjectives(GameState state)
        {
            int level = SceneManager.GetActiveScene().buildIndex + 1;
            if (level < 1 || level > 3) return;
            var panel = new Rect(Screen.width - 236f, 246f, 220f, level < 3 ? 185f : 135f);
            GUI.Box(panel, "OBJECTIVES / OBTAINED");
            GUI.Label(new Rect(panel.x + 10f, panel.y + 28f, 200f, 22f),
                "Relics " + (altar ? altar.Count : 0) + "/" + (altar ? altar.requiredCount : 5) + "  → Portal");
            int line = 1;
            if (level < 3)
            {
                foreach (var pair in new[] { new[] { "sun", "◆ Sun room" }, new[] { "moon", "▲ Moon room" } })
                {
                    string id = level + ":" + pair[0];
                    string status = state.openedKeyDoors.Contains(id) ? "OPEN"
                        : state.ownedKeyIds.Contains(id) ? "KEY FOUND" : "FIND KEY";
                    GUI.Label(new Rect(panel.x + 10f, panel.y + 28f + 24f * line++, 205f, 22f), pair[1] + ": " + status);
                }
            }
            GUI.Label(new Rect(panel.x + 10f, panel.y + 32f + 24f * line++, 205f, 22f),
                "Keys " + state.keys + "  Bandages " + state.bandages);
            GUI.Label(new Rect(panel.x + 10f, panel.y + 32f + 24f * line, 205f, 22f),
                "Pills " + state.pills + "  Battery " + state.battery.ToString("0") + "%");
        }

        void DrawMap()
        {
            var box = new Rect(Screen.width / 2 - 280, Screen.height / 2 - 230, 560, 460);
            GUI.Box(box, "MAP   [M] Close");
            var origin = new Vector2(box.center.x, box.center.y);
            var playerPosition = player ? player.transform.position : Vector3.zero;

            foreach (var pickup in mapPickups)
            {
                if (!pickup) continue;
                var point = origin + new Vector2((pickup.transform.position.x - playerPosition.x) * 1.6f,
                    -(pickup.transform.position.z - playerPosition.z) * 1.6f);
                point.x = Mathf.Clamp(point.x, box.x + 12, box.xMax - 140);
                point.y = Mathf.Clamp(point.y, box.y + 26, box.yMax - 95);
                GUI.color = PickupColor(pickup.kind);
                string symbol = pickup.kind == PickupKind.Puzzle ? "◆ " : "• ";
                GUI.Label(new Rect(point.x, point.y, 170, 22), symbol + pickup.displayName);
            }

            if (altar)
            {
                var p = origin + new Vector2((altar.transform.position.x - playerPosition.x) * 1.6f,
                    -(altar.transform.position.z - playerPosition.z) * 1.6f);
                p.x = Mathf.Clamp(p.x, box.x + 12, box.xMax - 110);
                p.y = Mathf.Clamp(p.y, box.y + 26, box.yMax - 95);
                GUI.color = Color.cyan;
                GUI.Label(new Rect(p.x, p.y, 120, 22), "★ Portal");
            }

            GUI.color = Color.white;
            GUI.Label(new Rect(origin.x, origin.y, 100, 25), "● YOU");
            GUI.Label(new Rect(box.x + 28, box.yMax - 68, 500, 25),
                $"HP {GameState.Instance.health:0}%  Battery {GameState.Instance.battery:0}%  Keys {GameState.Instance.keys}");
            int req = altar ? altar.requiredCount : 5;
            GUI.Label(new Rect(box.x + 28, box.yMax - 42, 500, 25),
                $"Relics {(altar ? altar.Count : 0)}/{req}   •   [Space] Jump   •   [C/Ctrl] Crouch   •   Stare at the weeping enemy to destroy it");
        }

        void OnGUI()
        {
            var s = GameState.Instance;
            if (!s) return;
            if (s.isLoading) return;

            if (startScreenOpen)
            {
                var box = new Rect(Screen.width / 2 - 220f, Screen.height / 2 - 165f, 440f, 330f);
                string title = SceneManager.GetActiveScene().buildIndex == 0 ? "THE NIGHT SCHOOL"
                    : SceneManager.GetActiveScene().buildIndex == 1 ? "THE HAUNTED HOTEL" : "THE GRAVEYARD";
                GUI.Box(box, title);
                GUI.Label(new Rect(box.x + 45f, box.y + 48f, 350f, 48f),
                    "Find five relics. Survive what follows you.\nReach the portal to escape.");
                if (GUI.Button(new Rect(box.x + 85f, box.y + 115f, 270f, 48f), "START"))
                {
                    startScreenOpen = false;
                    player.SetPaused(false);
                }
                if (GUI.Button(new Rect(box.x + 85f, box.y + 177f, 270f, 48f), "RESTART LEVEL"))
                    s.StartLevel(SceneManager.GetActiveScene().buildIndex);
                GUI.Label(new Rect(box.x + 48f, box.y + 258f, 350f, 42f),
                    "WASD Move   Shift Sprint   Space Jump\nE Interact   F Torch   Escape Pause");
                return;
            }

            if (levelChooserOpen)
            {
                var box = new Rect(Screen.width / 2 - 180, Screen.height / 2 - 155, 360, 310);
                GUI.Box(box, "LEVEL CHOOSER");
                if (GUI.Button(new Rect(box.x + 45, box.y + 45, 270, 45), "Level 1 — Kindergarten")) ChooseLevel(0);
                if (GUI.Button(new Rect(box.x + 45, box.y + 100, 270, 45), "Level 2 — Backrooms")) ChooseLevel(1);
                if (GUI.Button(new Rect(box.x + 45, box.y + 155, 270, 45), "Level 3 — Graveyard")) ChooseLevel(2);
                if (GUI.Button(new Rect(box.x + 95, box.y + 225, 170, 40), "Close")) CloseLevelChooser();
                return;
            }

            if (player && player.IsPaused)
            {
                var center = new Rect(Screen.width / 2 - 190, Screen.height / 2 - 155, 380, 310);
                GUI.Box(center, "PAUSED");
                GUI.Label(new Rect(center.x + 35, center.y + 38, 320, 25), "Escape to resume");
                if (GUI.Button(new Rect(center.x + 70, center.y + 76, 240, 42), "Resume")) player.SetPaused(false);
                if (GUI.Button(new Rect(center.x + 70, center.y + 128, 240, 42), "Restart level"))
                {
                    player.SetPaused(false);
                    s.Retry();
                }
                if (GUI.Button(new Rect(center.x + 70, center.y + 180, 240, 42), "Quit game"))
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
                GUI.Label(new Rect(center.x + 30, center.y + 235, 330, 56), "WASD Move   Shift Sprint   C/Ctrl Crouch\nRMB Aim   LMB Fire   E Interact   F Torch");
                return;
            }

            if (mapOpen && s.health > 0f) DrawMap();
            if (!mapOpen && s.health > 0f) DrawMiniMap();
            if (objectivesOpen && !mapOpen && s.health > 0f) DrawObjectives(s);

            GUI.color = Color.white;
            GUI.Box(new Rect(12, 12, 575, 146), "");
            GUI.Label(new Rect(20, 18, 560, 26), $"Health {s.health:0}%   Stamina {s.stamina:0}%");
            GUI.Label(new Rect(20, 40, 560, 26), $"Bandages [3] {s.bandages}   Pills [4] {s.pills}   Keys: {s.keys}");
            if (GUI.Button(new Rect(405, 114, 165, 28), "Heal [H]")) HealQuick(s);
            if (weapon)
                GUI.Label(new Rect(20, 62, 500, 26), weapon.weapon == 0
                    ? $"[1] Handgun {weapon.handgunClip}/12 +{s.handgunAmmo} [R]"
                    : $"[2] Shotgun {weapon.shotgunClip}/6 +{s.shotgunAmmo} [R]");
            if (player && player.torch)
                GUI.Label(new Rect(20, 84, 300, 26), $"[F] Torch {(player.torch.enabled ? "ON" : "OFF")} ({s.battery:0}% Battery)");
            if (altar)
                GUI.Label(new Rect(310, 84, 240, 26), $"Relics {altar.Count}/{altar.requiredCount}");
            GUI.Label(new Rect(20, 108, 360, 26), (player && player.IsCrouching) ? "CROUCHING (Stealth)" : "[C/Ctrl] Crouch  [M] Map");

            // Show gaze-burn progress when freezing a Weeping Clown by looking at it.
            float bestObserve = 0f;
            foreach (var clown in activeClowns)
                if (clown && clown.IsFrozenByGaze && clown.ObserveProgress > bestObserve)
                    bestObserve = clown.ObserveProgress;

            if (bestObserve > 0f)
            {
                var barBg = new Rect(Screen.width / 2 - 120, Screen.height - 78, 240, 26);
                GUI.Box(barBg, "");
                GUI.color = Color.Lerp(Color.yellow, Color.red, bestObserve);
                GUI.DrawTexture(new Rect(barBg.x + 4, barBg.y + 4, (barBg.width - 8) * bestObserve, barBg.height - 8), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(barBg.x + 42, barBg.y + 3, 180, 22), $"GAZE LOCK {(bestObserve * 100f):0}%");
            }

            if (interaction) GUI.Label(new Rect(Screen.width / 2 - 110, Screen.height / 2 + 22, 320, 30), interaction.prompt);
            GUI.Label(new Rect(Screen.width / 2 - 4, Screen.height / 2 - 14, 20, 20), "+");
            if (weapon && weapon.HitMarkerActive)
            {
                GUI.color = Color.red;
                GUI.Label(new Rect(Screen.width / 2 - 6, Screen.height / 2 - 14, 24, 24), "X");
                GUI.color = Color.white;
            }
            if (s.health <= 0f)
            {
                GUI.Box(new Rect(Screen.width / 2 - 120, Screen.height / 2 - 60, 240, 120), "GAME OVER");
                if (GUI.Button(new Rect(Screen.width / 2 - 80, Screen.height / 2, 160, 40), "Instant Retry")) s.Retry();
            }
            if (SceneManager.GetActiveScene().name == "Scene_Victory")
                GUI.Box(new Rect(Screen.width / 2 - 230, Screen.height / 2 - 65, 460, 130), "VICTORY!\nYou survived the nightmare.\nThe graveyard is behind you. You made it home.");
        }

        void Update()
        {
            var s = GameState.Instance;
            if (!s) return;
            if (startScreenOpen)
            {
                Time.timeScale = 0f;
                return;
            }
            if ((Input.GetKey(KeyCode.RightShift) && Input.GetKeyDown(KeyCode.Equals)) ||
                (Input.GetKeyDown(KeyCode.RightShift) && Input.GetKey(KeyCode.Equals)))
            {
                if (levelChooserOpen) CloseLevelChooser();
                else OpenLevelChooser();
            }
            if (levelChooserOpen || s.health <= 0f) return;
            if (Input.GetKeyDown(KeyCode.M)) mapOpen = !mapOpen;
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5))
                objectivesOpen = !objectivesOpen;
            if (Time.unscaledTime >= nextMapScan)
            {
                nextMapScan = Time.unscaledTime + .45f;
                mapPickups = FindObjectsByType<WorldPickup>(FindObjectsSortMode.None);
                activeClowns = FindObjectsByType<ClownWeepingStalker>(FindObjectsSortMode.None);
            }
            if (Input.GetKeyDown(KeyCode.H)) HealQuick(s);
            if (Input.GetKeyDown(KeyCode.Alpha3) && s.bandages > 0 && s.health < 100f) { s.bandages--; s.Heal(50); }
            if (Input.GetKeyDown(KeyCode.Alpha4) && s.pills > 0 && s.health < 100f)
            {
                s.pills--;
                s.Heal(25);
            }
        }

        void OpenLevelChooser()
        {
            wasPausedBeforeChooser = player && player.IsPaused;
            timeScaleBeforeChooser = Time.timeScale;
            levelChooserOpen = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void CloseLevelChooser()
        {
            levelChooserOpen = false;
            Time.timeScale = timeScaleBeforeChooser;
            Cursor.lockState = wasPausedBeforeChooser || timeScaleBeforeChooser == 0f
                ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = wasPausedBeforeChooser || timeScaleBeforeChooser == 0f;
        }

        void ChooseLevel(int buildIndex)
        {
            levelChooserOpen = false;
            GameState.Instance.StartLevel(buildIndex);
        }

        static void HealQuick(GameState s)
        {
            if (s.health >= 100f) return;
            if (s.bandages > 0 && s.health <= 50f) { s.bandages--; s.Heal(50); }
            else if (s.pills > 0) { s.pills--; s.Heal(25); }
            else if (s.bandages > 0) { s.bandages--; s.Heal(50); }
        }
    }
}
