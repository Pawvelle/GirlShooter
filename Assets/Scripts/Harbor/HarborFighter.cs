using UnityEngine;
using UnityEngine.AI;

public sealed class HarborFighter : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] HarborHound hound;
    [SerializeField] Transform rifle;
    [SerializeField] Transform muzzle;
    [SerializeField] Transform rightGrip;
    [SerializeField] Transform leftGrip;
    [SerializeField] Light muzzleLight;
    [SerializeField] ParticleSystem muzzleFlash;
    [SerializeField] ParticleSystem shellEject;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip shotClip;
    [SerializeField] AudioClip reloadClip;
    [SerializeField] Transform magazineMesh;

    static readonly int ForwardHash = Animator.StringToHash("Forward");
    static readonly int SideHash = Animator.StringToHash("Side");
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int CrouchedHash = Animator.StringToHash("Crouched");
    static readonly int SprintingHash = Animator.StringToHash("Sprinting");
    static readonly int AimingHash = Animator.StringToHash("Aiming");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
    static readonly int SlidingHash = Animator.StringToHash("Sliding");
    static readonly int DeadHash = Animator.StringToHash("Dead");
    static readonly int DodgeHash = Animator.StringToHash("Dodge");
    static readonly int DodgeXHash = Animator.StringToHash("DodgeX");
    static readonly int DodgeZHash = Animator.StringToHash("DodgeZ");
    static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

    public const int Capacity = 30;
    public const float FireInterval = 0.095f;
    public const float ReloadDuration = 1.55f;

    public NavMeshAgent Agent { get; private set; }
    public bool IsMechanical => hound != null;
    public Vector3 Muzzle => muzzle.position;
    public Vector3 Sight => rifle.TransformPoint(new Vector3(0f, 0.068f, 0.07f));
    public Quaternion RifleRotation => rifle.rotation;
    public float StandingEyeHeight => headHeight + .055f;
    public Vector3 Chest => hound != null ? hound.Center : transform.position + Vector3.up * (shoulderHeight - .16f - StanceDrop);
    public Vector3 Eye => hound != null ? hound.Eye : head != null ? head.position + Vector3.up * 0.078f : transform.position + Vector3.up * (headHeight + .03f - StanceDrop);
    public int Health { get; private set; }
    public int Footfalls { get; private set; }
    public bool SupportingSole(bool left) => !IsDead && Health > 0 && feetGrounded && trackingSteps && sideStepBlend > .78f && left != leftSwing;
    public int MaxHealth { get; private set; }
    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool Reloading => reloadLeft > 0f;
    public bool IsDead { get; private set; }
    public float ReloadProgress => 1f - reloadLeft / ReloadDuration;
    public float NextShot { get; private set; }

    float reloadLeft;
    float kick;
    float lightTime;
    const float CrouchKneelDrop = 0.42f;
    const float CrouchWalkDrop = 0.22f;
    const float SlideDrop = 0.40f;
    bool crouched, sliding;
    float headHeight, shoulderHeight, rifleScale;
    float CrouchDrop => Mathf.Lerp(CrouchKneelDrop, CrouchWalkDrop, crouchMove);
    float StanceDrop => sliding ? SlideDrop : crouched ? CrouchDrop : 0f;

    Vector3 magazineHome;
    Transform hips, spine, chest, upperChest, neck, head, weaponShoulder;
    Quaternion animatedLocalSpine, animatedLocalChest, animatedLocalUpperChest, animatedLocalNeck, animatedLocalHead;
    CapsuleCollider botCollider;
    HarborArm rightArm, leftArm;

    float reloadGrip;
    float readyStance = .55f, runStance, slideStance, crouchStance, crouchMove, strideSide, strideForward, combatSprint;
    float lastAimYaw, lastAimPitch, swayYaw, swayPitch, landDip, landVel;
    float headPitch, nextBlink, hitFlash;
    float accelPitch, accelBank, airPitch, upperLayerWeight = 0.86f, deadFade = 1f, deadTime;
    Quaternion cachedWeaponAim = Quaternion.identity, cachedWeaponRot = Quaternion.identity;
    float cachedRaise, cachedLower;
    Vector3 prevLocalVel;
    Vector3 groundMotion;
    bool stabilizeFeet;
    Vector3 supportBias, biasVelocity;
    float stridePhase;
    float sideStepBlend, stepTime, stepDuration;
    Vector3 leftPlant, rightPlant, liftFrom, landAt;
    bool trackingSteps, leftSwing;
    float bodyShift, restWeight, lateralGrace;
    bool feetGrounded;
    FootPlant leftFoot, rightFoot;

    struct FootPlant
    {
        public Vector3 PreviousLocal, Anchor;
        public float Weight;
        public bool Sampled, Locked;
    }
    Vector3 gaitOffset;
    float downTime;
    SkinnedMeshRenderer faceMesh;
    SkinnedMeshRenderer[] allRenderers;
    MaterialPropertyBlock flashBlock;
    int blink = -1;
    int focus = -1;
    Vector3 downDirection;
    Quaternion downStart;

    public void Configure(Animator rig, Transform weapon, Transform barrel, Transform gripA,
        Transform gripB, Light flashLight, ParticleSystem flash, AudioSource source, AudioClip shot,
        AudioClip reload, Transform magazine, ParticleSystem casings = null)
    {
        animator = rig;
        rifle = weapon;
        muzzle = barrel;
        rightGrip = gripA;
        leftGrip = gripB;
        muzzleLight = flashLight;
        muzzleFlash = flash;
        shellEject = casings;
        audioSource = source;
        shotClip = shot;
        reloadClip = reload;
        magazineMesh = magazine;
    }

    public void ConfigureMechanical(HarborHound body, Transform mount, Transform barrel,
        Light flashLight, ParticleSystem flash, AudioSource sound, AudioClip shot, AudioClip reload, Transform battery)
    {
        hound = body;
        Configure(null, mount, barrel, null, null, flashLight, flash, sound, shot, reload, battery);
    }

    void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        magazineHome = magazineMesh.localPosition;
        flashBlock = new MaterialPropertyBlock();

        if (hound != null)
        {
            ResetLoadout(90);
            return;
        }

        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        head = animator.GetBoneTransform(HumanBodyBones.Head);

        if (spine != null) animatedLocalSpine = spine.localRotation;
        if (chest != null) animatedLocalChest = chest.localRotation;
        if (upperChest != null) animatedLocalUpperChest = upperChest.localRotation;
        if (neck != null) animatedLocalNeck = neck.localRotation;
        if (head != null) animatedLocalHead = head.localRotation;

        weaponShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        headHeight = head.position.y - transform.position.y;
        shoulderHeight = weaponShoulder.position.y - transform.position.y;
        rifleScale = 0.96f * Mathf.Clamp(shoulderHeight / 1.40f, 0.85f, 1.05f);
        rifle.localScale = Vector3.one * rifleScale;

        botCollider = GetComponent<CapsuleCollider>();
        FitBotCollider();
        rightArm = new HarborArm(animator, false);
        leftArm = new HarborArm(animator, true);
        allRenderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        FindFaceControls();
        ResetLoadout(150);
    }

    void FindFaceControls()
    {
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = renderer.sharedMesh;
            if (mesh == null) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (name.EndsWith("_EYE_Close", System.StringComparison.Ordinal)) blink = i;
                if (name.EndsWith("_BRW_Angry", System.StringComparison.Ordinal)) focus = i;
            }
            if (blink >= 0)
            {
                faceMesh = renderer;
                break;
            }
            focus = -1;
        }
        nextBlink = Time.time + Random.Range(1.4f, 3.5f);
    }

    void AddExpression()
    {
        if (faceMesh == null) return;
        const float blinkDuration = .145f;
        float elapsed = Time.time - nextBlink;
        if (elapsed > blinkDuration)
        {
            nextBlink = Time.time + Random.Range(2.4f, 5.1f);
            elapsed = -1f;
        }
        float closure = elapsed < 0f ? 0f : Mathf.Sin(Mathf.PI * elapsed / blinkDuration);
        faceMesh.SetBlendShapeWeight(blink, closure * 100f);
        if (focus >= 0)
            faceMesh.SetBlendShapeWeight(focus, 18f + Mathf.Max(kick * 18f, reloadGrip * 10f));
    }

    public void ResetLoadout(int reserve, int health = 100)
    {
        MaxHealth = Health = health;
        Footfalls = 0;
        Ammo = Capacity;
        Reserve = reserve;
        reloadLeft = 0f;
        reloadGrip = 0f;
        NextShot = 0f;
        kick = headPitch = runStance = slideStance = crouchStance = crouchMove = strideSide = strideForward = combatSprint = hitFlash = 0f;
        accelPitch = accelBank = airPitch = 0f;
        cachedRaise = cachedLower = 0f;
        cachedWeaponAim = cachedWeaponRot = transform.rotation;
        prevLocalVel = groundMotion = Vector3.zero;
        leftFoot = rightFoot = default;
        trackingSteps = false;
        supportBias = biasVelocity = Vector3.zero;
        stridePhase = 0f;
        sideStepBlend = bodyShift = restWeight = lateralGrace = 0f;
        upperLayerWeight = 0.86f;
        deadFade = 1f;
        deadTime = 0f;
        IsDead = false;
        if (animator != null)
        {
            animator.SetBool(DeadHash, false);
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 0.86f);
        }
        sliding = crouched = false;
        swayYaw = swayPitch = landDip = landVel = 0f;
        readyStance = .55f;
        gaitOffset = Vector3.zero;
        lightTime = 0f;
        muzzleLight.enabled = false;
        magazineMesh.localPosition = magazineHome;
        audioSource.Stop();
        muzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (shellEject != null) shellEject.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ApplyHitFlash(0f);
    }

    public void UseAlternatePalette()
    {
        if (hound != null) hound.AlternatePaint();
    }

    public void KnockDown(Vector3 direction)
    {
        if (Agent != null) Agent.enabled = false;
        if (hound != null)
        {
            foreach (var part in GetComponentsInChildren<Collider>()) part.enabled = false;
        }
        else
        {
            if (botCollider != null) botCollider.enabled = false;
            animator.enabled = false;
        }
        downDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        downStart = transform.rotation;
        Destroy(gameObject, 4.5f);
    }

    public bool Damage(int amount)
    {
        Health = Mathf.Max(0, Health - amount);
        hitFlash = 1f;
        if (hound != null) hound.FlashDamage();
        return Health == 0;
    }

    public bool IsHeadshot(RaycastHit impact)
    {
        if (hound != null) return hound.IsWeakPoint(impact.collider);
        return head != null && impact.point.y >= head.position.y - .018f;
    }

    public bool StartReload()
    {
        if (Reloading || Ammo == Capacity || Reserve == 0) return false;
        reloadLeft = ReloadDuration;
        if (reloadClip != null) audioSource.PlayOneShot(reloadClip, 0.7f);
        return true;
    }

    public bool TryFire()
    {
        if (Time.time < NextShot || Reloading || Ammo == 0) return false;
        Ammo--;
        NextShot = Time.time + FireInterval;
        kick = 1f;
        lightTime = 0.042f;
        muzzleLight.enabled = true;
        muzzleFlash.Emit(7);
        if (shellEject != null) shellEject.Emit(1);
        if (shotClip != null)
        {
            audioSource.pitch = Random.Range(0.95f, 1.05f);
            audioSource.PlayOneShot(shotClip, 0.82f);
        }
        return true;
    }

    public void TriggerDeath()
    {
        if (IsDead) return;
        IsDead = true;
        deadTime = 0f;
        reloadLeft = 0f;
        reloadGrip = 0f;
        crouched = sliding = false;
        lightTime = 0f;
        if (muzzleLight != null) muzzleLight.enabled = false;
        if (animator != null) animator.SetBool(DeadHash, true);
    }

    public void TriggerDodge(float localX, float localZ)
    {
        if (animator == null) return;
        animator.SetFloat(DodgeXHash, localX);
        animator.SetFloat(DodgeZHash, localZ);
        animator.SetTrigger(DodgeHash);
    }

    public void NotifyLand(float impactSpeed)
    {
        landVel = -Mathf.Clamp(impactSpeed * 0.012f, 0.02f, 0.09f);
    }

    public void Pose(Vector3 velocity, Quaternion aim, bool low, bool sprint, float dt,
        bool aiming = false, bool grounded = true, float verticalSpeed = 0f, bool firing = false, bool slidingNow = false)
    {
        if (hound != null)
        {
            StepMechanicalPose(velocity, aim, low, dt);
            return;
        }
        if (IsDead)
        {
            deadTime += dt;
            deadFade = Mathf.MoveTowards(deadFade, 0f, dt * 3.8f);
            upperLayerWeight = Mathf.MoveTowards(upperLayerWeight, 0f, dt * 6.5f);
            if (animator.layerCount > 1) animator.SetLayerWeight(1, upperLayerWeight);
            animator.SetFloat(ForwardHash, 0f, 0.1f, dt);
            animator.SetFloat(SideHash, 0f, 0.1f, dt);
            animator.SetFloat(SpeedHash, 0f, 0.1f, dt);
            animator.SetFloat(CrouchedHash, 0f);
            animator.SetBool(SlidingHash, false);
            animator.SetBool(GroundedHash, true);
            animator.SetBool(DeadHash, true);
            lightTime = 0f;
            if (muzzleLight != null) muzzleLight.enabled = false;
            return;
        }
        if (crouched != low || sliding != slidingNow)
        {
            crouched = low;
            sliding = slidingNow;
            FitBotCollider();
        }

        // Convert world velocity into normalized directional animator signals
        Vector3 localVelocity = transform.InverseTransformDirection(velocity);
        float normScale = sprint ? 6.6f : 5.4f;
        float fwdParam = localVelocity.z / normScale;
        float sideParam = localVelocity.x / 2.97f;
        groundMotion = velocity;
        feetGrounded = grounded && !low && !slidingNow;
        restWeight = Mathf.MoveTowards(restWeight,feetGrounded && velocity.sqrMagnitude < .09f ? 1f : 0f,dt*9f);
        stabilizeFeet = Agent == null && grounded && !low && !slidingNow &&
            Mathf.Abs(localVelocity.x) > 1.15f && Mathf.Abs(localVelocity.x) > Mathf.Abs(localVelocity.z) * .7f;
        if (sprint && !firing && localVelocity.z > 4.2f)
            fwdParam = Mathf.Lerp(1.0f, 1.45f, Mathf.InverseLerp(4.2f, 6.6f, localVelocity.z));

        float sideDominance = Mathf.InverseLerp(.50f, .94f,
            Mathf.Abs(localVelocity.x) / Mathf.Max(.01f, localVelocity.magnitude));
        float desiredStep = stabilizeFeet ? sideDominance * Mathf.InverseLerp(.65f, 2.4f, localVelocity.magnitude) : 0f;
        if (desiredStep > .78f) lateralGrace = .105f;
        else lateralGrace = Mathf.Max(0,lateralGrace-dt);
        if (feetGrounded && lateralGrace > 0f && Mathf.Abs(localVelocity.z) < .85f)
            desiredStep = Mathf.Max(desiredStep,sideStepBlend);
        sideStepBlend = Mathf.MoveTowards(sideStepBlend, desiredStep, dt * 8f);

        animator.SetFloat(ForwardHash, Mathf.Clamp(fwdParam, -1.2f, 1.45f), 0.065f, dt);
        animator.SetFloat(SideHash, Mathf.Clamp(sideParam, -1.1f, 1.1f)*Mathf.Lerp(1f,.48f,sideStepBlend), 0.052f, dt);
        animator.SetFloat(SpeedHash, localVelocity.magnitude, 0.10f, dt);
        animator.SetFloat(CrouchedHash, low ? 1f : 0f, 0.12f, dt);
        animator.SetFloat(SprintingHash, (sprint && !firing && !slidingNow) ? 1f : 0f, 0.10f, dt);
        animator.SetFloat(AimingHash, aiming ? 1f : 0f, 0.08f, dt);
        animator.SetBool(GroundedHash, grounded);
        animator.SetFloat(VerticalSpeedHash, verticalSpeed);
        animator.SetBool(SlidingHash, slidingNow);

        float safeDt = Mathf.Max(0.0001f, dt);
        Vector3 accel = (localVelocity - prevLocalVel) / safeDt;
        prevLocalVel = localVelocity;
        float momResp = 1f - Mathf.Exp(-10f * dt);
        accelPitch = Mathf.Lerp(accelPitch, Mathf.Clamp(accel.z * 0.28f, -5.5f, 5.5f), momResp);
        accelBank = Mathf.Lerp(accelBank, Mathf.Clamp(-accel.x * 0.27f, -6.5f, 6.5f), momResp);
        airPitch = Mathf.Lerp(airPitch, grounded ? 0f : Mathf.Clamp(-verticalSpeed * 1.35f, -7f, 8f), momResp);
        crouchMove = Mathf.Lerp(crouchMove, Mathf.Clamp01(localVelocity.magnitude / 2.2f), 1f - Mathf.Exp(-12f * dt));

        float targetLayerW = (!grounded || (sprint && !firing && !aiming && !Reloading && !slidingNow)) ? 0.62f : 0.90f;
        upperLayerWeight = Mathf.Lerp(upperLayerWeight, targetLayerW, momResp);
        if (animator.layerCount > 1) animator.SetLayerWeight(1, upperLayerWeight);

        if (reloadLeft > 0f)
        {
            reloadLeft = Mathf.Max(0f, reloadLeft - dt);
            float progress = ReloadProgress;
            reloadGrip = Ease(0.05f, 0.22f, progress) * (1f - Ease(0.76f, 0.98f, progress));
            float extraction = Ease(0.22f, 0.45f, progress) * (1f - Ease(0.55f, 0.76f, progress));
            magazineMesh.localPosition = magazineHome + new Vector3(0f, -0.145f, -0.022f) * extraction;
            aim *= Quaternion.Euler(11f * reloadGrip, -7f * reloadGrip, -18f * reloadGrip);
            if (!Reloading)
            {
                int loaded = Mathf.Min(Capacity - Ammo, Reserve);
                Ammo += loaded;
                Reserve -= loaded;
                magazineMesh.localPosition = magazineHome;
            }
        }

        kick = Mathf.MoveTowards(kick, 0f, dt * 11f);
        if (hitFlash > 0f)
        {
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 5.5f);
            ApplyHitFlash(hitFlash);
        }
        lightTime -= dt;
        if (lightTime <= 0f) muzzleLight.enabled = false;

        // Spring-damper landing dip & weapon turn inertia sway
        Vector3 aimEul = aim.eulerAngles;
        float dy = Mathf.DeltaAngle(lastAimYaw, aimEul.y) / safeDt;
        float dp = Mathf.DeltaAngle(lastAimPitch, aimEul.x) / safeDt;
        lastAimYaw = aimEul.y;
        lastAimPitch = aimEul.x;
        float swayResp = 1f - Mathf.Exp(-14f * dt);
        swayYaw = Mathf.Lerp(swayYaw, Mathf.Clamp(dy * 0.025f, -5.5f, 5.5f), swayResp);
        swayPitch = Mathf.Lerp(swayPitch, Mathf.Clamp(dp * 0.022f, -4.5f, 4.5f), swayResp);
        landVel += (-landDip * 140f - landVel * 16f) * dt;
        landDip += landVel * dt;

        float response = 1f - Mathf.Exp(-15f * dt);
        readyStance = Mathf.Lerp(readyStance, aiming ? 1f : (firing ? 0.84f : 0.52f), response);
        // Low-ready tactical sprint disengages immediately if the player fires or slides
        bool lowReadySprint = sprint && !firing && !aiming && !Reloading && !slidingNow;
        runStance = Mathf.Lerp(runStance, lowReadySprint ? 1f : 0f, 1f - Mathf.Exp(-18f * dt));
        slideStance = Mathf.Lerp(slideStance, slidingNow ? 1f : 0f, 1f - Mathf.Exp(-16f * dt));
        crouchStance = Mathf.Lerp(crouchStance, low ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
        combatSprint = Mathf.Lerp(combatSprint, (sprint && firing && !slidingNow) ? 1f : 0f, response);
        strideSide = Mathf.Lerp(strideSide, sideParam, response);
        strideForward = Mathf.Lerp(strideForward, Mathf.Clamp(localVelocity.z / 5.4f, -1f, 1f), response);

        stridePhase = Mathf.Repeat(stridePhase + dt * Mathf.Lerp(6f, 11.8f, Mathf.Clamp01(velocity.magnitude / 6.85f)), 2f * Mathf.PI);
        float looseness = (1f - readyStance * .72f) * (1f - slideStance * 0.7f);
        float moveMag = Mathf.Clamp01(localVelocity.magnitude / 5.5f) * (1f - slideStance);
        gaitOffset = new Vector3(
            Mathf.Sin(stridePhase) * (strideSide * 0.018f + moveMag * 0.006f),
            Mathf.Cos(stridePhase * 2f) * moveMag * 0.011f + landDip,
            0f) * looseness;

        // Subtle figure-8 idle breathing sway
        float breathX = Mathf.Sin(Time.time * 1.45f) * 0.0022f * (1f - readyStance * 0.55f);
        float breathY = Mathf.Sin(Time.time * 2.90f) * 0.0014f * (1f - readyStance * 0.55f);
        gaitOffset += new Vector3(breathX, breathY, 0f);

        float drop = Agent == null ? 1.8f : 7.0f;
        Quaternion weaponAim = aim * Quaternion.Euler(
            (1f - readyStance) * drop + runStance * 18f + swayPitch * (1f - readyStance * 0.6f),
            runStance * -22f + swayYaw * (1f - readyStance * 0.6f),
            runStance * -12f + slideStance * -10f + strideSide * looseness * 2.6f - swayYaw * 0.45f);

        float elevation = Vector3.Dot(weaponAim * Vector3.forward, transform.up);
        headPitch = Mathf.Lerp(headPitch, -elevation * 22f, 1f - Mathf.Exp(-16f * dt));
        float raise = Mathf.Max(0f, elevation);
        float lower = Mathf.Max(0f, -elevation);
        Quaternion weaponRot = weaponAim * Quaternion.Euler(-kick * 4.5f, 0f, raise * 10f);

        cachedWeaponAim = weaponAim;
        cachedWeaponRot = weaponRot;
        cachedRaise = raise;
        cachedLower = lower;

        PlaceRifleRelativeToHead();
    }

    void PlaceRifleRelativeToHead()
    {
        if (rifle == null) return;
        Vector3 headLocal = head != null
            ? transform.InverseTransformPoint(head.position)
            : new Vector3(0f, headHeight - StanceDrop, 0f);
        Vector3 shoulder = transform.InverseTransformPoint(weaponShoulder.position);
        float anchorY = Mathf.Lerp(shoulder.y + .025f, headLocal.y - .092f, readyStance)
            - runStance * .086f;
        float anchorZ = shoulder.z + .028f + cachedRaise * .037f + reloadGrip * .022f
            + runStance * .053f + slideStance * .045f;
        Vector3 stock = transform.TransformPoint(new Vector3(
            Mathf.Lerp(.132f, shoulder.x, .47f) + cachedRaise * .025f - cachedLower * .018f,
            anchorY, anchorZ) + gaitOffset);
        Vector3 receiver = stock + cachedWeaponRot * (new Vector3(0f, .008f, .225f) * rifleScale);
        rifle.SetPositionAndRotation(receiver - cachedWeaponAim * Vector3.forward * (kick * 0.033f), cachedWeaponRot);
    }

    void ApplyHitFlash(float amount)
    {
        if (allRenderers == null) return;
        for (int r = 0; r < allRenderers.Length; r++)
        {
            var ren = allRenderers[r];
            if (ren == null) continue;
            var mats = ren.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null || !mats[m].HasProperty(HitFlashId)) continue;
                ren.GetPropertyBlock(flashBlock, m);
                flashBlock.SetFloat(HitFlashId, amount);
                ren.SetPropertyBlock(flashBlock, m);
            }
        }
    }

    void StepMechanicalPose(Vector3 velocity, Quaternion aim, bool low, float dt)
    {
        if (Reloading)
        {
            reloadLeft = Mathf.Max(0f, reloadLeft - dt);
            float cycle = Mathf.Sin(Mathf.PI * ReloadProgress);
            magazineMesh.localPosition = magazineHome + Vector3.up * (cycle * .083f);
            if (!Reloading)
            {
                int loaded = Mathf.Min(Capacity - Ammo, Reserve);
                Ammo += loaded;
                Reserve -= loaded;
                magazineMesh.localPosition = magazineHome;
            }
        }
        kick = Mathf.MoveTowards(kick, 0f, dt * 10f);
        lightTime -= dt;
        if (lightTime <= 0f) muzzleLight.enabled = false;
        hound.Pose(velocity, aim, kick, low, dt);
    }

    static float Ease(float start, float end, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

    void LateUpdate()
    {
        if (Health == 0 && Agent != null)
        {
            downTime += Time.deltaTime;
            transform.rotation = Quaternion.AngleAxis(Mathf.SmoothStep(0f, 78f, downTime / .42f),
                Vector3.Cross(Vector3.up, downDirection)) * downStart;
            muzzleLight.enabled = false;
            return;
        }
        if (hound != null) return;
        if (IsDead)
        {
            // Drive physical hips vertical descent cleanly in sync with 2-phase animation (applyRootMotion=false)
            // Phase 1 (0..0.55s): knees drop onto asphalt (~0.39m drop); Phase 2 (0.55..1.25s): body collapses cleanly onto road
            if (hips != null)
            {
                float p1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.52f, deadTime));
                float p2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.54f, 1.25f, deadTime));
                float hipDrop = p1 * 0.39f + p2 * 0.23f;
                Vector3 hp = hips.position;
                hp.y = Mathf.Max(transform.position.y + 0.16f, hp.y - hipDrop);
                hips.position = hp;
            }
            if (rifle != null)
            {
                float groundDrop = Mathf.Lerp(0.06f, 0.92f, 1f - deadFade);
                Vector3 groundSpot = transform.TransformPoint(new Vector3(0.32f, Mathf.Max(0.07f, 0.88f - groundDrop), 0.36f));
                Quaternion flatRot = transform.rotation * Quaternion.Euler(4f, 65f, 86f * (1f - deadFade));
                rifle.SetPositionAndRotation(Vector3.Lerp(rifle.position, groundSpot, 0.25f),
                    Quaternion.Slerp(rifle.rotation, flatRot, 0.25f));
            }
            return;
        }

        // Restore animator local rotations, then apply cumulative forward-ready spine & head deltas parent-to-child
        if (spine != null) spine.localRotation = animatedLocalSpine;
        if (chest != null) chest.localRotation = animatedLocalChest;
        if (upperChest != null) upperChest.localRotation = animatedLocalUpperChest;
        if (neck != null) neck.localRotation = animatedLocalNeck;
        if (head != null) head.localRotation = animatedLocalHead;

        // Counter-rotate upper torso & head when diagonally running left/right, plus crouch cover hunch, jump lean, breathing & landing compression
        float breathCycle = Mathf.Sin(Time.time * 1.85f) * 1.4f;
        float yawTwist = 10f - readyStance * 3f - reloadGrip * 7f + runStance * 6f - slideStance * 4f - strideSide * 23f;
        float headYawCounter = -strideSide * 10f;
        float pitchBend = 2.0f + readyStance * 3.0f + runStance * 6.0f + Mathf.Max(0f, strideForward) * 2.5f
            + crouchStance * 12.5f + slideStance * 2.5f + airPitch + landDip * 85f + breathCycle - kick * 3.2f + accelPitch * 0.45f;
        float bank = -strideSide * (2.0f + runStance * 3.0f) + accelBank * 0.55f - crouchStance * 3.5f;
        float headCrouchComp = -crouchStance * 8.0f;

        if (spine != null)
            spine.rotation = Quaternion.AngleAxis(pitchBend * 0.25f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.22f, transform.up) * spine.rotation;
        if (chest != null)
            chest.rotation = Quaternion.AngleAxis(pitchBend * 0.35f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.34f, transform.up) * chest.rotation;
        if (upperChest != null)
            upperChest.rotation = Quaternion.AngleAxis(bank, transform.forward)
                * Quaternion.AngleAxis(pitchBend * 0.40f + (headPitch + headCrouchComp) * 0.22f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.44f, transform.up) * upperChest.rotation;
        if (neck != null)
            neck.rotation = Quaternion.AngleAxis((headPitch + headCrouchComp) * 0.30f, transform.right) * neck.rotation;
        if (head != null)
            head.rotation = Quaternion.AngleAxis((headPitch + headCrouchComp) * 0.48f, transform.right)
                * Quaternion.AngleAxis(headYawCounter, transform.up) * head.rotation;

        AddExpression();
        PlaceRifleRelativeToHead();
        // Last-mile reach after the spine and shoulders have taken their animated pose.
        rifle.position += leftArm.KeepGripInReach(leftGrip.position) * (1f - reloadGrip);
        rifle.position += rightArm.KeepGripInReach(rightGrip.position);

        float tilt = Vector3.Dot(rifle.forward, transform.up);
        float raised = Mathf.Clamp01(tilt * 1.5f);

        Vector3 outRight = transform.TransformDirection(new Vector3(0.66f + .55f * raised, -.98f + .18f * raised, -.24f));
        Vector3 outLeft = transform.TransformDirection(new Vector3(-.47f - .13f * raised, -.98f, -.20f));
        Vector3 trigger = rightGrip.position + rifle.TransformVector(Vector3.right * (0.008f * raised));
        rightArm.Place(trigger, rightGrip.rotation, outRight, 1f);

        Vector3 magazineGrip = rifle.TransformPoint(magazineMesh.localPosition + new Vector3(-0.045f, -0.01f, -0.048f));
        Vector3 detour = rifle.TransformVector(new Vector3(-0.052f, -0.085f, 0f)) *
            (4f * reloadGrip * (1f - reloadGrip));
        Vector3 foregrip = leftGrip.position;
        Vector3 support = Vector3.Lerp(foregrip, magazineGrip, reloadGrip) + detour;
        Quaternion supportingPalm = leftGrip.rotation;
        Quaternion palm = Quaternion.Slerp(supportingPalm, rifle.rotation * Quaternion.Euler(-4f, 10f, -14f), reloadGrip);
        leftArm.Place(support, palm, outLeft, 1f - 2.4f * reloadGrip * (1f - reloadGrip));
    }

    void FitBotCollider()
    {
        if (botCollider == null) return;
        botCollider.height = headHeight + 0.14f - StanceDrop;
        botCollider.center = Vector3.up * (botCollider.height * 0.5f);
    }

    void OnAnimatorIK(int layer)
    {
        if (layer != 0) return;
        if (spine != null) animatedLocalSpine = spine.localRotation;
        if (chest != null) animatedLocalChest = chest.localRotation;
        if (upperChest != null) animatedLocalUpperChest = upperChest.localRotation;
        if (neck != null) animatedLocalNeck = neck.localRotation;
        if (head != null) animatedLocalHead = head.localRotation;
        rightArm?.CaptureClavicleRest();
        leftArm?.CaptureClavicleRest();

        bool locomotion = !IsDead && !animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).IsName("StandLocomotion");
        if (locomotion && (sideStepBlend > .02f || trackingSteps && stepTime < stepDuration))
        {
            StepAcross();
            leftFoot = rightFoot = default;
            return;
        }
        trackingSteps = false;
        supportBias = biasVelocity = Vector3.zero;
        bodyShift = 0f;
        // During a forward run retain the source clip's flight and toe-off, then catch the support foot.
        // A runner loads the hip over the supporting leg, with an extra dip under braking.
        float run = Mathf.InverseLerp(1.8f, 5.6f, Vector3.Dot(groundMotion,transform.forward));
        if (locomotion && run > 0f)
        {
            float lift = animator.GetIKPosition(AvatarIKGoal.LeftFoot).y - animator.GetIKPosition(AvatarIKGoal.RightFoot).y;
            float compression = Mathf.Clamp01(-accelPitch / 4.5f);
            animator.bodyPosition += run * (transform.right*Mathf.Clamp(lift*.24f,-.047f,.047f)
                + transform.forward*(.035f-compression*.058f) - Vector3.up*(.024f+compression*.042f));
        }
        bool support = locomotion && !sliding && !crouched && groundMotion.sqrMagnitude > 1.2f;
        StabilizeFoot(AvatarIKGoal.LeftFoot, ref leftFoot, support);
        StabilizeFoot(AvatarIKGoal.RightFoot, ref rightFoot, support);
        if (locomotion && feetGrounded && restWeight > 0f)
        {
            animator.bodyPosition -= Vector3.up*(.041f*restWeight);
            SetRestFoot(AvatarIKGoal.LeftFoot,true);
            SetRestFoot(AvatarIKGoal.RightFoot,false);
        }
    }

    void SetRestFoot(AvatarIKGoal goal, bool left)
    {
        Vector3 point = LandingPoint(left,Vector3.zero);
        animator.SetIKPositionWeight(goal,restWeight);
        animator.SetIKPosition(goal,point);
        animator.SetIKRotationWeight(goal,restWeight);
        animator.SetIKRotation(goal,transform.rotation*Quaternion.Euler(0f,left ? -7f : 7f,0f));
    }

    Vector3 LandingPoint(bool left, Vector3 advance)
    {
        Vector3 sole = transform.TransformPoint(new Vector3(left ? -.165f : .165f, 0, left ? .095f : -.095f)) + advance;
        if (Physics.Raycast(sole + Vector3.up * .45f, Vector3.down, out var hit, .9f, 1,
                QueryTriggerInteraction.Ignore)) sole.y = hit.point.y;
        sole.y += (left ? animator.leftFeetBottomHeight : animator.rightFeetBottomHeight) + .010f;
        return sole;
    }

    void StepAcross()
    {
        float dt = Time.deltaTime;
        if (!trackingSteps)
        {
            leftPlant = LandingPoint(true, Vector3.zero);
            rightPlant = LandingPoint(false, Vector3.zero);
            leftSwing = Vector3.Dot(groundMotion, transform.right) > 0f;
            stepTime = stepDuration = 0f;
            trackingSteps = true;
        }
        if (stepTime >= stepDuration)
        {
            leftSwing = !leftSwing;
            float pace = Mathf.InverseLerp(.5f, 2.97f, groundMotion.magnitude);
            float remainder = Mathf.Max(0f, stepTime - stepDuration);
            stepDuration = Mathf.Lerp(.28f,.19f,pace);
            liftFrom = leftSwing ? leftPlant : rightPlant;
            landAt = LandingPoint(leftSwing, groundMotion * (stepDuration * 1.38f));
            stepTime = Mathf.Min(remainder, stepDuration * .5f);
        }
        stepTime += dt;
        if (stepTime >= stepDuration && sideStepBlend > .45f) Footfalls++;
        float t = Mathf.Clamp01(stepTime / stepDuration);
        // Adjust a landing during the first half of a turn. Once descending the foot commits to it.
        bool reversing = Vector3.Dot(groundMotion,landAt-liftFrom) < -.06f;
        if (t < .56f || reversing && t < .85f)
            landAt = Vector3.Lerp(landAt, LandingPoint(leftSwing, groundMotion *
                (stepDuration * (1.38f-t))), 1f - Mathf.Exp(-17f*dt));
        float lift = Mathf.Sin(Mathf.PI*t);
        lift *= lift;
        Vector3 shoe = Vector3.Lerp(liftFrom,landAt,Mathf.SmoothStep(0,1,t));
        shoe.y += lift * Mathf.Min(.115f, Vector3.Distance(liftFrom,landAt)*.22f);
        if (leftSwing) leftPlant = shoe;
        else rightPlant = shoe;
        float supportOffset = Vector3.Dot((leftSwing ? rightPlant : leftPlant)-transform.position,transform.right);
        bodyShift = Mathf.Lerp(bodyShift,Mathf.Clamp(supportOffset,-.09f,.09f)*.70f,1f-Mathf.Exp(-14f*dt));
        // Bring the pelvis over the weight-bearing ankle when a cut leaves it far outside the hips.
        Vector3 support = leftSwing ? rightPlant : leftPlant;
        Vector3 hip = animator.GetBoneTransform(leftSwing ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg).position;
        Vector3 planar = Vector3.ProjectOnPlane(support-hip,Vector3.up);
        float stretch = Mathf.Clamp01((planar.magnitude-.24f)/.35f);
        Vector3 targetBias = transform.right * bodyShift + planar.normalized * (.09f * stretch)
            - Vector3.up * (.108f - .016f * lift + .045f * stretch);
        supportBias = Vector3.SmoothDamp(supportBias, targetBias, ref biasVelocity, .075f, 2.5f, dt);
        animator.bodyPosition += supportBias * sideStepBlend;
        animator.bodyRotation = Quaternion.Slerp(animator.bodyRotation, transform.rotation,
            .62f*sideStepBlend);
        SetCombatFoot(AvatarIKGoal.LeftFoot,leftPlant,-1f,leftSwing ? lift : 0f);
        SetCombatFoot(AvatarIKGoal.RightFoot,rightPlant,1f,leftSwing ? 0f : lift);
    }

    void SetCombatFoot(AvatarIKGoal goal, Vector3 point, float side, float lift)
    {
        animator.SetIKPositionWeight(goal,sideStepBlend);
        animator.SetIKPosition(goal,point);
        animator.SetIKRotationWeight(goal,sideStepBlend*.91f);
        animator.SetIKRotation(goal,transform.rotation*Quaternion.Euler(-9f*lift,side*9f,0));
    }

    void StabilizeFoot(AvatarIKGoal goal, ref FootPlant foot, bool applying)
    {
        Vector3 point = animator.GetIKPosition(goal);
        Vector3 local = transform.InverseTransformPoint(point);
        float dt = Mathf.Max(.0001f, Time.deltaTime);
        Vector3 swing = (local - foot.PreviousLocal) / dt;
        float retreat = Vector3.Dot(transform.TransformDirection(swing), groundMotion.normalized);
        foot.PreviousLocal = local;
        // A planted mocap foot moves against the root. Clear the lock for lift-off,
        // hard turns, and terrain changes so the original swing pose stays intact.
        if (!applying || local.y > .22f || retreat > -.10f ||
            Vector3.Distance(foot.Anchor, point) > .21f)
            foot.Locked = false;
        if (applying && !foot.Locked && foot.Weight < .08f && foot.Sampled &&
            local.y < .15f && swing.y < .48f && retreat < -.55f)
        {
            Footfalls++;
            foot.Anchor = point;
            foot.Locked = true;
        }
        foot.Sampled = applying;
        foot.Weight = Mathf.MoveTowards(foot.Weight, foot.Locked ? .86f : 0f, dt * 19f);
        float weight = applying ? foot.Weight : 0f;
        Vector3 target = Vector3.Lerp(point,foot.Anchor,weight);
        if (applying && feetGrounded && Physics.Raycast(point+Vector3.up*.24f,Vector3.down,
                out var floor,.68f,1,QueryTriggerInteraction.Ignore))
        {
            float height = (goal == AvatarIKGoal.LeftFoot ? animator.leftFeetBottomHeight : animator.rightFeetBottomHeight)+.010f;
            float clearance = point.y-floor.point.y-height;
            target.y = floor.point.y+height+Mathf.Max(0f,clearance)*(1f-weight);
            if (clearance < 0f) weight = 1f;
        }
        animator.SetIKPositionWeight(goal,weight);
        animator.SetIKPosition(goal,target);
    }

    public void ShowModel(bool visible)
    {
        if (animator == null) return;
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = visible;
    }
}
