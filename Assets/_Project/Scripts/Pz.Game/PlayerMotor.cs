// 第一人称移动：WASD + 鼠标视角 + 重力跳跃，最朴素的输入即可验证工程活着
// @trace MECH-001
using UnityEngine;

namespace Pz.Game
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        public float walkSpeed = 5f;
        public float sprintSpeed = 7.5f;
        public float jumpHeight = 1.1f;
        public float gravity = -19.6f;
        public float lookSensitivity = 2.2f;

        private CharacterController _cc;
        private Transform _cam;
        private float _pitch;
        private float _verticalVelocity;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            var cam = GetComponentInChildren<Camera>();
            _cam = cam != null ? cam.transform : null;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            Look();
            Move();
        }

        private void Look()
        {
            if (_cam == null) return;
            var mx = Input.GetAxis("Mouse X") * lookSensitivity;
            var my = Input.GetAxis("Mouse Y") * lookSensitivity;

            transform.Rotate(0f, mx, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - my, -85f, 85f);
            _cam.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        private void Move()
        {
            var h = Input.GetAxisRaw("Horizontal");
            var v = Input.GetAxisRaw("Vertical");
            var dir = transform.right * h + transform.forward * v;
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            var speed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;

            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
                if (Input.GetKeyDown(KeyCode.Space))
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * Time.deltaTime;
            var motion = dir * speed + Vector3.up * _verticalVelocity;
            _cc.Move(motion * Time.deltaTime);
        }
    }
}
