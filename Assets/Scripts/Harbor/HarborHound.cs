using System;
using UnityEngine;

public sealed class HarborHound : MonoBehaviour
{
    [Serializable]
    public sealed class Leg
    {
        public Transform Hip;
        public Transform Upper;
        public Transform Lower;
        public Transform Pad;
        public Vector3 RestPoint;
        public int Pair;
        [NonSerialized] public Vector3 Plant, From, To;
        [NonSerialized] public float PreviousPhase;
    }

    [SerializeField] Transform chassis;
    [SerializeField] Transform optics;
    [SerializeField] Transform turret;
    [SerializeField] MeshRenderer[] enamel;
    [SerializeField] Leg[] legs;
    [SerializeField] LineRenderer telegraphBeam;

    const float UpperLength = .39f;
    const float LowerLength = .43f;
    const float StepDuration = .37f;
    const int GroundLayerMask = 1;
    float cycle;
    Vector3 lastOrigin;
    bool planted;
    Vector3 turretRest;
    float damageFlash;
    float responseTime = 1f, impactStrength;
    Vector3 strike;
    float twist;

    public void React(Vector3 travel, Vector3 point, bool heavy)
    {
        strike = transform.InverseTransformDirection(travel.normalized);
        Vector3 lever = transform.InverseTransformPoint(point) - chassis.localPosition;
        twist = Mathf.Clamp(Vector3.Cross(lever, strike).y * 30f,-12f,12f);
        impactStrength = heavy ? 1f : .54f;
        responseTime = 0;
    }
    Color baseTint = Color.white;
    MaterialPropertyBlock tintBlock;

    public Vector3 Eye => optics.position;
    public Vector3 Center => chassis.position + Vector3.up * .025f;

    public void Configure(Transform hull, Transform sensor, Transform mount, MeshRenderer[] paint, Leg[] assembly,
        LineRenderer telegraph = null)
    {
        chassis = hull;
        optics = sensor;
        turret = mount;
        enamel = paint;
        legs = assembly;
        telegraphBeam = telegraph;
    }

    void Awake()
    {
        turretRest = turret.localPosition;
        tintBlock = new MaterialPropertyBlock();
        float groundLift = .025f;
        foreach (var leg in legs) leg.Pad.localPosition += Vector3.up * groundLift;
        if (telegraphBeam != null) telegraphBeam.enabled = false;
    }

    public bool IsWeakPoint(Collider surface) => surface.transform.IsChildOf(optics);

    public void AlternatePaint()
    {
        baseTint = new Color(.48f, .54f, .64f, 1f);
        ApplyTint(baseTint);
    }

    public void FlashDamage() => damageFlash = 1f;

    public void SetTelegraph(bool active, Vector3 target)
    {
        if (telegraphBeam == null) return;
        telegraphBeam.enabled = active;
        if (!active) return;
        Vector3 start = optics.position + optics.forward * 0.12f;
        telegraphBeam.SetPosition(0, start);
        telegraphBeam.SetPosition(1, target);
    }

    void ApplyTint(Color col)
    {
        if (enamel == null || tintBlock == null) return;
        for (int i = 0; i < enamel.Length; i++)
        {
            if (enamel[i] == null) continue;
            enamel[i].GetPropertyBlock(tintBlock);
            tintBlock.SetColor("_Color", col);
            enamel[i].SetPropertyBlock(tintBlock);
        }
    }

    public void Pose(Vector3 velocity, Quaternion aim, float kick, bool sheltered, float dt)
    {
        if (damageFlash > 0f)
        {
            damageFlash = Mathf.MoveTowards(damageFlash, 0f, dt * 6.5f);
            ApplyTint(Color.Lerp(baseTint, new Color(1.14f, .90f, .65f, 1f), damageFlash*.48f));
        }

        float speed = velocity.magnitude;
        Vector3 local = transform.InverseTransformDirection(velocity);
        float motion = Mathf.Clamp01(speed / 2.9f);
        bool reset = !planted || (lastOrigin - transform.position).sqrMagnitude > .64f;
        float phaseSpeed = motion > .06f ? Mathf.Lerp(.8f, 2.40f, motion) : 0f;
        responseTime += dt;
        float hold = impactStrength > .7f ? .064f : .022f;
        if (responseTime < hold) phaseSpeed = 0f;
        float release = Mathf.Max(0,responseTime-hold);
        float deflection = impactStrength*Mathf.Exp(-release*17f)*Mathf.Cos(release*24f);
        if (phaseSpeed > 0f) cycle = Mathf.Repeat(cycle + dt * phaseSpeed, 1f);
        float height = .706f - (sheltered ? .09f : 0f) + Mathf.Sin(cycle * Mathf.PI * 4f) * .023f * motion;
        chassis.localPosition = Vector3.up * (height-.053f*deflection) + strike*(.085f*deflection);
        chassis.localRotation = Quaternion.Euler(local.z * 1.4f - strike.z*deflection*10f, twist*deflection,
            -local.x * 1.55f - strike.x*deflection*13f + Mathf.Sin(cycle * Mathf.PI * 2f) * 2.65f * motion);

        turret.localPosition = turretRest - Vector3.forward * (.057f * kick);
        turret.rotation = Quaternion.Slerp(turret.rotation, aim * Quaternion.Euler(-kick * 4f, 0f, 0f),
            1f - Mathf.Exp(-18f * dt));
        optics.localRotation = Quaternion.Euler(4f - Mathf.Clamp(aim.eulerAngles.x > 180f
            ? aim.eulerAngles.x - 360f : aim.eulerAngles.x, -35f, 35f) * .23f, 0f, 0f);

        foreach (var leg in legs)
        {
            Vector3 rest = AtGround(transform.TransformPoint(leg.RestPoint));
            float phase = Mathf.Repeat(cycle + leg.Pair * .5f, 1f);
            if (reset) leg.Plant = leg.From = leg.To = rest;
            if (motion < .06f || reset)
            {
                leg.Plant = Vector3.Lerp(leg.Plant, rest, 1f - Mathf.Exp(-18f * dt));
                leg.From = leg.To = leg.Plant;
            }
            else if (phase < StepDuration)
            {
                if (phase < leg.PreviousPhase || leg.PreviousPhase >= StepDuration ||
                    (leg.To - leg.From).sqrMagnitude < .002f)
                {
                    leg.From = leg.Plant;
                    leg.To = AtGround(rest + velocity * .133f);
                }

                float u = Mathf.Clamp01(phase / StepDuration);
                leg.Plant = Vector3.Lerp(leg.From, leg.To, Mathf.SmoothStep(0f, 1f, u));
                leg.Plant.y += Mathf.Sin(u * Mathf.PI) * (.055f + .075f * motion);
            }
            else if (leg.PreviousPhase < StepDuration) leg.Plant = leg.To;

            if ((leg.Plant - rest).sqrMagnitude > .39f) leg.Plant = rest;
            leg.PreviousPhase = phase;
            SetLeg(leg);
        }
        planted = true;
        lastOrigin = transform.position;
    }

    Vector3 AtGround(Vector3 position)
    {
        position.y = transform.position.y + .54f;
        if (Physics.Raycast(position, Vector3.down, out var hit, 1.06f, GroundLayerMask,
                QueryTriggerInteraction.Ignore) && hit.normal.y > .46f)
            return hit.point + Vector3.up * .036f;
        position.y = transform.position.y + .036f;
        return position;
    }

    void SetLeg(Leg leg)
    {
        Vector3 hip = leg.Hip.position;
        Vector3 toFoot = leg.Plant - hip;
        Vector3 axis = toFoot.normalized;
        float reach = Mathf.Clamp(toFoot.magnitude, .225f, UpperLength + LowerLength - .012f);
        Vector3 bend = transform.TransformDirection(new Vector3(Mathf.Sign(leg.RestPoint.x) * .7f, 0f,
            Mathf.Sign(leg.RestPoint.z) * .66f));
        bend = Vector3.ProjectOnPlane(bend, axis).normalized;
        float along = (UpperLength * UpperLength - LowerLength * LowerLength + reach * reach) / (2f * reach);
        float kneeHeight = Mathf.Sqrt(Mathf.Max(0f, UpperLength * UpperLength - along * along));
        Vector3 knee = hip + axis * along + bend * kneeHeight;
        Vector3 foot = hip + axis * reach;
        leg.Upper.SetPositionAndRotation(hip, Quaternion.LookRotation(knee - hip, transform.up));
        leg.Lower.SetPositionAndRotation(knee, Quaternion.LookRotation(foot - knee, transform.up));
        leg.Pad.SetPositionAndRotation(foot, transform.rotation);
    }
}
