using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThirdPersonGame
{
    [SerializeField] Font interfaceFont;
    [SerializeField] Font titleFont;
    [SerializeField] Font openingFont;
    [SerializeField] Texture2D profileArt;

    static readonly Color Panel = new Color32(12, 16, 24, 255);
    static readonly Color PanelDark = new Color32(8, 10, 16, 255);
    static readonly Color Border = new Color32(226, 236, 248, 255);
    static readonly Color Volt = new Color32(214, 245, 56, 255);
    static readonly Color Cyan = new Color32(72, 214, 232, 255);
    static readonly Color Amber = new Color32(242, 184, 72, 255);
    static readonly Color Ivory = new Color32(244, 247, 252, 255);
    static readonly Color Steel = new Color32(156, 172, 194, 255);
    static readonly Color Crimson = new Color32(236, 68, 92, 255);
    static readonly Color OpeningInk = new Color32(245, 245, 245, 255);

    const string OpeningTitle = "Harbor Night Patrol";
    const float OpeningFontSize = 49f * .75f;

    readonly Dictionary<(int, bool, TextAnchor), GUIStyle> type = new Dictionary<(int, bool, TextAnchor), GUIStyle>();
    float titleOpened, titleElapsed, titleLastTick, openingExitAt = -1f, roundRevealedAt;
    float roundTime, hitNoticeUntil, shownHealth = 1f;
    int firedRounds, landedRounds;
    float mouseScale = 1f;
    float masterVolume = 1f;
    bool pauseShowControls;

    GUIStyle openingStyle;
    GUIContent[] openingGlyphs;
    readonly float[] openingGlyphOffsets = new float[OpeningTitle.Length];
    float openingOpticalCenter;
    static Texture2D softRibbonTex;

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

    void DrawTitle(float w, float h, float scale)
    {
        var screen = new Rect(0f, 0f, w, h);
        Fill(screen, Color.black);
        if (Event.current.type == EventType.Repaint)
        {
            float now = Time.unscaledTime;
            if (titleLastTick > 0f)
                titleElapsed += Mathf.Min(0.035f, Mathf.Max(0f, now - titleLastTick));
            titleLastTick = now;
        }
        float elapsed = Mathf.Max(titleElapsed, Mathf.Min(0.4f, Time.unscaledTime - titleOpened));
        float exitFade = 1f;
        if (openingExitAt >= 0f)
            exitFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - openingExitAt) / .42f));

        if (Event.current.type == EventType.Repaint)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            DrawOpeningTitle(Screen.width, Screen.height, Mathf.Max(1, Mathf.RoundToInt(OpeningFontSize * scale)), elapsed, exitFade);
            GUI.matrix = matrix;
        }
        if (elapsed > 2.65f && openingExitAt < 0f)
        {
            float invite = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 2.65f) / 0.85f));
            float pulse = 0.72f + 0.28f * Mathf.Sin((elapsed - 2.65f) * 2.2f);
            Type(new Rect(w * .5f - 200f, h * .88f, 400f, 26f), "Press Enter", 14,
                Tint(Ivory, .58f * invite * pulse), true, TextAnchor.MiddleCenter);
        }
        if (GUI.Button(screen, GUIContent.none, GUIStyle.none)) RequestStart();
    }

    void DrawOpeningTitle(float width, float height, int size, float elapsed, float exitFade)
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
            for (int i = 0; i < openingGlyphs.Length; i++)
                openingGlyphs[i] = new GUIContent(OpeningTitle[i].ToString());
        }

        if (openingStyle.fontSize != size)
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
                    float pairWidth = openingStyle.CalcSize(pair).x - openingStyle.CalcSize(previous).x - advance;
                    pen += pairWidth;
                }
                openingGlyphOffsets[i] = pen;
                if (openingFont.GetCharacterInfo(OpeningTitle[i], out var glyph, size, FontStyle.Normal))
                {
                    if (glyph.maxX > glyph.minX)
                    {
                        left = Mathf.Min(left, pen + glyph.minX);
                        right = Mathf.Max(right, pen + glyph.maxX);
                    }
                    pen += glyph.advance;
                }
                else pen += advance;
            }
            openingOpticalCenter = float.IsInfinity(left) ? pen * .5f : (left + right) * .5f;
        }

        float startX = Mathf.Round(width * .5f - openingOpticalCenter);
        float centerY = height * .5f;
        float glyphSpan = Mathf.Max(1f, openingOpticalCenter * 2f);
        float lineP = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 1.1f) / 0.90f)) * exitFade;
        if (lineP > 0.005f)
        {
            float ruleW = glyphSpan * 0.72f * lineP;
            DrawRibbon(new Rect(width * .5f - ruleW * 0.5f, centerY + size * 0.62f, ruleW, 1.5f),
                new Color(Amber.r, Amber.g, Amber.b, 0.55f * lineP));
        }

        for (int i = 0; i < openingGlyphs.Length; i++)
        {
            float glyphStart = 0.42f + i * 0.052f;
            float glyphFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - glyphStart) / 0.92f));
            float alpha = glyphFade * exitFade;
            if (alpha <= 0.002f) continue;
            float glideY = (1f - glyphFade) * (size * 0.28f);
            openingStyle.normal.textColor = new Color(OpeningInk.r, OpeningInk.g, OpeningInk.b, alpha);
            GUI.Label(new Rect(startX + openingGlyphOffsets[i], centerY - size + glideY, size * 2f, size * 2f),
                openingGlyphs[i], openingStyle);
        }
    }

    void RequestStart()
    {
        if (openingExitAt < 0f) openingExitAt = Time.unscaledTime;
    }

    void DrawCombat(float w, float h, float scale)
    {
        float x = w * .5f, y = h * .5f;

        // 1) Top-Left ZZZ-Style Agent Status Card (Portrait + HP + Dash Energy + Slide Readiness)
        var agentCard = new Rect(24f, 20f, 336f, 84f);
        PanelCard(agentCard, .72f, Volt, 16f);
        var pRect = new Rect(agentCard.x + 12f, agentCard.y + 9f, 66f, 66f);
        if (profileArt != null && Event.current.type == EventType.Repaint)
        {
            GUI.DrawTexture(pRect, profileArt, ScaleMode.ScaleAndCrop, true, 0f, Color.white,
                Vector4.zero, new Vector4(13f, 13f, 13f, 13f));
            OutlineRounded(pRect, Tint(player.Health <= 28 ? Crimson : Volt, 0.85f), 13f, 1.4f);
        }
        var unitTag = new Rect(pRect.x + 3f, pRect.yMax - 16f, 22f, 13f);
        FillRounded(unitTag, Tint(PanelDark, 0.88f), 5f);
        Type(unitTag, "04", 8, Volt, true, TextAnchor.MiddleCenter);

        float rx = agentCard.x + 88f;
        Type(new Rect(rx, agentCard.y + 7f, 68f, 20f), "VESPER", 14, Ivory, true);
        Type(new Rect(rx + 64f, agentCard.y + 9f, 64f, 16f), "UNIT-04", 10, Steel);
        Type(new Rect(agentCard.xMax - 88f, agentCard.y + 5f, 48f, 22f),
            player.Health.ToString("000"), 18, player.Health <= 28 ? Crimson : Ivory, true, TextAnchor.MiddleRight);
        Type(new Rect(agentCard.xMax - 38f, agentCard.y + 9f, 28f, 16f), "/100", 10, Steel, false, TextAnchor.MiddleRight);

        float fraction = player.Health / (float)player.MaxHealth;
        float hpBarW = 234f;
        float hpBarY = agentCard.y + 33f;
        FillRounded(new Rect(rx, hpBarY, hpBarW, 10f), Tint(PanelDark, .90f), 5f);
        if (shownHealth > 0.001f)
            FillRounded(new Rect(rx, hpBarY, Mathf.Max(10f, hpBarW * Mathf.Clamp01(shownHealth)), 10f), Tint(Crimson, .78f), 5f);
        if (fraction > 0.001f)
        {
            float activeW = Mathf.Max(10f, hpBarW * Mathf.Clamp01(fraction));
            FillRounded(new Rect(rx, hpBarY, activeW, 10f), fraction <= .28f ? Crimson : Volt, 5f);
            if (activeW > 18f)
                DrawRibbon(new Rect(rx + 5f, hpBarY + 1.5f, activeW - 10f, 1.5f), Tint(Ivory, 0.42f));
        }

        Type(new Rect(rx, agentCard.y + 50f, 36f, 14f), "DASH", 9, Steel, true);
        for (int i = 0; i < MaxDashCharges; i++)
        {
            float chargeFill = Mathf.Clamp01(dashCharges - i);
            float bx = rx + 36f + i * 56f;
            FillRounded(new Rect(bx, agentCard.y + 53f, 50f, 7f), Tint(PanelDark, .86f), 3.5f);
            if (chargeFill > 0.001f)
                FillRounded(new Rect(bx, agentCard.y + 53f, Mathf.Max(7f, 50f * chargeFill), 7f),
                    chargeFill >= 1f ? Cyan : Tint(Cyan, 0.45f), 3.5f);
        }

        string slideLabel = IsSliding ? "SLIDING" : SlideReady ? "SLIDE READY" : "COOLDOWN";
        Color slideBg = IsSliding ? Tint(Volt, 0.92f) : Tint(PanelDark, 0.80f);
        Color slideFg = IsSliding ? PanelDark : SlideReady ? Ivory : Steel;
        Pill(new Rect(agentCard.xMax - 90f, agentCard.y + 49f, 78f, 17f), slideLabel, slideBg, slideFg);

        if (comboCount >= 2)
        {
            var comboRect = new Rect(24f, 112f, 134f, 28f);
            PanelCard(comboRect, .72f, Volt, 14f);
            Type(comboRect, "×" + comboCount + " COMBO", 14, Volt, true, TextAnchor.MiddleCenter, true);
        }

        // 2) Top-Center Active Target Health Bar (only when damaging an enemy)
        Bot activeTarget = null;
        float latestHit = float.MinValue;
        foreach (var b in bots)
        {
            if (b.DamagedUntil >= Time.time && b.DamagedUntil > latestHit)
            {
                latestHit = b.DamagedUntil;
                activeTarget = b;
            }
        }
        if (activeTarget != null)
        {
            var barRect = new Rect(x - 165f, 20f, 330f, 36f);
            PanelCard(barRect, .74f, Crimson, 12f);
            Type(new Rect(barRect.x + 12f, barRect.y + 4f, 208f, 16f), "KITE-04 PATROL AUTOMAT", 11, Ivory, true);
            Type(new Rect(barRect.xMax - 95f, barRect.y + 4f, 83f, 16f),
                activeTarget.Fighter.Health + " / " + activeTarget.Fighter.MaxHealth, 11, Steel, false, TextAnchor.MiddleRight);
            Meter(barRect.x + 12f, barRect.y + 23f, barRect.width - 24f, 5f,
                activeTarget.Fighter.Health / (float)activeTarget.Fighter.MaxHealth, Crimson);
        }

        // 3) Top-Right Compact Mission Capsule (no combat HUD keybind clutter)
        var mission = new Rect(w - 228f, 20f, 204f, 56f);
        PanelCard(mission, .62f, Volt, 14f);
        Pill(new Rect(mission.x + 14f, mission.y + 8f, 60f, 17f), "WAVE 01", Volt, PanelDark);
        Type(new Rect(mission.x + 82f, mission.y + 7f, 108f, 18f), "PIER 04", 11, Ivory, true, TextAnchor.MiddleRight);
        Type(new Rect(mission.x + 14f, mission.y + 30f, 104f, 18f),
            "TARGET  " + bots.Count + " / " + opponentSpawns.Length, 10, Steel);
        for (int i = 0; i < opponentSpawns.Length; i++)
            Diamond(new Vector2(mission.xMax - 18f - i * 16f, mission.y + 39f), 4.6f,
                i < bots.Count ? Crimson : Tint(Steel, .22f));

        var menuHint = new Rect(w - 118f, 82f, 94f, 22f);
        FillRounded(menuHint, Tint(Panel, .44f), 11f);
        OutlineRounded(menuHint, Tint(Border, .18f), 11f, 1f);
        Type(menuHint, "ESC · MENU", 9, Steel, true, TextAnchor.MiddleCenter);

        // 4) Bottom-Right Minimal Weapon Capsule (Bottom-Left kept completely open)
        var weapon = new Rect(w - 236f, h - 98f, 212f, 74f);
        PanelCard(weapon, .66f, Cyan, 16f);
        Type(new Rect(weapon.x + 14f, weapon.y + 8f, 128f, 16f), "HBR-30X NOCTURNE", 10, Steel, true);
        Pill(new Rect(weapon.xMax - 58f, weapon.y + 7f, 46f, 17f), automatic ? "AUTO" : "SEMI",
            Tint(PanelDark, 0.78f), Ivory);
        Type(new Rect(weapon.x + 14f, weapon.y + 25f, 72f, 40f), player.Ammo.ToString("00"),
            34, player.Ammo <= 5 ? Crimson : Ivory, true);
        Type(new Rect(weapon.x + 76f, weapon.y + 37f, 64f, 22f), "/ " + player.Reserve, 14, Steel);
        if (player.Reloading)
        {
            Type(new Rect(weapon.xMax - 84f, weapon.y + 39f, 72f, 18f), "RELOADING", 10, Volt, true, TextAnchor.MiddleRight);
            Meter(weapon.x + 14f, weapon.y + 65f, weapon.width - 28f, 4f, player.ReloadProgress, Volt);
        }

        DrawWorldOverlays(scale);
        if (player.Health > 0) DrawReticle(x, y);
        else if (dyingTimer >= 0.35f)
            DrawDeathBanner(w, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dyingTimer - 0.35f) / 0.70f)), false);

        if (hitNoticeUntil > Time.time)
        {
            string notice = lastKnockdown ? "HOSTILE DOWN" : lastHeadshot ? "CRITICAL HIT" : "HIT";
            float fade = Mathf.Clamp01((hitNoticeUntil - Time.time) * 6f);
            Type(new Rect(x - 95f, y + 24f, 190f, 22f), notice, 12,
                Tint(lastHeadshot || lastKnockdown ? Amber : Ivory, fade), true, TextAnchor.MiddleCenter, true);
        }
        else if (muzzleBlocked && aim)
            Type(new Rect(x - 95f, y + 24f, 190f, 22f), "MUZZLE OBSTRUCTED", 11, Crimson, true, TextAnchor.MiddleCenter, true);

        if (damageFlash > 0f)
        {
            Vector3 direction = view.transform.InverseTransformDirection(damageFrom - player.transform.position);
            var pivot = new Vector2(x, y);
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, pivot);
            Color threat = Tint(Crimson, Mathf.Min(.92f, damageFlash * 2.4f));
            Fill(new Rect(x - 10f, y - 68f, 20f, 2.5f), threat);
            Fill(new Rect(x - 1f, y - 73f, 2.5f, 6f), threat);
            GUI.matrix = matrix;
        }
    }

    void DrawControlRow(Rect rect, string key, string title, string desc)
    {
        if (Event.current.type != EventType.Repaint) return;
        FillRounded(rect, Tint(PanelDark, 0.74f), 10f);
        OutlineRounded(rect, Tint(Border, 0.16f), 10f, 1f);
        var keyRect = new Rect(rect.x + 8f, rect.y + 6f, 66f, rect.height - 12f);
        FillRounded(keyRect, Tint(Volt, 0.16f), 7f);
        OutlineRounded(keyRect, Tint(Volt, 0.55f), 7f, 1f);
        Type(keyRect, key, 10, Volt, true, TextAnchor.MiddleCenter);
        Type(new Rect(rect.x + 84f, rect.y + 3f, rect.width - 92f, 17f), title, 11, Ivory, true);
        Type(new Rect(rect.x + 84f, rect.y + 18f, rect.width - 92f, 15f), desc, 9, Steel);
    }

    void Pill(Rect rect, string text, Color bg, Color fg)
    {
        float rad = Mathf.Min(rect.height * 0.5f, 9f);
        FillRounded(rect, bg, rad);
        OutlineRounded(rect, Tint(Border, 0.25f), rad, 1f);
        Type(rect, text, 9, fg, true, TextAnchor.MiddleCenter);
    }

    void DrawWorldOverlays(float scale)
    {
        if (Event.current.type != EventType.Repaint) return;
        float invScale = 1f / scale;

        foreach (var bot in bots)
        {
            if (bot.DamagedUntil < Time.time) continue;
            Vector3 wp = bot.Fighter.Chest + Vector3.up * 0.52f;
            Vector3 sp = view.WorldToScreenPoint(wp);
            if (sp.z <= 0.1f) continue;
            float sx = sp.x * invScale;
            float sy = (Screen.height - sp.y) * invScale;
            float hp = bot.Fighter.Health / (float)bot.Fighter.MaxHealth;
            Meter(sx - 30f, sy, 60f, 4f, hp, Crimson);
            Type(new Rect(sx - 45f, sy - 15f, 90f, 14f), "KITE-04", 9, Ivory, true, TextAnchor.MiddleCenter, true);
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
            float alpha = 1f - Mathf.SmoothStep(0.45f, 1f, t);
            string label = p.Blast ? "BLAST " + p.Value : p.Crit ? "CRIT " + p.Value : p.Value.ToString();
            Color col = p.Blast ? Amber : p.Crit ? Crimson : Ivory;
            Type(new Rect(sx - 55f, sy - 14f, 110f, 24f), label, p.Crit ? 17 : 14, Tint(col, alpha), true,
                TextAnchor.MiddleCenter, true);
        }
    }

    static void PanelCard(Rect rect, float alpha, Color accent, float radius = 14f)
    {
        if (Event.current.type != EventType.Repaint) return;
        FillRounded(rect, Tint(Panel, alpha), radius);
        if (rect.width > 24f)
            DrawRibbon(new Rect(rect.x + 12f, rect.y + 1.2f, rect.width - 24f, 1f), Tint(Ivory, 0.14f));
        OutlineRounded(rect, Tint(Border, Mathf.Min(0.32f, alpha * 0.36f)), radius, 1f);
        float accentH = Mathf.Max(8f, rect.height - 22f);
        if (rect.height >= 26f)
            FillRounded(new Rect(rect.x + 5f, rect.y + (rect.height - accentH) * 0.5f, 3f, accentH), Tint(accent, 0.88f), 1.5f);
    }

    static void OutlineRounded(Rect rect, Color color, float radius = 12f, float width = 1f)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color,
            new Vector4(width, width, width, width), new Vector4(radius, radius, radius, radius));
    }

    static void Diamond(Vector2 point, float half, Color color)
    {
        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, point);
        Fill(new Rect(point.x - half, point.y - half, half * 2f, half * 2f), color);
        GUI.matrix = matrix;
    }

    void DrawReticle(float x, float y)
    {
        if (!sprint || firingInput || IsSliding)
        {
            float gap = 4.8f + Cone * 2.4f;
            Color color = Tint(muzzleBlocked ? Crimson : Ivory, .88f);
            Fill(new Rect(x - .8f, y - .8f, 1.6f, 1.6f), Amber);
            float length = aim ? 3.8f : 5.6f;
            Fill(new Rect(x - gap - length, y - .6f, length, 1.2f), color);
            Fill(new Rect(x + gap, y - .6f, length, 1.2f), color);
            if (!aim)
            {
                Fill(new Rect(x - .6f, y - gap - length, 1.2f, length), color);
                Fill(new Rect(x - .6f, y + gap, 1.2f, length), color);
            }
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
            float spread = 16f + 4f*Mathf.Clamp01(hitFlash*4f);
            Fill(new Rect(x-spread-4f,y-1.4f,4f,2.8f), mark);
            Fill(new Rect(x+spread,y-1.4f,4f,2.8f), mark);
        }
        GUI.matrix = matrix;
    }

    void DrawDeathBanner(float w, float h, float fade, bool showStats)
    {
        if (fade <= 0.005f) return;
        float x = w * .5f, y = h * .5f;
        float bannerW = Mathf.Min(680f, w - 48f);
        float bannerY = y - 108f;
        DrawRibbon(new Rect(x - bannerW * .5f, bannerY, bannerW, 114f), new Color(0.06f, 0.02f, 0.04f, 0.68f * fade));
        DrawRibbon(new Rect(x - bannerW * .42f, bannerY + 4f, bannerW * .84f, 1.5f), Tint(Crimson, 0.78f * fade));
        DrawRibbon(new Rect(x - bannerW * .42f, bannerY + 109f, bannerW * .84f, 1.5f), Tint(Crimson, 0.78f * fade));

        Type(new Rect(x - 260f, bannerY + 14f, 520f, 48f), "OPERATOR DOWN", 36, Tint(Ivory, 0.98f * fade), true, TextAnchor.MiddleCenter, true);
        Type(new Rect(x - 260f, bannerY + 62f, 520f, 22f), "SIGNAL LOST  ·  VESPER // UNIT-04", 12, Tint(Crimson, 0.94f * fade), true, TextAnchor.MiddleCenter, true);
        if (showStats)
        {
            int seconds = Mathf.FloorToInt(roundTime);
            string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
            Type(new Rect(x - 268f, bannerY + 84f, 536f, 24f),
                "ELIMINATED " + (opponentSpawns.Length - bots.Count) + "   ·   ACCURACY " + accuracy
                + "   ·   TIME " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"),
                13, Tint(Steel, 0.95f * fade), false, TextAnchor.MiddleCenter, true);
        }
    }

    void DrawMenu(float w, float h)
    {
        float x = w * .5f, y = h * .5f;
        if (phase == Phase.Lose)
        {
            Fill(new Rect(0f, 0f, w, h), new Color(0.05f, 0.02f, 0.03f, 0.30f));
            DrawDeathBanner(w, h, 1f, true);
            if (TextButton(new Rect(x - 130f, y + 32f, 260f, 44f), "REDEPLOY  ·  [ENTER]"))
                Begin();
            if (TextButton(new Rect(x - 110f, y + 88f, 220f, 38f), "RETURN TO TITLE"))
                SetPhase(Phase.Title);
            return;
        }

        Fill(new Rect(0f, 0f, w, h), Tint(Panel, .72f));
        bool paused = phase == Phase.Pause;
        if (paused && pauseShowControls)
        {
            var card = new Rect(x - 350f, y - 228f, 700f, 456f);
            PanelCard(card, .84f, Volt, 20f);
            Type(new Rect(x - 260f, card.y + 18f, 520f, 42f), "CONTROLS GUIDE", 32, Ivory, true, TextAnchor.MiddleCenter);
            Type(new Rect(x - 260f, card.y + 56f, 520f, 18f), "MOVEMENT, STANCE & COMBAT INPUTS", 11, Steel, true, TextAnchor.MiddleCenter);
            DrawRibbon(new Rect(x - 220f, card.y + 82f, 440f, 1.5f), Tint(Volt, 0.55f));

            float colL = card.x + 24f;
            float colR = card.x + 360f;
            float colW = 316f;
            float rowY = card.y + 96f;
            float step = 48f;
            DrawControlRow(new Rect(colL, rowY + step * 0f, colW, 40f), "WASD", "MOVE & STRAFE", "Diagonal tactical run with upper-body lock");
            DrawControlRow(new Rect(colL, rowY + step * 1f, colW, 40f), "LMB", "FIRE WEAPON", "Fire HBR-30X Nocturne rifle");
            DrawControlRow(new Rect(colL, rowY + step * 2f, colW, 40f), "RMB", "PRECISION AIM", "Tighten reticle & shoulder zoom");
            DrawControlRow(new Rect(colL, rowY + step * 3f, colW, 40f), "SHIFT", "TACTICAL SPRINT", "Low-ready burst speed across lanes");
            DrawControlRow(new Rect(colL, rowY + step * 4f, colW, 40f), "HOLD C", "ONE-KNEE CROUCH", "Hold to kneel in cover; release to stand");
            DrawControlRow(new Rect(colL, rowY + step * 5f, colW, 40f), "SHIFT + C", "COMBAT SLIDE", "High-speed slide while keeping aim");

            DrawControlRow(new Rect(colR, rowY + step * 0f, colW, 40f), "ALT / F", "EVASIVE DASH", "Instant directional burst (2 charges)");
            DrawControlRow(new Rect(colR, rowY + step * 1f, colW, 40f), "SPACE", "KINETIC JUMP", "Full-leg vault & airborne stabilizer");
            DrawControlRow(new Rect(colR, rowY + step * 2f, colW, 40f), "R", "RELOAD", "Swap HBR-30X magazine");
            DrawControlRow(new Rect(colR, rowY + step * 3f, colW, 40f), "V", "FIRE MODE", "Toggle AUTO / SEMI fire selector");
            DrawControlRow(new Rect(colR, rowY + step * 4f, colW, 40f), "Q", "SWAP SHOULDER", "Switch camera between right / left");
            DrawControlRow(new Rect(colR, rowY + step * 5f, colW, 40f), "ESC", "PAUSE / BACK", "Open pause menu or exit controls");

            if (TextButton(new Rect(x - 135f, card.yMax - 58f, 270f, 40f), "‹  BACK TO PAUSE"))
                pauseShowControls = false;
            return;
        }

        if (paused)
        {
            var card = new Rect(x - 320f, y - 208f, 640f, 416f);
            PanelCard(card, .84f, Volt, 20f);
            Type(new Rect(x - 240f, card.y + 20f, 480f, 44f), "OPERATION PAUSED", 34, Ivory, true, TextAnchor.MiddleCenter);
            Type(new Rect(x - 240f, card.y + 62f, 480f, 18f), "VESPER // HARBOR NIGHT PATROL", 11, Steel, true, TextAnchor.MiddleCenter);
            Setting(x, y - 78f, "AIM SENSITIVITY", ref mouseScale, .45f, 1.8f);
            Setting(x, y - 34f, "MASTER AUDIO", ref masterVolume, 0f, 1f);
            AudioListener.volume = masterVolume;
            if (TextButton(new Rect(x - 140f, y + 24f, 280f, 40f), "CONTROLS GUIDE  ›"))
                pauseShowControls = true;
            if (TextButton(new Rect(x - 140f, y + 80f, 280f, 40f), "RESUME  ·  [ESC]")) SetPhase(Phase.Play);
            if (TextButton(new Rect(x - 230f, y + 138f, 220f, 38f), "RESTART"))
                Begin();
            if (TextButton(new Rect(x + 10f, y + 138f, 220f, 38f), "RETURN TO TITLE"))
                SetPhase(Phase.Title);
            return;
        }

        PanelCard(new Rect(x - 320f, y - 174f, 640f, 348f), .84f, Volt, 20f);
        Type(new Rect(x - 240f, y - 156f, 480f, 64f), "SECTOR CLEARED", 36, Ivory, true, TextAnchor.MiddleCenter);
        int seconds = Mathf.FloorToInt(roundTime);
        string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
        Type(new Rect(x - 268f, y - 75f, 536f, 36f),
            "ELIMINATED " + (opponentSpawns.Length - bots.Count) + "   ·   ACCURACY " + accuracy
            + "   ·   TIME " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"),
            15, Steel, false, TextAnchor.MiddleCenter);
        if (TextButton(new Rect(x - 130f, y - 25f, 260f, 43f), "REDEPLOY  ·  [ENTER]"))
            Begin();
        if (TextButton(new Rect(x - 110f, y + 29f, 220f, 37f), "RETURN TO TITLE"))
            SetPhase(Phase.Title);
    }

    void Setting(float x, float y, string text, ref float value, float min, float max)
    {
        Type(new Rect(x - 178f, y, 120f, 26f), text, 12, Steel, true);
        Rect bar = new Rect(x - 42f, y + 8f, 186f, 12f);
        value = GUI.HorizontalSlider(bar, value, min, max);
    }

    bool TextButton(Rect rect, string text, float fade = 1f)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        float rad = Mathf.Min(rect.height * 0.5f, 12f);
        FillRounded(rect, Tint(Panel, (hover ? 0.82f : 0.58f) * fade), rad);
        OutlineRounded(rect, Tint(hover ? Amber : Border, (hover ? 0.72f : 0.28f) * fade), rad, 1f);
        bool pressed = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        Type(rect, text, 16, Tint(hover ? Ivory : Amber, fade), true, TextAnchor.MiddleCenter);
        return pressed;
    }

    void Type(Rect rect, string text, int size, Color color, bool heading = false,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool shadow = false)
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

        if (shadow)
        {
            style.normal.textColor = Tint(Panel, .96f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, style);
        }
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }

    static void Meter(float x, float y, float width, float height, float progress, Color color)
    {
        float rad = height * 0.5f;
        FillRounded(new Rect(x, y, width, height), Tint(Panel, .78f), rad);
        float p = Mathf.Clamp01(progress);
        if (p > 0.001f)
            FillRounded(new Rect(x, y, Mathf.Max(height, width * p), height), color, rad);
    }

    static Color Tint(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    static void FillRounded(Rect rect, Color color, float radius = 10f)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color,
            Vector4.zero, new Vector4(radius, radius, radius, radius));
    }

    static void DrawRibbon(Rect rect, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (softRibbonTex == null)
        {
            const int w = 128;
            softRibbonTex = new Texture2D(w, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color[w];
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float a = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.72f);
                px[x] = new Color(1f, 1f, 1f, a);
            }
            softRibbonTex.SetPixels(px);
            softRibbonTex.Apply();
        }
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, softRibbonTex);
        GUI.color = old;
    }

    static void Fill(Rect rect, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
