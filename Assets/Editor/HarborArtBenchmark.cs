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
    static int smokeFrame, motionFrame;
    static readonly List<string> motionTrace = new List<string>();
    static MethodInfo moveCharacter;
    static Transform leftShoe, rightShoe, triggerWrist, supportWrist, triggerSocket, supportSocket;
    static float motionStartX, furthestRight, largestGripError;
    static HarborFighter player;
    static CharacterController controller;
    static Vector3 moveStart;
    static int startingAmmo;
    static int firstFrame, lastFrame;
    static bool captured, reloadCaptured;
    static float blastAt = -1f;
    static int blastFrame;
    static readonly float[] BlastTimes = { .045f, .10f, .37f, .83f, 1.55f };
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
                if (motionFrame == 0)
                {
                    SaveMetrics();
                    StartMotion(frame);
                }
                else if (StepMotion(frame - motionFrame))
                    StartSmoke(frame);
            }
            else if (blastAt >= 0f)
            {
                if (CaptureBlastFrames()) Finish(0);
            }
            else if (StepSmoke(frame - smokeFrame))
                StartBlast();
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
        CaptureWall(output);
        var fighter = (HarborFighter)GameField("player").GetValue(game);
        InspectForegrip(output, fighter);
        Vector3 actor = fighter.transform.position;
        Capture(output, "17-vesper-and-carbine", actor + new Vector3(1.45f, 1.40f, 1.88f),
            actor + new Vector3(.02f, 1.22f, .06f), 31f);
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
        Capture(output, "13-north-transfer", new Vector3(1.24f, 3.05f, 15.2f),
            new Vector3(-.15f, 4.2f, 29.5f), 63f);
        Capture(output, "14-market-transit", new Vector3(10.2f, 2.64f, -14.59f),
            new Vector3(17.54f, 2.14f, -11.89f), 65f);
        Capture(output, "15-ferry-waterfront", new Vector3(31.5f, 6.8f, 34.3f),
            new Vector3(12.3f, 2.22f, 46.1f), 69f);
        Capture(output, "16-ferry-berth", new Vector3(20.1f, 4.18f, 53.4f),
            new Vector3(25.3f, .65f, 47.3f), 63f);
    }

    static void InspectForegrip(string output, HarborFighter fighter)
    {
        Transform rifle = fighter.transform.Find("HBR-30X Nocturne");
        Vector3 center = rifle.TransformPoint(new Vector3(0, -.056f, .245f));
        Capture(output, "20-support-palm", center + rifle.TransformVector(new Vector3(-.55f, -.12f, .31f)), center, 28f);
        Capture(output, "21-support-fingertips", center + rifle.TransformVector(new Vector3(.48f, -.16f, .25f)), center, 28f);
        Animator rig = fighter.GetComponentInChildren<Animator>();
        var wrist = rig.GetBoneTransform(HumanBodyBones.LeftHand);
        var points = new List<string>();
        foreach (var skin in fighter.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var weights = skin.sharedMesh.boneWeights;
            var bones = skin.bones;
            if (!bones.Contains(wrist)) continue;
            var vertices = skin.sharedMesh.vertices;
            var bindPoses = skin.sharedMesh.bindposes;
            var toRifle = bones.Select((bone, index) => rifle.worldToLocalMatrix *
                bone.localToWorldMatrix * bindPoses[index]).ToArray();
            for (int i = 0; i < vertices.Length; i++)
            {
                var joint = bones[weights[i].boneIndex0];
                if (!joint.IsChildOf(wrist)) continue;
                var weight = weights[i];
                Vector3 vertex = vertices[i];
                Vector3 v = toRifle[weight.boneIndex0].MultiplyPoint3x4(vertex) * weight.weight0 +
                    toRifle[weight.boneIndex1].MultiplyPoint3x4(vertex) * weight.weight1 +
                    toRifle[weight.boneIndex2].MultiplyPoint3x4(vertex) * weight.weight2 +
                    toRifle[weight.boneIndex3].MultiplyPoint3x4(vertex) * weight.weight3;
                points.Add(FormattableString.Invariant($"{joint.name},{v.x:F5},{v.y:F5},{v.z:F5}"));
            }

        }
        File.WriteAllLines(Path.Combine(output, "support-skin.csv"), points);
    }

    static void CaptureWall(string output)
    {
        var eye = new Vector3(12.65f, 1.7f, -15.6f);
        var target = new Vector3(16.3f, 1.46f, -17.6f);
        Capture(output, "wall-close", eye, target, 55f, 2304, 1296);
        var sun = RenderSettings.sun;
        var shadows = sun.shadows;
        var grade = camera.GetComponent<HarborGrade>();
        try
        {
            sun.shadows = LightShadows.None;
            Capture(output, "wall-without-sun-shadows", eye, target, 55f, 2304, 1296);
            sun.shadows = shadows;
            grade.enabled = false;
            Capture(output, "wall-without-grade", eye, target, 55f, 2304, 1296);
        }
        finally
        {
            sun.shadows = shadows;
            grade.enabled = true;
        }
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

    static void StartMotion(int frame)
    {
        player = (HarborFighter)GameField("player").GetValue(game);
        var rig = player.GetComponentInChildren<Animator>();
        leftShoe = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightShoe = rig.GetBoneTransform(HumanBodyBones.RightFoot);
        triggerWrist = rig.GetBoneTransform(HumanBodyBones.RightHand);
        supportWrist = rig.GetBoneTransform(HumanBodyBones.LeftHand);
        var rifle = player.transform.Find("HBR-30X Nocturne");
        triggerSocket = rifle.Find("Trigger wrist");
        supportSocket = rifle.Find("Support wrist");
        moveCharacter = typeof(ThirdPersonGame).GetMethod("MoveCharacter", PrivateInstance);
        motionStartX = furthestRight = player.transform.position.x;
        motionTrace.Add("frame,input,root_x,left_x,left_y,right_x,right_y,trigger_error_m,support_error_m");
        motionFrame = frame;
        game.enabled = false;
        Time.captureFramerate = 60;
    }

    static bool StepMotion(int frame)
    {
        float input = frame <= 24 ? 1f : frame <= 55 ? -1f : 0f;
        var root = player.transform.position;
        furthestRight = Mathf.Max(furthestRight, root.x);
        float triggerError = Vector3.Distance(triggerSocket.position, triggerWrist.position);
        float supportError = Vector3.Distance(supportSocket.position, supportWrist.position);
        largestGripError = Mathf.Max(largestGripError, Mathf.Max(triggerError, supportError));
        motionTrace.Add(FormattableString.Invariant(
            $"{frame},{input:F0},{root.x:F4},{leftShoe.position.x:F4},{leftShoe.position.y:F4},{rightShoe.position.x:F4},{rightShoe.position.y:F4},{triggerError:F4},{supportError:F4}"));
        if (Environment.GetEnvironmentVariable("HARBOR_CAPTURE_MOTION") == "1")
        {
            var path = Path.Combine(Output, "motion");
            Directory.CreateDirectory(path);
            Capture(path, frame.ToString("000"), new Vector3(motionStartX + .2f, 1.44f, root.z + 3.5f),
                new Vector3(motionStartX + .36f, .91f, root.z), 36f, 960, 540);
        }
        if (frame is 17 or 39)
        {
            var path = Path.Combine(Output, frame == 17 ? "moving-right" : "moving-left");
            Directory.CreateDirectory(path);
            InspectForegrip(path, player);
            Capture(Output, frame == 17 ? "18-strafe-right" : "19-strafe-left",
                root + new Vector3(2.12f, 1.64f, -2.93f), root + Vector3.up * .90f, 44f);
        }
        if (frame < 67)
        {
            moveCharacter.Invoke(game, new object[] {Time.deltaTime, new Vector2(input, 0f)});
            var velocity = (Vector3)GameField("locomotionVelocity").GetValue(game);
            player.Pose(velocity, player.transform.rotation, false, false, Time.deltaTime);
            return false;
        }

        File.WriteAllLines(Path.Combine(Output, "strafe-trace.csv"), motionTrace);
        Time.captureFramerate = 0;
        game.enabled = true;
        if (furthestRight - motionStartX < .80f || furthestRight - root.x < .80f)
            throw new InvalidOperationException("The strafe sequence did not complete a left/right movement.");
        if (largestGripError > .028f)
            throw new InvalidOperationException($"Carbine lost hand contact in the strafe test ({largestGripError:F3} m).");
        return true;
    }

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
            return false;
        }

        if (player.Reloading && !reloadCaptured && player.ReloadProgress >= .42f)
        {
            Vector3 actor = player.transform.position;
            Capture(Output, "05-motion-reload", actor + new Vector3(.92f, 1.37f, 1.82f),
                actor + new Vector3(.04f, 1.18f, .15f), 28f);
            reloadCaptured = true;
        }
        if (player.Reloading && frames < 250) return false;
        if (player.Ammo != startingAmmo)
            throw new InvalidOperationException("The live reload did not restore the magazine.");
        File.AppendAllText(Path.Combine(Output, "level-contract.txt"),
            "Movement=pass\nFireAndProjectile=pass\nReload=pass\n");
        return true;
    }

    static void StartBlast()
    {
        typeof(ThirdPersonGame).GetMethod("Begin", PrivateInstance).Invoke(game, null);
        var canister = GameObject.Find("Explosive Canister 1").GetComponent<HarborExplosive>();
        canister.ApplyHit(25);
        if (!canister.Exploded || canister.gameObject.activeSelf
            || Object.FindAnyObjectByType<HarborBlastVisuals>() == null)
            throw new InvalidOperationException("The canister did not trigger the visual blast from the damage path.");
        Time.captureFramerate = 60;
        blastAt = Time.time;
    }

    static bool CaptureBlastFrames()
    {
        float elapsed = Time.time - blastAt;
        if (blastFrame < BlastTimes.Length)
        {
            if (elapsed < BlastTimes[blastFrame]) return false;
            Capture(Output, $"blast-{blastFrame + 1:00}", new Vector3(.66f, 1.91f, -18.7f),
                new Vector3(-1.78f, 1.27f, -11.7f), 49f);
            File.AppendAllText(Path.Combine(Output, "blast-timing.txt"),
                FormattableString.Invariant($"{blastFrame + 1:00}={elapsed:F3}s\n"));
            blastFrame++;
            return false;
        }

        if (elapsed < 2.94f) return false;
        if (Object.FindAnyObjectByType<HarborBlastVisuals>() != null)
            throw new InvalidOperationException("A blast visual host survived its lifetime.");
        File.AppendAllText(Path.Combine(Output, "level-contract.txt"), "CanisterBlastAndCleanup=pass\n");
        return true;
    }

    static void Capture(string output, string name, Vector3 position, Vector3 focus, float fov,
        int width = 1280, int height = 720)
    {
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
        Time.captureFramerate = 0;
        EditorApplication.update -= Tick;
        SessionState.EraseString(OutputKey);
        draws.Dispose();
        triangles.Dispose();
        EditorApplication.Exit(code);
    }
}
