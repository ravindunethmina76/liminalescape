using System.Collections;
using UnityEngine;

namespace LiminalEscape
{
    public sealed class ClownWeepingStalker : MonoBehaviour
    {
        public Transform player;
        public Camera view;
        public float respawnDelay = 300f;
        public float speed = 2.15f;
        public float stareKillTime = 60f;
        public float walkAnimSpeed = .76f, attackAnimSpeed = .70f;
        public Animator animator;
        [HideInInspector] public float health = 420f;

        CharacterController body;
        Transform headBone;
        float nextAttack, attackAnimationUntil, attackAt, staggerUntil;
        float observedSeconds;
        bool attackPending, dead, currentlyObserved;
        string currentState;
        float steerSign = 1f;
        float steerHoldUntil;

        public bool IsDead => dead;
        public bool IsFrozenByGaze => currentlyObserved && !dead;
        public float ObserveProgress => Mathf.Clamp01(observedSeconds / Mathf.Max(1f, stareKillTime));

        void Awake()
        {
            if (health <= 0f) health = 420f;
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.applyRootMotion = false;
                if (animator.isHuman) headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            }

            foreach (var col in GetComponents<BoxCollider>()) col.enabled = false;

            Vector3 s = transform.lossyScale;
            float sx = Mathf.Max(.02f, Mathf.Abs(s.x));
            float sy = Mathf.Max(.02f, Mathf.Abs(s.y));
            float sz = Mathf.Max(.02f, Mathf.Abs(s.z));
            float rScale = Mathf.Max(sx, sz);

            body = GetComponent<CharacterController>();
            if (!body) body = gameObject.AddComponent<CharacterController>();
            body.height = 1.9f / sy;
            body.radius = .4f / rScale;
            body.center = new Vector3(0f, .95f / sy, 0f);

            var hitbox = new GameObject("Clown hitbox");
            hitbox.transform.SetParent(transform, false);
            var box = hitbox.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .95f / sy, 0f);
            box.size = new Vector3(1.0f / sx, 1.9f / sy, 1.0f / sz);
            box.isTrigger = true;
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
                staggerUntil = Time.time + .18f;
                attackAnimationUntil = Mathf.Max(attackAnimationUntil, Time.time + .35f);
                if (animator && animator.runtimeAnimatorController) animator.speed = .85f;
                Animate("True_Clown_Stunned");
                if (body && body.enabled && direction.sqrMagnitude > .001f)
                {
                    Vector3 push = new Vector3(direction.x, 0f, direction.z).normalized * .15f;
                    body.Move(push);
                }
                return;
            }

            dead = true;
            currentlyObserved = false;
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
            // Only Clowns are tough against bullets; staring at them for 60s destroys them cleanly.
            float damage = shotgun
                ? (headshot ? 80f : 48f)
                : (headshot ? 50f : 28f);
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
            float elapsed = 0f;
            const float duration = .38f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(startRot, endRot, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
        }

        void Animate(string state)
        {
            if (!animator || currentState == state || !HasState(state)) return;
            currentState = state;
            animator.CrossFadeInFixedTime(state, .15f);
        }

        bool IsObservedByPlayer()
        {
            if (!view)
            {
                if (player) view = player.GetComponentInChildren<Camera>();
                if (!view) return false;
            }

            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Vector3 target = bounds.center;
            Vector3 toClown = target - view.transform.position;
            float dist = toClown.magnitude;
            if (dist > 36f || dist < .05f) return false;

            // Must be within player's active forward field of view.
            if (Vector3.Dot(view.transform.forward, toClown / dist) < .40f) return false;

            var planes = GeometryUtility.CalculateFrustumPlanes(view);
            if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return false;

            for (int i = -1; i <= 1; i++)
            {
                Vector3 point = target + Vector3.up * (i * bounds.extents.y * .45f);
                if (Physics.Linecast(view.transform.position, point, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && hit.transform != transform && !hit.transform.IsChildOf(transform)
                    && hit.transform != player && !hit.transform.IsChildOf(player))
                    continue;
                return true;
            }
            return false;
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
            var hits = Physics.SphereCastAll(origin, .30f, dir, probeDistance, ~0, QueryTriggerInteraction.Ignore);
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

            currentlyObserved = IsObservedByPlayer();
            if (currentlyObserved)
            {
                // RE8 Mannequin rule: frozen completely while looked at, and dies after ~1 minute of staring.
                attackPending = false;
                if (animator && animator.runtimeAnimatorController) animator.speed = 0f;
                observedSeconds += Time.deltaTime;
                if (observedSeconds >= stareKillTime)
                    TakeHit(health, view ? -view.transform.forward : -transform.forward);
                return;
            }

            Vector3 toward = player.position - transform.position;
            toward.y = 0f;
            float distance = toward.magnitude;

            if (attackPending && Time.time >= attackAt)
            {
                attackPending = false;
                if (distance < 2.1f && ClearLineOfSight()) GameState.Instance.Damage(20f);
            }

            if (Time.time < staggerUntil) return;
            if (distance > 40f)
            {
                if (animator && animator.runtimeAnimatorController) animator.speed = .75f;
                Animate("True_Clown_Idle");
                return;
            }

            Vector3 desiredDir = distance > .001f ? toward / distance : transform.forward;

            if (distance > 1.55f)
            {
                OpenNearbyDoor();
                Vector3 moveDir = SteerToward(desiredDir);
                Vector3 lookDir = ClearLineOfSight() || distance < 4.5f ? desiredDir : moveDir;
                if (lookDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 7f);

                if (body && body.enabled)
                    body.Move(moveDir * speed * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);

                if (Time.time >= attackAnimationUntil)
                {
                    if (animator && animator.runtimeAnimatorController) animator.speed = walkAnimSpeed;
                    Animate("True_Clown_Walk");
                }
            }
            else
            {
                if (desiredDir.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(desiredDir), Time.deltaTime * 10f);

                if (attackPending && distance > 1.15f && body && body.enabled)
                    body.Move(desiredDir * (speed * .45f) * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);

                if (Time.time >= nextAttack)
                {
                    nextAttack = Time.time + 2.3f;
                    attackAt = Time.time + .60f;
                    attackPending = true;
                    attackAnimationUntil = Time.time + 1.15f;
                    if (animator && animator.runtimeAnimatorController) animator.speed = attackAnimSpeed;
                    Animate("True_Clown_Attack1");
                }
                else if (Time.time >= attackAnimationUntil)
                {
                    if (animator && animator.runtimeAnimatorController) animator.speed = .75f;
                    Animate("True_Clown_Idle");
                }
            }
        }

        void LateUpdate()
        {
            if (dead || currentlyObserved || !headBone || !player || !GameState.Instance || GameState.Instance.health <= 0f) return;
            Vector3 toEye = (player.position + Vector3.up * 1.55f) - headBone.position;
            if (toEye.magnitude > 40f || toEye.sqrMagnitude < .05f) return;

            Quaternion targetLook = Quaternion.LookRotation(toEye.normalized, Vector3.up);
            Quaternion maxClamp = Quaternion.RotateTowards(transform.rotation, targetLook, 40f);
            headBone.rotation = Quaternion.Slerp(headBone.rotation, maxClamp, .6f);
        }
    }
}
