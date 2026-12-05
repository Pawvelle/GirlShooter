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
    float roundTime, shownHealth = 1f;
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
    static readonly Color Vitality = new Color32(49, 255, 32, 255);
    static readonly Color VitalityEnd = new Color32(227, 255, 44, 255);
    static readonly Color HealthLoss = new Color32(99, 27, 45, 255);
    static readonly Color ZzzHp = new Color32(198, 255, 52, 255);
    static readonly Color ZzzHpLow = new Color32(255, 72, 92, 255);
    static readonly Color ZzzFace = new Color32(16, 18, 22, 255);
    static readonly Color ZzzRing = new Color32(236, 240, 246, 255);
    static readonly Color ZzzSkill = new Color32(186, 72, 242, 255);
    static readonly Color ZzzGold = new Color32(255, 196, 46, 255);
    static readonly Color ZzzChain = new Color32(72, 198, 255, 255);
    static readonly Color ZzzMax = new Color32(255, 146, 40, 255);
    static readonly Color ZzzCrit = new Color32(64, 214, 255, 255);

    Texture2D plateFinish, meterFinish, healthyFinish;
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
        DrawWorldOverlays(scale);
        if (player.Health <= 0 && dyingTimer >= 0.2f)
        {
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dyingTimer - 0.2f) / 0.9f));
            Fill(new Rect(0f, 0f, w, h), new Color(.28f, .015f, .04f, fade * .48f));
        }

        DrawParty(18f, 14f);
        if (bossTarget != null && bossTarget.isActiveAndEnabled && bossTarget.Health > 0)
            DrawBossBar(w - 18f, 14f);
        if (comboCount >= 2) DrawChain(20f, 78f);
        DrawSkillCluster(w - 16f, h - 8f);
        if (player.Health > 0) DrawReticle(x, y);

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

    void DrawParty(float x, float y)
    {
        float fraction = player.MaxHealth > 0 ? Mathf.Clamp01(player.Health / (float)player.MaxHealth) : 0f;
        bool critical = fraction <= .28f;
        float warning = critical ? .5f + .5f * Mathf.Sin(Time.unscaledTime * 7.1f) : 0f;
        Color hp = critical ? Color.Lerp(ZzzHpLow, new Color32(255, 168, 96, 255), warning * .65f) : ZzzHp;

        const float portraitSize = 56f;
        var frame = new Rect(x, y, portraitSize, portraitSize);
        var plate = new Rect(frame.xMax - 10f, y + 11f, 248f, 34f);
        FillRounded(plate, new Color(0f, 0f, 0f, .78f), 8f);
        Color frameInk = critical ? Color.Lerp(ZzzHpLow, Ivory, .3f + warning * .7f) : Ivory;
        FillRounded(frame, frameInk, 10f);
        var portrait = new Rect(frame.x + 2f, frame.y + 2f, frame.width - 4f, frame.height - 4f);
        FillRounded(portrait, new Color32(22, 24, 28, 255), 8f);
        if (profileArt != null)
            GUI.DrawTexture(portrait, profileArt, ScaleMode.ScaleAndCrop, true, 0f, Color.white,
                Vector4.zero, Vector4.one * 8f);

        float barH = 15f;
        float barX = frame.xMax + 8f;
        float barY = plate.center.y - barH * .5f;
        float barW = plate.xMax - barX - 10f;
        var track = new Rect(barX, barY, barW, barH);
        FillRounded(track, new Color(0f, 0f, 0f, .92f), 4f);
        var inner = new Rect(track.x + 1.3f, track.y + 1.3f, track.width - 2.6f, track.height - 2.6f);
        float ghost = Mathf.Clamp01(shownHealth);
        if (ghost > fraction + .012f)
            FillRounded(new Rect(inner.x, inner.y, inner.width * ghost, inner.height),
                new Color(1f, .96f, .82f, .72f), inner.height * .45f);
        if (fraction > .001f)
        {
            var fill = new Rect(inner.x, inner.y, Mathf.Max(inner.height, inner.width * fraction), inner.height);
            FillRounded(fill, hp, inner.height * .45f);
            if (fill.width > 8f)
                Fill(new Rect(fill.x + 2f, fill.y + .5f, fill.width - 4f, 2f), new Color(1f, 1f, 1f, .4f));
        }

        Type(new Rect(barX, plate.y, barW - 8f, plate.height),
            player.Health + "/" + player.MaxHealth,
            14, Ivory, true, TextAnchor.MiddleRight, true, -.12f, 1.35f);
    }

    void DrawBossBar(float right, float y)
    {
        float fraction = bossTarget.MaxHealth > 0 ? Mathf.Clamp01(bossTarget.Health / (float)bossTarget.MaxHealth) : 0f;
        const float width = 228f;
        float barH = 13f;
        float barY = y + 22f;
        var track = new Rect(right - width, barY, width, barH);
        FillRounded(new Rect(track.x - 10f, track.y - 18f, track.width + 18f, barH + 26f),
            new Color(0f, 0f, 0f, .72f), 8f);
        FillRounded(track, new Color(0f, 0f, 0f, .92f), 4f);
        var inner = new Rect(track.x + 1.3f, track.y + 1.3f, track.width - 2.6f, track.height - 2.6f);
        if (fraction > .001f)
            FillRounded(new Rect(inner.x, inner.y, Mathf.Max(inner.height, inner.width * fraction), inner.height),
                fraction <= .28f ? ZzzHpLow : ZzzHp, inner.height * .45f);
        var label = new Rect(track.x, track.y - 17f, track.width, 16f);
        if (!string.IsNullOrWhiteSpace(bossName))
            Type(new Rect(label.x, label.y, label.width * .58f, label.height), bossName,
                12, Ivory, true, TextAnchor.MiddleLeft, true, -.06f, 1f);
        Type(label, bossTarget.Health + "/" + bossTarget.MaxHealth,
            12, Ivory, true, TextAnchor.MiddleRight, true, -.08f, 1f);
    }

    void DrawChain(float x, float y)
    {
        float life = Mathf.Clamp01((comboUntil - Time.time) / 4.2f);
        float pop = Mathf.Clamp01(1f - (Time.unscaledTime - comboSeenAt) * 8f);
        float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(life / .16f));
        bool maximum = comboCount >= 8;
        Type(new Rect(x - 8f, y - 14f - pop * 6f, 196f, 82f), comboCount.ToString("00"),
            Mathf.RoundToInt(58f + pop * 8f), Tint(Ivory, alpha), true,
            TextAnchor.MiddleLeft, true, -.22f, 2.3f);
        Type(new Rect(x + 2f, y + 64f, 170f, 22f), maximum ? "MAXIMUM" : "CHAIN",
            16, Tint(maximum ? ZzzMax : ZzzChain, alpha), true,
            TextAnchor.MiddleLeft, true, -.18f, 1.25f);
    }

    // Bottom-right cluster follows the ZZZ slots, bound to the live inputs:
    // attack (LMB), dash (F), slide (C), jump (Space), reload (R).
    void DrawSkillCluster(float right, float bottom)
    {
        const float diameter = 60f;
        const float step = 72f;
        float y = bottom - 70f;
        float anchor = right - 36f;
        var jump = new Vector2(anchor, y);
        var skill = new Vector2(anchor - step, y + 1f);
        var dodge = new Vector2(anchor - step * 2f, y + 2f);
        var attack = new Vector2(anchor - step * 3f, y + 3f);
        var ultimate = new Vector2(anchor + 2f, y - 88f);

        DrawMagazine(attack.x - 34f, y);
        DrawZzzButton(attack, diameter, ActionGlyph.Fire, ZzzFace,
            player.Reloading ? new Color(1f, 1f, 1f, .38f) : Ivory, -1f, 1f, DrawAttackIcon);
        DrawMouseHint(new Vector2(attack.x, attack.y + diameter * .46f));
        float shot = Mathf.Clamp01(1f - (Time.unscaledTime - shotSeenAt) * 10f);
        if (shot > 0f)
            Arc(attack, diameter * .5f + 3f, -108f, -108f + 76f * shot, 2.3f, Tint(Ivory, shot));

        float dashLeftTime = dashCharges >= 1f ? -1f : (1f - Mathf.Clamp01(dashCharges)) * DashRechargeDuration;
        DrawZzzButton(dodge, diameter, ActionGlyph.Dash, ZzzFace, Ivory, dashLeftTime, DashRechargeDuration, DrawDodgeIcon);
        DrawDashPips(dodge, diameter);
        DrawKeyBadge(dodge + new Vector2(diameter * .28f, diameter * .32f), "F");

        float skillLeft = slideLeft > 0f ? -1f : slideCooldown;
        DrawZzzButton(skill, diameter, ActionGlyph.Stance, ZzzSkill, Ivory, skillLeft, SlideCooldown, DrawSkillIcon);
        DrawKeyBadge(skill + new Vector2(diameter * .28f, diameter * .32f), "C");

        DrawZzzButton(jump, diameter, ActionGlyph.Jump, ZzzGold, new Color32(28, 18, 8, 255), -1f, 1f, DrawJumpIcon);
        Type(new Rect(jump.x - 30f, jump.y + diameter * .5f + 2f, 60f, 16f), "Space",
            13, Ivory, true, TextAnchor.MiddleCenter, true, -.04f, 1.15f);

        DrawUltimate(ultimate);
    }

    void DrawMagazine(float rightEdge, float y)
    {
        float pop = Mathf.Clamp01(1f - (Time.unscaledTime - shotSeenAt) * 12f);
        bool low = player.Ammo <= 5;
        Color ink = Color.Lerp(low ? Amber : Ivory, Amber, pop * (low ? .3f : .65f));
        if (player.Reloading) ink = Color.Lerp(ink, Steel, .4f);
        Type(new Rect(rightEdge - 96f, y - 36f, 92f, 44f), player.Ammo.ToString("00"),
            34, ink, true, TextAnchor.MiddleRight, true, -.16f, 1.6f);
        Type(new Rect(rightEdge - 96f, y + 14f, 92f, 16f), "/" + player.Reserve,
            14, Steel, true, TextAnchor.MiddleRight, false, -.1f);
        var pip = new Rect(rightEdge - 90f, y - 16f, 7f, 7f);
        FillRounded(pip, Mint, 2f);
        if (!automatic)
            FillRounded(new Rect(pip.x + 1.7f, pip.y + 1.7f, pip.width - 3.4f, pip.height - 3.4f), ZzzFace, 1f);
    }

    void DrawZzzButton(Vector2 center, float diameter, ActionGlyph glyph, Color face, Color icon,
        float cooldownSeconds, float cooldownDuration, System.Action<Vector2, float, Color> mark)
    {
        float press = actionPress[(int)glyph];
        bool cooling = cooldownSeconds > 0.05f;
        float size = diameter * (1f - .055f * press);
        FillRounded(Disc(center + new Vector2(1f, 3.5f), size), new Color(0f, 0f, 0f, .42f), size * .5f);

        Color ring = cooling ? new Color32(120, 124, 132, 255) : ZzzRing;
        if (!cooling && glyph == ActionGlyph.Fire && aim)
            ring = Color.Lerp(ZzzRing, Cyan, .72f);
        FillRounded(Disc(center, size), ring, size * .5f);

        const float inset = 2.5f;
        float body = size - inset * 2f;
        Color fill = cooling ? Color.Lerp(face, ZzzFace, .8f) : Color.Lerp(face, Ivory, press * .3f);
        FillRounded(Disc(center, body), fill, body * .5f);

        if (cooling && cooldownSeconds >= .35f)
            Type(Disc(center, 48f), Mathf.Max(1, Mathf.CeilToInt(cooldownSeconds)).ToString(),
                20, Ivory, true, TextAnchor.MiddleCenter, true, -.06f, 1.35f);
        else
            mark(center, size * .3f, cooling ? new Color(icon.r, icon.g, icon.b, icon.a * .4f) : icon);

        if (cooling && cooldownDuration > 0.01f)
        {
            float u = 1f - Mathf.Clamp01(cooldownSeconds / cooldownDuration);
            float radius = size * .5f + 2.6f;
            Color sweep = glyph == ActionGlyph.Stance ? new Color32(236, 196, 255, 255) : ZzzGold;
            Arc(center, radius, -90f, 270f, 2.2f, new Color(1f, 1f, 1f, .16f));
            if (u > 0.02f)
                Arc(center, radius, -90f, -90f + u * 360f, 2.8f, sweep);
        }
    }

    void DrawUltimate(Vector2 center)
    {
        const float diameter = 74f;
        float press = actionPress[(int)ActionGlyph.Reload];
        float mag = Mathf.Clamp01(player.Ammo / (float)Mathf.Max(1, HarborFighter.Capacity));
        bool ready = !player.Reloading && mag >= .999f;
        if (ready)
            FillRounded(Disc(center, diameter * 1.24f), new Color(ZzzGold.r, ZzzGold.g, ZzzGold.b, .16f), diameter * .62f);

        float size = diameter * (1f - .05f * press);
        FillRounded(Disc(center + new Vector2(1f, 3.5f), size), new Color(0f, 0f, 0f, .42f), size * .5f);
        FillRounded(Disc(center, size), ready ? ZzzGold : ZzzRing, size * .5f);
        float body = size - 5f;
        FillRounded(Disc(center, body), Color.Lerp(ZzzFace, ZzzGold, ready ? .22f + press * .2f : press * .2f), body * .5f);
        DrawReloadIcon(center, size * .26f, Ivory);

        float radius = size * .5f + 3.4f;
        Color arc = !player.Reloading && player.Ammo <= 5 ? Amber : ZzzGold;
        Arc(center, radius, -90f, 270f, 3.5f, new Color(1f, 1f, 1f, .14f));
        float u = player.Reloading ? player.ReloadProgress : mag;
        if (u > 0.01f)
            Arc(center, radius, -90f, -90f + u * 360f, 4f, arc);

        Type(new Rect(center.x - 16f, center.y - size * .5f - 18f, 32f, 16f), "R",
            14, Ivory, true, TextAnchor.MiddleCenter, true, 0f, 1.25f);
    }

    void DrawDashPips(Vector2 center, float diameter)
    {
        float x = center.x - 17f;
        float y = center.y + diameter * .5f - 2f;
        for (int i = 0; i < MaxDashCharges; i++)
        {
            float fill = Mathf.Clamp01(dashCharges - i);
            var dot = new Rect(x + i * 9f, y, 5.5f, 5.5f);
            FillRounded(new Rect(dot.x - 1.2f, dot.y - 1.2f, dot.width + 2.4f, dot.height + 2.4f),
                new Color(0f, 0f, 0f, .7f), 4f);
            FillRounded(dot, Color.Lerp(new Color(1f, 1f, 1f, .35f), ZzzGold, fill), 3f);
        }
    }

    void DrawKeyBadge(Vector2 at, string key)
    {
        Type(new Rect(at.x - 11f, at.y - 8f, 22f, 16f), key,
            13, Ivory, true, TextAnchor.MiddleCenter, true, 0f, 1.25f);
    }

    static Rect Disc(Vector2 center, float diameter) =>
        new Rect(center.x - diameter * .5f, center.y - diameter * .5f, diameter, diameter);

    void DrawAttackIcon(Vector2 c, float size, Color ink)
    {
        float t = Mathf.Max(2.1f, size * .2f);
        Vector2 dir = new Vector2(.52f, .85f).normalized;
        Vector2 n = new Vector2(-dir.y, dir.x);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 o = n * (i * size * .4f);
            Stroke(c + o - dir * size * .9f, c + o + dir * size * .9f, t, ink);
        }
    }

    void DrawDodgeIcon(Vector2 c, float size, Color ink)
    {
        float t = Mathf.Max(2.5f, size * .24f);
        Vector2 tip = c + new Vector2(0f, -size * .78f);
        Stroke(c + new Vector2(-size * .8f, size * .36f), tip, t, ink);
        Stroke(tip, c + new Vector2(size * .8f, size * .36f), t, ink);
    }

    void DrawSkillIcon(Vector2 c, float size, Color ink)
    {
        Diamond(c, size * .7f, ink);
        float s = size * .3f;
        Fill(new Rect(c.x - s, c.y - s, s * 2f, s * 2f), ink);
    }

    void DrawJumpIcon(Vector2 c, float size, Color ink)
    {
        float t = Mathf.Max(2.3f, size * .22f);
        Vector2 tip = c + new Vector2(0f, -size * .82f);
        Stroke(c + new Vector2(0f, size * .7f), tip, t, ink);
        Stroke(tip, tip + new Vector2(-size * .55f, size * .5f), t, ink);
        Stroke(tip, tip + new Vector2(size * .55f, size * .5f), t, ink);
    }

    void DrawReloadIcon(Vector2 c, float size, Color ink)
    {
        float w = Mathf.Max(2.2f, size * .22f);
        Arc(c, size * .8f, 35f, 250f, w, ink);
        float a = 35f * Mathf.Deg2Rad;
        Vector2 tip = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * .8f;
        Vector2 back = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 side = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
        Stroke(tip, tip + (-back + side) * size * .46f, w, ink);
        Stroke(tip, tip + (-back - side) * size * .46f, w, ink);
    }

    void DrawMouseHint(Vector2 c)
    {
        var body = new Rect(c.x - 5.5f, c.y - 7.5f, 11f, 15f);
        FillRounded(body, new Color(0f, 0f, 0f, .55f), 4.5f);
        FillRounded(new Rect(body.x + 1f, body.y + 1f, body.width - 2f, body.height - 2f), Ivory, 4f);
        Fill(new Rect(c.x - .7f, body.y + 2f, 1.4f, 6.5f), ZzzFace);
        FillRounded(new Rect(body.x + 1.5f, body.y + 1.6f, 3.8f, 5f), ZzzFace, 1.2f);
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
            if (Physics.Linecast(view.transform.position, wp, CoverMask, QueryTriggerInteraction.Ignore)) continue;
            float sx = sp.x * invScale;
            float sy = (Screen.height - sp.y) * invScale;
            float hp = bot.Fighter.MaxHealth > 0 ? bot.Fighter.Health / (float)bot.Fighter.MaxHealth : 0f;
            if (bot.DamagedUntil >= Time.time)
            {
                var bar = new Rect(sx - 24f, sy - 9f, 48f, 4.5f);
                FillRounded(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f),
                    new Color(0f, 0f, 0f, .8f), 2f);
                if (hp > .001f)
                    FillRounded(new Rect(bar.x, bar.y, Mathf.Max(3f, bar.width * hp), bar.height),
                        hp <= .28f ? ZzzHpLow : ZzzHp, 2f);
            }
            else
            {
                var pivot = new Vector2(sx, sy);
                Diamond(pivot, 2.4f, new Color(0f, 0f, 0f, .55f));
                Diamond(pivot, 1.35f, ZzzHp);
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
            bool heavy = p.Crit || p.Blast;
            Type(new Rect(sx - 72f, sy - 26f, 144f, 48f), heavy ? p.Value + "!!" : p.Value.ToString(),
                Mathf.RoundToInt((heavy ? 30f : 18f) + emphasis * 6f),
                Tint(heavy ? ZzzCrit : new Color32(232, 246, 255, 255), alpha), true,
                TextAnchor.MiddleCenter, true, -.18f, 1.8f);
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
