using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class HarborSound : MonoBehaviour
{
    [SerializeField] AudioClip bed;
    [SerializeField] AudioClip pulse;
    AudioSource ambience, tension, effects;
    AudioClip hit, confirmed, head, signal, alert, steel, cloth, step, injury, blast;
    float threat;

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
        hit = Tone("Contact", .095f, 970f, 610f, .42f, .31f);
        head = Tone("Critical", .145f, 1440f, 1790f, .29f, .22f);
        confirmed = Tone("Clear", .23f, 640f, 858f, .40f, .12f);
        signal = Tone("Relay", .39f, 410f, 654f, .30f, .05f);
        alert = Tone("Warning", .55f, 480f, 245f, .62f, .07f);
        steel = Tone("Steel strike", .16f, 1990f, 1040f, .31f, .68f);
        cloth = Tone("Cloth strike", .105f, 130f, 57f, .63f, .28f);
        step = Tone("Wet step", .15f, 108f, 63f, .42f, .55f);
        blast = BlastCue();
        injury = Tone("Body impact", .17f, 82f, 40f, .52f, .24f);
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
        tension.volume = Mathf.Lerp(tension.volume, threat * .48f, blend);
        ambience.volume = Mathf.Lerp(ambience.volume, Mathf.Lerp(.33f, .22f, threat), blend);
    }

    public void Threat(float level) => threat = level;
    public void Signal(bool urgent) => effects.PlayOneShot(urgent ? alert : signal, urgent ? .49f : .47f);
    public void Alert() => effects.PlayOneShot(alert, .79f);
    public void Confirm(bool critical, bool down) =>
        effects.PlayOneShot(down ? confirmed : critical ? head : hit, down ? .76f : .58f);
    public void Step(bool running) => effects.PlayOneShot(step, running ? .37f : .25f);
    public void Injury() => effects.PlayOneShot(injury, .64f);

    public void Impact(Vector3 where, bool body)
    {
        AudioListener listener = Camera.main != null ? Camera.main.GetComponent<AudioListener>() : null;
        float distance = listener == null ? 0f : Vector3.Distance(listener.transform.position, where);
        effects.PlayOneShot(body ? cloth : steel, Mathf.Lerp(.47f, .045f, Mathf.Clamp01(distance / 37f)));
    }

    public void Blast(Vector3 where)
    {
        var listener = Camera.main;
        float distance = listener == null ? 0f : Vector3.Distance(listener.transform.position, where);
        effects.PlayOneShot(blast, .78f / (1f + distance * .068f));
    }

    static AudioClip BlastCue()
    {
        const int sampleRate = 24000;
        var data = new float[sampleRate];
        var random = new System.Random(619);
        float phase = 0f, low = 0f, rumble = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / sampleRate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * .093f;
            rumble += (low - rumble) * .047f;
            phase += Mathf.Lerp(114f, 36f, Mathf.Clamp01(t * 6.2f)) * 2f * Mathf.PI / sampleRate;
            float attack = Mathf.Min(t * 710f, 1f);
            float crack = (noise - low) * Mathf.Exp(-39f * t) * .30f;
            float body = Mathf.Sin(phase) * Mathf.Exp(-9.5f * t) * .49f;
            float tail = (low * .28f + rumble * .62f) * (1f - t) * Mathf.Exp(-3.7f * t);
            data[i] = Mathf.Clamp((crack + body + tail) * attack, -.94f, .94f);
        }
        var clip = AudioClip.Create("Canister blast", data.Length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Tone(string name, float duration, float start, float end, float strength, float grit)
    {
        const int sampleRate = 24000;
        var data = new float[Mathf.CeilToInt(sampleRate * duration)];
        var random = new System.Random(57);
        float phase = 0f, noise = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / data.Length;
            phase += Mathf.Lerp(start, end, t) * (Mathf.PI * 2f / sampleRate);
            noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2f - 1f, .34f);
            float envelope = (1f - Mathf.Exp(-110f * t)) * Mathf.Pow(1f - t, 2.25f);
            float softTone = Mathf.Sin(phase) * .75f + Mathf.Sin(phase * 1.51f) * .25f;
            data[i] = (softTone * (1f - grit) + noise * grit) * envelope * strength;
        }
        var cue = AudioClip.Create(name, data.Length, 1, sampleRate, false);
        cue.SetData(data, 0);
        return cue;
    }

    void OnDestroy()
    {
        foreach (var clip in new[] { hit, confirmed, head, signal, alert, steel, cloth, step, injury, blast })
            if (clip != null) Destroy(clip);
    }
}
