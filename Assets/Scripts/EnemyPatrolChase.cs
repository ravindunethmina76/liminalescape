using System.Collections;
using UnityEngine;

namespace LiminalEscape
{
    public sealed class EnemyPatrolChase : MonoBehaviour
    {
        public Transform player;
        public float speed = 1.35f, attackDamage = 14f, attackRange = 1.75f, sightRange = 28f;
        public float walkAnimSpeed = .70f, attackAnimSpeed = .65f;
        public Animator animator;
        public string idleState = "Z_Idle", walkState = "Z_Walk_InPlace", attackState = "Z_Attack";
        [HideInInspector] public float health = 50f;
        public Vector3 attackHalfExtents = new Vector3(.75f, .85f, .95f);

        CharacterController body;
        FirstPersonController playerController;
        Transform headBone;
        float nextAttack, attackAnimationUntil, attackAt, staggerUntil;
        bool attackPending, dead;
        string currentState;
        float steerSign = 1f;
        float steerHoldUntil;

        public bool IsDead => dead;

        void Awake()
        {
            if (health <= 0f) health = 50f;
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.applyRootMotion = false;
                ResolveDefaultStates();
                if (animator.isHuman) headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                if (!headBone) headBone = FindHeadTransform(transform);
            }
            if (player) playerController = player.GetComponent<FirstPersonController>();

            foreach (var col in GetComponents<BoxCollider>()) col.enabled = false;

            Vector3 s = transform.lossyScale;
            float sx = Mathf.Max(.02f, Mathf.Abs(s.x));
            float sy = Mathf.Max(.02f, Mathf.Abs(s.y));
            float sz = Mathf.Max(.02f, Mathf.Abs(s.z));
            float rScale = Mathf.Max(sx, sz);

            body = GetComponent<CharacterController>();
            if (!body) body = gameObject.AddComponent<CharacterController>();
            body.height = 1.85f / sy;
            body.radius = .35f / rScale;
            body.center = new Vector3(0f, .925f / sy, 0f);

            var hitbox = new GameObject("Enemy hitbox");
            hitbox.transform.SetParent(transform, false);
            var box = hitbox.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .95f / sy, 0f);
            box.size = new Vector3(1.0f / sx, 1.9f / sy, 1.0f / sz);
            box.isTrigger = true;
        }

        static Transform FindHeadTransform(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "head" || n.EndsWith("head")) return t;
            }
            return null;
        }

        void ResolveDefaultStates()
        {
            if (!animator || !animator.runtimeAnimatorController) return;
            if (HasState(idleState)) return;
            if (HasState("Demon|Idle3"))
            {
                idleState = "Demon|Idle3";
                walkState = "Demon|Run1";
                attackState = "Demon|Punch1";
            }
            else if (HasState("idle"))
            {
                idleState = "idle";
                walkState = "walk";
                attackState = "attack1";
            }
        }

        bool HasState(string state)
        {
            return animator && animator.runtimeAnimatorController && !string.IsNullOrEmpty(state)
                && animator.HasState(0, Animator.StringToHash(state));
        }

        public void TakeHit(float damage, Vector3 direction)
        {
            if (dead) return;
            health -= damage;
            if (health > 0f)
            {
                staggerUntil = Time.time + .22f;
                attackAnimationUntil = Mathf.Max(attackAnimationUntil, Time.time + .35f);
                if (animator && animator.runtimeAnimatorController) animator.speed = .85f;
                if (HasState("Demon|Get-damage")) Animate("Demon|Get-damage");
                else Animate(attackState);
                if (body && body.enabled && direction.sqrMagnitude > .001f)
                {
                    Vector3 push = new Vector3(direction.x, 0f, direction.z).normalized * .18f;
                    body.Move(push);
                }
                return;
            }

            dead = true;
            attackPending = false;
            if (animator && animator.runtimeAnimatorController) animator.speed = 1f;
            EnemyDeathFx.Spawn(transform.position);
            if (body) body.enabled = false;
            foreach (var col in GetComponentsInChildren<Collider>(true)) col.enabled = false;

            Destroy(gameObject);
        }

        public void TakeShot(bool headshot, bool shotgun, Vector3 direction)
        {
            if (dead) return;
            // Regular enemies are easily killable: 1 headshot or 2 body shots (1 shotgun blast).
            float damage = shotgun
                ? (headshot ? 140f : 75f)
                : (headshot ? 65f : 35f);
            TakeHit(damage, direction);
        }

        IEnumerator CollapseRoutine(Vector3 direction)
        {
            if (animator) animator.enabled = false;
            Quaternion startRot = transform.rotation;
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            Vector3 fallAxis = flatDir.sqrMagnitude > .001f
                ? Vector3.Cross(Vector3.up, flatDir.normalized)
                : transform.right;
            Quaternion endRot = Quaternion.AngleAxis(86f, fallAxis) * startRot;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos + Vector3.up * .12f;
            float elapsed = 0f;
            const float duration = .38f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.rotation = Quaternion.Slerp(startRot, endRot, t);
                transform.position = Vector3.Lerp(startPos, endPos, t);
                yield return null;
            }
        }

        void Animate(string state)
        {
            if (!animator || currentState == state || !HasState(state)) return;
            currentState = state;
            animator.CrossFadeInFixedTime(state, .15f);
        }

        bool ClearLineOfSight()
        {
            return !Physics.Linecast(transform.position + Vector3.up + transform.forward * .6f,
                player.position + Vector3.up, out var obstruction, ~0, QueryTriggerInteraction.Ignore)
                || obstruction.transform == player || obstruction.transform.IsChildOf(player);
        }

        void OpenNearbyDoor()
        {
            foreach (var col in Physics.OverlapSphere(transform.position + transform.forward * .85f + Vector3.up, 1.45f))
            {
                var door = col.GetComponentInParent<LockableDoor>();
                if (door) door.OpenForEnemy(transform);
            }
        }

        bool PathBlocked(Vector3 dir, float probeDistance)
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            var hits = Physics.SphereCastAll(origin, .28f, dir, probeDistance, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
                if (h.transform == player || h.transform.IsChildOf(player)) continue;
                var door = h.collider.GetComponentInParent<LockableDoor>();
                if (door && !door.locked) continue;
                return true;
            }
            return false;
        }

        Vector3 SteerToward(Vector3 desiredDir)
        {
            if (!PathBlocked(desiredDir, 1.35f)) return desiredDir;

            if (Time.time >= steerHoldUntil)
            {
                Vector3 left = Quaternion.Euler(0f, -45f, 0f) * desiredDir;
                Vector3 right = Quaternion.Euler(0f, 45f, 0f) * desiredDir;
                bool leftBlocked = PathBlocked(left, 1.6f);
                bool rightBlocked = PathBlocked(right, 1.6f);
                if (leftBlocked != rightBlocked) steerSign = leftBlocked ? 1f : -1f;
                else steerSign = -steerSign;
                steerHoldUntil = Time.time + .9f;
            }

            float[] angles = { 35f * steerSign, 65f * steerSign, 95f * steerSign, -35f * steerSign, -65f * steerSign };
            foreach (float ang in angles)
            {
                Vector3 candidate = Quaternion.Euler(0f, ang, 0f) * desiredDir;
                if (!PathBlocked(candidate, 1.3f)) return candidate;
            }

            return desiredDir;
        }

        void Update()
        {
            if (dead || !player || !GameState.Instance || GameState.Instance.health <= 0f) return;
            if (!playerController) playerController = player.GetComponent<FirstPersonController>();

            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;

            if (attackPending && Time.time >= attackAt)
            {
                attackPending = false;
                Vector3 center = transform.position + Vector3.up * 1f + transform.forward * 1f;
                foreach (var hit in Physics.OverlapBox(center, attackHalfExtents, transform.rotation))
                {
                    if ((hit.transform == player || hit.transform.IsChildOf(player)) && ClearLineOfSight())
                    {
                        GameState.Instance.Damage(attackDamage);
                        break;
                    }
                }
            }

            float effectiveSight = (playerController && playerController.IsCrouching) ? sightRange * .55f : sightRange;
            if (distance > effectiveSight)
            {
                if (animator && animator.runtimeAnimatorController) animator.speed = .75f;
                Animate(idleState);
                return;
            }

            Vector3 desiredDir = distance > .001f ? toPlayer / distance : transform.forward;
            if (Time.time < staggerUntil) return;

            if (distance > attackRange)
            {
                OpenNearbyDoor();
                Vector3 moveDir = SteerToward(desiredDir);
                Vector3 lookDir = ClearLineOfSight() || distance < 4f ? desiredDir : moveDir;
                if (lookDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 6f);

                if (body && body.enabled)
                    body.Move(moveDir * speed * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);

                if (Time.time >= attackAnimationUntil)
                {
                    if (animator && animator.runtimeAnimatorController) animator.speed = walkAnimSpeed;
                    Animate(walkState);
                }
            }
            else
            {
                if (desiredDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(desiredDir), Time.deltaTime * 9f);

                if (attackPending && distance > 1.15f && body && body.enabled)
                    body.Move(desiredDir * (speed * .45f) * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);

                if (Time.time >= nextAttack)
                {
                    nextAttack = Time.time + 2.4f;
                    attackAt = Time.time + .65f;
                    attackPending = true;
                    attackAnimationUntil = Time.time + 1.15f;
                    if (animator && animator.runtimeAnimatorController) animator.speed = attackAnimSpeed;
                    Animate(attackState);
                }
                else if (Time.time >= attackAnimationUntil)
                {
                    if (animator && animator.runtimeAnimatorController) animator.speed = .75f;
                    Animate(idleState);
                }
            }
        }

        void LateUpdate()
        {
            if (dead || !headBone || !player || !GameState.Instance || GameState.Instance.health <= 0f) return;
            Vector3 toEye = (player.position + Vector3.up * 1.55f) - headBone.position;
            if (toEye.magnitude > sightRange || toEye.sqrMagnitude < .05f) return;

            Quaternion targetLook = Quaternion.LookRotation(toEye.normalized, Vector3.up);
            Quaternion maxClamp = Quaternion.RotateTowards(transform.rotation, targetLook, 38f);
            headBone.rotation = Quaternion.Slerp(headBone.rotation, maxClamp, .55f);
        }
    }
}
