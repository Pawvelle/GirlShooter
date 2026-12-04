using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static partial class HarborStage
{
    static GameObject MechanicalHound(District art, AudioClip shot, AudioClip reload)
    {
        var root = new GameObject("Kite-04 Dock Automat") { layer = 2 };
        var chassis = NewGroup("Floating suspension hull", root.transform, Vector3.up * .706f);
        Material shell = art.Material("Kite · ceramic teal enamel", "#243242", .66f, .48f, styledSurface: false);
        Material warm = art.Material("Kite · ochre anodized trim", "#E8485C", .62f, .42f, styledSurface: false);
        Material inset = art.Material("Kite · dark pressure skin", "#161D28", .50f, .62f, styledSurface: false);
        Material alloy = art.Material("Kite · honed titanium", "#6E849B", .72f, .78f, styledSurface: false);
        Material cable = art.Material("Kite · boot rubber and harness", "#181E24", .32f, .05f, styledSurface: false);
        Material signal = art.Practical("Kite · amber optical core", "#FF2A58", 3.4f);
        Material cell = art.Practical("Kite · cyan service lights", "#38ECFF", 2.4f);
        var mesh = RoundedWeaponShell();
        var paint = new List<MeshRenderer>();

        Transform Hull(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var group = NewGroup(name, parent, position);
            group.localScale = size;
            group.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = group.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material == shell) paint.Add(renderer);
            return group;
        }

        Transform Pivot(Transform parent, string name, Vector3 position, float diameter, float width)
        {
            return Cylinder(parent,name,position,diameter,width,alloy,Quaternion.Euler(0f,0f,90f));
        }

        Hull(chassis,"Suspension keel",new Vector3(0f,-.065f,-.012f),new Vector3(.46f,.266f,1.03f),inset);
        Hull(chassis,"Continuous ceramic carapace",new Vector3(0f,.055f,-.016f),new Vector3(.55f,.216f,.884f),shell);
        Hull(chassis,"Lower composite belly",new Vector3(0f,-.16f,-.083f),new Vector3(.384f,.106f,.58f),cable);
        Hull(chassis,"Rear battery module",new Vector3(0f,.021f,-.40f),new Vector3(.373f,.201f,.263f),inset);
        Hull(chassis,"Orange flank gasket",new Vector3(0f,-.031f,.266f),new Vector3(.557f,.076f,.153f),warm);
        Hull(chassis,"Ventral headstock",new Vector3(0f,-.018f,.434f),new Vector3(.285f,.205f,.188f),inset);
        var hitbox = chassis.gameObject.AddComponent<BoxCollider>();
        hitbox.center = new Vector3(0f,-.03f,0f);
        hitbox.size = new Vector3(.55f,.37f,.98f);

        foreach (int side in new[] {-1, 1})
        {
            float sign = side;
            Hull(chassis,"Removable flank plate",new Vector3(.269f*sign,.013f,-.141f),new Vector3(.101f,.142f,.53f),shell)
                .localRotation = Quaternion.Euler(0f,0f,sign*11f);
            for (int i=0; i<6; i++)
                Hull(chassis,"Folded flank ventilation slot",new Vector3(sign*.321f,.023f,-.338f+i*.057f),
                    new Vector3(.013f,.056f,.027f),inset).localRotation=Quaternion.Euler(-22f,0f,0f);
            Hull(chassis,"Rear cell light",new Vector3(sign*.14f,.029f,-.535f),new Vector3(.052f,.038f,.022f),cell);
            for (int j=0; j<2; j++)
                Pivot(chassis,"Recessed flank fastener",new Vector3(sign*.326f,.013f,-.38f+j*.43f),.028f,.019f);
        }

        var nose = NewGroup("Gimbal sensor housing",chassis,new Vector3(0f,.064f,.537f));
        Hull(nose,"Sensor carapace",new Vector3(0f,.004f,0f),new Vector3(.342f,.209f,.288f),shell);
        Hull(nose,"Black lens plate",new Vector3(0f,.018f,.144f),new Vector3(.299f,.155f,.043f),inset);
        Cylinder(nose,"Optical retaining ring",new Vector3(0f,.029f,.171f),.112f,.046f,alloy,Quaternion.Euler(90f,0f,0f));
        Cylinder(nose,"Exposed amber core",new Vector3(0f,.029f,.194f),.081f,.028f,signal,Quaternion.Euler(90f,0f,0f));
        for (int side = -1; side <= 1; side += 2)
        {
            Hull(nose,"Peripheral light slit",new Vector3(side*.097f,.029f,.168f),new Vector3(.037f,.037f,.022f),cell);
            Hull(nose,"Sensor cage",new Vector3(side*.154f,.005f,.111f),new Vector3(.027f,.128f,.148f),warm);
        }
        var lens = nose.gameObject.AddComponent<BoxCollider>();
        lens.size = new Vector3(.35f,.23f,.31f);

        var mount = NewGroup("Compact simulated marker turret",chassis,new Vector3(.103f,.185f,-.019f));
        Hull(mount,"Gimbal shoe",new Vector3(0f,-.020f,-.018f),new Vector3(.24f,.11f,.225f),cable);
        Hull(mount,"Amber turret cowl",new Vector3(0f,.044f,.031f),new Vector3(.193f,.125f,.344f),warm);
        Hull(mount,"Turret underside",new Vector3(0f,.014f,.092f),new Vector3(.14f,.104f,.38f),inset);
        Cylinder(mount,"Recessed barrel shroud",new Vector3(0f,.035f,.261f),.071f,.21f,alloy,Quaternion.Euler(90f,0f,0f));
        Hull(mount,"Turret end surround",new Vector3(0f,.035f,.343f),new Vector3(.089f,.081f,.062f),inset);
        var serviceCell = Hull(mount,"Sliding service module",new Vector3(-.107f,.031f,-.079f),new Vector3(.068f,.117f,.158f),shell);
        var muzzle = NewGroup("Emitter",mount,new Vector3(0f,.033f,.383f));
        var flashLight = muzzle.gameObject.AddComponent<Light>();
        flashLight.type=LightType.Point;
        flashLight.color=new Color(1f,.72f,.38f);
        flashLight.intensity=2.0f;
        flashLight.range=2.0f;
        flashLight.enabled=false;
        var flash = muzzle.gameObject.AddComponent<ParticleSystem>();
        var main=flash.main;
        main.playOnAwake=false;
        main.loop=false;
        main.startLifetime=.065f;
        main.startSize=new ParticleSystem.MinMaxCurve(.042f,.122f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.8f,1.9f);
        main.startColor=new Color(1f,.68f,.34f);
        var emission=flash.emission;
        emission.enabled=false;
        var geometry=flash.shape;
        geometry.angle=16f;
        geometry.radius=.015f;
        flash.GetComponent<ParticleSystemRenderer>().sharedMaterial=art.Tracer;

        var legs=new List<HarborHound.Leg>();
        foreach (int side in new[] {-1, 1})
        foreach (int end in new[] {-1, 1})
        {
            string label=(end>0 ? "Front " : "Rear ")+(side>0 ? "right" : "left");
            var hip=NewGroup(label+" hip axle",chassis,new Vector3(side*.258f,-.063f,end*.349f));
            Pivot(hip,"Hip actuator ring",new Vector3(side*.045f,0f,0f),.197f,.115f);
            Pivot(hip,"Hub contrast cap",new Vector3(side*.097f,0f,0f),.126f,.025f).GetComponent<MeshRenderer>().sharedMaterial=warm;

            var upper=NewGroup(label+" thigh assembly",root.transform,hip.localPosition+chassis.localPosition);
            Hull(upper,"Upper load-bearing beam",new Vector3(0f,0f,.183f),new Vector3(.149f,.152f,.344f),inset);
            Hull(upper,"Ceramic leg armor",new Vector3(side*.045f,.030f,.165f),
                new Vector3(.139f,.106f,.277f),shell).localRotation=Quaternion.Euler(0f,side*5f,0f);
            Cylinder(upper,"Exposed assist cylinder",new Vector3(side*-.075f,-.043f,.183f),.046f,.24f,
                alloy,Quaternion.Euler(90f,0f,0f));
            var knee=NewGroup(label+" knee and shin",root.transform,hip.localPosition+chassis.localPosition-Vector3.up*.31f);
            Pivot(knee,"Knee coupling",Vector3.zero,.157f,.155f);
            Pivot(knee,"Knee washer",new Vector3(side*.087f,0f,0f),.086f,.028f).GetComponent<MeshRenderer>().sharedMaterial=inset;
            Hull(knee,"Tapered carbon shin",new Vector3(0f,0f,.214f),new Vector3(.101f,.104f,.369f),inset);
            Hull(knee,"Canvas gaiter",new Vector3(0f,.018f,.317f),new Vector3(.107f,.117f,.103f),cable);
            Cylinder(knee,"Polished shock rod",new Vector3(side*-.042f,-.060f,.195f),.032f,.27f,
                alloy,Quaternion.Euler(90f,0f,0f));
            var legHit=knee.gameObject.AddComponent<CapsuleCollider>();
            legHit.direction=2;
            legHit.center=Vector3.forward*.21f;
            legHit.height=.385f;
            legHit.radius=.061f;

            var pad=NewGroup(label+" ground pad",root.transform,new Vector3(side*.46f,.037f,end*.50f));
            Hull(pad,"Molded shock absorbing tread",new Vector3(0f,.006f,.033f),new Vector3(.148f,.066f,.218f),cable);
            Hull(pad,"Serrated toe",new Vector3(0f,.010f,.128f),new Vector3(.125f,.079f,.069f),alloy);
            for (int tread=0;tread<4;tread++)
                Hull(pad,"Tread rib",new Vector3(0f,-.025f,-.041f+tread*.052f),new Vector3(.154f,.018f,.017f),inset);
            legs.Add(new HarborHound.Leg {Hip=hip,Upper=upper,Lower=knee,Pad=pad,
                RestPoint=new Vector3(side*.462f,0f,end*.51f),Pair=side*end>0 ? 0 : 1});
        }

        var telegraph = nose.gameObject.AddComponent<LineRenderer>();
        telegraph.sharedMaterial = art.Tracer;
        telegraph.startWidth = 0.014f;
        telegraph.endWidth = 0.004f;
        telegraph.startColor = new Color(1f, 0.16f, 0.34f, 0.92f);
        telegraph.endColor = new Color(1f, 0.16f, 0.34f, 0.15f);
        telegraph.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        telegraph.receiveShadows = false;
        telegraph.enabled = false;

        var hound=root.AddComponent<HarborHound>();
        hound.Configure(chassis,nose,mount,paint.ToArray(),legs.ToArray(),telegraph);
        var audio=root.AddComponent<AudioSource>();
        audio.spatialBlend=1f;
        audio.minDistance=3.1f;
        audio.maxDistance=43f;
        audio.playOnAwake=false;

        var agent=root.AddComponent<NavMeshAgent>();
        agent.radius=.38f;
        agent.height=1.0f;
        agent.speed=3.1f;
        agent.acceleration=12f;
        agent.angularSpeed=410f;
        agent.stoppingDistance=.19f;
        agent.updateRotation=false;
        root.AddComponent<HarborFighter>().ConfigureMechanical(hound,mount,muzzle,flashLight,flash,audio,
            shot,reload,serviceCell);
        foreach (var child in root.GetComponentsInChildren<Transform>())
            child.gameObject.layer=2;
        return root;
    }
}
