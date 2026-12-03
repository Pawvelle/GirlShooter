using UnityEngine;

internal sealed class HarborArm
{
    readonly Transform clavicle;
    readonly Transform upper;
    readonly Transform forearm;
    readonly Transform wrist;
    readonly Quaternion wristBasis;
    Quaternion clavicleRest;
    readonly Digit[] fingers = new Digit[5];
    readonly bool left;

    public HarborArm(Animator animator, bool left)
    {
        this.left = left;
        clavicle = animator.GetBoneTransform(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
        if (clavicle != null) clavicleRest = clavicle.localRotation;
        upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        forearm = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        wrist = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);

        HumanBodyBones first = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
        for (int i = 0; i < fingers.Length; i++)
        {
            int firstJoint = (int)first + i * 3;
            fingers[i] = new Digit(animator, firstJoint);
        }

        Vector3 forward = fingers[2].Valid ? (fingers[2].Base.position - wrist.position) : wrist.forward;
        Vector3 across = (fingers[1].Valid && fingers[4].Valid)
            ? (fingers[1].Base.position - fingers[4].Base.position)
            : wrist.up;
        if (forward.sqrMagnitude < 1e-6f) forward = wrist.forward;
        if (across.sqrMagnitude < 1e-6f) across = wrist.up;
        wristBasis = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(forward, across);
    }

    public void CaptureClavicleRest()
    {
        if (clavicle != null) clavicleRest = clavicle.localRotation;
    }

    public Vector3 KeepGripInReach(Vector3 target)
    {
        float reach = Vector3.Distance(upper.position, forearm.position) +
            Vector3.Distance(forearm.position, wrist.position) - .025f;
        Vector3 offset = target - upper.position;
        return Vector3.ClampMagnitude(offset, reach) - offset;
    }

    public void Place(Vector3 target, Quaternion palm, Vector3 pole, float wrap)
    {
        // Subtle anatomical clavicle reach (~28%) toward grip so shoulders lift/reach naturally
        if (clavicle != null)
        {
            clavicle.localRotation = clavicleRest;
            Vector3 toTarget = target - clavicle.position;
            Vector3 currentArm = upper.position - clavicle.position;
            if (toTarget.sqrMagnitude > 1e-4f && currentArm.sqrMagnitude > 1e-4f)
            {
                Quaternion reach = Quaternion.FromToRotation(currentArm.normalized, toTarget.normalized);
                clavicle.rotation = Quaternion.Slerp(Quaternion.identity, reach, 0.24f) * clavicle.rotation;
            }
        }

        Vector3 shoulder = upper.position;
        float upperLength = Vector3.Distance(shoulder, forearm.position);
        float foreLength = Vector3.Distance(forearm.position, wrist.position);
        Vector3 toGrip = target - shoulder;
        float rawDist = toGrip.magnitude;
        Vector3 reachDir = rawDist > 1e-4f ? (toGrip / rawDist) : upper.forward;
        float minDist = Mathf.Abs(upperLength - foreLength) + 0.015f;
        float maxDist = upperLength + foreLength - 0.008f;
        float distance = Mathf.Clamp(rawDist, minDist, Mathf.Max(minDist + 0.01f, maxDist));

        Vector3 bend = Vector3.ProjectOnPlane(pole, reachDir);
        if (bend.sqrMagnitude < 0.005f)
            bend = Vector3.ProjectOnPlane(Vector3.down + (left ? Vector3.left : Vector3.right) * 0.5f, reachDir);
        bend.Normalize();

        float along = (upperLength * upperLength - foreLength * foreLength + distance * distance) / (2f * distance);
        float outward = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 elbow = shoulder + reachDir * along + bend * outward;
        Vector3 hand = shoulder + reachDir * distance;

        AimBone(upper, forearm, elbow);
        AimBone(forearm, wrist, hand);
        wrist.rotation = palm * Quaternion.Inverse(wristBasis);

        Vector3 inside = palm * (left ? Vector3.right : Vector3.left);
        Vector3 towardFingers = palm * Vector3.forward;
        if (fingers[0].Valid)
            fingers[0].Curl((inside + towardFingers * 0.9f).normalized, new Vector3(24f, 26f, 16f) * wrap);
        for (int i = 1; i < fingers.Length; i++)
        {
            if (!fingers[i].Valid) continue;
            // Curved trigger finger rests naturally inside guard; remaining fingers wrap grip solidly
            Vector3 angles = left ? Vector3.Lerp(new Vector3(34f, 48f, 28f),
                new Vector3(43f, 54f, 34f), (i - 1) / 3f) :
                i == 1 ? new Vector3(28f, 36f, 22f) : new Vector3(54f, 68f, 40f);
            fingers[i].Curl(inside, angles * wrap);
        }
    }

    static void AimBone(Transform bone, Transform child, Vector3 target)
    {
        Vector3 from = child.position - bone.position;
        Vector3 to = target - bone.position;
        if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
    }

    sealed class Digit
    {
        readonly Transform[] joints = new Transform[3];
        readonly Quaternion[] rest = new Quaternion[3];
        readonly Vector3 axis;

        public Transform Base => joints[0];
        public bool Valid => joints[0] != null && joints[1] != null && joints[2] != null;

        public Digit(Animator animator, int first)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i] = animator.GetBoneTransform((HumanBodyBones)(first + i));
                if (joints[i] != null) rest[i] = joints[i].localRotation;
            }
            if (Valid)
                axis = joints[0].InverseTransformDirection((joints[1].position - joints[0].position).normalized);
        }

        public void Curl(Vector3 inside, Vector3 angles)
        {
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = rest[i];
            Vector3 hinge = Vector3.Cross(joints[0].TransformDirection(axis), inside);
            if (hinge.sqrMagnitude < 1e-6f) return;
            hinge.Normalize();
            for (int i = 0; i < joints.Length; i++)
                joints[i].rotation = Quaternion.AngleAxis(angles[i], hinge) * joints[i].rotation;
        }
    }
}
