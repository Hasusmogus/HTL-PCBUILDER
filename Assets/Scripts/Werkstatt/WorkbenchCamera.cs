using PCBuilder.Core;
using UnityEngine;

namespace PCBuilder.Werkstatt
{
    /// <summary>
    /// Kamera für die Werkbank: blickt von oben auf einen Fokuspunkt auf der Arbeitsfläche.
    /// Steuerung (alles begrenzt, damit man den Tisch nie aus den Augen verliert):
    ///   Rechte Maustaste ziehen   -> drehen und neigen
    ///   Mausrad                   -> zoomen
    ///   Mittlere Maustaste ziehen -> verschieben ("Tisch greifen")
    ///   WASD / Pfeiltasten        -> verschieben
    ///   F                         -> zurück zur Startansicht
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class WorkbenchCamera : MonoBehaviour
    {
        [Header("Fokus")]
        [Tooltip("Punkt auf der Arbeitsfläche, auf den die Kamera blickt (Mitte der Arbeitsmatte).")]
        [SerializeField] private Transform focusTarget;
        [Tooltip("Wie weit (in Metern, X/Z) der Blickpunkt vom Fokus weg verschoben werden darf.")]
        [SerializeField] private Vector2 panLimits = new Vector2(0.45f, 0.3f);

        [Header("Startansicht")]
        [Tooltip("Neigung in Grad. 90 = senkrecht von oben.")]
        [SerializeField, Range(10f, 90f)] private float startPitch = 78f;
        [Tooltip("Drehung um die Hochachse in Grad. 0 = Blick von der Vorderkante des Tisches.")]
        [SerializeField] private float startYaw = 0f;
        [Tooltip("Abstand der Kamera zum Fokuspunkt in Metern.")]
        [SerializeField] private float startDistance = 1.15f;

        [Header("Grenzen")]
        [SerializeField, Range(10f, 90f)] private float minPitch = 40f;
        [SerializeField, Range(10f, 90f)] private float maxPitch = 90f;
        [SerializeField] private float minDistance = 0.3f;
        [SerializeField] private float maxDistance = 1.6f;
        [Tooltip("Maximale Drehung links/rechts von der Startansicht in Grad.")]
        [SerializeField, Range(0f, 180f)] private float maxYawOffset = 75f;

        [Header("Steuerung")]
        [Tooltip("Grad pro Pixel Mausbewegung beim Drehen.")]
        [SerializeField] private float rotateSpeed = 0.25f;
        [Tooltip("Anteil des Abstands pro Mausrad-Raster.")]
        [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.12f;
        [Tooltip("Verschiebung mit der Tastatur, in Abständen pro Sekunde.")]
        [SerializeField] private float keyboardPanSpeed = 0.6f;
        [Tooltip("Wie schnell die Kamera ihrem Ziel folgt. Höher = direkter.")]
        [SerializeField] private float sharpness = 14f;
        [SerializeField] private KeyCode resetKey = KeyCode.F;

        private Camera cam;

        // Zielwerte (werden durch Eingaben verändert) ...
        private float targetYaw, targetPitch, targetDistance;
        private Vector2 targetPan;

        // ... und die geglätteten Werte, mit denen die Kamera tatsächlich steht.
        private float yaw, pitch, distance;
        private Vector2 pan;

        private Vector3 lastMousePosition;
        private bool dragging;

        /// <summary>True, solange die Tastatur woanders gebraucht wird (z. B. im Suchfeld).</summary>
        public bool KeyboardBlocked { get; set; }

        /// <summary>True, solange die Maus über einem Menü ist. Ein laufendes Ziehen wird nicht unterbrochen.</summary>
        public bool MouseBlocked { get; set; }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            ResetView(instant: true);
        }

        private void OnValidate()
        {
            maxPitch = Mathf.Max(maxPitch, minPitch);
            maxDistance = Mathf.Max(maxDistance, minDistance);
            startPitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
            startDistance = Mathf.Clamp(startDistance, minDistance, maxDistance);
        }

        /// <summary>Zurück zur Startansicht. Mit instant = true ohne Übergang.</summary>
        public void ResetView(bool instant = false)
        {
            targetYaw = startYaw;
            targetPitch = startPitch;
            targetDistance = startDistance;
            targetPan = Vector2.zero;

            if (instant)
            {
                yaw = targetYaw;
                pitch = targetPitch;
                distance = targetDistance;
                pan = targetPan;
                ApplyTransform();
            }
        }

        /// <summary>Setzt die Kamera im Editor sofort auf die Startansicht (Rechtsklick auf die Komponente).</summary>
        [ContextMenu("Auf Startansicht setzen")]
        private void SnapToStartView()
        {
            ResetView(instant: true);
        }

        private void LateUpdate()
        {
            // Die Kamera läuft mit unskalierter Zeit und muss die Pause deshalb selbst beachten.
            if (GamePause.IsPaused)
            {
                // Mausposition weiter verfolgen, damit die Ansicht nach der Pause nicht springt.
                lastMousePosition = Input.mousePosition;
                return;
            }

            HandleInput();

            float t = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            yaw = Mathf.Lerp(yaw, targetYaw, t);
            pitch = Mathf.Lerp(pitch, targetPitch, t);
            distance = Mathf.Lerp(distance, targetDistance, t);
            pan = Vector2.Lerp(pan, targetPan, t);

            ApplyTransform();
        }

        private void HandleInput()
        {
            Vector3 mouse = Input.mousePosition;
            Vector3 mouseDelta = mouse - lastMousePosition;
            lastMousePosition = mouse;

            if (!KeyboardBlocked && Input.GetKeyDown(resetKey))
            {
                ResetView();
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
                dragging = !MouseBlocked;

            // Drehen / neigen
            if (dragging && Input.GetMouseButton(1) && !Input.GetMouseButtonDown(1))
            {
                targetYaw += mouseDelta.x * rotateSpeed;
                targetPitch -= mouseDelta.y * rotateSpeed;
            }

            // Zoomen
            float scroll = Input.mouseScrollDelta.y;
            if (!MouseBlocked && Mathf.Abs(scroll) > 0.01f)
                targetDistance *= Mathf.Pow(1f - zoomStep, scroll);

            // Verschieben mit der Maus: der Punkt unter dem Cursor bleibt ungefähr unter dem Cursor.
            if (dragging && Input.GetMouseButton(2) && !Input.GetMouseButtonDown(2) && cam != null)
            {
                float metersPerPixel = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                targetPan -= ScreenToPlane(new Vector2(mouseDelta.x, mouseDelta.y)) * metersPerPixel;
            }

            // Verschieben mit der Tastatur
            Vector2 keys = Vector2.zero;
            if (!KeyboardBlocked)
            {
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keys.y += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keys.y -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keys.x += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keys.x -= 1f;
            }
            if (keys != Vector2.zero)
                targetPan += ScreenToPlane(keys.normalized) * (keyboardPanSpeed * distance * Time.unscaledDeltaTime);

            ClampTargets();
        }

        /// <summary>Wandelt eine Richtung am Bildschirm (rechts/oben) in eine Richtung auf der Tischebene (X/Z) um.</summary>
        private Vector2 ScreenToPlane(Vector2 screenDirection)
        {
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = heading * Vector3.right;
            Vector3 forward = heading * Vector3.forward;
            Vector3 world = right * screenDirection.x + forward * screenDirection.y;
            return new Vector2(world.x, world.z);
        }

        private void ClampTargets()
        {
            targetYaw = Mathf.Clamp(targetYaw, startYaw - maxYawOffset, startYaw + maxYawOffset);
            targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            targetPan.x = Mathf.Clamp(targetPan.x, -panLimits.x, panLimits.x);
            targetPan.y = Mathf.Clamp(targetPan.y, -panLimits.y, panLimits.y);
        }

        private void ApplyTransform()
        {
            Vector3 focus = (focusTarget != null ? focusTarget.position : Vector3.zero)
                            + new Vector3(pan.x, 0f, pan.y);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }

        private void OnDrawGizmosSelected()
        {
            if (focusTarget == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(focusTarget.position, new Vector3(panLimits.x * 2f, 0.001f, panLimits.y * 2f));
        }
    }
}
