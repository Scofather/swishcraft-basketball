using UnityEngine;
using UnityEngine.UI;

namespace SwishCraft
{
    /// <summary>
    /// Full Arcade Time-Attack Game Loop & Procedural 3D Court Builder:
    /// - 60-Second Shot Clock (+2.0s Time Bonus on Clean Swishes!)
    /// - Streak Multiplier (x1 -> x2 -> x3 -> x4 "ON FIRE" Mode)
    /// - Dynamic Court Repositioning (Free Throw, Left Wing, Top of Key, Right Corner, Deep 3-Pointer)
    /// - Moving Hoop progression as your streak & total makes climb
    /// - Responsive Mobile/Desktop Canvas UI + Persistent High Score (PlayerPrefs)
    /// </summary>
    public class SwishCraftGameManager : MonoBehaviour
    {
        [Header("Arcade Time-Attack Rules")]
        [SerializeField] private float roundDurationSeconds = 60f;
        [SerializeField] private float cleanSwishTimeBonus = 2.0f;

        private Camera courtCamera;
        private HoopAssembly hoop;
        private BasketballFlickShooter shooter;
        private ProceduralCourtAudio courtAudio;

        // Shooting spots around the hoop (Hoop backboard sits at z = 0, rim at z = -0.38)
        private readonly Vector3[] courtSpots = new Vector3[]
        {
            new Vector3(0.0f,  1.25f, -4.60f), // Free-Throw Line
            new Vector3(-2.1f, 1.25f, -5.20f), // Left Elbow
            new Vector3(2.1f,  1.25f, -5.20f), // Right Elbow
            new Vector3(0.0f,  1.25f, -6.50f), // Top of the Arc
            new Vector3(-3.3f, 1.25f, -5.80f), // Left Wing 3-Pt
            new Vector3(3.3f,  1.25f, -5.80f), // Right Wing 3-Pt
            new Vector3(0.0f,  1.25f, -7.40f)  // Deep Logo Three!
        };

        private readonly string[] spotNames = new string[]
        {
            "FREE THROW",
            "LEFT ELBOW",
            "RIGHT ELBOW",
            "TOP OF THE KEY",
            "LEFT WING 3PT",
            "RIGHT WING 3PT",
            "DEEP LOGO 3PT"
        };

        private int currentSpotIndex = 0;
        private Vector3 targetCamPos;
        private Quaternion targetCamRot;

        // Arcade State
        private int score = 0;
        private int bestScore = 0;
        private int streak = 0;
        private int totalMakes = 0;
        private float timeRemaining = 60f;
        private bool roundActive = false;

        // UI Elements
        private Text scoreText;
        private Text timerText;
        private Text streakText;
        private Text spotBadgeText;
        private Text calloutText;
        private float calloutAlpha = 0f;
        private GameObject gameOverPanel;
        private Text finalSummaryText;

        private const string BestScorePrefKey = "SwishCraft_BestScore";

        private void Start()
        {
            Application.targetFrameRate = 120; // Smooth 60/120Hz mobile display support
            bestScore = PlayerPrefs.GetInt(BestScorePrefKey, 0);

            SetupPhysicsMaterials(out PhysicMaterial ballMat, out PhysicMaterial rimMat, out PhysicMaterial boardMat, out PhysicMaterial floorMat);
            SetupLightingAndCamera();
            BuildCourtEnvironment(floorMat);
            BuildHoopAndBall(ballMat, rimMat, boardMat);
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
                bounciness = 0.62f,
                dynamicFriction = 0.30f,
                staticFriction = 0.30f,
                bounceCombine = PhysicMaterialCombine.Average
            };

            boardMat = new PhysicMaterial("PlexiglassBoard_Phys")
            {
                bounciness = 0.52f,
                dynamicFriction = 0.45f,
                staticFriction = 0.45f,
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
            courtCamera.backgroundColor = new Color(0.08f, 0.11f, 0.18f); // Arena night sky
            courtCamera.fieldOfView = 56f;

            if (FindObjectOfType<Light>() == null)
            {
                GameObject sun = new GameObject("ArenaKeyLight");
                Light light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1.0f, 0.96f, 0.90f);
                light.intensity = 1.25f;
                light.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48f, -25f, 0f);
            }

            GameObject audioObj = new GameObject("ProceduralCourtAudio");
            audioObj.transform.SetParent(transform, false);
            audioObj.AddComponent<AudioSource>();
            courtAudio = audioObj.AddComponent<ProceduralCourtAudio>();
        }

        private void BuildCourtEnvironment(PhysicMaterial floorMat)
        {
            GameObject courtRoot = new GameObject("HardwoodCourt");
            courtRoot.transform.SetParent(transform, false);

            Material mapleWood = HoopAssembly.CreateLitMaterial(new Color(0.78f, 0.56f, 0.34f), 0.65f);
            Material paintKeyMat = HoopAssembly.CreateLitMaterial(new Color(0.14f, 0.32f, 0.64f), 0.55f);
            Material lineMat = HoopAssembly.CreateLitMaterial(new Color(0.95f, 0.95f, 0.95f), 0.3f);

            // Main Hardwood Floor
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "CourtFloor";
            floor.transform.SetParent(courtRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.1f, -5.0f);
            floor.transform.localScale = new Vector3(16f, 0.2f, 16f);
            floor.GetComponent<Renderer>().sharedMaterial = mapleWood;
            floor.GetComponent<Collider>().sharedMaterial = floorMat;

            // Painted Key ("The Paint")
            GameObject paintKey = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paintKey.name = "PaintedKey";
            paintKey.transform.SetParent(courtRoot.transform, false);
            paintKey.transform.position = new Vector3(0f, 0.003f, -2.4f);
            paintKey.transform.localScale = new Vector3(3.6f, 0.01f, 4.8f);
            paintKey.GetComponent<Renderer>().sharedMaterial = paintKeyMat;
            Destroy(paintKey.GetComponent<Collider>());

            // Free-Throw Line & Baseline Markings
            CreateCourtStripe(courtRoot.transform, new Vector3(0f, 0.006f, -4.8f), new Vector3(3.6f, 0.01f, 0.06f), lineMat);
            CreateCourtStripe(courtRoot.transform, new Vector3(-1.8f, 0.006f, -2.4f), new Vector3(0.06f, 0.01f, 4.8f), lineMat);
            CreateCourtStripe(courtRoot.transform, new Vector3(1.8f, 0.006f, -2.4f), new Vector3(0.06f, 0.01f, 4.8f), lineMat);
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

        private void BuildHoopAndBall(PhysicMaterial ballPhysMat, PhysicMaterial rimMat, PhysicMaterial boardMat)
        {
            // Hoop Assembly at z = 0
            GameObject hoopObj = new GameObject("BasketballHoop");
            hoopObj.transform.SetParent(transform, false);
            hoopObj.transform.position = Vector3.zero;
            hoop = hoopObj.AddComponent<HoopAssembly>();
            hoop.BuildHoop(rimMat, boardMat);

            // Basketball Sphere (Official 24cm diameter -> 0.12m radius)
            GameObject ballObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballObj.name = "Basketball";
            ballObj.transform.SetParent(transform, false);
            ballObj.transform.localScale = Vector3.one * 0.24f;
            ballObj.GetComponent<Renderer>().sharedMaterial =
                HoopAssembly.CreateLitMaterial(new Color(0.92f, 0.42f, 0.10f), 0.45f);
            ballObj.GetComponent<SphereCollider>().sharedMaterial = ballPhysMat;

            ballObj.AddComponent<Rigidbody>();
            ballObj.AddComponent<LineRenderer>();

            shooter = ballObj.AddComponent<BasketballFlickShooter>();
            shooter.Initialize(courtCamera, hoop, courtAudio);
            shooter.OnShotScored += HandleShotScored;
            shooter.OnShotMissed += HandleShotMissed;
        }

        private void BuildArcadeUI()
        {
            GameObject canvasObj = new GameObject("ArcadeHUD_Canvas");
            canvasObj.transform.SetParent(transform, false);
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // Ensure an EventSystem exists so Play Again button taps register
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont == null) builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Top HUD Bar
            scoreText = CreateHudText(canvasObj.transform, builtinFont, "SCORE: 0", 46, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(45f, -45f), new Vector2(460f, 110f), Color.white);

            timerText = CreateHudText(canvasObj.transform, builtinFont, "60.0s", 54, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(320f, 110f), new Color(1f, 0.86f, 0.32f));

            streakText = CreateHudText(canvasObj.transform, builtinFont, "STREAK x1", 42, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-45f, -48f), new Vector2(420f, 110f), new Color(0.45f, 0.92f, 1f));

            spotBadgeText = CreateHudText(canvasObj.transform, builtinFont, "FREE THROW • FLICK UP TO SHOOT", 32, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 55f), new Vector2(900f, 80f), new Color(0.85f, 0.90f, 1f, 0.85f));

            calloutText = CreateHudText(canvasObj.transform, builtinFont, "", 62, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(950f, 160f), new Color(0.3f, 1f, 0.55f, 0f));

            // Game Over Modal Overlay
            gameOverPanel = new GameObject("GameOverPanel");
            gameOverPanel.transform.SetParent(canvasObj.transform, false);
            Image bg = gameOverPanel.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.12f, 0.90f);
            RectTransform bgRect = gameOverPanel.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            finalSummaryText = CreateHudText(gameOverPanel.transform, builtinFont, "", 52, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(900f, 420f), Color.white);

            // Play Again Button
            GameObject btnObj = new GameObject("PlayAgainButton");
            btnObj.transform.SetParent(gameOverPanel.transform, false);
            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = new Color(0.95f, 0.42f, 0.12f);
            Button btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(StartNewArcadeRound);

            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.34f);
            btnRect.anchorMax = new Vector2(0.5f, 0.34f);
            btnRect.sizeDelta = new Vector2(460f, 125f);

            CreateHudText(btnObj.transform, builtinFont, "PLAY AGAIN", 46, TextAnchor.MiddleCenter,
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
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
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
            currentSpotIndex = 0;
            timeRemaining = roundDurationSeconds;
            roundActive = true;

            if (gameOverPanel != null)
                gameOverPanel.SetActive(false);

            shooter.InputEnabled = true;
            hoop.ConfigureDifficulty(0, 0);
            MovePlayerToSpot(0, instantCamera: true);
            RefreshHud();
            ShowCallout("FLICK UP TO SHOOT!", new Color(1f, 0.88f, 0.35f));
        }

        private void MovePlayerToSpot(int spotIdx, bool instantCamera = false)
        {
            currentSpotIndex = spotIdx % courtSpots.Length;
            Vector3 ballSpot = courtSpots[currentSpotIndex];
            shooter.PlaceAtSpot(ballSpot);

            // Position camera comfortably behind and slightly above the basketball looking at the rim
            Vector3 toHoop = (new Vector3(0f, 2.75f, -0.38f) - ballSpot).normalized;
            Vector3 flatForward = new Vector3(toHoop.x, 0f, toHoop.z).normalized;

            targetCamPos = ballSpot - flatForward * 1.85f + Vector3.up * 0.58f;
            targetCamRot = Quaternion.LookRotation((new Vector3(0f, 2.55f, -0.38f) - targetCamPos).normalized, Vector3.up);

            if (instantCamera)
            {
                courtCamera.transform.position = targetCamPos;
                courtCamera.transform.rotation = targetCamRot;
            }

            if (spotBadgeText != null)
                spotBadgeText.text = $"{spotNames[currentSpotIndex]} • FLICK UP TO SHOOT";
        }

        private void HandleShotScored(bool isCleanSwish, bool usedBackboard)
        {
            if (!roundActive) return;

            streak++;
            totalMakes++;

            int multiplier = Mathf.Clamp(1 + (streak / 2), 1, 5);
            int basePoints = isCleanSwish ? 3 : 2;
            int earned = basePoints * multiplier;
            score += earned;

            if (score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt(BestScorePrefKey, bestScore);
            }

            if (isCleanSwish)
            {
                timeRemaining += cleanSwishTimeBonus;
                ShowCallout($"CLEAN SWISH! +{earned} (+{cleanSwishTimeBonus:0}s)", new Color(0.28f, 1f, 0.58f));
            }
            else if (usedBackboard)
            {
                ShowCallout($"OFF THE GLASS! +{earned}", new Color(0.45f, 0.88f, 1f));
            }
            else
            {
                ShowCallout($"RATTLED IN! +{earned}", new Color(1f, 0.84f, 0.32f));
            }

            // Advance court position & ramp up moving-hoop challenge!
            hoop.ConfigureDifficulty(streak, totalMakes);
            int nextSpot = (totalMakes < 2) ? 0 : UnityEngine.Random.Range(0, courtSpots.Length);
            MovePlayerToSpot(nextSpot);
            RefreshHud();
        }

        private void HandleShotMissed()
        {
            if (!roundActive) return;

            if (streak >= 2)
                ShowCallout("STREAK LOST!", new Color(1f, 0.42f, 0.38f));

            streak = 0;
            hoop.ConfigureDifficulty(streak, totalMakes);
            RefreshHud();
        }

        private void ShowCallout(string msg, Color col)
        {
            if (calloutText == null) return;
            calloutText.text = msg;
            calloutText.color = new Color(col.r, col.g, col.b, 1f);
            calloutAlpha = 1.35f;
        }

        private void RefreshHud()
        {
            int mult = Mathf.Clamp(1 + (streak / 2), 1, 5);
            if (scoreText != null)
                scoreText.text = $"SCORE: {score}\n<size=28>BEST: {bestScore}</size>";

            if (streakText != null)
            {
                string fireTag = streak >= 4 ? "ON FIRE! " : "";
                streakText.text = $"{fireTag}x{mult}\n<size=26>STREAK: {streak}</size>";
                streakText.color = streak >= 4 ? new Color(1f, 0.48f, 0.16f) : new Color(0.45f, 0.92f, 1f);
            }
        }

        private void Update()
        {
            // Smooth camera glide when shifting between court positions
            if (courtCamera != null)
            {
                courtCamera.transform.position = Vector3.Lerp(courtCamera.transform.position, targetCamPos, Time.deltaTime * 5.5f);
                courtCamera.transform.rotation = Quaternion.Slerp(courtCamera.transform.rotation, targetCamRot, Time.deltaTime * 5.5f);
            }

            // Fade floating callout banner
            if (calloutAlpha > 0f && calloutText != null)
            {
                calloutAlpha -= Time.deltaTime;
                Color c = calloutText.color;
                c.a = Mathf.Clamp01(calloutAlpha);
                calloutText.color = c;
            }

            if (!roundActive) return;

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

        private void EndArcadeRound()
        {
            roundActive = false;
            shooter.InputEnabled = false;
            courtAudio?.PlayBuzzer();

            if (gameOverPanel != null)
            {
                finalSummaryText.text =
                    $"BUZZER! TIME'S UP\n\n" +
                    $"FINAL SCORE: {score}\n" +
                    $"HIGH SCORE: {bestScore}\n" +
                    $"SHOTS MADE: {totalMakes}";
                gameOverPanel.SetActive(true);
            }
        }
    }
}
