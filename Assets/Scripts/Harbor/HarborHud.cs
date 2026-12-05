using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThirdPersonGame
{
    [SerializeField] Font interfaceFont;
    [SerializeField] Font titleFont;
    [SerializeField] Font openingFont;
    [SerializeField] Texture2D profileArt;

    static readonly Color Panel = new Color32(17, 20, 25, 255);
    static readonly Color PanelDark = new Color32(8, 9, 12, 255);
    static readonly Color Cyan = new Color32(72, 214, 232, 255);
    static readonly Color Amber = new Color32(255, 179, 56, 255);
    static readonly Color Ivory = new Color32(244, 247, 252, 255);
    static readonly Color Steel = new Color32(156, 172, 194, 255);
    static readonly Color Crimson = new Color32(236, 68, 92, 255);
    static readonly Color OpeningInk = new Color32(245, 245, 245, 255);

    const string OpeningTitle = "Harbor Night Patrol";
    const float OpeningFontSize = 49f * .75f;
    const float OpeningHoldBlack = 0.45f;
    const float OpeningFadeInDuration = 2.85f;
    const float OpeningExitDuration = 0.55f;

    readonly Dictionary<(int, bool, TextAnchor), GUIStyle> type = new Dictionary<(int, bool, TextAnchor), GUIStyle>();
    int titleSettleFrames, titleTotalSettleFrames;
    float titleElapsed, openingExitAt = -1f, openingExitElapsed, roundRevealedAt;
    float roundTime, hitNoticeUntil, shownHealth = 1f;
    int firedRounds, landedRounds;
    float mouseScale = 1f;
    float masterVolume = 1f;
    bool pauseShowControls;

    GUIStyle openingStyle;
    GUIContent[] openingGlyphs;
    Rect[] openingGlyphRects;
    readonly float[] openingGlyphOffsets = new float[OpeningTitle.Length];
    float openingOpticalCenter, openingCachedWidth, openingCachedHeight;
    int openingCachedSize;

    public void ConfigurePresentation(Font labels, Font title, Font opening, Texture2D portrait)
    {
        interfaceFont = labels;
        titleFont = title;
        openingFont = opening;
        profileArt = portrait;
    }

    void OnGUI()
    {
        float scale = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 850f), .44f, 2f);
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        float w = Screen.width / scale, h = Screen.height / scale;

        if (phase == Phase.Title)
            DrawTitle(w, h, Mathf.Min(Screen.height / 800f, Screen.width / 850f));
        else if (phase == Phase.Play)
        {
            DrawCombat(w, h, scale);
            float dissolve = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((Time.unscaledTime - roundRevealedAt) * 2.25f));
            if (dissolve > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, dissolve));
        }
        else
            DrawMenu(w, h);

        GUI.matrix = matrix;
    }

    static float SmootherStep(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    float OpeningFade()
    {
        float u = Mathf.Clamp01((titleElapsed - OpeningHoldBlack) / OpeningFadeInDuration);
        float fade = Mathf.Pow(SmootherStep(u), 1.45f);
        if (openingExitAt >= 0f)
        {
            float e = Mathf.Clamp01(openingExitElapsed / OpeningExitDuration);
            fade *= Mathf.Pow(1f - SmootherStep(e), 1.25f);
        }
        return fade;
    }

    void DrawTitle(float w, float h, float scale)
    {
        var screen = new Rect(0f, 0f, w, h);
        Fill(screen, Color.black);
        if (Event.current.type == EventType.Repaint)
        {
            int size = Mathf.Max(1, Mathf.RoundToInt(OpeningFontSize * scale));
            PrepareOpeningTitle(Screen.width, Screen.height, size);
            float fade = OpeningFade();
            if (fade > 0.001f)
            {
                Matrix4x4 matrix = GUI.matrix;
                GUI.matrix = Matrix4x4.identity;
                openingStyle.normal.textColor = Tint(OpeningInk, fade);
                for (int i = 0; i < openingGlyphs.Length; i++)
                    GUI.Label(openingGlyphRects[i], openingGlyphs[i], openingStyle);
                GUI.matrix = matrix;
            }
        }
        if (GUI.Button(screen, GUIContent.none, GUIStyle.none) && titleElapsed >= OpeningHoldBlack) RequestStart();
    }

    void PrepareOpeningTitle(float width, float height, int size)
    {
        if (openingStyle == null)
        {
            openingStyle = new GUIStyle(GUI.skin.label)
            {
                font = openingFont,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(),
                clipping = TextClipping.Overflow
            };
            openingGlyphs = new GUIContent[OpeningTitle.Length];
            openingGlyphRects = new Rect[OpeningTitle.Length];
            for (int i = 0; i < openingGlyphs.Length; i++)
                openingGlyphs[i] = new GUIContent(OpeningTitle[i].ToString());
        }

        if (openingCachedSize == size
            && Mathf.Approximately(openingCachedWidth, width)
            && Mathf.Approximately(openingCachedHeight, height))
            return;

        if (openingCachedSize != size)
        {
            openingStyle.fontSize = size;
            openingFont.RequestCharactersInTexture(OpeningTitle, size, FontStyle.Normal);
            float pen = 0f;
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;
            for (int i = 0; i < openingGlyphs.Length; i++)
            {
                var letter = openingGlyphs[i];
                float advance = openingStyle.CalcSize(letter).x;
                if (i != 0)
                {
                    var previous = openingGlyphs[i - 1];
                    var pair = new GUIContent(previous.text + letter.text);
                    pen += openingStyle.CalcSize(pair).x - openingStyle.CalcSize(previous).x - advance;
                }
                openingGlyphOffsets[i] = pen;
                if (OpeningTitle[i] != ' ' && openingFont.GetCharacterInfo(OpeningTitle[i], out var glyph, size, FontStyle.Normal))
                {
                    left = Mathf.Min(left, pen + glyph.minX);
                    right = Mathf.Max(right, pen + glyph.maxX);
                }
                pen += advance + size * .01f;
            }
            openingOpticalCenter = float.IsInfinity(left) ? pen * .5f : (left + right) * .5f;
        }

        openingCachedSize = size;
        openingCachedWidth = width;
        openingCachedHeight = height;
        float x = width * .5f - openingOpticalCenter;
        float lineHeight = size * 2f;
        float y = (height - lineHeight) * .5f - size * .155f;
        for (int i = 0; i < openingGlyphRects.Length; i++)
            openingGlyphRects[i] = new Rect(x + openingGlyphOffsets[i], y, size * 2f, lineHeight);
    }

    void RequestStart()
    {
        if (openingExitAt < 0f)
        {
            openingExitAt = Time.unscaledTime;
            openingExitElapsed = 0f;
        }
    }

    static readonly Color Lime = new Color32(240, 253, 95, 255);
    static readonly Color Mint = new Color32(74, 231, 191, 255);
    static readonly Color Slate = new Color32(42, 45, 52, 255);
    static readonly Color DisabledInk = new Color32(135, 139, 145, 255);
    static readonly Color Vitality = new Color32(49, 255, 32, 255);
    static readonly Color VitalityEnd = new Color32(227, 255, 44, 255);
    static readonly Color HealthLoss = new Color32(99, 27, 45, 255);
    static readonly Color DialMetal = new Color32(136, 142, 148, 255);
    static readonly Color LockedMetal = new Color32(59, 62, 66, 255);
    static readonly Color ChargeBlue = new Color32(124, 151, 255, 255);

    Texture2D plateFinish, dialFinish, meterFinish, healthyFinish;
    Texture2D actionMarks, actionBezel;
    bool preparedActionArt;
    float shotSeenAt = -10f, comboSeenAt = -10f;
    int displayedRounds, displayedCombo;
    readonly float[] actionPress = new float[(int)ActionGlyph.Switch + 1];

    void ResetCombatPresentation()
    {
        shotSeenAt = comboSeenAt = -10f;
        displayedRounds = displayedCombo = 0;
        System.Array.Clear(actionPress, 0, actionPress.Length);
    }

    void UpdateCombatPresentation(float dt)
    {
        if (displayedRounds != firedRounds)
        {
            displayedRounds = firedRounds;
            shotSeenAt = Time.unscaledTime;
        }
        if (displayedCombo != comboCount)
        {
            displayedCombo = comboCount;
            comboSeenAt = Time.unscaledTime;
        }
        UpdatePress(ActionGlyph.Fire, firingInput && !player.Reloading, dt);
        UpdatePress(ActionGlyph.Aim, aim, dt);
        UpdatePress(ActionGlyph.Dash, dashLeft > 0f, dt);
        UpdatePress(ActionGlyph.Stance, IsSliding || crouched, dt);
        UpdatePress(ActionGlyph.Jump, controller.enabled && !controller.isGrounded, dt);
        UpdatePress(ActionGlyph.Reload, player.Reloading, dt);
    }

    void UpdatePress(ActionGlyph glyph, bool pressed, float dt)
    {
        int index = (int)glyph;
        actionPress[index] = Mathf.MoveTowards(actionPress[index], pressed ? 1f : 0f, (pressed ? 22f : 8f) * dt);
    }

    HarborFighter bossTarget;
    string bossName;

    // Call from the encounter trigger, after the player reaches the boss.
    public void BeginBossEncounter(HarborFighter boss, string displayName = null)
    {
        if (phase != Phase.Play || boss == null || !boss.isActiveAndEnabled || boss.Health <= 0) return;
        bossTarget = boss;
        bossName = displayName;
    }

    public void EndBossEncounter()
    {
        bossTarget = null;
        bossName = null;
    }

    void DrawCombat(float w, float h, float scale)
    {
        if (Event.current.type != EventType.Repaint) return;

        float x = w * .5f, y = h * .5f;
        const float margin = 24f;

        if (!preparedActionArt)
        {
            actionMarks = Resources.Load<Texture2D>("HarborHud/Marks");
            actionBezel = Resources.Load<Texture2D>("HarborHud/Bezel");
            preparedActionArt = true;
        }

        DrawWorldOverlays(scale);
        DrawOperator(new Rect(margin + 9f, margin + 4f, 326f, 57f));
        if (bossTarget != null && bossTarget.isActiveAndEnabled && bossTarget.Health > 0)
            DrawBoss(w - margin - 6f, margin + 4f, Mathf.Min(320f, w - 410f));
        DrawActions(w - margin, h - margin);
        if (player.Health > 0) DrawReticle(x, y);
        else if (dyingTimer >= 0.35f)
            DrawDeathBanner(w, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dyingTimer - 0.35f) / 0.70f)));

        if (hitNoticeUntil > Time.time)
        {
            string notice = lastKnockdown ? "HOSTILE DOWN" : lastHeadshot ? "CRITICAL HIT" : "HIT";
            float fade = Mathf.Clamp01((hitNoticeUntil - Time.time) * 6f);
            Type(new Rect(x - 95f, y + 34f, 190f, 22f), notice, 12,
                Tint(lastHeadshot || lastKnockdown ? Amber : Ivory, fade), true,
                TextAnchor.MiddleCenter, true, -.16f, 1f);
        }
        else if (muzzleBlocked && aim)
            Type(new Rect(x - 95f, y + 34f, 190f, 22f), "MUZZLE OBSTRUCTED", 11, Crimson, true, TextAnchor.MiddleCenter, true);

        if (damageFlash > 0f)
        {
            Vector3 direction = view.transform.InverseTransformDirection(damageFrom - player.transform.position);
            var pivot = new Vector2(x, y);
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(pivot,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg), Vector3.one);
            float response = Mathf.Clamp01(damageFlash * 2.8f);
            Vector2 center = new Vector2(0f, -101f - 12f * (1f - response));
            Arc(center + Vector2.up * 40f, 40f, -113f, -67f, 5f, Tint(PanelDark, response));
            Arc(center + Vector2.up * 40f, 40f, -113f, -67f, 2.6f, Tint(Crimson, response));
            Diamond(center - Vector2.up * 9f, 2.6f, Tint(Crimson, response));
            GUI.matrix = matrix;
        }
    }

    void DrawOperator(Rect card)
    {
        float fraction = player.Health / (float)player.MaxHealth;
        bool critical = fraction <= .28f;
        float warning = critical ? Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Sin(Time.unscaledTime * 7.1f)) : 0f;
        Color health = critical ? Color.Lerp(Crimson, new Color32(255, 136, 97, 255), warning * .45f) : Vitality;
        Matrix4x4 matrix = Skew(card.center.y, -.23f);
        FillRounded(new Rect(card.x + 3f, card.y + 4f, card.width, card.height), Tint(PanelDark, .42f), 10f);
        FillRounded(card, PanelDark, 9f);
        var face = new Rect(card.x + 3f, card.y + 3f, card.width - 6f, card.height - 6f);
        DrawFinish(face, PlateFinish(), Slate, 7f);
        Fill(new Rect(face.x + 9f, face.y + 1f, face.width - 18f, 1f), Tint(DialMetal, .36f));
        var portrait = new Rect(card.x + 7f, card.y + 5f, 77f, 47f);
        FillRounded(portrait, Slate, 4f);
        if (profileArt != null)
            GUI.DrawTexture(portrait, profileArt, ScaleMode.ScaleAndCrop, true, 0f, Color.white,
                Vector4.zero, Vector4.one * 4f);
        Fill(new Rect(portrait.xMax + 2f, portrait.y + 2f, 3f, portrait.height - 4f), health);
        GUI.matrix = matrix;

        float x = card.x + 97f;
        Type(new Rect(x, card.y + 3f, 116f, 22f), "VESPER", 22, Ivory, true, slant: -.14f);
        Type(new Rect(card.xMax - 95f, card.y + 4f, 77f, 20f), player.Health + " / " + player.MaxHealth,
            18, fraction <= .28f ? Crimson : Ivory, true, TextAnchor.MiddleRight, slant: -.17f);
        var bar = new Rect(x, card.y + 26f, card.xMax - x - 16f, 13f);
        SlantedMeter(bar, fraction, shownHealth, health, vitality: !critical);
        if (critical)
        {
            float lineWidth = Mathf.Clamp01(fraction / .28f) * 25f + 8f;
            Fill(new Rect(card.xMax - lineWidth - 9f, card.yMax - 7f, lineWidth, 2f),
                Tint(Crimson, .42f + warning * .53f));
        }
        Matrix4x4 gaugeMatrix = Skew(bar.center.y, -.35f);
        for (int i = 1; i < 4; i++)
        {
            float tick = bar.x + bar.width * i / 4f;
            Fill(new Rect(tick, bar.yMax - 4f, 1.1f, 4f), Tint(PanelDark, .75f));
        }
        GUI.matrix = gaugeMatrix;
        for (int i = 0; i < MaxDashCharges; i++)
        {
            float charge = Mathf.Clamp01(dashCharges - i);
            var pip = new Rect(x + i * 39f, card.y + 44f, 34f, 6f);
            SlantedMeter(pip, charge, 0f, charge >= 1f ? ChargeBlue : Color.Lerp(Slate, ChargeBlue, .70f));
        }

        int remaining = 0;
        foreach (var bot in bots)
            if (bot.Fighter != null && bot.Fighter.Health > 0) remaining++;
        Type(new Rect(card.x + 4f, card.yMax + 8f, card.width, 20f),
            "PIER 04     /     " + remaining.ToString("00") + " HOSTILES", 15, Ivory, true,
            TextAnchor.MiddleLeft, true);
        if (comboCount >= 2) DrawStreak(new Vector2(card.x + 7f, card.yMax + 27f));
    }

    void DrawStreak(Vector2 top)
    {
        float life = Mathf.Clamp01((comboUntil - Time.time) / 4.2f);
        float pop = Mathf.Clamp01(1f - (Time.unscaledTime - comboSeenAt) * 7f);
        Color accent = comboCount >= 5 ? Amber : Lime;
        string count = comboCount.ToString("00");
        float countWidth = Mathf.Max(53f, count.Length * 24f);
        var label = new Rect(top.x + countWidth + 9f, top.y + 19f, 106f, 22f);
        Plate(label, accent, -.24f);
        Type(label, "HIT STREAK", 15, PanelDark, true, TextAnchor.MiddleCenter, slant: -.11f);
        Type(new Rect(top.x, top.y - 4f - pop * 3f, countWidth + 10f, 51f), count,
            Mathf.RoundToInt(43f + pop * 7f), Color.Lerp(accent, Ivory, pop * .7f), true,
            TextAnchor.MiddleLeft, true, -.23f, 2f);
        SlantedMeter(new Rect(label.x + 3f, label.yMax + 2f, label.width - 6f, 3f), life, 0f, accent);
    }

    void DrawBoss(float right, float y, float width)
    {
        var card = new Rect(right - width, y, width, 49f);
        Plate(card, Slate, .24f);
        string name = string.IsNullOrWhiteSpace(bossName) ? bossTarget.gameObject.name : bossName;
        Type(new Rect(card.x + 16f, y + 4f, width - 100f, 21f), name, 18, Ivory, true);
        Type(new Rect(right - 88f, y + 4f, 72f, 21f), bossTarget.Health + " / " + bossTarget.MaxHealth,
            15, Ivory, true, TextAnchor.MiddleRight);
        SlantedMeter(new Rect(card.x + 16f, y + 28f, width - 32f, 10f),
            bossTarget.Health / (float)bossTarget.MaxHealth, 0f, Amber);
    }

    void DrawActions(float right, float bottom)
    {
        float y = bottom - 79f;
        ActionButton(new Vector2(right - 266f, y - 2f), 71f, ActionGlyph.Fire, "FIRE", "LMB", Ivory);
        ActionButton(new Vector2(right - 180f, y + 6f), 62f, ActionGlyph.Aim, "AIM", "RMB", Mint);
        ActionButton(new Vector2(right - 105f, y + 8f), 55f, ActionGlyph.Skill, "SKILL", null, DisabledInk);
        ActionButton(new Vector2(right - 32f, y + 8f), 55f, ActionGlyph.Switch, "SWITCH", null, DisabledInk);

        float upper = y - 85f;
        float recharge = dashCharges < MaxDashCharges ? Mathf.Clamp01(dashCharges % 1f) : -1f;
        string dashLabel = dashCharges < 1f && dashLeft <= 0f
            ? ((1f - dashCharges) * DashRechargeDuration).ToString("0.0") + "s" : "DASH";
        ActionButton(new Vector2(right - 31f, upper), 43f, ActionGlyph.Dash, dashLabel, "F",
            dashCharges >= 1f || dashLeft > 0f ? Lime : ChargeBlue, recharge);
        ActionButton(new Vector2(right - 101f, upper + 1f), 39f, ActionGlyph.Stance,
            IsSliding ? "SLIDE" : "STANCE", "C", SlideReady || crouched || IsSliding ? Ivory : Steel,
            !IsSliding && !SlideReady ? 1f - slideCooldown / SlideCooldown : -1f);
        ActionButton(new Vector2(right - 171f, upper + 3f), 38f, ActionGlyph.Jump, "JUMP", "SPACE", Ivory);

        var ammo = new Rect(right - 495f, bottom - 101f, 164f, 78f);
        Plate(ammo, Slate, -.22f);
        Type(new Rect(ammo.x + 16f, ammo.y + 4f, 76f, 16f), "HBR-30X", 13, Steel, true);
        Type(new Rect(ammo.xMax - 67f, ammo.y + 4f, 52f, 16f), automatic ? "V   AUTO" : "V   SEMI",
            12, Mint, true, TextAnchor.MiddleRight);
        float shotPop = Mathf.Clamp01(1f - (Time.unscaledTime - shotSeenAt) * 12f);
        Color rounds = player.Ammo <= 5 ? Amber : Ivory;
        Type(new Rect(ammo.x + 14f, ammo.y + 17f, 60f, 39f), player.Ammo.ToString("00"), 37,
            Color.Lerp(rounds, Amber, shotPop * .65f), true, slant: -.19f);
        Type(new Rect(ammo.x + 69f, ammo.y + 28f, 74f, 27f), "/ " + player.Reserve, 21, Steel, true,
            slant: -.13f);

        var feed = new Rect(ammo.x + 14f, ammo.y + 60f, 136f, 8f);
        if (player.Reloading)
            SlantedMeter(feed, player.ReloadProgress, 0f, Lime);
        else
        {
            const int sections = 6;
            float count = player.Ammo * sections / (float)HarborFighter.Capacity;
            for (int i = 0; i < sections; i++)
                SlantedMeter(new Rect(feed.x + feed.width * i / sections, feed.y, feed.width / sections - 1.5f, feed.height),
                    Mathf.Clamp01(count - i), 0f, player.Ammo <= 5 ? Amber : Mint);
        }

        ActionButton(new Vector2(ammo.xMax - 16f, upper + 4f), 42f, ActionGlyph.Reload,
            player.Reloading ? "LOADING" : "RELOAD", "R", Lime, player.Reloading ? player.ReloadProgress : -1f);
    }

    enum ActionGlyph { Fire, Aim, Dash, Stance, Jump, Reload, Skill, Switch }

    static Matrix4x4 Skew(float centerY, float amount)
    {
        Matrix4x4 previous = GUI.matrix;
        Matrix4x4 shear = Matrix4x4.identity;
        shear.m01 = amount;
        shear.m03 = -amount * centerY;
        GUI.matrix = previous * shear;
        return previous;
    }

    void Plate(Rect rect, Color surface, float shear)
    {
        if (Event.current.type != EventType.Repaint) return;
        Matrix4x4 matrix = Skew(rect.center.y, shear);
        FillRounded(rect, PanelDark, 9f);
        var inset = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f);
        DrawFinish(inset, PlateFinish(), surface, 6f);
        if (inset.height > 16f)
            Fill(new Rect(inset.x + 7f, inset.y + 1f, inset.width - 14f, 1f), Tint(Ivory, .12f));
        GUI.matrix = matrix;
    }

    void SlantedMeter(Rect rect, float value, float trailing, Color ink, bool vitality = false)
    {
        Matrix4x4 matrix = Skew(rect.center.y, -.35f);
        FillRounded(rect, PanelDark, rect.height * .22f);
        var track = new Rect(rect.x + 1f, rect.y + .75f, rect.width - 2f, rect.height - 1.5f);
        FillRounded(track, Slate, track.height * .22f);
        trailing = Mathf.Clamp01(trailing);
        value = Mathf.Clamp01(value);
        if (trailing > value)
            FillRounded(new Rect(track.x, track.y, track.width * trailing, track.height),
                HealthLoss, track.height * .22f);
        if (value > 0f)
        {
            float width = track.width * value;
            var fill = new Rect(track.x, track.y, width, track.height);
            if (vitality)
            {
                Color previous = GUI.color;
                GUI.color = Color.white;
                // Keep the colors anchored to the track when the visible portion shrinks.
                GUI.DrawTextureWithTexCoords(fill, HealthyFinish(), new Rect(0f, 0f, value, 1f));
                GUI.color = previous;
            }
            else
                DrawFinish(fill, MeterFinish(), ink, track.height * .22f);
        }
        GUI.matrix = matrix;
    }

    void KeyChip(Rect rect, string key, Color ink)
    {
        Plate(rect, Slate, -.1f);
        Type(rect, key, rect.height > 15f ? 13 : 10, ink, true, TextAnchor.MiddleCenter);
    }

    void ActionButton(Vector2 center, float diameter, ActionGlyph glyph, string name, string key,
        Color ink, float progress = -1f)
    {
        bool locked = key == null;
        bool compact = diameter < 45f;
        float half = diameter * .5f;
        float press = actionPress[(int)glyph];
        float pulse = glyph == ActionGlyph.Fire ? Mathf.Clamp01(1f - (Time.unscaledTime - shotSeenAt) * 10f) : 0f;
        var shell = new Rect(center.x - half, center.y - half, diameter, diameter);
        var shadow = new Rect(shell.x + 1f, shell.y + 3f, diameter, diameter);
        FillRounded(shadow, Tint(PanelDark, .66f), half);
        if (actionBezel != null)
        {
            Color metal = locked ? LockedMetal : Color.Lerp(DialMetal, Ivory, .72f);
            DrawFinish(shell, actionBezel, metal, 0f);
        }
        else
            DialLayer(shell, 0f, locked ? LockedMetal : DialMetal);

        float lip = half * .39f;
        Color face = Color.Lerp(locked ? Panel : Slate, ink, press * .92f);
        DialLayer(shell, lip, face);
        Color strokes = Color.Lerp(ink, PanelDark, press);
        float radius = half * .865f;
        if (progress >= 0f)
        {
            Arc(center, radius, -90f, 270f, compact ? 2.6f : 3.4f, Slate);
            Arc(center, radius, -90f, -90f + Mathf.Clamp01(progress) * 360f, compact ? 2.6f : 3.4f, ink);
        }
        else if (!locked && (!compact || press > 0f))
        {
            Arc(center, radius, -157f, -76f, 2.1f + pulse, Color.Lerp(ink, Ivory, pulse));
            Arc(center, radius, 30f, 57f, 1.9f, Tint(ink, .69f + press * .31f));
        }

        DrawActionMark(glyph, center + Vector2.down * press, diameter * (.59f - .05f * press), strokes);
        if (locked)
            DrawLockSeal(new Vector2(shell.xMax - 7f, shell.yMax - 9f));
        else
        {
            float keyWidth = Mathf.Max(23f, 10f + key.Length * 6f);
            KeyChip(new Rect(center.x - keyWidth * .5f, shell.yMax + 4f, keyWidth, 16f), key,
                Color.Lerp(ink, Ivory, press * .55f));
        }
        float labelY = shell.yMax + (locked ? 14f : 22f);
        Type(new Rect(center.x - 36f, labelY, 72f, 15f), name, compact ? 11 : 14,
            locked ? DisabledInk : Ivory, true, TextAnchor.MiddleCenter, true, -.12f, 1.2f);
    }

    void DrawActionMark(ActionGlyph glyph, Vector2 center, float size, Color stroke)
    {
        if (actionMarks == null) return;
        int index = (int)glyph;
        var uv = new Rect(index % 4 * .25f, (1 - index / 4) * .5f, .25f, .5f);
        var bounds = new Rect(center.x - size * .5f, center.y - size * .5f, size, size);
        Color restore = GUI.color;
        GUI.color = DisplayColor(stroke);
        GUI.DrawTextureWithTexCoords(bounds, actionMarks, uv, true);
        GUI.color = restore;
    }

    static void DrawLockSeal(Vector2 center)
    {
        FillRounded(new Rect(center.x - 8f, center.y - 8f, 16f, 16f), PanelDark, 8f);
        FillRounded(new Rect(center.x - 3.3f, center.y - 5f, 6.6f, 7f), DisabledInk, 2.5f);
        FillRounded(new Rect(center.x - 1.6f, center.y - 3.3f, 3.2f, 5f), PanelDark, 1.3f);
        FillRounded(new Rect(center.x - 4.5f, center.y - 1f, 9f, 6.5f), DisabledInk, 1.3f);
        Fill(new Rect(center.x - .6f, center.y + .6f, 1.2f, 2.7f), PanelDark);
    }

    void DialLayer(Rect shell, float inset, Color metal)
    {
        var face = new Rect(shell.x + inset, shell.y + inset, shell.width - 2f * inset, shell.height - 2f * inset);
        dialFinish ??= FinishTexture("HUD dial finish", 96, 96, (x, y) =>
        {
            float dx = 2f * x - 1f, dy = 2f * y - 1f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, .97f, radius));
            float reflection = Mathf.Clamp01(.36f + .58f * y + .16f * Mathf.Cos(dx * 4.4f + dy));
            float grain = Mathf.Cos((x * .64f + y) * 171f) * .038f;
            return Color.Lerp(Color.black, Color.white, Mathf.Clamp01(.62f + rim * (.12f + reflection * .22f) + grain));
        });
        DrawFinish(face, dialFinish, metal, face.width * .5f);
    }

    static void Arc(Vector2 center, float radius, float start, float end, float width, Color color)
    {
        if (end - start < .1f) return;
        int segments = Mathf.Max(2, Mathf.CeilToInt((end - start) / 13f));
        var previous = center + radius * new Vector2(Mathf.Cos(start * Mathf.Deg2Rad), Mathf.Sin(start * Mathf.Deg2Rad));
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Lerp(start, end, i / (float)segments) * Mathf.Deg2Rad;
            Vector2 next = center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Stroke(previous, next, width, color);
            previous = next;
        }
    }

    Texture2D PlateFinish()
    {
        return plateFinish ??= FinishTexture("HUD plate finish", 256, 48, (x, y) =>
        {
            float crossing = Mathf.Sin(x * 178f + y * 129f) * Mathf.Sin(y * 171f - x * 93f);
            float weave = .045f * crossing + .025f * Mathf.Cos(y * 103f + x * 226f);
            float light = .49f + y * .22f + .21f * Mathf.Pow(y, 9f);
            return Color.Lerp(Color.black, Color.white, light + weave);
        });
    }

    Texture2D MeterFinish()
    {
        return meterFinish ??= FinishTexture("HUD meter finish", 1, 32, (_, y) =>
            Color.Lerp(Color.black, Color.white, MeterSheen(y)));
    }

    Texture2D HealthyFinish()
    {
        return healthyFinish ??= FinishTexture("HUD vitality finish", 128, 32, (x, y) =>
        {
            Color ink = Color.Lerp(Vitality, VitalityEnd, Mathf.SmoothStep(0f, 1f, x));
            return Color.Lerp(Color.black, ink, MeterSheen(y));
        });
    }

    static float MeterSheen(float y)
    {
        return Mathf.Clamp01(.72f + .26f * y + .12f * Mathf.Exp(-Mathf.Pow((y - .83f) * 12f, 2f)));
    }

    static Texture2D FinishTexture(string name, int width, int height, System.Func<float, float, Color> sample)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false)
        {
            name = name,
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color color = sample((x + .5f) / width, (y + .5f) / height);
            color.a = 1f;
            pixels[y * width + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    void ReleaseHudFinish()
    {
        Destroy(plateFinish);
        Destroy(dialFinish);
        Destroy(meterFinish);
        Destroy(healthyFinish);
    }

    static void Stroke(Vector2 a, Vector2 b, float width, Color ink)
    {
        Vector2 delta = b - a;
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = matrix * Matrix4x4.TRS(a, Quaternion.Euler(0f, 0f,
            Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
        Fill(new Rect(-width * .33f, -width * .5f, delta.magnitude + width * .66f, width), ink);
        GUI.matrix = matrix;
    }

    void DrawWorldOverlays(float scale)
    {
        if (Event.current.type != EventType.Repaint) return;
        float invScale = 1f / scale;

        foreach (var bot in bots)
        {
            if (bot.Fighter == null || bot.Fighter.Health <= 0) continue;
            Vector3 wp = bot.Fighter.Eye + Vector3.up * 0.42f;
            Vector3 sp = view.WorldToScreenPoint(wp);
            if (sp.z <= 0.1f || sp.x < 0f || sp.x > Screen.width || sp.y < 0f || sp.y > Screen.height) continue;
            if (Physics.Linecast(view.transform.position, wp, EnvironmentMask, QueryTriggerInteraction.Ignore)) continue;
            float sx = sp.x * invScale;
            float sy = (Screen.height - sp.y) * invScale;
            var pivot = new Vector2(sx, sy);
            Diamond(pivot, 4.5f, PanelDark);
            Diamond(pivot, 2.7f, Amber);
            if (bot.DamagedUntil >= Time.time)
            {
                float hp = bot.Fighter.Health / (float)bot.Fighter.MaxHealth;
                var plate = new Rect(sx - 33f, sy - 29f, 66f, 21f);
                Plate(plate, Slate, -.18f);
                Type(new Rect(plate.x, plate.y, plate.width, 15f),
                    "KITE-04", 9, Ivory, true, TextAnchor.MiddleCenter);
                SlantedMeter(new Rect(plate.x + 6f, plate.y + 15f, plate.width - 12f, 3f), hp, 0f, Amber);
            }
        }

        for (int i = 0; i < popups.Count; i++)
        {
            var p = popups[i];
            float age = Time.time - p.SpawnTime;
            float t = age / 0.95f;
            Vector3 sp = view.WorldToScreenPoint(p.WorldPos + Vector3.up * (t * 0.65f));
            if (sp.z <= 0.1f) continue;
            float sx = sp.x * invScale;
            float sy = (Screen.height - sp.y) * invScale;
            float alpha = 1f - Mathf.SmoothStep(.38f, 1f, t);
            float emphasis = Mathf.Clamp01(1f - t * 6f);
            Color col = p.Blast ? Amber : p.Crit ? Lime : Ivory;
            Type(new Rect(sx - 55f, sy - 17f, 110f, 30f), p.Value.ToString(),
                Mathf.RoundToInt((p.Crit ? 27f : 20f) + emphasis * 5f),
                Tint(col, alpha), true, TextAnchor.MiddleCenter, true, -.21f, 1.6f);
            if (p.Blast || p.Crit)
                Type(new Rect(sx - 43f, sy + 8f, 86f, 16f), p.Blast ? "BLAST" : "CRITICAL",
                    10, Tint(col, alpha), true, TextAnchor.MiddleCenter, true, -.15f, 1f);
        }
    }

    static void Diamond(Vector2 point, float half, Color color)
    {
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = matrix * Matrix4x4.TRS(point, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
        Fill(new Rect(-half, -half, half * 2f, half * 2f), color);
        GUI.matrix = matrix;
    }

    void DrawReticle(float x, float y)
    {
        float sight = Mathf.SmoothStep(0f, 1f, aimBlend);
        float spreadGap = Mathf.Lerp(7.5f + reticleBloom * 10.5f, 4.2f + reticleBloom * 7.0f, sight);
        float length = Mathf.Lerp(9.5f, 7.2f, sight);
        float thick = Mathf.Lerp(2.0f, 1.5f, sight);
        Color ink = muzzleBlocked ? Crimson : Color.Lerp(Ivory, Color.white, sight);
        Color armCol = Tint(ink, Mathf.Lerp(0.90f, 0.96f, sight));
        Color shadowCol = Tint(PanelDark, 0.72f);

        void Arm(float rx, float ry, float rw, float rh)
        {
            Fill(new Rect(rx - 1f, ry - 1f, rw + 2f, rh + 2f), shadowCol);
            Fill(new Rect(rx, ry, rw, rh), armCol);
        }
        Arm(x - spreadGap - length, y - thick * 0.5f, length, thick);
        Arm(x + spreadGap, y - thick * 0.5f, length, thick);
        Arm(x - thick * 0.5f, y - spreadGap - length, thick, length);
        Arm(x - thick * 0.5f, y + spreadGap, thick, length);

        float dotHalf = Mathf.Lerp(1.1f, 1.5f, sight);
        Color dotCol = muzzleBlocked ? Crimson : Color.Lerp(Amber, Cyan, sight);
        Fill(new Rect(x - dotHalf - 1f, y - dotHalf - 1f, (dotHalf + 1f) * 2f, (dotHalf + 1f) * 2f), shadowCol);
        Fill(new Rect(x - dotHalf, y - dotHalf, dotHalf * 2f, dotHalf * 2f), Tint(dotCol, 0.98f));

        if (sight > 0.05f)
        {
            float bracketX = Mathf.Lerp(32f, 24f, sight);
            float bracketH = 18f * sight;
            Color bCol = Tint(Cyan, 0.65f * sight);
            Fill(new Rect(x - bracketX, y - bracketH * 0.5f, 1.5f, bracketH), bCol);
            Fill(new Rect(x - bracketX, y - bracketH * 0.5f, 5f, 1.4f), bCol);
            Fill(new Rect(x - bracketX, y + bracketH * 0.5f - 1.4f, 5f, 1.4f), bCol);
            Fill(new Rect(x + bracketX - 1.5f, y - bracketH * 0.5f, 1.5f, bracketH), bCol);
            Fill(new Rect(x + bracketX - 5f, y - bracketH * 0.5f, 5f, 1.4f), bCol);
            Fill(new Rect(x + bracketX - 5f, y + bracketH * 0.5f - 1.4f, 5f, 1.4f), bCol);
        }

        if (hitFlash <= 0f) return;

        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, new Vector2(x, y));
        Color mark = Tint(lastHeadshot || lastKnockdown ? Amber : Ivory, Mathf.Clamp01(hitFlash * 9f));
        Fill(new Rect(x - 14f, y - .9f, 6f, 1.8f), mark);
        Fill(new Rect(x + 8f, y - .9f, 6f, 1.8f), mark);
        Fill(new Rect(x - .9f, y - 14f, 1.8f, 6f), mark);
        Fill(new Rect(x - .9f, y + 8f, 1.8f, 6f), mark);
        if (lastHeadshot || lastKnockdown)
        {
            float spreadMark = 16f + 4f * Mathf.Clamp01(hitFlash * 4f);
            Fill(new Rect(x - spreadMark - 4f, y - 1.4f, 4f, 2.8f), mark);
            Fill(new Rect(x + spreadMark, y - 1.4f, 4f, 2.8f), mark);
        }
        GUI.matrix = matrix;
    }

    void DrawDeathBanner(float w, float h, float fade)
    {
        if (fade <= .005f) return;
        var caption = new Rect(w * .5f - 132f, h * .5f - 115f, 264f, 58f);
        Plate(caption, Tint(Crimson, fade), -.24f);
        Type(caption, "OPERATOR DOWN", 31, Tint(Ivory, fade), true, TextAnchor.MiddleCenter);
    }

    void DrawMenu(float w, float h)
    {
        Fill(new Rect(0f, 0f, w, h), Tint(PanelDark, .56f));
        if (phase != Phase.Pause)
        {
            DrawResult(w, h);
            return;
        }
        if (pauseShowControls)
        {
            DrawControls(w, h);
            return;
        }

        var dock = new Rect(w - 486f, h * .5f - 245f, 430f, 490f);
        MenuSurface(dock, "PAUSED", Lime);
        float x = dock.x + 26f;
        float width = dock.width - 52f;
        float y = dock.y + 117f;

        Setting(new Rect(x, y, width, 48f), "AIM SENSITIVITY", ref mouseScale, .45f, 1.8f);
        Setting(new Rect(x, y + 56f, width, 48f), "MASTER AUDIO", ref masterVolume, 0f, 1f);
        AudioListener.volume = masterVolume;

        if (MenuButton(new Rect(x, y + 125f, width, 51f), "RESUME", "ESC", primary: true))
        {
            SetPhase(Phase.Play);
            return;
        }
        if (MenuButton(new Rect(x, y + 184f, width, 43f), "CONTROLS"))
        {
            pauseShowControls = true;
            return;
        }
        if (MenuButton(new Rect(x, y + 235f, width, 43f), "RESTART"))
        {
            Begin();
            return;
        }
        if (MenuButton(new Rect(x, y + 286f, width, 43f), "RETURN TO TITLE"))
            SetPhase(Phase.Title);
    }

    void DrawControls(float w, float h)
    {
        var dock = new Rect(w * .5f - 337f, h * .5f - 245f, 674f, 490f);
        MenuSurface(dock, "CONTROLS", Lime);
        float x = dock.x + 26f;
        float y = dock.y + 118f;
        float right = x + 316f;
        Control(x, y, "WASD", "MOVE");
        Control(x, y + 44f, "LMB", "FIRE");
        Control(x, y + 88f, "RMB", "SHOULDER AIM");
        Control(x, y + 132f, "SHIFT", "SPRINT");
        Control(x, y + 176f, "HOLD C", "CROUCH");
        Control(x, y + 220f, "SHIFT + C", "SLIDE");
        Control(right, y, "F / ALT", "DASH");
        Control(right, y + 44f, "SPACE", "JUMP");
        Control(right, y + 88f, "R", "RELOAD");
        Control(right, y + 132f, "V", "SWITCH FIRE MODE");
        Control(right, y + 176f, "ESC", "PAUSE / BACK");
        if (MenuButton(new Rect(x, dock.yMax - 72f, 270f, 43f), "BACK TO PAUSE", "ESC"))
            pauseShowControls = false;
    }

    void DrawResult(float w, float h)
    {
        bool won = phase == Phase.Win;
        var dock = new Rect(w * .5f - 231f, h * .5f - 176f, 462f, 352f);
        MenuSurface(dock, won ? "SECTOR CLEARED" : "OPERATOR DOWN", won ? Mint : Crimson);
        int seconds = Mathf.FloorToInt(roundTime);
        int neutralized = opponentSpawns.Length - bots.Count;
        string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
        float x = dock.x + 26f, y = dock.y + 114f;
        ResultValue(x, y, "ELIMINATED", neutralized.ToString("00"));
        ResultValue(x + 135f, y, "ACCURACY", accuracy);
        ResultValue(x + 271f, y, "TIME", $"{seconds / 60:00}:{seconds % 60:00}");

        if (MenuButton(new Rect(x, y + 80f, dock.width - 52f, 51f), "REDEPLOY", "ENTER", primary: true))
        {
            Begin();
            return;
        }
        if (MenuButton(new Rect(x, y + 140f, dock.width - 52f, 43f), "RETURN TO TITLE"))
            SetPhase(Phase.Title);
    }

    void MenuSurface(Rect rect, string title, Color accent)
    {
        Plate(rect, Panel, -.085f);
        var band = new Rect(rect.x + 16f, rect.y + 17f, rect.width - 32f, 75f);
        Plate(band, accent, -.19f);
        Type(new Rect(band.x + 20f, band.y + 1f, band.width - 36f, band.height - 2f),
            title, 54, PanelDark, true);
        if (Event.current.type != EventType.Repaint) return;
        for (int i = 0; i < 3; i++)
        {
            float x = band.xMax - 19f - i * 9f;
            Stroke(new Vector2(x, band.yMax - 18f), new Vector2(x + 4f, band.yMax - 36f),
                3f, Tint(PanelDark, .42f));
        }
    }

    void Control(float x, float y, string key, string label)
    {
        KeyChip(new Rect(x, y, 91f, 30f), key, Lime);
        Type(new Rect(x + 108f, y, 185f, 30f), label, 18, Ivory, true);
        Fill(new Rect(x, y + 35f, 284f, 1f), Slate);
    }

    void ResultValue(float x, float y, string label, string value)
    {
        Type(new Rect(x, y, 120f, 18f), label, 13, Steel, true);
        Type(new Rect(x, y + 16f, 124f, 42f), value, 32, Ivory, true);
    }

    void Setting(Rect rect, string label, ref float value, float min, float max)
    {
        Type(new Rect(rect.x, rect.y, rect.width - 48f, 22f), label, 18, Ivory, true);
        float fraction = Mathf.InverseLerp(min, max, value);
        Type(new Rect(rect.xMax - 58f, rect.y, 58f, 22f), Mathf.RoundToInt(fraction * 100f) + "%",
            17, Lime, true, TextAnchor.MiddleRight);
        var track = new Rect(rect.x + 2f, rect.y + 30f, rect.width - 4f, 8f);
        if (Event.current.type == EventType.Repaint)
        {
            SlantedMeter(track, fraction, 0f, Mint);
            FillRounded(new Rect(track.x + fraction * track.width - 6f, track.y - 3f, 12f, 14f), Ivory, 3f);
        }
        // Keep native drag capture while drawing the track and knob in the menu palette.
        var hit = new Rect(track.x - 5f, track.y - 6f, track.width + 10f, 20f);
        value = GUI.HorizontalSlider(hit, value, min, max, GUIStyle.none, GUIStyle.none);
    }

    bool MenuButton(Rect rect, string text, string key = null, bool primary = false)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        bool active = primary || hover;
        Plate(rect, active ? Lime : Slate, -.2f);
        Color ink = active ? PanelDark : Ivory;
        Type(new Rect(rect.x + 17f, rect.y, rect.width - 80f, rect.height),
            text, primary ? 26 : 20, ink, true);
        if (key != null)
            KeyChip(new Rect(rect.xMax - 68f, rect.center.y - 10f, 51f, 20f), key, Ivory);
        else if (Event.current.type == EventType.Repaint)
        {
            float x = rect.xMax - 22f, y = rect.center.y;
            Stroke(new Vector2(x - 6f, y - 6f), new Vector2(x, y), 2.1f, ink);
            Stroke(new Vector2(x, y), new Vector2(x - 6f, y + 6f), 2.1f, ink);
        }
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    void Type(Rect rect, string text, int size, Color color, bool heading = false,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool shadow = false, float slant = 0f, float outline = 0f)
    {
        if (Event.current.type != EventType.Repaint) return;
        var key = (size, heading, anchor);
        if (!type.TryGetValue(key, out var style))
        {
            style = new GUIStyle(GUI.skin.label)
            {
                font = heading ? titleFont : interfaceFont, fontSize = size, alignment = anchor,
                padding = new RectOffset(), clipping = TextClipping.Clip
            };
            type.Add(key, style);
        }

        Matrix4x4 matrix = slant != 0f ? Skew(rect.center.y, slant) : GUI.matrix;
        if (shadow)
        {
            style.normal.textColor = Tint(PanelDark, color.a);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 2f, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x - 1f, rect.y, rect.width, rect.height), text, style);
        }
        if (outline > 0f)
        {
            style.normal.textColor = Tint(PanelDark, color.a);
            GUI.Label(new Rect(rect.x - outline, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x + outline, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y - outline, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y + outline, rect.width, rect.height), text, style);
        }
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
        if (slant != 0f) GUI.matrix = matrix;
    }

    static Color Tint(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    // IMGUI's texture tint is multiplied in the framebuffer's color space.
    static Color DisplayColor(Color srgb) => QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;

    static void DrawFinish(Rect rect, Texture texture, Color color, float radius)
    {
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true, 0f, DisplayColor(color),
            Vector4.zero, Vector4.one * radius);
    }

    static void FillRounded(Rect rect, Color color, float radius = 10f)
    {
        if (Event.current.type != EventType.Repaint) return;
        DrawFinish(rect, Texture2D.whiteTexture, color, radius);
    }

    static void Fill(Rect rect, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        GUI.color = DisplayColor(color);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
