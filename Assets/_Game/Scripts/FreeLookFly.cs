using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Minimal free-look fly camera for inspecting the generated catacombs.
    /// This is a map-preview tool, not the final player controller.
    /// WASD/QE to move, hold right mouse to look, Shift to sprint.
    /// </summary>
    public sealed class FreeLookFly : MonoBehaviour
    {
        public float moveSpeed = 6f;
        public float sprintMultiplier = 3f;
        public float lookSensitivity = 2.5f;

        float _yaw, _pitch;

        void Start()
        {
            var e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x;
        }

        void Update()
        {
            // Look only while holding right mouse button.
            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * lookSensitivity;
                _pitch -= Input.GetAxis("Mouse Y") * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch, -89f, 89f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            float speed = moveSpeed * (Input.GetKey(KeyCode.LeftShift) ? sprintMultiplier : 1f);
            Vector3 dir = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) dir += transform.forward;
            if (Input.GetKey(KeyCode.S)) dir -= transform.forward;
            if (Input.GetKey(KeyCode.D)) dir += transform.right;
            if (Input.GetKey(KeyCode.A)) dir -= transform.right;
            if (Input.GetKey(KeyCode.E)) dir += Vector3.up;
            if (Input.GetKey(KeyCode.Q)) dir -= Vector3.up;

            transform.position += dir.normalized * speed * Time.deltaTime;
        }
    }
}
