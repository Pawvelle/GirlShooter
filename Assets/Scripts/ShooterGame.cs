using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class ShooterGame : MonoBehaviour
{
    public const float GroundY = -3.35f;
    const float CamY = 0.15f;

    public static ShooterGame I { get; private set; }

    public int Round { get; private set; }
    public int Score { get; private set; }
    public int Best { get; private set; }
    public int Wave { get; private set; } = 1;
    public PlayerActor Player { get; private set; }
    public bool Playing => phase == Phase.Play;
    public float ShootLock { get; private set; }
    public IReadOnlyList<EnemyActor> Enemies => enemies;

    enum Phase { Title, Play, Over }

    Camera cam;
    Phase phase = Phase.Title;
    readonly List<EnemyActor> enemies = new List<EnemyActor>();
    readonly List<BulletActor> bullets = new List<BulletActor>();
    readonly List<PickupActor> pickups = new List<PickupActor>();
    readonly List<SparkActor> sparks = new List<SparkActor>();
    Transform combat;
    GameObject decor;
    Transform titleDrone;
    float played;
    float spawnTimer;
    float shake;
    float bannerLeft;
    float titleArm = 0.6f;
    string banner = "";
    int best;
    Texture2D white;
    Texture2D titleTex, subTex, controlsTex, startTex, hintTex, failTex, againTex;
    Texture2D scoreTex, bestTex, roundTex, waveATex, waveBTex, bannerATex, bannerBTex;
    Texture2D[] digits = new Texture2D[10];
    Texture2D[] bannerDigits = new Texture2D[10];
    AudioSource audioSrc;
    AudioClip shootClip, hitClip, hurtClip, jumpClip, pickClip;

    void Awake()
    {
        I = this;
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 40f;
        if (GetComponent<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
        Art.Build();
        BuildAudio();
        LoadUi();
        BuildCity();
        ShowTitle();
        Application.targetFrameRate = 60;
    }

    void Update()
    {
        FitCamera();
        if (phase == Phase.Title && titleDrone != null)
        {
            Vector3 bob = titleDrone.position;
            bob.y = 3.2f + Mathf.Sin(Time.time * 1.7f) * 0.16f;
            titleDrone.position = bob;
        }

        if (phase == Phase.Title)
        {
            titleArm -= Time.deltaTime;
            bool start = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            if (titleArm <= 0f && start)
                BeginRound();
            return;
        }

        if (phase == Phase.Over)
        {
            if (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(0))
                BeginRound();
            return;
        }

        if (ShootLock > 0f) ShootLock -= Time.deltaTime;
        played += Time.deltaTime;
        int waveNow = 1 + Mathf.FloorToInt(played / 32f);
        if (waveNow != Wave)
        {
            Wave = waveNow;
            ShowBanner("第 " + Wave + " 波");
        }

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f && enemies.Count < 7)
        {
            SpawnEnemy();
            float ramp = Mathf.Clamp01(played / 110f);
            spawnTimer = Mathf.Lerp(1.65f, 0.5f, ramp);
        }

        if (bannerLeft > 0f) bannerLeft -= Time.deltaTime;
    }

    void LateUpdate()
    {
        Vector3 pos = new Vector3(0f, CamY, -10f);
        if (shake > 0f)
        {
            shake = Mathf.Max(0f, shake - Time.deltaTime * 1.5f);
            pos.x += (Mathf.PerlinNoise(Time.time * 48f, 0.2f) - 0.5f) * shake;
            pos.y += (Mathf.PerlinNoise(0.2f, Time.time * 48f) - 0.5f) * shake;
        }
        cam.transform.position = pos;
    }

    void BeginRound()
    {
        Round++;
        if (combat != null) Destroy(combat.gameObject);
        if (decor != null) Destroy(decor);
        decor = null;
        titleDrone = null;
        combat = new GameObject("Combat").transform;
        enemies.Clear();
        bullets.Clear();
        pickups.Clear();
        sparks.Clear();
        Score = 0;
        played = 0f;
        Wave = 1;
        spawnTimer = 1.8f;
        ShootLock = 0.3f;
        bannerLeft = 0f;
        phase = Phase.Play;
        Player = SpawnPlayer();
    }

    public void GameOver()
    {
        if (phase != Phase.Play) return;
        phase = Phase.Over;
        if (Score > best) best = Score;
        Best = best;
        AddShake(0.28f);
    }

    public void AddShake(float amount)
    {
        shake = Mathf.Clamp(shake + amount, 0f, 0.38f);
    }

    public void AddScore(int amount)
    {
        Score += amount;
    }

    void ShowBanner(string text)
    {
        banner = text;
        bannerLeft = 2.2f;
    }

    PlayerActor SpawnPlayer()
    {
        var go = new GameObject("Riko");
        go.transform.SetParent(combat, false);
        go.transform.position = new Vector3(-3.2f, GroundY, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art.RicoIdle;
        sr.sortingOrder = 10;
        AddShadow(go.transform);
        var actor = go.AddComponent<PlayerActor>();
        actor.Init(Round);
        return actor;
    }

    void SpawnEnemy()
    {
        float roll = Random.value;
        EnemyKind kind;
        if (Wave < 2)
            kind = roll < 0.72f ? EnemyKind.Drone : EnemyKind.Dasher;
        else if (roll < 0.42f)
            kind = EnemyKind.Drone;
        else if (roll < 0.74f)
            kind = EnemyKind.Raider;
        else
            kind = EnemyKind.Dasher;

        float x = Random.value < 0.5f ? -9.3f : 9.3f;
        var go = new GameObject(kind.ToString());
        go.transform.SetParent(combat, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 8;
        var actor = go.AddComponent<EnemyActor>();
        actor.Init(kind, x, Round, sr);
        if (kind == EnemyKind.Raider) AddShadow(go.transform);
        enemies.Add(actor);
    }

    public void Fire(Vector2 pos, Vector2 dir, bool friendly)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();
        var go = new GameObject(friendly ? "Shot" : "HostileShot");
        go.transform.SetParent(combat, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = friendly ? Art.Bullet : Art.EnemyBullet;
        sr.sortingOrder = 12;
        var bullet = go.AddComponent<BulletActor>();
        bullet.Init(dir, friendly ? 15.5f : 6.6f, friendly, Round);
        bullets.Add(bullet);
        if (!friendly) return;

        var flashGo = new GameObject("Muzzle");
        flashGo.transform.SetParent(combat, false);
        flashGo.transform.position = pos;
        var flash = flashGo.AddComponent<SpriteRenderer>();
        flash.sprite = Art.Flash;
        flash.sortingOrder = 13;
        flashGo.AddComponent<FlashActor>().Arm(Round);
        PlayClip(shootClip, 0.45f);
    }

    public void KillEnemy(EnemyActor enemy)
    {
        if (!enemies.Remove(enemy)) return;
        AddScore(enemy.Points);
        PlayClip(hitClip, 0.55f);
        AddShake(0.05f);
        Burst(enemy.transform.position, enemy.Tint);
        if (pickups.Count < 2 && Random.value < 0.2f)
            SpawnPickup(enemy.transform.position);
        Destroy(enemy.gameObject);
    }

    public void DespawnBullet(BulletActor bullet)
    {
        bullets.Remove(bullet);
        if (bullet != null) Destroy(bullet.gameObject);
    }

    public void DespawnSpark(SparkActor spark)
    {
        sparks.Remove(spark);
        if (spark != null) Destroy(spark.gameObject);
    }

    public void Collect(PickupActor pickup)
    {
        if (!pickups.Remove(pickup)) return;
        if (Player != null && Player.Hp < Player.MaxHp) Player.Heal(2);
        else AddScore(50);
        PlayClip(pickClip, 0.7f);
        Destroy(pickup.gameObject);
    }

    void SpawnPickup(Vector3 pos)
    {
        var go = new GameObject("Medkit");
        go.transform.SetParent(combat, false);
        go.transform.position = new Vector3(Mathf.Clamp(pos.x, -8f, 8f), GroundY + 0.55f, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art.Medkit;
        sr.sortingOrder = 6;
        var pickup = go.AddComponent<PickupActor>();
        pickup.Init(go.transform.position.x, Round);
        pickups.Add(pickup);
    }

    void Burst(Vector3 pos, Color color)
    {
        for (int i = 0; i < 6; i++)
        {
            var go = new GameObject("Spark");
            go.transform.SetParent(combat, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Spark;
            sr.sortingOrder = 14;
            sr.color = color;
            var spark = go.AddComponent<SparkActor>();
            spark.Init(Random.insideUnitCircle.normalized * Random.Range(2.5f, 6f), Round);
            sparks.Add(spark);
        }
    }

    void AddShadow(Transform parent)
    {
        var go = new GameObject("Shadow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        go.transform.localScale = new Vector3(1.15f, 0.45f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art.Shadow;
        sr.sortingOrder = 3;
    }

    void ShowTitle()
    {
        decor = new GameObject("TitleDecor");
        var rico = DecorSprite("TitleRiko", Art.RicoIdle, new Vector3(-5.3f, GroundY, 0f), 10, false);
        AddShadow(rico.transform);
        var raider = DecorSprite("TitleRaider", Art.Raider, new Vector3(6.5f, GroundY, 0f), 8, true);
        AddShadow(raider.transform);
        var drone = DecorSprite("TitleDrone", Art.Drone, new Vector3(7.5f, 3.2f, 0f), 8, false);
        drone.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
        titleDrone = drone.transform;
    }

    SpriteRenderer DecorSprite(string name, Sprite sprite, Vector3 pos, int order, bool flip)
    {
        var go = new GameObject(name);
        go.transform.SetParent(decor.transform, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.flipX = flip;
        return sr;
    }

    void FitCamera()
    {
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        cam.orthographicSize = Mathf.Max(5.35f, 9.15f / aspect);
    }

    public void PlayJump() { PlayClip(jumpClip, 0.4f); }
    public void PlayHurt() { PlayClip(hurtClip, 0.65f); }

    void PlayClip(AudioClip clip, float volume)
    {
        if (clip != null && audioSrc != null) audioSrc.PlayOneShot(clip, volume);
    }

    void LoadUi()
    {
        titleTex = LoadPng("title.png");
        subTex = LoadPng("subtitle.png");
        controlsTex = LoadPng("controls.png");
        startTex = LoadPng("start.png");
        hintTex = LoadPng("hint.png");
        failTex = LoadPng("fail.png");
        againTex = LoadPng("again.png");
        scoreTex = LoadPng("score.png");
        bestTex = LoadPng("best.png");
        roundTex = LoadPng("roundscore.png");
        waveATex = LoadPng("wave_a.png");
        waveBTex = LoadPng("wave_b.png");
        bannerATex = LoadPng("banner_a.png");
        bannerBTex = LoadPng("banner_b.png");
        for (int i = 0; i < 10; i++)
        {
            digits[i] = LoadPng("d" + i + ".png");
            bannerDigits[i] = LoadPng("bd" + i + ".png");
        }
    }

    static Texture2D LoadPng(string file)
    {
        string path = Path.Combine(Application.streamingAssetsPath, "ui", file);
        var bytes = File.ReadAllBytes(path);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        ImageConversion.LoadImage(tex, bytes);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    void BuildAudio()
    {
        shootClip = Noise(0.07f, 1400f, 0.35f, 3);
        hitClip = Tone(0.09f, 620f, 0.4f);
        hurtClip = Noise(0.16f, 180f, 0.45f, 9);
        jumpClip = Sweep(0.09f, 320f, 640f, 0.35f);
        pickClip = Tone(0.12f, 880f, 0.35f);
    }

    static AudioClip Tone(float dur, float freq, float amp)
    {
        return MakeClip(dur, delegate (int i, int n, float t)
        {
            float env = 1f - (float)i / n;
            return Mathf.Sin(t * freq * Mathf.PI * 2f) * env * env * amp;
        });
    }

    static AudioClip Sweep(float dur, float a, float b, float amp)
    {
        return MakeClip(dur, delegate (int i, int n, float t)
        {
            float env = 1f - (float)i / n;
            float freq = Mathf.Lerp(a, b, (float)i / n);
            return Mathf.Sin(t * freq * Mathf.PI * 2f) * env * amp;
        });
    }

    static AudioClip Noise(float dur, float tone, float amp, int seed)
    {
        var rng = new System.Random(seed);
        return MakeClip(dur, delegate (int i, int n, float t)
        {
            float env = Mathf.Pow(1f - (float)i / n, 1.6f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float sine = Mathf.Sin(t * tone * Mathf.PI * 2f);
            return (noise * 0.55f + sine * 0.45f) * env * amp;
        });
    }

    static AudioClip MakeClip(float dur, System.Func<int, int, float, float> sample)
    {
        const int rate = 22050;
        int n = Mathf.Max(1, (int)(rate * dur));
        var data = new float[n];
        for (int i = 0; i < n; i++)
            data[i] = Mathf.Clamp(sample(i, n, i / (float)rate), -1f, 1f);
        var clip = AudioClip.Create("sfx", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Backdrop world height is fixed so the painted roof line stays on GroundY.
    void BuildCity()
    {
        const int w = 480;
        const int h = 300;
        const float worldH = 22f;
        float bottom = CamY - worldH * 0.5f;
        float groundFrac = Mathf.Clamp01((GroundY - bottom) / worldH);
        int gy = Mathf.Clamp(Mathf.RoundToInt(groundFrac * (h - 1)), 8, h - 20);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = Mathf.InverseLerp(groundFrac, 1f, y / (float)(h - 1));
            Color sky = Color.Lerp(new Color(0.14f, 0.17f, 0.3f), new Color(0.03f, 0.035f, 0.08f), Mathf.Clamp01(t));
            if (y < gy) sky = new Color(0.1f, 0.11f, 0.15f);
            var sc = (Color32)sky;
            for (int x = 0; x < w; x++) px[y * w + x] = sc;
        }

        var rng = new System.Random(7);
        for (int i = 0; i < 80; i++)
        {
            int sx = rng.Next(0, w);
            int sy = rng.Next(gy + 30, h - 2);
            byte v = (byte)rng.Next(160, 240);
            px[sy * w + sx] = new Color32(v, v, (byte)Mathf.Min(255, v + 20), 255);
        }

        int moonX = (int)(w * 0.8f);
        int moonY = (int)(h * 0.78f);
        for (int y = moonY - 18; y <= moonY + 18; y++)
        {
            for (int x = moonX - 18; x <= moonX + 18; x++)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                int dx = x - moonX;
                int dy = y - moonY;
                if (dx * dx + dy * dy <= 15 * 15)
                    px[y * w + x] = new Color32(236, 228, 196, 255);
            }
        }

        Color32[] cols =
        {
            new Color32(16, 22, 42, 255),
            new Color32(28, 34, 58, 255),
            new Color32(18, 26, 48, 255),
            new Color32(12, 16, 32, 255)
        };
        int cursor = 8;
        while (cursor < w - 12)
        {
            int bw = rng.Next(20, 46);
            int bh = rng.Next(46, 128);
            Color32 col = cols[rng.Next(cols.Length)];
            for (int y = gy; y < gy + bh && y < h; y++)
                for (int x = cursor; x < cursor + bw && x < w; x++)
                    px[y * w + x] = col;
            for (int wy = gy + 8; wy < gy + bh - 6; wy += 8)
            {
                for (int wx = cursor + 4; wx < cursor + bw - 4; wx += 7)
                {
                    bool lit = rng.NextDouble() < 0.42;
                    Color32 wc = new Color32(8, 10, 18, 255);
                    if (lit)
                        wc = rng.NextDouble() < 0.7
                            ? new Color32(255, 204, 120, 255)
                            : new Color32(130, 206, 220, 255);
                    Stamp(px, w, h, wx, wy, 2, 3, wc);
                }
            }
            cursor += bw + rng.Next(6, 16);
        }

        var edge = new Color32(168, 176, 194, 255);
        var roof = new Color32(46, 50, 64, 255);
        for (int x = 0; x < w; x++)
        {
            px[gy * w + x] = edge;
            for (int k = 1; k <= 4; k++)
                if (gy - k >= 0) px[(gy - k) * w + x] = roof;
        }

        for (int wy = 10; wy < gy - 10; wy += 14)
        {
            for (int wx = 12; wx < w - 8; wx += 18)
            {
                if (rng.NextDouble() > 0.55) continue;
                Color32 wc = rng.NextDouble() < 0.5
                    ? new Color32(255, 196, 110, 255)
                    : new Color32(18, 22, 34, 255);
                Stamp(px, w, h, wx, wy, 3, 4, wc);
            }
        }

        float ppu = h / worldH;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        var go = new GameObject("City");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = -100;
        go.transform.position = new Vector3(0f, CamY, 2f);
    }

    static void Stamp(Color32[] px, int w, int h, int x, int y, int rw, int rh, Color32 color)
    {
        for (int oy = 0; oy < rh; oy++)
        {
            int yy = y + oy;
            if (yy < 0 || yy >= h) continue;
            for (int ox = 0; ox < rw; ox++)
            {
                int xx = x + ox;
                if (xx < 0 || xx >= w) continue;
                px[yy * w + xx] = color;
            }
        }
    }

    void OnGUI()
    {
        float s = Mathf.Max(0.6f, Screen.height / 780f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float vw = Screen.width / s;
        float vh = Screen.height / s;
        if (phase == Phase.Play || phase == Phase.Over)
            DrawHud(vw);
        if (phase == Phase.Play && played < 14f)
            DrawTex(hintTex, (vw - FitWidth(hintTex, 28f)) * 0.5f, vh - 52f, 28f, 1f - Mathf.Clamp01((played - 10f) / 4f));
        if (bannerLeft > 0f && phase == Phase.Play)
            DrawWaveBanner(vw, vh * 0.18f, 48f, bannerATex, bannerBTex, bannerDigits, Mathf.Clamp01(bannerLeft / 0.35f));
        if (phase == Phase.Play)
            DrawCrosshair(s);
        if (phase == Phase.Title)
            DrawTitle(vw, vh);
        if (phase == Phase.Over)
            DrawOver(vw, vh);
    }

    void DrawTitle(float vw, float vh)
    {
        Panel(vw * 0.5f - 340f, vh * 0.14f, 680f, 390f, 0.62f);
        float y = vh * 0.17f;
        y = DrawCentered(titleTex, vw, y, 78f) + 16f;
        y = DrawCentered(subTex, vw, y, 64f) + 18f;
        y = DrawCentered(controlsTex, vw, y, 58f) + 22f;
        DrawCentered(startTex, vw, y, 34f);
    }

    void DrawHud(float vw)
    {
        Panel(18f, 16f, 280f, 108f);
        int hp = Player != null ? Player.Hp : 0;
        int max = Player != null ? Player.MaxHp : 6;
        for (int i = 0; i < max; i++)
        {
            GUI.color = i < hp ? new Color(1f, 0.38f, 0.46f, 1f) : new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(34f + i * 22f, 28f, 16f, 16f), white);
        }
        GUI.color = new Color(0.95f, 0.95f, 0.98f, 1f);
        float x = 32f;
        x = DrawTex(scoreTex, x, 50f, 24f, 1f) + 8f;
        DrawNumber(x, 50f, Score, 24f, digits);
        DrawWaveLine(32f, 78f, 24f, Wave, waveATex, waveBTex, digits);
        GUI.color = Color.white;
    }

    void DrawOver(float vw, float vh)
    {
        Panel(vw * 0.5f - 280f, vh * 0.26f, 560f, 280f, 0.8f);
        float y = vh * 0.28f;
        y = DrawCentered(failTex, vw, y, 68f) + 16f;
        float row = FitWidth(roundTex, 30f) + 8f + NumberWidth(Score, 30f);
        float start = (vw - row) * 0.5f;
        float x = DrawTex(roundTex, start, y, 30f, 1f) + 8f;
        DrawNumber(x, y, Score, 30f, digits);
        y += 40f;
        row = FitWidth(bestTex, 30f) + 8f + NumberWidth(Best, 30f);
        start = (vw - row) * 0.5f;
        x = DrawTex(bestTex, start, y, 30f, 1f) + 8f;
        DrawNumber(x, y, Best, 30f, digits);
        y += 52f;
        DrawCentered(againTex, vw, y, 32f);
    }

    void DrawCrosshair(float s)
    {
        Vector2 m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / s;
        const float len = 8f;
        const float gap = 4f;
        const float t = 2f;
        GUI.color = new Color(1f, 0.95f, 0.82f, 0.95f);
        GUI.DrawTexture(new Rect(m.x - gap - len, m.y - 1f, len, t), white);
        GUI.DrawTexture(new Rect(m.x + gap, m.y - 1f, len, t), white);
        GUI.DrawTexture(new Rect(m.x - 1f, m.y - gap - len, t, len), white);
        GUI.DrawTexture(new Rect(m.x - 1f, m.y + gap, t, len), white);
        GUI.color = Color.white;
    }

    void Panel(float x, float y, float w, float h, float alpha = 0.52f)
    {
        GUI.color = new Color(0.02f, 0.03f, 0.06f, alpha);
        GUI.DrawTexture(new Rect(x, y, w, h), white);
        GUI.color = Color.white;
    }

    float DrawCentered(Texture2D tex, float vw, float y, float h)
    {
        float w = FitWidth(tex, h);
        DrawTex(tex, (vw - w) * 0.5f, y, h, 1f);
        return y + h;
    }

    float DrawTex(Texture2D tex, float x, float y, float h, float alpha)
    {
        if (tex == null) return x;
        float w = FitWidth(tex, h);
        Color prev = GUI.color;
        GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * alpha);
        GUI.DrawTexture(new Rect(x, y, w, h), tex);
        GUI.color = prev;
        return x + w;
    }

    static float FitWidth(Texture2D tex, float h)
    {
        if (tex == null || tex.height == 0) return 0f;
        return h * tex.width / tex.height;
    }

    void DrawWaveLine(float x, float y, float h, int wave, Texture2D prefix, Texture2D suffix, Texture2D[] figs)
    {
        x = DrawTex(prefix, x, y, h, 1f) + 4f;
        x = DrawNumber(x, y, wave, h, figs) + 4f;
        DrawTex(suffix, x, y, h, 1f);
    }

    void DrawWaveBanner(float vw, float y, float h, Texture2D prefix, Texture2D suffix, Texture2D[] figs, float alpha)
    {
        float w = FitWidth(prefix, h) + 4f + NumberWidth(Wave, h) + 4f + FitWidth(suffix, h);
        float x = (vw - w) * 0.5f;
        Color prev = GUI.color;
        GUI.color = new Color(1f, 0.94f, 0.84f, alpha);
        x = DrawTex(prefix, x, y, h, 1f) + 4f;
        x = DrawNumber(x, y, Wave, h, figs) + 4f;
        DrawTex(suffix, x, y, h, 1f);
        GUI.color = prev;
    }

    float DrawNumber(float x, float y, int value, float h, Texture2D[] figs)
    {
        string s = value.ToString();
        for (int i = 0; i < s.Length; i++)
        {
            int d = s[i] - '0';
            if (d < 0 || d > 9) continue;
            x = DrawTex(figs[d], x, y, h, 1f);
        }
        return x;
    }

    float NumberWidth(int value, float h)
    {
        Texture2D[] figs = h >= 40f ? bannerDigits : digits;
        float w = 0f;
        string s = value.ToString();
        for (int i = 0; i < s.Length; i++)
        {
            int d = s[i] - '0';
            if (d < 0 || d > 9) continue;
            w += FitWidth(figs[d], h);
        }
        return w;
    }

}

public enum EnemyKind
{
    Drone,
    Raider,
    Dasher
}

public class PlayerActor : MonoBehaviour
{
    public int MaxHp = 6;
    public int Hp = 6;
    public bool Alive => Hp > 0 && round == ShooterGame.I.Round;

    SpriteRenderer sr;
    int round;
    float facing = 1f;
    float vy;
    float fireCd;
    float invuln;
    float healFlash;
    float walk;
    bool grounded;

    public Vector2 Center => (Vector2)transform.position + Vector2.up * Body * 0.48f;
    float Body => sr.sprite.rect.height / sr.sprite.pixelsPerUnit;

    public void Init(int gameRound)
    {
        round = gameRound;
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        var game = ShooterGame.I;
        if (game == null || !game.Playing || round != game.Round || Hp <= 0) return;

        float dt = Time.deltaTime;
        float move = Input.GetAxisRaw("Horizontal");
        Vector3 mouse = gameCameraMouse();
        Vector2 aim = (Vector2)mouse - Muzzle();
        if (aim.sqrMagnitude > 0.04f) facing = aim.x >= 0f ? 1f : -1f;
        sr.flipX = facing < 0f;

        vy -= 36f * dt;
        var pos = transform.position;
        pos.x += move * 7.1f * dt;
        pos.y += vy * dt;
        grounded = false;
        if (pos.y <= ShooterGame.GroundY)
        {
            pos.y = ShooterGame.GroundY;
            vy = 0f;
            grounded = true;
        }
        pos.x = Mathf.Clamp(pos.x, -8.5f, 8.5f);
        transform.position = pos;

        bool jump = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Space);
        if (jump && grounded)
        {
            vy = 12.4f;
            grounded = false;
            game.PlayJump();
        }

        if (grounded && Mathf.Abs(move) > 0.1f) walk += dt;
        else walk = 0f;
        sr.sprite = grounded && walk > 0f && Mathf.Repeat(walk, 0.28f) < 0.14f ? Art.RicoWalk : Art.RicoIdle;

        fireCd -= dt;
        bool shooting = Input.GetMouseButton(0) || Input.GetKey(KeyCode.J);
        if (shooting && fireCd <= 0f && game.ShootLock <= 0f)
        {
            fireCd = 0.15f;
            Vector2 dir = aim.sqrMagnitude > 0.04f ? aim : new Vector2(facing, 0f);
            game.Fire(Muzzle(), dir, true);
        }

        if (invuln > 0f) invuln -= dt;
        if (healFlash > 0f) healFlash -= dt;
        if (invuln > 0f)
            sr.color = Mathf.PingPong(Time.time * 18f, 1f) > 0.5f ? new Color(1f, 0.55f, 0.55f) : Color.white;
        else if (healFlash > 0f)
            sr.color = new Color(0.65f, 1f, 0.75f);
        else
            sr.color = Color.white;
    }

    public void Hurt(int amount, Vector2 from)
    {
        var game = ShooterGame.I;
        if (game == null || !game.Playing || round != game.Round || Hp <= 0 || invuln > 0f) return;
        Hp -= amount;
        invuln = 0.85f;
        Vector2 away = ((Vector2)transform.position - from);
        if (away.sqrMagnitude < 0.01f) away = Vector2.left;
        away.Normalize();
        transform.position += (Vector3)(away * 0.32f);
        vy = Mathf.Max(vy, 4.2f);
        game.AddShake(0.2f);
        game.PlayHurt();
        if (Hp <= 0) game.GameOver();
    }

    public void Heal(int amount)
    {
        Hp = Mathf.Min(MaxHp, Hp + amount);
        healFlash = 0.25f;
    }

    Vector2 Muzzle()
    {
        return (Vector2)transform.position + new Vector2(facing * 1.05f, 0.98f);
    }

    static Vector3 gameCameraMouse()
    {
        var cam = Camera.main;
        if (cam == null) return Vector3.zero;
        Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition);
        w.z = 0f;
        return w;
    }
}

public class EnemyActor : MonoBehaviour
{
    public int Points;
    public Color Tint = Color.white;

    SpriteRenderer sr;
    EnemyKind kind;
    int round;
    int hp;
    float speed;
    float hover;
    float seed;
    float shootCd;
    float warn;
    float flash;
    bool feet;

    public Vector2 Center => feet
        ? (Vector2)transform.position + Vector2.up * (sr.sprite.rect.height / sr.sprite.pixelsPerUnit) * 0.45f
        : (Vector2)transform.position;

    public void Init(EnemyKind enemyKind, float x, int gameRound, SpriteRenderer renderer)
    {
        kind = enemyKind;
        round = gameRound;
        sr = renderer;
        seed = Random.Range(0f, 10f);
        feet = kind == EnemyKind.Raider;
        switch (kind)
        {
            case EnemyKind.Raider:
                sr.sprite = Art.Raider;
                hp = 4;
                speed = 2.35f;
                Points = 220;
                transform.position = new Vector3(x, ShooterGame.GroundY, 0f);
                break;
            case EnemyKind.Dasher:
                sr.sprite = Art.Drone;
                hp = 1;
                speed = 6.1f;
                Points = 150;
                Tint = new Color(1f, 0.58f, 0.34f);
                transform.position = new Vector3(x, ShooterGame.GroundY + 1.2f, 0f);
                break;
            default:
                sr.sprite = Art.Drone;
                hp = 2;
                speed = 2.05f;
                Points = 100;
                hover = Random.Range(0.8f, 3.5f);
                transform.localScale = new Vector3(1.25f, 1.25f, 1f);
                transform.position = new Vector3(x, hover, 0f);
                break;
        }
        sr.color = Tint;
        shootCd = Random.Range(0.7f, 1.8f);
    }

    void Update()
    {
        var game = ShooterGame.I;
        if (game == null || !game.Playing || round != game.Round || game.Player == null || !game.Player.Alive)
            return;

        float dt = Time.deltaTime;
        Vector3 playerPos = game.Player.transform.position;
        float dx = playerPos.x - transform.position.x;
        float dir = Mathf.Abs(dx) < 0.05f ? 1f : Mathf.Sign(dx);
        sr.flipX = dir < 0f;
        var pos = transform.position;

        if (kind == EnemyKind.Raider)
        {
            if (Mathf.Abs(dx) > 0.7f) pos.x += dir * speed * dt;
            pos.y = ShooterGame.GroundY;
        }
        else if (kind == EnemyKind.Dasher)
        {
            pos.x += dir * speed * dt;
            pos.y = ShooterGame.GroundY + 1.15f + Mathf.Sin(Time.time * 7f + seed) * 0.18f;
        }
        else
        {
            if (Mathf.Abs(dx) > 3.1f) pos.x += dir * speed * dt;
            pos.y = hover + Mathf.Sin(Time.time * 1.8f + seed) * 0.28f;
        }
        pos.x = Mathf.Clamp(pos.x, -9.4f, 9.4f);
        transform.position = pos;
        Separate();
        TickShoot(dt);
        TickTouch();

        flash -= dt;
        if (flash > 0f) sr.color = Color.white;
        else if (warn > 0f) sr.color = Color.Lerp(Tint, new Color(1f, 0.85f, 0.4f), 0.7f);
        else sr.color = Tint;
    }

    void Separate()
    {
        var list = ShooterGame.I.Enemies;
        for (int i = 0; i < list.Count; i++)
        {
            var other = list[i];
            if (other == null || other == this) continue;
            float dx = transform.position.x - other.transform.position.x;
            float dy = transform.position.y - other.transform.position.y;
            if (Mathf.Abs(dx) > 1.35f || Mathf.Abs(dy) > 1.05f) continue;
            if (Mathf.Abs(dx) < 0.02f) dx = seed > 5f ? 0.02f : -0.02f;
            transform.position += new Vector3(Mathf.Sign(dx) * 2.4f * Time.deltaTime, 0f, 0f);
            if (!feet)
            {
                float push = Mathf.Abs(dy) < 0.05f ? (seed > 5f ? 1f : -1f) : Mathf.Sign(dy);
                hover += push * 1.8f * Time.deltaTime;
                hover = Mathf.Clamp(hover, 0.45f, 3.7f);
            }
        }
    }

    void TickShoot(float dt)
    {
        if (kind == EnemyKind.Dasher) return;
        if (warn > 0f)
        {
            warn -= dt;
            if (warn <= 0f) Shoot();
            return;
        }
        shootCd -= dt;
        if (shootCd > 0f) return;
        warn = 0.28f;
        shootCd = kind == EnemyKind.Raider ? Random.Range(1.35f, 2f) : Random.Range(1.7f, 2.5f);
    }

    void Shoot()
    {
        var game = ShooterGame.I;
        if (game.Player == null || !game.Player.Alive) return;
        Vector2 origin = Center;
        Vector2 dir = game.Player.Center - origin;
        dir += Random.insideUnitCircle * 0.12f;
        game.Fire(origin, dir, false);
    }

    void TickTouch()
    {
        var player = ShooterGame.I.Player;
        float reach = kind == EnemyKind.Drone ? 0.95f : 0.82f;
        if (Vector2.Distance(Center, player.Center) <= reach)
            player.Hurt(1, Center);
    }

    public void Hit(int damage)
    {
        if (hp <= 0) return;
        hp -= damage;
        flash = 0.06f;
        if (hp <= 0) ShooterGame.I.KillEnemy(this);
    }
}

public class BulletActor : MonoBehaviour
{
    Vector2 dir;
    float speed;
    bool friendly;
    int round;
    float life = 1.5f;

    public void Init(Vector2 direction, float bulletSpeed, bool fromPlayer, int gameRound)
    {
        dir = direction;
        speed = bulletSpeed;
        friendly = fromPlayer;
        round = gameRound;
    }

    void Update()
    {
        var game = ShooterGame.I;
        if (game == null) return;
        if (round != game.Round)
        {
            game.DespawnBullet(this);
            return;
        }
        if (!game.Playing) return;

        float dt = Time.deltaTime;
        transform.position += (Vector3)(dir * speed * dt);
        life -= dt;
        var p = transform.position;
        if (life <= 0f || p.x < -12f || p.x > 12f || p.y < -7f || p.y > 8f)
        {
            game.DespawnBullet(this);
            return;
        }

        if (friendly)
        {
            var list = game.Enemies;
            for (int i = 0; i < list.Count; i++)
            {
                var enemy = list[i];
                if (enemy == null) continue;
                if (Vector2.Distance(transform.position, enemy.Center) > 0.48f) continue;
                enemy.Hit(1);
                game.DespawnBullet(this);
                return;
            }
        }
        else if (game.Player != null && game.Player.Alive)
        {
            if (Vector2.Distance(transform.position, game.Player.Center) <= 0.42f)
            {
                game.Player.Hurt(1, transform.position);
                game.DespawnBullet(this);
            }
        }
    }
}

public class PickupActor : MonoBehaviour
{
    float homeX;
    int round;
    float seed;

    public void Init(float x, int gameRound)
    {
        homeX = x;
        round = gameRound;
        seed = Random.Range(0f, 6f);
    }

    void Update()
    {
        var game = ShooterGame.I;
        if (game == null || round != game.Round) return;
        float y = ShooterGame.GroundY + 0.55f + Mathf.Sin(Time.time * 4.5f + seed) * 0.07f;
        transform.position = new Vector3(homeX, y, 0f);
        if (!game.Playing || game.Player == null || !game.Player.Alive) return;
        if (Vector2.Distance(transform.position, game.Player.Center) <= 0.75f)
            game.Collect(this);
    }
}

public class SparkActor : MonoBehaviour
{
    Vector2 vel;
    int round;
    float life = 0.4f;
    SpriteRenderer sr;

    public void Init(Vector2 velocity, int gameRound)
    {
        vel = velocity;
        round = gameRound;
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        var game = ShooterGame.I;
        if (game == null || round != game.Round)
        {
            if (game != null) game.DespawnSpark(this);
            return;
        }
        life -= Time.deltaTime;
        if (life <= 0f)
        {
            game.DespawnSpark(this);
            return;
        }
        vel += Vector2.down * 16f * Time.deltaTime;
        transform.position += (Vector3)(vel * Time.deltaTime);
        Color c = sr.color;
        c.a = Mathf.Clamp01(life / 0.4f);
        sr.color = c;
    }
}

public class FlashActor : MonoBehaviour
{
    int round;
    float life = 0.04f;

    public void Arm(int gameRound)
    {
        round = gameRound;
    }

    void Update()
    {
        var game = ShooterGame.I;
        life -= Time.deltaTime;
        if (life <= 0f || game == null || round != game.Round)
            Destroy(gameObject);
    }
}
