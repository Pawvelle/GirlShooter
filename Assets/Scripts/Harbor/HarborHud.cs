using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThirdPersonGame
{
    [SerializeField] Font interfaceFont;
    [SerializeField] Font titleFont;
    [SerializeField] Font openingFont;
    [SerializeField] Texture2D profileArt;

    static readonly Color Night = new Color(.074f, .087f, .139f);
    static readonly Color Lavender = new Color(.80f, .78f, .98f);
    static readonly Color Ivory = new Color(.99f, .979f, .953f);
    static readonly Color Mist = new Color(.75f, .79f, .86f);
    static readonly Color Rose = new Color(1f, .58f, .61f);

    readonly Dictionary<(int, bool, TextAnchor), GUIStyle> type = new Dictionary<(int, bool, TextAnchor), GUIStyle>();
    float titleOpened, openingExitAt = -1f, roundRevealedAt;
    float roundTime, hitNoticeUntil, shownHealth = 1f;
    int firedRounds, landedRounds;
    float mouseScale = 1f;
    float masterVolume = 1f;
    static readonly Color OpeningInk = new Color32(245, 245, 245, 255);
    const string OpeningTitle = "Harbor Night Patrol";
    const float OpeningFontSize = 49f * .75f;
    GUIStyle openingStyle;
    GUIContent[] openingGlyphs;
    readonly float[] openingGlyphOffsets = new float[OpeningTitle.Length];
    float openingOpticalCenter;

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
        if (phase == Phase.Title) DrawTitle(w, h, Mathf.Min(Screen.height / 800f, Screen.width / 850f));
        else if (phase == Phase.Play)
        {
            DrawCombat(w, h);
            float dissolve = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((Time.unscaledTime - roundRevealedAt) * 2.25f));
            if (dissolve > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, dissolve));
        }
        else DrawMenu(w, h);
        GUI.matrix = matrix;
    }

    void DrawTitle(float w, float h, float scale)
    {
        var screen = new Rect(0f, 0f, w, h);
        Fill(screen, Color.black);
        float elapsed = Time.unscaledTime - titleOpened;
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - .15f) / 1.07f));
        if (openingExitAt >= 0f)
            fade *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - openingExitAt) / .35f));

        if (Event.current.type == EventType.Repaint)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            DrawOpeningTitle(Screen.width, Screen.height, Mathf.Max(1, Mathf.RoundToInt(OpeningFontSize * scale)), fade);
            GUI.matrix = matrix;
        }
        if (elapsed > 2.8f && openingExitAt < 0f)
        {
            float invite = Mathf.Clamp01((elapsed - 2.8f) * 1.65f);
            Type(new Rect(w * .5f - 200f, h * .88f, 400f, 26f), "Press Enter", 14,
                Tint(Ivory, .52f * invite), true, TextAnchor.MiddleCenter);
        }
        if (GUI.Button(screen, GUIContent.none, GUIStyle.none)) RequestStart();
    }

    void DrawOpeningTitle(float width, float height, int size, float fade)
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
                    pen += openingStyle.CalcSize(pair).x - openingStyle.CalcSize(previous).x - advance;
                }

                openingGlyphOffsets[i] = pen;
                if (OpeningTitle[i] != ' ' && openingFont.GetCharacterInfo(OpeningTitle[i], out var glyph, size))
                {
                    left = Mathf.Min(left, pen + glyph.minX);
                    right = Mathf.Max(right, pen + glyph.maxX);
                }
                pen += advance + size * .01f;
            }
            openingOpticalCenter = float.IsInfinity(left) ? pen * .5f : (left + right) * .5f;
        }

        openingStyle.normal.textColor = Tint(OpeningInk, fade);
        float x = width * .5f - openingOpticalCenter;
        float lineHeight = size * 2f;
        float y = (height - lineHeight) * .5f - size * .155f;
        for (int i = 0; i < openingGlyphs.Length; i++)
            GUI.Label(new Rect(x + openingGlyphOffsets[i], y, size * 2f, lineHeight), openingGlyphs[i], openingStyle);
    }

    void RequestStart()
    {
        if (openingExitAt < 0f) openingExitAt = Time.unscaledTime;
    }

    void DrawCombat(float w, float h)
    {
        float x = w * .5f, y = h * .5f;
        float lower = h - 102f;
        var mission = new Rect(29f, 26f, 212f, 52f);
        Card(mission, .76f);
        Type(new Rect(mission.x + 14f, mission.y + 3f, 110f, 24f), "港区演练", 16, Ivory);
        Type(new Rect(mission.x + 14f, mission.y + 25f, 120f, 21f), "剩余对手", 13, Mist);
        for (int i = 0; i < opponentSpawns.Length; i++)
            Diamond(new Vector2(mission.xMax - 19f - i * 16f, mission.y + 35f), 5f,
                i < bots.Count ? Lavender : Tint(Mist, .22f));

        var status = new Rect(29f, lower, 252f, 72f);
        Card(status, .86f);
        if (profileArt != null && Event.current.type == EventType.Repaint)
        {
            GUI.DrawTexture(new Rect(38f, lower + 7f, 60f, 58f), profileArt, ScaleMode.ScaleAndCrop);
        }
        Type(new Rect(109f, lower + 9f, 84f, 25f), "夜巡员", 16, Ivory);
        Type(new Rect(181f, lower + 10f, 85f, 24f), player.Health + " / " + player.MaxHealth,
            14, Mist, false, TextAnchor.MiddleRight);
        float fraction = player.Health / (float)player.MaxHealth;
        Meter(109f, lower + 45f, 156f, 5f, shownHealth, Tint(Rose, .58f));
        Fill(new Rect(109f, lower + 45f, 156f * fraction, 5f), fraction <= .28f ? Rose : Lavender);

        var weapon = new Rect(w - 242f, lower, 213f, 72f);
        Card(weapon, .86f);
        Type(new Rect(weapon.x + 14f, lower + 5f, 85f, 22f), "HBR-30", 15, Lavender, true);
        Type(new Rect(weapon.x + 103f, lower + 5f, 96f, 22f), automatic ? "全自动" : "单发",
            13, Mist, false, TextAnchor.MiddleRight);
        Type(new Rect(weapon.x + 14f, lower + 25f, 71f, 39f), player.Ammo.ToString("00"),
            32, player.Ammo <= 4 ? Rose : Ivory, true);
        Type(new Rect(weapon.x + 73f, lower + 32f, 67f, 27f), "/ " + player.Reserve, 16, Mist);
        Type(new Rect(weapon.xMax - 73f, lower + 37f, 59f, 24f), player.Reloading ? "换弹中" : "R  换弹", 12,
            player.Reloading ? Lavender : Mist, false, TextAnchor.MiddleRight);
        if (player.Reloading)
            Meter(weapon.x + 14f, lower + 64f, weapon.width - 28f, 2f, player.ReloadProgress, Lavender);

        DrawReticle(x, y);
        if (hitNoticeUntil > Time.time)
        {
            string notice = lastKnockdown ? "击倒" : lastHeadshot ? "要害命中" : "命中";
            float fade = Mathf.Clamp01((hitNoticeUntil - Time.time) * 6f);
            Type(new Rect(x - 95f, y + 23f, 190f, 24f), notice, 14,
                Tint(lastHeadshot || lastKnockdown ? Lavender : Ivory, fade), false, TextAnchor.MiddleCenter, true);
        }
        else if (muzzleBlocked && aim)
            Type(new Rect(x - 95f, y + 23f, 190f, 24f), "枪口受阻", 13, Rose, false, TextAnchor.MiddleCenter, true);
        if (roundTime < 6f && w > 780f)
            Type(new Rect(x - 185f, h - 62f, 370f, 30f), "右键  瞄准    ·    Q  换肩",
                14, Tint(Mist, Mathf.Clamp01(6f - roundTime)), false, TextAnchor.MiddleCenter, true);

        if (damageFlash > 0f)
        {
            Vector3 direction = view.transform.InverseTransformDirection(damageFrom - player.transform.position);
            var pivot = new Vector2(x, y);
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, pivot);
            Color threat = Tint(Rose, Mathf.Min(.92f, damageFlash * 2.4f));
            Fill(new Rect(x - 9f, y - 68f, 18f, 2f), threat);
            Fill(new Rect(x - 1f, y - 72f, 2f, 5f), threat);
            GUI.matrix = matrix;
        }
    }

    static void Card(Rect rect, float alpha)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            Tint(Night, alpha), 0f, 12f);
        Fill(new Rect(rect.x + 14f, rect.y, rect.width - 28f, 1f), Tint(Lavender, .46f));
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
        if (!sprint)
        {
            float gap = 4.8f + Cone * 2.6f;
            Color color = Tint(muzzleBlocked ? Rose : Ivory, .84f);
            Fill(new Rect(x - .6f, y - .6f, 1.2f, 1.2f), color);
            float length = aim ? 3.4f : 5.4f;
            Fill(new Rect(x - gap - length, y - .55f, length, 1.1f), color);
            Fill(new Rect(x + gap, y - .55f, length, 1.1f), color);
            if (!aim)
            {
                Fill(new Rect(x - .55f, y - gap - length, 1.1f, length), color);
                Fill(new Rect(x - .55f, y + gap, 1.1f, length), color);
            }
        }
        if (hitFlash <= 0f) return;

        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, new Vector2(x, y));
        Color mark = Tint(lastHeadshot || lastKnockdown ? Rose : Ivory, Mathf.Clamp01(hitFlash * 9f));
        Fill(new Rect(x - 14f, y - .8f, 6f, 1.6f), mark);
        Fill(new Rect(x + 8f, y - .8f, 6f, 1.6f), mark);
        Fill(new Rect(x - .8f, y - 14f, 1.6f, 6f), mark);
        Fill(new Rect(x - .8f, y + 8f, 1.6f, 6f), mark);
        GUI.matrix = matrix;
    }

    void DrawMenu(float w, float h)
    {
        Fill(new Rect(0f, 0f, w, h), Tint(Night, .78f));
        float x = w * .5f, y = h * .5f;
        bool paused = phase == Phase.Pause;
        Card(new Rect(x - 312f, y - 169f, 624f, paused ? 382f : 348f), .42f);
        string title = paused ? "已暂停" : phase == Phase.Win ? "练习完成" : "再试一次";
        Type(new Rect(x - 220f, y - 160f, 440f, 74f), title, 45, Ivory, true, TextAnchor.MiddleCenter);
        if (paused)
        {
            Setting(x, y - 50f, "灵敏度", ref mouseScale, .45f, 1.8f);
            Setting(x, y - 10f, "音量", ref masterVolume, 0f, 1f);
            AudioListener.volume = masterVolume;
            Type(new Rect(x - 305f, y + 34f, 610f, 28f),
                "WASD 移动   ·   右键 瞄准   ·   左键 射击   ·   R 换弹   ·   Q 换肩", 15, Mist,
                false, TextAnchor.MiddleCenter);
            if (TextButton(new Rect(x - 130f, y + 96f, 260f, 37f), "继续  ·  Esc")) SetPhase(Phase.Play);
        }
        else
        {
            int seconds = Mathf.FloorToInt(roundTime);
            string accuracy = firedRounds > 0 ? Mathf.RoundToInt(100f * landedRounds / firedRounds) + "%" : "—";
            Type(new Rect(x - 268f, y - 75f, 536f, 36f),
                "击倒 " + (opponentSpawns.Length - bots.Count) + "   ·   命中率 " + accuracy
                + "   ·   用时 " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"),
                17, Mist, false, TextAnchor.MiddleCenter);
            if (TextButton(new Rect(x - 130f, y - 25f, 260f, 43f), "重新开始  ·  Enter"))
                Begin();
        }

        if (paused && TextButton(new Rect(x - 230f, y + 153f, 220f, 37f), "重新开始"))
            Begin();
        if (TextButton(new Rect(paused ? x + 10f : x - 110f, paused ? y + 153f : y + 29f, 220f, 37f), "返回标题"))
            SetPhase(Phase.Title);
    }

    void Setting(float x, float y, string text, ref float value, float min, float max)
    {
        Type(new Rect(x - 143f, y, 83f, 26f), text, 15, Mist);
        Rect bar = new Rect(x - 47f, y + 8f, 186f, 12f);
        value = GUI.HorizontalSlider(bar, value, min, max);
    }

    bool TextButton(Rect rect, string text, float fade = 1f)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        bool pressed = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        Type(rect, text, 21, Tint(hover ? Ivory : Lavender, fade), false, TextAnchor.MiddleCenter);
        if (hover) Fill(new Rect(rect.center.x - 19f, rect.yMax - 3f, 38f, 1.4f), Lavender);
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
            style.normal.textColor = Tint(Night, .96f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, style);
        }
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }

    static void Meter(float x, float y, float width, float height, float progress, Color color)
    {
        Fill(new Rect(x, y, width, height), Tint(Night, .75f));
        Fill(new Rect(x, y, width * Mathf.Clamp01(progress), height), color);
    }

    static Color Tint(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    static void Fill(Rect rect, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
