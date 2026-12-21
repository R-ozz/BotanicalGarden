using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace BotanicalGarden.Player
{
    /// <summary>
    /// Unified mouse / touch / keyboard input (Input System).
    /// Adapted from the reference repo: Pointer handling from DragAndDrop.cs, EnhancedTouch from TouchController.cs,
    /// code-defined WASD composite from PixelTime/PlayerController.cs.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        public static InputReader Instance { get; private set; }

        /// <summary>Screen position of a tap/click that did not hit UI and was not a drag.</summary>
        public event System.Action<Vector2> Tapped;

        /// <summary>Diyalog açıkken false: oyuncu yürümez ve dünyaya dokunmalar iletilmez (UI butonları çalışmaya devam eder).
        /// Hocanın AdvancedInputController örneğindeki SwitchCurrentActionMap("UI") fikrinin basit hali.</summary>
        public bool GameplayEnabled { get; set; } = true;
        /// <summary>Son bilinen imleç / parmak konumu (yerleştirme modunda hayalet obje bunu takip eder).</summary>
        public Vector2 PointerPosition { get; private set; }
        public bool PointerHeld => _pressing && !_pressOverUi;

        public Vector2 Move => GameplayEnabled && _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
        public float Zoom { get; private set; }
        public Vector2 DragDelta { get; private set; }

        InputAction _move;
        Vector2 _pressPos, _lastPos;
        bool _pressing, _pressOverUi, _dragging;
        float _lastPinch;
        const float DragThresholdPixels = 18f;

        void Awake()
        {
            Instance = this;
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/s").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/a").With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/d").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
        }

        void OnEnable() { _move.Enable(); EnhancedTouchSupport.Enable(); }
        void OnDisable() { _move.Disable(); EnhancedTouchSupport.Disable(); }

        void Update()
        {
            Zoom = 0f; DragDelta = Vector2.zero;

            if (Touch.activeTouches.Count >= 2) { HandlePinch(); return; }
            _lastPinch = 0f;

            if (Touch.activeTouches.Count == 1) { HandleTouch(Touch.activeTouches[0]); return; }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f && !IsOverUi(mouse.position.ReadValue())) Zoom = Mathf.Sign(scroll);
                HandlePointer(mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed,
                              mouse.leftButton.wasReleasedThisFrame, mouse.position.ReadValue());
            }
        }

        void HandleTouch(Touch t)
        {
            HandlePointer(t.phase == TouchPhase.Began,
                          t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary || t.phase == TouchPhase.Began,
                          t.phase == TouchPhase.Ended, t.screenPosition);
            if (t.phase == TouchPhase.Canceled) { _pressing = false; _dragging = false; }
        }

        void HandlePointer(bool down, bool held, bool up, Vector2 pos)
        {
            PointerPosition = pos;
            if (down)
            {
                _pressing = true; _dragging = false; _pressPos = pos; _lastPos = pos;
                _pressOverUi = IsOverUi(pos);
            }
            if (_pressing && held && !_pressOverUi)
            {
                if (!_dragging && (pos - _pressPos).sqrMagnitude > DragThresholdPixels * DragThresholdPixels) { _dragging = true; _lastPos = _pressPos; }
                if (_dragging) { DragDelta = pos - _lastPos; _lastPos = pos; }   // camera pan
            }
            if (_pressing && up)
            {
                _pressing = false;
                if (GameplayEnabled && !_pressOverUi && !_dragging && !IsOverUi(pos)) Tapped?.Invoke(pos);
                _dragging = false;
            }
        }

        void HandlePinch()
        {
            var a = Touch.activeTouches[0]; var b = Touch.activeTouches[1];
            float d = Vector2.Distance(a.screenPosition, b.screenPosition);
            if (_lastPinch > 0f) Zoom = Mathf.Clamp((d - _lastPinch) * 0.02f, -1f, 1f);
            _lastPinch = d;
            _pressing = false; _dragging = false;
        }

        static readonly List<RaycastResult> _hits = new List<RaycastResult>();

        public static bool IsOverUi(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            _hits.Clear();
            EventSystem.current.RaycastAll(ped, _hits);
            return _hits.Count > 0;
        }
    }
}
