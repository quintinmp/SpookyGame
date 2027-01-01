using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace StarterAssets
{
    public class StarterAssetsInputs : MonoBehaviour
    {
        [Header("Character Input Values")]
        public Vector2 move;
        public Vector2 look;
        public bool jump;
        public bool sprint;

        [Header("Movement Settings")]
        public bool analogMovement;

        [Header("Mouse Cursor Settings")]
        public bool cursorLocked = true;
        public bool cursorInputForLook = true;

        [Header("Sprint Toggle")]
        public bool toggleSprintOnGamepad = true;
        public float sprintStopThreshold = 0.1f;

#if ENABLE_INPUT_SYSTEM
        private PlayerInput _playerInput;
#endif
        private bool _sprintToggled;
        private Vector2 _rawMove;
        private bool _moveLocked;

        // Stick value even while movement is locked (used by lean)
        public Vector2 RawMove => _rawMove;

        // True = player can't walk, but the stick is still read
        public bool MoveLocked
        {
            get => _moveLocked;
            set
            {
                _moveLocked = value;
                move = value ? Vector2.zero : _rawMove;
            }
        }

#if ENABLE_INPUT_SYSTEM
        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
        }

        private void Update()
        {
            // Toggled sprint ends when the stick goes neutral
            if (_sprintToggled && move.sqrMagnitude < sprintStopThreshold * sprintStopThreshold)
            {
                _sprintToggled = false;
                sprint = false;
            }
        }

        public void OnMove(InputValue value)
        {
            MoveInput(value.Get<Vector2>());
        }

        public void OnLook(InputValue value)
        {
            if (cursorInputForLook)
            {
                LookInput(value.Get<Vector2>());
            }
        }

        public void OnJump(InputValue value)
        {
            JumpInput(value.isPressed);
        }

        public void OnSprint(InputValue value)
        {
            if (toggleSprintOnGamepad && _playerInput.currentControlScheme == "Gamepad")
            {
                if (value.isPressed)
                {
                    _sprintToggled = !_sprintToggled;
                    sprint = _sprintToggled;
                }
                return;
            }

            SprintInput(value.isPressed);
        }
#endif

        public void MoveInput(Vector2 newMoveDirection)
        {
            _rawMove = newMoveDirection;
            move = _moveLocked ? Vector2.zero : newMoveDirection;
        }

        public void LookInput(Vector2 newLookDirection)
        {
            look = newLookDirection;
        }

        public void JumpInput(bool newJumpState)
        {
            jump = newJumpState;
        }

        public void SprintInput(bool newSprintState)
        {
            sprint = newSprintState;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // Handled by CursorFocus (respects menus)
        }

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
        // Turns off gamepad toggle sprint. Held sprint on keyboard is left alone.
        public void CancelSprintToggle()
        {
            if (!_sprintToggled) return;
            _sprintToggled = false;
            sprint = false;
        }
    }
}