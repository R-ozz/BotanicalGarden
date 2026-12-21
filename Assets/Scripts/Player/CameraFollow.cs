using UnityEngine;

namespace BotanicalGarden.Player
{
    /// <summary>Orthographic follow camera with world bounds, zoom and aspect-ratio-safe clamping.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        [Tooltip("World rectangle the camera may show (x, y, width, height).")]
        public Rect bounds = new Rect(-20, -12, 40, 24);
        public float smooth = 6f;
        public float minSize = 3.5f;
        public float maxSize = 9f;
        public float zoomStep = 0.6f;
        [Tooltip("Show the whole bounds, no follow / zoom (Garden map).")]
        public bool fixedFrame;
        [Tooltip("> 0: keep this width/height ratio on any screen (black bars), so the HUD always matches the painted map.")]
        public float letterboxAspect = 16f / 9f;

        Camera _cam;
        static Camera _bars;
        float _panHold;   // seconds the camera stays where the player dragged it

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            if (letterboxAspect > 0f && _bars == null)
            {
                // Clears the screen outside the letterboxed view to black. Lives across scene loads.
                var go = new GameObject("LetterboxBars");
                DontDestroyOnLoad(go);
                _bars = go.AddComponent<Camera>();
                _bars.depth = -100; _bars.cullingMask = 0;
                _bars.clearFlags = CameraClearFlags.SolidColor; _bars.backgroundColor = Color.black;
                _bars.orthographic = true;
            }
            ApplyLetterbox();
        }

        int _lastW, _lastH;

        void ApplyLetterbox()
        {
            _lastW = Screen.width; _lastH = Screen.height;
            if (letterboxAspect <= 0f || Screen.height == 0) { _cam.rect = new Rect(0, 0, 1, 1); return; }
            float screen = (float)Screen.width / Screen.height;
            if (screen > letterboxAspect)
            {
                float w = letterboxAspect / screen;
                _cam.rect = new Rect((1f - w) / 2f, 0f, w, 1f);
            }
            else
            {
                float h = screen / letterboxAspect;
                _cam.rect = new Rect(0f, (1f - h) / 2f, 1f, h);
            }
        }

        void Start()
        {
            if (target == null)
            {
                var p = FindAnyObjectByType<PlayerController>();
                if (p) target = p.transform;
            }
            if (target) Snap();
        }

        public void Snap()
        {
            if (!target) return;
            var p = target.position;
            transform.position = Clamp(new Vector3(p.x, p.y, -10f));
        }

        UnityEngine.AI.NavMeshAgent _agent;   // cached

        void LateUpdate()
        {
            if (Screen.width != _lastW || Screen.height != _lastH) ApplyLetterbox();
            if (fixedFrame)
            {
                _cam.orthographicSize = MaxAllowedSize();
                transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
                return;
            }
            var input = InputReader.Instance;
            if (input != null && Mathf.Abs(input.Zoom) > 0f)
                _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - input.Zoom * zoomStep, minSize, MaxAllowedSize());
            _cam.orthographicSize = Mathf.Min(_cam.orthographicSize, MaxAllowedSize());

            // Drag (mouse / one finger) pans the map; the camera returns to the player when the player walks.
            if (input != null && input.DragDelta.sqrMagnitude > 0f && _cam.pixelHeight > 0 && !World.PlacementSystem.IsPlacing)   // yerleştirirken sürükleme objeyi taşır, kamerayı değil
            {
                float unitsPerPixel = 2f * _cam.orthographicSize / _cam.pixelHeight;
                transform.position = Clamp(transform.position - (Vector3)(input.DragDelta * unitsPerPixel));
                _panHold = 4f;
                return;
            }
            if (_panHold > 0f)
            {
                if (target && (_agent == null || _agent.transform != target)) _agent = target.GetComponent<UnityEngine.AI.NavMeshAgent>();   // bir kere al, her karede GetComponent çağırma
                bool walking = _agent && _agent.enabled && _agent.velocity.sqrMagnitude > 0.05f;
                _panHold = walking ? 0f : _panHold - Time.unscaledDeltaTime;
                if (_panHold > 0f) return;
            }

            if (!target) return;
            var desired = new Vector3(target.position.x, target.position.y, -10f);
            var pos = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-smooth * Time.deltaTime));
            transform.position = Clamp(pos);
        }

        float MaxAllowedSize()
        {
            // Never show outside the bounds, whatever the screen aspect ratio.
            float byHeight = bounds.height * 0.5f;
            float byWidth = bounds.width * 0.5f / Mathf.Max(0.1f, _cam.aspect);
            return Mathf.Max(minSize, Mathf.Min(maxSize, byHeight, byWidth));
        }

        Vector3 Clamp(Vector3 p)
        {
            float h = _cam.orthographicSize, w = h * _cam.aspect;
            float minX = bounds.xMin + w, maxX = bounds.xMax - w;
            float minY = bounds.yMin + h, maxY = bounds.yMax - h;
            p.x = minX > maxX ? bounds.center.x : Mathf.Clamp(p.x, minX, maxX);
            p.y = minY > maxY ? bounds.center.y : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }
    }
}
