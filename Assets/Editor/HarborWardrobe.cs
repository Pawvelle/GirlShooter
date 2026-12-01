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
        var clothing = new PatrolUniform(rig, art, hero);
        clothing.Build(key);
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
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<List<int>> triangles = new List<List<int>>();
        readonly List<Material> materials = new List<Material>();
        readonly int hips, spine, chest, upperChest;
        const int Sides = 24;
        int jacket, panel, lining, trousers, boot, sole, hardware, signal, stitch;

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
            var material = art.Material((hero ? "Patrol " : "Rival ") + name, color, smooth, metal);
            if (cloth)
            {
                var weave = FabricNormal();
                material.SetTexture("_BumpMap", weave);
                material.SetFloat("_BumpScale", 0.28f);
                material.mainTextureScale = Vector2.one;
                material.SetTextureScale("_BumpMap", Vector2.one * 11f);
                material.EnableKeyword("_NORMALMAP");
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
            jacket = Material("woven shell", hero ? "#2E566A" : "#875264", 0.33f);
            panel = Material("shoulder panel", hero ? "#CFD8D2" : "#C8A879", 0.28f);
            lining = Material("stretch lining", hero ? "#17242E" : "#282637", 0.19f);
            trousers = Material("cargo twill", hero ? "#2C4759" : "#4B4C62", 0.23f);
            boot = Material("boot leather", hero ? "#24313A" : "#302932", 0.42f, 0.03f);
            sole = Material("rubber and webbing", "#18222B", 0.26f, cloth: false);
            hardware = Material("anodized hardware", hero ? "#627D83" : "#7A6670", 0.47f, 0.5f, false);
            signal = Material("identification orange", hero ? "#EE8A45" : "#7CD1C4", 0.36f, cloth: false);
            stitch = Material("seams and zip tape", hero ? "#95AAA9" : "#CCAF9C", 0.33f, cloth: false);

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

            float sideOfPack = hero ? .036f : -.036f;
            Vector3 pack = Torso(.63f, -.134f) + Vector3.right * (sideOfPack * scale);
            BevelBox(lining, pack, new Vector3(.205f, .232f, .074f) * scale, chest, Quaternion.Euler(6f, 0f, hero ? -7f : 10f));
            BevelBox(panel, pack - forward * (.040f * scale), new Vector3(.151f, .171f, .024f) * scale, chest,
                Quaternion.Euler(6f, 0f, hero ? -7f : 10f));
            BevelBox(signal, pack - forward * (.056f * scale) - up * (.039f * scale),
                new Vector3(.105f, .024f, .012f) * scale, chest, Quaternion.Euler(6f, 0f, hero ? -7f : 10f));
            BevelBox(sole, pack + new Vector3(.105f, .08f, 0f) * scale, new Vector3(.037f,.153f,.054f) * scale,
                upperChest, Quaternion.Euler(0f, 0f, -10f));
            BevelBox(signal, pack + new Vector3(.059f, .147f, 0f) * scale, new Vector3(.022f, .06f, .039f) * scale,
                upperChest, Quaternion.Euler(0f, 0f, -12f));

            var mesh = new Mesh { name = key + " Patrol uniform", indexFormat = IndexFormat.UInt16,
                subMeshCount = materials.Count };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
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
            Vector3 band = Vector3.Lerp(b,c,.55f);
            Tube(sole, f, radial, new[]
            {
                Ring(band-axis*(.018f*scale), .050f, .047f, forearm, scale),
                Ring(band+axis*(.018f*scale), .050f, .047f, forearm, scale)
            }, closeEnds: false);
            BevelBox(accented ? signal : hardware, Vector3.Lerp(b,c,.52f) + Vector3.forward * (.050f * scale),
                new Vector3(.064f,.048f,.028f)*scale, forearm, Quaternion.identity);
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
            BevelBox(hardware, knee + f*(.076f*scale), new Vector3(.063f,.074f,.018f)*scale, shin, Quaternion.identity);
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

        void Vertex(Vector3 p, Vector2 texture, BoneWeight weight)
        {
            vertices.Add(p);
            uv.Add(texture);
            weights.Add(weight);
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
                    float seam = 1f + Mathf.Cos(angle * 6f) * .017f + Mathf.Sin(angle * 3f + row) * .015f;
                    Vertex(ring.P + seam * (radial * (Mathf.Cos(angle) * ring.Width) +
                        secondary * (Mathf.Sin(angle) * ring.Depth)),
                        new Vector2(i / (float)Sides, row / (float)(rings.Length - 1)), ring.Weight);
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
