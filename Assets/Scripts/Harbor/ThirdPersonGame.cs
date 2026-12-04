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
    const int BallisticsMask = EnvironmentMask | (1 << 2);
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
    HarborGrade grade;
    HarborExplosive[] canisters;
    Vector2 moveInput;
    bool sprintHeld;
    float travelTwist, travelTurnSpeed, cameraEyeHeight;
#if UNITY_EDITOR
    public System.Func<(Vector2 move, bool sprint, bool aim, bool fire, Vector2 look)> ReplayInput;
#endif
    Vector3 spawn;
    float spawnYaw;
    Phase phase;
    float yaw, pitch, fall, recoilPitch, recoilYaw, spread, hitFlash, damageFlash;
    float savedTimeScale = 1f;
    bool aim, crouched, sprint, firingInput, automatic = true, wasGrounded = true;
    float shoulder = 1f, aimBlend, sprintBlend, slideBlend, cameraBank, bufferedShotUntil;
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
        grade = view.GetComponent<HarborGrade>();
        canisters = FindObjectsByType<HarborExplosive>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        spawn = player.transform.position;
        spawnYaw = player.transform.eulerAngles.y;
        travelTwist = travelTurnSpeed = 0f;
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
        titleOpened = Time.unscaledTime;
        titleElapsed = 0f;
        titleLastTick = Time.unscaledTime;
    }

    void Update()
    {
        if (phase == Phase.Title)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) RequestStart();
            if (openingExitAt >= 0f && Time.unscaledTime - openingExitAt >= .42f) Begin();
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

        float dt = Time.deltaTime;
        if (player.Health == 0)
        {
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
        FirePlayer();
        var carryRotation = Quaternion.AngleAxis(travelTwist, Vector3.up) * AimRotation();
        player.Pose(locomotionVelocity, carryRotation, crouched, sprint, dt, aim, controller.isGrounded, fall, firingInput, slideLeft > 0f);
        UpdateBots(dt);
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

        travelTwist = travelTurnSpeed = 0f;
        yaw = spawnYaw;
        pitch = 0f;
        fall = recoilPitch = recoilYaw = spread = hitFlash = damageFlash = 0f;
        velocity = locomotionVelocity = Vector3.zero;
        aim = crouched = sprint = firingInput = false;
        wasGrounded = true;
        automatic = true;
        shoulder = 1f;
        aimBlend = sprintBlend = slideBlend = cameraBank = pitchRecovery = yawRecovery = 0f;
        dashCharges = MaxDashCharges;
        dashLeft = 0f;
        slideLeft = slideCooldown = 0f;
        dyingTimer = -1f;
        Time.timeScale = 1f;
        if (grade != null) grade.SetDeathEffect(0f);
        comboCount = 0;
        comboUntil = 0f;
        roundTime = hitNoticeUntil = 0f;
        firedRounds = landedRounds = 0;
        shownHealth = 1f;
        bufferedShotUntil = -1f;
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
            titleOpened = Time.unscaledTime;
            titleElapsed = 0f;
            titleLastTick = Time.unscaledTime;
            openingExitAt = -1f;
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
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        else if (Time.timeScale == 0f)
            Time.timeScale = savedTimeScale;
    }

    void OnDestroy()
    {
        if (phase == Phase.Pause) Time.timeScale = savedTimeScale;
        if (dustMaterial != null) Destroy(dustMaterial);
        if (dustShape != null) Destroy(dustShape);
    }

    void GetInput(float dt)
    {
        moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        sprintHeld = Input.GetKey(KeyCode.LeftShift);
        aim = Input.GetMouseButton(1);
        if (Input.GetKeyDown(KeyCode.V))
        {
            automatic = !automatic;
            bufferedShotUntil = -1f;
        }
        if (!automatic && Input.GetMouseButtonDown(0))
            bufferedShotUntil = Time.time + TapWindow;
        firingInput = automatic ? Input.GetMouseButton(0) : Time.time <= bufferedShotUntil;

        if (Input.GetKeyDown(KeyCode.Q)) shoulder = -shoulder;
        slideCooldown = Mathf.Max(0f, slideCooldown - dt);
        if (Input.GetKeyDown(KeyCode.C))
        {
            bool fastEnough = sprint || Vector3.Dot(velocity, player.transform.forward) > 4.2f;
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
        if ((Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.F)) && dashLeft <= 0f && dashCharges >= 1f)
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

        float sensitivity = (aim ? 1.18f : 2.15f) * mouseScale;
        yaw += Input.GetAxis("Mouse X") * sensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, -68f, 62f);
        recoilPitch = Mathf.SmoothDamp(recoilPitch, 0f, ref pitchRecovery, aim ? .115f : .135f,
            Mathf.Infinity, dt);
        recoilYaw = Mathf.SmoothDamp(recoilYaw, 0f, ref yawRecovery, .14f, Mathf.Infinity, dt);
        spread = Mathf.MoveTowards(spread, 0f, dt * 3.45f);
        hitFlash -= dt;
        damageFlash -= dt;
    }

    bool CeilingClear()
    {
        var feet = player.transform.position;
        return !Physics.CheckCapsule(feet + Vector3.up * 0.92f, feet + Vector3.up * 1.42f, 0.24f,
            EnvironmentMask, QueryTriggerInteraction.Ignore);
    }

    Quaternion AimRotation() => Quaternion.Euler(pitch - recoilPitch, yaw + recoilYaw, 0f);

    void MoveCharacter(float dt, Vector2 axes)
    {
        controller.height = slideLeft > 0f ? 0.94f : crouched ? 1.24f : 1.70f;
        controller.center = Vector3.up * (controller.height * 0.5f);
        var inputBasis = Quaternion.Euler(0f, yaw, 0f);
        Vector3 wish = inputBasis * Vector3.ClampMagnitude(
            new Vector3(axes.x, 0f, axes.y), 1f);
        var grounded = controller.isGrounded;
        if (!wasGrounded && grounded && fall < -3f)
            player.NotifyLand(-fall);
        wasGrounded = grounded;

        bool traveling = !aim && !firingInput && !player.Reloading && !crouched && slideLeft <= 0f && dashLeft <= 0f;
        sprint = slideLeft <= 0f && !crouched && !aim && !player.Reloading && sprintHeld &&
            (axes.y > 0f || traveling && Mathf.Abs(axes.x) > .1f);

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
            float speed = crouched ? 2.15f : aim ? 3.0f : (sprint ? (firingInput ? 5.65f : 6.85f) : 4.95f);
            if (!sprint && !crouched && !traveling)
                speed *= Mathf.Lerp(1f, aim ? .74f : .60f, Mathf.Abs(axes.x) / Mathf.Max(1f, axes.magnitude));
            if (grounded)
            {
                // Brake across the old support foot before accelerating in the new direction.
                float acceleration = wish.sqrMagnitude < .001f ? 22f :
                    Vector3.Dot(velocity,wish) < 0f ? 27f : sprint ? 26f : 19f;
                velocity = Vector3.MoveTowards(velocity,wish*speed,dt*acceleration);
            }
            else
                velocity = Vector3.MoveTowards(velocity, wish * speed, dt * 7.5f);
        }

        // A/D is camera-relative. Turn the body into a free run, or square it to the sight in combat.
        Vector3 travel = Quaternion.Inverse(inputBasis) * velocity;
        float targetTwist = traveling && travel.sqrMagnitude > .12f
            ? Mathf.Atan2(travel.x, Mathf.Max(.04f, travel.z)) * Mathf.Rad2Deg : 0f;
        travelTwist = Mathf.SmoothDamp(travelTwist, targetTwist, ref travelTurnSpeed,
            traveling ? .105f : .072f, 820f, dt);
        player.transform.rotation = Quaternion.Euler(0f, yaw + travelTwist, 0f);

        if (grounded && fall < 0f) fall = -2f;
        if (grounded && Input.GetKeyDown(KeyCode.Space))
        {
            if (slideLeft > 0f)
            {
                slideLeft = 0f;
                fall = 5.6f;
                velocity = slideDir * 6.8f;
            }
            else if (!crouched)
                fall = 5.25f;
        }
        fall -= 18f * dt;
        Vector3 before = player.transform.position;
        controller.Move((velocity + Vector3.up * fall) * dt);
        locomotionVelocity = Vector3.ProjectOnPlane(player.transform.position - before, Vector3.up) /
            Mathf.Max(dt, .0001f);
    }

    void LookCamera(bool snap)
    {
        float dt = Time.deltaTime;
        aimBlend = snap ? (aim ? 1f : 0f) : Mathf.MoveTowards(aimBlend, aim ? 1f : 0f, dt * (aim ? 8.5f : 6.8f));
        bool visualSprint = sprint && !firingInput;
        sprintBlend = snap ? (visualSprint ? 1f : 0f) : Mathf.MoveTowards(sprintBlend, visualSprint ? 1f : 0f, dt * 6f);
        slideBlend = snap ? (slideLeft > 0f ? 1f : 0f) : Mathf.MoveTowards(slideBlend, slideLeft > 0f ? 1f : 0f, dt * 9f);
        float dashRatio = dashLeft > 0f ? 1f : 0f;
        float sight = Mathf.SmoothStep(0f, 1f, aimBlend);
        float strafe = Vector3.Dot(velocity, player.transform.right);
        cameraBank = snap ? 0f : Mathf.Lerp(cameraBank, Mathf.Clamp(strafe * -.24f, -1.4f, 1.4f) * (1f - sight * .7f),
            1f - Mathf.Exp(-10f * dt));
        float dutch = cameraBank - 2.4f * shoulder * slideBlend;
        var rotation = AimRotation() * Quaternion.Euler(0f, 0f, dutch);
        // Filter stance height relative to the capsule. The camera follows jumps without inheriting head animation.
        var origin = player.transform.position;
        float height = dyingTimer >= 0f ? player.Eye.y - origin.y :
            player.StandingEyeHeight - (crouched ? .40f : 0f) - slideBlend * .61f;
        cameraEyeHeight = snap ? height : Mathf.Lerp(cameraEyeHeight, height, 1f - Mathf.Exp(-13f * dt));
        Vector3 eye = origin + Vector3.up * cameraEyeHeight;
        Vector3 pivot = eye - Vector3.up * .09f;
        float offsetX = Mathf.Lerp(.76f, .58f, sight);
        float deathPull = dyingTimer >= 0f ? Mathf.Clamp01(dyingTimer / 1.2f) * 0.75f : 0f;
        Vector3 offset = rotation * new Vector3(offsetX * shoulder,
            Mathf.Lerp(.24f, .105f, sight) + deathPull * 0.35f,
            Mathf.Lerp(-2.62f - .18f * sprintBlend - .22f * dashRatio - .14f * slideBlend - deathPull, -1.56f, sight));
        if (Physics.SphereCast(pivot, .15f, offset.normalized, out var wall, offset.magnitude,
                EnvironmentMask, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * Mathf.Max(.11f, wall.distance - .07f);
        Vector3 position = pivot + offset + view.transform.up * cameraMotion;
        float fov = Mathf.Lerp(57f + 7f * sprintBlend + 6f * dashRatio + 5.5f * slideBlend, 40f, sight);
        float blend = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 23f);
        Vector3 smoothed = Vector3.Lerp(view.transform.position, position, blend);
        Vector3 pivotToCamera = smoothed - eye;
        if (Physics.SphereCast(eye, .10f, pivotToCamera.normalized, out var obstruction,
                pivotToCamera.magnitude, EnvironmentMask, QueryTriggerInteraction.Ignore))
            smoothed = eye + pivotToCamera.normalized * Mathf.Max(.08f, obstruction.distance - .03f);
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

    float Cone => (aim ? 0.14f : 0.78f) * (crouched ? 0.65f : 1f)
        + (aim ? 0.22f : 0.72f) * Mathf.Clamp01(velocity.magnitude / 5.2f) + spread;

    void FirePlayer()
    {
        if (Input.GetKeyDown(KeyCode.R) || (firingInput && player.Ammo == 0))
        {
            if (player.StartReload()) bufferedShotUntil = -1f;
            return;
        }
        // Seamless run-and-gun: no longer blocked by sprint! Only muzzleBlocked or reloading prevents firing.
        if (!firingInput || muzzleBlocked || !player.TryFire()) return;

        bufferedShotUntil = -1f;
        firedRounds++;
        cameraMotion = aim ? .024f : .035f;

        var ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = ray.GetPoint(ZeroRange);
        if (FirstHit(ray.origin, ray.direction, 170f, player, out var hit))
            target = hit.point;
        Launch(player, target, Cone, true);

        float stability = (aim ? 0.68f : 1f) * (crouched ? 0.66f : 1f);
        spread = Mathf.Min(2.3f, spread + .30f * stability);
        recoilPitch = Mathf.Min(6.8f, recoilPitch + Random.Range(1.1f, 1.55f) * stability);
        pitchRecovery *= .35f;
        recoilYaw += Random.Range(-.58f, .58f) * stability;
        yawRecovery *= .55f;
    }

    void Launch(HarborFighter shooter, Vector3 target, float cone, bool friendly)
    {
        Vector3 origin = shooter.Muzzle;
        Vector3 barrel = shooter.Chest;
        Vector3 barrelToMuzzle = origin - barrel;
        if (Physics.Raycast(barrel, barrelToMuzzle.normalized, barrelToMuzzle.magnitude,
                EnvironmentMask, QueryTriggerInteraction.Ignore))
            return;

        Vector3 direction = target - origin;
        if (!friendly && Vector3.Dot(direction, shooter.RifleRotation * Vector3.forward) < 0.08f)
            direction = shooter.RifleRotation * Vector3.forward * ZeroRange;
        direction = (direction.normalized + Vector3.up * (BulletGravity * ZeroRange / (2f * BulletSpeed * BulletSpeed))).normalized;
        Vector2 jitter = Random.insideUnitCircle * cone;
        var basis = Quaternion.LookRotation(direction);
        direction = basis * Quaternion.Euler(jitter.y, jitter.x, 0f) * Vector3.forward;

        var trace = new GameObject("Tracer").AddComponent<LineRenderer>();
        trace.sharedMaterial = tracerMaterial;
        trace.startWidth = friendly ? .012f : .013f;
        trace.endWidth = .0016f;
        trace.enabled = friendly || Random.value < .55f;
        trace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trace.receiveShadows = false;
        trace.startColor = friendly ? new Color(.40f, .95f, 1f, .95f) : new Color(1f, .24f, .46f, .88f);
        trace.endColor = friendly ? new Color(1f, .86f, .50f, .18f) : new Color(1f, .52f, .25f, .14f);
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
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= closest) continue;
            var fighter = hits[i].collider.GetComponentInParent<HarborFighter>();
            if (fighter != null && (fighter == owner || fighter.Health == 0)) continue;
            first = hits[i];
            closest = first.distance;
        }
        return first.collider != null;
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
                hitNoticeUntil = Time.time + (down ? .68f : headshot ? .42f : .30f);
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
                bot.Hound?.SetTelegraph(false, Vector3.zero);
                bots.RemoveAt(i);
                bot.Fighter.KnockDown((bot.Fighter.Chest - center).normalized);
            }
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
            Launch(fighter, player.Chest + velocity * (distance / BulletSpeed * .18f),
                agent.velocity.sqrMagnitude > 2f ? 4.6f : 3.35f, false);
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
            bool screened = Physics.Linecast(player.Eye, point + Vector3.up * 0.9f, EnvironmentMask,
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
}
