using System;
using UnityEngine;

public sealed class HarborExplosive : MonoBehaviour
{
    public static event Action<HarborExplosive, Vector3, float, int> Detonated;

    [SerializeField] float blastRadius = 6.8f;
    [SerializeField] int maxDamage = 95;
    [SerializeField] int maxHealth = 25;

    int health;
    public bool Exploded { get; private set; }

    void Awake() => ResetCanister();

    public void ResetCanister()
    {
        health = maxHealth;
        Exploded = false;
        gameObject.SetActive(true);
    }

    public void ApplyHit(int damage)
    {
        if (Exploded) return;
        health -= damage;
        if (health <= 0) Detonate();
    }

    public void Detonate()
    {
        if (Exploded) return;
        Exploded = true;
        Vector3 center = transform.position + Vector3.up * 0.55f;
        SpawnBlastVisuals(center);
        gameObject.SetActive(false);
        Detonated?.Invoke(this, center, blastRadius, maxDamage);
    }

    static void SpawnBlastVisuals(Vector3 center)
    {
        var host = new GameObject("Canister Blast");
        host.transform.position = center;

        var flash = host.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.color = new Color(1f, 0.52f, 0.18f);
        flash.range = 15f;
        flash.intensity = 10f;

        var ps = host.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.36f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.92f, 0.55f, 1f),
            new Color(1f, 0.28f, 0.14f, 1f));
        main.gravityModifier = 0.35f;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var ren = host.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.lengthScale = 1.65f;

        ps.Emit(70);
        Destroy(host, 1.2f);
    }
}
