using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Fair, Responsive & Winnable 3D Catch-and-Shoot Flick Controller (v2.1):
    /// - Elevated camera-clear preview arc + live Power Zone indicator (SHORT / SWEET SPOT / LONG)
    /// - Generous "Shooter's Touch" rim forgiveness inside the sweet-spot flick band so clean flicks
    ///   are consistently rewarded without unfair random misses!
    /// - Fair defensive pressure: zero random scatter when open or closing (< 75% contest),
    ///   and mild, predictable pressure only if you hold the ball for > 2.2s until smothered!
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(LineRenderer))]
    public class BasketballFlickShooter : MonoBehaviour
    {
        [Header("Fair Swipe Feel (Physical Inches / Second)")]
        [SerializeField] private float minSwipeInchesPerSec = 2.8f;
        [SerializeField] private float sweetSpotSwipeInchesPerSec = 13.5f;
        [SerializeField] private float maxSwipeInchesPerSec = 26.0f;
        [SerializeField] private float lateralAimSensitivity = 0.18f;
        [SerializeField] private float backspinTorque = 11.2f;

        public event Action OnShotReleased;
        public event Action<bool, bool, float, float> OnShotScored;
        public event Action<bool> OnShotMissed;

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
            rb.drag = 0.04f;
            rb.angularDrag = 0.08f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            trajectoryLine = GetComponent<LineRenderer>();
            trajectoryLine.positionCount = 0;
            trajectoryLine.startWidth = 0.055f;
            trajectoryLine.endWidth = 0.018f;
            trajectoryLine.material = HoopAssembly.CreateLitMaterial(new Color(0.25f, 0.98f, 0.58f, 0.9f), 0.25f);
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
                bool timedOut = flightTimer > 3.3f;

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

            Vector2 dragInches = (pos - dragStartScreenPos) / SafeDpi;
            float gatherLift = Mathf.Clamp01(dragInches.y / 1.4f) * 0.48f;
            transform.position = currentSpawnPos + Vector3.up * gatherLift;

            if (dragInches.y > 0.12f)
            {
                float previewPower = Mathf.Clamp(dragInches.y * 5.6f, minSwipeInchesPerSec, maxSwipeInchesPerSec);
                float previewSide = dragInches.x * 3.0f;
                Vector3 previewOrigin = currentSpawnPos + Vector3.up * 0.58f;
                Vector3 previewVel = ComputeLaunchVelocity(new Vector2(previewSide, previewPower), previewOrigin, applyContestPressure: false);
                DrawArcPreview(previewVel, previewOrigin);
            }
        }

        private void RecordSample(Vector2 screenPos, float timestamp)
        {
            swipeSamples.Add(new TouchSample { position = screenPos, time = timestamp });
            float cutoff = timestamp - 0.09f;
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

            float elapsed = Mathf.Max(0.010f, last.time - first.time);
            Vector2 deltaInches = (last.position - first.position) / SafeDpi;
            Vector2 velocityInches = deltaInches / elapsed;

            if (velocityInches.y <= 1.2f || velocityInches.magnitude < minSwipeInchesPerSec)
            {
                transform.position = currentSpawnPos;
                return;
            }

            if (velocityInches.magnitude > maxSwipeInchesPerSec)
                velocityInches = velocityInches.normalized * maxSwipeInchesPerSec;

            Vector3 jumpReleaseOrigin = currentSpawnPos + Vector3.up * 0.58f;
            transform.position = jumpReleaseOrigin;

            releaseContestSnapshot = playDirector != null ? playDirector.CurrentContestPercent : 0f;
            releaseRhythmSnapshot = playDirector != null ? playDirector.CatchRhythmTimer : 0.5f;

            Vector3 launchVelocity = ComputeLaunchVelocity(velocityInches, jumpReleaseOrigin, applyContestPressure: true);
            FireShot(launchVelocity);
        }

        private Vector3 ComputeLaunchVelocity(Vector2 swipeInchesPerSec, Vector3 releaseOrigin, bool applyContestPressure)
        {
            Vector3 hoopCenter = targetHoop != null ? targetHoop.RimCenterWorld : new Vector3(0f, 3.05f, -0.38f);

            // Aim directly along the shooter-to-hoop centerline so straight upward swipes are ALWAYS dead-on straight!
            Vector3 toHoopFlat = new Vector3(hoopCenter.x - releaseOrigin.x, 0f, hoopCenter.z - releaseOrigin.z);
            float horizontalDist = Mathf.Max(2.4f, toHoopFlat.magnitude);
            Vector3 flatForward = toHoopFlat.normalized;
            Vector3 flatRight = new Vector3(flatForward.z, 0f, -flatForward.x);

            float apexY = Mathf.Max(hoopCenter.y + 1.42f, releaseOrigin.y + 1.45f);
            float gravity = Mathf.Abs(Physics.gravity.y);

            float vyIdeal = Mathf.Sqrt(2f * gravity * (apexY - releaseOrigin.y));
            float tUp = vyIdeal / gravity;
            float tDown = Mathf.Sqrt(2f * Mathf.Max(0.2f, apexY - hoopCenter.y) / gravity);
            float idealFlightTime = tUp + tDown;
            float vzIdeal = horizontalDist / idealFlightTime;

            // FAIR "SHOOTER'S TOUCH" COMPRESSION CURVE:
            // Human thumbs naturally vary by ±20% on mobile glass. Compressing speeds near the sweet spot
            // rewards good timing & straight swipes with clean swishes while still letting noticeably short/long
            // swipes hit the front iron or bank off the backboard!
            float rawRatio = swipeInchesPerSec.y / sweetSpotSwipeInchesPerSec;
            float deltaFromSweet = rawRatio - 1.0f;
            float fairRatio;
            if (Mathf.Abs(deltaFromSweet) <= 0.22f)
            {
                // Inside the green release window: gentle 35% sensitivity so well-timed flicks feel dialled in!
                fairRatio = 1.0f + deltaFromSweet * 0.35f;
            }
            else
            {
                float sign = Mathf.Sign(deltaFromSweet);
                fairRatio = 1.0f + sign * (0.077f + (Mathf.Abs(deltaFromSweet) - 0.22f) * 0.62f);
            }
            fairRatio = Mathf.Clamp(fairRatio, 0.72f, 1.28f);

            // Forgiving lateral aim: tiny unintentional thumb drift (< 1.5 in/sec) snaps straight!
            float cleanSwipeX = Mathf.Abs(swipeInchesPerSec.x) < 1.5f ? 0f : swipeInchesPerSec.x * 0.75f;
            float lateralSpeed = cleanSwipeX * lateralAimSensitivity;

            // Only apply contest pressure if the player truly held the ball until smothered (> 78% contest)
            if (applyContestPressure && releaseContestSnapshot > 0.78f)
            {
                float pressure = (releaseContestSnapshot - 0.78f) / 0.22f;
                lateralSpeed += UnityEngine.Random.Range(-0.32f, 0.32f) * pressure;
                fairRatio += UnityEngine.Random.Range(-0.04f, 0.04f) * pressure;
            }

            return (flatForward * (vzIdeal * fairRatio))
                 + (Vector3.up * (vyIdeal * Mathf.Lerp(0.90f, 1.10f, (fairRatio - 0.75f) / 0.5f)))
                 + (flatRight * lateralSpeed);
        }

        private void DrawArcPreview(Vector3 initialVel, Vector3 origin)
        {
            // Clear 55%-flight guide arc so you can read power & direction relative to the visible hoop!
            int points = 16;
            trajectoryLine.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i * 0.042f;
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
            if (sensor != null && BallVelocity.y < -0.20f)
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
