using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HarborRouteCapture
{
    const string SessionKey = "Harbor.RouteCapture";
    static readonly bool Strafe = Environment.GetEnvironmentVariable("HARBOR_STRAFE_REPLAY") == "1";
    static int Rate => Strafe ? 60 : 30;
    static int Frames => Strafe ? 348 : 259;
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static int frame;
    static Vector2 look;
    static Camera view;
    static HarborFighter hero;
    static ThirdPersonGame game;
    static T Field<T>(string name) => (T)typeof(ThirdPersonGame).GetField(name, Private).GetValue(game);

    public static void Run()
    {
        string folder = Environment.GetEnvironmentVariable("HARBOR_ROUTE_DIR");
        Directory.CreateDirectory(folder);
        SessionState.SetString(SessionKey, Path.GetFullPath(folder));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void OnLoad()
    {
        if (SessionState.GetString(SessionKey, "") != "") EditorApplication.update += Start;
    }

    static void Start()
    {
        if (!EditorApplication.isPlaying || !(game = UnityEngine.Object.FindAnyObjectByType<ThirdPersonGame>())) return;
        EditorApplication.update -= Start;
        UnityEngine.Random.InitState(7468);
        typeof(ThirdPersonGame).GetMethod("Begin", Private).Invoke(game, null);
        hero = Field<HarborFighter>("player");
        view = Field<Camera>("view");
        look = new Vector2(hero.transform.eulerAngles.y, 2);
        game.ReplayInput = Controls;
        game.StartCoroutine(Record(SessionState.GetString(SessionKey, "")));
    }

    static (Vector2, bool, bool, bool, Vector2) Controls()
    {
        float t = frame / (float)Rate;
        if (Strafe)
        {
            // Same camera heading, spawn and inputs on both revisions.
            var axes = t < .35f ? Vector2.zero : t < 1.10f ? Vector2.right :
                t < 2.25f ? Vector2.left : t < 2.97f ? Vector2.right :
                t < 3.75f ? Vector2.left : t < 4.55f ? Vector2.right :
                t < 5.22f ? new Vector2(.32f, 1f) : Vector2.zero;
            return (axes, t >= 2.97f && t < 5.22f, t >= 1.75f && t < 2.97f, false, look);
        }
        bool engaging = t >= 1.05f && t < 4.8f || t > 7.1f;
        bool burst = t > .48f && t < .60f || t > 1.60f && t < 1.86f ||
            t > 2.34f && t < 2.78f || t > 3.38f && t < 4.36f || t > 7.80f;
        float sideways = t < 2.1f ? 0 : t < 2.78f ? 1 : t < 3.46f ? -1 : t < 4.12f ? 1 :
            t < 4.80f ? -1 : t < 5.15f ? -.55f : 0;
        float forward = t >= 4.8f && t < 6.38f || t > 6.95f && t < 7.55f ? 1 : 0;
        Vector3 target = hero.transform.position + Vector3.forward * 35 + Vector3.up * (t < 1.05f ? 6 : 1);
        if (engaging)
        {
            var enemy = UnityEngine.Object.FindObjectsByType<HarborHound>().Where(h =>
                h.GetComponent<HarborFighter>().Health > 0 && !Physics.Linecast(view.transform.position,
                    h.Center, 1, QueryTriggerInteraction.Ignore)).OrderBy(h =>
                    Vector3.Distance(h.Center, hero.transform.position)).FirstOrDefault();
            if (enemy != null) target = t > 2.31f ? enemy.Eye : enemy.Center - Vector3.up * .12f;
        }
        Vector3 angles = Quaternion.LookRotation(target - view.transform.position).eulerAngles;
        look.x = Mathf.MoveTowardsAngle(look.x, angles.y, 160f / Rate);
        look.y = Mathf.MoveTowardsAngle(look.y, Mathf.DeltaAngle(0, angles.x), 90f / Rate);
        return (new Vector2(sideways, forward), forward > 0 && t < 6.38f,
            engaging && (t < 2.1f || t > 7.55f), burst, look);
    }

    // Use the rendered boot's skin weights; an ankle joint alone cannot measure clearance.
    sealed class Soles
    {
        readonly Transform[] bones;
        readonly Matrix4x4[] bind;
        readonly BoneWeight[] weights;
        readonly Vector3[] positions;
        readonly int[] indices, sides;
        readonly Matrix4x4[] pose;

        public Soles(SkinnedMeshRenderer skin, Transform left, Transform right)
        {
            var mesh = skin.sharedMesh;
            bones = skin.bones;
            bind = mesh.bindposes;
            pose = new Matrix4x4[bones.Length];
            weights = mesh.boneWeights;
            positions = mesh.vertices;
            sides = weights.Select(w => bones[w.boneIndex0].IsChildOf(left) ? -1 :
                bones[w.boneIndex0].IsChildOf(right) ? 1 : 0).ToArray();
            indices = Enumerable.Range(0,sides.Length).Where(i => sides[i] != 0).ToArray();
        }

        public void Measure(ref Vector3 left, ref Vector3 right)
        {
            if (indices.Length == 0) return;
            for (int i=0; i<bones.Length; i++) pose[i] = bones[i].localToWorldMatrix*bind[i];
            foreach (int i in indices)
            {
                var w = weights[i];
                Vector3 p = positions[i];
                Vector3 v = pose[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0 +
                    pose[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1 +
                    pose[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2 +
                    pose[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;
                if (sides[i] < 0 && v.y < left.y) left = v;
                if (sides[i] > 0 && v.y < right.y) right = v;
            }
        }
    }

    static float Clearance(Vector3 sole)
    {
        return Physics.Raycast(sole+Vector3.up*.4f,Vector3.down,out var hit,1.3f,1,
            QueryTriggerInteraction.Ignore) ? sole.y-hit.point.y : float.NaN;
    }

    static IEnumerator Record(string output)
    {
        Application.runInBackground = true;
        Time.captureFramerate = Rate;
        RenderTexture full = null;
        var video = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
        var gripCam = new GameObject("Support hand inspection").AddComponent<Camera>();
        gripCam.CopyFrom(view);
        gripCam.enabled = false;
        var rifle = hero.transform.Find("HBR-30X Nocturne");
        Animator rig = hero.GetComponentInChildren<Animator>();
        var left = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = rig.GetBoneTransform(HumanBodyBones.RightFoot);
        var soles = hero.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(s => s.enabled && s.bones.Length>0 && s.bones.Contains(left))
            .Select(s => new Soles(s,left,right)).ToArray();
        var gripDir = Directory.CreateDirectory(Path.Combine(output,"hand")).FullName;
        var bodyDir = Directory.CreateDirectory(Path.Combine(output,"body")).FullName;
        var end = new WaitForEndOfFrame();
        bool audio = AudioRenderer.Start();
        int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        File.WriteAllText(Path.Combine(output,"audio-format.txt"), $"{AudioSettings.outputSampleRate} {channels} {AudioSettings.speakerMode} {audio}");
        using (var pcm = File.Create(Path.Combine(output,"mix.f32")))
        using (var log = new StreamWriter(Path.Combine(output,"round.csv")))
        {
            log.WriteLine("frame,health,rounds,hits,critical,down,x,z,left_sole_m,right_sole_m,hips_x,hips_y,hips_z,view_y,facing");
            for (frame = 0; frame < Frames; frame++)
            {
                yield return end;
                if (full == null || full.width != Screen.width || full.height != Screen.height)
                {
                    if (full != null) { full.Release(); UnityEngine.Object.Destroy(full); }
                    full = new RenderTexture(Screen.width, Screen.height, 0);
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                if (SystemInfo.graphicsUVStartsAtTop)
                    Graphics.Blit(full, video, new Vector2(1,-1), Vector2.up);
                else Graphics.Blit(full, video);
                SaveFrame(video, image, Path.Combine(output, $"{frame:D3}.jpg"));
                if (frame >= 63 && frame < 135)
                {
                    var grip = rifle.TransformPoint(new Vector3(0,-.056f,.245f));
                    gripCam.transform.SetPositionAndRotation(grip + rifle.TransformVector(new Vector3(.48f,-.16f,.25f)),
                        Quaternion.LookRotation(-rifle.TransformVector(new Vector3(.48f,-.16f,.25f)), rifle.up));
                    gripCam.fieldOfView = 32;
                    gripCam.targetTexture = video;
                    gripCam.Render();
                    SaveFrame(video, image, Path.Combine(gripDir, $"{frame-63:D3}.jpg"));
                }
                // Stage-side tracking camera keeps both shoes in frame through the complete drill.
                Vector3 focus = hero.transform.position + Vector3.up*.93f;
                Vector3 observer = focus + new Vector3(2.05f,.35f,3.16f);
                gripCam.transform.SetPositionAndRotation(observer, Quaternion.LookRotation(focus-observer));
                gripCam.fieldOfView = 38;
                gripCam.targetTexture = video;
                gripCam.Render();
                SaveFrame(video,image,Path.Combine(bodyDir,$"{frame:D3}.jpg"));
                if (audio)
                {
                    using var samples = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*channels, Allocator.Temp);
                    if (AudioRenderer.Render(samples))
                    {
                        byte[] data = samples.Reinterpret<byte>(4).ToArray();
                        pcm.Write(data, 0, data.Length);
                    }
                }
                Vector3 pos = hero.transform.position;
                Vector3 ls = Vector3.up*999f, rs = ls;
                foreach (var skin in soles) skin.Measure(ref ls,ref rs);
                log.WriteLine(FormattableString.Invariant($"{frame},{hero.Health},{Field<int>("firedRounds")},{Field<int>("landedRounds")},{Field<bool>("lastHeadshot")},{Field<bool>("lastKnockdown")},{pos.x:F3},{pos.z:F3},{Clearance(ls):F4},{Clearance(rs):F4},{rig.bodyPosition.x:F4},{rig.bodyPosition.y:F4},{rig.bodyPosition.z:F4},{view.transform.position.y:F4},{hero.transform.eulerAngles.y:F2}"));
            }
        }
        if (audio) AudioRenderer.Stop();
        game.ReplayInput = null;
        gripCam.targetTexture = null;
        full.Release();
        video.Release();
        Time.captureFramerate = 0;
        SessionState.EraseString(SessionKey);
        EditorApplication.Exit(0);
    }

    static void SaveFrame(RenderTexture rt, Texture2D pixels, string path)
    {
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        RenderTexture.active = old;
        File.WriteAllBytes(path,pixels.EncodeToJPG(86));
    }
}
