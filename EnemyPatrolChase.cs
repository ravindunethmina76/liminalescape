using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiminalEscape
{
    public sealed class EnemyPatrolChase : MonoBehaviour
    {
        public Transform player;
        public float speed = 1.35f, attackDamage = 14f, attackRange = 1.75f, sightRange = 28f;
        public float walkAnimSpeed = .70f, attackAnimSpeed = .65f;
        public bool facePlayerWhileMoving;
        public Animator animator;
        public string idleState = "Z_Idle", walkState = "Z_Walk_InPlace", attackState = "Z_Attack";
        public string scareState;
        [HideInInspector] public float health = 50f;
        public Vector3 attackHalfExtents = new Vector3(.75f, .85f, .95f);

        CharacterController body;
        EnemyAudio enemyAudio;
        FirstPersonController playerController;
        Transform headBone;
        float attackAnimationUntil, attackAt, staggerUntil;
        bool attackPending, dead;
        string currentState;
        float steerSign = 1f;
        float steerHoldUntil;
        float alertUntil;
        Vector3 lastKnownPlayerPosition;
        float visualYawOffset;
        float nextScare, scareUntil;

        public bool IsDead => dead;

        void Awake()
        {
            visualYawOffset = gameObject.name.ToLowerInvariant().Contains("clown") ? 180f : 0f;
            if (health <= 0f) health = 50f;
            enemyAudio = GetComponent<EnemyAudio>();
            if (!enemyAudio) enemyAudio = gameObject.AddComponent<EnemyAudio>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.applyRootMotion = false;
                ResolveDefaultStates();
                if (animator.isHuman) headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                if (!headBone) headBone = FindHeadTransform(transform);
            }
            if (player) playerController = player.GetComponent<FirstPersonController>();

            // Imported model colliders must not push the player when an attack lands.
            foreach (var col in GetComponentsInChildren<Collider>(true))
                if (!(col is CharacterController)) col.enabled = false;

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
            body.detectCollisions = true;
            body.enabled = true;

            var hitbox = new GameObject("Enemy hitbox");
            hitbox.transform.SetParent(transform, false);
            var capsule = hitbox.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, .925f / sy, 0f);
            capsule.height = 1.85f / sy;
            capsule.radius = .45f / rScale;
            capsule.isTrigger = true;
        }

        void Start()
        {
            SetLevelPace(SceneManager.GetActiveScene().buildIndex + 1);
            ResolveDefaultStates();
            if (string.IsNullOrEmpty(scareState))
            {
                if (HasState("True_Clown_Laugh")) scareState = "True_Clown_Laugh";
                else if (HasState("Demon|Spasm")) scareState = "Demon|Spasm";
                else if (HasState("front_pretend")) scareState = "front_pretend";
            }
            if (player && body)
            {
                var playerBody = player.GetComponent<CharacterController>();
                if (playerBody) Physics.IgnoreCollision(body, playerBody, true);
            }
        }

        public void SetLevelPace(int level)
        {
            string type = gameObject.name.ToLowerInvariant();
            if (level == 1 && (type.Contains("mannequin") || type.Contains("dummy")))
            {
                speed = 1.65f;
                walkAnimSpeed = .9f;
            }
            else if (level == 2 && type.Contains("butcher"))
            {
                speed = 1.55f;
                walkAnimSpeed = .9f;
            }
            else if (level == 3 && type.Contains("demon"))
            {
                speed = 2f;
                walkAnimSpeed = 1f;
            }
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

        bool GroundReady()
        {
            if (body && body.isGrounded) return true;
            return Physics.Raycast(transform.position + Vector3.up * .55f, Vector3.down,
                out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.name == "Ground";
        }

        public void TakeHit(float damage, Vector3 direction)
        {
            if (dead) return;
            health -= damage;
            if (health > 0f)
            {
                if (enemyAudio) enemyAudio.Hurt();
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
            if (enemyAudio) enemyAudio.Die();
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
            return !Physics.Linecast(transform.position + Vector3.up * 1.2f,
                player.position + Vector3.up, out var obstruction, ~0, QueryTriggerInteraction.Ignore)
                || obstruction.transform == player || obstruction.transform.IsChildOf(player);
        }

        void OpenNearbyDoor(Vector3 direction)
        {
            foreach (var col in Physics.OverlapSphere(transform.position + direction * .85f + Vector3.up, 1.45f))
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
                        if (enemyAudio) enemyAudio.Attack();
                        GameState.Instance.Damage(attackDamage);
                        break;
                    }
                }
            }

            float effectiveSight = (playerController && playerController.IsCrouching) ? sightRange * .55f : sightRange;
            bool visible = distance < effectiveSight && ClearLineOfSight();
            bool heard = playerController && playerController.IsSprinting && distance < 11f;
            if (visible || heard || distance < 2.8f)
            {
                lastKnownPlayerPosition = player.position;
                alertUntil = Time.time + 5f;
            }
            Vector3 goal = visible ? player.position : lastKnownPlayerPosition;
            Vector3 toGoal = goal - transform.position;
            toGoal.y = 0f;
            float goalDistance = toGoal.magnitude;
            if (Time.time >= alertUntil || (!visible && goalDistance < 1.2f))
            {
                if (enemyAudio) enemyAudio.SetMoving(false, false);
                if (animator && animator.runtimeAnimatorController) animator.speed = .75f;
                Animate(idleState);
                return;
            }

            Vector3 desiredDir = goalDistance > .001f ? toGoal / goalDistance : transform.forward;
            if (visible && distance > 4f && distance < 11f && Time.time >= nextScare && HasState(scareState))
            {
                nextScare = Time.time + 13f;
                scareUntil = Time.time + .75f;
                if (enemyAudio) enemyAudio.SetMoving(false, false);
                if (animator) animator.speed = .85f;
                Animate(scareState);
            }
            if (Time.time < scareUntil) return;
            if (Time.time < staggerUntil)
            {
                if (enemyAudio) enemyAudio.SetMoving(false, false);
                return;
            }

            if (distance > attackRange || !visible)
            {
                if (!GroundReady()) { if (enemyAudio) enemyAudio.SetMoving(false, false); return; }
                if (enemyAudio) enemyAudio.SetMoving(true, false);
                OpenNearbyDoor(desiredDir);
                Vector3 moveDir = SteerToward(desiredDir);
                Vector3 lookDir = facePlayerWhileMoving || visible || distance < 4f
                    ? desiredDir : moveDir;
                if (lookDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation,
                        Quaternion.LookRotation(lookDir) * Quaternion.Euler(0f, visualYawOffset, 0f), Time.deltaTime * 6f);

                if (body && body.enabled)
                    body.Move(moveDir * (distance < 4f ? speed * .8f : speed) * Time.deltaTime
                        + Vector3.down * 2f * Time.deltaTime);

                if (Time.time >= attackAnimationUntil)
                {
                    if (animator && animator.runtimeAnimatorController) animator.speed = walkAnimSpeed;
                    Animate(walkState);
                }
            }
            else
            {
                if (enemyAudio) enemyAudio.SetMoving(false, false);
                if (desiredDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation,
                        Quaternion.LookRotation(desiredDir) * Quaternion.Euler(0f, visualYawOffset, 0f), Time.deltaTime * 9f);

                if (attackPending && distance > 1.15f && body && body.enabled)
                    body.Move(desiredDir * (speed * .45f) * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);

                if (!attackPending && Time.time >= attackAnimationUntil)
                {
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
            if (dead || visualYawOffset != 0f || !headBone || !player || !GameState.Instance || GameState.Instance.health <= 0f) return;
            Vector3 toEye = (player.position + Vector3.up * 1.55f) - headBone.position;
            if (toEye.magnitude > sightRange || toEye.sqrMagnitude < .05f) return;

            Quaternion targetLook = Quaternion.LookRotation(toEye.normalized, Vector3.up);
            Quaternion maxClamp = Quaternion.RotateTowards(transform.rotation, targetLook, 38f);
            headBone.rotation = Quaternion.Slerp(headBone.rotation, maxClamp, .55f);
        }
    }
}
