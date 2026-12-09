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
        DevelopingAction,   // Teammates dribble, screen, cut while camera tracks the court action
        CrispPassInFlight,  // Ball zips through the air into your hands as camera swings behind you
        CatchAndShootLive,  // You caught it in rhythm! Defender is closing out — flick to release!
        ShotReleased        // Ball is in the air; defender jumps to contest if late
    }

    /// <summary>
    /// Choreographs 5 authentic NBA/FIBA half-court & transition offensive plays ending with
    /// a crisp pass to YOU for the Catch-and-Shoot release before the closing defender contests!
    ///
    /// WHY THIS MAKES SHOOTING FEEL LIKE REAL BASKETBALL:
    /// In real basketball, open shots don't happen in an empty gym—they are created by spacing,
    /// screens ("picks"), dribble penetration drawing help defense, and releasing in rhythm ("Catch & Shoot")
    /// before a rotating defender gets a hand in your face.
    /// </summary>
    public class BasketballPlayDirector : MonoBehaviour
    {
        public event Action<string, string> OnPlayCalled;               // (playTitle, tacticalReadHint)
        public event Action<Vector3, float> OnCatchReadyForUserShot;    // (catchSpot, initialOpenness01)

        public PlayExecutionStage CurrentStage { get; private set; } = PlayExecutionStage.Inactive;
        public string CurrentPlayName { get; private set; } = "";
        public float CatchRhythmTimer { get; private set; } = 0f;

        /// <summary>
        /// Real-time Contest Meter (0.0 = Wide Open, 1.0 = Smothered / Hand in Face!).
        /// Computed from the closing defender's actual 3D proximity to the shooter.
        /// </summary>
        public float CurrentContestPercent { get; private set; } = 0f;
        public Vector3 ActiveUserCatchSpot { get; private set; }

        private CourtPlayerActor pointGuard;     // Teammate #1 (Ball Handler / Passer)
        private CourtPlayerActor bigScreener;    // Teammate #2 (Screener / Roller)
        private CourtPlayerActor onBallDefender; // Defender X1 (Guards PG / Helps)
        private CourtPlayerActor closeoutDefender; // Defender X2 (Chases / Closes out on YOU!)

        private Transform liveBallTransform;
        private ProceduralCourtAudio courtAudio;

        private TacticalPlayType activePlay;
        private float stageTimer = 0f;
        private float developDuration = 2.0f;
        private float passDuration = 0.42f;
        private Vector3 passOrigin;
        private Vector3 passTarget;

        // Keyframe waypoints for the active play
        private Vector3 pgStart, pgMid, pgEnd;
        private Vector3 bigStart, bigScreenSpot, bigRollSpot;
        private Vector3 userStartSpot, userCatchSpot;
        private Vector3 def1Start, def1End;
        private Vector3 def2Start, def2HelpSpot, def2CloseoutTarget;
        private bool bigSetsScreenThisPlay = false;

        public Vector3 CurrentUserWorldHeadPos { get; private set; }

        public void Initialize(Transform basketballTransform, ProceduralCourtAudio audio)
        {
            liveBallTransform = basketballTransform;
            courtAudio = audio;

            Color homeJersey = new Color(0.12f, 0.38f, 0.88f); // Royal Blue Home Offense
            Color homeTrim = new Color(0.96f, 0.78f, 0.18f);   // Gold Trim
            Color awayJersey = new Color(0.78f, 0.14f, 0.16f); // Crimson Away Defense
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
                    CurrentPlayName = "PLAY 1: HIGH PICK & POP (3PT)";
                    readHint = "Set the high screen at the elbow, pop out to the Top of the Key, Catch & Shoot!";
                    developDuration = 2.15f;
                    bigSetsScreenThisPlay = false;

                    // PG dribbles right off YOUR high screen; both defenders blitz the PG, leaving you popping open!
                    pgStart = new Vector3(-1.8f, 0f, -6.9f);
                    pgMid = new Vector3(0.4f, 0f, -6.0f);
                    pgEnd = new Vector3(2.3f, 0f, -4.4f);

                    bigStart = new Vector3(-2.6f, 0f, -1.8f);
                    bigScreenSpot = new Vector3(-2.2f, 0f, -1.6f);
                    bigRollSpot = new Vector3(-1.8f, 0f, -1.4f);

                    userStartSpot = new Vector3(-0.3f, 1.25f, -5.4f); // Setting the pick first!
                    userCatchSpot = new Vector3(-0.2f, 1.25f, -6.65f); // Popping back behind the 3PT arc!

                    def1Start = new Vector3(-1.5f, 0f, -5.8f);
                    def1End = new Vector3(1.8f, 0f, -4.1f);

                    def2Start = new Vector3(-0.2f, 0f, -4.5f);
                    def2HelpSpot = new Vector3(1.2f, 0f, -4.2f); // Hedges hard onto driving PG
                    break;

                case TacticalPlayType.DriveAndKickCornerThree:
                    CurrentPlayName = "PLAY 2: DRIVE & KICK WING 3PT";
                    readHint = "PG drives the lane & collapses your defender — spot up on the Right Wing for the kickout!";
                    developDuration = 1.95f;

                    pgStart = new Vector3(-1.6f, 0f, -6.6f);
                    pgMid = new Vector3(-0.8f, 0f, -4.2f);
                    pgEnd = new Vector3(-0.3f, 0f, -2.2f); // Deep paint penetration!

                    bigStart = new Vector3(-2.4f, 0f, -1.6f);
                    bigScreenSpot = new Vector3(-2.6f, 0f, -1.4f);
                    bigRollSpot = new Vector3(-2.6f, 0f, -1.4f);

                    userStartSpot = new Vector3(3.1f, 1.25f, -6.3f);
                    userCatchSpot = new Vector3(3.15f, 1.25f, -5.55f); // Drift into clean Right Wing 3PT pocket

                    def1Start = new Vector3(-1.3f, 0f, -5.4f);
                    def1End = new Vector3(-0.4f, 0f, -1.8f);

                    def2Start = new Vector3(2.1f, 0f, -4.4f);
                    def2HelpSpot = new Vector3(0.55f, 0f, -2.35f); // Collapses into the paint to stop PG layup!
                    break;

                case TacticalPlayType.FloppyPinDownCurl:
                    CurrentPlayName = "PLAY 3: PIN-DOWN SCREEN CURL";
                    readHint = "Sprint off your Center's pin-down screen from the paint to the Left Wing — shoot off the catch!";
                    developDuration = 2.25f;
                    bigSetsScreenThisPlay = true;

                    pgStart = new Vector3(1.4f, 0f, -6.7f);
                    pgMid = new Vector3(0.8f, 0f, -6.4f);
                    pgEnd = new Vector3(0.4f, 0f, -6.2f);

                    // Big man sets a sturdy pin-down screen on the left block/elbow
                    bigStart = new Vector3(-1.85f, 0f, -3.7f);
                    bigScreenSpot = new Vector3(-1.95f, 0f, -4.15f);
                    bigRollSpot = new Vector3(-1.1f, 0f, -2.1f);

                    // You start under the basket and curl hard around the pin-down screen to the Left Wing!
                    userStartSpot = new Vector3(-0.8f, 1.25f, -2.2f);
                    userCatchSpot = new Vector3(-2.85f, 1.25f, -5.65f);

                    def1Start = new Vector3(1.1f, 0f, -5.4f);
                    def1End = new Vector3(0.4f, 0f, -5.1f);

                    // Defender trails you and gets clipped/delayed by the Center's pin-down screen!
                    def2Start = new Vector3(-0.5f, 0f, -1.9f);
                    def2HelpSpot = new Vector3(-1.55f, 0f, -3.85f); // Hung up on screen!
                    break;

                case TacticalPlayType.GiveAndGoElbowCut:
                    CurrentPlayName = "PLAY 4: HORNS GIVE & GO ELBOW JUMPER";
                    readHint = "Cut off the high post feed into the free-throw pocket for a rhythm mid-range pull-up!";
                    developDuration = 1.85f;
                    bigSetsScreenThisPlay = true;

                    pgStart = new Vector3(-2.5f, 0f, -5.5f);
                    pgMid = new Vector3(-2.1f, 0f, -4.8f);
                    pgEnd = new Vector3(-1.8f, 0f, -4.5f);

                    bigStart = new Vector3(1.4f, 0f, -4.5f);
                    bigScreenSpot = new Vector3(1.1f, 0f, -4.8f);
                    bigRollSpot = new Vector3(1.5f, 0f, -2.2f);

                    userStartSpot = new Vector3(2.4f, 1.25f, -6.4f);
                    userCatchSpot = new Vector3(0.15f, 1.25f, -4.55f); // Free-Throw / Nail Pull-Up

                    def1Start = new Vector3(-2.0f, 0f, -4.5f);
                    def1End = new Vector3(-1.6f, 0f, -4.0f);

                    def2Start = new Vector3(2.0f, 0f, -5.5f);
                    def2HelpSpot = new Vector3(1.35f, 0f, -4.9f); // Rubbed off Horns elbow screen
                    break;

                case TacticalPlayType.TransitionTrailerThree:
                default:
                    CurrentPlayName = "PLAY 5: FASTBREAK TRAILER DEEP 3PT";
                    readHint = "Trail the fastbreak down the center lane — catch the pitch-back for a Deep Logo Three!";
                    developDuration = 1.90f;

                    pgStart = new Vector3(0.9f, 0f, -8.2f);
                    pgMid = new Vector3(1.1f, 0f, -5.6f);
                    pgEnd = new Vector3(0.9f, 0f, -3.6f);

                    bigStart = new Vector3(-1.8f, 0f, -7.2f);
                    bigScreenSpot = new Vector3(-1.6f, 0f, -3.4f);
                    bigRollSpot = new Vector3(-1.4f, 0f, -1.8f);

                    userStartSpot = new Vector3(-0.2f, 1.25f, -9.2f);
                    userCatchSpot = new Vector3(0.0f, 1.25f, -7.15f); // Trailing into Deep 3PT

                    def1Start = new Vector3(0.7f, 0f, -5.5f);
                    def1End = new Vector3(0.7f, 0f, -2.8f);

                    def2Start = new Vector3(-0.4f, 0f, -5.0f);
                    def2HelpSpot = new Vector3(-0.2f, 0f, -3.3f); // Sucked deep into paint protecting rim in transition!
                    break;
            }

            // Defender closes out stopping ~0.95m directly in front of the shooter's release line to the hoop
            Vector3 toHoop = (new Vector3(0f, 0f, -0.38f) - new Vector3(userCatchSpot.x, 0f, userCatchSpot.z)).normalized;
            def2CloseoutTarget = new Vector3(userCatchSpot.x, 0f, userCatchSpot.z) + toHoop * 0.98f;

            OnPlayCalled?.Invoke(CurrentPlayName, readHint);
        }

        public void NotifyUserShotReleased()
        {
            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                CurrentStage = PlayExecutionStage.ShotReleased;
                // Closing defender leaps to contest your jumper!
                closeoutDefender.TriggerContestJump();
            }
        }

        public void TickPlay(float dt, float closeoutSpeedScale, out Vector3 desiredCameraPos, out Quaternion desiredCameraRot)
        {
            Vector3 hoopLook = new Vector3(0f, 2.75f, -0.38f);
            stageTimer += dt;

            if (CurrentStage == PlayExecutionStage.DevelopingAction)
            {
                float t = Mathf.Clamp01(stageTimer / developDuration);

                // Move PG along 2-segment dribble drive path
                Vector3 pgTarget = t < 0.5f
                    ? Vector3.Lerp(pgStart, pgMid, t * 2f)
                    : Vector3.Lerp(pgMid, pgEnd, (t - 0.5f) * 2f);
                pointGuard.MoveToward(pgTarget, 5.4f, hoopLook);

                // Big sets screen or rim-runs
                bigScreener.MoveToward(bigScreenSpot, 4.5f, pointGuard.transform.position, false, bigSetsScreenThisPlay);

                // Defenders react to initial penetration/screen
                onBallDefender.MoveToward(def1End, 4.8f, pointGuard.transform.position);
                closeoutDefender.MoveToward(def2HelpSpot, 4.4f, pointGuard.transform.position);

                // User player cuts smoothly from start spot to catch spot!
                float cutEase = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.18f) / 0.82f));
                CurrentUserWorldHeadPos = Vector3.Lerp(userStartSpot, userCatchSpot, cutEase);

                // Animate live basketball dribbling in Point Guard's right hand!
                if (liveBallTransform != null)
                {
                    Vector3 hand = pointGuard.DribbleHandWorld;
                    float dribbleBounce = Mathf.Abs(Mathf.Sin(stageTimer * 13.5f));
                    liveBallTransform.position = new Vector3(hand.x, Mathf.Lerp(0.14f, hand.y, dribbleBounce), hand.z);
                }

                // Dynamic first-person/over-shoulder cut camera looking toward the developing play & hoop
                Vector3 toHoop = (hoopLook - CurrentUserWorldHeadPos).normalized;
                Vector3 flatFwd = new Vector3(toHoop.x, 0f, toHoop.z).normalized;
                desiredCameraPos = CurrentUserWorldHeadPos - flatFwd * 1.95f + Vector3.up * 0.65f;
                Vector3 actionFocus = Vector3.Lerp(pointGuard.transform.position + Vector3.up * 1.4f, hoopLook, 0.62f);
                desiredCameraRot = Quaternion.LookRotation((actionFocus - desiredCameraPos).normalized, Vector3.up);

                if (stageTimer >= developDuration)
                {
                    // Trigger crisp chest pass to the user!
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

                // Point guard faces user to complete follow-through of the pass
                pointGuard.MoveToward(pgEnd, 1.5f, userCatchSpot);
                bigScreener.MoveToward(bigRollSpot, 3.8f, hoopLook);
                onBallDefender.MoveToward(def1End, 2.5f, pointGuard.transform.position);

                // Defender realizes you're open and begins scrambling out to contest!
                closeoutDefender.MoveToward(def2CloseoutTarget, 3.8f * closeoutSpeedScale, userCatchSpot, raiseContestHands: true);

                if (liveBallTransform != null)
                {
                    // Crisp chest-pass with slight upward arc
                    Vector3 pos = Vector3.Lerp(passOrigin, passTarget, t);
                    pos.y += Mathf.Sin(t * Mathf.PI) * 0.28f;
                    liveBallTransform.position = pos;
                }

                UpdateCatchShooterCamera(out desiredCameraPos, out desiredCameraRot);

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

            // Stage: CatchAndShootLive OR ShotReleased
            CurrentUserWorldHeadPos = userCatchSpot;
            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                CatchRhythmTimer += dt;
            }

            // Defender sprints out with high hand to contest your jumper!
            closeoutDefender.MoveToward(def2CloseoutTarget, 4.35f * closeoutSpeedScale, userCatchSpot, raiseContestHands: true);
            bigScreener.MoveToward(bigRollSpot, 2.8f, hoopLook);

            if (CurrentStage == PlayExecutionStage.CatchAndShootLive)
            {
                UpdateContestPercentage();
            }

            UpdateCatchShooterCamera(out desiredCameraPos, out desiredCameraRot);
        }

        private void UpdateContestPercentage()
        {
            Vector2 shooterXZ = new Vector2(userCatchSpot.x, userCatchSpot.z);
            Vector2 defXZ = new Vector2(closeoutDefender.transform.position.x, closeoutDefender.transform.position.z);
            float dist = Vector2.Distance(shooterXZ, defXZ);

            // > 2.8m away = 0% contested ("WIDE OPEN")
            // <= 1.05m away = 85–100% contested ("HEAVILY CONTESTED / SMOTHERED")
            CurrentContestPercent = Mathf.Clamp01(Mathf.InverseLerp(2.85f, 1.02f, dist));
        }

        private void UpdateCatchShooterCamera(out Vector3 camPos, out Quaternion camRot)
        {
            Vector3 rimLook = new Vector3(0f, 2.60f, -0.38f);
            Vector3 toHoop = (rimLook - userCatchSpot).normalized;
            Vector3 flatFwd = new Vector3(toHoop.x, 0f, toHoop.z).normalized;

            camPos = userCatchSpot - flatFwd * 1.88f + Vector3.up * 0.58f;
            camRot = Quaternion.LookRotation((rimLook - camPos).normalized, Vector3.up);
        }
    }
}
