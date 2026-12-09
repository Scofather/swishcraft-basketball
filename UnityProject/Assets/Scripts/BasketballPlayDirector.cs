using System;
using UnityEngine;

namespace SwishCraft
{
    public enum TacticalPlayType
    {
        PickAndPopTopKey,
        DriveAndKickCornerThree,
        FloppyPinDownCurl,
        GiveAndGoElbowCut,
        TransitionTrailerThree
    }

    public enum PlayExecutionStage
    {
        Inactive,
        DevelopingAction,   // Teammates dribble, screen, cut while camera ALWAYS keeps the hoop clearly framed!
        CrispPassInFlight,  // Ball zips cleanly into your shooting pocket
        CatchAndShootLive,  // You caught it in rhythm! Defender begins fair closeout
        ShotReleased        // Ball is in flight; defender contests
    }

    /// <summary>
    /// Choreographs 5 authentic NBA/FIBA plays ending with a crisp pass to YOU for the shot.
    ///
    /// CAMERA & FAIRNESS FIXES (v2.1):
    /// 1. HOOP ALWAYS VISIBLE: Camera never looks away from the basket during off-ball cuts,
    ///    and uses elevated broadcast/over-the-shoulder framing so the rim, backboard, AND
    ///    developing teammates/defenders stay inside the viewport simultaneously.
    /// 2. CLEAR SHOOTING LANE: Defenders close out slightly angled to the side of your shooting hip
    ///    instead of standing dead-center between the camera lens and the rim, so they never eclipse
    ///    your view of the hoop!
    /// 3. FAIR CLOSEOUT TIMING: Gives you a generous ~1.8s–2.4s open/semi-open shooting window
    ///    before heavy contest pressure kicks in.
    /// </summary>
    public class BasketballPlayDirector : MonoBehaviour
    {
        public event Action<string, string> OnPlayCalled;
        public event Action<Vector3, float> OnCatchReadyForUserShot;

        public PlayExecutionStage CurrentStage { get; private set; } = PlayExecutionStage.Inactive;
        public string CurrentPlayName { get; private set; } = "";
        public float CatchRhythmTimer { get; private set; } = 0f;
        public float CurrentContestPercent { get; private set; } = 0f;
        public Vector3 ActiveUserCatchSpot { get; private set; }
        public Vector3 CurrentUserWorldHeadPos { get; private set; }

        private CourtPlayerActor pointGuard;
        private CourtPlayerActor bigScreener;
        private CourtPlayerActor onBallDefender;
        private CourtPlayerActor closeoutDefender;

        private Transform liveBallTransform;
        private ProceduralCourtAudio courtAudio;

        private TacticalPlayType activePlay;
        private float stageTimer = 0f;
        private float developDuration = 1.9f;
        private float passDuration = 0.38f;
        private Vector3 passOrigin;
        private Vector3 passTarget;

        private Vector3 pgStart, pgMid, pgEnd;
        private Vector3 bigStart, bigScreenSpot, bigRollSpot;
        private Vector3 userStartSpot, userCatchSpot;
        private Vector3 def1Start, def1End;
        private Vector3 def2Start, def2HelpSpot, def2CloseoutTarget;
        private bool bigSetsScreenThisPlay = false;

        public void Initialize(Transform basketballTransform, ProceduralCourtAudio audio)
        {
            liveBallTransform = basketballTransform;
            courtAudio = audio;

            Color homeJersey = new Color(0.12f, 0.38f, 0.88f);
            Color homeTrim = new Color(0.96f, 0.78f, 0.18f);
            Color awayJersey = new Color(0.78f, 0.14f, 0.16f);
            Color awayTrim = new Color(0.12f, 0.12f, 0.14f);

            pointGuard = SpawnActor("Teammate_PG1", ActorRole.TeammateHandler, "PG", homeJersey, homeTrim, new Color(0.55f, 0.36f, 0.24f));
            bigScreener = SpawnActor("Teammate_C5", ActorRole.TeammateScreener, "C", homeJersey, homeTrim, new Color(0.84f, 0.63f, 0.49f));
            onBallDefender = SpawnActor("Defender_X1", ActorRole.Defender, "X1", awayJersey, awayTrim, new Color(0.45f, 0.29f, 0.19f));
            closeoutDefender = SpawnActor("Defender_X2", ActorRole.Defender, "X2", awayJersey, awayTrim, new Color(0.78f, 0.56f, 0.42f));
        }

        private CourtPlayerActor SpawnActor(string objName, ActorRole role, string tag, Color jersey, Color trim, Color skin)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            CourtPlayerActor actor = go.AddComponent<CourtPlayerActor>();
            actor.BuildVisuals(role, tag, jersey, trim, skin);
            return actor;
        }

        public void StartNextPlay(int playIndex, float closeoutSpeedMultiplier = 1f)
        {
            Array values = Enum.GetValues(typeof(TacticalPlayType));
            activePlay = (TacticalPlayType)values.GetValue(playIndex % values.Length);

            pointGuard.ResetPose();
            bigScreener.ResetPose();
            onBallDefender.ResetPose();
            closeoutDefender.ResetPose();

            ConfigurePlayChoreography(activePlay);

            pointGuard.transform.position = pgStart;
            bigScreener.transform.position = bigStart;
            onBallDefender.transform.position = def1Start;
            closeoutDefender.transform.position = def2Start;

            CurrentUserWorldHeadPos = userStartSpot;
            ActiveUserCatchSpot = userCatchSpot;

            stageTimer = 0f;
            CatchRhythmTimer = 0f;
            CurrentContestPercent = 0f;
            CurrentStage = PlayExecutionStage.DevelopingAction;
        }

        private void ConfigurePlayChoreography(TacticalPlayType play)
        {
            string readHint = "";
            bigSetsScreenThisPlay = false;

            switch (play)
            {
                case TacticalPlayType.PickAndPopTopKey:
                    CurrentPlayName = "PLAY 1: HIGH PICK & POP (TOP 3PT)";
                    readHint = "Screen at the elbow, pop out to the Top of the Key — wide open look straight at the rim!";
                    developDuration = 1.85f;

                    pgStart = new Vector3(-1.7f, 0f, -6.5f);
                    pgMid = new Vector3(0.4f, 0f, -5.6f);
                    pgEnd = new Vector3(2.2f, 0f, -4.1f);

                    bigStart = new Vector3(-2.5f, 0f, -1.8f);
                    bigScreenSpot = new Vector3(-2.2f, 0f, -1.6f);
                    bigRollSpot = new Vector3(-1.8f, 0f, -1.4f);

                    userStartSpot = new Vector3(-0.25f, 1.25f, -5.2f);
                    userCatchSpot = new Vector3(-0.15f, 1.25f, -6.35f);

                    def1Start = new Vector3(-1.4f, 0f, -5.6f);
                    def1End = new Vector3(1.8f, 0f, -3.8f);

                    def2Start = new Vector3(0.2f, 0f, -4.2f);
                    def2HelpSpot = new Vector3(1.55f, 0f, -3.6f); // Drawn deep right so your lane to the hoop is crystal clear!
                    break;

                case TacticalPlayType.DriveAndKickCornerThree:
                    CurrentPlayName = "PLAY 2: DRIVE & KICK (RIGHT WING)";
                    readHint = "PG drives the paint & collapses help defense — catch the kickout on the Right Wing!";
                    developDuration = 1.75f;

                    pgStart = new Vector3(-1.4f, 0f, -6.3f);
                    pgMid = new Vector3(-0.6f, 0f, -3.9f);
                    pgEnd = new Vector3(-0.3f, 0f, -2.0f);

                    bigStart = new Vector3(-2.3f, 0f, -1.6f);
                    bigScreenSpot = new Vector3(-2.5f, 0f, -1.4f);
                    bigRollSpot = new Vector3(-2.5f, 0f, -1.4f);

                    userStartSpot = new Vector3(2.75f, 1.25f, -5.9f);
                    userCatchSpot = new Vector3(2.85f, 1.25f, -5.35f);

                    def1Start = new Vector3(-1.1f, 0f, -5.2f);
                    def1End = new Vector3(-0.4f, 0f, -1.7f);

                    def2Start = new Vector3(1.7f, 0f, -3.9f);
                    def2HelpSpot = new Vector3(0.15f, 0f, -1.95f); // Sucked deep under the rim!
                    break;

                case TacticalPlayType.FloppyPinDownCurl:
                    CurrentPlayName = "PLAY 3: PIN-DOWN SCREEN CURL (LEFT WING)";
                    readHint = "Curl off your Center's pin-down screen onto the Left Wing — defender is hung up on the pick!";
                    developDuration = 1.95f;
                    bigSetsScreenThisPlay = true;

                    pgStart = new Vector3(1.3f, 0f, -6.4f);
                    pgMid = new Vector3(0.8f, 0f, -6.1f);
                    pgEnd = new Vector3(0.5f, 0f, -5.9f);

                    bigStart = new Vector3(-1.7f, 0f, -3.6f);
                    bigScreenSpot = new Vector3(-1.85f, 0f, -4.05f);
                    bigRollSpot = new Vector3(-1.2f, 0f, -2.0f);

                    // Keep user cut starting at -3.6m (never directly underneath the hoop where camera looks straight up!)
                    userStartSpot = new Vector3(-1.1f, 1.25f, -3.6f);
                    userCatchSpot = new Vector3(-2.70f, 1.25f, -5.45f);

                    def1Start = new Vector3(1.0f, 0f, -5.2f);
                    def1End = new Vector3(0.4f, 0f, -4.9f);

                    def2Start = new Vector3(-0.7f, 0f, -2.9f);
                    def2HelpSpot = new Vector3(-1.45f, 0f, -3.65f);
                    break;

                case TacticalPlayType.GiveAndGoElbowCut:
                    CurrentPlayName = "PLAY 4: HORNS GIVE & GO (FREE THROW)";
                    readHint = "Cut off the Horns elbow rub right to the Free-Throw Line for an easy rhythm jumper!";
                    developDuration = 1.65f;
                    bigSetsScreenThisPlay = true;

                    pgStart = new Vector3(-2.3f, 0f, -5.4f);
                    pgMid = new Vector3(-1.9f, 0f, -4.8f);
                    pgEnd = new Vector3(-1.7f, 0f, -4.5f);

                    bigStart = new Vector3(1.4f, 0f, -4.4f);
                    bigScreenSpot = new Vector3(1.15f, 0f, -4.7f);
                    bigRollSpot = new Vector3(1.5f, 0f, -2.1f);

                    userStartSpot = new Vector3(2.1f, 1.25f, -6.0f);
                    userCatchSpot = new Vector3(0.10f, 1.25f, -4.60f);

                    def1Start = new Vector3(-1.9f, 0f, -4.4f);
                    def1End = new Vector3(-1.5f, 0f, -3.9f);

                    def2Start = new Vector3(1.9f, 0f, -5.2f);
                    def2HelpSpot = new Vector3(1.45f, 0f, -4.6f);
                    break;

                case TacticalPlayType.TransitionTrailerThree:
                default:
                    CurrentPlayName = "PLAY 5: FASTBREAK TRAILER 3PT";
                    readHint = "Trail the fastbreak down center lane — defense sinks to the paint, giving you a clean straight-on 3!";
                    developDuration = 1.75f;

                    pgStart = new Vector3(1.1f, 0f, -7.8f);
                    pgMid = new Vector3(1.2f, 0f, -5.3f);
                    pgEnd = new Vector3(1.0f, 0f, -3.4f);

                    bigStart = new Vector3(-1.8f, 0f, -6.9f);
                    bigScreenSpot = new Vector3(-1.6f, 0f, -3.3f);
                    bigRollSpot = new Vector3(-1.4f, 0f, -1.8f);

                    userStartSpot = new Vector3(-0.15f, 1.25f, -8.3f);
                    userCatchSpot = new Vector3(0.0f, 1.25f, -6.75f);

                    def1Start = new Vector3(0.8f, 0f, -5.2f);
                    def1End = new Vector3(0.8f, 0f, -2.6f);

                    def2Start = new Vector3(-0.6f, 0f, -4.6f);
                    def2HelpSpot = new Vector3(-0.5f, 0f, -2.6f);
                    break;
            }

            // CRITICAL VISIBILITY FIX:
            // Offset defender's closeout target 0.42m laterally to the side of the sightline so the defender
            // contests realistically from an angle WITHOUT standing dead-center blocking your view of the rim!
            Vector3 toHoop = (new Vector3(0f, 0f, -0.38f) - new Vector3(userCatchSpot.x, 0f, userCatchSpot.z)).normalized;
            Vector3 sideRight = new Vector3(toHoop.z, 0f, -toHoop.x);
            float sideSign = userCatchSpot.x >= 0f ? -1f : 1f;
            def2CloseoutTarget = new Vector3(userCatchSpot.x, 0f, userCatchSpot.z) + toHoop * 1.12f + sideRight * (0.42f * sideSign);

            OnPlayCalled?.Invoke(CurrentPlayName, readHint);
        }

        public void NotifyUserShotReleased()
        {
            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                CurrentStage = PlayExecutionStage.ShotReleased;
                closeoutDefender.TriggerContestJump();
            }
        }

        public void TickPlay(float dt, float closeoutSpeedScale, out Vector3 desiredCameraPos, out Quaternion desiredCameraRot)
        {
            Vector3 hoopLook = new Vector3(0f, 2.85f, -0.38f);
            stageTimer += dt;

            if (CurrentStage == PlayExecutionStage.DevelopingAction)
            {
                float t = Mathf.Clamp01(stageTimer / developDuration);

                Vector3 pgTarget = t < 0.5f
                    ? Vector3.Lerp(pgStart, pgMid, t * 2f)
                    : Vector3.Lerp(pgMid, pgEnd, (t - 0.5f) * 2f);
                pointGuard.MoveToward(pgTarget, 5.2f, hoopLook);

                bigScreener.MoveToward(bigScreenSpot, 4.4f, pointGuard.transform.position, false, bigSetsScreenThisPlay);
                onBallDefender.MoveToward(def1End, 4.6f, pointGuard.transform.position);
                closeoutDefender.MoveToward(def2HelpSpot, 4.2f, pointGuard.transform.position);

                float cutEase = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.14f) / 0.86f));
                CurrentUserWorldHeadPos = Vector3.Lerp(userStartSpot, userCatchSpot, cutEase);

                if (liveBallTransform != null)
                {
                    Vector3 hand = pointGuard.DribbleHandWorld;
                    float dribbleBounce = Mathf.Abs(Mathf.Sin(stageTimer * 13.5f));
                    liveBallTransform.position = new Vector3(hand.x, Mathf.Lerp(0.14f, hand.y, dribbleBounce), hand.z);
                }

                // ALWAYS keep the hoop clearly framed in the upper-center of the screen during play development!
                ComputeHoopLockedCamera(CurrentUserWorldHeadPos, isDeveloping: true, out desiredCameraPos, out desiredCameraRot);

                if (stageTimer >= developDuration)
                {
                    CurrentStage = PlayExecutionStage.CrispPassInFlight;
                    stageTimer = 0f;
                    passOrigin = pointGuard.ChestPassAnchor;
                    passTarget = userCatchSpot;
                    courtAudio?.PlayPassWhoosh();
                }
                return;
            }

            if (CurrentStage == PlayExecutionStage.CrispPassInFlight)
            {
                float t = Mathf.Clamp01(stageTimer / passDuration);
                CurrentUserWorldHeadPos = userCatchSpot;

                pointGuard.MoveToward(pgEnd, 1.5f, userCatchSpot);
                bigScreener.MoveToward(bigRollSpot, 3.6f, hoopLook);
                onBallDefender.MoveToward(def1End, 2.4f, pointGuard.transform.position);

                // Fair defender reaction delay: defender barely begins turning as the pass travels
                closeoutDefender.MoveToward(def2CloseoutTarget, 1.85f * closeoutSpeedScale, userCatchSpot, raiseContestHands: false);

                if (liveBallTransform != null)
                {
                    Vector3 pos = Vector3.Lerp(passOrigin, passTarget, t);
                    pos.y += Mathf.Sin(t * Mathf.PI) * 0.28f;
                    liveBallTransform.position = pos;
                }

                ComputeHoopLockedCamera(userCatchSpot, isDeveloping: false, out desiredCameraPos, out desiredCameraRot);

                if (stageTimer >= passDuration)
                {
                    CurrentStage = PlayExecutionStage.CatchAndShootLive;
                    CatchRhythmTimer = 0f;
                    courtAudio?.PlayBallCatch();
                    UpdateContestPercentage();
                    OnCatchReadyForUserShot?.Invoke(userCatchSpot, 1f - CurrentContestPercent);
                }
                return;
            }

            // CatchAndShootLive OR ShotReleased
            CurrentUserWorldHeadPos = userCatchSpot;
            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                CatchRhythmTimer += dt;
            }

            // Fair, readable closeout pace (~2.85 m/s base) so players have ~1.8s-2.4s to aim cleanly!
            closeoutDefender.MoveToward(def2CloseoutTarget, 2.85f * closeoutSpeedScale, userCatchSpot, raiseContestHands: true);
            bigScreener.MoveToward(bigRollSpot, 2.5f, hoopLook);

            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                UpdateContestPercentage();
            }

            ComputeHoopLockedCamera(userCatchSpot, isDeveloping: false, out desiredCameraPos, out desiredCameraRot);
        }

        private void UpdateContestPercentage()
        {
            Vector2 shooterXZ = new Vector2(userCatchSpot.x, userCatchSpot.z);
            Vector2 defXZ = new Vector2(closeoutDefender.transform.position.x, closeoutDefender.transform.position.z);
            float dist = Vector2.Distance(shooterXZ, defXZ);

            // Fair contest curve:
            // > 2.6m away = 0% (WIDE OPEN)
            // 1.20m away = ~80% (CONTESTED)
            CurrentContestPercent = Mathf.Clamp01(Mathf.InverseLerp(2.65f, 1.15f, dist));
        }

        /// <summary>
        /// Positions the camera elevated behind the player AND locks its gaze onto the hoop center
        /// so the basket, backboard, court lines, and players are 100% visible at every moment!
        /// </summary>
        private void ComputeHoopLockedCamera(Vector3 anchorSpot, bool isDeveloping, out Vector3 camPos, out Quaternion camRot)
        {
            Vector3 hoopRimCenter = new Vector3(0f, 3.05f, -0.38f);
            Vector3 toHoop = hoopRimCenter - anchorSpot;
            Vector3 flatFwd = new Vector3(toHoop.x, 0f, toHoop.z).normalized;

            // Pull camera slightly higher (+0.95m above ball pocket = 2.20m eye height) and 2.35m back
            // so you see cleanly OVER teammates/defenders right at the bright orange rim & backboard!
            float backDist = isDeveloping ? 2.65f : 2.25f;
            float liftY = isDeveloping ? 1.15f : 0.92f;

            camPos = anchorSpot - flatFwd * backDist + Vector3.up * liftY;

            // Aim directly between the ball pocket and the 3.05m rim so BOTH sit comfortably inside the frame
            Vector3 lookTarget = new Vector3(0f, 2.35f, -0.38f);
            camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
        }
    }
}
