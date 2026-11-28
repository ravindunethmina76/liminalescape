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
        float baseTorchIntensity = 5.5f;

        public bool IsPaused => paused;
        public bool IsCrouching => crouching;

        void Start()
        {
            body = GetComponent<CharacterController>();
            body.radius = .35f;
            body.skinWidth = .025f;
            body.stepOffset = .2f;
            Time.timeScale = 1f;
            if (!view) view = GetComponentInChildren<Camera>();
            if (view) view.nearClipPlane = .05f;
            if (torch) baseTorchIntensity = Mathf.Max(4f, torch.intensity);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SetPaused(bool value)
        {
            paused = value;
            Time.timeScale = paused ? 0f : 1f;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        void Update()
        {
            var gs = GameState.Instance;
            if (!gs) return;

            if (Input.GetKeyDown(KeyCode.Escape) && gs.health > 0f) SetPaused(!paused);
            if (paused || gs.health <= 0f) return;

            transform.Rotate(0f, Input.GetAxisRaw("Mouse X") * sensitivity, 0f);
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -85f, 85f);
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl))
                crouching = !crouching;

            Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            bool sprint = !crouching && Input.GetKey(KeyCode.LeftShift) && input.sqrMagnitude > .1f && gs.stamina > 0f;
            gs.stamina = Mathf.Clamp(gs.stamina + (sprint ? -22f : 16f) * Time.deltaTime, 0f, 100f);

            float speed = crouching ? crouchSpeed : sprint ? sprintSpeed : walkSpeed;
            float frameTime = Mathf.Min(Time.deltaTime, .05f);
            body.Move(transform.TransformDirection(Vector3.ClampMagnitude(input, 1f)) * speed * frameTime);

            if (body.isGrounded)
            {
                vertical = -2f;
                if (!crouching && Input.GetKeyDown(KeyCode.Space))
                    vertical = Mathf.Sqrt(2f * 9.81f * jumpHeight);
            }
            vertical -= 9.81f * frameTime;
            body.Move(Vector3.up * vertical * frameTime);

            float targetHeight = crouching ? 1.15f : 1.8f;
            body.height = Mathf.Lerp(body.height, targetHeight, Time.deltaTime * 10f);
            body.center = new Vector3(0f, body.height * .5f, 0f);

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
                if (Input.GetKeyDown(KeyCode.F)) torch.enabled = !torch.enabled;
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
    }
}
