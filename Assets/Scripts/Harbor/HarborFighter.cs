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
    static readonly int FreeMoveHash = Animator.StringToHash("FreeMove");
    static readonly int FreeSpeedHash = Animator.StringToHash("FreeSpeed");
    static readonly int TurnHash = Animator.StringToHash("Turn");
    static readonly int LocomotionSpeedHash = Animator.StringToHash("LocomotionSpeed");
    static readonly int RunStopHash = Animator.StringToHash("RunStop");
    static readonly int Turn180Hash = Animator.StringToHash("Turn180");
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
    static readonly int HeadForwardId = Shader.PropertyToID("_HeadForward");
    static readonly int HeadRightId = Shader.PropertyToID("_HeadRight");
    static readonly int UseFaceSdfId = Shader.PropertyToID("_UseFaceSDF");

    public const int Capacity = 30;
    public const float FireInterval = 0.095f;
    public const float ReloadDuration = 1.55f;

    public NavMeshAgent Agent { get; private set; }
    public bool IsMechanical => hound != null;
    public bool IsSliding => sliding;
    public bool IsKneeling => crouchStance * (1f - crouchMove) * (1f - slideStance) > 0.25f;
    public Vector3 Muzzle => muzzle.position;
    public Vector3 Sight => rifle.TransformPoint(new Vector3(0f, 0.068f, 0.07f));
    public Quaternion RifleRotation => rifle.rotation;
    public float StandingEyeHeight => headHeight + .055f;
    public Vector3 Chest => hound != null ? hound.Center : transform.position + Vector3.up * (shoulderHeight - .16f - StanceDrop);
    public Vector3 Eye => hound != null ? hound.Eye : head != null ? head.position + Vector3.up * 0.078f : transform.position + Vector3.up * (headHeight + .03f - StanceDrop);
    public int Health { get; private set; }
    public int Footfalls { get; private set; }
    public bool SupportingSole(bool left) => false;
    public int MaxHealth { get; private set; }
    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool Reloading => reloadLeft > 0f;
    public bool IsDead { get; private set; }
    public float ReloadProgress => 1f - reloadLeft / ReloadDuration;

    double nextShot;
    float reloadLeft;
    float kick;
    float kickPos, kickVel, kickPitchPos, kickPitchVel, kickRollPos, kickRollVel;
    float lightTime;
    AudioClip boltAccent, lowAmmoPing;
    const float CrouchKneelDrop = 0.27f;
    const float CrouchWalkDrop = 0.23f;
    const float SlideDrop = 0.56f;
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
    float readyStance = .55f, runStance, freeRunStance, freeMoveBlend, smoothTurnRate, smoothTurnBrake, smoothStartBurst, slideStance, crouchStance, crouchMove, strideSide, strideForward, combatSprint;
    float lastAimYaw, lastAimPitch, swayYaw, swayPitch, landDip, landVel;
    float headPitch, nextBlink, hitFlash;
    float accelPitch, accelBank, airPitch, upperLayerWeight = 0.86f, deadFade = 1f, deadTime;
    Quaternion cachedWeaponAim = Quaternion.identity, cachedWeaponRot = Quaternion.identity;
    float cachedRaise, cachedLower;
    Vector3 prevLocalVel;
    Vector3 groundMotion;
    float stridePhase;
    bool feetGrounded;
    Transform leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg, leftFootBone, rightFootBone, leftToesBone, rightToesBone;
    bool leftFootLifted, rightFootLifted;
    float leftFootCooldown, rightFootCooldown;
    float wallTuck;
    Vector3 gaitOffset;
    float downTime;
    SkinnedMeshRenderer faceMesh;
    SkinnedMeshRenderer[] allRenderers;
    MaterialPropertyBlock flashBlock;
    int blink = -1;
    int focus = -1;
    int faceSkinSlot = -1;
    Vector3 headLocalForward = Vector3.forward;
    Vector3 headLocalRight = Vector3.right;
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
        leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        leftFootBone = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFootBone = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        leftToesBone = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        rightToesBone = animator.GetBoneTransform(HumanBodyBones.RightToes);

        if (spine != null) animatedLocalSpine = spine.localRotation;
        if (chest != null) animatedLocalChest = chest.localRotation;
        if (upperChest != null) animatedLocalUpperChest = upperChest.localRotation;
        if (neck != null) animatedLocalNeck = neck.localRotation;
        if (head != null)
        {
            animatedLocalHead = head.localRotation;
            headLocalForward = head.InverseTransformDirection(transform.forward);
            headLocalRight = head.InverseTransformDirection(transform.right);
        }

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
        if (muzzleLight != null)
        {
            muzzleLight.intensity = 4.2f;
            muzzleLight.range = 3.2f;
        }
        boltAccent = BuildBoltAccentClip();
        lowAmmoPing = BuildLowAmmoPingClip();
        FindFaceControls();
        ResetLoadout(150);
    }

    static AudioClip BuildBoltAccentClip()
    {
        const int rate = 44100;
        var data = new float[Mathf.CeilToInt(rate * 0.065f)];
        var rng = new System.Random(1917);
        float p1 = 0f, p2 = 0f, lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.25f * (n - lp);
            p1 += 2f * Mathf.PI * 1950f / rate;
            p2 += 2f * Mathf.PI * 4420f / rate;
            float dt = Mathf.Max(0f, t - 0.014f);
            float clack = t > 0.014f
                ? (0.48f * Mathf.Sin(p1) + 0.34f * Mathf.Sin(p2) + 0.28f * (n - lp)) * Mathf.Min(dt * 3200f, 1f) * Mathf.Exp(-145f * dt)
                : 0f;
            data[i] = Mathf.Clamp(clack, -0.85f, 0.85f);
        }
        var clip = AudioClip.Create("Bolt carrier snap", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip BuildLowAmmoPingClip()
    {
        const int rate = 44100;
        var data = new float[Mathf.CeilToInt(rate * 0.055f)];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            p1 += 2f * Mathf.PI * 3360f / rate;
            p2 += 2f * Mathf.PI * 5240f / rate;
            float env = Mathf.Min(t * 3600f, 1f) * Mathf.Exp(-90f * t);
            data[i] = (0.55f * Mathf.Sin(p1) + 0.38f * Mathf.Sin(p2)) * env * 0.65f;
        }
        var clip = AudioClip.Create("Magazine follower click", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDestroy()
    {
        if (boltAccent != null) Destroy(boltAccent);
        if (lowAmmoPing != null) Destroy(lowAmmoPing);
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
                var mats = renderer.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                    if (mats[m] != null && mats[m].HasProperty(UseFaceSdfId) && mats[m].GetFloat(UseFaceSdfId) > 0.5f)
                    {
                        faceSkinSlot = m;
                        break;
                    }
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
        nextShot = 0d;
        kick = kickPos = kickVel = kickPitchPos = kickPitchVel = kickRollPos = kickRollVel = 0f;
        headPitch = runStance = freeRunStance = freeMoveBlend = smoothTurnRate = smoothTurnBrake = smoothStartBurst = slideStance = crouchStance = crouchMove = strideSide = strideForward = combatSprint = hitFlash = 0f;
        accelPitch = accelBank = airPitch = 0f;
        cachedRaise = cachedLower = wallTuck = 0f;
        cachedWeaponAim = cachedWeaponRot = transform.rotation;
        prevLocalVel = groundMotion = Vector3.zero;
        stridePhase = 0f;
        leftFootLifted = rightFootLifted = false;
        leftFootCooldown = rightFootCooldown = 0f;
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

    public bool TryFire(bool automatic = false)
    {
        // Player input keeps its cadence through hit-stop. Opponents still follow simulation time.
        double now = Agent == null ? Time.unscaledTimeAsDouble : Time.timeAsDouble;
        if (now < nextShot || Reloading || Ammo == 0) return false;
        // Carry small frame delays forward without banking shots during longer gaps.
        double shotTime = automatic && now - nextShot < FireInterval * 0.5f ? nextShot : now;
        Ammo--;
        nextShot = shotTime + FireInterval;
        kick = 1f;
        if (hound == null)
        {
            kickVel += 12.5f;
            kickPitchVel += 16.5f;
            kickRollVel += Random.Range(-15f, 15f);
            lightTime = 0.032f;
            muzzleLight.enabled = true;
            muzzleFlash.Emit(14);
        }
        else
        {
            lightTime = 0.042f;
            muzzleLight.enabled = true;
            muzzleFlash.Emit(7);
        }
        if (shellEject != null) shellEject.Emit(1);
        if (shotClip != null)
        {
            audioSource.pitch = Random.Range(0.96f, 1.04f);
            audioSource.PlayOneShot(shotClip, hound == null ? 0.96f : 0.82f);
        }
        if (hound == null)
        {
            if (boltAccent != null) audioSource.PlayOneShot(boltAccent, 0.34f);
            if (Ammo <= 6 && lowAmmoPing != null) audioSource.PlayOneShot(lowAmmoPing, 0.38f);
        }
        return true;
    }

    public void TriggerRunStop()
    {
        if (animator == null) return;
        animator.ResetTrigger(Turn180Hash);
        animator.SetTrigger(RunStopHash);
    }

    public void TriggerTurn180()
    {
        if (animator == null) return;
        animator.ResetTrigger(RunStopHash);
        animator.SetTrigger(Turn180Hash);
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
        bool aiming = false, bool grounded = true, float verticalSpeed = 0f, bool firing = false,
        bool slidingNow = false, bool freeMove = false, float turnRate = 0f, float turnBrake = 0f, float startBurst = 0f)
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
            animator.SetBool(FreeMoveHash, false);
            animator.SetFloat(FreeSpeedHash, 0f, 0.1f, dt);
            animator.SetFloat(TurnHash, 0f, 0.1f, dt);
            animator.SetFloat(LocomotionSpeedHash, 1f);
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
        float planarSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        bool useFree = freeMove && Agent == null && !low && !slidingNow;
        groundMotion = velocity;
        feetGrounded = grounded && !low && !slidingNow;

        float fwdParam;
        float sideParam;
        float freeSpeedParam;
        float turnParam;
        float locoSpeedParam = 1f;
        if (useFree)
        {
            freeSpeedParam = sprint
                ? Mathf.Lerp(1.0f, 1.45f, Mathf.InverseLerp(4.8f, 7.1f, planarSpeed))
                : Mathf.Clamp(planarSpeed / 5.25f, 0f, 1.05f);
            if (turnBrake > 0.1f)
                freeSpeedParam = Mathf.Max(freeSpeedParam, 0.72f);
            turnParam = Mathf.Clamp(turnRate, -1f, 1f);
            locoSpeedParam = planarSpeed > 0.35f && turnBrake <= 0.1f
                ? Mathf.Clamp(planarSpeed / (sprint ? 6.6f : 5.0f), 0.85f, 1.26f)
                : 1f;
            fwdParam = freeSpeedParam;
            sideParam = 0f;
        }
        else
        {
            float fwdScale = sprint ? 5.65f : 4.65f;
            fwdParam = localVelocity.z / fwdScale;
            sideParam = localVelocity.x / 3.85f;
            freeSpeedParam = Mathf.Clamp01(localVelocity.magnitude / 5.25f);
            turnParam = 0f;
        }

        animator.SetBool(FreeMoveHash, useFree);
        animator.SetFloat(FreeSpeedHash, freeSpeedParam, 0.08f, dt);
        animator.SetFloat(TurnHash, turnParam, 0.09f, dt);
        animator.SetFloat(LocomotionSpeedHash, locoSpeedParam, 0.08f, dt);
        animator.SetFloat(ForwardHash, Mathf.Clamp(fwdParam, -1.1f, 1.45f), 0.075f, dt);
        animator.SetFloat(SideHash, Mathf.Clamp(sideParam, -1.05f, 1.05f), 0.068f, dt);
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

        freeMoveBlend = Mathf.Lerp(freeMoveBlend, useFree ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
        smoothTurnRate = Mathf.Lerp(smoothTurnRate, useFree ? turnRate : 0f, 1f - Mathf.Exp(-13f * dt));
        smoothTurnBrake = Mathf.Lerp(smoothTurnBrake, useFree ? turnBrake : 0f, 1f - Mathf.Exp(-16f * dt));
        smoothStartBurst = Mathf.Lerp(smoothStartBurst, useFree ? startBurst : 0f, 1f - Mathf.Exp(-16f * dt));

        var baseInfo = animator.GetCurrentAnimatorStateInfo(0);
        bool inQuickAction = baseInfo.IsName("RunStop") || baseInfo.IsName("Turn180");
        float targetLayerW;
        if (!grounded)
            targetLayerW = (useFree && !Reloading && !firing && !aiming) ? 0.42f : 0.62f;
        else if (inQuickAction && !Reloading && !firing && !aiming)
            targetLayerW = 0.36f;
        else if (useFree && !Reloading)
        {
            if (sprint && planarSpeed > 3.5f)
                targetLayerW = 0.18f;
            else if (planarSpeed > 0.4f)
                targetLayerW = 0.28f;
            else
                targetLayerW = 0.38f;
        }
        else
            targetLayerW = 0.86f;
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
        kickVel += (-kickPos * 340f - kickVel * 24f) * dt;
        kickPos = Mathf.Clamp(kickPos + kickVel * dt, -0.35f, 1.35f);
        kickPitchVel += (-kickPitchPos * 300f - kickPitchVel * 21f) * dt;
        kickPitchPos = Mathf.Clamp(kickPitchPos + kickPitchVel * dt, -0.45f, 1.45f);
        kickRollVel += (-kickRollPos * 240f - kickRollVel * 19f) * dt;
        kickRollPos = Mathf.Clamp(kickRollPos + kickRollVel * dt, -1.2f, 1.2f);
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
        readyStance = Mathf.Lerp(readyStance, aiming ? 1f : (firing ? 0.86f : (useFree ? 0.16f : 0.62f)), response);
        // Relaxed ZZZ low-ready carry in free locomotion; disengages immediately on fire/aim/reload/slide
        bool freeCarry = useFree && !Reloading;
        freeRunStance = Mathf.Lerp(freeRunStance, freeCarry ? Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(planarSpeed / 3.5f)) : 0f, 1f - Mathf.Exp(-14f * dt));
        bool lowReadySprint = freeCarry && sprint;
        runStance = Mathf.Lerp(runStance, lowReadySprint ? 1f : 0f, 1f - Mathf.Exp(-18f * dt));
        slideStance = Mathf.Lerp(slideStance, slidingNow ? 1f : 0f, 1f - Mathf.Exp(-16f * dt));
        crouchStance = Mathf.Lerp(crouchStance, low ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
        combatSprint = Mathf.Lerp(combatSprint, (sprint && firing && !slidingNow) ? 1f : 0f, response);
        strideSide = Mathf.Lerp(strideSide, sideParam, response);
        strideForward = Mathf.Lerp(strideForward, Mathf.Clamp(localVelocity.z / 4.65f, -1f, 1f), response);

        stridePhase = Mathf.Repeat(stridePhase + dt * Mathf.Lerp(6f, 11.8f, Mathf.Clamp01(velocity.magnitude / 7.10f)), 2f * Mathf.PI);
        float looseness = (1f - readyStance * .72f) * (1f - slideStance * 0.7f);
        float moveMag = Mathf.Clamp01(localVelocity.magnitude / 5.5f) * (1f - slideStance);
        gaitOffset = new Vector3(
            Mathf.Sin(stridePhase) * (strideSide * 0.015f + moveMag * 0.008f),
            Mathf.Cos(stridePhase * 2f) * moveMag * 0.011f + landDip,
            0f) * looseness;

        // Subtle figure-8 idle breathing sway
        float breathX = Mathf.Sin(Time.time * 1.45f) * 0.0022f * (1f - readyStance * 0.55f);
        float breathY = Mathf.Sin(Time.time * 2.90f) * 0.0014f * (1f - readyStance * 0.55f);
        gaitOffset += new Vector3(breathX, breathY, 0f);

        float drop = Agent == null ? 1.8f : 7.0f;
        Quaternion weaponAim = aim * Quaternion.Euler(
            (1f - readyStance) * drop + freeRunStance * 13f + runStance * 10f + swayPitch * (1f - readyStance * 0.6f),
            freeRunStance * -18f + runStance * -12f + swayYaw * (1f - readyStance * 0.6f),
            freeRunStance * -8f + runStance * -6f - smoothTurnRate * 8f + slideStance * -10f + strideSide * looseness * 2.2f - swayYaw * 0.45f);

        float elevation = Vector3.Dot(weaponAim * Vector3.forward, transform.up);
        headPitch = Mathf.Lerp(headPitch, -elevation * 22f, 1f - Mathf.Exp(-16f * dt));
        float raise = Mathf.Max(0f, elevation);
        float lower = Mathf.Max(0f, -elevation);
        Quaternion weaponRot = weaponAim * Quaternion.Euler(-kickPitchPos * 6.2f, 0f, raise * 10f + kickRollPos * 3.5f);

        cachedWeaponAim = weaponAim;
        cachedWeaponRot = weaponRot;
        cachedRaise = raise;
        cachedLower = lower;

        if (Agent == null && weaponShoulder != null)
        {
            Vector3 probeOrigin = weaponShoulder.position + Vector3.up * 0.02f;
            Vector3 probeDir = weaponAim * Vector3.forward;
            float targetTuck = Physics.SphereCast(probeOrigin, 0.055f, probeDir, out var wallHit, 0.86f,
                ThirdPersonGame.MovementObstacleMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Clamp01((0.86f - wallHit.distance) / 0.50f)
                : 0f;
            wallTuck = Mathf.Lerp(wallTuck, targetTuck, 1f - Mathf.Exp(-20f * dt));
        }
        else
            wallTuck = 0f;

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
            - freeRunStance * .052f - runStance * .045f - slideStance * .04f;
        float anchorZ = shoulder.z + .028f + cachedRaise * .037f + reloadGrip * .022f
            + freeRunStance * .032f + runStance * .035f + slideStance * .08f;
        float tuck = Mathf.SmoothStep(0f, 1f, wallTuck);
        Vector3 stock = transform.TransformPoint(new Vector3(
            Mathf.Lerp(.132f, shoulder.x, .47f) + cachedRaise * .025f - cachedLower * .018f - 0.04f * tuck,
            anchorY - 0.05f * tuck, anchorZ - 0.08f * tuck) + gaitOffset);
        Quaternion finalRot = cachedWeaponRot * Quaternion.Euler(-tuck * 68f, -tuck * 26f, -tuck * 14f);
        Vector3 receiver = stock + finalRot * (new Vector3(0f, .008f, .225f) * rifleScale);
        rifle.SetPositionAndRotation(receiver - cachedWeaponAim * Vector3.forward * (kickPos * 0.046f), finalRot);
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

        // World-space natural restrained half-crouch: moderate hip drop (~0.655m), athletic knee bend, flat front sneaker, rear ball-of-foot contact
        float kneelWeight = crouchStance * (1f - crouchMove) * (1f - slideStance);
        if (kneelWeight > 0.001f && hips != null)
        {
            float k = Mathf.SmoothStep(0f, 1f, kneelWeight);
            Vector3 hp = hips.position;
            hp.y = Mathf.Lerp(hp.y, transform.position.y + 0.655f, k);
            hp -= transform.forward * (0.025f * k);
            hips.position = hp;
            hips.rotation = Quaternion.AngleAxis(14f * k, transform.up) * hips.rotation;

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            // Front (left) supporting leg: moderate athletic knee bend (~0.46m), compact shin, flat sneaker at -30.3deg rest pitch
            AimBoneToward(leftUpperLeg, leftLowerLeg, fwd * 0.90f - right * 0.18f - up * 0.39f, k);
            AimBoneToward(leftLowerLeg, leftFootBone, -up * 0.89f - fwd * 0.44f, k);
            if (leftToesBone != null)
            {
                Vector3 lSoleFwd = (fwd * 0.97f - right * 0.20f).normalized;
                AimBoneToward(leftFootBone, leftToesBone, lSoleFwd * 0.864f - up * 0.504f, k);
            }

            // Rear (right) leg: compact lowered knee (~0.30m), rear shin angled back cleanly, ball of rear foot planted
            AimBoneToward(rightUpperLeg, rightLowerLeg, -up * 0.86f + fwd * 0.48f + right * 0.16f, k);
            AimBoneToward(rightLowerLeg, rightFootBone, -fwd * 0.86f - up * 0.48f + right * 0.14f, k);
            if (rightToesBone != null)
            {
                Vector3 rSoleFwd = (fwd * 0.96f + right * 0.18f).normalized;
                AimBoneToward(rightFootBone, rightToesBone, rSoleFwd * 0.612f - up * 0.791f, k);
                rightToesBone.rotation = Quaternion.AngleAxis(-20f * k, right) * rightToesBone.rotation;
            }
        }

        // World-space low-slung combat slide: pelvis skimming asphalt (~0.295m), reclined torso, straight lead leg & tucked trail leg
        if (slideStance > 0.001f && hips != null)
        {
            float s = Mathf.SmoothStep(0f, 1f, slideStance);
            Vector3 hp = hips.position;
            hp.y = Mathf.Lerp(hp.y, transform.position.y + 0.295f, s);
            hips.position = hp;
            hips.rotation = Quaternion.AngleAxis(-24f * s, transform.right)
                * Quaternion.AngleAxis(-16f * s, transform.forward)
                * hips.rotation;

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            AimBoneToward(leftUpperLeg, leftLowerLeg, fwd * 0.95f - right * 0.14f - up * 0.26f, s);
            AimBoneToward(leftLowerLeg, leftFootBone, fwd * 0.95f - right * 0.12f - up * 0.26f, s);
            if (leftToesBone != null)
                AimBoneToward(leftFootBone, leftToesBone, fwd * 0.55f + up * 0.83f, s);

            AimBoneToward(rightUpperLeg, rightLowerLeg, -up * 0.42f + right * 0.76f + fwd * 0.49f, s);
            AimBoneToward(rightLowerLeg, rightFootBone, -fwd * 0.92f - right * 0.34f - up * 0.16f, s);
        }

        // ZZZ free-run forward lean, turn banking, and phase-locked combat/crouch hip-yaw counter-rotation
        float breathCycle = Mathf.Sin(Time.time * 1.85f) * 1.4f;
        float speedRatio = Mathf.Clamp01(groundMotion.magnitude / 5.25f);
        float animSide = animator.GetFloat(SideHash);
        float animFwd = animator.GetFloat(ForwardHash);
        float moveLen = Mathf.Sqrt(animSide * animSide + animFwd * animFwd);
        float backBlend = animFwd < 0f
            ? Mathf.InverseLerp(0.15f, 0.70f, -animFwd / Mathf.Max(0.01f, moveLen))
            : 0f;
        float diagAngle = Mathf.Lerp(42f, -30f, backBlend);
        float crouchDiagAngle = Mathf.Lerp(44f, -30f, backBlend);
        float hipYawEst = animSide * Mathf.Lerp(diagAngle, crouchDiagAngle, crouchStance) * (1f - freeMoveBlend);
        float freeSwing = Mathf.Sin(stridePhase) * 4.5f * speedRatio * freeMoveBlend;

        float yawTwist = (10f - readyStance * 3f) * (1f - freeMoveBlend * 0.65f)
            - reloadGrip * 7f - slideStance * 4f - hipYawEst * 0.80f + freeSwing;
        float headYawCounter = -hipYawEst * 0.20f - freeSwing * 0.45f;
        float pitchBend = 2.0f + readyStance * 3.0f * (1f - freeMoveBlend * 0.5f)
            + freeRunStance * 6.5f + runStance * 7.5f + smoothStartBurst * 7.0f + smoothTurnBrake * 6.5f
            + Mathf.Max(0f, animFwd) * 2.5f * (1f - freeMoveBlend)
            + crouchStance * 10.5f - slideStance * 14.0f + airPitch + landDip * 85f + breathCycle - kickPos * 4.2f + accelPitch * 0.45f;
        float turnBank = -smoothTurnRate * Mathf.Clamp01(speedRatio + 0.25f) * 14.5f;
        float bank = turnBank - animSide * (1f - freeMoveBlend) * 3.0f + accelBank * 0.45f - crouchStance * 2.0f - slideStance * 6.5f;
        float headCrouchComp = -crouchStance * 6.5f + slideStance * 30.0f;

        if (spine != null)
            spine.rotation = Quaternion.AngleAxis(bank * 0.38f, transform.forward)
                * Quaternion.AngleAxis(pitchBend * 0.25f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.22f, transform.up) * spine.rotation;
        if (chest != null)
            chest.rotation = Quaternion.AngleAxis(bank * 0.34f, transform.forward)
                * Quaternion.AngleAxis(pitchBend * 0.35f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.34f, transform.up) * chest.rotation;
        if (upperChest != null)
            upperChest.rotation = Quaternion.AngleAxis(bank * 0.28f, transform.forward)
                * Quaternion.AngleAxis(pitchBend * 0.40f + (headPitch + headCrouchComp) * 0.22f, transform.right)
                * Quaternion.AngleAxis(yawTwist * 0.44f, transform.up) * upperChest.rotation;
        if (neck != null)
            neck.rotation = Quaternion.AngleAxis((headPitch + headCrouchComp) * 0.30f, transform.right) * neck.rotation;
        if (head != null)
            head.rotation = Quaternion.AngleAxis(-bank * 0.38f, transform.forward)
                * Quaternion.AngleAxis((headPitch + headCrouchComp) * 0.48f, transform.right)
                * Quaternion.AngleAxis(headYawCounter, transform.up) * head.rotation;

        UpdateFaceLightingVectors();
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
        if (head != null)
        {
            animatedLocalHead = head.localRotation;
            headLocalForward = head.InverseTransformDirection(transform.forward);
            headLocalRight = head.InverseTransformDirection(transform.right);
        }
        rightArm?.CaptureClavicleRest();
        leftArm?.CaptureClavicleRest();

        if (!IsDead && feetGrounded && groundMotion.sqrMagnitude > 0.6f)
        {
            float dt = Time.deltaTime;
            DetectFootfall(leftFootBone, ref leftFootLifted, ref leftFootCooldown, dt);
            DetectFootfall(rightFootBone, ref rightFootLifted, ref rightFootCooldown, dt);
        }
        else
        {
            leftFootLifted = rightFootLifted = false;
        }
    }

    void DetectFootfall(Transform footBone, ref bool lifted, ref float cooldown, float dt)
    {
        if (footBone == null) return;
        cooldown = Mathf.Max(0f, cooldown - dt);
        float localY = transform.InverseTransformPoint(footBone.position).y;
        if (localY > 0.135f)
            lifted = true;
        else if (lifted && localY < 0.085f && cooldown <= 0f)
        {
            lifted = false;
            cooldown = 0.15f;
            Footfalls++;
        }
    }

    void UpdateFaceLightingVectors()
    {
        if (faceMesh == null || head == null || flashBlock == null) return;
        int slot = faceSkinSlot >= 0 ? faceSkinSlot : 0;
        Vector3 hf = head.TransformDirection(headLocalForward);
        Vector3 hr = head.TransformDirection(headLocalRight);
        faceMesh.GetPropertyBlock(flashBlock, slot);
        flashBlock.SetVector(HeadForwardId, new Vector4(hf.x, hf.y, hf.z, 0f));
        flashBlock.SetVector(HeadRightId, new Vector4(hr.x, hr.y, hr.z, 0f));
        faceMesh.SetPropertyBlock(flashBlock, slot);
    }

    static void AimBoneToward(Transform bone, Transform child, Vector3 worldDir, float weight)
    {
        if (bone == null || child == null || weight <= 0.001f) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f || worldDir.sqrMagnitude < 1e-6f) return;
        Quaternion delta = Quaternion.FromToRotation(cur.normalized, worldDir.normalized);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * bone.rotation;
    }

    public void ShowModel(bool visible)
    {
        if (animator == null) return;
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = visible;
    }
}
