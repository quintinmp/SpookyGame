using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
    [RequireComponent(typeof(PlayerInput))]
#endif
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Move speed of the character in m/s")]
        public float MoveSpeed = 4.0f;
        [Tooltip("Sprint speed of the character in m/s")]
        public float SprintSpeed = 6.0f;
        [Tooltip("Rotation speed of the character")]
        public float RotationSpeed = 1.0f;
        [Tooltip("Acceleration and deceleration")]
        public float SpeedChangeRate = 10.0f;

        [Space(10)]
        [Tooltip("The height the player can jump")]
        public float JumpHeight = 1.2f;
        [Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
        public float Gravity = -15.0f;

        [Space(10)]
        [Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
        public float JumpTimeout = 0.1f;
        [Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        [Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
        public bool Grounded = true;
        [Tooltip("Useful for rough ground")]
        public float GroundedOffset = -0.14f;
        [Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
        public float GroundedRadius = 0.5f;
        [Tooltip("What layers the character uses as ground")]
        public LayerMask GroundLayers;
        [Tooltip("How far down to check the ground angle")]
        public float SlopeCheckDistance = 0.3f;
        [Tooltip("How fast the player gets pushed off steep surfaces")]
        public float SteepSlideSpeed = 6f;

        [Header("Cinemachine")]
        [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
        public GameObject CinemachineCameraTarget;
        [Tooltip("How far in degrees can you move the camera up")]
        public float TopClamp = 90.0f;
        [Tooltip("How far in degrees can you move the camera down")]
        public float BottomClamp = -90.0f;

        [Header("Gamepad Look")]
        [Tooltip("Degrees per second at full stick tilt")]
        public float GamepadYawSpeed = 180f;
        public float GamepadPitchSpeed = 120f;
        [Tooltip("1 = linear, 2-3 = finer small movements, same top speed")]
        [Range(1f, 4f)] public float GamepadResponseCurve = 2f;
        // set each frame by AimLook (1 = no change)
        public float MouseLookScale { get; set; } = 1f;
        public float GamepadLookScale { get; set; } = 1f;

        [Tooltip("How far off the crosshair (degrees) something can be and still get picked")]
        [SerializeField, Range(0f, 15f)] private float aimAssistAngle = 5f;
        [Tooltip("Layers that block interacting")]
        [SerializeField] private LayerMask sightBlockers = ~0;

        private readonly Collider[] _nearby = new Collider[64];

        // cinemachine
        private float _cinemachineTargetPitch;

        // player
        private float _speed;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _terminalVelocity = 53.0f;
        private bool _onSteepSlope;
        private Vector3 _steepNormal;
        private float _steepTimer;
        private const float SteepMemory = 0.1f;
        private bool _hasSteepContact;
        private Vector3 _steepContactNormal;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

    
#if ENABLE_INPUT_SYSTEM
        private PlayerInput _playerInput;
#endif
        private CharacterController _controller;
        private StarterAssetsInputs _input;
        private GameObject _mainCamera;

        private const float _threshold = 0.01f;

        private bool IsCurrentDeviceMouse
        {
            get
            {
                #if ENABLE_INPUT_SYSTEM
                return _playerInput.currentControlScheme == "KeyboardMouse";
                #else
                return false;
                #endif
            }
        }

        private void Awake()
        {
            // get a reference to our main camera
            if (_mainCamera == null)
            {
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
            }
        }

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
#if ENABLE_INPUT_SYSTEM
            _playerInput = GetComponent<PlayerInput>();
#else
            Debug.LogError( "Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

            // reset our timeouts on start
            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
        }

        public event System.Action Jumped;
        public bool MovementLocked { get; set; }
        public bool LookLocked { get; set; }
        public bool JumpBlocked { get; set; }
        public float Pitch => _cinemachineTargetPitch;

        public void SetLook(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _cinemachineTargetPitch = ClampAngle(pitch, BottomClamp, TopClamp);
            CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0f, 0f);
        }

        private void Update()
        {
            JumpAndGravity();
            GroundedCheck();
            Move();
        }

        private void LateUpdate()
        {
            CameraRotation();
        }

        private void GroundedCheck()
        {
            Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
            bool touching = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);

            Grounded = false;
            _onSteepSlope = false;
            _steepTimer -= Time.deltaTime;

            if (!touching)
            {
                _steepTimer = 0f;
                return;
            }

            // Walkable surface under the center of the feet
            bool walkable = Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down,
                out RaycastHit centerHit, 0.1f + SlopeCheckDistance, GroundLayers, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(centerHit.normal, Vector3.up) <= _controller.slopeLimit;

            // Angle of whatever the feet are touching
            Vector3 castOrigin = transform.position + Vector3.up * (GroundedRadius + 0.1f);
            bool castHit = Physics.SphereCast(castOrigin, GroundedRadius, Vector3.down, out RaycastHit hit,
                0.1f + SlopeCheckDistance, GroundLayers, QueryTriggerInteraction.Ignore);

            if (castHit && Vector3.Angle(hit.normal, Vector3.up) <= _controller.slopeLimit)
                walkable = true;

            if (walkable)
            {
                Grounded = true;
                _steepTimer = 0f;
                return;
            }

            // Not walkable: get the steep angle from the cast, or from the controller's last contact
            if (castHit)
            {
                _steepNormal = hit.normal;
                _steepTimer = SteepMemory;
            }
            else if (_hasSteepContact)
            {
                _steepNormal = _steepContactNormal;
                _steepTimer = SteepMemory;
            }

            // Stays on briefly if both miss, so the slide doesn't flicker
            _onSteepSlope = _steepTimer > 0f;
        }
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Only ground layers
            if ((GroundLayers.value & (1 << hit.gameObject.layer)) == 0) return;

            // Only surfaces under the player that face upward (ignores walls and ceilings)
            if (hit.normal.y <= 0.01f) return;

            // Only surfaces too steep to stand on (edges, lips, sloped faces)
            if (Vector3.Angle(hit.normal, Vector3.up) > _controller.slopeLimit)
            {
                _hasSteepContact = true;
                _steepContactNormal = hit.normal;
            }
        }

        private void CameraRotation()
        {
            if (LookLocked) return;
            Vector2 look = _input.look;
            if (look.sqrMagnitude < _threshold) return;

            float pitch, yaw;
            if (IsCurrentDeviceMouse)
            {
                pitch = look.y * RotationSpeed * MouseLookScale;
                yaw = look.x * RotationSpeed * MouseLookScale;
            }
            else
            {
                float mag = Mathf.Clamp01(look.magnitude);
                Vector2 curved = look.normalized * Mathf.Pow(mag, GamepadResponseCurve);
                pitch = curved.y * GamepadPitchSpeed * GamepadLookScale * Time.deltaTime;
                yaw = curved.x * GamepadYawSpeed * GamepadLookScale * Time.deltaTime;
            }

            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch + pitch, BottomClamp, TopClamp);
            CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);

            _rotationVelocity = yaw;
            transform.Rotate(Vector3.up * yaw);
        }

        private void Move()
        {
            Vector2 move = MovementLocked ? Vector2.zero : _input.move;
            bool sprint = !MovementLocked && _input.sprint;

            // set target speed based on move speed, sprint speed and if sprint is pressed
            float targetSpeed = sprint ? SprintSpeed : MoveSpeed;

            // a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

            // note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is no input, set the target speed to 0
            if (move == Vector2.zero) targetSpeed = 0.0f;

            // a reference to the players current horizontal velocity
            float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

            float speedOffset = 0.1f;
            float inputMagnitude = _input.analogMovement ? move.magnitude : 1f;

            // accelerate or decelerate to target speed
            if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
            {
                // creates curved result rather than a linear one giving a more organic speed change
                // note T in Lerp is clamped, so we don't need to clamp our speed
                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

                // round speed to 3 decimal places
                _speed = Mathf.Round(_speed * 1000f) / 1000f;
            }
            else
            {
                _speed = targetSpeed;
            }

            // normalise input direction
            Vector3 inputDirection = new Vector3(move.x, 0.0f, move.y).normalized;

            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is a move input rotate player when the player is moving
            if (move != Vector2.zero)
            {
                // move
                inputDirection = transform.right * move.x + transform.forward * move.y;
            }

            Vector3 horizontalMove = inputDirection.normalized * _speed;
            Vector3 slideMove = Vector3.zero;

            // Steep source: grounded check first, then the controller's own contacts from last frame
            bool steep = _onSteepSlope;
            Vector3 steepNormal = _steepNormal;
            if (!steep && !Grounded && _hasSteepContact)
            {
                steep = true;
                steepNormal = _steepContactNormal;
            }
            _hasSteepContact = false; // refilled by this frame's Move

            if (steep)
            {
                // Remove only the part of input that pushes into the steep face
                Vector3 away = new Vector3(steepNormal.x, 0f, steepNormal.z).normalized;
                float into = Vector3.Dot(horizontalMove, away);
                // While rising, allow just enough forward movement to follow the face.
                // The small extra keeps contact steady.
                float maxInto = 0f;
                if (_verticalVelocity > 0f)
                {
                    float flat = new Vector2(steepNormal.x, steepNormal.z).magnitude;
                    maxInto = _verticalVelocity * steepNormal.y / Mathf.Max(flat, 0.01f) + 0.2f;
                }

                if (into < -maxInto)
                {
                    horizontalMove -= away * (into + maxInto);
                }

                // Once falling, slide down along the face instead of using gravity
                if (_verticalVelocity <= 0f)
                {
                    _verticalVelocity = 0f;
                    slideMove = Vector3.ProjectOnPlane(Vector3.down, steepNormal).normalized * SteepSlideSpeed;

                    // Outward slide only tops up what the player is already doing, never stacks on it
                    float slideOut = Vector3.Dot(slideMove, away);
                    float moveOut = Vector3.Dot(horizontalMove, away);
                    slideMove -= away * Mathf.Min(slideOut, moveOut);
                }
            }

            _controller.Move((horizontalMove + slideMove + new Vector3(0.0f, _verticalVelocity, 0.0f)) * Time.deltaTime);

            // Kill upward velocity when the head hits something
            if ((_controller.collisionFlags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        private void JumpAndGravity()
        {
            if (MovementLocked || JumpBlocked) _input.jump = false;

            if (Grounded)
            {
                // reset the fall timeout timer
                _fallTimeoutDelta = FallTimeout;

                // stop our velocity dropping infinitely when grounded
                if (_verticalVelocity < 0.0f)
                {
                    _verticalVelocity = -2f;
                }

                // Jump
                if (_input.jump && _jumpTimeoutDelta <= 0.0f)
                {
                    // the square root of H * -2 * G = how much velocity needed to reach desired height
                    _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                    Jumped?.Invoke();
                }

                // jump timeout
                if (_jumpTimeoutDelta >= 0.0f)
                {
                    _jumpTimeoutDelta -= Time.deltaTime;
                }
            }
            else
            {
                // reset the jump timeout timer
                _jumpTimeoutDelta = JumpTimeout;

                // fall timeout
                if (_fallTimeoutDelta >= 0.0f)
                {
                    _fallTimeoutDelta -= Time.deltaTime;
                }

                // if we are not grounded, do not jump
                _input.jump = false;
            }

            // apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
            if (_verticalVelocity < _terminalVelocity)
            {
                _verticalVelocity += Gravity * Time.deltaTime;
            }
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }
        // Instant move + facing. CharacterController has to be off or it overwrites the position.
        public void Teleport(Vector3 position, float yaw, float pitch)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;

            _cinemachineTargetPitch = ClampAngle(pitch, BottomClamp, TopClamp);
            CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0f, 0f);

            _speed = 0f;
            _verticalVelocity = 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            if (Grounded) Gizmos.color = transparentGreen;
            else Gizmos.color = transparentRed;

            // when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
            Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
        }
    }
}