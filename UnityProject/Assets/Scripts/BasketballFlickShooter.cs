using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Translates a 2D mobile touch/mouse flick into an authentic 3D Catch-and-Shoot jumper with:
    /// - Jump-shot elevation (ball rises into your shooting pocket + apex release jump!)
    /// - 85ms rolling swipe window & Screen.dpi normalization
    /// - Real defensive contest physics: releasing quickly in rhythm (< 0.9s after catch) gives
    ///   crystal-clear shooter's touch, whereas hesitating while a defender closes out (>65% contest)
    ///   introduces realistic release pressure jitter or a live shot-block deflection!
    /// - Backspin torque ("shooter's touch" off the glass and iron)
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(LineRenderer))]
    public class BasketballFlickShooter : MonoBehaviour
    {
        [Header("Swipe Feel (Physical Inches / Second)")]
        [SerializeField] private float minSwipeInchesPerSec = 3.2f;
        [SerializeField] private float sweetSpotSwipeInchesPerSec = 14.5f;
        [SerializeField] private float maxSwipeInchesPerSec = 28.0f;
        [SerializeField] private float lateralAimSensitivity = 0.24f;
        [SerializeField] private float backspinTorque = 10.8f;

        public event Action OnShotReleased;
        public event Action<bool, bool, float, float> OnShotScored; // (isCleanSwish, usedBackboard, catchRhythmSec, contestAtRelease01)
        public event Action<bool> OnShotMissed;                     // (wasBlockedByDefender)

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
        private BasketballPlayDirector playDirector;

        private bool isInFlight = false;
        private bool hasScoredThisShot = false;
        private bool touchedRim = false;
        private bool touchedBackboard = false;
        private bool blockedByDefender = false;
        private float flightTimer = 0f;
        private Vector3 currentSpawnPos;

        private float releaseContestSnapshot = 0f;
        private float releaseRhythmSnapshot = 0f;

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
        public bool InputEnabled { get; set; } = false;
        public bool IsInFlight => isInFlight;

        public void Initialize(Camera cam, HoopAssembly hoop, ProceduralCourtAudio audioSource, BasketballPlayDirector director = null)
        {
            mainCam = cam;
            targetHoop = hoop;
            courtAudio = audioSource;
            playDirector = director;

            rb = GetComponent<Rigidbody>();
            rb.mass = 0.62f;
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
            PrepareHeldBallState();
            transform.position = currentSpawnPos;
        }

        public void PrepareHeldBallState()
        {
            isInFlight = false;
            isDragging = false;
            hasScoredThisShot = false;
            touchedRim = false;
            touchedBackboard = false;
            blockedByDefender = false;
            flightTimer = 0f;
            swipeSamples.Clear();

            rb.isKinematic = true;
            BallVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.rotation = Quaternion.identity;

            if (trajectoryLine != null)
                trajectoryLine.positionCount = 0;
        }

        private void Update()
        {
            if (isInFlight)
            {
                flightTimer += Time.deltaTime;

                bool fellBelowCourt = transform.position.y < 0.38f && flightTimer > 1.25f;
                bool timedOut = flightTimer > 3.4f;

                if (fellBelowCourt || timedOut)
                {
                    isInFlight = false;
                    if (!hasScoredThisShot)
                        OnShotMissed?.Invoke(blockedByDefender);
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

            // Realistic Jump-Shot Gather: ball rises smoothly from triple-threat pocket (1.25m)
            // up to overhead jump-shot release point (+0.52m) as you load your flick!
            Vector2 dragInches = (pos - dragStartScreenPos) / SafeDpi;
            float gatherLift = Mathf.Clamp01(dragInches.y / 1.4f) * 0.52f;
            transform.position = currentSpawnPos + Vector3.up * gatherLift;

            if (dragInches.y > 0.15f)
            {
                float previewPower = Mathf.Clamp(dragInches.y * 5.2f, minSwipeInchesPerSec, maxSwipeInchesPerSec);
                float previewSide = dragInches.x * 3.5f;
                Vector3 previewVel = ComputeLaunchVelocity(new Vector2(previewSide, previewPower), transform.position, applyContestPressure: false);
                DrawShortArcPreview(previewVel, transform.position);
            }
        }

        private void RecordSample(Vector2 screenPos, float timestamp)
        {
            swipeSamples.Add(new TouchSample { position = screenPos, time = timestamp });
            float cutoff = timestamp - 0.085f;
            swipeSamples.RemoveAll(s => s.time < cutoff);
        }

        private void EndDragAndRelease()
        {
            isDragging = false;
            trajectoryLine.positionCount = 0;

            if (swipeSamples.Count < 2)
            {
                transform.position = currentSpawnPos;
                swipeSamples.Clear();
                return;
            }

            TouchSample first = swipeSamples[0];
            TouchSample last = swipeSamples[swipeSamples.Count - 1];
            swipeSamples.Clear();

            float elapsed = Mathf.Max(0.008f, last.time - first.time);
            Vector2 deltaInches = (last.position - first.position) / SafeDpi;
            Vector2 velocityInches = deltaInches / elapsed;

            if (velocityInches.y <= 1.5f || velocityInches.magnitude < minSwipeInchesPerSec)
            {
                transform.position = currentSpawnPos;
                return;
            }

            if (velocityInches.magnitude > maxSwipeInchesPerSec)
                velocityInches = velocityInches.normalized * maxSwipeInchesPerSec;

            // Elevate to realistic jump-shot high release point (~2.15m above hardwood!)
            Vector3 jumpReleaseOrigin = currentSpawnPos + Vector3.up * 0.68f;
            transform.position = jumpReleaseOrigin;

            releaseContestSnapshot = playDirector != null ? playDirector.CurrentContestPercent : 0f;
            releaseRhythmSnapshot = playDirector != null ? playDirector.CatchRhythmTimer : 0.5f;

            Vector3 launchVelocity = ComputeLaunchVelocity(velocityInches, jumpReleaseOrigin, applyContestPressure: true);
            FireShot(launchVelocity);
        }

        private Vector3 ComputeLaunchVelocity(Vector2 swipeInchesPerSec, Vector3 releaseOrigin, bool applyContestPressure)
        {
            Vector3 hoopCenter = targetHoop != null ? targetHoop.RimCenterWorld : new Vector3(0f, 3.05f, -0.38f);

            Vector3 flatForward = Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up).normalized;
            Vector3 flatRight = mainCam.transform.right;

            float forwardDepth = Vector3.Dot(hoopCenter - releaseOrigin, flatForward);
            float horizontalDist = Mathf.Max(2.5f, forwardDepth);

            // High jump-shot entry arc (~48-52 deg entry angle into rim)
            float apexY = Mathf.Max(hoopCenter.y + 1.38f, releaseOrigin.y + 1.45f);
            float gravity = Mathf.Abs(Physics.gravity.y);

            float vyIdeal = Mathf.Sqrt(2f * gravity * (apexY - releaseOrigin.y));
            float tUp = vyIdeal / gravity;
            float tDown = Mathf.Sqrt(2f * Mathf.Max(0.2f, apexY - hoopCenter.y) / gravity);
            float idealFlightTime = tUp + tDown;
            float vzIdeal = horizontalDist / idealFlightTime;

            float powerRatio = swipeInchesPerSec.y / sweetSpotSwipeInchesPerSec;
            float tunedRatio = Mathf.Lerp(powerRatio, Mathf.Sqrt(Mathf.Max(0.1f, powerRatio)), 0.35f);
            float lateralSpeed = swipeInchesPerSec.x * lateralAimSensitivity;

            // REALISM: Defensive Closeout Pressure!
            // If you wait until a defender has a hand right in your face (> 60% contested),
            // shooting over an outstretched hand alters your release sightline slightly.
            if (applyContestPressure && releaseContestSnapshot > 0.60f)
            {
                float pressure = (releaseContestSnapshot - 0.60f) / 0.40f; // 0..1
                lateralSpeed += UnityEngine.Random.Range(-0.55f, 0.55f) * pressure;
                tunedRatio += UnityEngine.Random.Range(-0.06f, 0.07f) * pressure;
            }

            return (flatForward * (vzIdeal * tunedRatio))
                 + (Vector3.up * (vyIdeal * Mathf.Lerp(0.84f, 1.16f, (tunedRatio - 0.6f) / 0.8f)))
                 + (flatRight * lateralSpeed);
        }

        private void DrawShortArcPreview(Vector3 initialVel, Vector3 origin)
        {
            int points = 11;
            trajectoryLine.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i * 0.032f;
                Vector3 pt = origin + initialVel * t + 0.5f * Physics.gravity * (t * t);
                trajectoryLine.SetPosition(i, pt);
            }
        }

        private void FireShot(Vector3 launchVelocity)
        {
            isInFlight = true;
            InputEnabled = false;
            hasScoredThisShot = false;
            touchedRim = false;
            touchedBackboard = false;
            blockedByDefender = false;
            flightTimer = 0f;

            rb.isKinematic = false;
            BallVelocity = launchVelocity;

            Vector3 rightAxis = mainCam != null ? mainCam.transform.right : Vector3.right;
            rb.AddTorque(-rightAxis * backspinTorque, ForceMode.Impulse);

            playDirector?.NotifyUserShotReleased();
            OnShotReleased?.Invoke();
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
            else if (marker.Kind == SurfaceKind.Defender)
            {
                blockedByDefender = true;
                courtAudio?.PlayBoardHit(0.95f);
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

                OnShotScored?.Invoke(isCleanSwish, touchedBackboard, releaseRhythmSnapshot, releaseContestSnapshot);
            }
        }
    }
}
