using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(20)]
public sealed partial class ThirdPersonGame : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] HarborFighter player;
    [SerializeField] HarborFighter opponent;
    [SerializeField] Transform[] patrolPoints;
    [SerializeField] Transform[] coverPoints;
    [SerializeField] Transform[] opponentSpawns;
    [SerializeField] Material tracerMaterial;

    enum Phase { Title, Play, Pause, Win, Lose }

    sealed class Bot
    {
        public HarborFighter Fighter;
        public HarborHound Hound;
        public int Waypoint;
        public float ThinkAt;
        public float FireAt;
        public float SeenAt = -1f;
        public float RelocateAt;
        public int Burst;
        public int Cover = -1;
        public float PeekAt;
        public Vector3 Anchor;
        public float DamagedUntil;
    }

    sealed class Projectile
    {
        public HarborFighter Owner;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Travel;
        public LineRenderer Trail;
    }

    struct DamagePopup
    {
        public Vector3 WorldPos;
        public int Value;
        public bool Crit;
        public bool Blast;
        public float SpawnTime;
    }

    const int EnvironmentMask = 1 << 0;
    const int FacadeGuardLayer = 8;
    const int CoverSurfaceLayer = 9;
    internal const int MovementObstacleMask = EnvironmentMask | (1 << FacadeGuardLayer);
    const int CoverMask = EnvironmentMask | (1 << CoverSurfaceLayer);
    const int BallisticsMask = CoverMask | (1 << 2);
    const float BulletSpeed = 225f;
    const float ZeroRange = 35f;
    const float BulletGravity = 19f;
    const float TapWindow = .125f;
    const int MaxDashCharges = 2;
    const float DashRechargeDuration = 3.2f;
    const float DashDuration = 0.28f;
    const float DashSpeed = 12.6f;
    const float SlideDuration = 0.52f;
    const float SlideCooldown = 0.65f;
    const float SlideStartSpeed = 9.4f;
    const float SlideEndSpeed = 3.2f;

    readonly List<Bot> bots = new List<Bot>();
    readonly List<Projectile> projectiles = new List<Projectile>();
    readonly List<DamagePopup> popups = new List<DamagePopup>();
    readonly RaycastHit[] hits = new RaycastHit[40];

    Camera openingView;
    CharacterController controller;
    GameObject facadeGuardRoot;
    HarborGrade grade;
    HarborExplosive[] canisters;
    Vector2 moveInput;
    bool sprintHeld;
    float bodyYaw, bodyYawVel, combatFaceTimer, turnBrakeTimer, cameraEyeHeight;
    float prevPlanarSpeed, turn180Cooldown, startBurstTimer, blastKnockbackTimer;
    float hitstopLeft, pendingCasingAt = -1f;
    float camKickPitch, camKickPitchVel, camKickRoll, camKickRollVel, camKickZ, camKickZVel, camKickFov, camKickFovVel;
    float cameraTrauma;
#if UNITY_EDITOR
    public System.Func<(Vector2 move, bool sprint, bool aim, bool fire, Vector2 look)> ReplayInput;
#endif
    Vector3 spawn;
    float spawnYaw;
    Phase phase;
    float yaw, pitch, fall, recoilPitch, recoilYaw, spread, hitFlash, damageFlash;
    float savedTimeScale = 1f;
    bool aim, crouched, sprint, firingInput, automatic = true, wasGrounded = true;
    double bufferedShotUntil = -1d;
    float aimBlend, sprintBlend, slideBlend, cameraBank, reticleBloom;
    float pitchRecovery, yawRecovery;
    float dashCharges = MaxDashCharges;
    float dashLeft;
    Vector3 dashDir;
    float slideLeft, slideCooldown;
    float dyingTimer = -1f;
    Vector3 slideDir;
    int comboCount;
    float comboUntil;
    Vector3 velocity;
    Vector3 locomotionVelocity;

    bool IsSliding => slideLeft > 0f;
    bool SlideReady => slideCooldown <= 0f;

    public void Configure(Camera camera, HarborFighter hero, HarborFighter rival, Transform[] routes,
        Transform[] cover, Transform[] spawns, Material tracer)
    {
        view = camera;
        player = hero;
        opponent = rival;
        patrolPoints = routes;
        coverPoints = cover;
        opponentSpawns = spawns;
        tracerMaterial = tracer;
    }

    void OnEnable() => HarborExplosive.Detonated += OnCanisterDetonated;
    void OnDisable() => HarborExplosive.Detonated -= OnCanisterDetonated;

    void Awake()
    {
        controller = player.GetComponent<CharacterController>();
        controller.radius = 0.35f;
        controller.skinWidth = 0.035f;
        BuildArchitecturalWallGuards();
        grade = view.GetComponent<HarborGrade>();
        canisters = FindObjectsByType<HarborExplosive>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        spawn = player.transform.position;
        spawnYaw = player.transform.eulerAngles.y;
        bodyYaw = spawnYaw;
        bodyYawVel = combatFaceTimer = turnBrakeTimer = 0f;
        prevPlanarSpeed = turn180Cooldown = startBurstTimer = blastKnockbackTimer = 0f;
        hitstopLeft = 0f;
        pendingCasingAt = -1f;
        camKickPitch = camKickPitchVel = camKickRoll = camKickRollVel = camKickZ = camKickZVel = camKickFov = camKickFovVel = cameraTrauma = 0f;
        yaw = spawnYaw;
        view.nearClipPlane = .065f;
        view.fieldOfView = 58f;
        LookCamera(true);
        PrepareFeedback();

        var openingObject = new GameObject("Opening Camera");
        openingObject.transform.SetParent(transform, false);
        openingView = openingObject.AddComponent<Camera>();
        openingView.clearFlags = CameraClearFlags.SolidColor;
        openingView.backgroundColor = Color.black;
        openingView.cullingMask = 0;
        openingView.targetDisplay = view.targetDisplay;
        openingView.allowHDR = false;
        openingView.allowMSAA = false;
        view.enabled = false;
        ResetOpeningTitle();
    }

    void ResetOpeningTitle()
    {
        titleSettleFrames = 0;
        titleTotalSettleFrames = 0;
        titleElapsed = 0f;
        openingExitAt = -1f;
        openingExitElapsed = 0f;
    }

    void Update()
    {
        if (phase == Phase.Title)
        {
            float rawDt = Time.unscaledDeltaTime;
            if (titleSettleFrames < 5)
            {
                titleTotalSettleFrames++;
                if (rawDt <= 0.05f || titleTotalSettleFrames >= 12)
                    titleSettleFrames++;
                else
                    titleSettleFrames = 0;
            }
            else
            {
                titleElapsed += Mathf.Min(rawDt, 1f / 30f);
            }

            if (openingExitAt >= 0f)
            {
                openingExitElapsed += Mathf.Min(rawDt, 1f / 30f);
                if (openingExitElapsed >= OpeningExitDuration)
                {
                    Begin();
                    return;
                }
            }
            else if (titleElapsed >= OpeningHoldBlack
                && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                RequestStart();
            }
            return;
        }
        if (phase == Phase.Win || phase == Phase.Lose)
        {
            if (Input.GetKeyDown(KeyCode.Return)) Begin();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (phase == Phase.Pause && pauseShowControls)
                pauseShowControls = false;
            else
                SetPhase(phase == Phase.Play ? Phase.Pause : Phase.Play);
            return;
        }
        if (phase == Phase.Pause) return;

        if (hitstopLeft > 0f)
        {
            hitstopLeft = Mathf.Max(0f, hitstopLeft - Time.unscaledDeltaTime);
            if (hitstopLeft <= 0f && player.Health > 0)
                Time.timeScale = 1f;
        }
        if (pendingCasingAt > 0f && Time.time >= pendingCasingAt)
        {
            pendingCasingAt = -1f;
            if (controller.isGrounded) sound.CasingClink();
        }

        float dt = Time.deltaTime;
        if (player.Health == 0)
        {
            hitstopLeft = 0f;
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dyingTimer < 0f)
            {
                dyingTimer = 0f;
                player.TriggerDeath();
                firingInput = aim = sprint = crouched = false;
                slideLeft = dashLeft = 0f;
            }
            dyingTimer += udt;
            Time.timeScale = Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, dyingTimer / 0.85f));
            if (grade != null) grade.SetDeathEffect(Mathf.SmoothStep(0f, 1f, dyingTimer / 1.35f));
            player.Pose(Vector3.zero, AimRotation(), false, false, udt, false, true, 0f, false, false);
            LookCamera(false);
            UpdateBots(dt);
            TickProjectiles(dt);
            if (dyingTimer >= 1.65f) SetPhase(Phase.Lose);
            return;
        }

        GetInput(dt);
#if UNITY_EDITOR
        if (ReplayInput != null)
        {
            var input = ReplayInput();
            (moveInput, sprintHeld, aim, firingInput) = (input.move, input.sprint, input.aim, input.fire);
            yaw = input.look.x;
            pitch = input.look.y;
        }
#endif
        MoveCharacter(dt, moveInput);
        roundTime += dt;
        shownHealth = Mathf.MoveTowards(shownHealth, player.Health / (float)player.MaxHealth, dt * .35f);
        if (comboCount > 0 && Time.time > comboUntil) comboCount = 0;
        for (int i = popups.Count - 1; i >= 0; i--)
            if (Time.time - popups[i].SpawnTime > 0.95f) popups.RemoveAt(i);

        LookCamera(false);
        UpdatePlayerFeedback(dt);
        reticleBloom = Mathf.Lerp(reticleBloom, Cone, 1f - Mathf.Exp(-18f * dt));
        bool freeMove = !aim && !firingInput && !player.Reloading && !crouched && slideLeft <= 0f && dashLeft <= 0f && combatFaceTimer <= 0f;
        float turnRate = Mathf.Clamp(bodyYawVel / 320f, -1f, 1f);
        float turnBrake = Mathf.Clamp01(turnBrakeTimer / 0.14f);
        float startBurst = Mathf.Clamp01(startBurstTimer / 0.22f);
        Quaternion carryRotation = freeMove ? Quaternion.Euler(0f, bodyYaw, 0f) : AimRotation();
        player.Pose(locomotionVelocity, carryRotation, crouched, sprint, dt, aim, controller.isGrounded, fall, firingInput, slideLeft > 0f, freeMove, turnRate, turnBrake, startBurst);
        UpdateBots(dt);
        if (firingInput || projectiles.Count > 0) Physics.SyncTransforms();
        FirePlayer();
        UpdateCombatPresentation(Mathf.Min(Time.unscaledDeltaTime, .05f));
        TickProjectiles(dt);
        if (bots.Count == 0) SetPhase(Phase.Win);
    }

    void Begin()
    {
        foreach (var fighter in GetComponentsInChildren<HarborFighter>(true))
        {
            fighter.gameObject.SetActive(false);
            Destroy(fighter.gameObject);
        }
        bots.Clear();
        EndBossEncounter();
        popups.Clear();
        foreach (var projectile in projectiles) Destroy(projectile.Trail.gameObject);
        projectiles.Clear();
        if (canisters != null)
            foreach (var c in canisters)
                if (c != null) c.ResetCanister();

        controller.enabled = false;
        player.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, spawnYaw, 0f));
        controller.height = 1.70f;
        controller.center = Vector3.up * 0.85f;
        controller.enabled = true;
        player.ResetLoadout(150);

        bodyYaw = spawnYaw;
        bodyYawVel = combatFaceTimer = turnBrakeTimer = 0f;
        prevPlanarSpeed = turn180Cooldown = startBurstTimer = blastKnockbackTimer = 0f;
        hitstopLeft = 0f;
        pendingCasingAt = -1f;
        camKickPitch = camKickPitchVel = camKickRoll = camKickRollVel = camKickZ = camKickZVel = camKickFov = camKickFovVel = cameraTrauma = 0f;
        yaw = spawnYaw;
        pitch = 0f;
        fall = recoilPitch = recoilYaw = spread = hitFlash = damageFlash = 0f;
        velocity = locomotionVelocity = Vector3.zero;
        aim = crouched = sprint = firingInput = false;
        wasGrounded = true;
        automatic = true;
        aimBlend = sprintBlend = slideBlend = cameraBank = pitchRecovery = yawRecovery = reticleBloom = 0f;
        dashCharges = MaxDashCharges;
        dashLeft = 0f;
        slideLeft = slideCooldown = 0f;
        dyingTimer = -1f;
        Time.timeScale = 1f;
        if (grade != null) grade.SetDeathEffect(0f);
        comboCount = 0;
        comboUntil = 0f;
        roundTime = 0f;
        firedRounds = landedRounds = 0;
        ResetCombatPresentation();
        shownHealth = 1f;
        bufferedShotUntil = -1d;
        roundRevealedAt = Time.unscaledTime;
        openingExitAt = -1f;
        cameraMotion = stride = 0f;
        lastFootfall = 0;
        muzzleBlocked = lastKnockdown = lastHeadshot = false;
        impacts.Clear();
        masonryDust.Clear();
        SetPhase(Phase.Play);
        for (int i = 0; i < opponentSpawns.Length; i++)
            SpawnOpponent(opponentSpawns[i], i);
        player.Pose(Vector3.zero, AimRotation(), false, false, Time.deltaTime);
        LookCamera(true);
    }

    void SetPhase(Phase next)
    {
        phase = next;
        pauseShowControls = false;
        bool opening = next == Phase.Title;
        view.enabled = !opening;
        if (openingView != null) openingView.enabled = opening;
        if (opening)
        {
            ResetOpeningTitle();
            Time.timeScale = 1f;
            if (grade != null) grade.SetDeathEffect(0f);
            player.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, spawnYaw, 0f));
        }
        else if (phase == Phase.Lose)
        {
            Time.timeScale = 1f;
            if (grade != null) grade.SetDeathEffect(1f);
            foreach (var projectile in projectiles) Destroy(projectile.Trail.gameObject);
            projectiles.Clear();
        }
        else if (phase == Phase.Win)
        {
            Time.timeScale = 1f;
            if (grade != null) grade.SetDeathEffect(0f);
            foreach (var projectile in projectiles) Destroy(projectile.Trail.gameObject);
            projectiles.Clear();
        }
        bool active = phase == Phase.Play;
        Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !active;
        foreach (var bot in bots)
        {
            var agent = bot.Fighter.Agent;
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = !active;
            if (!active && bot.Hound != null) bot.Hound.SetTelegraph(false, Vector3.zero);
        }
        SetSoundPhase(next);
        if (next == Phase.Pause)
        {
            if (hitstopLeft > 0f)
            {
                hitstopLeft = 0f;
                Time.timeScale = 1f;
            }
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        else
        {
            if (next != Phase.Play) EndBossEncounter();
            if (Time.timeScale == 0f) Time.timeScale = savedTimeScale;
        }
    }

    void OnDestroy()
    {
        ReleaseHudFinish();
        if (phase == Phase.Pause) Time.timeScale = savedTimeScale;
        if (facadeGuardRoot != null) Destroy(facadeGuardRoot);
        if (dustMaterial != null) Destroy(dustMaterial);
        if (dustShape != null) Destroy(dustShape);
    }

    void GetInput(float dt)
    {
        moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        bool shiftDown = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
        sprintHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        aim = Input.GetMouseButton(1);
        ReadFireInput(Input.GetMouseButton(0), Input.GetMouseButtonDown(0), Input.GetKeyDown(KeyCode.V));

        slideCooldown = Mathf.Max(0f, slideCooldown - dt);
        if (Input.GetKeyDown(KeyCode.C))
        {
            bool fastEnough = sprint || velocity.magnitude > 4.2f;
            if (controller.isGrounded && slideLeft <= 0f && slideCooldown <= 0f && dashLeft <= 0f && fastEnough)
            {
                slideLeft = SlideDuration;
                slideCooldown = SlideCooldown;
                crouched = false;
                sprint = false;
                Vector3 flatVel = Vector3.ProjectOnPlane(velocity, Vector3.up);
                slideDir = flatVel.sqrMagnitude > 0.25f ? flatVel.normalized : player.transform.forward;
                if (grade != null) grade.PulseDash(0.55f);
                sound.Step(true);
            }
            else if (slideLeft > 0f)
            {
                slideLeft = 0f;
            }
        }

        // Hold C to stay crouched in cover; releasing C stands back up cleanly when overhead is clear
        if (slideLeft <= 0f && dashLeft <= 0f)
        {
            if (Input.GetKey(KeyCode.C))
                crouched = true;
            else if (crouched && CeilingClear())
                crouched = false;
        }

        dashCharges = Mathf.Min(MaxDashCharges, dashCharges + dt / DashRechargeDuration);
        if (shiftDown && dashLeft <= 0f && dashCharges >= 1f)
        {
            dashCharges -= 1f;
            dashLeft = DashDuration;
            slideLeft = 0f;
            crouched = false;
            float ix = Input.GetAxisRaw("Horizontal");
            float iz = Input.GetAxisRaw("Vertical");
            Vector3 local = new Vector3(ix, 0f, iz);
            if (local.sqrMagnitude < 0.01f) local = Vector3.forward;
            local.Normalize();
            dashDir = Quaternion.Euler(0f, yaw, 0f) * local;
            player.TriggerDodge(local.x, local.z);
            if (grade != null) grade.PulseDash(1f);
            sound.Step(true);
        }

        float sensitivity = (aim ? 0.85f : 2.15f) * mouseScale;
        yaw += Input.GetAxis("Mouse X") * sensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, -68f, 62f);
        recoilPitch = Mathf.SmoothDamp(recoilPitch, 0f, ref pitchRecovery, aim ? .115f : .135f,
            Mathf.Infinity, dt);
        recoilYaw = Mathf.SmoothDamp(recoilYaw, 0f, ref yawRecovery, .14f, Mathf.Infinity, dt);
        spread = Mathf.MoveTowards(spread, 0f, dt * 4.2f);
        hitFlash -= dt;
        damageFlash -= dt;
    }

    void ReadFireInput(bool triggerHeld, bool triggerPressed, bool modePressed)
    {
        // V is the only fire-mode toggle. Ignore it during a slide so that maneuver cannot flip auto.
        if (modePressed && slideLeft <= 0f)
        {
            automatic = !automatic;
            bufferedShotUntil = -1d;
        }
        // AUTO follows the held trigger, while SEMI consumes a single press.
        if (!automatic && triggerPressed)
            bufferedShotUntil = Time.unscaledTimeAsDouble + TapWindow;
        firingInput = automatic ? triggerHeld || triggerPressed : Time.unscaledTimeAsDouble <= bufferedShotUntil;
    }

    bool CeilingClear()
    {
        // A narrow overhead probe. The wide capsule used to catch the tall facade
        // boxes beside a wall and leave the player crouched after a slide.
        var feet = player.transform.position + Vector3.up * 0.2f;
        return !Physics.SphereCast(feet + Vector3.up * 0.85f, 0.08f, Vector3.up, out _, 0.72f,
            MovementObstacleMask, QueryTriggerInteraction.Ignore);
    }

    Quaternion AimRotation() => Quaternion.Euler(pitch - recoilPitch, yaw + recoilYaw, 0f);

    void AddCameraTrauma(float amount) => cameraTrauma = Mathf.Clamp01(cameraTrauma + amount);

    void StepCameraSpring(ref float value, ref float vel, float stiffness, float damping, float dt)
    {
        vel += (-value * stiffness - vel * damping) * dt;
        value += vel * dt;
    }

    void MoveCharacter(float dt, Vector2 axes)
    {
        controller.height = slideLeft > 0f ? 0.94f : crouched ? 1.24f : 1.70f;
        controller.center = Vector3.up * (controller.height * 0.5f);
        var inputBasis = Quaternion.Euler(0f, yaw, 0f);
        Vector3 wish = inputBasis * Vector3.ClampMagnitude(
            new Vector3(axes.x, 0f, axes.y), 1f);
        var grounded = controller.isGrounded;
        if (!wasGrounded && grounded && fall < -2.6f)
        {
            player.NotifyLand(-fall);
            sound.Land(-fall > 6.5f);
        }
        wasGrounded = grounded;

        if (firingInput || aim || player.Reloading)
            combatFaceTimer = 0.48f;
        else
            combatFaceTimer = Mathf.Max(0f, combatFaceTimer - dt);

        if (!aim && !firingInput && !player.Reloading && !crouched && slideLeft <= 0f && dashLeft <= 0f &&
            sprintHeld && wish.sqrMagnitude > 0.04f)
            combatFaceTimer = 0f;

        bool combatFacing = aim || firingInput || player.Reloading || crouched || slideLeft > 0f || dashLeft > 0f || combatFaceTimer > 0f;
        bool freeMove = !combatFacing;
        sprint = slideLeft <= 0f && !crouched && !aim && !player.Reloading && sprintHeld &&
            (freeMove ? wish.sqrMagnitude > 0.04f : axes.y > 0.2f);

        turn180Cooldown = Mathf.Max(0f, turn180Cooldown - dt);
        startBurstTimer = Mathf.Max(0f, startBurstTimer - dt);
        turnBrakeTimer = Mathf.Max(0f, turnBrakeTimer - dt);
        blastKnockbackTimer = Mathf.Max(0f, blastKnockbackTimer - dt);

        Vector3 flatVel = new Vector3(velocity.x, 0f, velocity.z);
        float flatSpeed = flatVel.magnitude;
        if (grounded && freeMove)
        {
            if (prevPlanarSpeed < 0.7f && wish.sqrMagnitude > 0.04f)
                startBurstTimer = 0.22f;
            if (prevPlanarSpeed > 3.1f && wish.sqrMagnitude < 0.001f)
            {
                player.TriggerRunStop();
                sound.Brake();
                ShowSkidDust(player.transform.position);
            }
            if (wish.sqrMagnitude > 0.04f && flatSpeed > 2.8f &&
                Vector3.Dot(flatVel / flatSpeed, wish.normalized) < -0.50f)
            {
                turnBrakeTimer = 0.14f;
                if (turn180Cooldown <= 0f)
                {
                    player.TriggerTurn180();
                    sound.Brake();
                    ShowSkidDust(player.transform.position);
                    turn180Cooldown = 0.34f;
                }
            }
        }

        if (dashLeft > 0f)
        {
            dashLeft = Mathf.Max(0f, dashLeft - dt);
            velocity = dashDir * DashSpeed;
        }
        else if (slideLeft > 0f)
        {
            slideLeft = Mathf.Max(0f, slideLeft - dt);
            float t = 1f - slideLeft / SlideDuration;
            float spd = Mathf.Lerp(SlideStartSpeed, SlideEndSpeed, t * t);
            velocity = slideDir * spd;
            if (slideLeft <= 0f && (Input.GetKey(KeyCode.C) || !CeilingClear()))
                crouched = true;
        }
        else
        {
            float speed;
            if (crouched)
                speed = 2.25f;
            else if (aim)
            {
                float mag = Mathf.Max(1f, axes.magnitude);
                float sideRatio = Mathf.Abs(axes.x) / mag;
                float backRatio = Mathf.Max(0f, -axes.y) / mag;
                speed = 3.15f * Mathf.Lerp(1f, 0.88f, sideRatio) * Mathf.Lerp(1f, 0.82f, backRatio);
            }
            else if (freeMove)
                speed = sprint ? 7.10f : 5.25f;
            else
            {
                float mag = Mathf.Max(1f, axes.magnitude);
                float sideRatio = Mathf.Abs(axes.x) / mag;
                float backRatio = Mathf.Max(0f, -axes.y) / mag;
                float baseCombat = sprint ? 5.65f : 4.65f;
                speed = baseCombat * Mathf.Lerp(1f, 3.85f / 4.65f, sideRatio) * Mathf.Lerp(1f, 3.50f / 4.65f, backRatio);
            }

            if (grounded)
            {
                float acceleration = blastKnockbackTimer > 0f ? 7.5f :
                    wish.sqrMagnitude < 0.001f ? 23f :
                    turnBrakeTimer > 0f ? 48f :
                    Vector3.Dot(velocity, wish) < -0.2f ? 38f :
                    sprint ? 28f : 24f;
                velocity = Vector3.MoveTowards(velocity, wish * speed, dt * acceleration);
            }
            else
                velocity = Vector3.MoveTowards(velocity, wish * speed, dt * 7.5f);
        }

        if (combatFacing)
        {
            bodyYaw = Mathf.SmoothDampAngle(bodyYaw, yaw, ref bodyYawVel, 0.065f, 1080f, dt);
        }
        else if (wish.sqrMagnitude > 0.01f)
        {
            float targetYaw = Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(bodyYaw, targetYaw)) > 173f)
            {
                float towardCam = Mathf.DeltaAngle(bodyYaw, yaw) >= 0f ? 1f : -1f;
                targetYaw += towardCam;
            }
            float smoothT = turnBrakeTimer > 0f ? 0.082f : (sprint ? 0.095f : 0.088f);
            bodyYaw = Mathf.SmoothDampAngle(bodyYaw, targetYaw, ref bodyYawVel, smoothT, 960f, dt);
        }
        else
        {
            bodyYawVel = Mathf.MoveTowards(bodyYawVel, 0f, dt * 1600f);
        }
        player.transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);

        if (grounded && fall < 0f) fall = -2f;
        if (grounded && Input.GetKeyDown(KeyCode.Space))
        {
            if (slideLeft > 0f)
            {
                slideLeft = 0f;
                fall = 6.1f;
                velocity = slideDir * 6.8f;
            }
            else if (!crouched)
                fall = 5.8f;
        }
        fall -= (fall > 0f ? 21.5f : 25.0f) * dt;
        Vector3 before = player.transform.position;
        controller.Move((velocity + Vector3.up * fall) * dt);
        locomotionVelocity = Vector3.ProjectOnPlane(player.transform.position - before, Vector3.up) /
            Mathf.Max(dt, .0001f);
        prevPlanarSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
    }

    void LookCamera(bool snap)
    {
        float dt = Time.deltaTime;
        float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (snap)
        {
            camKickPitch = camKickPitchVel = camKickRoll = camKickRollVel = camKickZ = camKickZVel = camKickFov = camKickFovVel = cameraTrauma = 0f;
        }
        else
        {
            StepCameraSpring(ref camKickPitch, ref camKickPitchVel, 360f, 36f, udt);
            StepCameraSpring(ref camKickRoll, ref camKickRollVel, 310f, 33f, udt);
            StepCameraSpring(ref camKickZ, ref camKickZVel, 340f, 34f, udt);
            StepCameraSpring(ref camKickFov, ref camKickFovVel, 300f, 31f, udt);
            camKickPitch = Mathf.Clamp(camKickPitch, -0.55f, 0.35f);
            camKickRoll = Mathf.Clamp(camKickRoll, -0.32f, 0.32f);
            camKickZ = Mathf.Clamp(camKickZ, -0.045f, 0.02f);
            camKickFov = Mathf.Clamp(camKickFov, -0.25f, 0.65f);
            cameraTrauma = Mathf.MoveTowards(cameraTrauma, 0f, udt * 2.8f);
        }

        aimBlend = snap ? (aim ? 1f : 0f) : Mathf.MoveTowards(aimBlend, aim ? 1f : 0f, dt * (aim ? 8.5f : 6.8f));
        bool visualSprint = sprint && !firingInput;
        sprintBlend = snap ? (visualSprint ? 1f : 0f) : Mathf.MoveTowards(sprintBlend, visualSprint ? 1f : 0f, dt * 6f);
        slideBlend = snap ? (slideLeft > 0f ? 1f : 0f) : Mathf.MoveTowards(slideBlend, slideLeft > 0f ? 1f : 0f, dt * 9f);
        float dashRatio = dashLeft > 0f ? 1f : 0f;
        float sight = Mathf.SmoothStep(0f, 1f, aimBlend);
        float strafe = Vector3.Dot(velocity, Quaternion.Euler(0f, yaw, 0f) * Vector3.right);
        cameraBank = snap ? 0f : Mathf.Lerp(cameraBank, Mathf.Clamp(strafe * -.24f, -1.4f, 1.4f) * (1f - sight * .7f),
            1f - Mathf.Exp(-10f * dt));

        float shake = cameraTrauma * cameraTrauma;
        float tNow = Time.unscaledTime;
        float shakePitch = shake * 2.1f * Mathf.Sin(tNow * 33f);
        float shakeYaw   = shake * 1.7f * Mathf.Sin(tNow * 29f + 1.3f);
        float shakeRoll  = shake * 2.4f * Mathf.Sin(tNow * 38f + 2.7f);

        float dutch = cameraBank - 2.4f * slideBlend + camKickRoll + shakeRoll;
        var rotation = AimRotation() * Quaternion.Euler(camKickPitch + shakePitch, shakeYaw, dutch);
        // Filter stance height relative to the capsule. The camera follows jumps without inheriting head animation.
        var origin = player.transform.position;
        float height = dyingTimer >= 0f ? player.Eye.y - origin.y :
            player.StandingEyeHeight - (crouched ? .40f : 0f) - slideBlend * .61f;
        cameraEyeHeight = snap ? height : Mathf.Lerp(cameraEyeHeight, height, 1f - Mathf.Exp(-13f * dt));
        Vector3 eye = origin + Vector3.up * cameraEyeHeight;
        Vector3 pivot = eye - Vector3.up * .09f;
        float offsetX = Mathf.Lerp(.76f, .44f, sight);
        float deathPull = dyingTimer >= 0f ? Mathf.Clamp01(dyingTimer / 1.2f) * 0.75f : 0f;
        Vector3 offset = rotation * new Vector3(offsetX,
            Mathf.Lerp(.24f, .075f, sight) + deathPull * 0.35f,
            Mathf.Lerp(-2.62f - .18f * sprintBlend - .22f * dashRatio - .14f * slideBlend - deathPull, -1.24f, sight) + camKickZ);
        if (Physics.SphereCast(pivot, .15f, offset.normalized, out var wall, offset.magnitude,
                MovementObstacleMask, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * Mathf.Max(.11f, wall.distance - .10f);
        Vector3 position = pivot + offset + view.transform.up * cameraMotion;
        float fov = Mathf.Lerp(57f + 7f * sprintBlend + 6f * dashRatio + 5.5f * slideBlend, 32f, sight) + camKickFov;
        float blend = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 23f);
        Vector3 smoothed = Vector3.Lerp(view.transform.position, position, blend);
        Vector3 pivotToCamera = smoothed - eye;
        if (Physics.SphereCast(eye, .10f, pivotToCamera.normalized, out var obstruction,
                pivotToCamera.magnitude, MovementObstacleMask, QueryTriggerInteraction.Ignore))
            smoothed = eye + pivotToCamera.normalized * Mathf.Max(.08f, obstruction.distance - .06f);
        view.transform.SetPositionAndRotation(smoothed, rotation);
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, fov, blend);
    }

    void SpawnOpponent(Transform marker, int number)
    {
        Vector3 toward = Vector3.ProjectOnPlane(player.transform.position - marker.position, Vector3.up);
        Quaternion rotation = toward.sqrMagnitude > .01f ? Quaternion.LookRotation(toward) : marker.rotation;
        var fighter = Instantiate(opponent, marker.position, rotation, transform);
        fighter.name = "Kite-04 / " + (number + 1);
        fighter.ResetLoadout(90);
        fighter.Agent.speed = 2.9f + number * .14f;
        if (number % 2 == 1) fighter.UseAlternatePalette();
        bots.Add(new Bot
        {
            Fighter = fighter,
            Hound = fighter.GetComponent<HarborHound>(),
            Anchor = marker.position,
            FireAt = Time.time + .95f + number * .25f,
            Waypoint = number * 2
        });
    }

    float Cone => (aim ? 0.06f : 0.56f) * (crouched ? 0.65f : 1f)
        + (aim ? 0.14f : 0.78f) * Mathf.Clamp01(velocity.magnitude / 5.2f)
        + (!controller.isGrounded ? (aim ? 0.35f : 0.95f) : 0f) + spread;

    void FirePlayer()
    {
        Vector3 origin = player.Muzzle;
        muzzleBlocked = MuzzleObstructed(player, origin);
        if (Input.GetKeyDown(KeyCode.R) || (firingInput && player.Ammo == 0))
        {
            if (player.StartReload()) bufferedShotUntil = -1d;
            return;
        }
        if (!firingInput || muzzleBlocked || !player.TryFire(automatic)) return;

        bufferedShotUntil = -1d;
        firedRounds++;
        cameraMotion = aim ? 0.006f : 0.011f;
        camKickPitchVel -= aim ? 4.8f : 7.5f;
        camKickRollVel += Random.Range(-2.6f, 2.6f) * (aim ? 0.5f : 1.0f);
        camKickZVel -= aim ? 0.075f : 0.12f;
        camKickFovVel += aim ? 1.8f : 3.2f;
        if (controller.isGrounded)
            pendingCasingAt = Time.time + Random.Range(0.32f, 0.42f);

        var ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = ray.GetPoint(ZeroRange);
        if (FirstHit(ray.origin, ray.direction, 170f, player, out var hit))
            target = hit.point;
        Launch(player, origin, target, Cone);

        float stability = (aim ? 0.48f : 1f) * (crouched ? 0.68f : 1f);
        spread = Mathf.Min(aim ? 0.95f : 2.8f, spread + (aim ? 0.18f : 0.38f) * stability);
        recoilPitch = Mathf.Min(4.2f, recoilPitch + Random.Range(0.68f, 1.02f) * stability);
        pitchRecovery *= .35f;
        recoilYaw += Random.Range(-0.36f, 0.36f) * stability;
        yawRecovery *= .55f;
    }

    bool MuzzleObstructed(HarborFighter shooter, Vector3 muzzle)
    {
        Vector3 chest = shooter.Chest;
        Vector3 delta = muzzle - chest;
        float distance = delta.magnitude;
        if (distance < 0.02f) return false;
        if (BlockingShot(chest, delta / distance, distance, shooter)) return true;
        int count = Physics.OverlapSphereNonAlloc(muzzle, 0.02f, muzzleHits, BallisticsMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (StopsBullet(muzzleHits[i], shooter)) return true;
        return false;
    }

    void Launch(HarborFighter shooter, Vector3 origin, Vector3 target, float cone)
    {
        bool friendly = shooter == player;
        Vector3 direction = target - origin;
        if (friendly)
        {
            // Make the center of the spread meet the point under the reticle at its actual distance.
            float speedTerm = BulletSpeed * BulletSpeed - BulletGravity * direction.y;
            float distanceSquared = direction.sqrMagnitude;
            float flightTimeSquared = 2f * distanceSquared /
                (speedTerm + Mathf.Sqrt(speedTerm * speedTerm - BulletGravity * BulletGravity * distanceSquared));
            direction.y += BulletGravity * 0.5f * flightTimeSquared;
        }
        else
        {
            Vector3 forward = shooter.RifleRotation * Vector3.forward;
            if (Vector3.Dot(direction, forward) < 0.08f) direction = forward;
            direction = direction.normalized + Vector3.up * (BulletGravity * ZeroRange / (2f * BulletSpeed * BulletSpeed));
        }
        Vector2 jitter = Random.insideUnitCircle * cone;
        var basis = Quaternion.LookRotation(direction);
        direction = basis * Quaternion.Euler(jitter.y, jitter.x, 0f) * Vector3.forward;

        var trace = new GameObject("Tracer").AddComponent<LineRenderer>();
        trace.sharedMaterial = tracerMaterial;
        trace.startWidth = friendly ? .014f : .013f;
        trace.endWidth = friendly ? .002f : .0016f;
        trace.enabled = friendly || Random.value < .55f;
        trace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trace.receiveShadows = false;
        trace.startColor = friendly ? new Color(1f, .94f, .72f, .96f) : new Color(1f, .24f, .46f, .88f);
        trace.endColor = friendly ? new Color(1f, .54f, .16f, .20f) : new Color(1f, .52f, .25f, .14f);
        trace.SetPosition(0, origin);
        trace.SetPosition(1, origin);
        projectiles.Add(new Projectile
        {
            Owner = shooter,
            Position = origin,
            Velocity = direction * BulletSpeed,
            Trail = trace
        });
    }

    bool FirstHit(Vector3 from, Vector3 direction, float distance, HarborFighter owner, out RaycastHit first)
    {
        first = default;
        float closest = distance + 0.01f;
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance, BallisticsMask, QueryTriggerInteraction.Ignore);
        var candidates = hits;
        if (count == hits.Length)
        {
            // A full non-allocating query can omit nearer hits.
            candidates = Physics.RaycastAll(from, direction, distance, BallisticsMask, QueryTriggerInteraction.Ignore);
            count = candidates.Length;
        }
        for (int i = 0; i < count; i++)
        {
            var hit = candidates[i];
            if (hit.distance >= closest || !StopsBullet(hit.collider, owner)) continue;
            first = hit;
            closest = hit.distance;
        }
        return first.collider != null;
    }

    readonly Collider[] muzzleHits = new Collider[8];

    bool BlockingShot(Vector3 from, Vector3 direction, float distance, HarborFighter owner)
    {
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance, BallisticsMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (StopsBullet(hits[i].collider, owner)) return true;
        return false;
    }

    static bool StopsBullet(Collider collider, HarborFighter owner)
    {
        if (collider == null) return false;
        // Movement boxes keep the body out of walls. They are not cover.
        if (collider.gameObject.layer == FacadeGuardLayer) return false;
        if (collider.name == "Building collision") return false;
        var fighter = collider.GetComponentInParent<HarborFighter>();
        if (fighter != null && (fighter == owner || fighter.Health == 0)) return false;
        return true;
    }

    void TickProjectiles(float dt)
    {
        Vector3 gravity = Vector3.down * BulletGravity;
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            var shot = projectiles[i];
            Vector3 step = (shot.Velocity + gravity * (dt * 0.5f)) * dt;
            Vector3 next = shot.Position + step;
            if (FirstHit(shot.Position, step.normalized, step.magnitude, shot.Owner, out var hit))
            {
                Impact(shot, hit);
                RemoveProjectile(i);
                continue;
            }
            shot.Travel += step.magnitude;
            if (shot.Travel > 175f)
            {
                RemoveProjectile(i);
                continue;
            }
            shot.Trail.SetPosition(0, next);
            shot.Trail.SetPosition(1, Vector3.MoveTowards(next, shot.Position, shot.Owner == player ? 1.75f : 1.25f));
            shot.Position = next;
            shot.Velocity += gravity * dt;
        }
    }

    void RemoveProjectile(int i)
    {
        Destroy(projectiles[i].Trail.gameObject);
        projectiles.RemoveAt(i);
    }

    void Impact(Projectile shot, RaycastHit hit)
    {
        var canister = hit.collider.GetComponentInParent<HarborExplosive>();
        if (canister != null)
        {
            canister.ApplyHit(shot.Owner == player ? 25 : 10);
            sound.Impact(hit.point, false);
            ShowImpact(hit, false, true);
            return;
        }

        var target = hit.collider.GetComponentInParent<HarborFighter>();
        bool strong = false;
        if (target != null)
        {
            bool friendly = shot.Owner == player;
            if ((target == player) == friendly) return;
            if (target == player && dashLeft > 0f) return; // Evasive dash i-frames!

            bool headshot = target.IsHeadshot(hit);
            int damage = friendly ? Mathf.RoundToInt(Mathf.Lerp(38f, 29f, (shot.Travel - 18f) / 70f)) : 12;
            if (headshot) damage *= 2;
            bool down = target.Damage(damage);
            if (target == player)
                ReportDamage(shot.Owner.transform.position);
            else
            {
                landedRounds++;
                comboCount++;
                comboUntil = Time.time + 4.2f;
                hitFlash = down ? .34f : .22f;
                lastHeadshot = headshot;
                lastKnockdown = down;
                popups.Add(new DamagePopup
                {
                    WorldPos = hit.point + Vector3.up * 0.25f,
                    Value = damage,
                    Crit = headshot,
                    Blast = false,
                    SpawnTime = Time.time
                });
                var bot = bots.Find(b => b.Fighter == target);
                strong = headshot || down;
                if (bot != null)
                {
                    bot.DamagedUntil = Time.time + 3.2f;
                    if (bot.Hound != null) bot.Hound.React(shot.Velocity,hit.point,strong);
                }
                sound.Confirm(headshot, down);
                if (down)
                {
                    if (bot?.Hound != null) bot.Hound.SetTelegraph(false, Vector3.zero);
                    bots.RemoveAll(b => b.Fighter == target);
                    target.KnockDown(shot.Velocity.normalized);
                    AddCameraTrauma(0.18f);
                    hitstopLeft = Mathf.Max(hitstopLeft, 0.040f);
                    Time.timeScale = 0.24f;
                }
            }
        }
        bool metalTarget = target != null && target.IsMechanical;
        sound.Impact(hit.point, target != null && !metalTarget, metalTarget, strong);
        ShowImpact(hit, target != null && !metalTarget, metalTarget, strong);
    }

    void OnCanisterDetonated(HarborExplosive source, Vector3 center, float radius, int maxDamage)
    {
        if (phase != Phase.Play) return;
        cameraMotion -= 0.08f;
        sound.Blast(center);

        float playerDist = Vector3.Distance(center, player.Chest);
        float shock = Mathf.Clamp01(1f - playerDist / (radius * 2.4f));
        AddCameraTrauma(0.45f + 0.40f * shock);
        if (grade != null) grade.PulseDash(shock * 0.55f);

        if (player.Health > 0 && dashLeft <= 0f && playerDist <= radius)
        {
            bool blocked = Physics.Linecast(center, player.Chest, CoverMask, QueryTriggerInteraction.Ignore);
            float coverMult = blocked ? 0.55f : 1.0f;
            int playerDmg = Mathf.Max(8, Mathf.RoundToInt(Mathf.Lerp(maxDamage, 20f, playerDist / radius) * coverMult));
            player.Damage(playerDmg);
            ReportDamage(center);
            Vector3 away = Vector3.ProjectOnPlane(player.Chest - center, Vector3.up);
            away = away.sqrMagnitude > 0.001f ? away.normalized : -player.transform.forward;
            velocity += away * Mathf.Lerp(9.2f, 2.5f, playerDist / radius) * coverMult;
            blastKnockbackTimer = 0.24f;
            if (!blocked && playerDist < radius * 0.55f)
                fall = Mathf.Max(fall, 2.8f);
        }

        bool anyBlastDown = false;
        for (int i = bots.Count - 1; i >= 0; i--)
        {
            var bot = bots[i];
            float dist = Vector3.Distance(center, bot.Fighter.Chest);
            if (dist > radius) continue;
            int dmg = Mathf.RoundToInt(Mathf.Lerp(maxDamage, 25f, dist / radius));
            bool down = bot.Fighter.Damage(dmg);
            comboCount++;
            comboUntil = Time.time + 4.2f;
            bot.DamagedUntil = Time.time + 3.5f;
            popups.Add(new DamagePopup
            {
                WorldPos = bot.Fighter.Chest + Vector3.up * 0.35f,
                Value = dmg,
                Crit = true,
                Blast = true,
                SpawnTime = Time.time
            });
            sound.Confirm(true, down);
            if (down)
            {
                anyBlastDown = true;
                bot.Hound?.SetTelegraph(false, Vector3.zero);
                bots.RemoveAt(i);
                bot.Fighter.KnockDown((bot.Fighter.Chest - center).normalized);
            }
        }
        if (anyBlastDown && player.Health > 0)
        {
            hitstopLeft = Mathf.Max(hitstopLeft, 0.045f);
            Time.timeScale = 0.24f;
        }

        if (canisters != null)
        {
            foreach (var other in canisters)
            {
                if (other == null || other == source || other.Exploded) continue;
                if (Vector3.Distance(center, other.transform.position) <= radius * 0.85f)
                    other.Detonate();
            }
        }
    }

    void UpdateBots(float dt)
    {
        foreach (var bot in bots)
        {
            var fighter = bot.Fighter;
            var agent = fighter.Agent;
            if (!agent.isOnNavMesh) continue;
            Vector3 toward = player.Chest - fighter.Chest;
            float distance = toward.magnitude;
            bool visible = distance < 46f && FirstHit(fighter.Eye, (player.Chest - fighter.Eye).normalized,
                distance + 1f, fighter, out var hit) && hit.collider.GetComponentInParent<HarborFighter>() == player;
            float now = Time.time;
            if (visible && bot.SeenAt < 0f) bot.SeenAt = now;
            else if (!visible) bot.SeenAt = -1f;

            if (now >= bot.ThinkAt)
            {
                bot.ThinkAt = now + Random.Range(0.23f, 0.37f);
                if (Vector3.Distance(fighter.transform.position, bot.Anchor) > 12f)
                {
                    bot.Cover = -1;
                    agent.SetDestination(bot.Anchor);
                }
                else if (visible)
                {
                    if (now >= bot.RelocateAt && distance <= 28f)
                    {
                        SetBotCover(bot);
                        bot.RelocateAt = now + Random.Range(3.1f, 5.2f);
                    }
                    if (!fighter.Reloading && distance > 28f)
                    {
                        bot.Cover = -1;
                        agent.SetDestination(player.transform.position);
                    }
                }
                else if (!agent.pathPending &&
                         (agent.remainingDistance < 1.1f || agent.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    if (bot.Cover < 0 || (now >= bot.PeekAt && !fighter.Reloading))
                    {
                        bot.Cover = -1;
                        int next = (bot.Waypoint + 1) % patrolPoints.Length;
                        for (int attempts = 0; attempts < patrolPoints.Length; attempts++)
                        {
                            if (Vector3.Distance(bot.Anchor, patrolPoints[next].position) < 9f) break;
                            next = (next + 1) % patrolPoints.Length;
                        }
                        bot.Waypoint = next;
                        agent.SetDestination(Vector3.Distance(bot.Anchor, patrolPoints[next].position) < 9f
                            ? patrolPoints[next].position : bot.Anchor);
                    }
                }
            }

            Vector3 aimDirection = visible ? toward : agent.desiredVelocity;
            Vector3 flat = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (flat.sqrMagnitude > 0.04f)
                fighter.transform.rotation = Quaternion.Slerp(fighter.transform.rotation,
                    Quaternion.LookRotation(flat), 1f - Mathf.Exp(-12f * dt));
            Quaternion pose = aimDirection.sqrMagnitude > 0.04f ? Quaternion.LookRotation(aimDirection) : fighter.transform.rotation;
            bool low = bot.Cover >= 0 && !agent.pathPending && agent.remainingDistance < 0.45f && !visible;
            fighter.Pose(agent.velocity, pose, low, false, dt, visible);

            bool telegraphing = visible && now - bot.SeenAt >= 0.30f && bot.FireAt - now <= 0.36f && bot.FireAt > now;
            bot.Hound?.SetTelegraph(telegraphing, player.Chest);

            if (fighter.Ammo == 0) fighter.StartReload();
            if (!visible || now - bot.SeenAt < .66f || now < bot.FireAt || !fighter.TryFire()) continue;
            Vector3 origin = fighter.Muzzle;
            if (!MuzzleObstructed(fighter, origin))
                Launch(fighter, origin, player.Chest + velocity * (distance / BulletSpeed * .18f),
                    agent.velocity.sqrMagnitude > 2f ? 4.6f : 3.35f);
            if (++bot.Burst >= 3)
            {
                bot.Burst = 0;
                bot.FireAt = now + Random.Range(1.42f, 2.1f);
            }
            else bot.FireAt = now + 0.17f;
        }
    }

    void SetBotCover(Bot bot)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        Vector3 from = bot.Fighter.transform.position;
        var agent = bot.Fighter.Agent;
        var path = new NavMeshPath();
        for (int i = 0; i < coverPoints.Length; i++)
        {
            if (i == bot.Cover || bots.Exists(other => other != bot && other.Cover == i)) continue;
            Vector3 point = coverPoints[i].position;
            float distance = Vector3.Distance(from, point);
            if (distance > 13f || distance < 1.8f || Vector3.Distance(bot.Anchor, point) > 12f) continue;
            bool screened = Physics.Linecast(player.Eye, point + Vector3.up * 0.9f, CoverMask,
                QueryTriggerInteraction.Ignore);
            float score = distance + (screened ? 0f : 5f);
            if (score >= bestScore || !agent.CalculatePath(point, path) || path.status != NavMeshPathStatus.PathComplete)
                continue;
            best = i;
            bestScore = score;
        }
        if (best < 0) return;
        bot.Cover = best;
        bot.PeekAt = Time.time + 2.25f;
        agent.SetDestination(coverPoints[best].position);
    }

    void BuildArchitecturalWallGuards()
    {
        var district = GameObject.Find("Harbor District");
        if (district == null) return;
        // Detailed cover meshes must stop shots without also shoving the body.
        // The facade boxes on layer 8 remain the movement collision.
        Physics.IgnoreLayerCollision(0, CoverSurfaceLayer, true);
        Physics.IgnoreLayerCollision(FacadeGuardLayer, CoverSurfaceLayer, true);
        if (facadeGuardRoot != null) Destroy(facadeGuardRoot);
        facadeGuardRoot = new GameObject("Harbor Facade Guards");
        var guards = facadeGuardRoot.transform;
        var surfaces = new GameObject("Harbor Cover Surfaces").transform;
        surfaces.SetParent(guards, false);

        var buildings = district.transform.Find("Buildings");
        if (buildings != null)
        {
            for (int i = 0; i < buildings.childCount; i++)
            {
                Transform child = buildings.GetChild(i);
                if (child.name.StartsWith("Daylight enamel") || child.name.Contains("lithograph")) continue;
                AddGroundFloorGuard(guards, surfaces, "Guard · " + child.name, child, -0.05f, 1.90f, 0.02f, 3.0f);
            }
        }

        var furniture = district.transform.Find("Street furniture");
        if (furniture != null)
        {
            var gatehouse = furniture.Find("Dockside equipment/North gantry and extraction/North gate inspection point");
            if (gatehouse != null)
                AddGroundFloorGuard(guards, surfaces, "Guard · North gatehouse", gatehouse, -0.05f, 1.90f, 0.02f, 3.0f);

            var allProps = furniture.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allProps.Length; i++)
            {
                Transform t = allProps[i];
                if (t.name == "Bench seat")
                {
                    var guard = new GameObject("Guard · Bench");
                    guard.layer = FacadeGuardLayer;
                    guard.transform.SetParent(guards, false);
                    guard.transform.position = new Vector3(t.position.x + Mathf.Sign(t.position.x) * 0.08f, 0.45f, t.position.z);
                    guard.AddComponent<BoxCollider>().size = new Vector3(0.62f, 0.90f, 1.38f);
                    AddCoverSurface(surfaces, t.GetComponent<MeshFilter>());
                }
                else if (t.name == "Bench back" || t.name == "Bench foot")
                {
                    AddCoverSurface(surfaces, t.GetComponent<MeshFilter>());
                }
                else if (t.name == "Port Daytime Lamp")
                {
                    AddGroundFloorGuard(guards, surfaces, "Guard · Lamp", t, 0.05f, 1.90f, 0.01f, 3.5f);
                }
            }
        }

        var gallery = district.transform.Find("Harbor customs shed/Quayside machine service gallery");
        if (gallery != null)
        {
            for (int i = 0; i < gallery.childCount; i++)
            {
                Transform t = gallery.GetChild(i);
                if (t.name == "Dry pump ballast assembly")
                    AddGroundFloorGuard(guards, surfaces, "Guard · Pump ballast", t, 0.0f, 1.50f, 0.02f, 0.85f);
            }
        }
    }

    static void AddGroundFloorGuard(Transform parent, Transform surfaces, string guardName, Transform target,
        float yMin, float yMax, float padXZ, float minHeight)
    {
        var renderers = target.GetComponentsInChildren<MeshRenderer>(true);
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
        float maxY = minHeight;
        bool found = false;

        for (int r = 0; r < renderers.Length; r++)
        {
            var ren = renderers[r];
            if (ren == null || !ren.enabled || !ren.gameObject.activeInHierarchy) continue;
            var mf = ren.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh;
            Bounds bounds = ren.bounds;
            maxY = Mathf.Max(maxY, bounds.max.y);
            if (bounds.min.y > yMax || bounds.max.y < yMin) continue;
            AddCoverSurface(surfaces, mf);

            if (mesh.isReadable)
            {
                var verts = mesh.vertices;
                Matrix4x4 ltw = mf.transform.localToWorldMatrix;
                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 wp = ltw.MultiplyPoint3x4(verts[v]);
                    if (wp.y < yMin || wp.y > yMax) continue;
                    minX = Mathf.Min(minX, wp.x);
                    maxX = Mathf.Max(maxX, wp.x);
                    minZ = Mathf.Min(minZ, wp.z);
                    maxZ = Mathf.Max(maxZ, wp.z);
                    found = true;
                }
            }
            else
            {
                minX = Mathf.Min(minX, bounds.min.x);
                maxX = Mathf.Max(maxX, bounds.max.x);
                minZ = Mathf.Min(minZ, bounds.min.z);
                maxZ = Mathf.Max(maxZ, bounds.max.z);
                found = true;
            }
        }

        if (!found) return;
        float sizeX = (maxX - minX) + padXZ * 2f;
        float sizeZ = (maxZ - minZ) + padXZ * 2f;
        if (sizeX <= 0.04f || sizeZ <= 0.04f) return;

        float height = Mathf.Max(minHeight, maxY);
        var go = new GameObject(guardName);
        go.layer = FacadeGuardLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3((minX + maxX) * 0.5f, height * 0.5f, (minZ + maxZ) * 0.5f);
        go.AddComponent<BoxCollider>().size = new Vector3(sizeX, height, sizeZ);
    }

    static void AddCoverSurface(Transform parent, MeshFilter filter)
    {
        if (filter == null || filter.sharedMesh == null || filter.TryGetComponent<Collider>(out _)) return;
        var source = filter.transform;
        var cover = new GameObject(source.name);
        cover.layer = CoverSurfaceLayer;
        cover.transform.SetParent(parent, false);
        cover.transform.SetPositionAndRotation(source.position, source.rotation);
        cover.transform.localScale = source.lossyScale;
        var shape = cover.AddComponent<MeshCollider>();
        // The body is kept off these meshes by the layer matrix below. Queries still hit them,
        // so shots stop on the visible surface instead of the movement boxes.
        shape.excludeLayers = 0;
        shape.sharedMesh = filter.sharedMesh;
    }
}
