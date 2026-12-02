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
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip shotClip;
    [SerializeField] AudioClip reloadClip;
    [SerializeField] Transform magazineMesh;

    static readonly int Forward = Animator.StringToHash("Forward");
    static readonly int Side = Animator.StringToHash("Side");
    static readonly int Crouched = Animator.StringToHash("Crouched");

    public const int Capacity = 30;
    public const float FireInterval = 0.105f;
    public const float ReloadDuration = 1.65f;

    public NavMeshAgent Agent { get; private set; }
    public bool IsMechanical => hound != null;
    public Vector3 Muzzle => muzzle.position;
    public Vector3 Sight => rifle.TransformPoint(new Vector3(0f, 0.066f, 0.14f));
    public Quaternion RifleRotation => rifle.rotation;
    public Vector3 Chest => hound != null ? hound.Center : transform.position + Vector3.up * (shoulderHeight - .15f - StanceDrop);
    public Vector3 Eye => hound != null ? hound.Eye : transform.position + Vector3.up * (headHeight + .025f - StanceDrop);
    public int Health { get; private set; }
    public int MaxHealth { get; private set; }
    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool Reloading => reloadLeft > 0f;
    public float ReloadProgress => 1f - reloadLeft / ReloadDuration;
    public float NextShot { get; private set; }

    float reloadLeft;
    float kick;
    float lightTime;
    const float CrouchDrop = 0.32f;
    bool crouched;
    float headHeight, shoulderHeight, rifleScale;
    float StanceDrop => crouched ? CrouchDrop : 0f;
    Vector3 magazineHome;
    Transform head;
    Transform upperChest;
    Quaternion animatedChest, animatedHead;
    CapsuleCollider botCollider;
    HarborArm rightArm, leftArm;
    float reloadGrip;
    float readyStance = .55f, runStance, strideSide, strideForward;
    Vector3 gaitOffset;
    float downTime;
    float headPitch, nextBlink;
    SkinnedMeshRenderer faceMesh;
    int blink = -1;
    int focus = -1;
    Vector3 downDirection;
    Quaternion downStart;

    public void Configure(Animator rig, Transform weapon, Transform barrel, Transform gripA,
        Transform gripB, Light flashLight, ParticleSystem flash, AudioSource source, AudioClip shot,
        AudioClip reload, Transform magazine)
    {
        animator = rig;
        rifle = weapon;
        muzzle = barrel;
        rightGrip = gripA;
        leftGrip = gripB;
        muzzleLight = flashLight;
        muzzleFlash = flash;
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
        if (hound != null)
        {
            ResetLoadout(90);
            return;
        }

        head = animator.GetBoneTransform(HumanBodyBones.Head);
        upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        animatedChest = upperChest.rotation;
        animatedHead = head.rotation;
        var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        headHeight = head.position.y - transform.position.y;
        shoulderHeight = shoulder.position.y - transform.position.y;
        rifleScale = 0.92f * Mathf.Clamp(shoulderHeight / 1.39f, 0.82f, 1f);
        rifle.localScale = Vector3.one * rifleScale;
        botCollider = GetComponent<CapsuleCollider>();
        FitBotCollider();
        rightArm = new HarborArm(animator, false);
        leftArm = new HarborArm(animator, true);
        ToneCharacter();
        FindFaceControls();
        ResetLoadout(120);
    }

    void ToneCharacter()
    {
        int colorId = Shader.PropertyToID("_Color");
        int rimId = Shader.PropertyToID("_RimColor");
        int emissionId = Shader.PropertyToID("_EmissionColor");
        var properties = new MaterialPropertyBlock();
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material == null || !material.HasProperty(colorId)) continue;
                string name = material.name.ToUpperInvariant();
                bool skin = name.Contains("SKIN");
                bool hair = name.Contains("HAIR");
                bool cloth = name.Contains("CLOTH");
                float strength = skin ? .91f : hair ? .92f : 1f;
                renderer.GetPropertyBlock(properties, i);
                var baseColor = ScaleColor(material.GetColor(colorId), strength);
                if (skin) baseColor *= new Color(.94f, .98f, 1f);
                if (cloth) baseColor *= new Color(.93f, .97f, 1f);
                properties.SetColor(colorId, baseColor);
                if (material.HasProperty("_SphereAdd") && (skin || hair || cloth))
                    properties.SetTexture("_SphereAdd", Texture2D.blackTexture);
                if (material.HasProperty("_ShadeToony") && (skin || hair || cloth))
                {
                    properties.SetFloat("_ShadeToony", skin ? .51f : hair ? .53f : .37f);
                    properties.SetFloat("_ShadeShift", skin ? -.14f : -.12f);
                    properties.SetFloat("_IndirectLightIntensity", skin ? .18f : .14f);
                    properties.SetFloat("_ReceiveShadowRate", skin ? .78f : .92f);
                    if (skin || hair)
                        properties.SetColor("_ShadeColor", ScaleColor(material.GetColor("_ShadeColor"), skin ? .83f : .72f));
                    properties.SetFloat("_RimLightingMix", .8f);
                    properties.SetFloat("_RimFresnelPower", hair ? 4.75f : 6.2f);
                    properties.SetFloat("_RimLift", .02f);
                    properties.SetColor(rimId, hair ? new Color(.045f,.055f,.076f) : new Color(.024f,.027f,.034f));
                }
                if (material.HasProperty(emissionId))
                    properties.SetColor(emissionId, ScaleColor(material.GetColor(emissionId), hair ? .10f : .26f));
                renderer.SetPropertyBlock(properties, i);
            }
        }
    }

    void FindFaceControls()
    {
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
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
        const float blinkDuration = .158f;
        float elapsed = Time.time - nextBlink;
        if (elapsed > blinkDuration)
        {
            nextBlink = Time.time + Random.Range(2.3f, 4.85f);
            elapsed = -1f;
        }
        float closure = elapsed < 0f ? 0f : Mathf.Sin(Mathf.PI * elapsed / blinkDuration);
        faceMesh.SetBlendShapeWeight(blink, closure * 100f);
        if (focus >= 0)
            faceMesh.SetBlendShapeWeight(focus, 13f + Mathf.Max(kick * 13f, reloadGrip * 9f));
    }

    static Color ScaleColor(Color color, float factor) =>
        new Color(color.r * factor, color.g * factor, color.b * factor, color.a);

    public void ResetLoadout(int reserve, int health = 100)
    {
        MaxHealth = Health = health;
        Ammo = Capacity;
        Reserve = reserve;
        reloadLeft = 0f;
        reloadGrip = 0f;
        NextShot = 0f;
        kick = headPitch = runStance = strideSide = strideForward = 0f;
        readyStance = .55f;
        gaitOffset = Vector3.zero;
        lightTime = 0f;
        muzzleLight.enabled = false;
        magazineMesh.localPosition = magazineHome;
        audioSource.Stop();
        muzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void UseAlternatePalette()
    {
        if (hound != null)
        {
            hound.AlternatePaint();
            return;
        }
        var renderer = transform.Find("Layered patrol uniform").GetComponent<SkinnedMeshRenderer>();
        var properties = new MaterialPropertyBlock();
        var palette = new[] { new Color(.27f, .39f, .58f), new Color(.74f, .76f, .90f) };
        for (int slot = 0; slot < palette.Length; slot++)
        {
            renderer.GetPropertyBlock(properties, slot);
            properties.SetColor("_Color", palette[slot]);
            renderer.SetPropertyBlock(properties, slot);
        }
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
        return Health == 0;
    }

    public bool IsHeadshot(Vector3 impact)
    {
        // Use the current animated head height; the capsule handles the swept collision.
        if (hound != null) return hound.IsWeakPoint(impact);
        return head != null && impact.y >= head.position.y - .018f;
    }

    public bool StartReload()
    {
        if (Reloading || Ammo == Capacity || Reserve == 0) return false;
        reloadLeft = ReloadDuration;
        if (reloadClip != null) audioSource.PlayOneShot(reloadClip, 0.65f);
        return true;
    }

    public bool TryFire()
    {
        if (Time.time < NextShot || Reloading || Ammo == 0) return false;
        Ammo--;
        NextShot = Time.time + FireInterval;
        kick = 1f;
        lightTime = 0.035f;
        muzzleLight.enabled = true;
        muzzleFlash.Emit(5);
        if (shotClip != null)
        {
            audioSource.pitch = Random.Range(0.94f, 1.06f);
            audioSource.PlayOneShot(shotClip, 0.8f);
        }
        return true;
    }

    public void Pose(Vector3 velocity, Quaternion aim, bool low, bool sprint, float dt, bool aiming = false)
    {
        if (hound != null)
        {
            StepMechanicalPose(velocity, aim, low, dt);
            return;
        }
        if (crouched != low)
        {
            crouched = low;
            FitBotCollider();
        }
        Vector3 localVelocity = transform.InverseTransformDirection(velocity) / (sprint ? 5.6f : 6.35f);
        animator.SetFloat(Forward, Mathf.Clamp(localVelocity.z, -1f, 1f), 0.09f, dt);
        animator.SetFloat(Side, Mathf.Clamp(localVelocity.x, -1f, 1f), 0.09f, dt);
        animator.SetFloat(Crouched, low ? 1f : 0f, 0.1f, dt);

        if (reloadLeft > 0f)
        {
            reloadLeft = Mathf.Max(0f, reloadLeft - dt);
            float progress = ReloadProgress;
            reloadGrip = Ease(0.06f, 0.25f, progress) * (1f - Ease(0.75f, 0.98f, progress));
            float extraction = Ease(0.25f, 0.47f, progress) * (1f - Ease(0.53f, 0.75f, progress));
            magazineMesh.localPosition = magazineHome + new Vector3(0f, -0.128f, -0.019f) * extraction;
            aim *= Quaternion.Euler(9f * reloadGrip, -5f * reloadGrip, -14f * reloadGrip);
            if (!Reloading)
            {
                int loaded = Mathf.Min(Capacity - Ammo, Reserve);
                Ammo += loaded;
                Reserve -= loaded;
                magazineMesh.localPosition = magazineHome;
            }
        }
        kick = Mathf.MoveTowards(kick, 0f, dt * 12f);
        lightTime -= dt;
        if (lightTime <= 0f) muzzleLight.enabled = false;
        float response = 1f - Mathf.Exp(-14f * dt);
        readyStance = Mathf.Lerp(readyStance, aiming ? 1f : .30f, response);
        runStance = Mathf.Lerp(runStance, sprint ? 1f : 0f, response);
        strideSide = Mathf.Lerp(strideSide, localVelocity.x, response);
        strideForward = Mathf.Lerp(strideForward, localVelocity.z, response);
        float stride = Time.time * (sprint ? 11.5f : 8.6f);
        float looseness = 1f - readyStance * .77f;
        gaitOffset = new Vector3(Mathf.Sin(stride) * strideSide * .021f,
            Mathf.Cos(stride * 2f) * Mathf.Abs(strideForward) * .012f, 0f) * looseness;

        float drop = Agent == null ? 2.5f : 8.5f;
        aim *= Quaternion.Euler((1f - readyStance) * drop + runStance * 24f,
            runStance * -10f, runStance * -14f + strideSide * looseness * 2f);

        // Rotate around the stock seat, so pitch and recoil do not pull the stock through the chest.
        float elevation = Vector3.Dot(aim * Vector3.forward, transform.up);
        headPitch = Mathf.Lerp(headPitch, -elevation * 19f, 1f - Mathf.Exp(-15f * dt));
        float raise = Mathf.Max(0f, elevation);
        float lower = Mathf.Max(0f, -elevation);
        float visibleDrop = animator.GetFloat(Crouched) * CrouchDrop;
        Vector3 stock = transform.TransformPoint(new Vector3(0.122f * rifleScale + raise * 0.072f - lower * 0.023f,
            shoulderHeight - .134f + readyStance * .021f - visibleDrop - runStance * .047f,
            .120f * rifleScale + raise * .085f + reloadGrip * .019f + runStance * .015f) + gaitOffset);
        Quaternion weapon = aim * Quaternion.Euler(-kick * 2.6f, 0f, raise * 12f);
        Vector3 receiver = stock + weapon * (new Vector3(0f, 0.015f, 0.171f) * rifleScale);
        rifle.SetPositionAndRotation(receiver - aim * Vector3.forward * (kick * 0.014f), weapon);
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

        Quaternion shoulderTurn = Quaternion.AngleAxis(16f - readyStance * 4f - reloadGrip * 7f + runStance * 8f,
            transform.up);
        Quaternion lean = Quaternion.AngleAxis(3f + readyStance * 6f + runStance * 12f
            + Mathf.Max(0f, strideForward) * 3f, transform.right);
        Quaternion bank = Quaternion.AngleAxis(-strideSide * (2f + runStance * 4f), transform.forward);
        upperChest.rotation = bank * lean * shoulderTurn * animatedChest;
        head.rotation = Quaternion.AngleAxis(headPitch, transform.right) * animatedHead;
        AddExpression();
        float tilt = Vector3.Dot(rifle.forward, transform.up);
        float raised = Mathf.Clamp01(tilt * 1.5f);
        float supportClearance = Mathf.Clamp01(Mathf.Abs(tilt) * 1.5f);
        Vector3 outRight = transform.TransformDirection(new Vector3(1.05f + 2.15f * raised,
            -1f + 0.32f * raised, -0.18f));
        Vector3 outLeft = transform.TransformDirection(new Vector3(-0.98f - 0.28f * raised, -1f, -0.14f));
        Vector3 trigger = rightGrip.position + rifle.TransformVector(Vector3.right * (0.010f * raised));
        rightArm.Place(trigger, rightGrip.rotation, outRight, 1f);

        // Route the support hand below the receiver before following the magazine.
        Vector3 magazineGrip = rifle.TransformPoint(magazineMesh.localPosition + new Vector3(-0.047f, 0f, -0.056f));
        Vector3 detour = rifle.TransformVector(new Vector3(-0.045f, -0.078f, 0f)) *
            (4f * reloadGrip * (1f - reloadGrip));
        Vector3 foregrip = leftGrip.position + rifle.TransformVector(Vector3.down * (0.012f * supportClearance));
        Vector3 support = Vector3.Lerp(foregrip, magazineGrip, reloadGrip) + detour;
        Quaternion supportingPalm = leftGrip.rotation * Quaternion.Euler(11f * supportClearance, 0f, 0f);
        Quaternion palm = Quaternion.Slerp(supportingPalm, rifle.rotation * Quaternion.Euler(-3f, 9f, -12f), reloadGrip);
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
        animatedChest = upperChest.rotation;
        animatedHead = head.rotation;
        // The evaluated locomotion pose supplies the base hips position each frame.
        animator.bodyPosition += Vector3.down * (animator.GetFloat(Crouched) * CrouchDrop);
        if (crouched)
        {
            HoldFoot(AvatarIKGoal.LeftFoot);
            HoldFoot(AvatarIKGoal.RightFoot);
        }
    }

    void HoldFoot(AvatarIKGoal goal)
    {
        Vector3 position = animator.GetIKPosition(goal);
        position.y = Mathf.Max(position.y, transform.position.y + 0.075f);
        animator.SetIKPositionWeight(goal, 0.9f);
        animator.SetIKPosition(goal, position);
    }

    public void ShowModel(bool visible)
    {
        if (animator == null) return;
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = visible;
    }
}
