using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class GameState : MonoBehaviour
    {
        public static GameState Instance;
        public float health = 100f, stamina = 100f, battery = 100f;
        public int bandages = 2, pills = 2, handgunAmmo = 36, shotgunAmmo = 12, keys = 1;
        public bool shotgunUnlocked;
        public int retrySeed;
        public readonly HashSet<string> collected = new HashSet<string>();
        public readonly HashSet<string> ownedKeyIds = new HashSet<string>();
        public readonly HashSet<string> openedKeyDoors = new HashSet<string>();
        public bool isLoading;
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
            health = Mathf.Max(0f, health - amount);
            if (health <= 0f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0f;
            }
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
            GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), "");
            float width = Mathf.Min(440f, Screen.width - 40f);
            float x = (Screen.width - width) * .5f;
            GUI.Label(new Rect(x, Screen.height * .5f - 42f, width, 30f), "LOADING THE NEXT NIGHTMARE...");
            GUI.Box(new Rect(x, Screen.height * .5f, width, 24f), "");
            GUI.DrawTexture(new Rect(x + 3f, Screen.height * .5f + 3f,
                (width - 6f) * loadingProgress, 18f), Texture2D.whiteTexture);
        }
    }
}
