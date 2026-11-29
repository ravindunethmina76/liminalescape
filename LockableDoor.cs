using UnityEngine;

namespace LiminalEscape
{
    public sealed class LockableDoor : MonoBehaviour
    {
        public bool locked, open, requiresKey;
        public string keyId;
        public string keySymbol;
        public Transform leaf;
        public float openAngle = 95f, angularSpeed = 160f;
        public AudioSource audioSource;
        public AudioClip openSound, closeSound, lockSound;

        Quaternion closedRotation;
        float currentAngle;
        float targetAngle;
        float angularVelocity;
        float jiggleVelocity;
        Collider doorCollider;
        CharacterController playerBody;

        void Awake()
        {
            if (!leaf) leaf = transform;
            doorCollider = GetComponent<Collider>();
            if (doorCollider) doorCollider.enabled = true;
            // Generated hinges are closed at local zero. The saved hinge rotation
            // already contains the starting open angle; applying it again would
            // rotate an open door across the doorway on scene load.
            closedRotation = Quaternion.identity;
            currentAngle = Mathf.DeltaAngle(0f, leaf.localEulerAngles.y);
            targetAngle = currentAngle;
        }

        public void SetInitialOpen(float angle)
        {
            open = true;
            currentAngle = angle;
            targetAngle = angle;
            angularVelocity = 0f;
            if (leaf) leaf.localRotation = closedRotation * Quaternion.Euler(0f, currentAngle, 0f);
        }

        public void Toggle()
        {
            if (locked)
            {
                if (!TryUnlock())
                {
                    jiggleVelocity = 95f;
                    Play(lockSound);
                    return;
                }
            }

            open = !open;
            if (open)
            {
                var player = FindFirstObjectByType<FirstPersonController>();
                Vector3 normal = leaf && leaf.parent ? leaf.parent.forward : transform.forward;
                float swing = player && Vector3.Dot(normal, player.transform.position - transform.position) > 0f
                    ? openAngle : -openAngle;
                targetAngle = swing;
                angularVelocity += Mathf.Sign(swing) * 65f;
            }
            else
            {
                targetAngle = 0f;
                angularVelocity -= Mathf.Sign(currentAngle) * 55f;
            }
            Play(open ? openSound : closeSound);
        }

        public void ToggleLock()
        {
            if (open || Mathf.Abs(currentAngle) > 2f) return;
            if (!string.IsNullOrEmpty(keyId) && !requiresKey) return;
            if (requiresKey)
            {
                if (TryUnlock())
                {
                    jiggleVelocity = -55f;
                }
                else
                {
                    jiggleVelocity = 70f;
                    Play(lockSound);
                }
                return;
            }
            locked = !locked;
            jiggleVelocity = locked ? 50f : -50f;
            Play(lockSound);
        }

        bool TryUnlock()
        {
            var state = GameState.Instance;
            if (!state) return false;
            if (!string.IsNullOrEmpty(keyId))
            {
                if (!state.ownedKeyIds.Remove(keyId)) return false;
                state.openedKeyDoors.Add(keyId);
                state.keys = Mathf.Max(0, state.keys - 1);
            }
            // Ordinary doors can be locked for tension, but never strand the player.
            locked = false;
            requiresKey = false;
            Play(lockSound);
            return true;
        }

        public bool OpenForEnemy(Transform enemy)
        {
            if (locked) return false;
            if (!open)
            {
                open = true;
                Vector3 normal = leaf && leaf.parent ? leaf.parent.forward : transform.forward;
                float swing = Vector3.Dot(normal, enemy.position - transform.position) > 0f
                    ? openAngle : -openAngle;
                targetAngle = swing;
                angularVelocity += Mathf.Sign(swing) * 70f;
                Play(openSound);
            }
            return true;
        }

        void Play(AudioClip clip)
        {
            if (audioSource && clip) audioSource.PlayOneShot(clip);
            else if (GameAudio.Instance)
                GameAudio.Instance.PlayWorld(clip ? clip : GameAudio.Instance.door, transform.position, .6f);
        }

        void Update()
        {
            if (!leaf) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (!open && locked)
            {
                float spring = -160f * currentAngle - 16f * jiggleVelocity;
                jiggleVelocity += spring * dt;
                currentAngle += jiggleVelocity * dt;
                if (Mathf.Abs(currentAngle) < .04f && Mathf.Abs(jiggleVelocity) < .5f)
                {
                    currentAngle = 0f;
                    jiggleVelocity = 0f;
                }
                leaf.localRotation = closedRotation * Quaternion.Euler(0f, currentAngle, 0f);
                return;
            }

            const float stiffness = 34f;
            const float damping = 9.5f;
            float accel = (targetAngle - currentAngle) * stiffness - angularVelocity * damping;
            angularVelocity += accel * dt;
            float nextAngle = currentAngle + angularVelocity * dt;

            if (!open && Mathf.Sign(nextAngle) != Mathf.Sign(currentAngle) && Mathf.Abs(currentAngle) > 0.01f)
            {
                nextAngle = 0f;
                angularVelocity = -angularVelocity * 0.14f;
                if (Mathf.Abs(angularVelocity) < 8f) angularVelocity = 0f;
            }
            else if (!open && Mathf.Abs(nextAngle) < .08f && Mathf.Abs(angularVelocity) < 4f)
            {
                nextAngle = 0f;
                angularVelocity = 0f;
            }

            currentAngle = nextAngle;
            leaf.localRotation = closedRotation * Quaternion.Euler(0f, currentAngle, 0f);
        }

        void LateUpdate()
        {
            if (!doorCollider) return;
            if (!playerBody)
            {
                var player = FindFirstObjectByType<FirstPersonController>();
                if (player) playerBody = player.GetComponent<CharacterController>();
            }
            bool swinging = Mathf.Abs(targetAngle - currentAngle) > 1f || Mathf.Abs(angularVelocity) > 4f;
            // A moving or open leaf is not a wall for any actor. Disabling its
            // collider also avoids a one-frame CharacterController snag before
            // a per-pair IgnoreCollision call can take effect.
            if (open || swinging)
            {
                doorCollider.enabled = false;
                return;
            }
            if (!playerBody) return;
            // Finish closing visually, but do not create a collider inside the
            // player's capsule. It becomes a wall as soon as the opening is clear.
            if (!doorCollider.enabled)
            {
                Physics.SyncTransforms();
                if (Physics.ComputePenetration(doorCollider, doorCollider.transform.position,
                    doorCollider.transform.rotation, playerBody, playerBody.transform.position,
                    playerBody.transform.rotation, out _, out _)) return;
            }
            doorCollider.enabled = true;
        }

    }
}
