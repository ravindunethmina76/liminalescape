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
        bool difficultyScreenOpen;
        bool settingsOpen;
        float companySplashUntil;
        bool levelChooserOpen;
        bool wasPausedBeforeChooser;
        float timeScaleBeforeChooser;
        WorldPickup[] mapPickups = Array.Empty<WorldPickup>();
        ClownWeepingStalker[] activeClowns = Array.Empty<ClownWeepingStalker>();
        float nextMapScan;

        void Start()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("MasterVolume", 1f);
            if (player) player.sensitivity = PlayerPrefs.GetFloat("MouseSensitivity", player.sensitivity);
            startScreenOpen = player && SceneManager.GetActiveScene().buildIndex == 0
                && GameState.Instance && !GameState.Instance.hasShownIntro;
            if (startScreenOpen) companySplashUntil = Time.unscaledTime + 5f;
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
                "Relics " + (altar ? altar.Count : 0) + "/" + (altar ? altar.requiredCount : 10) + "  → Portal");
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
            int req = altar ? altar.requiredCount : 10;
            GUI.Label(new Rect(box.x + 28, box.yMax - 42, 500, 25),
                $"Relics {(altar ? altar.Count : 0)}/{req}   •   [Space] Jump   •   [C/Ctrl] Crouch   •   Stare at the weeping enemy to destroy it");
        }

        void OnGUI()
        {
            var s = GameState.Instance;
            if (!s) return;
            if (s.isLoading) return;

            if (SceneManager.GetActiveScene().name == "Scene_Victory")
            {
                MenuArt.Background("victory", true);
                if (MenuArt.Button("play_again", new Rect(620, 650, 680, 105), "Play Again", dark: true))
                {
                    s.hasShownIntro = true;
                    s.StartLevel(0);
                }
                if (MenuArt.Button("quit_to_menu", new Rect(620, 790, 680, 105), "Quit to Menu", dark: true))
                {
                    s.hasShownIntro = false;
                    s.StartLevel(0);
                }
                return;
            }

            if (startScreenOpen)
            {
                if (Time.unscaledTime < companySplashUntil)
                {
                    MenuArt.Background("company");
                    if (Input.anyKeyDown || Input.GetMouseButtonDown(0)) companySplashUntil = 0f;
                    return;
                }
                MenuArt.Background("title");
                if (settingsOpen)
                {
                    DrawSettings(false);
                    return;
                }
                if (difficultyScreenOpen)
                {
                    MenuArt.Button("difficulty", new Rect(670, 625, 580, 86), "Difficulty");
                    if (MenuArt.Button("easy", new Rect(340, 750, 360, 90), "Easy", s.difficulty == EnemyDifficulty.Easy)) s.difficulty = EnemyDifficulty.Easy;
                    if (MenuArt.Button("normal", new Rect(780, 750, 360, 90), "Normal", s.difficulty == EnemyDifficulty.Normal)) s.difficulty = EnemyDifficulty.Normal;
                    if (MenuArt.Button("hard", new Rect(1220, 750, 360, 90), "Hard", s.difficulty == EnemyDifficulty.Hard)) s.difficulty = EnemyDifficulty.Hard;
                    if (MenuArt.Button("back", new Rect(810, 900, 300, 82), "Back")) difficultyScreenOpen = false;
                    return;
                }
                if (MenuArt.Button("start", new Rect(760, 610, 400, 86), "Start"))
                {
                    startScreenOpen = false;
                    s.hasShownIntro = true;
                    player.SetPaused(false);
                    s.StartLevel(0);
                }
                if (MenuArt.Button("difficulty", new Rect(710, 710, 500, 86), "Difficulty")) difficultyScreenOpen = true;
                if (MenuArt.Button("settings", new Rect(710, 810, 500, 86), "Settings")) settingsOpen = true;
                if (MenuArt.Button("quit", new Rect(810, 910, 300, 86), "Quit")) QuitGame();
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
                MenuArt.Background("pause");
                if (settingsOpen) { DrawSettings(false); return; }
                if (MenuArt.Button("resume", new Rect(710, 285, 500, 100), "Resume")) player.SetPaused(false);
                if (MenuArt.Button("restart", new Rect(710, 415, 500, 100), "Restart Level"))
                {
                    player.SetPaused(false);
                    s.Retry();
                }
                if (MenuArt.Button("settings", new Rect(710, 545, 500, 100), "Settings")) settingsOpen = true;
                if (MenuArt.Button("quit_to_menu", new Rect(620, 675, 680, 100), "Quit to Menu"))
                {
                    player.SetPaused(false);
                    s.hasShownIntro = false;
                    s.StartLevel(0);
                }
                return;
            }

            if (s.health <= 0f)
            {
                MenuArt.Background("death");
                if (MenuArt.Button("retry", new Rect(730, 635, 460, 100), "Retry")) s.Retry();
                if (MenuArt.Button("quit_to_menu", new Rect(620, 775, 680, 100), "Quit to Menu"))
                {
                    s.hasShownIntro = false;
                    s.StartLevel(0);
                }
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
        }

        void Update()
        {
            var s = GameState.Instance;
            if (!s) return;
            if (s.isLoading) return;
            if (startScreenOpen)
            {
                if (player && !player.IsPaused) player.SetPaused(true);
                return;
            }
            if (settingsOpen && player && !player.IsPaused) settingsOpen = false;
            if ((Input.GetKey(KeyCode.RightShift) && Input.GetKeyDown(KeyCode.Equals)) ||
                (Input.GetKeyDown(KeyCode.RightShift) && Input.GetKey(KeyCode.Equals)))
            {
                if (levelChooserOpen) CloseLevelChooser();
                else OpenLevelChooser();
            }
            if (levelChooserOpen || s.health <= 0f) return;
            if (player && !player.IsPaused && Time.timeScale == 0f) Time.timeScale = 1f;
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
            if (Input.GetKeyDown(KeyCode.Alpha3) && s.bandages > 0 && s.health < 100f)
            {
                s.bandages--; s.Heal(50);
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.bandage, .6f);
            }
            if (Input.GetKeyDown(KeyCode.Alpha4) && s.pills > 0 && s.health < 100f)
            {
                s.pills--;
                s.Heal(25);
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.pills, .6f);
            }
        }

        void DrawSettings(bool dark)
        {
            float headingY = startScreenOpen ? 625f : 265f;
            float volumeY = startScreenOpen ? 745f : 390f;
            float mouseY = startScreenOpen ? 835f : 510f;
            float backY = startScreenOpen ? 940f : 675f;

            var heading = MenuArt.Get("settings");
            if (heading)
                GUI.DrawTexture(MenuArt.Place(710, headingY, 500, 82), heading, ScaleMode.ScaleToFit, true);
            else
                MenuArt.Label("Settings", new Rect(710, headingY, 500, 82), dark, 40);

            MenuArt.Label("Volume  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%",
                new Rect(520, volumeY, 410, 54), dark);
            float volume = GUI.HorizontalSlider(MenuArt.Place(960, volumeY + 17f, 420, 30), AudioListener.volume, 0f, 1f);
            if (!Mathf.Approximately(volume, AudioListener.volume))
            {
                AudioListener.volume = volume;
                PlayerPrefs.SetFloat("MasterVolume", volume);
            }

            if (player)
            {
                MenuArt.Label("Mouse sensitivity  " + player.sensitivity.ToString("0.0"),
                    new Rect(520, mouseY, 410, 54), dark);
                float sensitivity = GUI.HorizontalSlider(MenuArt.Place(960, mouseY + 17f, 420, 30),
                    player.sensitivity, .5f, 4f);
                if (!Mathf.Approximately(sensitivity, player.sensitivity))
                {
                    player.sensitivity = sensitivity;
                    PlayerPrefs.SetFloat("MouseSensitivity", sensitivity);
                }
            }

            if (MenuArt.Button("back", new Rect(810, backY, 300, 82), "Back", dark: dark))
            {
                PlayerPrefs.Save();
                settingsOpen = false;
            }
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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
            if (s.bandages > 0 && s.health <= 50f)
            {
                s.bandages--; s.Heal(50);
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.bandage, .6f);
            }
            else if (s.pills > 0)
            {
                s.pills--; s.Heal(25);
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.pills, .6f);
            }
            else if (s.bandages > 0)
            {
                s.bandages--; s.Heal(50);
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.bandage, .6f);
            }
        }
    }
}
