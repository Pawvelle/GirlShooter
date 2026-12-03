using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class HarborBlastVisuals : MonoBehaviour
{
    static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
        ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent
    };

    Light flash;
    Material ownedMaterial;
    float elapsed;

    public static HarborBlastVisuals Spawn(Vector3 center, Material surface, Material debrisSurface, Mesh fragment)
    {
        var host = new GameObject("Canister blast · fire, smoke and debris");
        host.transform.position = center;
        var visuals = host.AddComponent<HarborBlastVisuals>();
        if (surface == null)
        {
            var shader = Shader.Find("GirlShooter/Canister Blast");
            if (shader != null)
                surface = visuals.ownedMaterial = new Material(shader);
        }
        if (surface != null) visuals.Play(surface);
        if (debrisSurface != null && fragment != null) visuals.PlayDebris(debrisSurface, fragment);
        Destroy(host, 2.85f);
        return visuals;
    }

    void Play(Material surface)
    {
        flash = gameObject.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.color = new Color(1f, .57f, .25f);
        flash.range = 7.4f;
        flash.intensity = 4.9f;
        flash.renderMode = LightRenderMode.ForcePixel;

        Layer(surface, "White-hot ignition", 5, 1, .125f, .125f, 3.45f, 3.45f, 0, 0,
            0, 0, 1.47f, 1f, ParticleSystemRenderMode.Billboard);
        // Fine stretched flecks follow the blast; the fire, smoke and pavement wake each read at a different scale.
        Layer(surface, "Hot gas lobes", 0, 12, .24f, .54f, .82f, 1.7f, 2.6f, 6.1f,
            .33f, -.11f, 2.42f, 1f, ParticleSystemRenderMode.Billboard);
        var afterburn = Layer(surface, "Rising secondary flame", 0, 5, .36f, .59f, .67f, .98f,
            1.3f, 2.9f, .24f, -.50f, 2.54f, .96f, ParticleSystemRenderMode.Billboard, .13f);
        afterburn.transform.localPosition = new Vector3(.22f, .30f, .08f);
        Layer(surface, "Rolling smoke", 1, 12, 1.45f, 2.48f, .69f, 1.38f, 1.42f, 3.15f,
            .46f, -.31f, 3.18f, .91f, ParticleSystemRenderMode.Billboard, .095f);
        Layer(surface, "Pavement dust", 2, 10, .52f, 1.1f, .73f, 1.30f, 3.1f, 6.5f,
            .52f, .03f, 2.90f, .46f, ParticleSystemRenderMode.Billboard);
        Layer(surface, "Incandescent fragments", 3, 36, .25f, 1.02f, .055f, .135f, 5.8f, 14.3f,
            .25f, 1.26f, .52f, 1f, ParticleSystemRenderMode.Stretch);
        Layer(surface, "Fast radial burst", 7, 15, .085f, .19f, .07f, .18f, 7.6f, 16.7f,
            .23f, .13f, .28f, .9f, ParticleSystemRenderMode.Stretch);
        Layer(surface, "Pressure ripple along the ground", 4, 1, .48f, .48f, 1.1f, 1.1f, 0, 0,
            0, 0, 6.85f, .58f, ParticleSystemRenderMode.HorizontalBillboard);
    }

    ParticleSystem Layer(Material surface, string name, float style, int count, float minLife, float maxLife,
        float minSize, float maxSize, float minSpeed, float maxSpeed, float spread, float gravity,
        float finalScale, float opacity, ParticleSystemRenderMode mode, float delay = 0f)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, false);
        if (style == 2 || style == 4) child.transform.localPosition = Vector3.down * .44f;
        if (style == 1) child.transform.localPosition = Vector3.up * .20f;

        var system = child.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        system.useAutoRandomSeed = false;
        system.randomSeed = (uint)(143 + style * 17 + delay * 1000);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = maxLife;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startColor = new Color(1, 1, 1, opacity);
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.gravityModifier = gravity;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = system.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(delay, (short)count) });
        var shape = system.shape;
        shape.enabled = spread > 0;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = spread;
        if (style == 1 || (style == 0 && delay > 0f))
        {
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }
        if (style == 2)
        {
            shape.scale = new Vector3(1, .13f, 1);
            shape.sphericalDirectionAmount = .9f;
        }

        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = maxSpeed;
        limit.drag = style == 3 || style == 7 ? 1.43f : 3.7f;

        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0, style == 0 ? .34f : .66f),
                new Keyframe(.23f, style == 3 ? .87f : 1.31f), new Keyframe(1, finalScale)));

        var rotation = system.rotationOverLifetime;
        rotation.enabled = style < 3;
        rotation.z = new ParticleSystem.MinMaxCurve(-.65f, .72f);

        var renderer = child.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = surface;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.renderMode = mode;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.sortingFudge = style == 1 ? .2f : 0f;
        renderer.maxParticleSize = .64f;
        renderer.lengthScale = style == 7 ? 2.65f : 1.65f;
        renderer.velocityScale = style == 7 ? .11f : .055f;
        if (mode != ParticleSystemRenderMode.Mesh)
        {
            renderer.SetActiveVertexStreams(Streams);
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Style", style);
            renderer.SetPropertyBlock(properties);
            system.Play();
        }
        return system;
    }

    void PlayDebris(Material surface, Mesh fragment)
    {
        var particles = Layer(surface, "Tumbling shell fragments", 6, 14,
            1.06f, 2.24f, .08f, .25f, 3.4f, 8.25f, .22f, 1.13f,
            1f, 1f, ParticleSystemRenderMode.Mesh);
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.mesh = fragment;
        renderer.receiveShadows = true;
        var main = particles.main;
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(-2.7f, 2.7f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(-2.7f, 2.7f);
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-9.2f, 11.7f);
        spin.y = new ParticleSystem.MinMaxCurve(-10.4f, 9.1f);
        spin.z = new ParticleSystem.MinMaxCurve(-10f, 10f);
        var collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.collidesWith = 1;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.dampen = .39f;
        collision.bounce = .43f;
        collision.lifetimeLoss = .24f;
        collision.sendCollisionMessages = false;
        particles.Play();
    }

    void Update()
    {
        if (flash == null || !flash.enabled) return;
        elapsed += Time.deltaTime;
        flash.intensity = 4.9f * Mathf.Exp(-19f * elapsed);
        if (elapsed > .24f) flash.enabled = false;
    }

    void OnDestroy()
    {
        if (ownedMaterial != null) Destroy(ownedMaterial);
    }
}
