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
            _pitch = Mathf.Clamp(_pitch - my, -89f, 89f);
            if (_cam) _cam.transform.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        void Move()
        {
            float speed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;
            Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            Vector3 wish = transform.TransformDirection(input.normalized);

            if (flying)
            {
                Vector3 v = wish * flySpeed;
                if (Input.GetKey(KeyCode.Space)) v.y += flySpeed;
                if (Input.GetKey(KeyCode.LeftControl)) v.y -= flySpeed;
                _cc.Move(v * Time.deltaTime);
                _vSpeed = 0f;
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
            }
        }

        void HandleToggles()
        {
            if (Input.GetKeyDown(KeyCode.V)) flying = !flying;
            if (Input.GetKeyDown(KeyCode.F) && _torch) _torch.enabled = !_torch.enabled;
        }
    }
}
