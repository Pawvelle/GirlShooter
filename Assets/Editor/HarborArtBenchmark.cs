using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static class HarborArtBenchmark
{
    const string OutputKey = "Harbor.ArtBenchmark.Output";
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly List<double> intervals = new List<double>();
    static ProfilerRecorder draws, triangles;
    static readonly List<long> drawSamples = new List<long>();
    static readonly List<long> triangleSamples = new List<long>();
    static readonly List<double> renderSamples = new List<double>();
    static int smokeFrame;
    static HarborFighter player;
    static CharacterController controller;
    static Vector3 moveStart;
    static int startingAmmo;
    static int firstFrame, lastFrame;
    static bool captured;
    static double previousFrame;
    static ThirdPersonGame game;
    static Camera camera;

    // Run in a graphics-enabled editor. The update callback runs after the play-mode domain reload.
    public static void Run()
    {
        var path = Environment.GetEnvironmentVariable("HARBOR_BENCHMARK_DIR");
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException("Set HARBOR_BENCHMARK_DIR to an output directory.");
        Directory.CreateDirectory(path);
        SessionState.SetString(OutputKey, Path.GetFullPath(path));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Install()
    {
        if (!string.IsNullOrEmpty(SessionState.GetString(OutputKey, "")))
            EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        try
        {
            if (game == null)
            {
                game = Object.FindAnyObjectByType<ThirdPersonGame>();
                if (game == null) return;
                camera = Camera.main ?? GameObject.Find("Main Camera").GetComponent<Camera>();
                typeof(ThirdPersonGame).GetMethod("Begin", PrivateInstance).Invoke(game, null);
                Application.runInBackground = true;
                EditorApplication.isPaused = false;
                Debug.Log("Harbor benchmark entered the live round.");
                firstFrame = Time.frameCount;
                lastFrame = firstFrame;
                previousFrame = EditorApplication.timeSinceStartup;
                draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                return;
            }
            int frame = Time.frameCount;
            if (frame == lastFrame) return;
            double now = EditorApplication.timeSinceStartup;
            int age = frame - firstFrame;
            if (age > 12 && smokeFrame == 0)
            {
                intervals.Add((now - previousFrame) * 1000.0 / (frame - lastFrame));
                if (draws.Valid && draws.LastValue > 0) drawSamples.Add(draws.LastValue);
                if (triangles.Valid && triangles.LastValue > 0) triangleSamples.Add(triangles.LastValue);
            }
            lastFrame = frame;
            previousFrame = now;
            if (!captured)
            {
                if (age < 2) return;
                captured = true;
                CaptureViews();
                MeasureRender();
                return;
            }
            if (age < 70) return;
            if (smokeFrame == 0)
            {
                SaveMetrics();
                StartSmoke(frame);
            }
            else if (StepSmoke(frame - smokeFrame))
                Finish(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Finish(1);
        }
    }

    static void CaptureViews()
    {
        string output = SessionState.GetString(OutputKey, "");
        Capture(output, "00-game-camera", camera.transform.position,
            camera.transform.position + camera.transform.forward, camera.fieldOfView);
        Capture(output, "01-third-person", new Vector3(.44f, 1.87f, -24.0f),
            new Vector3(-.02f, 1.38f, -8f), 58f);
        Capture(output, "02-customs-crossing", new Vector3(.4f, 2.8f, -26.5f),
            new Vector3(0f, 3.6f, 0f), 58f);
        Capture(output, "03-patrol-vehicle", new Vector3(.4f, 1.95f, -25.2f),
            new Vector3(-1.4f, 1.70f, -17.6f), 62f);
        Capture(output, "04-north-works", new Vector3(1.2f, 2.05f, 5.9f),
            new Vector3(1.4f, 2.7f, 22f), 59f);
        Capture(output, "06-tern-patrol-van", new Vector3(.25f, 1.42f, -24.64f),
            new Vector3(3.53f, 1.02f, -20.87f), 46f);
        Capture(output, "07-tern-wheel-and-livery", new Vector3(1.62f, .95f, -22.44f),
            new Vector3(3.17f, .78f, -21.15f), 61f);
        Capture(output, "08-lantern-house", new Vector3(-.38f, 4.14f, -26.27f),
            new Vector3(-7.1f, 4.05f, -22.6f), 68f);
        Capture(output, "09-pier-freight", new Vector3(2.86f, 1.56f, -17.56f),
            new Vector3(5.87f, 1.36f, -12.79f), 54f);
        Capture(output, "10-precast-barrier", new Vector3(-.72f, 1.08f, -18.45f),
            new Vector3(-2.68f, .52f, -16.10f), 46f);
        Capture(output, "11-shed-approach", new Vector3(1.52f, 2.33f, -16.40f),
            new Vector3(-.33f, 3.23f, -.50f), 62f);
        Capture(output, "12-day-shift-vending", new Vector3(-3.65f, 1.37f, -20.28f),
            new Vector3(-5.85f, 1.13f, -18.25f), 48f);
    }

    static string Output => SessionState.GetString(OutputKey, "");

    static void MeasureRender()
    {
        if (!SystemInfo.supportsAsyncGPUReadback) return;
        var previous = camera.targetTexture;
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default, Mathf.Max(1, QualitySettings.antiAliasing));
        var resolved = RenderTexture.GetTemporary(1280, 720, 0, RenderTextureFormat.ARGB32);
        try
        {
            camera.targetTexture = target;
            for (int sample = 0; sample < 21; sample++)
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                camera.Render();
                Graphics.Blit(target, resolved);
                var readback = AsyncGPUReadback.Request(resolved);
                readback.WaitForCompletion();
                if (readback.hasError) throw new InvalidOperationException("Metal render readback failed.");
                if (sample >= 5) renderSamples.Add(stopwatch.Elapsed.TotalMilliseconds);
            }
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(resolved);
        }
    }

    static void SaveMetrics()
    {
        File.WriteAllText(Path.Combine(Output, "metrics.txt"),
            $"API={SystemInfo.graphicsDeviceType}\nGPU={SystemInfo.graphicsDeviceName}\nGameView={camera.pixelWidth}x{camera.pixelHeight}\nMSAA={QualitySettings.antiAliasing}\n"
            + $"RenderAndReadback1280x720MedianMs={Percentile(renderSamples, .5)}\nRenderAndReadback1280x720P95Ms={Percentile(renderSamples, .95)}\n"
            + $"EditorFrameMedianMs={Percentile(intervals, .5)}\nEditorFrameP95Ms={Percentile(intervals, .95)}\n"
            + $"EditorDrawCallsMedian={MedianCount(drawSamples)}\nEditorTrianglesMedian={MedianCount(triangleSamples)}\n");
    }

    static string Percentile(List<double> values, double fraction)
    {
        if (values.Count == 0) return "unavailable";
        values.Sort();
        return values[(int)((values.Count - 1) * fraction)].ToString("F2", CultureInfo.InvariantCulture);
    }

    static string MedianCount(List<long> values)
    {
        if (values.Count == 0) return "unavailable";
        values.Sort();
        return values[values.Count / 2].ToString(CultureInfo.InvariantCulture);
    }

    static FieldInfo GameField(string name) => typeof(ThirdPersonGame).GetField(name, PrivateInstance);

    static void StartSmoke(int frame)
    {
        typeof(ThirdPersonGame).GetMethod("Begin", PrivateInstance).Invoke(game, null);
        player = (HarborFighter)GameField("player").GetValue(game);
        controller = player.GetComponent<CharacterController>();
        moveStart = player.transform.position;
        startingAmmo = player.Ammo;
        int bots = ((System.Collections.IList)GameField("bots").GetValue(game)).Count;
        var navigation = NavMesh.CalculateTriangulation();
        if (bots != 4 || navigation.indices.Length == 0)
            throw new InvalidOperationException($"Expected a populated NavMesh and four opponents, got {bots}.");
        var environment = GameObject.Find("Harbor District");
        var colliders = environment.GetComponentsInChildren<Collider>();
        var signatures = colliders.Select(c =>
        {
            var b = c.bounds;
            return FormattableString.Invariant(
                $"{c.GetType().Name}|{c.isTrigger}|{b.center.x:F4},{b.center.y:F4},{b.center.z:F4}|{b.size.x:F4},{b.size.y:F4},{b.size.z:F4}");
        }).OrderBy(s => s, StringComparer.Ordinal).ToArray();
        using var sha = SHA256.Create();
        string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", signatures)))).Replace("-", "");
        File.WriteAllText(Path.Combine(Output, "level-contract.txt"),
            $"Bots={bots}\nNavTriangles={navigation.indices.Length / 3}\nDistrictColliders={colliders.Length}\nColliderWorldBoundsSHA256={hash}\n");
        smokeFrame = frame;
    }

    static bool StepSmoke(int frames)
    {
        if (frames <= 18)
        {
            controller.Move(new Vector3(.013f, -.018f, .040f));
            return false;
        }

        if (frames == 19)
        {
            if (Vector3.Distance(player.transform.position, moveStart) < .55f || !controller.isGrounded)
                throw new InvalidOperationException("The player did not move along the street with ground contact.");
            var firing = GameField("firingInput");
            firing.SetValue(game, true);
            typeof(ThirdPersonGame).GetMethod("FirePlayer", PrivateInstance).Invoke(game, null);
            firing.SetValue(game, false);
            if (player.Ammo != startingAmmo - 1 || ((System.Collections.IList)GameField("projectiles").GetValue(game)).Count == 0)
                throw new InvalidOperationException("The normal fire path did not consume ammo and spawn a projectile.");
            if (!player.StartReload())
                throw new InvalidOperationException("Reload could not start after firing.");
            Capture(Output, "05-motion-reload", camera.transform.position,
                camera.transform.position + camera.transform.forward, camera.fieldOfView);
            return false;
        }

        if (player.Reloading && frames < 250) return false;
        if (player.Ammo != startingAmmo)
            throw new InvalidOperationException("The live reload did not restore the magazine.");
        File.AppendAllText(Path.Combine(Output, "level-contract.txt"),
            "Movement=pass\nFireAndProjectile=pass\nReload=pass\n");
        return true;
    }

    static void Capture(string output, string name, Vector3 position, Vector3 focus, float fov)
    {
        const int width = 1280, height = 720;
        var previous = camera.targetTexture;
        var positionBefore = camera.transform.position;
        var rotationBefore = camera.transform.rotation;
        float fovBefore = camera.fieldOfView;
        var active = RenderTexture.active;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default, Mathf.Max(1, QualitySettings.antiAliasing));
        var resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = position;
            camera.transform.LookAt(focus);
            camera.fieldOfView = fov;
            camera.targetTexture = target;
            camera.Render();
            Graphics.Blit(target, resolved);
            RenderTexture.active = resolved;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previous;
            camera.transform.SetPositionAndRotation(positionBefore, rotationBefore);
            camera.fieldOfView = fovBefore;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(resolved);
            Object.DestroyImmediate(pixels);
        }
    }

    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseString(OutputKey);
        draws.Dispose();
        triangles.Dispose();
        EditorApplication.Exit(code);
    }
}
