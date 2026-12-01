using UnityEngine;
using UnityEngine.AI;

public sealed class HarborFighter : MonoBehaviour
{
    [SerializeField] Animator animator;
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
    public Vector3 Muzzle => muzzle.position;
    public Vector3 Sight => rifle.TransformPoint(new Vector3(0f, 0.066f, 0.14f));
    public Quaternion RifleRotation => rifle.rotation;
    public Vector3 Chest => transform.position + Vector3.up * (shoulderHeight - 0.15f - StanceDrop);
    public Vector3 Eye => transform.position + Vector3.up * (headHeight + 0.025f - StanceDrop);
    public int Health { get; private set; }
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
    Quaternion animatedChest;
    CapsuleCollider botCollider;
    HarborArm rightArm, leftArm;
    float reloadGrip;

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

    void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        animatedChest = upperChest.rotation;
        var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        headHeight = head.position.y - transform.position.y;
        shoulderHeight = shoulder.position.y - transform.position.y;
        rifleScale = 0.92f * Mathf.Clamp(shoulderHeight / 1.39f, 0.82f, 1f);
        rifle.localScale = Vector3.one * rifleScale;
        botCollider = GetComponent<CapsuleCollider>();
        FitBotCollider();
        magazineHome = magazineMesh.localPosition;
        rightArm = new HarborArm(animator, false);
        leftArm = new HarborArm(animator, true);
        ToneCharacter();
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
                bool face = material.name.Contains("SKIN") || material.name.Contains("FACE");
                float strength = face ? 0.83f : material.name.Contains("HAIR") ? 0.78f : 0.91f;
                renderer.GetPropertyBlock(properties, i);
                properties.SetColor(colorId, ScaleColor(material.GetColor(colorId), strength));
                if (material.HasProperty(rimId)) properties.SetColor(rimId, ScaleColor(material.GetColor(rimId), 0.36f));
                if (material.HasProperty(emissionId))
                    properties.SetColor(emissionId, ScaleColor(material.GetColor(emissionId), 0.33f));
                renderer.SetPropertyBlock(properties, i);
            }
        }
    }

    static Color ScaleColor(Color color, float factor) =>
        new Color(color.r * factor, color.g * factor, color.b * factor, color.a);

    public void ResetLoadout(int reserve)
    {
        Health = 100;
        Ammo = Capacity;
        Reserve = reserve;
        reloadLeft = 0f;
        reloadGrip = 0f;
        NextShot = 0f;
        kick = 0f;
        lightTime = 0f;
        muzzleLight.enabled = false;
        magazineMesh.localPosition = magazineHome;
        audioSource.Stop();
        muzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public bool Damage(int amount)
    {
        Health = Mathf.Max(0, Health - amount);
        return Health == 0;
    }

    public bool IsHeadshot(Vector3 impact)
    {
        // Use the current animated head height; the capsule handles the swept collision.
        return head != null && impact.y >= head.position.y - 0.018f;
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

    public void Pose(Vector3 velocity, Quaternion aim, bool low, bool sprint, float dt)
    {
        if (crouched != low)
        {
            crouched = low;
            FitBotCollider();
        }
        Vector3 localVelocity = transform.InverseTransformDirection(velocity) / 4.7f;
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
        if (sprint) aim *= Quaternion.Euler(23f, -11f, -11f);

        // Rotate around the stock seat, so pitch and recoil do not pull the stock through the chest.
        float elevation = Vector3.Dot(aim * Vector3.forward, transform.up);
        float raise = Mathf.Max(0f, elevation);
        float lower = Mathf.Max(0f, -elevation);
        float visibleDrop = animator.GetFloat(Crouched) * CrouchDrop;
        Vector3 stock = transform.TransformPoint(new Vector3(0.122f * rifleScale + raise * 0.072f - lower * 0.023f,
            shoulderHeight - 0.13f - visibleDrop - (sprint ? 0.036f : 0f),
            0.120f * rifleScale + raise * 0.085f + reloadGrip * 0.019f + (sprint ? 0.015f : 0f)));
        Quaternion weapon = aim * Quaternion.Euler(-kick * 2.6f, 0f, raise * 12f);
        Vector3 receiver = stock + weapon * (new Vector3(0f, 0.015f, 0.171f) * rifleScale);
        rifle.SetPositionAndRotation(receiver - aim * Vector3.forward * (kick * 0.014f), weapon);
    }

    static float Ease(float start, float end, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

    void LateUpdate()
    {
        Quaternion look = head.rotation;
        upperChest.rotation = Quaternion.AngleAxis(17f - reloadGrip * 7f, transform.up) * animatedChest;
        head.rotation = look;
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
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = visible;
    }
}
