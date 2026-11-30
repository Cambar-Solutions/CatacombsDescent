using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// First-person "creative mode" player for walking the generated map.
    /// Grounded walking/running/jumping with real collision (CharacterController),
    /// plus a toggle to fly freely through the catacombs. No damage, no sanity,
    /// no enemies — this is a map-exploration player, per the current scope.
    ///
    /// Controls:
    ///   Mouse      look        (Esc frees the cursor)
    ///   WASD       move
    ///   Shift      sprint
    ///   Space      jump (walk mode) / ascend (fly mode)
    ///   Ctrl       descend (fly mode)
    ///   F          toggle flashlight
    ///   V          toggle fly / walk (creative)
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class CreativePlayer : MonoBehaviour
    {
        [Header("Move")]
        public float walkSpeed = 4f;
        public float sprintSpeed = 8f;
        public float flySpeed = 10f;
        public float jumpHeight = 1.3f;
        public float gravity = -18f;
        public float lookSensitivity = 2.2f;

        [Header("State")]
        public bool flying = false;

        CharacterController _cc;
        Camera _cam;
        Light _torch;
        float _pitch;
        float _vSpeed;
        bool _cursorLocked = true;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cam = GetComponentInChildren<Camera>();
            _torch = GetComponentInChildren<Light>();
            LockCursor(true);
        }

        void Update()
        {
            // Stay fully inert outside active play (menu/pause/game-over/victory),
            // so we never fight the menu for the cursor. GameManager may not exist
            // in test scenes, so a missing one is treated as "allowed to run".
            if (!GameManager.IsPlaying && GameManager.Instance != null)
            {
                if (_cursorLocked) LockCursor(false);
                return;
            }

            if (frozen)
            {
                // Held (e.g. by a Colgado): can look around, cannot move.
                IsWalking = false;
                IsSprinting = false;
                HandleCursor();
                if (_cursorLocked) Look();
                return;
            }

            HandleCursor();
            if (_cursorLocked) Look();
            Move();
            HandleToggles();
        }

        void HandleCursor()
        {
            // Escape is owned by GameManager (pause). We only re-capture the
            // cursor on click when it was freed.
            if (Input.GetMouseButtonDown(0) && !_cursorLocked) LockCursor(true);
        }

        void LockCursor(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Look()
        {
            float mx = Input.GetAxis("Mouse X") * lookSensitivity;
            float my = Input.GetAxis("Mouse Y") * lookSensitivity;
            transform.Rotate(Vector3.up, mx);
            float p = Mathf.Clamp(_pitch - my, -89f, 89f);
            // Crawling restricts how far you can look up/down (GDD §15); ease
            // into the narrower range instead of snapping.
            if (Mathf.Abs(p) > pitchLimit)
                p = Mathf.MoveTowards(p, Mathf.Sign(p) * pitchLimit, 150f * Time.deltaTime);
            _pitch = p;
            if (_cam) _cam.transform.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        void Move()
        {
            Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            bool moving = input.sqrMagnitude > 0.01f;
            IsSprinting = canSprint && moving && !flying && Input.GetKey(KeyCode.LeftShift);
            float speed = IsSprinting ? sprintSpeed : walkSpeed;
            Vector3 wish = transform.TransformDirection(input.normalized);

            if (flying)
            {
                Vector3 v = wish * flySpeed;
                if (Input.GetKey(KeyCode.Space)) v.y += flySpeed;
                if (Input.GetKey(KeyCode.LeftControl)) v.y -= flySpeed;
                _cc.Move(v * Time.deltaTime);
                _vSpeed = 0f;
                IsWalking = false;
            }
            else
            {
                if (_cc.isGrounded)
                {
                    _vSpeed = -1f;
                    if (Input.GetKeyDown(KeyCode.Space))
                        _vSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
                else
                {
                    _vSpeed += gravity * Time.deltaTime;
                }
                Vector3 v = wish * speed;
                v.y = _vSpeed;
                _cc.Move(v * Time.deltaTime);
                IsWalking = moving && _cc.isGrounded;
            }
        }

        /// <summary>Movement locked (look still works). Set by threats that hold the player.</summary>
        [System.NonSerialized] public bool frozen;
        /// <summary>Max look up/down in degrees; CrouchHide narrows it while crawling.</summary>
        [System.NonSerialized] public float pitchLimit = 89f;
        /// <summary>Set false by <see cref="Stamina"/> when exhausted.</summary>
        [System.NonSerialized] public bool canSprint = true;
        /// <summary>True this frame if Shift is actually making the player run.</summary>
        public bool IsSprinting { get; private set; }
        /// <summary>True while moving on the ground (drives head-bob and footsteps).</summary>
        public bool IsWalking { get; private set; }

        void HandleToggles()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Debug fly mode would let players skip the irreversible descent.
            if (Input.GetKeyDown(KeyCode.V)) flying = !flying;
#endif
            if (Input.GetKeyDown(KeyCode.F) && _torch) _torch.enabled = !_torch.enabled;
        }
    }
}
