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
        public int Waypoint;
        public float ThinkAt;
        public float FireAt;
        public float SeenAt = -1f;
        public float RelocateAt;
        public int Burst;
        public int Cover = -1;
        public float PeekAt;
        public Vector3 Anchor;
    }

    sealed class Projectile
    {
        public HarborFighter Owner;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Travel;
        public LineRenderer Trail;
    }

    const int EnvironmentMask = 1 << 0;
    const int BallisticsMask = EnvironmentMask | (1 << 2);
    const float BulletSpeed = 215f;
    const float ZeroRange = 35f;
    const float BulletGravity = 19f;
    readonly List<Bot> bots = new List<Bot>();
    readonly List<Projectile> projectiles = new List<Projectile>();
    readonly RaycastHit[] hits = new RaycastHit[40];
    CharacterController controller;
    Camera openingView;
    Vector3 spawn;
    float spawnYaw;
    Phase phase;
    float yaw, pitch, fall, recoilPitch, recoilYaw, spread, hitFlash, damageFlash;
    float savedTimeScale = 1f;
    bool aim, crouched, sprint, automatic = true;
    float shoulder = 1f, aimBlend, sprintBlend, cameraBank, bufferedShotUntil;
    float pitchRecovery, yawRecovery;
    const float TapWindow = .125f;
    Vector3 velocity;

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

    void Awake()
    {
        controller = player.GetComponent<CharacterController>();
        spawn = player.transform.position;
        spawnYaw = player.transform.eulerAngles.y;
        yaw = spawnYaw;
        view.nearClipPlane = 0.025f;
        view.fieldOfView = 62f;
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
    }

    void Update()
    {
        if (phase == Phase.Title)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) RequestStart();
            if (openingExitAt >= 0f && Time.unscaledTime - openingExitAt >= .35f) Begin();
            return;
        }
        if (phase == Phase.Win || phase == Phase.Lose)
        {
            if (Input.GetKeyDown(KeyCode.Return)) Begin();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetPhase(phase == Phase.Play ? Phase.Pause : Phase.Play);
            return;
        }
        if (phase == Phase.Pause) return;

        float dt = Time.deltaTime;
        GetInput(dt);
        Move(dt);
        player.Pose(velocity, AimRotation(), crouched, sprint, dt, aim);
        roundTime += dt;
        shownHealth = Mathf.MoveTowards(shownHealth, player.Health / (float)player.MaxHealth, dt * .32f);
        LookCamera(false);
        UpdatePlayerFeedback(dt);
        FirePlayer();
        UpdateBots(dt);
        TickProjectiles(dt);
        if (player.Health == 0) SetPhase(Phase.Lose);
        else if (bots.Count == 0) SetPhase(Phase.Win);
    }

    void Begin()
    {
        foreach (var fighter in GetComponentsInChildren<HarborFighter>(true))
        {
            fighter.gameObject.SetActive(false);
            Destroy(fighter.gameObject);
        }
        bots.Clear();
        foreach (var projectile in projectiles) Destroy(projectile.Trail.gameObject);
        projectiles.Clear();
        controller.enabled = false;
        player.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, spawnYaw, 0f));
        controller.height = 1.64f;
        controller.center = Vector3.up * 0.82f;
        controller.enabled = true;
        player.ResetLoadout(120);
        yaw = spawnYaw;
        pitch = 0f;
        fall = recoilPitch = recoilYaw = spread = hitFlash = damageFlash = 0f;
        velocity = Vector3.zero;
        aim = crouched = sprint = false;
        automatic = true;
        shoulder = 1f;
        aimBlend = sprintBlend = cameraBank = pitchRecovery = yawRecovery = 0f;
        roundTime = hitNoticeUntil = 0f;
        firedRounds = landedRounds = 0;
        shownHealth = 1f;
        bufferedShotUntil = -1f;
        roundRevealedAt = Time.unscaledTime;
        openingExitAt = -1f;
        cameraMotion = stride = 0f;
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
        bool title = next == Phase.Title;
        openingView.enabled = title;
        view.enabled = !title;
        if (title)
        {
            titleOpened = Time.unscaledTime;
            openingExitAt = -1f;
        }
        else if (phase == Phase.Win || phase == Phase.Lose)
        {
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
        aim = Input.GetMouseButton(1);
        if (Input.GetKeyDown(KeyCode.V))
        {
            automatic = !automatic;
            bufferedShotUntil = -1f;
        }
        if (!automatic && Input.GetMouseButtonDown(0))
            bufferedShotUntil = Time.time + TapWindow;
        if (Input.GetKeyDown(KeyCode.Q)) shoulder = -shoulder;
        if (Input.GetKeyDown(KeyCode.C))
        {
            if (crouched)
            {
                var feet = player.transform.position;
                if (!Physics.CheckCapsule(feet + Vector3.up * 0.92f, feet + Vector3.up * 1.36f, 0.24f,
                        EnvironmentMask, QueryTriggerInteraction.Ignore))
                    crouched = false;
            }
            else crouched = true;
        }
        float sensitivity = (aim ? 1.18f : 2.15f) * mouseScale;
        yaw += Input.GetAxis("Mouse X") * sensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, -68f, 62f);
        recoilPitch = Mathf.SmoothDamp(recoilPitch, 0f, ref pitchRecovery, aim ? .121f : .138f,
            Mathf.Infinity, dt);
        recoilYaw = Mathf.SmoothDamp(recoilYaw, 0f, ref yawRecovery, .145f, Mathf.Infinity, dt);
        spread = Mathf.MoveTowards(spread, 0f, dt * 3.25f);
        hitFlash -= dt;
        damageFlash -= dt;
    }

    Quaternion AimRotation() => Quaternion.Euler(pitch - recoilPitch, yaw + recoilYaw, 0f);

    void Move(float dt)
    {
        controller.height = crouched ? 1.2f : 1.64f;
        controller.center = Vector3.up * (controller.height * 0.5f);
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 wish = player.transform.rotation * Vector3.ClampMagnitude(
            new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")), 1f);
        var grounded = controller.isGrounded;
        sprint = !crouched && !aim && !player.Reloading && Input.GetKey(KeyCode.LeftShift) &&
            Input.GetAxisRaw("Vertical") > 0f && !Input.GetMouseButton(0);
        float speed = crouched ? 2.05f : aim ? 2.9f : sprint ? 6.6f : 4.65f;
        velocity = Vector3.MoveTowards(velocity, wish * speed, dt * (grounded ? 24f : 7f));
        if (grounded && fall < 0f) fall = -2f;
        if (grounded && !crouched && Input.GetKeyDown(KeyCode.Space)) fall = 5.1f;
        fall -= 18f * dt;
        controller.Move((velocity + Vector3.up * fall) * dt);
    }

    void LookCamera(bool snap)
    {
        float dt = Time.deltaTime;
        aimBlend = snap ? (aim ? 1f : 0f) : Mathf.MoveTowards(aimBlend, aim ? 1f : 0f, dt * (aim ? 7.8f : 6.3f));
        sprintBlend = snap ? (sprint ? 1f : 0f) : Mathf.MoveTowards(sprintBlend, sprint ? 1f : 0f, dt * 5.5f);
        float sight = Mathf.SmoothStep(0f, 1f, aimBlend);
        float strafe = Vector3.Dot(velocity, player.transform.right);
        cameraBank = snap ? 0f : Mathf.Lerp(cameraBank, Mathf.Clamp(strafe * -.24f, -1.2f, 1.2f) * (1f - sight * .7f),
            1f - Mathf.Exp(-10f * dt));
        var rotation = AimRotation() * Quaternion.Euler(0f, 0f, cameraBank);
        Vector3 pivot = player.Eye - Vector3.up * .093f;
        float offsetX = Mathf.Lerp(.78f, .60f, sight);
        Vector3 offset = rotation * new Vector3(offsetX * shoulder,
            Mathf.Lerp(.24f, .106f, sight), Mathf.Lerp(-2.64f - .16f * sprintBlend, -1.59f, sight));
        if (Physics.SphereCast(pivot, .15f, offset.normalized, out var wall, offset.magnitude,
                EnvironmentMask, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * Mathf.Max(.11f, wall.distance - .07f);
        Vector3 position = pivot + offset + view.transform.up * cameraMotion;
        float fov = Mathf.Lerp(57f + 8f * sprintBlend, 40f, sight);
        float blend = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 23f);
        Vector3 smoothed = Vector3.Lerp(view.transform.position, position, blend);
        Vector3 pivotToCamera = smoothed - player.Eye;
        if (Physics.SphereCast(player.Eye, .10f, pivotToCamera.normalized, out var obstruction,
                pivotToCamera.magnitude, EnvironmentMask, QueryTriggerInteraction.Ignore))
            smoothed = player.Eye + pivotToCamera.normalized * Mathf.Max(.08f, obstruction.distance - .03f);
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
        fighter.Agent.speed = 2.8f + number * .13f;
        if (number % 2 == 1) fighter.UseAlternatePalette();
        bots.Add(new Bot { Fighter = fighter, Anchor = marker.position,
            FireAt = Time.time + .9f + number * .23f, Waypoint = number * 2 });
    }

    float Cone => (aim ? 0.17f : 0.85f) * (crouched ? 0.65f : 1f)
        + (aim ? 0.24f : 0.78f) * Mathf.Clamp01(velocity.magnitude / 4.65f) + spread;

    void FirePlayer()
    {
        bool trigger = automatic ? Input.GetMouseButton(0) : Time.time <= bufferedShotUntil;
        if (Input.GetKeyDown(KeyCode.R) || (trigger && player.Ammo == 0))
        {
            if (player.StartReload()) bufferedShotUntil = -1f;
            return;
        }
        if (!trigger || sprint || sprintBlend > .59f || muzzleBlocked || !player.TryFire()) return;

        bufferedShotUntil = -1f;
        firedRounds++;
        cameraMotion = aim ? .028f : .039f;

        var ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = ray.GetPoint(ZeroRange);
        if (FirstHit(ray.origin, ray.direction, 170f, player, out var hit))
            target = hit.point;
        Launch(player, target, Cone, true);

        float stability = (aim ? 0.7f : 1f) * (crouched ? 0.68f : 1f);
        spread = Mathf.Min(2.4f, spread + .34f * stability);
        recoilPitch = Mathf.Min(7.2f, recoilPitch + Random.Range(1.22f, 1.68f) * stability);
        pitchRecovery *= .35f;
        recoilYaw += Random.Range(-.65f, .65f) * stability;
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
        if (Vector3.Dot(direction, shooter.RifleRotation * Vector3.forward) < 0.08f)
            direction = shooter.RifleRotation * Vector3.forward * ZeroRange;
        // A fixed zero angle gives the shot a small rise up close and drop at distance.
        direction = (direction.normalized + Vector3.up * (BulletGravity * ZeroRange / (2f * BulletSpeed * BulletSpeed))).normalized;
        Vector2 jitter = Random.insideUnitCircle * cone;
        var basis = Quaternion.LookRotation(direction);
        direction = basis * Quaternion.Euler(jitter.y, jitter.x, 0f) * Vector3.forward;

        var trace = new GameObject("Tracer").AddComponent<LineRenderer>();
        trace.sharedMaterial = tracerMaterial;
        trace.startWidth = friendly ? .009f : .011f;
        trace.endWidth = .0014f;
        trace.enabled = friendly || Random.value < .47f;
        trace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trace.receiveShadows = false;
        trace.startColor = friendly ? new Color(1f, .84f, .59f, .91f) : new Color(1f, .55f, .35f, .69f);
        trace.endColor = new Color(trace.startColor.r, trace.startColor.g, trace.startColor.b, 0.12f);
        trace.SetPosition(0, origin);
        trace.SetPosition(1, origin);
        projectiles.Add(new Projectile { Owner = shooter, Position = origin,
            Velocity = direction * BulletSpeed, Trail = trace });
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
            shot.Trail.SetPosition(1, Vector3.MoveTowards(next, shot.Position, shot.Owner == player ? 1.58f : 1.18f));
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
        var target = hit.collider.GetComponentInParent<HarborFighter>();
        if (target != null)
        {
            bool friendly = shot.Owner == player;
            if ((target == player) == friendly) return;
            bool headshot = target.IsHeadshot(hit.point);
            int damage = friendly ? Mathf.RoundToInt(Mathf.Lerp(37f, 28f, (shot.Travel - 18f) / 70f)) : 12;
            if (headshot) damage *= 2;
            bool down = target.Damage(damage);
            if (target == player)
                ReportDamage(shot.Owner.transform.position);
            else
            {
                landedRounds++;
                hitFlash = down ? .32f : .21f;
                hitNoticeUntil = Time.time + (down ? .66f : headshot ? .40f : .29f);
                lastHeadshot = headshot;
                lastKnockdown = down;
                sound.Confirm(headshot, down);
                if (down)
                {
                    bots.RemoveAll(bot => bot.Fighter == target);
                    target.KnockDown(shot.Velocity.normalized);
                }
            }
        }
        bool metalTarget = target != null && target.IsMechanical;
        sound.Impact(hit.point, target != null && !metalTarget);
        ShowImpact(hit, target != null && !metalTarget, metalTarget);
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
