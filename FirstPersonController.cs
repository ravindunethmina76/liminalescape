using UnityEngine;

namespace LiminalEscape
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        public Camera view;
        public Light torch;
        public float walkSpeed = 4f, sprintSpeed = 6.8f, crouchSpeed = 2.2f, jumpHeight = 1.2f, sensitivity = 2f;

        CharacterController body;
        float pitch, vertical, bob;
        bool paused, crouching;
        bool wasGrounded;
        bool sprinting;
        int ignoreMouseFrames;
        float baseTorchIntensity = 5.5f;

        public bool IsPaused => paused;
        public bool IsCrouching => crouching;
        public bool IsSprinting => sprinting;

        bool IsOnFloor()
        {
            return Physics.Raycast(transform.position + Vector3.up * .2f,
                Vector3.down, .32f, ~0, QueryTriggerInteraction.Ignore);
        }

        void Start()
        {
            body = GetComponent<CharacterController>();
            body.radius = .32f;
            body.skinWidth = .04f;
            body.stepOffset = .25f;
            // Streamed static colliders must not push the player across a room.
            // The levels have a continuous flat floor at y=0, handled below.
            body.enableOverlapRecovery = false;
            Time.timeScale = paused ? 0f : 1f;
            if (!view) view = GetComponentInChildren<Camera>();
            if (view) view.nearClipPlane = .05f;
            if (torch) baseTorchIntensity = Mathf.Max(4f, torch.intensity);
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        public void SetPaused(bool value)
        {
            paused = value;
            if (!value) ignoreMouseFrames = 2;
            Time.timeScale = paused ? 0f : 1f;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        void Update()
        {
            var gs = GameState.Instance;
            if (!gs) return;

            if (Input.GetKeyDown(KeyCode.Escape) && gs.health > 0f) SetPaused(!paused);
            if (paused || gs.health <= 0f)
            {
                sprinting = false;
                if (GameAudio.Instance) GameAudio.Instance.SetPlayerWalking(0f, false, false);
                return;
            }

            float mouseX = Cursor.lockState == CursorLockMode.Locked ? Input.GetAxisRaw("Mouse X") : 0f;
            float mouseY = Cursor.lockState == CursorLockMode.Locked ? Input.GetAxisRaw("Mouse Y") : 0f;
            if (ignoreMouseFrames > 0)
            {
                ignoreMouseFrames--;
                mouseX = mouseY = 0f;
            }
            // Cursor recentering and focus changes can report a huge legacy-axis
            // delta for one frame, which looks like the player teleported.
            transform.Rotate(0f, Mathf.Clamp(mouseX * sensitivity, -12f, 12f), 0f);
            pitch = Mathf.Clamp(pitch - Mathf.Clamp(mouseY * sensitivity, -12f, 12f), -85f, 85f);
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl))
                crouching = !crouching;

            float sideways = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float forwards = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            Vector3 input = new Vector3(sideways, 0f, forwards);
            bool sprint = !crouching && Input.GetKey(KeyCode.LeftShift) && input.sqrMagnitude > .1f && gs.stamina > 0f;
            sprinting = sprint;
            gs.stamina = Mathf.Clamp(gs.stamina + (sprint ? -22f : 16f) * Time.deltaTime, 0f, 100f);

            float speed = crouching ? crouchSpeed : sprint ? sprintSpeed : walkSpeed;
            float frameTime = Mathf.Min(Time.deltaTime, .08f);

            bool grounded = vertical <= 0f && (body.isGrounded || IsOnFloor());
            if (grounded)
            {
                vertical = 0f;
                if (!crouching && Input.GetKeyDown(KeyCode.Space))
                {
                    vertical = Mathf.Sqrt(2f * 9.81f * jumpHeight);
                    if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.jump, .52f);
                }
            }
            if (!grounded || vertical > 0f) vertical -= 9.81f * frameTime;
            Vector3 horizontal = transform.TransformDirection(Vector3.ClampMagnitude(input, 1f)) * speed;
            Vector3 beforeMove = transform.position;
            body.Move((horizontal + Vector3.up * vertical) * frameTime);
            if (transform.position.y < 0f)
            {
                transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
                vertical = 0f;
                Physics.SyncTransforms();
            }
            bool onFloor = vertical <= 0f && (body.isGrounded || IsOnFloor());
            if (GameAudio.Instance)
            {
                if (!wasGrounded && onFloor)
                    GameAudio.Instance.PlayPlayer(GameAudio.Instance.stoneLanding, .22f);
                Vector3 displacement = transform.position - beforeMove;
                float actualSpeed = new Vector2(displacement.x, displacement.z).magnitude
                    / Mathf.Max(.001f, frameTime);
                GameAudio.Instance.SetPlayerWalking(input.sqrMagnitude > .04f ? actualSpeed : 0f, sprint, crouching);
            }
            wasGrounded = onFloor;

            float targetHeight = crouching ? 1.15f : 1.8f;
            if (Mathf.Abs(body.height - targetHeight) > .005f)
            {
                body.height = Mathf.MoveTowards(body.height, targetHeight, Time.deltaTime * 6f);
                body.center = new Vector3(0f, body.height * .5f, 0f);
            }

            bob += input.magnitude * speed * Time.deltaTime;
            float eyeY = crouching ? 1.02f : 1.65f;
            view.transform.localPosition = Vector3.Lerp(
                view.transform.localPosition,
                new Vector3(0f, eyeY + (input.sqrMagnitude > .01f ? Mathf.Sin(bob * 2.5f) * .025f : 0f), 0f),
                Time.deltaTime * 8f);

            bool aiming = Input.GetMouseButton(1) && !sprint;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, aiming ? 48f : sprint ? 68f : 62f, Time.deltaTime * 8f);

            if (torch)
            {
                if (Input.GetKeyDown(KeyCode.F))
                {
                    torch.enabled = !torch.enabled;
                    if (GameAudio.Instance) GameAudio.Instance.PlayPlayer(GameAudio.Instance.torchClick, .52f);
                }
                if (torch.enabled)
                {
                    gs.battery = Mathf.Max(0f, gs.battery - (100f / 300f) * Time.deltaTime);
                    if (gs.battery <= .1f)
                    {
                        torch.intensity = 1.0f;
                    }
                    else if (gs.battery < 15f)
                    {
                        float flick = Mathf.PerlinNoise(Time.time * 16f, 3.7f);
                        torch.intensity = flick < .25f ? baseTorchIntensity * .2f : baseTorchIntensity * .75f;
                    }
                    else
                    {
                        torch.intensity = baseTorchIntensity;
                    }
                }
                else
                {
                    if (gs.battery < 18f) gs.battery = Mathf.Min(18f, gs.battery + 1.4f * Time.deltaTime);
                }
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) ignoreMouseFrames = 2;
        }
    }
}
