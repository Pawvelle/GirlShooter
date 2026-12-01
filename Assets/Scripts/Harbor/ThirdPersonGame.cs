using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(20)]
public sealed class ThirdPersonGame : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] HarborFighter player;
    [SerializeField] HarborFighter opponent;
    [SerializeField] Transform[] patrolPoints;
    [SerializeField] Transform[] coverPoints;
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
    }

    sealed class Projectile
    {
        public HarborFighter Owner;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Travel;
        public LineRenderer Trail;
    }

    const int OppositionCount = 8;
    const int TeamSize = 4;
    const int EnvironmentMask = 1 << 0;
    const int BallisticsMask = EnvironmentMask | (1 << 2);
    const float BulletSpeed = 215f;
    const float ZeroRange = 35f;
    const float BulletGravity = 19f;
    readonly List<Bot> bots = new List<Bot>();
    readonly List<Projectile> projectiles = new List<Projectile>();
    readonly RaycastHit[] hits = new RaycastHit[40];
    CharacterController controller;
    Vector3 spawn;
    float spawnYaw;
    Phase phase;
    float yaw, pitch, fall, recoilPitch, recoilYaw, spread, hitFlash, damageFlash, reinforcementAt;
    int eliminated;
    bool aim, crouched, sprint, automatic = true;
    bool modelHidden;
    float shoulder = 1f;
    Vector3 velocity;
    GUIStyle label;
    GUIStyle heading;
    GUIStyle centered;

    public void Configure(Camera camera, HarborFighter hero, HarborFighter rival, Transform[] routes,
        Transform[] cover, Material tracer)
    {
        view = camera;
        player = hero;
        opponent = rival;
        patrolPoints = routes;
        coverPoints = cover;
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
        LookCamera(true, true);
    }

    void Update()
    {
        if (phase == Phase.Title || phase == Phase.Win || phase == Phase.Lose)
        {
            if (phase == Phase.Title)
                player.Pose(Vector3.zero, Quaternion.Euler(5f, spawnYaw, 0f), false, false, Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                Begin();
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
        player.Pose(velocity, AimRotation(), crouched, sprint, dt);
        LookCamera(false, false);
        FirePlayer();
        UpdateBots(dt);
        TickProjectiles(dt);
        if (player.Health == 0) SetPhase(Phase.Lose);
        else if (eliminated == OppositionCount) SetPhase(Phase.Win);
    }

    void LateUpdate()
    {
        if (phase == Phase.Title) LookCamera(true, false);
    }

    void Begin()
    {
        foreach (var bot in bots) Destroy(bot.Fighter.gameObject);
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
        eliminated = 0;
        reinforcementAt = 0f;
        SetPhase(Phase.Play);
        SpawnTeam(0);
        player.Pose(Vector3.zero, AimRotation(), false, false, Time.deltaTime);
        LookCamera(false, true);
    }

    void SetPhase(Phase next)
    {
        phase = next;
        bool active = phase == Phase.Play;
        Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !active;
        foreach (var bot in bots)
        {
            var agent = bot.Fighter.Agent;
            if (agent.isOnNavMesh) agent.isStopped = !active;
        }
        if (!active && modelHidden)
        {
            modelHidden = false;
            aim = false;
            player.ShowModel(true);
            LookCamera(false, true);
        }
    }

    void GetInput(float dt)
    {
        aim = Input.GetMouseButton(1);
        if (Input.GetKeyDown(KeyCode.V)) automatic = !automatic;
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
        float sensitivity = aim ? 1.18f : 2.15f;
        yaw += Input.GetAxis("Mouse X") * sensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, -68f, 62f);
        recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, dt * (aim ? 11f : 14f));
        recoilYaw = Mathf.MoveTowards(recoilYaw, 0f, dt * 8f);
        spread = Mathf.MoveTowards(spread, 0f, dt * 2.8f);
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
            Input.GetAxisRaw("Vertical") > 0f;
        float speed = crouched ? 2.05f : aim ? 2.65f : sprint ? 6.6f : 4.65f;
        velocity = Vector3.MoveTowards(velocity, wish * speed, dt * (grounded ? 24f : 7f));
        if (grounded && fall < 0f) fall = -2f;
        if (grounded && !crouched && Input.GetKeyDown(KeyCode.Space)) fall = 5.1f;
        fall -= 18f * dt;
        controller.Move((velocity + Vector3.up * fall) * dt);
    }

    void LookCamera(bool title, bool snap)
    {
        var rotation = AimRotation();
        Vector3 position;
        float fov;
        if (title)
        {
            Vector3 pivot = player.transform.position + Vector3.up * 1.05f;
            float angle = spawnYaw + 123f + 7f * Mathf.Sin(Time.unscaledTime * 0.45f);
            position = pivot + Quaternion.Euler(0f, angle, 0f) * new Vector3(-0.43f, 0.39f, -3.25f);
            rotation = Quaternion.LookRotation(pivot - position + Vector3.right * 0.65f);
            fov = 48f;
        }
        else if (aim)
        {
            // Camera stays on the sight axis whilst visual recoil nudges the rifle underneath it.
            position = player.Sight - rotation * Vector3.forward * 0.265f;
            if (Physics.Linecast(player.Eye, position, out var wall, EnvironmentMask, QueryTriggerInteraction.Ignore))
                position = wall.point + wall.normal * 0.05f;
            fov = 43f;
        }
        else
        {
            Vector3 pivot = player.Eye - Vector3.up * 0.06f;
            Vector3 offset = rotation * new Vector3(0.72f * shoulder, 0.23f, -2.93f);
            if (Physics.SphereCast(pivot, 0.15f, offset.normalized, out var wall, offset.magnitude,
                    EnvironmentMask, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * Mathf.Max(0.06f, wall.distance - 0.08f);
            position = pivot + offset;
            fov = sprint ? 68f : 61f;
        }
        float blend = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * (title ? 8f : 24f));
        view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position, position, blend), rotation);
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, fov, blend);
        if (modelHidden != aim)
        {
            modelHidden = aim;
            player.ShowModel(!aim);
        }
    }

    float Cone => (aim ? 0.17f : 0.85f) * (crouched ? 0.65f : 1f)
        + (aim ? 0.24f : 0.78f) * Mathf.Clamp01(velocity.magnitude / 4.65f) + spread;

    void FirePlayer()
    {
        bool trigger = automatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
        if (Input.GetKeyDown(KeyCode.R) || (trigger && player.Ammo == 0))
        {
            player.StartReload();
            return;
        }
        if (!trigger || sprint || !player.TryFire()) return;

        var ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = ray.GetPoint(ZeroRange);
        if (FirstHit(ray.origin, ray.direction, 170f, player, out var hit))
            target = hit.point;
        Launch(player, target, Cone, true);

        float stability = (aim ? 0.7f : 1f) * (crouched ? 0.68f : 1f);
        spread = Mathf.Min(2.5f, spread + 0.35f * stability);
        recoilPitch = Mathf.Min(9f, recoilPitch + Random.Range(1.45f, 2.05f) * stability);
        recoilYaw += Random.Range(-0.72f, 0.72f) * stability;
    }

    void Launch(HarborFighter shooter, Vector3 target, float cone, bool friendly)
    {
        Vector3 origin = shooter.Muzzle;
        Vector3 barrel = shooter.Chest;
        Vector3 barrelToMuzzle = origin - barrel;
        if (FirstHit(barrel, barrelToMuzzle.normalized, barrelToMuzzle.magnitude, shooter, out _))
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
        trace.startWidth = 0.022f;
        trace.endWidth = 0.006f;
        trace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trace.receiveShadows = false;
        trace.startColor = friendly ? new Color(1f, 0.79f, 0.34f) : new Color(1f, 0.36f, 0.23f);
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
            shot.Trail.SetPosition(1, Vector3.MoveTowards(next, shot.Position, 2.6f));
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
            int damage = friendly ? Mathf.RoundToInt(Mathf.Lerp(34f, 23f, (shot.Travel - 22f) / 83f)) : 14;
            if (target.IsHeadshot(hit.point)) damage *= 2;
            bool down = target.Damage(damage);
            if (target == player) damageFlash = 0.32f;
            else
            {
                hitFlash = down ? 0.28f : 0.16f;
                if (down)
                {
                    bots.RemoveAll(bot => bot.Fighter == target);
                    eliminated++;
                    Destroy(target.gameObject);
                }
            }
        }
        var spark = new GameObject("Impact").AddComponent<LineRenderer>();
        spark.sharedMaterial = tracerMaterial;
        spark.startColor = target == null ? new Color(1f, 0.79f, 0.49f) : new Color(1f, 0.94f, 0.80f);
        spark.endColor = new Color(1f, 0.78f, 0.5f, 0.1f);
        spark.startWidth = 0.045f;
        spark.endWidth = 0f;
        spark.SetPosition(0, hit.point + hit.normal * 0.012f);
        spark.SetPosition(1, hit.point + hit.normal * 0.29f);
        Destroy(spark.gameObject, 0.075f);
    }

    void SpawnTeam(int team)
    {
        for (int i = 0; i < TeamSize; i++)
        {
            int index = (i * 2 + team) % patrolPoints.Length;
            Vector3 start = patrolPoints[index].position;
            var fighter = Instantiate(opponent, start, Quaternion.identity);
            fighter.name = "Vivi · " + (i + 1 + team * TeamSize).ToString("00");
            fighter.ResetLoadout(90);
            var bot = new Bot { Fighter = fighter, Waypoint = (index + 3) % patrolPoints.Length,
                FireAt = Time.time + Random.Range(0.55f, 1.45f) };
            bots.Add(bot);
            if (fighter.Agent.isOnNavMesh) fighter.Agent.SetDestination(patrolPoints[bot.Waypoint].position);
        }
    }

    void UpdateBots(float dt)
    {
        if (bots.Count == 0 && eliminated == TeamSize)
        {
            if (reinforcementAt == 0f) reinforcementAt = Time.time + 2f;
            if (Time.time >= reinforcementAt) SpawnTeam(1);
        }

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
                if (visible)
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
                        bot.Waypoint = (bot.Waypoint + 1) % patrolPoints.Length;
                        agent.SetDestination(patrolPoints[bot.Waypoint].position);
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
            fighter.Pose(agent.velocity, pose, low, false, dt);

            if (fighter.Ammo == 0) fighter.StartReload();
            if (!visible || now - bot.SeenAt < 0.46f || now < bot.FireAt || !fighter.TryFire()) continue;
            Launch(fighter, player.Chest + velocity * (distance / BulletSpeed * 0.23f),
                agent.velocity.sqrMagnitude > 2f ? 4.4f : 2.9f, false);
            if (++bot.Burst >= 3)
            {
                bot.Burst = 0;
                bot.FireAt = now + Random.Range(1.05f, 1.85f);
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
            if (distance > 16f || distance < 1.8f) continue;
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

    void OnGUI()
    {
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Color.white } };
        heading ??= new GUIStyle(label) { fontSize = 42, fontStyle = FontStyle.Bold };
        centered ??= new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
        float s = Mathf.Clamp(Screen.height / 800f, 0.55f, 2f);
        var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float w = Screen.width / s, h = Screen.height / s;

        if (phase == Phase.Title)
        {
            float left = w * 0.065f;
            float top = h * 0.29f;
            Panel(new Rect(left - 17f, top - 12f, 374f, 209f));
            GUI.Label(new Rect(left, top, 330f, 27f), "THIRD-PERSON SHOOTER", label);
            GUI.Label(new Rect(left, top + 25f, 340f, 59f), "Harbor District", heading);
            GUI.Label(new Rect(left, top + 104f, 345f, 27f), "Enter / Click  ·  Start patrol", label);
            GUI.Label(new Rect(left, top + 142f, 350f, 32f), "WASD  Move    RMB  ADS    LMB  Fire", label);
            GUI.Label(new Rect(left, h - 44f, 380f, 27f), "Animations  © UTJ/UCL", label);
        }
        else
        {
            Panel(new Rect(22f, 22f, 222f, 68f));
            GUI.Label(new Rect(35f, 28f, 195f, 25f), "HEALTH  " + player.Health, label);
            RectFill(new Rect(35f, 55f, 195f, 4f), new Color(0.31f, 0.4f, 0.46f));
            RectFill(new Rect(35f, 55f, 195f * player.Health / 100f, 4f), new Color(0.42f, 0.89f, 0.83f));
            GUI.Label(new Rect(35f, 61f, 202f, 23f), "Opponents  " + (OppositionCount - eliminated), label);

            Panel(new Rect(w - 240f, h - 99f, 218f, 76f));
            GUI.Label(new Rect(w - 225f, h - 92f, 191f, 27f),
                "HBR-30   ·   " + (automatic ? "AUTO" : "SEMI"), label);
            GUI.Label(new Rect(w - 225f, h - 67f, 197f, 31f),
                player.Reloading ? "Reloading" : player.Ammo.ToString("00") + "  /  " + player.Reserve, label);
            if (player.Reloading)
                RectFill(new Rect(w - 225f, h - 40f, 185f * player.ReloadProgress, 3f), new Color(0.43f, 0.9f, 0.82f));
            if (phase == Phase.Play)
            {
                DrawReticle(w / 2f, h / 2f);
                if (reinforcementAt > Time.time && bots.Count == 0)
                    GUI.Label(new Rect(w / 2f - 130f, 40f, 260f, 30f), "Reinforcements incoming", centered);
                if (damageFlash > 0f)
                {
                    Color warn = new Color(0.95f, 0.29f, 0.23f, damageFlash * 1.25f);
                    RectFill(new Rect(0f, 0f, w, 5f), warn);
                    RectFill(new Rect(0f, h - 5f, w, 5f), warn);
                }
            }
            else
            {
                Panel(new Rect(w / 2f - 196f, h / 2f - 71f, 392f, 142f));
                string status = phase == Phase.Win ? "District secured" : phase == Phase.Lose ? "Patrol down" : "Paused";
                GUI.Label(new Rect(w / 2f - 192f, h / 2f - 54f, 384f, 40f), status, centered);
                string help = phase == Phase.Pause
                    ? "Esc  Resume    R  Reload    V  Fire mode\nC  Crouch    Q  Shoulder    Shift  Sprint"
                    : "Enter / Click  ·  Patrol again";
                GUI.Label(new Rect(w / 2f - 192f, h / 2f - 12f, 384f, 62f), help, centered);
            }
        }

        GUI.matrix = matrix;
    }

    void DrawReticle(float x, float y)
    {
        float gap = 4f + Cone * 3f;
        Color ink = new Color(0.96f, 0.99f, 1f, 0.91f);
        if (aim) RectFill(new Rect(x - 1f, y - 1f, 2f, 2f), new Color(1f, 0.43f, 0.24f));
        else if (!sprint)
        {
            RectFill(new Rect(x - gap - 7f, y - 0.6f, 7f, 1.2f), ink);
            RectFill(new Rect(x + gap, y - 0.6f, 7f, 1.2f), ink);
            RectFill(new Rect(x - 0.6f, y - gap - 7f, 1.2f, 7f), ink);
            RectFill(new Rect(x - 0.6f, y + gap, 1.2f, 7f), ink);
        }
        if (hitFlash <= 0f) return;
        var previous = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, new Vector2(x, y));
        Color hit = hitFlash > 0.16f ? new Color(1f, 0.48f, 0.31f) : ink;
        RectFill(new Rect(x - 15f, y - 1f, 8f, 2f), hit);
        RectFill(new Rect(x + 7f, y - 1f, 8f, 2f), hit);
        RectFill(new Rect(x - 1f, y - 15f, 2f, 8f), hit);
        RectFill(new Rect(x - 1f, y + 7f, 2f, 8f), hit);
        GUI.matrix = previous;
    }

    static void Panel(Rect rect) => RectFill(rect, new Color(0.031f, 0.064f, 0.089f, 0.87f));

    static void RectFill(Rect rect, Color color)
    {
        Color before = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = before;
    }
}
