using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public enum EnemyDifficulty { Easy, Normal, Hard }

    public sealed class GameState : MonoBehaviour
    {
        public static GameState Instance;
        public float health = 100f, stamina = 100f, battery = 100f;
        public int bandages = 2, pills = 2, handgunAmmo = 36, shotgunAmmo = 12, keys = 1;
        public bool shotgunUnlocked;
        public int retrySeed;
        public EnemyDifficulty difficulty = EnemyDifficulty.Normal;
        public readonly HashSet<string> collected = new HashSet<string>();
        public readonly HashSet<string> ownedKeyIds = new HashSet<string>();
        public readonly HashSet<string> openedKeyDoors = new HashSet<string>();
        public bool isLoading;
        public bool hasShownIntro;
        public float loadingProgress;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            retrySeed = UnityEngine.Random.Range(1, int.MaxValue);
            DontDestroyOnLoad(gameObject);
        }

        public void Damage(float amount)
        {
            if (health <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            if (health <= 0f)
            {
                if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.playerDeath, .85f);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0f;
            }
            else if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.hurt, .55f);
        }

        public void Heal(int amount) { health = Mathf.Min(100f, health + amount); }

        public void Retry()
        {
            StartLevel(SceneManager.GetActiveScene().buildIndex);
        }

        public void StartLevel(int buildIndex)
        {
            health = 100f;
            stamina = 100f;
            battery = 100f;
            bandages = 2;
            pills = 2;
            handgunAmmo = 36;
            shotgunAmmo = 12;
            keys = 1;
            shotgunUnlocked = false;
            retrySeed = UnityEngine.Random.Range(1, int.MaxValue);
            collected.Clear();
            ownedKeyIds.Clear();
            openedKeyDoors.Clear();
            BeginLoading(buildIndex);
        }

        public void AdvanceLevel(int buildIndex) { BeginLoading(buildIndex); }

        void BeginLoading(int buildIndex)
        {
            if (isLoading) return;
            StartCoroutine(LoadLevel(buildIndex));
        }

        IEnumerator LoadLevel(int buildIndex)
        {
            isLoading = true;
            loadingProgress = 0f;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var operation = SceneManager.LoadSceneAsync(buildIndex);
            operation.allowSceneActivation = false;
            float started = Time.realtimeSinceStartup;
            while (operation.progress < .9f || Time.realtimeSinceStartup - started < .7f)
            {
                loadingProgress = Mathf.Clamp01(operation.progress / .9f);
                yield return null;
            }
            loadingProgress = 1f;
            operation.allowSceneActivation = true;
            while (!operation.isDone) yield return null;
            isLoading = false;
        }

        void OnGUI()
        {
            if (!isLoading) return;
            GUI.depth = -100;
            MenuArt.Background("loading");
            MenuArt.Label("Loading the next nightmare...", new Rect(250, 790, 620, 60), size: 30);
            var track = MenuArt.Place(300, 875, 590, 22);
            GUI.color = new Color(.35f, .35f, .35f);
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * loadingProgress, track.height), Texture2D.whiteTexture);
        }
    }
}
