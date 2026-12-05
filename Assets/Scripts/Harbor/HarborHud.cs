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
    static readonly Color ZzzChain = new Color32(72, 198, 255, 255);
    static readonly Color ZzzMax = new Color32(255, 146, 40, 255);
    static readonly Color ZzzCrit = new Color32(64, 214, 255, 255);

    Texture2D plateFinish, meterFinish, healthyFinish;
    Texture2D clusterAttack, clusterDash, clusterSkill, clusterSwitch, clusterUlt, clusterMouse;
    bool clusterArtReady;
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

        const float portraitSize = 52f;
        var frame = new Rect(x, y, portraitSize, portraitSize);
        FillRounded(frame, new Color(0f, 0f, 0f, .94f), 8f);
        FillRounded(new Rect(frame.x + 2f, frame.y + 2f, frame.width - 4f, frame.height - 4f),
            critical ? Color.Lerp(ZzzHpLow, Ivory, .35f + warning * .4f) : new Color32(214, 220, 226, 255), 7f);
        var portrait = new Rect(frame.x + 3.5f, frame.y + 3.5f, frame.width - 7f, frame.height - 7f);
        FillRounded(portrait, new Color32(12, 13, 16, 255), 6f);
        if (profileArt != null)
            GUI.DrawTexture(portrait, profileArt, ScaleMode.ScaleAndCrop, true, 0f, Color.white,
                Vector4.zero, Vector4.one * 6f);
        Type(new Rect(frame.x + 2f, frame.yMax - 14f, 22f, 12f), "01",
            9, Ivory, true, TextAnchor.MiddleCenter, true, 0f, .8f);

        float barX = frame.xMax + 6f;
        float barW = 198f;
        float barH = 14f;
        float barY = frame.center.y - barH * .5f + 4f;
        Type(new Rect(barX, barY - 16f, 120f, 14f), "VESPER",
            11, Ivory, true, TextAnchor.MiddleLeft, true, -.08f, .9f);

        var track = new Rect(barX, barY, barW, barH);
        Matrix4x4 previous = Skew(track.center.y, -.16f);
        FillRounded(new Rect(track.x - 1.5f, track.y - 1.5f, track.width + 3f, track.height + 3f),
            new Color(0f, 0f, 0f, .92f), 2f);
        FillRounded(track, new Color32(8, 9, 12, 255), 2f);
        var inner = new Rect(track.x + 1.2f, track.y + 1.2f, track.width - 2.4f, track.height - 2.4f);
        float ghost = Mathf.Clamp01(shownHealth);
        if (ghost > fraction + .012f)
            FillRounded(new Rect(inner.x, inner.y, inner.width * ghost, inner.height),
                new Color(.85f, .9f, .94f, .55f), 1.5f);
        if (fraction > .001f)
        {
            var fill = new Rect(inner.x, inner.y, Mathf.Max(inner.height, inner.width * fraction), inner.height);
            Color prev = GUI.color;
            Color pulse = critical ? Color.Lerp(Color.white, new Color(1f, .72f, .55f), warning) : Color.white;
            GUI.color = DisplayColor(pulse);
            GUI.DrawTextureWithTexCoords(fill, PartyHealthFill(critical), new Rect(0f, 0f, fraction, 1f));
            GUI.color = prev;
            Fill(new Rect(fill.x + 1f, fill.y + .4f, Mathf.Max(0f, fill.width - 2f), 1.6f), new Color(1f, 1f, 1f, .45f));
            for (int i = 1; i < 8; i++)
            {
                float tick = inner.x + inner.width * i / 8f;
                if (tick > fill.xMax) break;
                Fill(new Rect(tick, inner.y, 1f, inner.height), new Color(0f, 0f, 0f, .35f));
            }
        }
        GUI.matrix = previous;
        Type(new Rect(barX, barY - 1f, barW - 4f, barH), player.Health + "/" + player.MaxHealth,
            12, Ivory, true, TextAnchor.MiddleRight, true, -.08f, 1.15f);

        DrawReserveSlot(barX + barW + 10f, frame.center.y, new Color32(92, 96, 104, 255));
        DrawReserveSlot(barX + barW + 78f, frame.center.y, new Color32(72, 70, 78, 255));
    }

    void DrawReserveSlot(float x, float midY, Color mark)
    {
        var face = new Rect(x, midY - 13f, 26f, 26f);
        FillRounded(face, new Color(0f, 0f, 0f, .9f), 5f);
        FillRounded(new Rect(face.x + 2f, face.y + 2f, face.width - 4f, face.height - 4f),
            new Color32(18, 19, 22, 255), 4f);
        FillRounded(new Rect(face.center.x - 4f, face.center.y - 4f, 8f, 8f), mark, 2f);
        var bar = new Rect(face.xMax + 4f, midY - 2.5f, 36f, 5f);
        FillRounded(bar, new Color(0f, 0f, 0f, .85f), 1.5f);
        FillRounded(new Rect(bar.x + .6f, bar.y + .6f, 8f, bar.height - 1.2f),
            new Color(mark.r, mark.g, mark.b, .55f), 1f);
    }

    Texture2D partyHealthFill, partyHealthCritical;

    Texture2D PartyHealthFill(bool critical)
    {
        if (critical)
        {
            return partyHealthCritical ??= FinishTexture("HP critical", 128, 16, (u, v) =>
            {
                Color ink = Color.Lerp(new Color32(176, 24, 48, 255), new Color32(255, 168, 96, 255),
                    Mathf.SmoothStep(0f, 1f, u));
                float sheen = Mathf.Clamp01(.58f + .36f * v + .2f * Mathf.Exp(-Mathf.Pow((v - .8f) * 10f, 2f)));
                return Color.Lerp(Color.black, ink, sheen);
            });
        }
        return partyHealthFill ??= FinishTexture("HP vitality", 128, 16, (u, v) =>
        {
            Color ink = Color.Lerp(new Color32(64, 196, 28, 255), new Color32(226, 255, 72, 255),
                Mathf.SmoothStep(0f, 1f, u));
            float sheen = Mathf.Clamp01(.6f + .36f * v + .24f * Mathf.Exp(-Mathf.Pow((v - .82f) * 11f, 2f)));
            return Color.Lerp(Color.black, ink, sheen);
        });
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
        Type(new Rect(x - 6f, y - 18f - pop * 6f, 250f, 86f), comboCount.ToString("0000"),
            Mathf.RoundToInt(62f + pop * 8f), Tint(Ivory, alpha), true,
            TextAnchor.MiddleLeft, true, -.2f, 2.6f);
        Type(new Rect(x + 2f, y + 64f, 170f, 22f), maximum ? "MAXIMUM" : "CHAIN",
            16, Tint(maximum ? ZzzMax : ZzzChain, alpha), true,
            TextAnchor.MiddleLeft, true, -.18f, 1.25f);
    }

    // Bottom-right cluster: attack (LMB), dash (Shift), inert skill, jump (Space), reload (R).
    void DrawSkillCluster(float right, float bottom)
    {
        EnsureClusterArt();
        const float d = 52f;
        const float step = 60f;
        float y = bottom - 50f;
        float goldX = right - 32f;
        var jump = new Vector2(goldX, y);
        var skill = new Vector2(goldX - step, y);
        var dodge = new Vector2(goldX - step * 2f, y);
        var attack = new Vector2(goldX - step * 3f, y);
        var ult = new Vector2(goldX, y - 70f);

        DrawMagazine(attack.x - 32f, y);

        float firePress = actionPress[(int)ActionGlyph.Fire];
        Color fireTint = player.Reloading ? new Color(.72f, .72f, .72f, 1f) : Color.white;
        DrawClusterSprite(attack, d, clusterAttack, firePress, fireTint);
        DrawMousePill(new Vector2(attack.x, attack.y + d * .5f + 12f));

        float dashPress = actionPress[(int)ActionGlyph.Dash];
        bool dashLocked = dashCharges < 1f;
        DrawClusterSprite(dodge, d, clusterDash, dashPress, dashLocked ? new Color(.5f, .5f, .5f, 1f) : Color.white);
        if (dashLocked)
        {
            float remain = (1f - Mathf.Clamp01(dashCharges)) * DashRechargeDuration;
            Type(Disc(dodge, 36f), Mathf.Max(1, Mathf.CeilToInt(remain)).ToString(),
                16, Ivory, true, TextAnchor.MiddleCenter, true, 0f, 1.2f);
        }
        DrawKeyPill(new Vector2(dodge.x, dodge.y + d * .5f + 12f), 46f, "Shift");

        DrawClusterSprite(skill, d, clusterSkill, 0f, Color.white);

        float jumpPress = actionPress[(int)ActionGlyph.Jump];
        DrawClusterSprite(jump, d, clusterSwitch, jumpPress, Color.white);
        DrawKeyPill(new Vector2(jump.x, jump.y + d * .5f + 12f), 52f, "Space");

        float reloadPress = actionPress[(int)ActionGlyph.Reload];
        DrawClusterSprite(ult, d, clusterUlt, reloadPress, Color.white);
        DrawKeyPill(new Vector2(ult.x, (ult.y + jump.y) * .5f), 20f, "R");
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

    void EnsureClusterArt()
    {
        if (clusterArtReady) return;
        clusterAttack = Resources.Load<Texture2D>("HarborHud/ClusterAttack");
        clusterDash = Resources.Load<Texture2D>("HarborHud/ClusterDash");
        clusterSkill = Resources.Load<Texture2D>("HarborHud/ClusterSkill");
        clusterSwitch = Resources.Load<Texture2D>("HarborHud/ClusterSwitch");
        clusterUlt = Resources.Load<Texture2D>("HarborHud/ClusterUlt");
        clusterMouse = Resources.Load<Texture2D>("HarborHud/ClusterMouse");
        clusterArtReady = true;
    }

    void DrawClusterSprite(Vector2 center, float diameter, Texture2D tex, float press, Color tint)
    {
        float size = diameter * (1f - .04f * Mathf.Clamp01(press));
        var rect = Disc(center, size);
        if (tex == null)
        {
            FillRounded(rect, ZzzFace, size * .5f);
            return;
        }
        Color previous = GUI.color;
        GUI.color = DisplayColor(tint);
        GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
        GUI.color = previous;
    }

    void DrawKeyPill(Vector2 center, float width, string text)
    {
        float height = 15f;
        var rect = new Rect(center.x - width * .5f, center.y - height * .5f, width, height);
        FillRounded(rect, new Color(0f, 0f, 0f, .94f), height * .48f);
        Type(rect, text, 12, Color.white, true, TextAnchor.MiddleCenter);
    }

    void DrawMousePill(Vector2 center)
    {
        var pill = new Rect(center.x - 10f, center.y - 8f, 20f, 16f);
        FillRounded(pill, new Color(0f, 0f, 0f, .94f), 8f);
        if (clusterMouse == null) return;
        var icon = new Rect(center.x - 5.5f, center.y - 6.5f, 11f, 13f);
        Color previous = GUI.color;
        GUI.color = DisplayColor(Color.white);
        GUI.DrawTexture(icon, clusterMouse, ScaleMode.ScaleToFit, true);
        GUI.color = previous;
    }

    static Rect Disc(Vector2 center, float diameter) =>
        new Rect(center.x - diameter * .5f, center.y - diameter * .5f, diameter, diameter);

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
        Destroy(partyHealthFill);
        Destroy(partyHealthCritical);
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

        var dock = new Rect(w * .5f - 214f, h * .5f - 214f, 428f, 428f);
        MenuSurface(dock, "PAUSED", MenuYellow);
        float x = dock.x + 28f;
        float width = dock.width - 56f;
        float y = dock.y + 86f;

        Setting(new Rect(x, y, width, 46f), "AIM SENSITIVITY", ref mouseScale, .45f, 1.8f);
        Setting(new Rect(x, y + 52f, width, 46f), "MASTER AUDIO", ref masterVolume, 0f, 1f);
        AudioListener.volume = masterVolume;

        if (MenuButton(new Rect(x, y + 116f, width, 46f), "RESUME", "ESC", primary: true))
        {
            SetPhase(Phase.Play);
            return;
        }
        if (MenuButton(new Rect(x, y + 170f, width, 40f), "CONTROLS"))
        {
            pauseShowControls = true;
            return;
        }
        if (MenuButton(new Rect(x, y + 216f, width, 40f), "RESTART"))
        {
            Begin();
            return;
        }
        if (MenuButton(new Rect(x, y + 262f, width, 40f), "RETURN TO TITLE"))
            SetPhase(Phase.Title);
    }

    void DrawControls(float w, float h)
    {
        var dock = new Rect(w * .5f - 330f, h * .5f - 230f, 660f, 460f);
        MenuSurface(dock, "CONTROLS", MenuYellow);
        float x = dock.x + 28f;
        float y = dock.y + 88f;
        float right = x + 316f;
        Control(x, y, "WASD", "MOVE");
        Control(x, y + 44f, "LMB", "FIRE");
        Control(x, y + 88f, "RMB", "SHOULDER AIM");
        Control(x, y + 132f, "SHIFT", "DASH");
        Control(x, y + 176f, "HOLD C", "CROUCH");
        Control(x, y + 220f, "SHIFT + C", "SLIDE");
        Control(right, y, "SHIFT", "HOLD TO SPRINT");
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
        var dock = new Rect(w * .5f - 236f, h * .5f - 168f, 472f, 336f);
        MenuSurface(dock, won ? "SECTOR CLEARED" : "OPERATOR DOWN", won ? MenuYellow : Crimson);
        int seconds = Mathf.FloorToInt(roundTime);
        int neutralized = opponentSpawns.Length - bots.Count;
        string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
        float x = dock.x + 28f, y = dock.y + 96f;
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

    static readonly Color MenuYellow = new Color32(255, 204, 48, 255);

    void MenuSurface(Rect rect, string title, Color accent)
    {
        FillRounded(rect, new Color(.035f, .04f, .05f, .94f), 6f);
        Fill(new Rect(rect.x, rect.y, rect.width, 3f), accent);
        Fill(new Rect(rect.x, rect.y, 16f, 2f), accent);
        Fill(new Rect(rect.x, rect.y, 2f, 16f), accent);
        Fill(new Rect(rect.xMax - 16f, rect.y, 16f, 2f), accent);
        Fill(new Rect(rect.xMax - 2f, rect.y, 2f, 16f), accent);
        Type(new Rect(rect.x + 22f, rect.y + 14f, rect.width - 44f, 40f),
            title, 28, Ivory, true, TextAnchor.MiddleLeft, true, -.08f, 1.1f);
        Fill(new Rect(rect.x + 22f, rect.y + 60f, rect.width - 44f, 1f), new Color(1f, 1f, 1f, .14f));
    }

    void Control(float x, float y, string key, string label)
    {
        float pillW = Mathf.Clamp(26f + key.Length * 8.2f, 42f, 112f);
        DrawKeyPill(new Vector2(x + pillW * .5f, y + 15f), pillW, key);
        Type(new Rect(x + 124f, y, 180f, 30f), label, 16, Ivory, true);
        Fill(new Rect(x, y + 36f, 286f, 1f), new Color(1f, 1f, 1f, .08f));
    }

    void ResultValue(float x, float y, string label, string value)
    {
        Type(new Rect(x, y, 130f, 16f), label, 12, Steel, true);
        Type(new Rect(x, y + 14f, 130f, 40f), value, 30, Ivory, true, TextAnchor.MiddleLeft, true, -.1f, 1.2f);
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
            FillRounded(track, new Color(0f, 0f, 0f, .72f), 3f);
            if (fraction > .01f)
                FillRounded(new Rect(track.x, track.y, Mathf.Max(8f, track.width * fraction), track.height), MenuYellow, 3f);
            FillRounded(new Rect(track.x + fraction * track.width - 5f, track.y - 3f, 10f, 14f), Ivory, 3f);
        }
        // Keep native drag capture while drawing the track and knob in the menu palette.
        var hit = new Rect(track.x - 5f, track.y - 6f, track.width + 10f, 20f);
        value = GUI.HorizontalSlider(hit, value, min, max, GUIStyle.none, GUIStyle.none);
    }

    bool MenuButton(Rect rect, string text, string key = null, bool primary = false)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        bool active = primary || hover;
        FillRounded(rect, new Color(.07f, .08f, .1f, .96f), 5f);
        Fill(new Rect(rect.x, rect.y, 3f, rect.height), active ? MenuYellow : new Color(1f, 1f, 1f, .2f));
        Type(new Rect(rect.x + 16f, rect.y, rect.width - 86f, rect.height),
            text, primary ? 20 : 16, active ? MenuYellow : Ivory, true);
        if (key != null)
            DrawKeyPill(new Vector2(rect.xMax - 36f, rect.center.y), 52f, key);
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
