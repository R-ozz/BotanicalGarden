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

        Camera _cam;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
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

        void LateUpdate()
        {
            var input = InputReader.Instance;
            if (input != null && Mathf.Abs(input.Zoom) > 0f)
                _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - input.Zoom * zoomStep, minSize, MaxAllowedSize());
            _cam.orthographicSize = Mathf.Min(_cam.orthographicSize, MaxAllowedSize());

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
