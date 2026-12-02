using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThirdPersonGame
{
    [SerializeField] Font interfaceFont;
    [SerializeField] Font titleFont;
    [SerializeField] Font openingFont;
    [SerializeField] Texture2D profileArt;

    static readonly Color Panel = new Color32(10, 15, 25, 255);
    static readonly Color Border = new Color32(138, 168, 206, 255);
    static readonly Color Amber = new Color32(232, 180, 88, 255);
    static readonly Color Ivory = new Color32(242, 245, 250, 255);
    static readonly Color Steel = new Color32(158, 176, 200, 255);
    static readonly Color Crimson = new Color32(226, 70, 90, 255);
    static readonly Color OpeningInk = new Color32(245, 245, 245, 255);

    const string OpeningTitle = "Harbor Night Patrol";
    const float OpeningFontSize = 49f * .75f;

    readonly Dictionary<(int, bool, TextAnchor), GUIStyle> type = new Dictionary<(int, bool, TextAnchor), GUIStyle>();
    float titleOpened, titleElapsed, titleLastTick, openingExitAt = -1f, roundRevealedAt;
    float roundTime, hitNoticeUntil, shownHealth = 1f;
    int firedRounds, landedRounds;
    float mouseScale = 1f;
    float masterVolume = 1f;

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
        float lower = h - 108f;

        // 1) Top-Left Mission Card: WAVE badge + Mission + Target Diamonds
        var mission = new Rect(24f, 20f, 254f, 60f);
        PanelCard(mission, .84f, Amber);
        Pill(new Rect(mission.x + 12f, mission.y + 8f, 62f, 18f), "WAVE 01", Amber, Panel);
        Type(new Rect(mission.x + 82f, mission.y + 7f, 162f, 20f), "HARBOR NIGHT PATROL", 12, Ivory, true);
        Type(new Rect(mission.x + 12f, mission.y + 34f, 128f, 18f),
            "TARGET  " + bots.Count + " / " + opponentSpawns.Length, 11, Steel);
        for (int i = 0; i < opponentSpawns.Length; i++)
            Diamond(new Vector2(mission.xMax - 18f - i * 16f, mission.y + 42f), 4.8f,
                i < bots.Count ? Crimson : Tint(Steel, .24f));

        if (comboCount >= 2)
        {
            var comboRect = new Rect(24f, 86f, 132f, 28f);
            PanelCard(comboRect, .82f, Amber);
            Type(comboRect, "×" + comboCount + " COMBO", 14, Amber, true, TextAnchor.MiddleCenter, true);
        }

        // 2) Top-Center Active Target Health Bar (most recently damaged automaton)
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
            PanelCard(barRect, .82f, Crimson);
            Type(new Rect(barRect.x + 10f, barRect.y + 4f, 210f, 16f), "KITE-04 PATROL AUTOMAT", 11, Ivory, true);
            Type(new Rect(barRect.xMax - 95f, barRect.y + 4f, 85f, 16f),
                activeTarget.Fighter.Health + " / " + activeTarget.Fighter.MaxHealth, 11, Steel, false, TextAnchor.MiddleRight);
            Meter(barRect.x + 10f, barRect.y + 23f, barRect.width - 20f, 5f,
                activeTarget.Fighter.Health / (float)activeTarget.Fighter.MaxHealth, Crimson);
        }

        // 3) Top-Right Zone Pill & Slim Rounded Quick-Hint Card
        var zoneRect = new Rect(w - 208f, 20f, 184f, 28f);
        FillRounded(zoneRect, Tint(Panel, .62f), 14f);
        OutlineRounded(zoneRect, Tint(Border, .26f), 14f, 1f);
        FillRounded(new Rect(zoneRect.x + 12f, zoneRect.y + 11f, 6f, 6f), Tint(Amber, .92f), 3f);
        Type(new Rect(zoneRect.x + 24f, zoneRect.y + 2f, 148f, 24f), "PIER 04 AVENUE", 11, Ivory, true, TextAnchor.MiddleRight);

        var keysPanel = new Rect(w - 208f, 54f, 184f, 94f);
        PanelCard(keysPanel, .56f, Border, 12f);
        float kx = keysPanel.x + 10f;
        float ky = keysPanel.y + 7f;
        float kw = keysPanel.width - 20f;
        KeyBind(new Rect(kx, ky, kw, 15f), "C", IsSliding ? "SLIDING" : crouched ? "CROUCH" : "CROUCH / SLIDE", IsSliding || crouched);
        KeyBind(new Rect(kx, ky + 16f, kw, 15f), "ALT", "DASH", dashLeft > 0f || dashCharges >= 1f, dashCharges < 1f ? 0.55f : 1f);
        KeyBind(new Rect(kx, ky + 32f, kw, 15f), "RMB", "PRECISION AIM", aim);
        KeyBind(new Rect(kx, ky + 48f, kw, 15f), "R", player.Reloading ? "RELOADING" : "RELOAD", player.Reloading);
        KeyBind(new Rect(kx, ky + 64f, kw, 15f), "ESC", "CONTROLS & PAUSE", false, 0.85f);

        // 4) Bottom-Left Operator Status Card (Vesper portrait + HP + Dash/Slide Readiness)
        var status = new Rect(24f, lower, 306f, 84f);
        PanelCard(status, .66f, Amber, 14f);
        if (profileArt != null && Event.current.type == EventType.Repaint)
        {
            var pRect = new Rect(status.x + 12f, status.y + 9f, 66f, 66f);
            GUI.DrawTexture(pRect, profileArt, ScaleMode.ScaleAndCrop, true, 0f, Color.white, Vector4.zero, new Vector4(10f, 10f, 10f, 10f));
            OutlineRounded(pRect, Tint(Ivory, 0.24f), 10f, 1f);
        }
        Type(new Rect(status.x + 88f, status.y + 8f, 134f, 18f), "VESPER // UNIT-04", 12, Ivory, true);
        Type(new Rect(status.xMax - 82f, status.y + 6f, 70f, 22f),
            player.Health.ToString("000"), 19, player.Health <= 28 ? Crimson : Ivory, true, TextAnchor.MiddleRight);
        float fraction = player.Health / (float)player.MaxHealth;
        Meter(status.x + 88f, status.y + 32f, 206f, 6f, shownHealth, Tint(Crimson, .65f));
        FillRounded(new Rect(status.x + 88f, status.y + 32f, Mathf.Max(6f * Mathf.Clamp01(fraction), 206f * fraction), 6f),
            fraction <= .28f ? Crimson : Amber, 3f);

        // Dash Charges + Slide Indicator
        Type(new Rect(status.x + 88f, status.y + 46f, 68f, 16f), "DASH [ALT]", 10, Steel);
        for (int i = 0; i < MaxDashCharges; i++)
        {
            float chargeFill = Mathf.Clamp01(dashCharges - i);
            Meter(status.x + 88f + i * 54f, status.y + 65f, 48f, 5f, chargeFill,
                chargeFill >= 1f ? Ivory : Tint(Amber, 0.55f));
        }

        string slideLabel = IsSliding ? "SLIDING" : SlideReady ? "SLIDE [C] READY" : "SLIDE [C] COOL";
        Color slideCol = IsSliding ? Amber : SlideReady ? Ivory : Steel;
        Pill(new Rect(status.x + 202f, status.y + 52f, 92f, 19f), slideLabel, Tint(Panel, 0.72f), slideCol);

        // 5) Bottom-Right Weapon Card (HBR-30X NOCTURNE + Ammo + Reload)
        var weapon = new Rect(w - 252f, lower, 228f, 84f);
        PanelCard(weapon, .66f, Border, 14f);
        Type(new Rect(weapon.x + 14f, weapon.y + 8f, 138f, 18f), "HBR-30X NOCTURNE", 11, Amber, true);
        Pill(new Rect(weapon.xMax - 70f, weapon.y + 8f, 58f, 17f), automatic ? "[V] AUTO" : "[V] SEMI", Tint(Panel, 0.72f), Ivory);
        Type(new Rect(weapon.x + 14f, weapon.y + 30f, 76f, 42f), player.Ammo.ToString("00"),
            34, player.Ammo <= 5 ? Crimson : Ivory, true);
        Type(new Rect(weapon.x + 78f, weapon.y + 40f, 68f, 24f), "/ " + player.Reserve, 14, Steel);
        Type(new Rect(weapon.xMax - 82f, weapon.y + 45f, 70f, 20f), player.Reloading ? "RELOADING" : "[R] RELOAD", 10,
            player.Reloading ? Amber : Steel, true, TextAnchor.MiddleRight);
        if (player.Reloading)
            Meter(weapon.x + 14f, weapon.y + 74f, weapon.width - 28f, 4f, player.ReloadProgress, Amber);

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

    void KeyBind(Rect rect, string key, string action, bool active, float alpha = 1f)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color keyBg = active ? Tint(Amber, 0.90f) : Tint(Ivory, 0.08f * alpha);
        Color keyText = active ? Panel : Tint(Ivory, 0.92f * alpha);
        var badge = new Rect(rect.x, rect.y + 1f, 36f, rect.height - 2f);
        FillRounded(badge, keyBg, 6f);
        if (!active) OutlineRounded(badge, Tint(Border, 0.28f * alpha), 6f, 1f);
        Type(badge, key, 8, keyText, true, TextAnchor.MiddleCenter);
        Type(new Rect(rect.x + 42f, rect.y, rect.width - 42f, rect.height), action, 9,
            Tint(active ? Amber : Steel, 0.94f * alpha), active);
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
        PanelCard(new Rect(x - 320f, y - 175f, 640f, paused ? 388f : 348f), .82f, Amber, 18f);
        string title = paused ? "OPERATION PAUSED" : "SECTOR CLEARED";
        Type(new Rect(x - 240f, y - 156f, 480f, 64f), title, 36, Ivory, true, TextAnchor.MiddleCenter);
        if (paused)
        {
            Setting(x, y - 54f, "AIM SENSITIVITY", ref mouseScale, .45f, 1.8f);
            Setting(x, y - 14f, "MASTER AUDIO", ref masterVolume, 0f, 1f);
            AudioListener.volume = masterVolume;
            Type(new Rect(x - 305f, y + 32f, 610f, 28f),
                "[WASD] Move  ·  [SHIFT] Sprint  ·  [C] Slide / Crouch  ·  [ALT/F] Dash  ·  [RMB] Aim  ·  [R] Reload  ·  [Q] Shoulder",
                12, Steel, false, TextAnchor.MiddleCenter);
            if (TextButton(new Rect(x - 130f, y + 92f, 260f, 37f), "RESUME  ·  [ESC]")) SetPhase(Phase.Play);
        }
        else
        {
            int seconds = Mathf.FloorToInt(roundTime);
            string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
            Type(new Rect(x - 268f, y - 75f, 536f, 36f),
                "ELIMINATED " + (opponentSpawns.Length - bots.Count) + "   ·   ACCURACY " + accuracy
                + "   ·   TIME " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"),
                15, Steel, false, TextAnchor.MiddleCenter);
            if (TextButton(new Rect(x - 130f, y - 25f, 260f, 43f), "REDEPLOY  ·  [ENTER]"))
                Begin();
        }

        if (paused && TextButton(new Rect(x - 230f, y + 150f, 220f, 37f), "RESTART"))
            Begin();
        if (TextButton(new Rect(paused ? x + 10f : x - 110f, paused ? y + 150f : y + 29f, 220f, 37f), "RETURN TO TITLE"))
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
