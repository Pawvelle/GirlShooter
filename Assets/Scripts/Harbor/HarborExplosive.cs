using System;
using UnityEngine;

public sealed class HarborExplosive : MonoBehaviour
{
    public static event Action<HarborExplosive, Vector3, float, int> Detonated;

    [SerializeField] float blastRadius = 6.8f;
    [SerializeField] int maxDamage = 95;
    [SerializeField] int maxHealth = 25;

    [SerializeField] Material blastSurface;
    [SerializeField] Material debrisSurface;
    [SerializeField] Mesh fragment;
    HarborBlastVisuals visuals;
    int health;

    public void Configure(Material surface, Material shell, Mesh shard)
    {
        blastSurface = surface;
        debrisSurface = shell;
        fragment = shard;
    }
    public bool Exploded { get; private set; }

    void Awake() => ResetCanister();

    public void ResetCanister()
    {
        if (visuals != null) Destroy(visuals.gameObject);
        visuals = null;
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
        visuals = HarborBlastVisuals.Spawn(center, blastSurface, debrisSurface, fragment);
        gameObject.SetActive(false);
        Detonated?.Invoke(this, center, blastRadius, maxDamage);
    }
}
