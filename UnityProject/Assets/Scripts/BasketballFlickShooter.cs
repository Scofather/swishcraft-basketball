using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Translates a 2D mobile touch/mouse flick into an authentic 3D ballistic arc with:
    /// - 80ms rolling swipe window (ignores aiming pause before flicking)
    /// - Screen.dpi normalization (identical thumb feel on phones, tablets, and desktop)
    /// - Distance-aware ballistic calibration (so intuitive flick speeds naturally reach the hoop
    ///   even as court shooting spots move from free-throw range out to deep 3-point range)
    /// - Backspin torque ("shooter's touch" off the glass and iron)
    /// - Live subtle aim-preview dots while dragging
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(LineRenderer))]
    public class BasketballFlickShooter : MonoBehaviour
    {
        [Header("Swipe Feel (Physical Inches / Second)")]
        [SerializeField] private float minSwipeInchesPerSec = 3.2f;
        [SerializeField] private float sweetSpotSwipeInchesPerSec = 14.5f; // The ideal "pure swish" flick speed
        [SerializeField] private float maxSwipeInchesPerSec = 28.0f;
        [SerializeField] private float lateralAimSensitivity = 0.24f;
        [SerializeField] private float backspinTorque = 10.5f;

        public event Action<bool, bool> OnShotScored; // (isCleanSwish, usedBackboard)
        public event Action OnShotMissed;

        private struct TouchSample
        {
            public Vector2 position;
            public float time;
        }

        private readonly List<TouchSample> swipeSamples = new List<TouchSample>();
        private Vector2 dragStartScreenPos;
        private bool isDragging = false;

        private Rigidbody rb;
        private LineRenderer trajectoryLine;
        private Camera mainCam;
        private HoopAssembly targetHoop;
        private ProceduralCourtAudio courtAudio;

        private bool isInFlight = false;
        private bool hasScoredThisShot = false;
        private bool touchedRim = false;
        private bool touchedBackboard = false;
        private float flightTimer = 0f;
        private Vector3 currentSpawnPos;

        // Cross-version velocity helper (works cleanly in Unity 2021, 2022 LTS, and Unity 6!)
        private Vector3 BallVelocity
        {
            get
            {
#if UNITY_6000_0_OR_NEWER
                return rb.linearVelocity;
#else
                return rb.velocity;
#endif
            }
            set
            {
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = value;
#else
                rb.velocity = value;
#endif
            }
        }

        private float SafeDpi => Screen.dpi > 0f ? Screen.dpi : 160f;
        public bool InputEnabled { get; set; } = true;

        public void Initialize(Camera cam, HoopAssembly hoop, ProceduralCourtAudio audioSource)
        {
            mainCam = cam;
            targetHoop = hoop;
            courtAudio = audioSource;

            rb = GetComponent<Rigidbody>();
            rb.mass = 0.62f; // Official NBA basketball mass (620 grams)
            rb.drag = 0.05f;
            rb.angularDrag = 0.08f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            trajectoryLine = GetComponent<LineRenderer>();
            trajectoryLine.positionCount = 0;
            trajectoryLine.startWidth = 0.045f;
            trajectoryLine.endWidth = 0.015f;
            trajectoryLine.material = HoopAssembly.CreateLitMaterial(new Color(1f, 0.85f, 0.35f, 0.8f), 0.2f);
        }

        public void PlaceAtSpot(Vector3 worldPos)
        {
            currentSpawnPos = worldPos;
            ResetToCurrentSpot();
        }

        public void ResetToCurrentSpot()
        {
            isInFlight = false;
            isDragging = false;
            hasScoredThisShot = false;
            touchedRim = false;
            touchedBackboard = false;
            flightTimer = 0f;
            swipeSamples.Clear();

            rb.isKinematic = true;
            BallVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            transform.position = currentSpawnPos;
            transform.rotation = Quaternion.identity;

            if (trajectoryLine != null)
                trajectoryLine.positionCount = 0;
        }

        private void Update()
        {
            if (isInFlight)
            {
                flightTimer += Time.deltaTime;

                // Automatic ball return after scoring, hitting the court floor low, or timing out
                bool fellBelowCourt = transform.position.y < 0.35f && flightTimer > 1.35f;
                bool timedOut = flightTimer > 3.6f;

                if (fellBelowCourt || timedOut)
                {
                    if (!hasScoredThisShot)
                        OnShotMissed?.Invoke();

                    ResetToCurrentSpot();
                }
                return;
            }

            if (!InputEnabled) return;

            HandleTouchAndMouseInput();
        }

        private void HandleTouchAndMouseInput()
        {
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    BeginDrag(t.position, Time.unscaledTime);
                }
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    ContinueDrag(t.position, Time.unscaledTime);
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    EndDragAndRelease();
                }
            }
            else
            {
                if (Input.GetMouseButtonDown(0))
                {
                    BeginDrag(Input.mousePosition, Time.unscaledTime);
                }
                else if (Input.GetMouseButton(0) && isDragging)
                {
                    ContinueDrag(Input.mousePosition, Time.unscaledTime);
                }
                else if (Input.GetMouseButtonUp(0) && isDragging)
                {
                    EndDragAndRelease();
                }
            }
        }

        private void BeginDrag(Vector2 pos, float timestamp)
        {
            isDragging = true;
            dragStartScreenPos = pos;
            swipeSamples.Clear();
            RecordSample(pos, timestamp);
        }

        private void ContinueDrag(Vector2 pos, float timestamp)
        {
            RecordSample(pos, timestamp);

            // Subtle visual feedback: move ball slightly with finger & preview initial launch arc
            Vector2 dragInches = (pos - dragStartScreenPos) / SafeDpi;
            if (dragInches.y > 0.15f)
            {
                float previewPower = Mathf.Clamp(dragInches.y * 5.2f, minSwipeInchesPerSec, maxSwipeInchesPerSec);
                float previewSide = dragInches.x * 3.5f;
                Vector3 previewVel = ComputeLaunchVelocity(new Vector2(previewSide, previewPower));
                DrawShortArcPreview(previewVel);
            }
        }

        private void RecordSample(Vector2 screenPos, float timestamp)
        {
            swipeSamples.Add(new TouchSample { position = screenPos, time = timestamp });
            float cutoff = timestamp - 0.085f; // 85ms rolling release window
            swipeSamples.RemoveAll(s => s.time < cutoff);
        }

        private void EndDragAndRelease()
        {
            isDragging = false;
            trajectoryLine.positionCount = 0;

            if (swipeSamples.Count < 2)
            {
                swipeSamples.Clear();
                return;
            }

            TouchSample first = swipeSamples[0];
            TouchSample last = swipeSamples[swipeSamples.Count - 1];
            swipeSamples.Clear();

            float elapsed = Mathf.Max(0.008f, last.time - first.time);
            Vector2 deltaInches = (last.position - first.position) / SafeDpi;
            Vector2 velocityInches = deltaInches / elapsed;

            // Require an upward flick above minimum speed
            if (velocityInches.y <= 1.5f || velocityInches.magnitude < minSwipeInchesPerSec)
                return;

            if (velocityInches.magnitude > maxSwipeInchesPerSec)
                velocityInches = velocityInches.normalized * maxSwipeInchesPerSec;

            Vector3 launchVelocity = ComputeLaunchVelocity(velocityInches);
            FireShot(launchVelocity);
        }

        /// <summary>
        /// Computes an authentic high-arc basketball launch velocity vector.
        /// WHY BALLISTIC CALIBRATION MATTERS:
        /// As the player shifts between near free-throws and deep corner 3-pointers,
        /// scaling around the "sweet spot" flick speed makes distance changes intuitive:
        /// deep shots still require a firmer, cleaner flick, without becoming impossible on small screens.
        /// </summary>
        private Vector3 ComputeLaunchVelocity(Vector2 swipeInchesPerSec)
        {
            Vector3 start = currentSpawnPos;
            Vector3 hoopCenter = targetHoop != null ? targetHoop.RimCenterWorld : new Vector3(0f, 3.05f, 0f);

            // Base court forward direction (from shooter toward baseline plane, NOT auto-aiming at moving hoop X!)
            Vector3 flatForward = Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up).normalized;
            Vector3 flatRight = mainCam.transform.right;

            float horizontalDist = Vector3.Distance(
                new Vector3(start.x, 0f, start.z),
                new Vector3(start.x + flatForward.x * Vector3.Dot(hoopCenter - start, flatForward), 0f,
                            start.z + flatForward.z * Vector3.Dot(hoopCenter - start, flatForward))
            );
            horizontalDist = Mathf.Max(2.5f, horizontalDist);

            // High basketball arc apex (~1.35m above the 3.05m rim for that crisp downward swish entry angle)
            float apexY = Mathf.Max(hoopCenter.y + 1.35f, start.y + 1.8f);
            float gravity = Mathf.Abs(Physics.gravity.y);

            float vyIdeal = Mathf.Sqrt(2f * gravity * (apexY - start.y));
            float tUp = vyIdeal / gravity;
            float tDown = Mathf.Sqrt(2f * Mathf.Max(0.2f, apexY - hoopCenter.y) / gravity);
            float idealFlightTime = tUp + tDown;
            float vzIdeal = horizontalDist / idealFlightTime;

            // Map player's upward flick speed relative to the sweet-spot speed (1.0 = exact depth, <1 = short, >1 = long/bank)
            float powerRatio = swipeInchesPerSec.y / sweetSpotSwipeInchesPerSec;
            // Gentle curve so micro-variations reward touch without punishing human thumbs unfairly
            float tunedRatio = Mathf.Lerp(powerRatio, Mathf.Sqrt(Mathf.Max(0.1f, powerRatio)), 0.35f);

            float lateralSpeed = swipeInchesPerSec.x * lateralAimSensitivity;

            return (flatForward * (vzIdeal * tunedRatio))
                 + (Vector3.up * (vyIdeal * Mathf.Lerp(0.82f, 1.18f, (tunedRatio - 0.6f) / 0.8f)))
                 + (flatRight * lateralSpeed);
        }

        private void DrawShortArcPreview(Vector3 initialVel)
        {
            // Shows only the first ~35% of the arc so aiming feels responsive without giving away a cheat-line!
            int points = 12;
            trajectoryLine.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i * 0.032f;
                Vector3 pt = currentSpawnPos + initialVel * t + 0.5f * Physics.gravity * (t * t);
                trajectoryLine.SetPosition(i, pt);
            }
        }

        private void FireShot(Vector3 launchVelocity)
        {
            isInFlight = true;
            hasScoredThisShot = false;
            touchedRim = false;
            touchedBackboard = false;
            flightTimer = 0f;

            rb.isKinematic = false;
            BallVelocity = launchVelocity;

            // Authentic shooter's backspin around camera's horizontal right axis
            Vector3 rightAxis = mainCam != null ? mainCam.transform.right : Vector3.right;
            rb.AddTorque(-rightAxis * backspinTorque, ForceMode.Impulse);
        }

        private void OnCollisionEnter(Collision collision)
        {
            SurfaceMarker marker = collision.gameObject.GetComponent<SurfaceMarker>();
            if (marker == null) return;

            float impactStrength = collision.relativeVelocity.magnitude / 8f;

            if (marker.Kind == SurfaceKind.Rim)
            {
                touchedRim = true;
                courtAudio?.PlayRimHit(impactStrength);
            }
            else if (marker.Kind == SurfaceKind.Backboard)
            {
                touchedBackboard = true;
                courtAudio?.PlayBoardHit(impactStrength);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasScoredThisShot) return;

            NetTriggerSensor sensor = other.GetComponent<NetTriggerSensor>();
            if (sensor != null && BallVelocity.y < -0.25f)
            {
                hasScoredThisShot = true;
                bool isCleanSwish = !touchedRim && !touchedBackboard;
                bool pureBankSwish = !touchedRim && touchedBackboard;

                courtAudio?.PlaySwish();
                sensor.OwnerHoop?.TriggerNetSwishRipple(isCleanSwish || pureBankSwish);

                OnShotScored?.Invoke(isCleanSwish, touchedBackboard);
            }
        }
    }
}
