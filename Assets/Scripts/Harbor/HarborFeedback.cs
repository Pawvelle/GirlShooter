using UnityEngine;

public sealed partial class ThirdPersonGame
{
    HarborSound sound;
    ParticleSystem impacts, masonryDust;
    Material dustMaterial;
    Texture2D dustShape;
    Vector3 damageFrom;
    float stride, cameraMotion;
    int lastFootfall;
    bool muzzleBlocked, lastHeadshot, lastKnockdown;

    void PrepareFeedback()
    {
        sound = GetComponent<HarborSound>();
        impacts = MakeContactParticles("Contact sparks", tracerMaterial, true);
        dustShape = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Soft impact dust" };
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            Vector2 point = new Vector2((x + .5f) / 16f - 1f, (y + .5f) / 16f - 1f);
            float alpha = Mathf.Clamp01(1f - point.sqrMagnitude);
            dustShape.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha * alpha));
        }
        dustShape.Apply(false, true);
        dustMaterial = new Material(tracerMaterial) { mainTexture = dustShape };
        masonryDust = MakeContactParticles("Stone dust", dustMaterial, false);
    }

    ParticleSystem MakeContactParticles(string name, Material material, bool sparks)
    {
        var dust = new GameObject(name);
        dust.SetActive(false);
        dust.transform.SetParent(transform);
        var particles = dust.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 340;
        main.gravityModifier = sparks ? .48f : .16f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = sparks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.lengthScale = 1.4f;
        renderer.velocityScale = .19f;
        dust.SetActive(true);
        particles.Play();
        return particles;
    }

    void SetSoundPhase(Phase next)
    {
        sound.Threat(next == Phase.Play ? .23f : 0f);
        if (next == Phase.Win) sound.Signal(false);
    }

    void UpdatePlayerFeedback(float dt)
    {
        float movement = locomotionVelocity.magnitude;
        cameraMotion = Mathf.MoveTowards(cameraMotion, 0f, dt * .14f);
        if (controller.isGrounded && movement > .8f)
        {
            stride += movement * dt;
            if ((player.Footfalls != lastFootfall && stride > .29f) || stride >= (crouched ? 1.05f : 1.95f))
            {
                stride = 0f;
                sound.Step(sprint);
                cameraMotion -= sprint ? .024f : .011f;
            }
        }
        else stride = 0f;
        lastFootfall = player.Footfalls;

        Vector3 delta = player.Muzzle - player.Chest;
        muzzleBlocked = Physics.Raycast(player.Chest, delta.normalized, delta.magnitude + .05f,
            EnvironmentMask, QueryTriggerInteraction.Ignore);
    }

    void ReportDamage(Vector3 from)
    {
        damageFrom = from;
        damageFlash = .44f;
        cameraMotion -= .046f;
        sound.Injury();
    }

    void ShowImpact(RaycastHit hit, bool body, bool machine, bool strong = false)
    {
        var renderer = hit.collider.GetComponent<MeshRenderer>();
        var material = renderer != null ? renderer.sharedMaterial : null;
        bool metal = machine || (material != null && material.HasProperty("_Metallic") && material.GetFloat("_Metallic") >= .24f);
        bool stone = !body && !metal;
        var particles = stone ? masonryDust : impacts;
        Vector3 origin = hit.point + hit.normal * .028f;
        Color pale = stone ? new Color(.68f, .63f, .58f, .45f) : new Color(1f, .95f, .71f);
        Color dark = stone ? new Color(.41f, .39f, .36f, .23f) : new Color(1f, .40f, .17f);
        int count = stone ? 12 : body ? 7 : strong ? 26 : 12;
        Vector3 fan = Vector3.Cross(hit.normal, Vector3.up);
        if (fan.sqrMagnitude < .01f) fan = Vector3.right;
        fan.Normalize();
        for (int i = 0; i < count; i++)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = (hit.normal * .75f + Random.insideUnitSphere * .58f +
                    (strong ? fan * Random.Range(-1.55f, 1.55f) + Vector3.up * .42f : Vector3.zero)) *
                    (stone ? Random.Range(1.1f, 4.4f) : Random.Range(3.2f, 10.6f)),
                startColor = Color.Lerp(dark, pale, Random.value),
                startSize = stone ? Random.Range(.058f, .145f) : Random.Range(.020f, strong ? .058f : .036f),
                startLifetime = stone ? Random.Range(.19f, .38f) : Random.Range(.075f, .21f)
            }, 1);
        }
    }

    void ShowSkidDust(Vector3 footPos)
    {
        if (masonryDust == null) return;
        for (int i = 0; i < 6; i++)
        {
            masonryDust.Emit(new ParticleSystem.EmitParams
            {
                position = footPos + Vector3.up * 0.04f + Random.insideUnitSphere * 0.08f,
                velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(0.25f, 0.85f), Random.Range(-0.9f, 0.9f)),
                startColor = new Color(.64f, .62f, .58f, .34f),
                startSize = Random.Range(.09f, .18f),
                startLifetime = Random.Range(.22f, .38f)
            }, 1);
        }
    }
}
