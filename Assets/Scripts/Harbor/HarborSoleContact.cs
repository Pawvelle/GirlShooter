using UnityEngine;

// Finish ground contact before HarborFighter solves the hands against the animated shoulder.
[DefaultExecutionOrder(-40)]
public sealed class HarborSoleContact : MonoBehaviour
{
    [SerializeField] Texture2D mask;
    [System.Serializable]
    struct SolePoint
    {
        public Transform joint;
        public Vector3 local;
    }

    [SerializeField] SolePoint[] leftEdge, rightEdge;

#if UNITY_EDITOR
    public void Configure(Texture2D footprintMask)
    {
        mask = footprintMask;
        var rig = GetComponent<Animator>();
        leftEdge = BakeSole(rig.GetBoneTransform(HumanBodyBones.LeftFoot));
        rightEdge = BakeSole(rig.GetBoneTransform(HumanBodyBones.RightFoot));
    }

    SolePoint[] BakeSole(Transform ankle)
    {
        // Store the sole extremes for heel strike, flat support and toe-off in their joint spaces.
        var points = new SolePoint[9];
        var minimum = new float[points.Length];
        for (int j=0; j<minimum.Length; j++) minimum[j]=float.PositiveInfinity;
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled) continue;
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var bind = mesh.bindposes;
            var bones = skin.bones;
            for (int i=0; i<weights.Length; i++)
            {
                var w = weights[i];
                Transform bone = bones[w.boneIndex0];
                if (!bone.IsChildOf(ankle)) continue;
                var local = bind[w.boneIndex0].MultiplyPoint3x4(vertices[i]);
                var world = transform.InverseTransformPoint(bone.TransformPoint(local));
                for (int j=0; j<points.Length; j++)
                {
                    float level = world.y + (j%3-1)*.52f*world.x + (j/3-1)*1.25f*world.z;
                    if (level >= minimum[j]) continue;
                    minimum[j]=level;
                    points[j] = new SolePoint { joint=bone, local=local };
                }
            }
        }
        return points;
    }
#endif

    readonly Transform[] ankles = new Transform[2], toes = new Transform[2];
    readonly SpriteRenderer[] marks = new SpriteRenderer[2];
    readonly Transform[] knees = new Transform[2], thighs = new Transform[2];
    Sprite footprint;
    HarborFighter fighter;
    Transform pelvis;

    void Awake()
    {
        if (mask == null) { enabled = false; return; }
        var rig = GetComponent<Animator>();
        fighter = GetComponent<HarborFighter>();
        pelvis = rig.GetBoneTransform(HumanBodyBones.Hips);
        footprint = Sprite.Create(mask, new Rect(0,0,mask.width,mask.height), Vector2.one*.5f,
            mask.width/.37f, 0, SpriteMeshType.FullRect);
        for (int i = 0; i < 2; i++)
        {
            ankles[i] = rig.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            knees[i] = rig.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            thighs[i] = rig.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            toes[i] = rig.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            var stamp = new GameObject(i == 0 ? "Left sole contact" : "Right sole contact");
            stamp.transform.SetParent(transform,false);
            marks[i] = stamp.AddComponent<SpriteRenderer>();
            marks[i].sprite = footprint;
            marks[i].sortingOrder = -2;
        }
    }

    void LateUpdate()
    {
        int first = fighter.SupportingSole(false) ? 1 : 0;
        for (int pass = 0; pass < marks.Length; pass++)
        {
            int i = (first + pass) % marks.Length;
            var ankle = ankles[i];
            var mark = marks[i];
            Vector3 facing = toes[i] ? toes[i].position - ankle.position : transform.forward;
            Vector3 center = ankle.position + Vector3.ProjectOnPlane(facing,Vector3.up).normalized*.045f;
            mark.enabled = Physics.Raycast(center+Vector3.up*.12f,Vector3.down,out var ground,.58f,1,
                QueryTriggerInteraction.Ignore) && ground.normal.y > .65f;
            if (!mark.enabled) continue;
            float clearance = float.PositiveInfinity;
            foreach (var edge in i == 0 ? leftEdge : rightEdge)
                if (edge.joint != null)
                    clearance = Mathf.Min(clearance,Vector3.Dot(edge.joint.TransformPoint(edge.local)-ground.point,ground.normal));
            bool supporting = fighter.SupportingSole(i == 0);
            if (supporting && clearance > .006f && clearance < .24f)
            {
                Vector3 target = ankle.position - ground.normal*(clearance-.0015f);
                Vector3 axis = target - thighs[i].position;
                float length = Vector3.Distance(ankle.position,knees[i].position)
                    + Vector3.Distance(knees[i].position,thighs[i].position);
                float shortfall = axis.magnitude - (length-.006f);
                if (shortfall > 0f)
                {
                    float drop = Mathf.Min(.065f,shortfall/Mathf.Max(.45f,-Vector3.Dot(axis.normalized,ground.normal)));
                    pelvis.position -= ground.normal*drop;
                    clearance -= drop;
                }
            }
            // Retain the ankle's animated roll while correcting a toe or heel inside the pavement.
            if (clearance < 0f || clearance < .24f && supporting)
                AlignLeg(i,ground.normal*Mathf.Clamp(.0015f-clearance,-.22f,.095f));
            float air = Mathf.InverseLerp(.12f,.39f,Vector3.Dot(center-ground.point,ground.normal));
            Vector3 tangent = Vector3.ProjectOnPlane(facing,ground.normal).normalized;
            mark.transform.SetPositionAndRotation(ground.point+ground.normal*.008f,
                Quaternion.LookRotation(ground.normal,tangent.sqrMagnitude > .01f ? tangent : transform.forward));
            mark.transform.localScale = Vector3.one*Mathf.Lerp(1f,1.41f,air);
            mark.color = new Color(.065f,.075f,.085f,.48f*(1f-air)*(1f-air));
        }
    }

    void AlignLeg(int i, Vector3 correction)
    {
        Transform hip = thighs[i], knee = knees[i], ankle = ankles[i];
        Quaternion orientation = ankle.rotation;
        Vector3 target = ankle.position + correction;
        Vector3 axis = (target-hip.position).normalized;
        float upper = Vector3.Distance(hip.position,knee.position);
        float lower = Vector3.Distance(knee.position,ankle.position);
        float reach = Mathf.Clamp(Vector3.Distance(hip.position,target),Mathf.Abs(upper-lower)+.002f,upper+lower-.002f);
        Vector3 bend = Vector3.ProjectOnPlane(knee.position-hip.position,axis);
        if (bend.sqrMagnitude < .00001f) bend = Vector3.ProjectOnPlane(transform.forward,axis);
        float along = (upper*upper-lower*lower+reach*reach)/(2f*reach);
        Vector3 middle = axis*along+bend.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        hip.rotation = Quaternion.FromToRotation(knee.position-hip.position,middle)*hip.rotation;
        knee.rotation = Quaternion.FromToRotation(ankle.position-knee.position,target-knee.position)*knee.rotation;
        ankle.rotation = orientation;
    }

    void OnDestroy()
    {
        if (footprint != null) Destroy(footprint);
    }
}
