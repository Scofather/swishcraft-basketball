using UnityEngine;
using UnityEngine.UI;

namespace SwishCraft
{
    /// <summary>
    /// Full Pro Playbook & Arcade Time-Attack Game Manager:
    /// - Runs 5 live NBA/FIBA basketball plays with animated 3D teammates, screens, dribble drives,
    ///   collapsed help defense, crisp passes into your shooting pocket, and closing defenders!
    /// - Live Defensive Contest Meter (WIDE OPEN -> CLOSING -> CONTESTED -> SMOTHERED!)
    /// - Catch-and-Shoot Rhythm Bonus (+1 bonus multiplier for quick <0.95s releases!)
    /// - Realistic Arena Hardwood Court (3-point line, free-throw key, center circle, sidelines)
    /// </summary>
    public class SwishCraftGameManager : MonoBehaviour
    {
        [Header("Game Rules")]
        [SerializeField] private float roundDurationSeconds = 75f;
        [SerializeField] private float cleanSwishTimeBonus = 2.5f;
        [SerializeField] private int opponentTargetScore = 24; // Fair, achievable 4th-Quarter Comeback Target to WIN!

        private Camera courtCamera;
        private HoopAssembly hoop;
        private BasketballFlickShooter shooter;
        private BasketballPlayDirector playDirector;
        private ProceduralCourtAudio courtAudio;

        private Vector3 targetCamPos;
        private Quaternion targetCamRot;

        // Game State
        private int score = 0;
        private int bestScore = 0;
        private int streak = 0;
        private int totalMakes = 0;
        private int playCounter = 0;
        private float timeRemaining = 75f;
        private bool roundActive = false;
        private bool hasAnnouncedLead = false;
        private bool waitingForNextPlayDelay = false;
        private float nextPlayDelayTimer = 0f;

        // HUD Elements
        private Text scoreText;
        private Text timerText;
        private Text streakText;
        private Text playBannerText;
        private Text playHintText;
        private Text contestMeterText;
        private Text calloutText;
        private float calloutAlpha = 0f;
        private GameObject gameOverPanel;
        private Text finalSummaryText;

        private const string BestScorePrefKey = "SwishCraft_Playbook_BestScore";

        private void Start()
        {
            Application.targetFrameRate = 120;
            bestScore = PlayerPrefs.GetInt(BestScorePrefKey, 0);

            SetupPhysicsMaterials(out PhysicMaterial ballMat, out PhysicMaterial rimMat, out PhysicMaterial boardMat, out PhysicMaterial floorMat);
            SetupLightingAndCamera();
            BuildCourtEnvironment(floorMat);
            BuildHoopBallAndPlayDirector(ballMat, rimMat, boardMat);
            BuildArcadeUI();

            StartNewArcadeRound();
        }

        private void SetupPhysicsMaterials(
            out PhysicMaterial ballMat,
            out PhysicMaterial rimMat,
            out PhysicMaterial boardMat,
            out PhysicMaterial floorMat)
        {
            ballMat = new PhysicMaterial("Basketball_Phys")
            {
                bounciness = 0.76f,
                dynamicFriction = 0.55f,
                staticFriction = 0.55f,
                bounceCombine = PhysicMaterialCombine.Average
            };

            rimMat = new PhysicMaterial("SteelRim_Phys")
            {
                bounciness = 0.61f,
                dynamicFriction = 0.30f,
                staticFriction = 0.30f,
                bounceCombine = PhysicMaterialCombine.Average
            };

            boardMat = new PhysicMaterial("PlexiglassBoard_Phys")
            {
                bounciness = 0.50f,
                dynamicFriction = 0.48f,
                staticFriction = 0.48f,
                bounceCombine = PhysicMaterialCombine.Average
            };

            floorMat = new PhysicMaterial("Hardwood_Phys")
            {
                bounciness = 0.72f,
                dynamicFriction = 0.6f,
                staticFriction = 0.6f,
                bounceCombine = PhysicMaterialCombine.Average
            };
        }

        private void SetupLightingAndCamera()
        {
            courtCamera = Camera.main;
            if (courtCamera == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                courtCamera = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }

            courtCamera.clearFlags = CameraClearFlags.SolidColor;
            courtCamera.backgroundColor = new Color(0.06f, 0.08f, 0.13f);
            courtCamera.fieldOfView = 58f;

            if (FindObjectOfType<Light>() == null)
            {
                GameObject sun = new GameObject("ArenaStadiumLights");
                Light light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1.0f, 0.96f, 0.89f);
                light.intensity = 1.28f;
                light.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(52f, -22f, 0f);
            }

            GameObject audioObj = new GameObject("ProceduralCourtAudio");
            audioObj.transform.SetParent(transform, false);
            audioObj.AddComponent<AudioSource>();
            courtAudio = audioObj.AddComponent<ProceduralCourtAudio>();
        }

        private void BuildCourtEnvironment(PhysicMaterial floorMat)
        {
            GameObject courtRoot = new GameObject("ArenaHardwoodCourt");
            courtRoot.transform.SetParent(transform, false);

            Material mapleLight = HoopAssembly.CreateLitMaterial(new Color(0.80f, 0.58f, 0.36f), 0.70f);
            Material mapleDark = HoopAssembly.CreateLitMaterial(new Color(0.73f, 0.51f, 0.30f), 0.68f);
            Material apronMat = HoopAssembly.CreateLitMaterial(new Color(0.11f, 0.22f, 0.46f), 0.50f);
            Material paintKeyMat = HoopAssembly.CreateLitMaterial(new Color(0.13f, 0.33f, 0.68f), 0.58f);
            Material lineMat = HoopAssembly.CreateLitMaterial(new Color(0.96f, 0.96f, 0.96f), 0.35f);

            // Outer Arena Apron
            GameObject apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "OutOfBoundsApron";
            apron.transform.SetParent(courtRoot.transform, false);
            apron.transform.position = new Vector3(0f, -0.11f, -6.0f);
            apron.transform.localScale = new Vector3(19f, 0.2f, 18f);
            apron.GetComponent<Renderer>().sharedMaterial = apronMat;
            apron.GetComponent<Collider>().sharedMaterial = floorMat;

            // Regulation 15m Half-Court Maple Hardwood with Alternating Parquet Plank Lanes
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "HardwoodMain";
            floor.transform.SetParent(courtRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.095f, -6.2f);
            floor.transform.localScale = new Vector3(15.2f, 0.2f, 14.2f);
            floor.GetComponent<Renderer>().sharedMaterial = mapleLight;
            Destroy(floor.GetComponent<Collider>());

            for (int i = -6; i <= 6; i += 2)
            {
                CreateCourtStripe(courtRoot.transform, new Vector3(i * 1.1f, 0.006f, -6.2f), new Vector3(1.05f, 0.002f, 14.1f), mapleDark);
            }

            // Painted Key ("The Paint")
            CreateCourtStripe(courtRoot.transform, new Vector3(0f, 0.009f, -2.5f), new Vector3(4.8f, 0.003f, 5.2f), paintKeyMat);

            // White Court Boundary & Key Lines
            CreateCourtStripe(courtRoot.transform, new Vector3(0f, 0.012f, -5.1f), new Vector3(4.8f, 0.004f, 0.06f), lineMat);
            CreateCourtStripe(courtRoot.transform, new Vector3(-2.4f, 0.012f, -2.5f), new Vector3(0.06f, 0.004f, 5.2f), lineMat);
            CreateCourtStripe(courtRoot.transform, new Vector3(2.4f, 0.012f, -2.5f), new Vector3(0.06f, 0.004f, 5.2f), lineMat);
            CreateCourtStripe(courtRoot.transform, new Vector3(0f, 0.012f, 0.45f), new Vector3(15.2f, 0.004f, 0.07f), lineMat);

            // 3-Point Arc (Segmented White Line at 6.45m radius around rim center z = -0.38)
            int arcSegs = 28;
            float r3pt = 6.45f;
            for (int i = 0; i < arcSegs; i++)
            {
                float a1 = Mathf.Lerp(-Mathf.PI * 0.86f, -Mathf.PI * 0.14f, i / (float)arcSegs);
                float a2 = Mathf.Lerp(-Mathf.PI * 0.86f, -Mathf.PI * 0.14f, (i + 1) / (float)arcSegs);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r3pt, 0.013f, -0.38f + Mathf.Sin(a1) * r3pt);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * r3pt, 0.013f, -0.38f + Mathf.Sin(a2) * r3pt);

                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.transform.SetParent(courtRoot.transform, false);
                seg.transform.position = (p1 + p2) * 0.5f;
                seg.transform.rotation = Quaternion.LookRotation((p2 - p1).normalized, Vector3.up);
                seg.transform.localScale = new Vector3(0.06f, 0.004f, Vector3.Distance(p1, p2) * 1.05f);
                seg.GetComponent<Renderer>().sharedMaterial = lineMat;
                Destroy(seg.GetComponent<Collider>());
            }
        }

        private void CreateCourtStripe(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.transform.SetParent(parent, false);
            stripe.transform.position = pos;
            stripe.transform.localScale = scale;
            stripe.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(stripe.GetComponent<Collider>());
        }

        private void BuildHoopBallAndPlayDirector(PhysicMaterial ballPhysMat, PhysicMaterial rimMat, PhysicMaterial boardMat)
        {
            GameObject hoopObj = new GameObject("BasketballHoop");
            hoopObj.transform.SetParent(transform, false);
            hoopObj.transform.position = Vector3.zero;
            hoop = hoopObj.AddComponent<HoopAssembly>();
            hoop.BuildHoop(rimMat, boardMat);

            // Basketball with Seam Stripes
            GameObject ballObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballObj.name = "Basketball";
            ballObj.transform.SetParent(transform, false);
            ballObj.transform.localScale = Vector3.one * 0.24f;
            ballObj.GetComponent<Renderer>().sharedMaterial =
                HoopAssembly.CreateLitMaterial(new Color(0.88f, 0.39f, 0.09f), 0.42f);
            ballObj.GetComponent<SphereCollider>().sharedMaterial = ballPhysMat;

            // Add visual dark leather seam ring around the ball so you can see real backspin in 3D!
            Material seamMat = HoopAssembly.CreateLitMaterial(new Color(0.12f, 0.08f, 0.06f), 0.2f);
            for (int r = 0; r < 2; r++)
            {
                GameObject seam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                seam.transform.SetParent(ballObj.transform, false);
                seam.transform.localRotation = r == 0 ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
                seam.transform.localScale = new Vector3(1.015f, 0.025f, 1.015f);
                seam.GetComponent<Renderer>().sharedMaterial = seamMat;
                Destroy(seam.GetComponent<Collider>());
            }

            ballObj.AddComponent<Rigidbody>();
            ballObj.AddComponent<LineRenderer>();

            // Tactical Play Director (Teammates + Defenders + 5 Live Basketball Plays!)
            GameObject directorObj = new GameObject("BasketballPlayDirector");
            directorObj.transform.SetParent(transform, false);
            playDirector = directorObj.AddComponent<BasketballPlayDirector>();
            playDirector.Initialize(ballObj.transform, courtAudio);
            playDirector.OnPlayCalled += HandlePlayCalled;
            playDirector.OnCatchReadyForUserShot += HandleCatchReadyForUserShot;

            shooter = ballObj.AddComponent<BasketballFlickShooter>();
            shooter.Initialize(courtCamera, hoop, courtAudio, playDirector);
            shooter.OnShotScored += HandleShotScored;
            shooter.OnShotMissed += HandleShotMissed;
        }

        private void BuildArcadeUI()
        {
            GameObject canvasObj = new GameObject("ProPlaybookHUD_Canvas");
            canvasObj.transform.SetParent(transform, false);
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont == null) builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            scoreText = CreateHudText(canvasObj.transform, builtinFont, "SCORE: 0", 44, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(420f, 110f), Color.white);

            timerText = CreateHudText(canvasObj.transform, builtinFont, "75.0s", 52, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(300f, 110f), new Color(1f, 0.86f, 0.32f));

            streakText = CreateHudText(canvasObj.transform, builtinFont, "x1", 42, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -42f), new Vector2(380f, 110f), new Color(0.45f, 0.92f, 1f));

            // Playbook Coach Call Banner
            playBannerText = CreateHudText(canvasObj.transform, builtinFont, "PLAY 1: HIGH PICK & POP", 34, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -155f), new Vector2(960f, 55f), new Color(0.45f, 0.90f, 1f));

            playHintText = CreateHudText(canvasObj.transform, builtinFont, "", 27, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(980f, 75f), new Color(0.88f, 0.92f, 0.98f, 0.90f));

            // Live Shot Contest Meter at Bottom
            contestMeterText = CreateHudText(canvasObj.transform, builtinFont, "PLAY DEVELOPING • WATCH FOR THE PASS...", 32, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 55f), new Vector2(980f, 85f), new Color(0.85f, 0.90f, 1f));

            calloutText = CreateHudText(canvasObj.transform, builtinFont, "", 58, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(980f, 160f), new Color(0.3f, 1f, 0.55f, 0f));

            // Game Over Modal
            gameOverPanel = new GameObject("GameOverPanel");
            gameOverPanel.transform.SetParent(canvasObj.transform, false);
            Image bg = gameOverPanel.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.11f, 0.92f);
            RectTransform bgRect = gameOverPanel.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            finalSummaryText = CreateHudText(gameOverPanel.transform, builtinFont, "", 50, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(900f, 440f), Color.white);

            GameObject btnObj = new GameObject("PlayAgainButton");
            btnObj.transform.SetParent(gameOverPanel.transform, false);
            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = new Color(0.95f, 0.42f, 0.12f);
            Button btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(StartNewArcadeRound);

            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.32f);
            btnRect.anchorMax = new Vector2(0.5f, 0.32f);
            btnRect.sizeDelta = new Vector2(480f, 125f);

            CreateHudText(btnObj.transform, builtinFont, "RUN IT BACK", 44, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 110f), Color.white);

            gameOverPanel.SetActive(false);
        }

        private Text CreateHudText(
            Transform parent, Font font, string content, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject obj = new GameObject("HUD_Text");
            obj.transform.SetParent(parent, false);
            Text txt = obj.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = align;
            txt.color = color;

            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(2f, -2f);

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return txt;
        }

        public void StartNewArcadeRound()
        {
            score = 0;
            streak = 0;
            totalMakes = 0;
            playCounter = 0;
            timeRemaining = roundDurationSeconds;
            roundActive = true;
            hasAnnouncedLead = false;
            waitingForNextPlayDelay = false;

            if (gameOverPanel != null)
                gameOverPanel.SetActive(false);

            hoop.ConfigureDifficulty(0, 0);
            RefreshHud();
            LaunchNextOffensivePlay(instantCam: true);
        }

        private void LaunchNextOffensivePlay(bool instantCam = false)
        {
            shooter.InputEnabled = false;
            shooter.PrepareHeldBallState();

            // Fair closeout scaling capped at 1.30x so late-game defenders stay competitive without becoming unfair!
            float defCloseoutSpeed = Mathf.Clamp(1.0f + streak * 0.05f + totalMakes * 0.015f, 1.0f, 1.30f);
            playDirector.StartNextPlay(playCounter, defCloseoutSpeed);
            playCounter++;

            if (instantCam && courtCamera != null)
            {
                playDirector.TickPlay(0.001f, defCloseoutSpeed, out targetCamPos, out targetCamRot);
                courtCamera.transform.position = targetCamPos;
                courtCamera.transform.rotation = targetCamRot;
            }
        }

        private void HandlePlayCalled(string playTitle, string tacticalHint)
        {
            if (playBannerText != null) playBannerText.text = playTitle;
            if (playHintText != null) playHintText.text = tacticalHint;
            if (contestMeterText != null)
            {
                contestMeterText.text = "PLAY DEVELOPING • HOOP LOCKED IN VIEW...";
                contestMeterText.color = new Color(0.75f, 0.85f, 1f);
            }
        }

        private void HandleCatchReadyForUserShot(Vector3 catchSpot, float openness01)
        {
            shooter.PlaceAtSpot(catchSpot);
            shooter.InputEnabled = true;
            ShowCallout("CATCH & SHOOT!", new Color(0.32f, 1f, 0.62f));
        }

        private void HandleShotScored(bool isCleanSwish, bool usedBackboard, float catchRhythmSec, float contest01)
        {
            if (!roundActive) return;

            streak++;
            totalMakes++;

            bool quickRhythmRelease = catchRhythmSec <= 1.25f; // Fair 1.25s rhythm window!
            int multiplier = Mathf.Clamp(1 + (streak / 2) + (quickRhythmRelease ? 1 : 0), 1, 6);
            int basePoints = isCleanSwish ? 3 : 2;
            int earned = basePoints * multiplier;
            score += earned;

            if (score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt(BestScorePrefKey, bestScore);
            }

            string rhythmTag = quickRhythmRelease ? " • RHYTHM!" : "";
            string contestTag = contest01 > 0.55f ? " (CONTESTED!)" : "";

            if (!hasAnnouncedLead && score >= opponentTargetScore)
            {
                hasAnnouncedLead = true;
                if (isCleanSwish) timeRemaining += cleanSwishTimeBonus;
                ShowCallout($"YOU TOOK THE LEAD! ({score}-{opponentTargetScore - 1})", new Color(0.25f, 1f, 0.58f));
            }
            else if (isCleanSwish)
            {
                timeRemaining += cleanSwishTimeBonus;
                ShowCallout($"SPLASH! +{earned}{rhythmTag} (+{cleanSwishTimeBonus:0.0}s)", new Color(0.25f, 1f, 0.58f));
            }
            else if (usedBackboard)
            {
                ShowCallout($"BANK IS OPEN! +{earned}{contestTag}", new Color(0.45f, 0.88f, 1f));
            }
            else
            {
                ShowCallout($"SHOOTER'S ROLL! +{earned}{rhythmTag}", new Color(1f, 0.84f, 0.32f));
            }

            RefreshHud();
            waitingForNextPlayDelay = true;
            nextPlayDelayTimer = 0.85f;
        }

        private void HandleShotMissed(bool wasBlocked)
        {
            if (!roundActive) return;

            if (wasBlocked)
                ShowCallout("REJECTED! RELEASE BEFORE SMOTHERED!", new Color(1f, 0.32f, 0.32f));
            else if (streak >= 2)
                ShowCallout("RIMMED OUT • STREAK RESET", new Color(1f, 0.45f, 0.38f));

            streak = 0;
            RefreshHud();
            LaunchNextOffensivePlay(instantCam: false);
        }

        private void ShowCallout(string msg, Color col)
        {
            if (calloutText == null) return;
            calloutText.text = msg;
            calloutText.color = new Color(col.r, col.g, col.b, 1f);
            calloutAlpha = 1.45f;
        }

        private void RefreshHud()
        {
            int mult = Mathf.Clamp(1 + (streak / 2), 1, 5);
            if (scoreText != null)
            {
                string status = score >= opponentTargetScore ? "<color=#48ff91>LEADING!</color>" : $"TARGET TO WIN: {opponentTargetScore}";
                scoreText.text = $"YOU: {score}  <size=28>({status})</size>\n<size=24>BEST: {bestScore}</size>";
            }

            if (streakText != null)
            {
                string fireTag = streak >= 3 ? "ON FIRE " : "";
                streakText.text = $"{fireTag}x{mult}\n<size=25>STREAK: {streak}</size>";
                streakText.color = streak >= 3 ? new Color(1f, 0.48f, 0.16f) : new Color(0.45f, 0.92f, 1f);
            }
        }

        private void Update()
        {
            if (calloutAlpha > 0f && calloutText != null)
            {
                calloutAlpha -= Time.deltaTime;
                Color c = calloutText.color;
                c.a = Mathf.Clamp01(calloutAlpha);
                calloutText.color = c;
            }

            if (!roundActive) return;

            float closeoutScale = Mathf.Clamp(1.0f + streak * 0.05f + totalMakes * 0.015f, 1.0f, 1.30f);
            playDirector.TickPlay(Time.deltaTime, closeoutScale, out targetCamPos, out targetCamRot);

            if (courtCamera != null)
            {
                courtCamera.transform.position = Vector3.Lerp(courtCamera.transform.position, targetCamPos, Time.deltaTime * 7.5f);
                courtCamera.transform.rotation = Quaternion.Slerp(courtCamera.transform.rotation, targetCamRot, Time.deltaTime * 7.5f);
            }

            UpdateLiveContestHud();

            if (waitingForNextPlayDelay)
            {
                nextPlayDelayTimer -= Time.deltaTime;
                if (nextPlayDelayTimer <= 0f)
                {
                    waitingForNextPlayDelay = false;
                    LaunchNextOffensivePlay(instantCam: false);
                }
            }

            timeRemaining -= Time.deltaTime;
            if (timeRemaining <= 0f)
            {
                timeRemaining = 0f;
                EndArcadeRound();
            }

            if (timerText != null)
            {
                timerText.text = $"{timeRemaining:0.0}s";
                timerText.color = timeRemaining <= 10f
                    ? new Color(1f, 0.35f, 0.32f)
                    : new Color(1f, 0.86f, 0.32f);
            }
        }

        private void UpdateLiveContestHud()
        {
            if (contestMeterText == null) return;

            if (playDirector.CurrentStage == PlayExecutionStage.DevelopingAction)
            {
                contestMeterText.text = "PLAY DEVELOPING • WATCH FOR YOUR PASS...";
                contestMeterText.color = new Color(0.75f, 0.85f, 1f);
            }
            else if (playDirector.CurrentStage == PlayExecutionStage.CrispPassInFlight)
            {
                contestMeterText.text = "PASS INCOMING! FLICK TOWARD THE HOOP!";
                contestMeterText.color = new Color(1f, 0.90f, 0.35f);
            }
            else if (playDirector.CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                int pct = Mathf.RoundToInt(playDirector.CurrentContestPercent * 100f);
                if (pct < 25)
                {
                    contestMeterText.text = $"WIDE OPEN ({pct}% CONTEST) • SWIPE UP TO SHOOT!";
                    contestMeterText.color = new Color(0.28f, 1f, 0.58f);
                }
                else if (pct < 65)
                {
                    contestMeterText.text = $"DEFENDER CLOSING ({pct}% CONTEST) • GOOD LOOK!";
                    contestMeterText.color = new Color(1f, 0.84f, 0.28f);
                }
                else
                {
                    contestMeterText.text = $"HEAVILY CONTESTED ({pct}%) • RELEASE QUICK!";
                    contestMeterText.color = new Color(1f, 0.36f, 0.34f);
                }
            }
        }

        private void EndArcadeRound()
        {
            roundActive = false;
            shooter.InputEnabled = false;
            courtAudio?.PlayBuzzer();

            bool wonGame = score >= opponentTargetScore;
            string banner = wonGame
                ? "<color=#48ff91>VICTORY! CLUTCH WIN!</color>"
                : "<color=#ff7b72>CLOSE GAME • RUN IT BACK!</color>";

            if (gameOverPanel != null)
            {
                finalSummaryText.text =
                    $"{banner}\n\n" +
                    $"HOME (YOU): {score}  |  AWAY: {opponentTargetScore - 1}\n" +
                    $"CAREER HIGH: {bestScore}\n" +
                    $"BASKETS MADE: {totalMakes}";
                gameOverPanel.SetActive(true);
            }
        }
    }
}
