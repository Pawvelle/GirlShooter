using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class HarborStage
{
    const string WardrobePath = "Assets/Characters/Harbor/Wardrobe/";

    static void RefitUniform(Animator rig, District art, bool hero)
    {
        System.IO.Directory.CreateDirectory(WardrobePath);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string key = hero ? "Riko" : "Vivi";
        HideOriginalClothes(rig, key);
        if (hero) RefitHeroFace(rig);
        var clothing = new PatrolUniform(rig, art, hero);
        clothing.Build(key);
    }

    static void RefitHeroFace(Animator rig)
    {
        foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var original = renderer.sharedMesh;
            if (original == null || original.blendShapeCount == 0 ||
                !Array.Exists(renderer.sharedMaterials, m => m != null && m.name.Contains("Face_00_SKIN")))
                continue;

            var mesh = Object.Instantiate(original);
            var vertices = mesh.vertices;
            Matrix4x4 toRig = rig.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Matrix4x4 fromRig = toRig.inverse;
            bool changed = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = toRig.MultiplyPoint3x4(vertices[i]);
                float extra = Mathf.Abs(point.x) - .098f;
                if (extra <= 0f) continue;
                // Taper only the protruding ear vertices of this specific avatar. Face shapes and weights stay intact.
                float compression = Mathf.SmoothStep(1f, .20f, extra / .048f);
                point.x = Mathf.Sign(point.x) * (.098f + extra * compression);
                point.y += .008f * Mathf.SmoothStep(0f, 1f, extra / .07f);
                vertices[i] = fromRig.MultiplyPoint3x4(point);
                changed = true;
            }
            if (!changed)
            {
                Object.DestroyImmediate(mesh);
                return;
            }

            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mesh.name = "Harbor protagonist face";
            renderer.sharedMesh = SaveUniformMesh(mesh, "Riko - tailored face");
            return;
        }
    }

    static void HideOriginalClothes(Animator rig, string key)
    {
        Transform root = rig.transform;
        Vector3 leftWrist = root.InverseTransformPoint(rig.GetBoneTransform(HumanBodyBones.LeftHand).position);
        Vector3 rightWrist = root.InverseTransformPoint(rig.GetBoneTransform(HumanBodyBones.RightHand).position);
        float neck = root.InverseTransformPoint(rig.GetBoneTransform(HumanBodyBones.Neck).position).y;
        foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var materials = renderer.sharedMaterials;
            if (!Array.Exists(materials, m => m != null && m.name.IndexOf("CLOTH", StringComparison.OrdinalIgnoreCase) >= 0))
                continue;
            var mesh = Object.Instantiate(renderer.sharedMesh);
            var vertices = mesh.vertices;
            var visible = new bool[vertices.Length];
            var toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            float left = Mathf.Min(leftWrist.x, rightWrist.x) + 0.027f;
            float right = Mathf.Max(leftWrist.x, rightWrist.x) - 0.027f;
            for (int vertex = 0; vertex < vertices.Length; vertex++)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(vertices[vertex]);
                visible[vertex] = p.x < left || p.x > right || (p.y > neck - .044f && Mathf.Abs(p.x) < .092f);
            }
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                var material = slot < materials.Length ? materials[slot] : null;
                if (material != null && material.name.IndexOf("CLOTH", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mesh.SetTriangles(Array.Empty<int>(), slot, false);
                    continue;
                }
                var indices = mesh.GetTriangles(slot);
                var kept = new List<int>();
                for (int i = 0; i < indices.Length; i += 3)
                    if (visible[indices[i]] && visible[indices[i + 1]] && visible[indices[i + 2]])
                    {
                        kept.Add(indices[i]);
                        kept.Add(indices[i + 1]);
                        kept.Add(indices[i + 2]);
                    }
                mesh.SetTriangles(kept, slot, false);
            }
            mesh.name = key + " retained hands and neck";
            renderer.sharedMesh = SaveUniformMesh(mesh, key + " - " + renderer.name + " skin");
        }
    }

    static Mesh SaveUniformMesh(Mesh mesh, string name)
    {
        string path = WardrobePath + name + ".asset";
        // CreateAsset writes the complete mesh buffer, including submesh and bindpose streams.
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    sealed class PatrolUniform
    {
        readonly Animator rig;
        readonly District art;
        readonly bool hero;
        readonly Transform root;
        readonly List<Transform> bones = new List<Transform>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> fabricOcclusion = new List<Color>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<List<int>> triangles = new List<List<int>>();
        readonly List<Material> materials = new List<Material>();
        readonly int hips, spine, chest, upperChest;
        const int Sides = 24;
        int jacket, panel, lining, trousers, boot, sole, hardware, signal, stitch, silk, edgeBinding, canvas, binding;

        public PatrolUniform(Animator rig, District art, bool hero)
        {
            this.rig = rig;
            this.art = art;
            this.hero = hero;
            root = rig.transform;
            hips = Bone(HumanBodyBones.Hips);
            spine = Bone(HumanBodyBones.Spine);
            chest = Bone(HumanBodyBones.Chest);
            upperChest = Bone(HumanBodyBones.UpperChest);
        }

        int Bone(HumanBodyBones id)
        {
            var transform = rig.GetBoneTransform(id);
            int slot = bones.IndexOf(transform);
            if (slot >= 0) return slot;
            if (transform == null) throw new InvalidOperationException("Outfit needs bone " + id);
            bones.Add(transform);
            return bones.Count - 1;
        }

        Vector3 Position(int bone) => root.InverseTransformPoint(bones[bone].position);

        int Material(string name, string color, float smooth, float metal = 0f, bool cloth = true)
        {
            var material = art.Material((hero ? "Patrol " : "Rival ") + name, color, smooth, metal, styledSurface: false);
            if (cloth)
            {
                material.shader = Shader.Find("GirlShooter/Tailored Fabric");
                material.SetFloat("_Sheen", name.Contains("satin") ? .47f : name.Contains("leather") ? .16f : .28f);
                var weave = FabricNormal();
                material.SetTexture("_BumpMap", weave);
                material.SetFloat("_BumpScale", name.Contains("leather") ? .20f : .37f);
                material.mainTextureScale = Vector2.one;
                material.SetTextureScale("_BumpMap", Vector2.one * 6.5f);
                material.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(material);
            }
            materials.Add(material);
            triangles.Add(new List<int>());
            return materials.Count - 1;
        }

        static Texture2D FabricNormal()
        {
            const string path = WardrobePath + "Technical weave.png";
            var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (imported != null) return imported;
            var texture = new Texture2D(128, 128, TextureFormat.RGB24, false, true);
            for (int y = 0; y < texture.height; y++)
            for (int x = 0; x < texture.width; x++)
            {
                float u = x * Mathf.PI / 4f;
                float v = y * Mathf.PI / 4f;
                Vector3 n = new Vector3(Mathf.Sin(u) * 0.10f + Mathf.Sin(u + v) * 0.055f,
                    Mathf.Cos(v) * 0.12f - Mathf.Sin(u + v) * 0.045f, 1f).normalized;
                texture.SetPixel(x, y, new Color(0.5f + n.x * 0.5f, 0.5f + n.y * 0.5f, 0.5f + n.z * 0.5f));
            }
            texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public void Build(string key)
        {
            jacket = Material("woven shell", hero ? "#526886" : "#824A62", .36f);
            panel = Material("shoulder panel", hero ? "#BFC0C8" : "#B48F9C", .38f);
            lining = Material("stretch lining", hero ? "#30364D" : "#452E43", .27f);
            trousers = Material("cargo twill", hero ? "#354461" : "#3D304D", .30f);
            boot = Material("boot leather", hero ? "#24313A" : "#302932", 0.42f, 0.03f);
            sole = Material("rubber and webbing", "#18222B", 0.26f, cloth: false);
            hardware = Material("anodized hardware", hero ? "#8595A2" : "#AD879B", .58f, .48f, false);
            signal = Material("identification orange", hero ? "#E9BE88" : "#DBA5AD", .40f, cloth: false);
            stitch = Material("seams and zip tape", hero ? "#BDD0E5" : "#DDB5CA", .34f, cloth: false);
            silk = Material("satin coat facings", hero ? "#849BBC" : "#A16791", .43f);
            edgeBinding = Material("contrast satin piping", hero ? "#DFC093" : "#CB9BA7", .54f, .20f, false);
            canvas = Material("reinforced sleeve canvas", hero ? "#5B7190" : "#734C67", .30f);
            binding = Material("collar and harness webbing", hero ? "#3D4D66" : "#57384E", .25f);

            float scale = Mathf.Clamp(Position(upperChest).y / 1.319f, 0.76f, 1.1f);
            int neck = Bone(HumanBodyBones.Neck);
            float hip = Position(hips).y;
            float top = Position(neck).y - 0.012f * scale;
            Vector3 forward = Vector3.forward;
            Vector3 up = Vector3.up;
            Vector3 center = Vector3.right * Position(chest).x;
            Vector3 Torso(float f, float z)
                => center + new Vector3(0f, Mathf.Lerp(hip - 0.072f * scale, top, f), z * scale);

            Tube(jacket, Vector3.right, forward, new[]
            {
                Ring(Torso(0f, -.013f), .132f, .091f, hips, scale),
                Ring(Torso(.04f, -.013f), .141f, .096f, hips, scale),
                Ring(Torso(.24f, -.020f), .132f, .098f, hips, scale, spine, .35f),
                Ring(Torso(.47f, -.021f), .122f, .096f, spine, scale, chest, .36f),
                Ring(Torso(.67f, -.012f), .150f, .109f, chest, scale, upperChest, .27f),
                Ring(Torso(.81f, -.003f), .154f, .096f, upperChest, scale),
                Ring(Torso(.92f, .001f), .142f, .074f, upperChest, scale),
                Ring(Torso(1f, .014f), .064f, .055f, upperChest, scale)
            }, closeEnds: true);

            Tube(lining, Vector3.right, forward, new[]
            {
                Ring(Torso(-.04f, -.013f), .133f, .091f, hips, scale),
                Ring(Torso(.055f, -.013f), .145f, .098f, hips, scale),
            }, closeEnds: true);
            Tube(signal, Vector3.right, forward, new[]
            {
                Ring(Torso(.95f, .014f), .070f, .063f, upperChest, scale),
                Ring(Torso(1.02f, .014f), .068f, .061f, upperChest, scale),
                Ring(Torso(1.055f, .014f), .061f, .056f, upperChest, scale),
            }, closeEnds: false);

            Vector3 neckBase = Position(neck);
            int head = Bone(HumanBodyBones.Head);
            Vector3 headBase = Position(head);
            Tube(lining, Vector3.right, forward, new[]
            {
                Ring(neckBase - up * (.068f * scale), .061f, .057f, upperChest, scale),
                Ring(neckBase - up * (.032f * scale), .058f, .055f, upperChest, scale, neck, .45f),
                Ring(neckBase, .051f, .050f, neck, scale),
                Ring(Vector3.Lerp(neckBase, headBase, .34f), .047f, .047f, neck, scale, head, .24f)
            }, closeEnds: true);

            for (int i = 0; i < 11; i++)
            {
                float f = Mathf.Lerp(.10f, .94f, i / 10f);
                int holder = f < .31f ? hips : f < .56f ? spine : f < .76f ? chest : upperChest;
                float front = f < .81f ? .095f : Mathf.Lerp(.095f, .069f, (f - .81f) / .19f);
                BevelBox(stitch, Torso(f, front), new Vector3(.009f, .05f, .012f) * scale, holder, Quaternion.identity);
            }
            BevelBox(hardware, Torso(.78f, .101f), new Vector3(.027f, .037f, .016f) * scale, upperChest, Quaternion.identity);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 at = Torso(.38f, .081f) + Vector3.right * (side * .077f * scale);
                BevelBox(lining, at, new Vector3(.016f, .092f, .018f) * scale, spine, Quaternion.Euler(0f, side * 19f, -side * 28f));
                BevelBox(stitch, at + forward * (.004f * scale), new Vector3(.005f, .075f, .007f) * scale, spine,
                    Quaternion.Euler(0f, side * 19f, -side * 28f));
            }

            float beltY = hip - .028f * scale;
            Vector3 belt = new Vector3(0f, beltY, -.01f * scale);
            Tube(sole, Vector3.right, forward, new[]
            {
                Ring(belt - up * (.019f * scale), .144f, .099f, hips, scale),
                Ring(belt + up * (.019f * scale), .144f, .099f, hips, scale)
            }, closeEnds: false);
            BevelBox(hardware, belt + forward * (.099f * scale), new Vector3(.052f, .039f, .018f) * scale,
                hips, Quaternion.identity);
            BevelBox(signal, belt + forward * (.111f * scale), new Vector3(.026f, .008f, .006f) * scale,
                hips, Quaternion.identity);
            BevelBox(sole, new Vector3(0f, beltY - .053f * scale, -.017f * scale),
                new Vector3(.196f,.14f,.167f) * scale, hips, Quaternion.identity);

            AddArm(false, scale);
            AddArm(true, scale);
            AddComms(scale);
            AddLeg(false, scale);
            AddLeg(true, scale);

            TailoredDetails(scale, chest, upperChest, Torso(.76f, -.087f));

            var mesh = new Mesh { name = key + " Patrol uniform", indexFormat = IndexFormat.UInt16,
                subMeshCount = materials.Count };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(fabricOcclusion);
            mesh.bindposes = bones.ConvertAll(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
            mesh.boneWeights = weights.ToArray();
            mesh.subMeshCount = materials.Count;
            for (int i = 0; i < materials.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var outfit = NewGroup("Layered patrol uniform", root, Vector3.zero);
            var renderer = outfit.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = SaveUniformMesh(mesh, key + " uniform");
            renderer.sharedMaterials = materials.ToArray();
            renderer.bones = bones.ToArray();
            renderer.rootBone = bones[hips];
            renderer.localBounds = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(2.4f, 2.1f, 2.4f));
        }

        void TailoredDetails(float scale, int chestBone, int shoulderBone, Vector3 yoke)
        {
            Vector3 hip = Position(hips);
            float shoulderY = Position(shoulderBone).y;
            int L = Bone(HumanBodyBones.LeftUpperLeg);
            int R = Bone(HumanBodyBones.RightUpperLeg);
            foreach (int side in new[] { -1, 1 })
            {
                int thigh = Position(L).x * side > 0f ? L : R;
                float length = hero == (side < 0) ? .38f : .29f;
                MakeTail(side, hip, length * scale, scale, thigh);

                Vector3 top = new Vector3(side * .10f, shoulderY + .019f, -.033f) * scale;
                top.y = shoulderY + .019f * scale;
                Vector3 lower = top + new Vector3(side * .043f, -.11f, -.073f) * scale;
                ClothStrip(panel, top, lower, .036f * scale, .043f * scale, shoulderBone);
                ClothStrip(edgeBinding, top + new Vector3(0f,.003f,-.005f)*scale,
                    lower + new Vector3(0f,.002f,-.006f)*scale, .0035f * scale, .004f * scale, shoulderBone);

                Vector3 lapel = new Vector3(side * .071f, shoulderY - .027f * scale, .067f * scale);
                Vector3 lapelTip = lapel + new Vector3(-side * .041f, -.13f, .034f) * scale;
                ClothStrip(silk, lapel, lapelTip, .041f * scale, .009f * scale, shoulderBone);
                ClothStrip(stitch, lapel + new Vector3(side*.025f,0f,.005f)*scale,
                    lapelTip + new Vector3(side*.005f,0f,.005f)*scale, .003f * scale, .002f * scale, shoulderBone);
            }

            Vector3 badge = yoke + new Vector3(0f, .008f, -.026f) * scale;
            BevelBox(lining, badge, new Vector3(.118f,.108f,.038f)*scale, chestBone, Quaternion.Euler(2f,0f,45f));
            BevelBox(edgeBinding, badge + Vector3.back * (.022f*scale), new Vector3(.085f,.085f,.012f)*scale,
                chestBone, Quaternion.Euler(2f,0f,45f));
            BevelBox(jacket, badge + Vector3.back * (.028f*scale), new Vector3(.066f,.066f,.010f)*scale,
                chestBone, Quaternion.Euler(3f,0f,45f));
            foreach (int line in new[] { -1, 1 })
                BevelBox(panel, badge + new Vector3(line*.022f,0f,-.036f)*scale,
                    new Vector3(.032f,.010f,.009f)*scale, chestBone, Quaternion.Euler(4f,0f,line*23f));
            BevelBox(signal, badge + new Vector3(0f,.013f,-.039f)*scale,
                new Vector3(.018f,.018f,.010f)*scale, chestBone, Quaternion.Euler(2f,0f,45f));

            Vector3 pouch = hip + new Vector3((hero ? .102f : -.102f) * scale, -.025f*scale, -.106f*scale);
            BevelBox(sole, pouch, new Vector3(.121f,.112f,.087f)*scale, hips, Quaternion.Euler(6f,0f,-13f));
            BevelBox(silk, pouch + new Vector3(0f,.024f,-.04f)*scale, new Vector3(.107f,.048f,.020f)*scale,
                hips, Quaternion.Euler(6f,0f,-13f));
            BevelBox(signal, pouch + new Vector3(0f,.015f,-.053f)*scale, new Vector3(.023f,.029f,.011f)*scale,
                hips, Quaternion.Euler(6f,0f,-13f));
        }

        void MakeTail(int side, Vector3 hip, float length, float scale, int thigh)
        {
            const int rows = 10;
            const int columns = 8;
            Vector3 At(float t, float u, float depth = 0f)
            {
                float flare = Mathf.Sin(t * Mathf.PI * .71f) * .053f;
                float inner = .017f + t * .027f;
                float outer = .143f + flare - t * t * .012f;
                float x = Mathf.Lerp(inner, outer, u);
                float hang = .032f * Mathf.Sin(u * Mathf.PI * .85f) * t * t;
                float fold = .010f * Mathf.Sin(u * Mathf.PI * 3f) * t + .032f * u * u;
                return hip + new Vector3(side * x * scale, .06f * scale - t * length - hang * scale,
                    (-.103f - .082f * t + fold + depth) * scale);
            }

            for (int face = 0; face < 2; face++)
            {
                int start = vertices.Count;
                for (int row = 0; row <= rows; row++)
                {
                    float t = row / (float)rows;
                    float leg = t * t * .63f;
                    var weight = new BoneWeight { boneIndex0 = hips, boneIndex1 = thigh, weight0 = 1f-leg, weight1 = leg };
                    for (int column = 0; column <= columns; column++)
                    {
                        float u = column / (float)columns;
                        Vertex(At(t,u,face * .006f), new Vector2(u,t), weight);
                    }
                }

                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int i = start + row * (columns + 1) + column;
                    int stride = columns + 1;
                    int surface = face != 0 ? lining : row == rows - 1 ? silk : column == columns - 1 ? edgeBinding : jacket;
                    if (side < 0 ^ face != 0)
                    {
                        Triangle(surface, i, i+stride, i+1);
                        Triangle(surface, i+1, i+stride, i+stride+1);
                    }
                    else
                    {
                        Triangle(surface, i, i+1, i+stride);
                        Triangle(surface, i+1, i+stride+1, i+stride);
                    }
                }
            }
        }

        void ClothStrip(int material, Vector3 start, Vector3 end, float w, float hem, int bone)
        {
            const int strips = 8;
            var weight = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
            Vector3 normal = Vector3.Cross(end-start, Vector3.forward).normalized;
            int j = vertices.Count;
            for (int i = 0; i <= strips; i++)
            {
                float t = i / (float)strips;
                Vector3 center = Vector3.Lerp(start,end,t) + Vector3.up * (Mathf.Sin(t*Mathf.PI) * w * .23f);
                float half = Mathf.Lerp(w,hem,t) * .5f;
                Vertex(center - normal*half, new Vector2(0f,t), weight);
                Vertex(center + normal*half, new Vector2(1f,t), weight);
            }
            for (int i = 0; i < strips; i++)
            {
                int v = j+i*2;
                if (start.z > 0f)
                {
                    Triangle(material,v,v+1,v+2);
                    Triangle(material,v+1,v+3,v+2);
                }
                else
                {
                    Triangle(material,v,v+2,v+1);
                    Triangle(material,v+1,v+2,v+3);
                }
            }
        }

        void AddComms(float scale)
        {
            int head = Bone(HumanBodyBones.Head);
            float side = hero ? 1f : -1f;
            Vector3 ear = Position(head) + new Vector3(side * .094f, .048f, -.006f) * scale;
            Quaternion tilt = Quaternion.Euler(4f, side * 12f, side * -13f);
            BevelBox(sole, ear, new Vector3(.034f, .065f, .054f) * scale, head, tilt);
            BevelBox(hardware, ear + Vector3.right * (side*.019f*scale), new Vector3(.014f,.055f,.045f)*scale,
                head, tilt);
            BevelBox(signal, ear + new Vector3(side*.028f,.008f,.01f)*scale, new Vector3(.007f,.016f,.021f)*scale,
                head, tilt);
        }

        void AddArm(bool left, float scale)
        {
            int shoulder = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            int forearm = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            int hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 a = Position(shoulder), b = Position(forearm), c = Position(hand);
            Vector3 axis = (c - a).normalized;
            Vector3 radial = Vector3.Cross(Vector3.forward, axis);
            Vector3 f = Vector3.forward;
            bool accented = left == hero;
            Tube(accented ? panel : jacket, f, radial, new[]
            {
                Ring(a - axis * (.023f * scale), .059f, .059f, shoulder, scale),
                Ring(a + axis * (.035f * scale), .068f, .066f, shoulder, scale),
                Ring(Vector3.Lerp(a,b,.54f), .060f, .058f, shoulder, scale),
                Ring(Vector3.Lerp(a,b,.81f), .051f, .052f, shoulder, scale, forearm, .19f),
                Ring(b, .045f, .044f, shoulder, scale, forearm, .52f),
            }, closeEnds: true);
            Tube(jacket, f, radial, new[]
            {
                Ring(Vector3.Lerp(a,b,.89f), .046f, .043f, shoulder, scale, forearm, .3f),
                Ring(b, .046f, .045f, shoulder, scale, forearm, .52f),
                Ring(Vector3.Lerp(b,c,.19f), .047f, .043f, forearm, scale),
                Ring(Vector3.Lerp(b,c,.49f), .046f, .043f, forearm, scale),
                Ring(Vector3.Lerp(b,c,.88f), .035f, .034f, forearm, scale)
            }, closeEnds: true);
            Tube(lining, f, radial, new[]
            {
                Ring(Vector3.Lerp(b,c,.83f), .036f,.035f,forearm,scale),
                Ring(Vector3.Lerp(b,c,.94f), .034f,.034f,forearm,scale)
            }, closeEnds: true);
            var padding = new[]
            {
                Ring(a+axis*(.025f*scale), .069f,.067f,shoulder,scale),
                Ring(Vector3.Lerp(a,b,.24f), .077f,.076f,shoulder,scale),
                Ring(Vector3.Lerp(a,b,.47f), .073f,.068f,shoulder,scale),
                Ring(Vector3.Lerp(a,b,.64f), .061f,.060f,shoulder,scale)
            };
            SleevePatch(accented ? panel : canvas, f, radial, padding);
            if (accented)
            {
                SleevePatch(binding, f, radial, new[] {
                    Ring(Vector3.Lerp(a,b,.34f), .079f,.078f,shoulder,scale),
                    Ring(Vector3.Lerp(a,b,.40f), .079f,.076f,shoulder,scale)
                });
                SleevePatch(edgeBinding, f, radial, new[] {
                    Ring(Vector3.Lerp(a,b,.42f), .077f,.075f,shoulder,scale),
                    Ring(Vector3.Lerp(a,b,.445f), .076f,.074f,shoulder,scale)
                });
            }
            Vector3 band = Vector3.Lerp(b,c,.55f);
            Tube(sole, f, radial, new[]
            {
                Ring(band-axis*(.018f*scale), .050f, .047f, forearm, scale),
                Ring(band+axis*(.018f*scale), .050f, .047f, forearm, scale)
            }, closeEnds: false);
            BevelBox(accented ? signal : hardware, Vector3.Lerp(b,c,.52f) + Vector3.forward * (.050f * scale),
                new Vector3(.064f,.048f,.028f)*scale, forearm, Quaternion.identity);
        }

        void SleevePatch(int material, Vector3 forward, Vector3 radial, Section[] sections)
        {
            const int columns = 14;
            int start = vertices.Count;
            for (int row = 0; row < sections.Length; row++)
            for (int col = 0; col <= columns; col++)
            {
                float u = col / (float)columns;
                float angle = Mathf.Lerp(-.41f, 2.86f, u);
                var ring = sections[row];
                Vector3 p = ring.P + forward * (Mathf.Cos(angle) * ring.Width)
                                   + radial * (Mathf.Sin(angle) * ring.Depth);
                Vertex(p, new Vector2(u,row/(float)(sections.Length-1)), ring.Weight,
                    .78f + Mathf.Sin(u*Mathf.PI) * .22f);
            }

            for (int row = 0; row < sections.Length - 1; row++)
            for (int col = 0; col < columns; col++)
            {
                int i = start + row * (columns + 1) + col;
                Triangle(material, i, i + columns + 1, i + 1);
                Triangle(material, i + 1, i + columns + 1, i + columns + 2);
            }
        }

        void AddLeg(bool left, float scale)
        {
            int thigh = Bone(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            int shin = Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            int foot = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            int toe = Bone(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            Vector3 hip = Position(thigh), knee = Position(shin), heel = Position(foot), tip = Position(toe);
            Vector3 up = Vector3.up, f = Vector3.forward;
            float side = Mathf.Sign(hip.x);
            Tube(trousers, Vector3.right, -f, new[]
            {
                Ring(hip + up * (.042f*scale), .077f,.081f,hips,scale,thigh,.32f),
                Ring(Vector3.Lerp(hip,knee,.18f), .075f,.079f,thigh,scale),
                Ring(Vector3.Lerp(hip,knee,.37f), .070f,.073f,thigh,scale),
                Ring(Vector3.Lerp(hip,knee,.72f), .059f,.061f,thigh,scale),
                Ring(knee, .053f,.058f,thigh,scale,shin,.5f),
                Ring(Vector3.Lerp(knee,heel,.24f), .058f,.060f,shin,scale),
                Ring(Vector3.Lerp(knee,heel,.62f), .050f,.051f,shin,scale),
                Ring(Vector3.Lerp(knee,heel,.91f), .045f,.044f,shin,scale),
            }, closeEnds: true);
            var pocket = Vector3.Lerp(hip,knee,.33f) + new Vector3(side * .061f,0f,.028f) * scale;
            BevelBox(jacket, pocket, new Vector3(.075f,.142f,.091f) * scale, thigh, Quaternion.Euler(0f, side*16f, 0f));
            BevelBox(panel, pocket + new Vector3(side*.017f,.049f,.005f)*scale,
                new Vector3(.054f,.046f,.089f)*scale, thigh, Quaternion.Euler(0f, side*16f, 0f));
            BevelBox(sole, knee + f*(.059f*scale), new Vector3(.081f,.104f,.031f)*scale, shin, Quaternion.identity);
            BevelBox(silk, knee + f*(.076f*scale), new Vector3(.063f,.074f,.018f)*scale, shin, Quaternion.identity);
            Vector3 calfCuff = Vector3.Lerp(knee,heel,.51f);
            Tube(boot,Vector3.right,-f,new[] {
                Ring(calfCuff + up*(.025f*scale), .056f,.059f,shin,scale),
                Ring(calfCuff + up*(.010f*scale), .058f,.061f,shin,scale),
                Ring(Vector3.Lerp(knee,heel,.72f), .051f,.053f,shin,scale),
                Ring(Vector3.Lerp(knee,heel,.88f), .048f,.052f,shin,scale)
            }, closeEnds: false);
            Tube(signal,Vector3.right,-f,new[] {
                Ring(calfCuff + up*(.020f*scale), .057f,.060f,shin,scale),
                Ring(calfCuff + up*(.009f*scale), .059f,.062f,shin,scale)
            }, closeEnds: false);
            Vector3 along = tip - heel;
            Vector3 ankleBase = heel - up*(.060f*scale);
            Tube(boot, Vector3.right, f, new[]
            {
                Ring(ankleBase, .047f,.064f,foot,scale),
                Ring(heel, .048f,.059f,foot,scale),
                Ring(heel + up*(.069f*scale), .051f,.054f,shin,scale,foot,.27f),
                Ring(heel + up*(.123f*scale), .055f,.055f,shin,scale),
                Ring(heel + up*(.141f*scale), .049f,.051f,shin,scale),
            }, closeEnds: true);
            Vector3 shoe = new Vector3(heel.x, Mathf.Max(.026f, heel.y - .093f * scale), heel.z + along.z * .52f);
            BevelBox(sole, shoe - up * (.025f * scale), new Vector3(.112f,.055f,.207f)*scale, foot, Quaternion.identity);
            BevelBox(boot, shoe + up * (.008f * scale), new Vector3(.103f,.078f,.195f)*scale, foot, Quaternion.identity);
            BevelBox(hardware, shoe + (f*.044f+up*.044f)*scale, new Vector3(.079f,.014f,.049f)*scale, foot,
                Quaternion.Euler(9f,0f,0f));
        }

        readonly struct Section
        {
            public readonly Vector3 P;
            public readonly float Width, Depth;
            public readonly BoneWeight Weight;
            public Section(Vector3 p, float width, float depth, BoneWeight weight)
            { P = p; Width = width; Depth = depth; Weight = weight; }
        }

        static Section Ring(Vector3 p, float w, float d, int bone, float scale, int other = 0, float blend = 0f) =>
            new Section(p, w * scale, d * scale, new BoneWeight { boneIndex0 = bone, boneIndex1 = other,
                weight0 = 1f - blend, weight1 = blend });

        void Vertex(Vector3 p, Vector2 texture, BoneWeight weight, float pigmentOcclusion = 1f)
        {
            vertices.Add(p);
            uv.Add(texture);
            weights.Add(weight);
            fabricOcclusion.Add(new Color(pigmentOcclusion, pigmentOcclusion, pigmentOcclusion, 1f));
        }

        void Triangle(int material, int a, int b, int c)
        {
            var list = triangles[material];
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        void Tube(int material, Vector3 radial, Vector3 secondary, Section[] rings, bool closeEnds)
        {
            int start = vertices.Count;
            for (int row = 0; row < rings.Length; row++)
            {
                var ring = rings[row];
                for (int i = 0; i < Sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / Sides);
                    float t = row / (float)(rings.Length - 1);
                    float crease = Mathf.Sin(angle * 6f + t * 2.8f) * Mathf.Sin(t * Mathf.PI);
                    float seam = 1f + crease * .052f + Mathf.Cos(angle * 3f - t * 3.1f) * .020f;
                    float occlusion = .94f - Mathf.Max(0f, -crease) * .20f;
                    if (row == 0 || row == rings.Length - 1) occlusion -= .07f;
                    Vertex(ring.P + seam * (radial * (Mathf.Cos(angle) * ring.Width) +
                        secondary * (Mathf.Sin(angle) * ring.Depth)),
                        new Vector2(i / (float)Sides, t), ring.Weight, occlusion);
                    if (row == rings.Length - 1) continue;
                    int a = start + row * Sides + i;
                    int b = start + row * Sides + (i + 1) % Sides;
                    Triangle(material, a, a + Sides, b);
                    Triangle(material, b, a + Sides, b + Sides);
                }
            }
            if (!closeEnds) return;
            for (int i = 1; i < Sides - 1; i++)
            {
                Triangle(material, start, start + i, start + i + 1);
                int end = start + (rings.Length - 1) * Sides;
                Triangle(material, end, end + i + 1, end + i);
            }
        }

        void BevelBox(int material, Vector3 center, Vector3 size, int bone, Quaternion rotation)
        {
            var half = size * .5f;
            float edge = Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .58f;
            var weight = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
            foreach (Vector3 n in new[] { Vector3.left, Vector3.right, Vector3.up, Vector3.down, Vector3.back, Vector3.forward })
            {
                Vector3 u = Vector3.Cross(Mathf.Abs(n.y) > .5f ? Vector3.forward : Vector3.up, n);
                Vector3 v = Vector3.Cross(n, u);
                int first = vertices.Count;
                for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    Vector3 Offset(Vector3 direction, int step)
                    {
                        float extent = Mathf.Abs(Vector3.Dot(direction, half));
                        float pos = step == 0 ? -extent : step == 1 ? -(extent-edge) : step == 2 ? extent-edge : extent;
                        return direction * pos;
                    }
                    Vector3 p = Vector3.Scale(n, half) + Offset(u, x) + Offset(v, y);
                    var inner = half - Vector3.one * edge;
                    var clamped = new Vector3(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),
                        Mathf.Clamp(p.z,-inner.z,inner.z));
                    p = clamped + (p-clamped).normalized*edge;
                    Vertex(center + rotation * p, new Vector2(x / 3f, y / 3f), weight);
                    if (x == 3 || y == 3) continue;
                    int a = first + y * 4 + x;
                    Triangle(material, a, a + 1, a + 4);
                    Triangle(material, a + 1, a + 5, a + 4);
                }
            }
        }
    }
}
