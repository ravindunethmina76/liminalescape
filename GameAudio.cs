using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance;

        public AudioClip schoolSteps, hotelSteps, graveSteps, jump, stoneLanding;
        public AudioClip clownStep, demonStep, priestStep, stoneStep;
        public AudioClip hurt, enemyHurt, playerDeath, torchClick, pickup, door;
        public AudioClip handgunShot, handgunReload, shotgunShot, shotgunPump, bandage, pills;
        public AudioClip clownGrab, clownDeath, demonGrab, demonDeath, priestGrab, priestDeath;
        public AudioClip zombieAttack, zombieDeath, butcherAttack, butcherDeath;

        AudioSource effects;
        AudioSource footsteps;
        AudioSource[] worldSources;
        GameObject worldAudioRoot;
        int nextWorldSource;
        float nextPlayerStepTime;
        int playerStepIndex;
        AudioClip stoneA, stoneB, gravelA, gravelB;

        void Awake()
        {
            Instance = this;
            // Resolve footsteps even in scenes saved before the latest audio
            // fields were added; Resources are imported with the project.
            stoneStep = Resources.Load<AudioClip>("Audio/Footstep_Stone")
                ?? stoneStep ?? stoneLanding ?? schoolSteps;
            priestStep = Resources.Load<AudioClip>("Audio/EnemyStep_Priest")
                ?? priestStep ?? graveSteps;
            stoneA = Resources.Load<AudioClip>("Audio/Footstep_Stone_A") ?? stoneStep;
            stoneB = Resources.Load<AudioClip>("Audio/Footstep_Stone_B") ?? stoneA;
            gravelA = Resources.Load<AudioClip>("Audio/Footstep_Gravel_A") ?? priestStep;
            gravelB = Resources.Load<AudioClip>("Audio/Footstep_Gravel_B") ?? gravelA;
            effects = gameObject.AddComponent<AudioSource>();
            effects.spatialBlend = 0f;
            effects.playOnAwake = false;
            footsteps = gameObject.AddComponent<AudioSource>();
            footsteps.spatialBlend = 0f;
            footsteps.playOnAwake = false;
            footsteps.loop = false;
            worldAudioRoot = new GameObject("World audio pool");
            worldSources = new AudioSource[10];
            for (int i = 0; i < worldSources.Length; i++)
            {
                var source = new GameObject("World audio " + i).AddComponent<AudioSource>();
                source.transform.SetParent(worldAudioRoot.transform, false);
                source.spatialBlend = 1f;
                source.minDistance = 1.5f;
                source.maxDistance = 16f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.playOnAwake = false;
                worldSources[i] = source;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (worldAudioRoot) Destroy(worldAudioRoot);
        }

        public void PlayPlayer(AudioClip clip, float volume = .65f)
        {
            if (clip && effects) effects.PlayOneShot(clip, volume);
        }

        public void PlayWorld(AudioClip clip, Vector3 position, float volume = .8f, float pitch = 1f)
        {
            if (!clip || worldSources == null) return;
            AudioSource source = null;
            foreach (var candidate in worldSources)
                if (!candidate.isPlaying) { source = candidate; break; }
            if (!source) source = worldSources[nextWorldSource++ % worldSources.Length];
            source.Stop();
            source.transform.position = position;
            source.pitch = pitch;
            source.volume = volume;
            source.clip = clip;
            source.Play();
        }

        AudioClip StepClip(int index)
        {
            bool graveyard = SceneManager.GetActiveScene().buildIndex == 2;
            return graveyard ? (index % 2 == 0 ? gravelA : gravelB)
                : (index % 2 == 0 ? stoneA : stoneB);
        }

        public void SetPlayerWalking(float speed, bool sprinting, bool crouching)
        {
            if (!footsteps) return;
            if (speed < .15f)
            {
                if (footsteps.isPlaying) footsteps.Stop();
                nextPlayerStepTime = Time.time;
                return;
            }
            if (Time.time < nextPlayerStepTime) return;
            AudioClip clip = StepClip(playerStepIndex++);
            if (!clip) return;
            footsteps.Stop();
            footsteps.clip = clip;
            footsteps.volume = crouching ? .22f : Mathf.Lerp(.48f, .78f, Mathf.Clamp01(speed / 6.8f));
            footsteps.pitch = crouching ? .92f : sprinting ? 1.05f : 1f;
            footsteps.Play();
            nextPlayerStepTime = Time.time + (crouching ? .78f : Mathf.Clamp(.72f - speed * .055f, .32f, .7f));
        }

        public AudioClip EnemySteps(int index)
        {
            return StepClip(index);
        }

        public AudioClip EnemyAttack(EnemySoundKind kind)
        {
            switch (kind)
            {
                case EnemySoundKind.Clown: return clownGrab;
                case EnemySoundKind.Demon: return demonGrab;
                case EnemySoundKind.Priest: return priestGrab;
                case EnemySoundKind.Butcher: return butcherAttack;
                default: return zombieAttack;
            }
        }

        public AudioClip EnemyDeath(EnemySoundKind kind)
        {
            switch (kind)
            {
                case EnemySoundKind.Clown: return clownDeath;
                case EnemySoundKind.Demon: return demonDeath;
                case EnemySoundKind.Priest: return priestDeath;
                case EnemySoundKind.Butcher: return butcherDeath;
                default: return zombieDeath;
            }
        }
    }

    public enum EnemySoundKind { Clown, Demon, Priest, Zombie, Butcher }

    public sealed class EnemyAudio : MonoBehaviour
    {
        public EnemySoundKind kind;
        static int activeStepVoices;
        AudioSource steps;
        Camera playerView;
        float nextStepTime;
        bool stepActive;
        int stepIndex;
        CharacterController body;

        void Awake()
        {
            // Imported enemy prefabs may contain loud looping AudioSources.
            // Their clips bypass the game's spatial volume settings.
            foreach (var source in GetComponentsInChildren<AudioSource>(true))
                source.enabled = false;
            string name = gameObject.name.ToLowerInvariant();
            kind = name.Contains("clown") ? EnemySoundKind.Clown
                : name.Contains("demon") ? EnemySoundKind.Demon
                : name.Contains("priest") ? EnemySoundKind.Priest
                : name.Contains("butcher") ? EnemySoundKind.Butcher : EnemySoundKind.Zombie;
            steps = gameObject.AddComponent<AudioSource>();
            steps.playOnAwake = false;
            steps.loop = false;
            steps.spatialBlend = 1f;
            steps.minDistance = 2.5f;
            steps.maxDistance = 20f;
            steps.rolloffMode = AudioRolloffMode.Linear;
            body = GetComponent<CharacterController>();
            nextStepTime = Time.time + Random.Range(0f, .3f);
        }

        public void SetMoving(bool moving, bool weeping)
        {
            if (!steps || !GameAudio.Instance) return;
            if (stepActive && !steps.isPlaying) { stepActive = false; activeStepVoices--; }
            if (!playerView) playerView = Camera.main;
            Vector3 offset = playerView ? transform.position - playerView.transform.position : Vector3.zero;
            bool behind = playerView && Vector3.Dot(playerView.transform.forward, offset.normalized) < .15f;
            float distance = offset.magnitude;
            if (!moving || (weeping && !behind) || distance > 20f)
            {
                StopSteps();
                return;
            }
            if (stepActive || activeStepVoices >= 4 || Time.time < nextStepTime) return;
            AudioClip clip = GameAudio.Instance.EnemySteps(stepIndex++);
            if (!clip) return;
            steps.clip = clip;
            float proximity = 1f - Mathf.Clamp01(distance / 20f);
            float directionGain = behind ? 1f : .9f;
            if (!body) body = GetComponent<CharacterController>();
            Vector3 velocity = body ? body.velocity : Vector3.zero;
            float travelSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float pace = Mathf.Clamp01(travelSpeed / 2.5f);
            steps.volume = (kind == EnemySoundKind.Priest ? .5f : .58f)
                * Mathf.Lerp(.5f, 1f, proximity) * Mathf.Lerp(.65f, 1f, pace) * directionGain;
            steps.pitch = kind == EnemySoundKind.Clown ? 1.05f
                : kind == EnemySoundKind.Demon ? .92f : .88f;
            steps.Play();
            stepActive = true;
            activeStepVoices++;
            nextStepTime = Time.time + Mathf.Clamp(.93f - travelSpeed * .15f,
                kind == EnemySoundKind.Clown ? .48f : .58f, 1f);
        }

        void StopSteps()
        {
            if (steps && steps.isPlaying) steps.Stop();
            if (stepActive) { stepActive = false; activeStepVoices--; }
        }

        void OnDisable() { StopSteps(); }

        public void Attack()
        {
            if (GameAudio.Instance)
                GameAudio.Instance.PlayWorld(GameAudio.Instance.EnemyAttack(kind), transform.position, .55f);
        }

        public void Hurt()
        {
            if (GameAudio.Instance)
                GameAudio.Instance.PlayWorld(GameAudio.Instance.enemyHurt
                    ? GameAudio.Instance.enemyHurt : GameAudio.Instance.hurt, transform.position, .32f);
        }

        public void Die()
        {
            StopSteps();
            if (GameAudio.Instance)
            {
                float deathPitch = kind == EnemySoundKind.Zombie ? 1.18f
                    : kind == EnemySoundKind.Butcher ? .82f : 1f;
                GameAudio.Instance.PlayWorld(GameAudio.Instance.EnemyDeath(kind), transform.position, .62f, deathPitch);
            }
        }
    }
}
