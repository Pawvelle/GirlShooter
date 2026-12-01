using UnityEngine;

static class Art
{
    public static Sprite RicoIdle;
    public static Sprite RicoWalk;
    public static Sprite Drone;
    public static Sprite Raider;
    public static Sprite Medkit;
    public static Sprite Bullet;
    public static Sprite EnemyBullet;
    public static Sprite Flash;
    public static Sprite Shadow;
    public static Sprite Spark;

    public static void Build()
    {
        if (RicoIdle != null) return;
        RicoIdle = Make(RicoIdleRows, 18f, new Vector2(0.5f, 0f));
        RicoWalk = Make(RicoWalkRows, 18f, new Vector2(0.5f, 0f));
        Drone = Make(DroneRows, 14f, new Vector2(0.5f, 0.5f));
        Raider = Make(RaiderRows, 16f, new Vector2(0.5f, 0f));
        Medkit = Make(MedRows, 16f, new Vector2(0.5f, 0.5f));
        Bullet = Ellipse(10, 4, new Color32(255, 214, 80, 255), 16f);
        EnemyBullet = Ellipse(7, 7, new Color32(226, 52, 64, 255), 16f);
        Flash = Make(FlashRows, 12f, new Vector2(0.5f, 0.5f));
        Shadow = Ellipse(20, 8, new Color32(0, 0, 0, 110), 16f);
        Spark = Ellipse(4, 4, new Color32(255, 255, 255, 255), 16f);
    }

    static readonly string[] RicoIdleRows =
    {
        "............XXXXXXXXX.................",
        "..........XXXKKKKKKKXXX...............",
        ".........XXKKKHHHHHHKKXX..............",
        "........XXKKKHHHHHHHHKKXX.............",
        ".......XXKKKHHHSSSSHHKKKXX............",
        ".......XKKKKSSSSSSSSSKKKKX............",
        ".......XKKKSSSSEEeSSSSKKKX............",
        ".......XKKKSSsSSSSSSSKKKXX............",
        ".......XXKKSSSBSSSSSKKXXX.............",
        ".......XXKKKSSSSSSSKKXX...............",
        "......XXKKKKKSSSSSKKKX................",
        ".....XXKKKKKKKKKKKKKKX................",
        "....XXKKKKKKKKKKKKKKXX................",
        "...XXKKKKKXXKKKKKKKXX.................",
        "...XKKKKXXXXKKKKKKXXXX................",
        "...XXXXXXXXJJJJJJJJJJXX...............",
        "........XXJJJJWWWWJJJJXX..............",
        ".......XXJJJJJWWWWJJJJJXX.............",
        "......XXJJJjjjWWWWJJJJJJXX............",
        "......XJJJjjjjWWWWJJJJJJJXXXX.........",
        ".....XXJJjjjjjJJJJJJJJJJJXXSXXXXXXXXXX",
        ".....XJJjjjjjJJJJJJJJJJJXXSSGGGGGGGGGX",
        ".....XJJjjjjJJJJJJJJJJJXXXSGGGGGGGGGGX",
        ".....XXJJJJJJJJJJJJJJXXXXSXGgggggXXXXX",
        "......XJJJJJJJJJJJJXXX..XXSXGgggXX....",
        "......XXJJJJJJJJJJXX.....XXXgggXX.....",
        "......XXPPPPPPPPPXX........XXXXX......",
        "......XPPPPPPPPPPPX...................",
        "......XPPPPPPPPPPPX...................",
        ".....XXPPPPXXXPPPPX...................",
        ".....XPPPPXX.XPPPPX...................",
        "....XXPPPXX..XPPPPX...................",
        "....XDDDDX...XDDDDX...................",
        "...XXDDDDX..XXDDDDX...................",
        "..XXDDDDDX.XXDDDDDX...................",
        "..XDDDDDDX.XDDDDDDX...................",
        "..XXXXXXXX.XXXXXXXX...................",
    };

    static readonly string[] RicoWalkRows =
    {
        "............XXXXXXXXX.................",
        "..........XXXKKKKKKKXXX...............",
        ".........XXKKKHHHHHHKKXX..............",
        "........XXKKKHHHHHHHHKKXX.............",
        ".......XXKKKHHHSSSSHHKKKXX............",
        ".......XKKKKSSSSSSSSSKKKKX............",
        ".......XKKKSSSSEEeSSSSKKKX............",
        ".......XKKKSSsSSSSSSSKKKXX............",
        ".......XXKKSSSBSSSSSKKXXX.............",
        ".......XXKKKSSSSSSSKKXX...............",
        "......XXKKKKKSSSSSKKKX................",
        ".....XXKKKKKKKKKKKKKKX................",
        "....XXKKKKKKKKKKKKKKXX................",
        "...XXKKKKKXXKKKKKKKXX.................",
        "...XKKKKXXXXKKKKKKXXXX................",
        "...XXXXXXXXJJJJJJJJJJXX...............",
        "........XXJJJJWWWWJJJJXX..............",
        ".......XXJJJJJWWWWJJJJJXX.............",
        "......XXJJJjjjWWWWJJJJJJXX............",
        "......XJJJjjjjWWWWJJJJJJJXXXX.........",
        ".....XXJJjjjjjJJJJJJJJJJJXXSXXXXXXXXXX",
        ".....XJJjjjjjJJJJJJJJJJJXXSSGGGGGGGGGX",
        ".....XJJjjjjJJJJJJJJJJJXXXSGGGGGGGGGGX",
        ".....XXJJJJJJJJJJJJJJXXXXSXGgggggXXXXX",
        "......XJJJJJJJJJJJJXXX..XXSXGgggXX....",
        "......XXJJJJJJJJJJXX.....XXXgggXX.....",
        "......XXPPPPPPPPPPXX.......XXXXX......",
        ".....XXPPPPPPPPPPPPX..................",
        "....XXPPPPPPPPPPPPPX..................",
        "...XXPPPPXXXXXXPPPXX..................",
        "...XPPPPXX....XPPPX...................",
        "..XXPPPXX....XXPPPX...................",
        "..XDDDDX....XXDDDDX...................",
        ".XXDDDDX...XXDDDDDX...................",
        "XXDDDDDX..XXDDDDDDX...................",
        "XDDDDDDX..XDDDDDDDX...................",
        "XXXXXXXX..XXXXXXXXX...................",
    };

    static readonly string[] DroneRows =
    {
        "........XXXXXXXXXXXX........",
        "......XXXmmMMMMMMmmXXX......",
        ".....XXMMMMMMMMMMMMMMXXX....",
        "....XXMMMmmmmmmmmmmMMMMX....",
        "....XMMMMLLLLLLLLLLMMMMX....",
        "....XMMMLLeeeeeeeLLMMMMX....",
        "....XMMMMLLLLLLLLLLMMMMX....",
        "....XXMMMmmmmmmmmmmMMMMX....",
        ".....XXXMMmmXXXXmmMMXXXX....",
        ".....XXgggMXX..XXMgggXX.....",
        ".....XgggggX....XgggggX.....",
        ".....XXgggXX....XXgggXX.....",
        "......XXMMX......XMMXX......",
        ".......XXXX......XXXX.......",
    };

    static readonly string[] RaiderRows =
    {
        "..........XXXXXXXX..........",
        ".........XXAAAAAAXX.........",
        "........XXAAAAAAAAXX........",
        ".......XXAAAVVVVAAAXX.......",
        ".......XAAAVaaaaVAAAX.......",
        ".......XAAAVVVVVAAAAX.......",
        ".......XXAAAAAAAAAAXX.......",
        "......XXAAAAAAAAAAAAXX......",
        ".....XXAAAAaaaaaAAAAAXX.....",
        ".....XAAAAAaaaaaAAAAAAX.....",
        "....XXAAAaaAAAAAaaAAAAXXX...",
        "...XXAAAaaAAAAAAAaaAAXGGXXXX",
        "...XAAAaaAAAAAAAAAaAXGGGGGGX",
        "...XAAaaAAAAAAAAAAAXXGGGGGGX",
        "...XXAAAAAAAAAAAAAXXXXGgggXX",
        "....XXAAAAAAAAAAAXX..XXggXX.",
        ".....XXPPPPPPPPPPXX...XXXX..",
        ".....XPPPPPPPPPPPPX.........",
        "....XXPPPPXXXXPPPPX.........",
        "....XPPPPXX..XPPPPX.........",
        "...XXDDDXX...XDDDDXX........",
        "...XDDDDX....XDDDDDX........",
        "...XXXXXX....XXXXXXX........",
    };

    static readonly string[] MedRows =
    {
        "..XXXXXXXX..",
        ".XXCCCCCCXX.",
        ".XCCCCCCCCX.",
        ".XCCccccCCX.",
        "XXCCccccCCXX",
        "XCCCCCCCCCCX",
        "XCCCCCCCCCCX",
        "XXCCccccCCXX",
        ".XCCccccCCX.",
        ".XCCCCCCCCX.",
        ".XXCCCCCCXX.",
        "..XXXXXXXX..",
    };

    static readonly string[] BulletRows =
    {
        ".YY.",
        "YYYY",
        ".YY.",
    };

    static readonly string[] EnemyBulletRows =
    {
        ".VV.",
        "VVVV",
        ".VV.",
    };

    static readonly string[] FlashRows =
    {
        "..Y..",
        ".YOY.",
        "YYOYY",
        ".YOY.",
        "..Y..",
    };

    static Sprite Make(string[] rows, float ppu, Vector2 pivot)
    {
        int h = rows.Length;
        int w = 0;
        for (int i = 0; i < h; i++)
            if (rows[i].Length > w) w = rows[i].Length;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            string row = rows[y];
            int ty = h - 1 - y;
            for (int x = 0; x < w; x++)
            {
                char c = x < row.Length ? row[x] : '.';
                px[ty * w + x] = Ink(c);
            }
        }
        return FromPixels(px, w, h, ppu, pivot);
    }

    static Sprite Ellipse(int w, int h, Color32 color, float ppu)
    {
        var px = new Color32[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = cx == 0f ? 0f : (x - cx) / cx;
                float ny = cy == 0f ? 0f : (y - cy) / cy;
                if (nx * nx + ny * ny <= 1f) px[y * w + x] = color;
            }
        }
        return FromPixels(px, w, h, ppu, new Vector2(0.5f, 0.5f));
    }

    static Sprite FromPixels(Color32[] px, int w, int h, float ppu, Vector2 pivot)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    static Color32 Ink(char c)
    {
        switch (c)
        {
            case 'K': return new Color32(36, 22, 52, 255);
            case 'H': return new Color32(104, 72, 138, 255);
            case 'S': return new Color32(255, 220, 198, 255);
            case 's': return new Color32(232, 176, 154, 255);
            case 'E': return new Color32(28, 70, 150, 255);
            case 'e': return new Color32(255, 255, 255, 255);
            case 'B': return new Color32(230, 130, 140, 255);
            case 'R': return new Color32(208, 48, 84, 255);
            case 'J': return new Color32(30, 46, 96, 255);
            case 'j': return new Color32(62, 92, 158, 255);
            case 'W': return new Color32(244, 247, 252, 255);
            case 'P': return new Color32(32, 36, 52, 255);
            case 'D': return new Color32(16, 16, 22, 255);
            case 'G': return new Color32(186, 192, 200, 255);
            case 'g': return new Color32(54, 58, 66, 255);
            case 'M': return new Color32(48, 92, 104, 255);
            case 'm': return new Color32(24, 52, 60, 255);
            case 'L': return new Color32(150, 230, 255, 255);
            case 'A': return new Color32(58, 64, 74, 255);
            case 'a': return new Color32(128, 136, 146, 255);
            case 'V': return new Color32(180, 36, 48, 255);
            case 'Y': return new Color32(255, 214, 80, 255);
            case 'O': return new Color32(255, 140, 48, 255);
            case 'C': return new Color32(72, 190, 116, 255);
            case 'c': return new Color32(236, 250, 240, 255);
            case 'X': return new Color32(14, 10, 22, 255);
            default: return new Color32(0, 0, 0, 0);
        }
    }
}
