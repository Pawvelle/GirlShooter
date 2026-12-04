using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class HarborSound : MonoBehaviour
{
    const int Rate = 44100;

    [SerializeField] AudioClip bed;
    [SerializeField] AudioClip pulse;
    AudioSource ambience, tension, effects;
    AudioClip hit, confirmed, head, signal, alert, steel, cloth, step, injury, blast;
    AudioClip lightPlate, heavyPlate, brake, landLight, landHeavy, casingClink;
    float threat, mixDip;

    public void Configure(AudioClip ambientLoop, AudioClip actionLoop)
    {
        bed = ambientLoop;
        pulse = actionLoop;
    }

    void Awake()
    {
        effects = GetComponent<AudioSource>();
        effects.playOnAwake = false;
        ambience = Loop(bed, .31f);
        tension = Loop(pulse, 0f);
        hit = TacticalHitCue(false);
        head = TacticalHitCue(true);
        confirmed = KnockdownCue();
        signal = Tone("Relay", .39f, 410f, 654f, .30f, .05f);
        alert = Tone("Warning", .55f, 480f, 245f, .62f, .07f);
        steel = SteelRicochetCue();
        cloth = BodyThudCue(false);
        step = SoleContact();
        lightPlate = PlateContact(false);
        heavyPlate = PlateContact(true);
        blast = BlastCue();
        injury = BodyThudCue(true);
        brake = SkidBrakeCue();
        landLight = LandCue(false);
        landHeavy = LandCue(true);
        casingClink = CasingClinkCue();
    }

    AudioSource Loop(AudioClip clip, float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        source.volume = volume;
        if (clip != null) source.Play();
        return source;
    }

    void Update()
    {
        float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.8f);
        mixDip = Mathf.MoveTowards(mixDip, 0f, Time.unscaledDeltaTime * 4.6f);
        tension.volume = Mathf.Lerp(tension.volume, threat * .42f * (1f - .48f * mixDip), blend);
        ambience.volume = Mathf.Lerp(ambience.volume, Mathf.Lerp(.33f, .22f, threat), blend);
    }

    public void Threat(float level) => threat = level;
    public void Signal(bool urgent) => effects.PlayOneShot(urgent ? alert : signal, urgent ? .49f : .47f);
    public void Alert() => effects.PlayOneShot(alert, .79f);
    public void Confirm(bool critical, bool down) =>
        effects.PlayOneShot(down ? confirmed : critical ? head : hit, down ? .62f : critical ? .44f : .34f);
    public void Step(bool running)
    {
        effects.pitch = Random.Range(0.95f, 1.05f);
        effects.PlayOneShot(step, running ? .42f : .26f);
    }
    public void Brake()
    {
        effects.pitch = Random.Range(0.95f, 1.06f);
        effects.PlayOneShot(brake, .46f);
    }
    public void Land(bool heavy)
    {
        effects.pitch = Random.Range(0.96f, 1.04f);
        effects.PlayOneShot(heavy ? landHeavy : landLight, heavy ? .58f : .38f);
    }
    public void CasingClink()
    {
        effects.pitch = Random.Range(0.92f, 1.10f);
        effects.PlayOneShot(casingClink, .22f);
    }
    public void Injury() => effects.PlayOneShot(injury, .78f);

    public void Impact(Vector3 where, bool body, bool armor = false, bool strong = false)
    {
        AudioListener listener = Camera.main != null ? Camera.main.GetComponent<AudioListener>() : null;
        float distance = listener == null ? 0f : Vector3.Distance(listener.transform.position, where);
        AudioClip clip = armor ? (strong ? heavyPlate : lightPlate) : body ? cloth : steel;
        float volume = armor ? (strong ? .92f : .68f) : body ? .56f : .54f;
        effects.pitch = Random.Range(0.94f, 1.06f);
        effects.PlayOneShot(clip, volume / (1f + distance * .042f));
        if (armor) mixDip = strong ? 1f : .5f;
    }

    public void Blast(Vector3 where)
    {
        var listener = Camera.main;
        float distance = listener == null ? 0f : Vector3.Distance(listener.transform.position, where);
        effects.pitch = 1f;
        effects.PlayOneShot(blast, .96f / (1f + distance * .055f));
        mixDip = 1f;
    }

    static AudioClip TacticalHitCue(bool crit)
    {
        float dur = crit ? 0.085f : 0.036f;
        var data = new float[Mathf.CeilToInt(Rate * dur)];
        var rng = new System.Random(crit ? 213 : 109);
        float p1 = 0f, p2 = 0f, pSub = 0f, lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.34f * (n - lp);
            float attack = Mathf.Min(t / 0.0004f, 1f);
            if (crit)
            {
                // Crisp metallic weakpoint dink + tight sub punch
                p1 += 2f * Mathf.PI * 2460f / Rate;
                p2 += 2f * Mathf.PI * 3890f / Rate;
                pSub += 2f * Mathf.PI * Mathf.Lerp(160f, 58f, Mathf.Clamp01(t * 25f)) / Rate;
                float dink = (0.58f * Mathf.Sin(p1) + 0.42f * Mathf.Sin(p2)) * Mathf.Exp(-38f * t);
                float thud = Mathf.Sin(pSub) * Mathf.Exp(-48f * t);
                float grit = (n - lp) * Mathf.Exp(-140f * t);
                data[i] = Mathf.Clamp((0.46f * dink + 0.42f * thud + 0.25f * grit) * attack, -0.95f, 0.95f);
            }
            else
            {
                // Tight 32ms dry tactical punch-tick
                pSub += 2f * Mathf.PI * Mathf.Lerp(210f, 74f, Mathf.Clamp01(t * 32f)) / Rate;
                float tick = (n - lp) * Mathf.Exp(-160f * t);
                float punch = Mathf.Sin(pSub) * Mathf.Exp(-95f * t);
                data[i] = Mathf.Clamp((0.52f * punch + 0.40f * tick) * attack, -0.92f, 0.92f);
            }
        }
        return BuildClip(crit ? "Crit tactical cue" : "Hit tactical cue", data);
    }

    static AudioClip KnockdownCue()
    {
        const float dur = 0.28f;
        var data = new float[Mathf.CeilToInt(Rate * dur)];
        var rng = new System.Random(307);
        float pSub = 0f, pMetal = 0f, lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.16f * (n - lp);
            pSub += 2f * Mathf.PI * Mathf.Lerp(132f, 38f, Mathf.Clamp01(t * 6.5f)) / Rate;
            pMetal += 2f * Mathf.PI * Mathf.Lerp(920f, 290f, Mathf.Clamp01(t * 5.2f)) / Rate;
            float attack = Mathf.Min(t / 0.0005f, 1f);
            float sub = Mathf.Sin(pSub) * Mathf.Exp(-12.5f * t);
            float crunch = Mathf.Sin(pMetal) * 0.35f * Mathf.Exp(-24f * t) + lp * 0.55f * Mathf.Exp(-20f * t);
            float transient = (n - lp) * 0.45f * Mathf.Exp(-95f * t);
            data[i] = Mathf.Clamp((float)System.Math.Tanh((0.68f * sub + crunch + transient) * 1.4f) * attack, -0.95f, 0.95f);
        }
        return BuildClip("Knockdown crunch", data);
    }

    static AudioClip SteelRicochetCue()
    {
        const float dur = 0.19f;
        var data = new float[Mathf.CeilToInt(Rate * dur)];
        var rng = new System.Random(419);
        float p1 = 0f, p2 = 0f, p3 = 0f, lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.25f * (n - lp);
            p1 += 2f * Mathf.PI * 1180f / Rate;
            p2 += 2f * Mathf.PI * 2680f / Rate;
            p3 += 2f * Mathf.PI * 4320f / Rate;
            float attack = Mathf.Min(t / 0.0003f, 1f);
            float crack = (n - lp) * Mathf.Exp(-120f * t) * 0.65f;
            float ring = (0.42f * Mathf.Sin(p1) * Mathf.Exp(-26f * t)
                + 0.36f * Mathf.Sin(p2) * Mathf.Exp(-38f * t)
                + 0.24f * Mathf.Sin(p3) * Mathf.Exp(-54f * t));
            data[i] = Mathf.Clamp((crack + ring) * attack, -0.92f, 0.92f);
        }
        return BuildClip("Concrete steel impact", data);
    }

    static AudioClip BodyThudCue(bool self)
    {
        float dur = self ? 0.20f : 0.11f;
        var data = new float[Mathf.CeilToInt(Rate * dur)];
        var rng = new System.Random(self ? 521 : 509);
        float pSub = 0f, lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (self ? 0.06f : 0.11f) * (n - lp);
            pSub += 2f * Mathf.PI * Mathf.Lerp(self ? 115f : 145f, self ? 36f : 48f, Mathf.Clamp01(t * 14f)) / Rate;
            float attack = Mathf.Min(t / 0.0006f, 1f);
            float thud = Mathf.Sin(pSub) * Mathf.Exp(-(self ? 15f : 28f) * t);
            float slap = (n - lp) * Mathf.Exp(-110f * t) * 0.28f;
            data[i] = Mathf.Clamp((0.68f * thud + 0.55f * lp * Mathf.Exp(-22f * t) + slap) * attack, -0.92f, 0.92f);
        }
        return BuildClip(self ? "Player heavy impact" : "Body thud", data);
    }

    static AudioClip SoleContact()
    {
        var samples = new float[Mathf.CeilToInt(Rate * 0.15f)];
        var rng = new System.Random(782);
        float sole = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            sole += .12f * (n - sole);
            float heel = Mathf.Sin(2f * Mathf.PI * (108f * t - 135f * t * t)) * Mathf.Exp(-44f * t);
            float scuff = sole * Mathf.Exp(-Mathf.Abs(t - .034f) * 52f);
            samples[i] = (.44f * heel + .58f * scuff) * Mathf.Min(t * 1500f, 1f);
        }
        return BuildClip("Rubber sole on dry quay", samples);
    }

    static AudioClip SkidBrakeCue()
    {
        var data = new float[Mathf.CeilToInt(Rate * 0.20f)];
        var rng = new System.Random(811);
        float lp = 0f, prevLp = 0f, pHeel = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.24f * (n - lp);
            float band = lp - 0.88f * prevLp;
            prevLp = lp;
            pHeel += 2f * Mathf.PI * Mathf.Lerp(120f, 52f, Mathf.Clamp01(t * 12f)) / Rate;
            float grit = band * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)) * Mathf.Exp(-9f * t);
            float heel = Mathf.Sin(pHeel) * Mathf.Exp(-32f * t) * 0.42f;
            data[i] = Mathf.Clamp((grit * 1.15f + heel) * Mathf.Min(t * 900f, 1f), -0.88f, 0.88f);
        }
        return BuildClip("Boot skid brake", data);
    }

    static AudioClip LandCue(bool heavy)
    {
        var data = new float[Mathf.CeilToInt(Rate * 0.16f)];
        var rng = new System.Random(heavy ? 907 : 911);
        float lp = 0f, p1 = 0f, p2 = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.08f * (n - lp);
            p1 += 2f * Mathf.PI * Mathf.Lerp(heavy ? 128f : 112f, 38f, Mathf.Clamp01(t * 16f)) / Rate;
            p2 += 2f * Mathf.PI * Mathf.Lerp(95f, 34f, Mathf.Clamp01(Mathf.Max(0f, t - 0.022f) * 18f)) / Rate;
            float boot1 = (Mathf.Sin(p1) * 0.58f + lp * 0.45f) * Mathf.Exp(-26f * t);
            float dt2 = Mathf.Max(0f, t - 0.022f);
            float boot2 = t > 0.022f ? (Mathf.Sin(p2) * 0.42f + lp * 0.30f) * Mathf.Exp(-30f * dt2) : 0f;
            float slap = (n - lp) * 0.25f * Mathf.Exp(-95f * t);
            float scale = heavy ? 1.15f : 0.78f;
            data[i] = Mathf.Clamp((boot1 + boot2 + slap) * scale * Mathf.Min(t * 1400f, 1f), -0.94f, 0.94f);
        }
        return BuildClip(heavy ? "Heavy two-boot landing" : "Boot landing", data);
    }

    static AudioClip CasingClinkCue()
    {
        var data = new float[Mathf.CeilToInt(Rate * 0.18f)];
        float p1 = 0f, p2 = 0f, p3 = 0f;
        float[] hits = { 0f, 0.058f, 0.105f };
        float[] gains = { 0.48f, 0.26f, 0.14f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            p1 += 2f * Mathf.PI * 3840f / Rate;
            p2 += 2f * Mathf.PI * 6210f / Rate;
            p3 += 2f * Mathf.PI * 9420f / Rate;
            float sum = 0f;
            for (int h = 0; h < hits.Length; h++)
            {
                if (t < hits[h]) continue;
                float dt = t - hits[h];
                float env = Mathf.Min(dt * 4500f, 1f) * Mathf.Exp(-95f * dt);
                sum += gains[h] * env * (0.48f * Mathf.Sin(p1) + 0.34f * Mathf.Sin(p2) + 0.22f * Mathf.Sin(p3));
            }
            data[i] = Mathf.Clamp(sum, -0.8f, 0.8f);
        }
        return BuildClip("Brass casing bounce", data);
    }

    static AudioClip PlateContact(bool heavy)
    {
        var samples = new float[Mathf.CeilToInt(Rate * (heavy ? .30f : .16f))];
        var rng = new System.Random(heavy ? 641 : 613);
        float lp = 0f;
        float p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f, pSub = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += 0.15f * (n - lp);
            p1 += 2f * Mathf.PI * (heavy ? 520f : 1180f) / Rate;
            p2 += 2f * Mathf.PI * (heavy ? 1140f : 2140f) / Rate;
            p3 += 2f * Mathf.PI * (heavy ? 2180f : 3410f) / Rate;
            p4 += 2f * Mathf.PI * (heavy ? 3640f : 5120f) / Rate;
            pSub += 2f * Mathf.PI * Mathf.Lerp(145f, 44f, Mathf.Clamp01(t * 14f)) / Rate;
            float attack = Mathf.Min(t * 2200f, 1f);
            float crack = (n - lp) * Mathf.Exp(-145f * t) * (heavy ? 0.58f : 0.42f);
            float plate = 0.34f * Mathf.Sin(p1) * Mathf.Exp(-28f * t)
                + 0.30f * Mathf.Sin(p2) * Mathf.Exp(-38f * t)
                + 0.22f * Mathf.Sin(p3) * Mathf.Exp(-52f * t)
                + 0.15f * Mathf.Sin(p4) * Mathf.Exp(-72f * t);
            float shell = heavy ? (Mathf.Sin(pSub) * 0.46f + lp * 0.42f) * Mathf.Exp(-15f * t) : 0f;
            samples[i] = Mathf.Clamp((float)System.Math.Tanh((crack + plate + shell) * 1.25f) * attack, -0.94f, 0.94f);
        }
        return BuildClip(heavy ? "Chassis break" : "Armor contact", samples);
    }

    static AudioClip BlastCue()
    {
        const float dur = 1.55f;
        var data = new float[Mathf.CeilToInt(Rate * dur)];
        var random = new System.Random(619);
        float phase = 0f, low = 0f, rumble = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * .055f;
            rumble += (low - rumble) * .028f;
            phase += Mathf.Lerp(85f, 26f, Mathf.Clamp01(t * 5.2f)) * 2f * Mathf.PI / Rate;
            float attack = Mathf.Min(t * 1800f, 1f);
            float crack = (noise - low) * Mathf.Exp(-44f * t) * .62f;
            float shock = Mathf.Sin(phase) * Mathf.Exp(-7.2f * t) * .74f;
            float shrapnel = (noise - low) * Mathf.Clamp01(t * 14f) * Mathf.Exp(-11f * t) * .28f;
            float tail = (low * .34f + rumble * .78f) * Mathf.Exp(-2.35f * t);
            float fade = Mathf.Clamp01((dur - t) / 0.08f);
            data[i] = Mathf.Clamp((float)System.Math.Tanh((crack + shock + shrapnel + tail) * 1.38f) * attack * fade, -.96f, .96f);
        }
        return BuildClip("Canister blast", data);
    }

    static AudioClip Tone(string name, float duration, float start, float end, float strength, float grit)
    {
        var data = new float[Mathf.CeilToInt(Rate * duration)];
        var random = new System.Random(57);
        float phase = 0f, noise = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / data.Length;
            phase += Mathf.Lerp(start, end, t) * (Mathf.PI * 2f / Rate);
            noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2f - 1f, .34f);
            float envelope = (1f - Mathf.Exp(-110f * t)) * Mathf.Pow(1f - t, 2.25f);
            float softTone = Mathf.Sin(phase) * .75f + Mathf.Sin(phase * 1.51f) * .25f;
            data[i] = (softTone * (1f - grit) + noise * grit) * envelope * strength;
        }
        return BuildClip(name, data);
    }

    static AudioClip BuildClip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDestroy()
    {
        foreach (var clip in new[] { hit, confirmed, head, signal, alert, steel, cloth, step, injury, blast, lightPlate, heavyPlate, brake, landLight, landHeavy, casingClink })
            if (clip != null) Destroy(clip);
    }
}
